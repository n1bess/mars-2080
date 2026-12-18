using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Animates the Colonist: walking and running in step with the speed, gestures when idle,
    /// drilling at deposits, welding at construction sites and carrying crates.
    /// </summary>
    public sealed class ColonistVisual : UnitView
    {
        const float Size = 1.35f;

        // Speed at which the feet do not slide: stride length / stance share / duration from Art/colonist_anims.py
        const float WalkSpeed = 0.92f / 0.56f / 0.95f * Size;
        const float RunSpeed = 1.28f / 0.36f / 0.8f * Size;
        const float CarrySpeed = 0.74f / 0.6f / 1.05f * Size;
        const float RunFrom = 3.2f;

        static readonly string[] Gestures = { "Stretch", "WipeVisor", "Tablet", "WipeVisor", "Tablet", "Hop" };
        static readonly Color IceChip = new Color(0.62f, 0.9f, 1f);
        static readonly Color IronChip = new Color(0.75f, 0.32f, 0.16f);
        static readonly Color SiliconChip = new Color(0.86f, 0.72f, 0.98f);

        readonly Dictionary<string, AnimationState> clips = new Dictionary<string, AnimationState>();
        Animation body;
        Effects effects;
        Worker worker;
        WorkerAction lastAction;
        readonly GameObject[] crates = new GameObject[Cost.Kinds];
        GameObject drill, torch, pistol;
        float aiming, firing;
        Transform toolBone, bitBone;
        Light arc;
        string current;
        string gesture;
        float gestureEnds;
        float nextGesture;
        float effectTimer;
        float stepDistance;
        bool leftStep;
        bool wasSelected;
        bool landed;
        Vector3 facing;

        public string CurrentAnimation => current;

        public void Initialize(Unit unit, MapData map, GameAssets assets, Effects sharedEffects, Transform selectionRing)
        {
            Bind(unit, map, selectionRing);
            effects = sharedEffects;
            worker = unit.Worker;
            var model = new ArtModel(assets.ColonistModel, transform, assets.ArtFor(unit.Owner), assets.GlassMaterial, unit.Owner.Faction);
            model.Root.localScale = Vector3.one * Size;

            body = model.Root.GetComponentInChildren<Animation>();
            body.playAutomatically = false;
            body.cullingType = AnimationCullingType.BasedOnRenderers;
            foreach (AnimationState state in body) clips[state.name] = state;

            var detail = model.Root.gameObject.AddComponent<LODGroup>();
            detail.SetLODs(new[]
            {
                new LOD(0.2f, new[] { model.Renderer("Body") }),
                new LOD(0.004f, new[] { model.Renderer("BodyFar") })
            });
            detail.RecalculateBounds();
            ((SkinnedMeshRenderer)model.Renderer("BodyFar")).quality = SkinQuality.Bone2;
            foreach (SkinnedMeshRenderer skin in model.Root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.skinnedMotionVectors = false;

            drill = model.Part("Drill").gameObject;
            torch = model.Part("Torch").gameObject;
            pistol = model.Part("Pistol").gameObject;
            for (int i = 0; i < crates.Length; i++) crates[i] = model.Part($"Crate{(ResourceKind)i}").gameObject;
            toolBone = model.Part("tool");
            bitBone = model.Part("bit");
            ShowTool(null);

            // Railgun pistol: muzzle in the tool bone's space, Blender (x, y, z) becomes (x, z, -y)
            var muzzle = new Vector3(0f, 0.03f, 0.125f);
            unit.Fighter.Muzzle = () => toolBone.TransformPoint(muzzle);
            unit.Fighter.Aimed = () => aiming >= 1f;
            unit.Fighter.Fired += () =>
            {
                firing = clips["PistolFire"].length * 0.9f;
                clips["PistolFire"].time = 0f;
                current = "PistolFire";
                body.CrossFade("PistolFire", 0.03f);
            };

            facing = unit.transform.forward;
            nextGesture = Time.time + Random.Range(1f, 9f);
            Play("Idle", 0f);
            LateUpdate();
        }

        void LateUpdate()
        {
            if (!StillAlive())
            {
                Fall();
                return;
            }
            float speed = Unit.Velocity.magnitude;
            firing -= Time.deltaTime;
            if (speed > 0.35f || Unit.Fighter == null || !Unit.Fighter.Shooting) aiming = Mathf.MoveTowards(aiming, 0f, Time.deltaTime * 3f);
            if (speed > 0.35f) Move(speed);
            else Rest();
            FollowGround(false, facing, 0f);
            wasSelected = Unit.Selected;
        }

        void Move(float speed)
        {
            gesture = null;
            StopArc();
            facing = Unit.transform.forward;
            bool carrying = worker.Carrying;
            ShowTool(Crate());

            string clip = carrying ? "Carry" : speed < RunFrom ? "Walk" : "Run";
            float natural = carrying ? CarrySpeed : speed < RunFrom ? WalkSpeed : RunSpeed;
            Play(clip, 0.18f);
            clips[clip].speed = Mathf.Clamp(speed / natural, 0.5f, 2.1f);
            LeaveFootprints(speed);
        }

        void Fall()
        {
            ShowTool(null);
            StopArc();
            if (clips.ContainsKey("Die")) Play("Die", 0.12f);
            else
            {
                Play("Idle", 0.2f);
                FallOver(facing, 0.75f);
            }
            if (!landed && DeathAge > 0.7f)
            {
                landed = true;
                effects.Dust(Unit.Position - facing * 1f, 0.9f, 8, 1.2f, 0.35f);
            }
            if (DeathAge > 9f && Every(0.6f)) effects.Dust(Unit.Position - facing, 0.8f, 1, 1f, 0.25f);
            Sink(12f, 0.8f, 8f);
        }

        void Rest()
        {
            Fighter fighter = Unit.Fighter;
            if (fighter != null && fighter.Shooting && fighter.Target != null)
            {
                // Draw the pistol, two-handed grip, fire
                gesture = null;
                StopArc();
                ShowTool(pistol);
                TurnTo(fighter.Target.Position);
                aiming = Mathf.MoveTowards(aiming, 1f, Time.deltaTime * 2.5f);
                if (firing <= 0f) Play("PistolAim", 0.25f);
                return;
            }
            WorkerAction action = worker.Action;
            if (action != WorkerAction.None) TurnTo(worker.Target);
            bool started = action != lastAction;
            lastAction = action;

            switch (action)
            {
                case WorkerAction.Mine:
                    Mine(ChipColor(worker.MiningKind));
                    break;
                case WorkerAction.Weld:
                    Weld();
                    break;
                case WorkerAction.Unload:
                    if (started) Unload();
                    ShowTool(Crate());
                    Play("Hop", 0.15f);
                    break;
                default:
                    Relax();
                    break;
            }
        }

        GameObject Crate() => worker.Carrying ? crates[(int)worker.LoadKind] : null;

        static Color ChipColor(ResourceKind kind) => kind switch
        {
            ResourceKind.Ice => IceChip,
            ResourceKind.Iron => IronChip,
            _ => SiliconChip
        };

        void TurnTo(Vector3 target)
        {
            Vector3 direction = target - Unit.Position;
            direction.y = 0f;
            facing = Vector3.RotateTowards(facing, direction.normalized, 4f * Time.deltaTime, 0f);
        }

        void Mine(Color chipColor)
        {
            gesture = null;
            StopArc();
            ShowTool(drill);
            Play("Mine", 0.35f);
            clips["Mine"].speed = Unit.Vigor;

            // Chips only fly while the drill is pressing
            float phase = Mathf.Repeat(clips["Mine"].normalizedTime, 1f);
            if (phase > 0.12f && phase < 0.8f && Every(0.055f))
            {
                Vector3 hole = Map.OnGround(bitBone.TransformPoint(new Vector3(0f, -0.45f, 0f)));
                effects.Chips(hole, chipColor, 2);
                if (Random.value < 0.35f) effects.Dust(hole, 0.7f, 1, 0.5f, 0.22f);
            }
        }

        void Weld()
        {
            gesture = null;
            ShowTool(torch);
            Play("Weld", 0.35f);

            // Between 66 and 97 percent the Colonist checks the seam
            float phase = Mathf.Repeat(clips["Weld"].normalizedTime, 1f);
            if (phase > 0.66f && phase < 0.97f)
            {
                StopArc();
                return;
            }
            Vector3 tip = toolBone.TransformPoint(new Vector3(0f, -0.07f, 0.25f));
            if (arc == null) arc = CreateArc();
            arc.enabled = true;
            arc.transform.position = tip + Vector3.up * 0.1f;
            arc.intensity = Random.Range(0.6f, 2.6f);
            if (Every(0.035f)) effects.Sparks(tip, transform.forward * 0.3f + Vector3.up * 0.5f, 2);
            if (Random.value < Time.deltaTime * 3f) effects.Steam(tip, Vector3.up * 0.5f, 0.35f);
        }

        Light CreateArc()
        {
            var lamp = new GameObject("Arc").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.type = LightType.Point;
            lamp.color = new Color(0.65f, 0.85f, 1f);
            lamp.range = 4f;
            lamp.shadows = LightShadows.None;
            return lamp;
        }

        void StopArc()
        {
            if (arc != null) arc.enabled = false;
        }

        void Unload()
        {
            gesture = null;
            StopArc();
            effects.Dust(Unit.Position + facing * 0.9f, 0.8f, 5, 0.9f);
        }

        void Relax()
        {
            StopArc();
            ShowTool(Crate());
            if (worker.Carrying)
            {
                // With a crate in its hands the Colonist stands still
                Play("Carry", 0.3f);
                clips["Carry"].speed = 0f;
                return;
            }
            if (Unit.Selected && !wasSelected && Random.value < 0.6f) StartGesture("Wave");
            if (gesture == null && Time.time > nextGesture) StartGesture(Gestures[Random.Range(0, Gestures.Length)]);
            if (gesture != null && Time.time > gestureEnds)
            {
                gesture = null;
                nextGesture = Time.time + Random.Range(4f, 13f);
            }
            Play(gesture ?? "Idle", 0.3f);
        }

        /// <summary>Plays a gesture once, provided the Colonist is doing nothing right now.</summary>
        public void StartGesture(string clip)
        {
            gesture = clip;
            gestureEnds = Time.time + clips[clip].length;
            if (current == clip) clips[clip].time = 0f;
        }

        void Play(string clip, float fade)
        {
            if (current == clip) return;
            AnimationState next = clips[clip];
            next.speed = 1f;
            if (next.wrapMode != WrapMode.Loop) next.time = 0f;
            else if (IsGait(clip) && IsGait(current)) next.normalizedTime = clips[current].normalizedTime;
            else next.normalizedTime = Random.value; // otherwise everyone works in lockstep
            current = clip;
            body.CrossFade(clip, fade);
        }

        static bool IsGait(string clip) => clip == "Walk" || clip == "Run" || clip == "Carry";

        void ShowTool(GameObject tool)
        {
            Show(drill, tool == drill);
            Show(torch, tool == torch);
            Show(pistol, tool == pistol);
            foreach (GameObject crate in crates) Show(crate, tool == crate);
        }

        static void Show(GameObject tool, bool visible)
        {
            if (tool.activeSelf != visible) tool.SetActive(visible);
        }

        bool Every(float seconds)
        {
            effectTimer -= Time.deltaTime;
            if (effectTimer > 0f) return false;
            effectTimer = seconds;
            return true;
        }

        void LeaveFootprints(float speed)
        {
            stepDistance += speed * Time.deltaTime;
            float stepLength = speed > RunFrom && !worker.Carrying ? 1.5f : 0.85f;
            if (stepDistance < stepLength) return;
            stepDistance = 0f;
            leftStep = !leftStep;
            Vector3 side = Vector3.Cross(Vector3.up, facing) * (leftStep ? -0.15f : 0.15f);
            effects.Marks.Footprint(Unit.Position + side, facing, 0.095f, 0.185f);
        }
    }
}
