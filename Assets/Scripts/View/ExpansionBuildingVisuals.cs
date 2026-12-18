using UnityEngine;

namespace MarsGame
{
    /// <summary>Building without moving parts (Minefield); it only grows and collapses.</summary>
    public sealed class StaticVisual : GrowingView
    {
        protected override bool HasScaffold => Building.Type.Kind != BuildingKind.Minefield;

        protected override void SetupParts(GameAssets assets) { }

        protected override void Animate(float dt, float power) { }
    }

    /// <summary>Reactor: the cooling fan turns with the load and the tower breathes warm haze.</summary>
    public sealed class ReactorVisual : GrowingView
    {
        ModelJoint fan;
        float angle, speed, haze;

        protected override void SetupParts(GameAssets assets) => fan = Model.Joint("Fan", transform);

        protected override void Animate(float dt, float power)
        {
            speed = Mathf.MoveTowards(speed, 420f * Mathf.Max(0.15f, power), 120f * dt);
            angle = Mathf.Repeat(angle + speed * dt, 360f);
            fan.Rotate(Quaternion.Euler(0f, angle, 0f));
            haze -= dt;
            if (haze > 0f) return;
            haze = Random.Range(0.25f, 0.6f);
            Effects.Steam(fan.Transform.position + Vector3.up * 0.3f, new Vector3(Random.Range(-0.2f, 0.2f), 1.6f, Random.Range(-0.2f, 0.2f)), 0.5f);
        }
    }

    /// <summary>Geothermal Plant: the turbine wheel spins and the stack blows a steady plume of vent steam.</summary>
    public sealed class GeothermalVisual : GrowingView
    {
        static readonly Vector3 Stack = new Vector3(0.9f, 6.6f, -2.6f);

        ModelJoint turbine;
        float angle, puff, burst;

        protected override void SetupParts(GameAssets assets) => turbine = Model.Joint("Turbine", transform);

        protected override void Animate(float dt, float power)
        {
            angle = Mathf.Repeat(angle + 300f * power * dt, 360f);
            turbine.Rotate(Quaternion.Euler(0f, 0f, angle));
            puff -= dt;
            if (puff > 0f) return;
            // Every few seconds the vent breathes harder and the plume swells
            burst = Mathf.Repeat(Time.time + Building.Position.x, 9f) < 2f ? 1.6f : 1f;
            puff = Random.Range(0.05f, 0.14f) / burst;
            Effects.Steam(transform.TransformPoint(Stack), new Vector3(Random.Range(-0.3f, 0.5f), 2.4f * burst, Random.Range(-0.3f, 0.3f)), 0.7f * burst);
        }
    }

    /// <summary>Supply Pad: the capsule launches on an order, disappears into the sky and comes down on retro jets.</summary>
    public sealed class SupplyPadVisual : GrowingView
    {
        const float Launch = 0.12f, Return = 0.8f, Height = 90f;

        Transform capsule;
        ModelJoint lift;
        SupplyPadTrade trade;
        float flame;

        protected override void SetupParts(GameAssets assets)
        {
            capsule = Model.Part("Capsule");
            lift = Model.Joint("Capsule", transform);
        }

        protected override void Animate(float dt, float power)
        {
            // The trade logic is added to the building after its view
            if (trade == null)
            {
                trade = Building.GetComponent<SupplyPadTrade>();
                if (trade == null) return;
                trade.Landed += () => Effects.Dust(Building.Position, 2.4f, 26, 4f, 0.45f);
            }
            if (!trade.Ordered.HasValue)
            {
                capsule.gameObject.SetActive(true);
                lift.Move(Vector3.zero);
                return;
            }
            float flight = trade.Flight;
            float height;
            if (flight < Launch)
            {
                float t = flight / Launch;
                height = t * t * Height;
            }
            else if (flight > Return)
            {
                // Falls fast at first, brakes hard on its jets just above the pad
                float t = 1f - (flight - Return) / (1f - Return);
                height = Mathf.Pow(t, 1.8f) * Height;
            }
            else height = Height * 2f;
            capsule.gameObject.SetActive(height < Height * 1.5f);
            lift.Move(Vector3.up * height);
            if (height >= Height * 1.5f) return;
            flame -= dt;
            if (flame > 0f) return;
            flame = 0.03f;
            Vector3 nozzle = capsule.position + Vector3.down * 0.2f;
            Effects.RocketTrail(nozzle, Vector3.down * 0.6f);
            if (height < 6f) Effects.Dust(Building.Position, 1.4f, 3, 3f, 0.3f);
        }
    }

    /// <summary>Drone Hangar: the roof hatches swing open for a drone leaving or coming home.</summary>
    public sealed class HangarVisual : GrowingView
    {
        ModelJoint left, right;
        UnitManager units;
        float open, scan;
        bool wanted;

        protected override bool HasScaffold => true;

        protected override void Setup(GameAssets assets, UnitManager unitManager)
        {
            units = unitManager;
            base.Setup(assets, unitManager);
        }

        protected override void SetupParts(GameAssets assets)
        {
            left = Model.Joint("HatchL", transform);
            right = Model.Joint("HatchR", transform);
        }

        protected override void Animate(float dt, float power)
        {
            scan -= dt;
            if (scan <= 0f)
            {
                scan = 0.25f;
                wanted = (Building.Queue.Count > 0 && Building.TrainingProgress > 0.85f) || DroneNear();
            }
            open = Mathf.MoveTowards(open, wanted ? 1f : 0f, dt / 1.6f);
            float eased = open * open * (3f - 2f * open);
            left.Rotate(Quaternion.Euler(0f, 0f, -105f * eased));
            right.Rotate(Quaternion.Euler(0f, 0f, 105f * eased));
        }

        bool DroneNear()
        {
            foreach (Unit unit in units.Units)
            {
                if (unit.Alive && unit.Type.Flies && unit.Owner == Building.Colony && Building.EdgeDistance(unit.Position) < 3f) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Repair Bay: the gantry crane rolls along its rails and the trolley along the beam until the welding arm hangs
    /// over the vehicle being repaired; the arm turns and throws sparks. Idle, the crane parks by the workshop.
    /// </summary>
    public sealed class RepairBayVisual : GrowingView
    {
        // How far the crane and trolley travel from the pad centre, and the torch below the arm pivot (model metres)
        const float Along = 2.1f, Across = 2.7f, Park = -1.5f;
        static readonly Vector3 Torch = new Vector3(0f, -3.0f, 0.6f);

        ModelJoint gantry, trolley, arm;
        float padZ, along, across, spin, spark;

        protected override void SetupParts(GameAssets assets)
        {
            gantry = Model.Joint("Gantry", transform);
            trolley = Model.Joint("Trolley", transform);
            arm = Model.Joint("Arm", transform);
            padZ = transform.InverseTransformPoint(gantry.Transform.position).z;
        }

        protected override void Animate(float dt, float power)
        {
            bool working = Time.time - Building.Caring < 0.6f && power > 0f;
            float wantAlong = Park, wantAcross = Mathf.Sin(Time.time * 0.2f) * 0.6f;
            if (working)
            {
                Vector3 local = transform.InverseTransformPoint(Building.CarePoint);
                wantAlong = Mathf.Clamp(local.z - padZ, -Along, Along);
                wantAcross = Mathf.Clamp(local.x, -Across, Across);
            }
            float pace = Mathf.Max(0.3f, power);
            along = Mathf.MoveTowards(along, wantAlong, (working ? 1.6f : 0.5f) * pace * dt);
            across = Mathf.MoveTowards(across, wantAcross, (working ? 1.8f : 0.4f) * pace * dt);
            spin = Mathf.Repeat(spin + (working ? 150f : 14f) * dt, 360f);
            gantry.Move(new Vector3(0f, 0f, along));
            trolley.Move(new Vector3(across, 0f, along));
            arm.Move(new Vector3(across, 0f, along));
            arm.Rotate(Quaternion.Euler(0f, spin, 0f));

            // Sparks only once the arm is over the vehicle
            if (!working || Mathf.Abs(along - wantAlong) > 0.3f || Mathf.Abs(across - wantAcross) > 0.3f) return;
            spark -= dt;
            if (spark > 0f) return;
            spark = Random.Range(0.05f, 0.16f);
            Vector3 tip = arm.Transform.position + transform.rotation * (Quaternion.Euler(0f, spin, 0f) * Torch) * transform.lossyScale.y;
            Effects.Sparks(tip, Vector3.down, 6);
        }
    }

    /// <summary>Med Bay: the beacon on the ward turns, faster while somebody is being treated.</summary>
    public sealed class MedBayVisual : GrowingView
    {
        ModelJoint beacon;
        float angle, speed;

        protected override void SetupParts(GameAssets assets) => beacon = Model.Joint("Beacon", transform);

        protected override void Animate(float dt, float power)
        {
            bool working = Time.time - Building.Caring < 0.6f;
            speed = Mathf.MoveTowards(speed, (working ? 360f : 60f) * Mathf.Max(0.2f, power), 240f * dt);
            angle = Mathf.Repeat(angle + speed * dt, 360f);
            beacon.Rotate(Quaternion.Euler(0f, angle, 0f));
        }
    }

    /// <summary>Missile Turret: the head tracks the target, the launcher tilts up and the two pods fire in turn.</summary>
    public sealed class MissileTurretVisual : GrowingView
    {
        Battle battle;
        Turret turret;
        ModelJoint head, launcher;
        float yaw, aimYaw, pitch, kick, nextScan, scanTarget;
        int pod;

        protected override bool HasScaffold => false;

        protected override void Setup(GameAssets assets, UnitManager units)
        {
            battle = units.Battle;
            base.Setup(assets, units);
        }

        protected override void SetupParts(GameAssets assets)
        {
            Model.Part("Launcher").SetParent(Model.Part("Head"), true);
            head = Model.Joint("Head", transform);
            launcher = Model.Joint("Launcher", transform);
            turret = Building.gameObject.AddComponent<Turret>();
            turret.Initialize(Building, battle);
            turret.Muzzle = () => launcher.Transform.position + transform.rotation * Quaternion.Euler(pitch, yaw, 0f) * new Vector3(pod == 0 ? 0.48f : -0.48f, 0f, 0.95f);
            turret.Aimed = () => Mathf.Abs(Mathf.DeltaAngle(yaw, aimYaw)) < 8f;
            turret.Fired += () =>
            {
                kick = 1f;
                Effects.Smoke(turret.Muzzle(), 0.8f, 0.4f);
                pod = 1 - pod;
            };
            yaw = Random.Range(-40f, 40f);
        }

        protected override void Animate(float dt, float power)
        {
            ITarget target = turret.Target;
            float wantedPitch = 0f;
            if (target != null)
            {
                Vector3 local = transform.InverseTransformPoint(target.Center);
                aimYaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                yaw = Mathf.MoveTowardsAngle(yaw, aimYaw, 120f * dt);
                // Missiles leave upwards, and climb more against flyers
                wantedPitch = target is Unit unit && unit.Type.Flies ? -30f : -12f;
            }
            else if (turret.Powered)
            {
                if (Time.time > nextScan)
                {
                    scanTarget = yaw + Random.Range(-100f, 100f);
                    nextScan = Time.time + Random.Range(3f, 7f);
                }
                yaw = Mathf.MoveTowardsAngle(yaw, scanTarget, 30f * dt);
                wantedPitch = -18f + Mathf.Sin(Time.time * 0.4f) * 6f;
            }
            else wantedPitch = 6f;
            pitch = Mathf.MoveTowards(pitch, wantedPitch, 40f * dt);
            kick = Mathf.MoveTowards(kick, 0f, dt * 3f);
            head.Rotate(Quaternion.Euler(0f, yaw, 0f));
            launcher.Rotate(Quaternion.Euler(pitch, 0f, 0f));
            launcher.Move(Vector3.back * kick * 0.12f);
        }
    }

    /// <summary>Sensor Mast: the radar turns steadily while powered.</summary>
    public sealed class SensorVisual : GrowingView
    {
        ModelJoint radar;
        float angle, speed;

        protected override bool HasScaffold => false;

        protected override void SetupParts(GameAssets assets) => radar = Model.Joint("Radar", transform);

        protected override void Animate(float dt, float power)
        {
            speed = Mathf.MoveTowards(speed, 70f * power, 30f * dt);
            angle = Mathf.Repeat(angle + speed * dt, 360f);
            radar.Rotate(Quaternion.Euler(0f, angle, 0f));
        }
    }

    /// <summary>Shelter: the round roof hatch lifts and turns aside when people get in or out.</summary>
    public sealed class ShelterVisual : GrowingView
    {
        ModelJoint hatch;
        UnitManager units;
        int riders;
        float open, until;

        protected override void Setup(GameAssets assets, UnitManager unitManager)
        {
            units = unitManager;
            base.Setup(assets, unitManager);
        }

        protected override void SetupParts(GameAssets assets) => hatch = Model.Joint("Hatch", transform);

        protected override void Animate(float dt, float power)
        {
            int now = Riding.Riders(units, Building);
            if (now != riders) until = Time.time + 1.8f;
            riders = now;
            open = Mathf.MoveTowards(open, Time.time < until ? 1f : 0f, dt * 1.5f);
            float eased = open * open * (3f - 2f * open);
            hatch.Move(Vector3.up * eased * 0.2f + Vector3.right * Mathf.Clamp01(eased * 2f - 1f) * 0.9f);
        }
    }

    /// <summary>Forward Base: unfolds from its travel form (solar wings fold out, the dish rises), then the dish scans.</summary>
    public sealed class ForwardBaseVisual : GrowingView
    {
        const float UnfoldSeconds = 3f;

        ModelJoint left, right, mast;
        float scan;

        protected override bool HasScaffold => false;

        protected override void SetupParts(GameAssets assets)
        {
            left = Model.Joint("WingL", transform);
            right = Model.Joint("WingR", transform);
            mast = Model.Joint("Mast", transform);
        }

        protected override void Animate(float dt, float power)
        {
            float wings = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Age / UnfoldSeconds));
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Age - UnfoldSeconds * 0.6f) / 1.2f));
            left.Rotate(Quaternion.Euler(0f, 0f, -170f * (1f - wings)));
            right.Rotate(Quaternion.Euler(0f, 0f, 170f * (1f - wings)));
            scan = Mathf.Repeat(scan + 18f * rise * dt, 360f);
            mast.Move(Vector3.down * 1.3f * (1f - rise));
            mast.Rotate(Quaternion.Euler(0f, scan, 0f));
        }
    }
}
