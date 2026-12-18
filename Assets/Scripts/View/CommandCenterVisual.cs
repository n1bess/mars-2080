using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// The living Command Center: dish, radar, fans, airlock, window light and steam.
    /// Can show its construction with scaffold and crane in visible steps.
    /// </summary>
    public sealed class CommandCenterVisual : BuildingView
    {
        /// <summary>Construction stage that grows from bottom to top between Start and End.</summary>
        sealed class Stage
        {
            public GameObject Part;
            public Material Material;
            public float Start, End, Bottom, Top, Radius;
        }

        /// <summary>Small part that appears with a swing at a point in time.</summary>
        sealed class Popup
        {
            public ModelJoint Joint;
            public float Start;
        }

        sealed class WindowGroup
        {
            public Material Material;
            public float Glow = 1f, Target = 1f, NextChange, LightsUp;
        }

        sealed class Vent
        {
            public Vector3 Position;
            public float NextBurst, BurstEnds;
        }

        readonly List<Stage> stages = new List<Stage>();
        readonly List<Popup> popups = new List<Popup>();
        readonly List<WindowGroup> windows = new List<WindowGroup>();
        readonly List<Vent> vents = new List<Vent>();
        GameAssets assets;
        IReadOnlyList<Unit> units;
        ModelJoint dish, dishTilt, radar, fan1, fan2, doorLeft, doorRight, craneJib, craneHook;
        GameObject scaffold, crane, glass;
        Material siteMaterial, beaconMaterial;
        float progress = 1f;
        float doorOpen;
        float sparkTimer;

        bool IsBuilding => progress < 1f;

        protected override void Setup(GameAssets gameAssets, UnitManager unitManager)
        {
            assets = gameAssets;
            units = unitManager.Units;
            progress = Building.Progress;
            var model = new ArtModel(assets.ModelOf(BuildingKind.CommandCenter), transform, assets.ArtFor(Building.Colony), assets.GlassMaterial, Building.Colony.Faction);

            AddStage(model, "S1_Foundation", 0.02f, 0.14f, -0.6f, 0.6f, 6.6f);
            AddStage(model, "S2_Hull", 0.14f, 0.42f, 0.4f, 4.4f, 5.1f);
            AddStage(model, "S3_Modules", 0.36f, 0.58f, 0f, 3.5f, 6.4f);
            AddStage(model, "S4_Bridge", 0.56f, 0.76f, 4.2f, 7.1f, 3.6f);
            AddStage(model, "S5_Details", 0.74f, 0.87f, 0.3f, 8.8f, 5.6f);
            glass = model.Part("S3_Glass").gameObject;

            Material building = OwnMaterial();
            dishTilt = model.Joint("DishTilt", transform);
            model.Renderer("DishTilt").sharedMaterial = building;
            dish = AddPopup(model, "Dish", 0.86f, building);
            radar = AddPopup(model, "Radar", 0.89f, building);
            fan1 = AddPopup(model, "Fan1", 0.80f, building);
            fan2 = AddPopup(model, "Fan2", 0.82f, building);
            doorLeft = AddPopup(model, "DoorL", 0.59f, building);
            doorRight = AddPopup(model, "DoorR", 0.61f, building);
            beaconMaterial = OwnMaterial();
            AddPopup(model, "Beacons", 0.91f, beaconMaterial);

            for (int i = 0; i < 3; i++)
            {
                var group = new WindowGroup { Material = OwnMaterial(), LightsUp = 0.92f + i * 0.02f, NextChange = Time.time + 5f + i * 4f };
                windows.Add(group);
                AddPopup(model, "Windows" + "ABC"[i], 0.44f + i * 0.03f, group.Material);
            }

            siteMaterial = OwnMaterial();
            foreach (string part in new[] { "Scaffold", "Crane", "CraneJib", "CraneHook" }) model.Renderer(part).sharedMaterial = siteMaterial;
            scaffold = model.Part("Scaffold").gameObject;
            crane = model.Part("Crane").gameObject;
            craneHook = model.Joint("CraneHook", transform);
            craneJib = model.Joint("CraneJib", transform);

            // Position of the steam valves as in Art/build_command_center.py
            foreach (float angle in new[] { 67.5f, 202.5f, 292.5f })
            {
                Vector3 outward = Quaternion.Euler(0f, -angle, 0f) * Vector3.forward;
                vents.Add(new Vent { Position = outward * 4.2f + Vector3.up * 4.4f, NextBurst = Time.time + Random.Range(1f, 5f) });
            }
            ApplyProgress();
        }

        Material OwnMaterial() => Own(assets.ArtMaterial);

        void AddStage(ArtModel model, string part, float start, float end, float bottom, float top, float radius)
        {
            Material material = OwnMaterial();
            model.Renderer(part).sharedMaterial = material;
            stages.Add(new Stage { Part = model.Part(part).gameObject, Material = material, Start = start, End = end, Bottom = bottom, Top = top, Radius = radius });
        }

        ModelJoint AddPopup(ArtModel model, string part, float start, Material material)
        {
            ModelJoint joint = model.Joint(part, transform);
            model.Renderer(part).sharedMaterial = material;
            popups.Add(new Popup { Joint = joint, Start = start });
            return joint;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (IsBuilding)
            {
                progress = Building.Progress;
                ApplyProgress();
                MoveCrane();
                if (Building.BuilderCount > 0) ThrowSparks(dt);
                if (!IsBuilding) Effects.Dust(transform.position, 4f, 24, 8f, 0.2f);
            }
            MoveMachines();
            MoveDoors(dt);
            foreach (WindowGroup group in windows) Flicker(group, dt);
            if (progress < 0.9f) return;
            foreach (Vent vent in vents) Blow(vent, dt);
        }

        // ---- Construction ----

        void ApplyProgress()
        {
            float ground = transform.position.y;
            foreach (Stage stage in stages)
            {
                float t = Mathf.InverseLerp(stage.Start, stage.End, progress);
                stage.Part.SetActive(t > 0f);
                stage.Material.SetFloat(CutId, t >= 1f ? Uncut : ground + Mathf.Lerp(stage.Bottom, stage.Top, t));
                stage.Material.SetFloat(CullId, t >= 1f ? 2f : 0f);
            }
            foreach (Popup popup in popups) popup.Joint.Scale(Pop(Mathf.InverseLerp(popup.Start, popup.Start + 0.035f, progress)));
            glass.SetActive(progress > 0.6f);

            // Scaffold and crane grow up at the start and disappear at the end
            float height = Mathf.Min(Mathf.InverseLerp(0f, 0.09f, progress), Mathf.InverseLerp(1f, 0.93f, progress));
            scaffold.SetActive(IsBuilding);
            crane.SetActive(IsBuilding);
            siteMaterial.SetFloat(CutId, height >= 1f ? Uncut : ground + height * 14.5f);
        }

        /// <summary>Short overshoot, so parts snap into place with a swing.</summary>
        static float Pop(float t)
        {
            if (t <= 0f || t >= 1f) return Mathf.Clamp01(t);
            float s = t - 1f;
            return 1f + 2.7f * s * s * s + 1.7f * s * s;
        }

        void MoveCrane()
        {
            float time = Time.time;
            // 45 degrees points from the crane's spot to the building centre
            craneJib.Rotate(Quaternion.Euler(0f, 45f + Mathf.Sin(time * 0.42f) * 42f + Mathf.Sin(time * 0.19f) * 16f, 0f));
            craneHook.Move(new Vector3(0f, Mathf.Sin(time * 0.6f) * 0.5f + 0.5f, Mathf.Sin(time * 0.31f) * 1.6f));
        }

        void ThrowSparks(float dt)
        {
            sparkTimer -= dt;
            if (sparkTimer > 0f) return;
            sparkTimer = 0.045f;
            foreach (Stage stage in stages)
            {
                float t = Mathf.InverseLerp(stage.Start, stage.End, progress);
                if (t <= 0f || t >= 1f) continue;
                // Two welding points travel along the glowing edge
                for (int i = 0; i < 2; i++)
                {
                    Vector3 outward = transform.rotation * Quaternion.Euler(0f, Time.time * 35f + i * 180f + stage.Radius * 40f, 0f) * Vector3.forward;
                    Vector3 point = transform.position + outward * stage.Radius + Vector3.up * Mathf.Lerp(stage.Bottom, stage.Top, t);
                    Effects.Sparks(point, outward + Vector3.up * 0.4f, 2);
                }
            }
        }

        // ---- Daily life ----

        void MoveMachines()
        {
            float time = Time.time;
            dish.Rotate(Quaternion.Euler(0f, time * 9f, 0f));
            dishTilt.Rotate(Quaternion.Euler(-28f + Mathf.Sin(time * 0.21f) * 14f, 0f, 0f));
            radar.Rotate(Quaternion.Euler(0f, time * 110f, 0f));
            fan1.Rotate(Quaternion.Euler(0f, time * 420f, 0f));
            fan2.Rotate(Quaternion.Euler(0f, time * -370f, 0f));
            float blink = Mathf.Repeat(time, 1.6f);
            bool lit = blink < 0.12f || (blink > 0.24f && blink < 0.36f);
            beaconMaterial.SetFloat(GlowId, lit ? 1.6f : 0.12f);
        }

        void MoveDoors(float dt)
        {
            float before = doorOpen;
            doorOpen = Mathf.MoveTowards(doorOpen, SomeoneAtEntrance() ? 1f : 0f, dt * 1.5f);
            float slide = Mathf.SmoothStep(0f, 1.02f, doorOpen);
            doorLeft.Move(Vector3.left * slide);
            doorRight.Move(Vector3.right * slide);
            if (doorOpen <= before || doorOpen > 0.5f) return;

            // On opening, air escapes from the airlock
            for (int side = -1; side <= 1; side += 2)
            {
                Effects.Steam(transform.TransformPoint(new Vector3(side * 0.95f, 0.7f, 7.4f)),
                    transform.TransformDirection(new Vector3(-side * 0.6f, 0.3f, 1.8f)), 0.6f);
            }
        }

        bool SomeoneAtEntrance()
        {
            if (units == null || progress < 0.95f) return false;
            Vector3 entrance = transform.TransformPoint(new Vector3(0f, 0f, 9.6f));
            foreach (Unit unit in units)
            {
                if (unit.Type.IsPerson && (unit.Position - entrance).sqrMagnitude < 16f) return true;
            }
            return false;
        }

        void Flicker(WindowGroup group, float dt)
        {
            if (Time.time > group.NextChange)
            {
                // Now and then the light goes out in one wing, mostly it stays on
                group.Target = Random.value < 0.3f ? 0.12f : Random.Range(0.85f, 1.15f);
                group.NextChange = Time.time + Random.Range(6f, 18f);
            }
            group.Glow = Mathf.MoveTowards(group.Glow, progress < group.LightsUp ? 0.03f : group.Target, dt * 4f);
            bool starting = IsBuilding && progress >= group.LightsUp && progress < group.LightsUp + 0.02f;
            group.Material.SetFloat(GlowId, (starting && Random.value < 0.4f ? 0.1f : group.Glow) * Mathf.Max(0.05f, Building.Light));
        }

        void Blow(Vent vent, float dt)
        {
            if (Time.time > vent.NextBurst)
            {
                vent.BurstEnds = Time.time + Random.Range(0.8f, 2.2f);
                vent.NextBurst = vent.BurstEnds + Random.Range(3f, 9f);
            }
            if (Time.time > vent.BurstEnds || Random.value > dt * 26f) return;
            Effects.Steam(transform.TransformPoint(vent.Position), new Vector3(0.5f, 2.1f, 0.2f), 0.85f);
        }
    }
}
