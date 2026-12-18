using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Animates Rifleman and Rocket Trooper: weapon at the ready while walking, aiming and firing with recoil,
    /// looking around when standing, falling and slowly sinking into the sand.
    /// </summary>
    public sealed class SoldierVisual : UnitView
    {
        const float Size = 1.35f;
        const float WalkSpeed = 0.92f / 0.56f / 0.95f * Size;
        const float RunSpeed = 1.28f / 0.36f / 0.8f * Size;
        const float RunFrom = 3.6f;
        // Time until the weapon is at the ready after stopping
        const float RaiseSeconds = 0.3f;

        readonly Dictionary<string, AnimationState> clips = new Dictionary<string, AnimationState>();
        Animation body;
        Effects effects;
        Transform toolBone;
        Vector3 muzzleLocal;
        bool rockets;
        readonly GameObject[] armour = new GameObject[2];
        string current;
        Vector3 facing;
        float aiming;
        float firing;
        float stepDistance;
        bool leftStep;
        bool landed;
        float dustTimer;

        public void Initialize(Unit unit, MapData map, GameAssets assets, Effects sharedEffects, Transform selectionRing)
        {
            Bind(unit, map, selectionRing);
            effects = sharedEffects;
            rockets = unit.Type.Kind == UnitKind.RocketTrooper;
            GameObject prefab = unit.Type.Kind switch
            {
                UnitKind.RocketTrooper => assets.RocketTrooperModel,
                UnitKind.Rifleman => assets.RiflemanModel,
                _ => assets.ModelOf(unit.Type.Kind),
            };
            string weapon = unit.Type.Kind switch
            {
                UnitKind.RocketTrooper => "Launcher",
                UnitKind.Sniper => "LongRifle",
                _ => "Rifle",
            };
            var model = new ArtModel(prefab, transform, assets.ArtFor(unit.Owner), assets.GlassMaterial, unit.Owner.Faction);
            model.Root.localScale = Vector3.one * Size;

            body = model.Root.GetComponentInChildren<Animation>();
            body.playAutomatically = false;
            body.cullingType = AnimationCullingType.BasedOnRenderers;
            foreach (AnimationState state in body) clips[state.name] = state;

            var detail = model.Root.gameObject.AddComponent<LODGroup>();
            detail.SetLODs(new[]
            {
                new LOD(0.2f, new[] { model.Renderer("Body"), model.Renderer(weapon) }),
                new LOD(0.004f, new[] { model.Renderer("BodyFar") })
            });
            detail.RecalculateBounds();
            ((SkinnedMeshRenderer)model.Renderer("BodyFar")).quality = SkinQuality.Bone2;
            foreach (SkinnedMeshRenderer skin in model.Root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.skinnedMotionVectors = false;

            for (int level = 1; level <= 2; level++)
            {
                if (!model.Has($"Upg_Armour{level}")) continue;
                armour[level - 1] = model.Part($"Upg_Armour{level}").gameObject;
                armour[level - 1].SetActive(false);
            }

            // Muzzle in the weapon bone's space: Blender (x, y, z) becomes (x, z, -y)
            toolBone = model.Part("tool");
            muzzleLocal = unit.Type.Kind switch
            {
                UnitKind.RocketTrooper => new Vector3(0f, 0f, 0.56f),
                UnitKind.Sniper => new Vector3(0f, 0f, 1.0f),
                _ => new Vector3(0f, 0.012f, 0.52f),
            };
            if (unit.Fighter != null)
            {
                unit.Fighter.Muzzle = () => toolBone.TransformPoint(muzzleLocal);
                unit.Fighter.Aimed = () => aiming >= 1f && Vector3.Angle(facing, Flat(unit.Fighter.Target.Position - unit.Position)) < 14f;
                unit.Fighter.Fired += OnFired;
            }

            facing = unit.transform.forward;
            Play("Idle", 0f);
            LateUpdate();
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v : Vector3.forward;
        }

        void LateUpdate()
        {
            if (!StillAlive())
            {
                Fall();
                return;
            }
            float dt = Time.deltaTime;
            firing -= dt;
            // Infantry Armour I and II show as shoulder pads, then thigh plates and a collar
            int level = Unit.Owner.Research.ArmourLevel;
            for (int i = 0; i < 2; i++)
            {
                if (armour[i] != null && armour[i].activeSelf != level > i) armour[i].SetActive(level > i);
            }
            float speed = Unit.Velocity.magnitude;
            Fighter fighter = Unit.Fighter;
            if (speed > 0.35f) Move(speed, dt);
            else if (fighter != null && fighter.Shooting && fighter.Target != null) Aim(fighter.Target, dt);
            else Rest(dt);
            FollowGround(false, facing, 0f);
        }

        void Move(float speed, float dt)
        {
            aiming = 0f;
            facing = Unit.transform.forward;
            bool run = speed >= RunFrom;
            string clip = run ? "Run" : "Walk";
            Play(clip, 0.2f);
            clips[clip].speed = Mathf.Clamp(speed / (run ? RunSpeed : WalkSpeed), 0.5f, 2.1f);
            LeaveFootprints(speed);
        }

        void Aim(ITarget target, float dt)
        {
            facing = Vector3.RotateTowards(facing, Flat(target.Position - Unit.Position), 5f * dt, 0f);
            aiming = Mathf.MoveTowards(aiming, 1f, dt / RaiseSeconds);
            if (firing > 0f) return;
            Play("Aim", 0.25f);
        }

        void Rest(float dt)
        {
            aiming = Mathf.MoveTowards(aiming, 0f, dt / RaiseSeconds);
            if (firing > 0f) return;
            Play("Idle", 0.35f);
        }

        void OnFired()
        {
            firing = clips["Fire"].length * 0.9f;
            AnimationState fire = clips["Fire"];
            fire.time = 0f;
            current = "Fire";
            body.CrossFade("Fire", 0.04f);
            if (!rockets) return;
            // The launcher's backblast stirs up dust behind the shooter
            Vector3 back = Unit.Position - facing * 1.6f;
            effects.Dust(back, 1.2f, 10, 2.2f, 0.45f);
            effects.Smoke(back + Vector3.up * 1.4f, 1.4f, 0.35f);
        }

        void Fall()
        {
            Play("Die", 0.1f);
            if (!landed && DeathAge > 1.6f)
            {
                landed = true;
                effects.Dust(Unit.Position - facing * 0.9f, 1f, 10, 1.4f, 0.4f);
            }
            dustTimer -= Time.deltaTime;
            if (DeathAge > 10f && dustTimer <= 0f)
            {
                dustTimer = 0.6f;
                effects.Dust(Unit.Position - facing, 0.8f, 1, 1f, 0.25f);
            }
            FollowGround(false, facing, 0f);
            Sink(12f, 0.9f, 8f);
        }

        void Play(string clip, float fade)
        {
            if (current == clip) return;
            AnimationState next = clips[clip];
            next.speed = 1f;
            if (next.wrapMode != WrapMode.Loop) next.time = 0f;
            else if (IsGait(clip) && IsGait(current)) next.normalizedTime = clips[current].normalizedTime;
            else next.normalizedTime = Random.value;
            current = clip;
            body.CrossFade(clip, fade);
        }

        static bool IsGait(string clip) => clip == "Walk" || clip == "Run";

        void LeaveFootprints(float speed)
        {
            stepDistance += speed * Time.deltaTime;
            if (stepDistance < (speed > RunFrom ? 1.5f : 0.85f)) return;
            stepDistance = 0f;
            leftStep = !leftStep;
            Vector3 side = Vector3.Cross(Vector3.up, facing) * (leftStep ? -0.15f : 0.15f);
            effects.Marks.Footprint(Unit.Position + side, facing, 0.1f, 0.19f);
        }
    }
}
