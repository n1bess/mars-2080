using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace MarsGame
{
    /// <summary>Barracks: the flag waves, on the yard in front a squad drills in step.</summary>
    public sealed class BarracksVisual : GrowingView
    {
        const int Drillers = 3;
        const float Size = 1.35f;
        const float Pace = 1.85f;
        const float WalkSpeed = 0.92f / 0.56f / 0.95f * Size;
        // Lap on the yard, in model space (x right, z forward)
        static readonly Vector3[] Route = { new Vector3(-3f, 0f, 2.15f), new Vector3(3f, 0f, 2.15f), new Vector3(3f, 0f, 3.15f), new Vector3(-3f, 0f, 3.15f) };

        sealed class Driller
        {
            public Transform Root;
            public Animation Body;
            public string Clip;
        }

        readonly List<Driller> drillers = new List<Driller>();
        GameAssets assets;
        ModelJoint flag;
        float flagSeed, along, phase, lap;
        bool halted;

        protected override void SetupParts(GameAssets gameAssets)
        {
            assets = gameAssets;
            flag = Model.Joint("Flag", transform);
            flagSeed = Random.value * 10f;
        }

        protected override void Animate(float dt, float power)
        {
            float t = Time.time + flagSeed;
            flag.Rotate(Quaternion.Euler(0f, Mathf.Sin(t * 0.7f) * 16f + Mathf.Sin(t * 2.3f) * 5f, Mathf.Sin(t * 1.6f) * 2f));
            if (Age > 1.5f && drillers.Count == 0) Muster();
            Drill(dt);
        }

        void Muster()
        {
            float floor = 0.31f;
            for (int i = 0; i < Drillers; i++)
            {
                var root = new GameObject("Drill squad").transform;
                root.SetParent(transform, false);
                var model = new ArtModel(assets.RiflemanModel, root, assets.ArtFor(Building.Colony), assets.GlassMaterial, Building.Colony.Faction);
                model.Root.localScale = Vector3.one * Size;
                root.localPosition = Vector3.up * floor;
                var detail = model.Root.gameObject.AddComponent<LODGroup>();
                detail.SetLODs(new[]
                {
                    new LOD(0.2f, new[] { model.Renderer("Body"), model.Renderer("Rifle") }),
                    new LOD(0.004f, new[] { model.Renderer("BodyFar") })
                });
                detail.RecalculateBounds();
                Animation body = model.Root.GetComponentInChildren<Animation>();
                body.playAutomatically = false;
                body.cullingType = AnimationCullingType.BasedOnRenderers;
                body["Walk"].speed = Pace / WalkSpeed;
                drillers.Add(new Driller { Root = root, Body = body });
            }
        }

        /// <summary>Two laps in step, then halt and face forward, then on again.</summary>
        void Drill(float dt)
        {
            if (drillers.Count == 0) return;
            float perimeter = 0f;
            for (int i = 0; i < Route.Length; i++) perimeter += Vector3.Distance(Route[i], Route[(i + 1) % Route.Length]);
            phase += dt;
            if (!halted)
            {
                along = Mathf.Repeat(along + Pace * dt, perimeter);
                lap += Pace * dt;
                if (lap > perimeter * 2f && along < 0.2f)
                {
                    halted = true;
                    phase = 0f;
                }
            }
            else if (phase > 6f)
            {
                halted = false;
                lap = 0f;
            }

            for (int i = 0; i < drillers.Count; i++)
            {
                Driller man = drillers[i];
                float spot = Mathf.Repeat(along - i * 1.5f, perimeter);
                Vector3 position = PointOn(spot, out Vector3 heading);
                man.Root.localPosition = new Vector3(position.x, man.Root.localPosition.y, position.z);
                Quaternion look = halted ? Quaternion.identity : Quaternion.LookRotation(heading);
                man.Root.localRotation = Quaternion.RotateTowards(man.Root.localRotation, look, 300f * dt);
                Play(man, halted ? "Idle" : "Walk");
            }
        }

        static Vector3 PointOn(float distance, out Vector3 heading)
        {
            for (int i = 0; i < Route.Length; i++)
            {
                Vector3 a = Route[i], b = Route[(i + 1) % Route.Length];
                float length = Vector3.Distance(a, b);
                if (distance <= length)
                {
                    heading = (b - a).normalized;
                    return Vector3.Lerp(a, b, distance / length);
                }
                distance -= length;
            }
            heading = Vector3.right;
            return Route[0];
        }

        static void Play(Driller man, string clip)
        {
            if (man.Clip == clip) return;
            man.Clip = clip;
            man.Body.CrossFade(clip, 0.3f);
        }

        void LateUpdate()
        {
            // When the building collapses the squad runs off
            if (Building.Alive || drillers.Count == 0) return;
            foreach (Driller man in drillers) Destroy(man.Root.gameObject);
            drillers.Clear();
        }
    }

    /// <summary>Vehicle factory: welding sparks under the half-open roller door, smoke from the stacks, the door rises for every new vehicle.</summary>
    public sealed class FactoryVisual : GrowingView
    {
        // Stack mouths and workbench in model space
        static readonly Vector3[] Stacks = { new Vector3(2.6f, 7f, -4f), new Vector3(1.4f, 7f, -4f) };
        static readonly Vector3 Bench = new Vector3(0f, 1.1f, 2.6f);

        ModelJoint door;
        float open, exitTimer, sparkTimer, smokeTimer;
        int lastQueue;

        protected override void SetupParts(GameAssets assets) => door = Model.Joint("Door", transform);

        protected override void Animate(float dt, float power)
        {
            bool training = Building.Queue.Count > 0;
            if (Building.Queue.Count < lastQueue && Building.TrainingProgress <= 0.01f) exitTimer = 4f;
            lastQueue = Building.Queue.Count;
            exitTimer -= dt;
            bool rolling = exitTimer > 0f || (training && Building.TrainingProgress > 0.9f);
            float wanted = rolling ? 1f : training && power > 0.1f ? 0.32f : 0f;
            open = Mathf.MoveTowards(open, wanted, dt * 0.55f);
            door.StretchUp(Mathf.Lerp(1f, 0.06f, open));

            if (!training || power < 0.1f) return;
            sparkTimer -= dt;
            if (sparkTimer <= 0f && open > 0.2f)
            {
                // The welder works in short bursts
                sparkTimer = Random.value < 0.25f ? Random.Range(0.6f, 1.4f) : 0.06f;
                Vector3 spot = Bench + new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(-0.6f, 0.4f), 0f);
                Effects.Sparks(transform.TransformPoint(spot), transform.TransformDirection(new Vector3(Random.Range(-0.5f, 0.5f), 0.6f, 1f)), 3);
            }
            smokeTimer -= dt;
            if (smokeTimer <= 0f)
            {
                smokeTimer = Random.Range(0.5f, 0.9f);
                Effects.Smoke(transform.TransformPoint(Stacks[Random.Range(0, Stacks.Length)]), 0.7f, 0.22f);
            }
        }
    }

    /// <summary>Wall piece: simply stands there, without scaffolding.</summary>
    public sealed class WallVisual : GrowingView
    {
        protected override bool HasScaffold => false;
        protected override void SetupParts(GameAssets assets) { }
        protected override void Animate(float dt, float power) { }
    }

    /// <summary>Gate: slides open for own units, the warning light blinks meanwhile.</summary>
    public sealed class GateVisual : GrowingView
    {
        const float Slide = 2.2f;
        const float Reach = 7f;

        UnitManager units;
        ModelJoint left, right;
        Material beacon;
        NavMeshObstacle leaf;
        float open, scanTimer;
        bool wanted;

        protected override bool HasScaffold => false;

        protected override void Setup(GameAssets assets, UnitManager unitManager)
        {
            units = unitManager;
            base.Setup(assets, unitManager);
        }

        protected override void SetupParts(GameAssets assets)
        {
            left = Model.Joint("LeafL", transform);
            right = Model.Joint("LeafR", transform);
            beacon = Own(assets.ArtMaterial);
            Model.Renderer("Beacon").sharedMaterial = beacon;
            foreach (NavMeshObstacle obstacle in Building.GetComponentsInChildren<NavMeshObstacle>())
            {
                if (!obstacle.carving) leaf = obstacle;
            }
        }

        protected override void Animate(float dt, float power)
        {
            scanTimer -= dt;
            if (scanTimer <= 0f)
            {
                scanTimer = 0.2f;
                wanted = FriendNear();
            }
            float last = open;
            open = Mathf.MoveTowards(open, wanted ? 1f : 0f, dt / 1.3f);
            float eased = open * open * (3f - 2f * open);
            left.Move(Vector3.left * eased * Slide);
            right.Move(Vector3.right * eased * Slide);
            if (leaf != null) leaf.enabled = open < 0.6f;
            bool moving = !Mathf.Approximately(last, open);
            beacon.SetFloat(GlowId, moving ? (Mathf.Repeat(Time.time * 2.5f, 1f) < 0.5f ? 3.2f : 0.3f) : 0.25f);
        }

        bool FriendNear()
        {
            foreach (Unit unit in units.Units)
            {
                if (unit.Alive && unit.Owner == Building.Colony && Building.EdgeDistance(unit.Position) < Reach) return true;
            }
            return false;
        }
    }

    /// <summary>Gun turret: the head scans the horizon, follows the target, the barrels spin when firing.</summary>
    public sealed class TurretVisual : GrowingView
    {
        static readonly Vector3 MuzzleOffset = new Vector3(0f, 0f, 1.95f);

        Battle battle;
        Turret turret;
        ModelJoint head, gun;
        float yaw, aimYaw, pitch, scanTarget, nextScan, spin, spinSpeed, recoil;

        protected override bool HasScaffold => false;

        protected override void Setup(GameAssets assets, UnitManager units)
        {
            battle = units.Battle;
            base.Setup(assets, units);
        }

        protected override void SetupParts(GameAssets assets)
        {
            Model.Part("Gun").SetParent(Model.Part("Head"), true);
            head = Model.Joint("Head", transform);
            gun = Model.Joint("Gun", transform);
            turret = Building.gameObject.AddComponent<Turret>();
            turret.Initialize(Building, battle);
            turret.Muzzle = () => gun.Transform.position + transform.rotation * Quaternion.Euler(pitch, yaw, 0f) * MuzzleOffset;
            turret.Aimed = () => Mathf.Abs(Mathf.DeltaAngle(yaw, aimYaw)) < 6f;
            turret.Fired += () =>
            {
                recoil = 1f;
                spinSpeed = 900f;
            };
            yaw = Random.Range(-40f, 40f);
        }

        protected override void Animate(float dt, float power)
        {
            ITarget target = turret.Target;
            float wantedPitch;
            if (target != null)
            {
                Vector3 local = transform.InverseTransformPoint(target.Center);
                aimYaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                yaw = Mathf.MoveTowardsAngle(yaw, aimYaw, 160f * dt);
                Vector3 to = target.Center - gun.Transform.position;
                wantedPitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            }
            else if (turret.Powered)
            {
                if (Time.time > nextScan)
                {
                    scanTarget = yaw + Random.Range(-120f, 120f);
                    nextScan = Time.time + Random.Range(2.5f, 6f);
                }
                yaw = Mathf.MoveTowardsAngle(yaw, scanTarget, 35f * dt);
                wantedPitch = Mathf.Sin(Time.time * 0.6f) * 3f - 2f;
            }
            else wantedPitch = 9f; // without power the barrel droops

            pitch = Mathf.MoveTowards(pitch, Mathf.Clamp(wantedPitch, -20f, 10f), 50f * dt);
            spinSpeed = Mathf.MoveTowards(spinSpeed, 0f, 500f * dt);
            spin = Mathf.Repeat(spin + spinSpeed * dt, 360f);
            recoil = Mathf.MoveTowards(recoil, 0f, dt * 7f);
            head.Rotate(Quaternion.Euler(0f, yaw, 0f));
            gun.Rotate(Quaternion.Euler(pitch, 0f, 0f) * Quaternion.Euler(0f, 0f, spin));
            gun.Move(Vector3.back * recoil * 0.12f);
        }
    }
}
