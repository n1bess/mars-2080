using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// The wheeled vehicles of stage 5: Artillery Rover (braces on its rear legs, high-angle howitzer),
    /// Transport Rover (rear ramp swings open when people get in or out), Siege Tank (heavy recoil)
    /// and Mobile Outpost (dish mast turns).
    /// </summary>
    public sealed class WheeledVisual : VehicleView
    {
        ModelJoint turret, gun, ramp, mast;
        ModelJoint[] legs = new ModelJoint[0];
        float turretYaw, aimYaw, gunPitch, recoil, rampOpen, rampUntil, mastYaw;
        int riders;
        float muzzleLength;
        Effects effects;

        public void Initialize(Unit unit, MapData map, GameAssets assets, Effects sharedEffects, Transform selectionRing)
        {
            effects = sharedEffects;
            var model = new ArtModel(assets.ModelOf(unit.Type.Kind), transform, assets.ArtFor(unit.Owner), assets.GlassMaterial, unit.Owner.Faction);
            Wreck = assets.WreckMaterial;
            var body = new System.Collections.Generic.List<string> { "Body" };
            foreach (string part in new[] { "Glass", "Turret", "Leg_BL", "Leg_BR", "Ramp", "WingL", "WingR", "Mast" })
            {
                if (model.Has(part)) body.Add(part);
            }
            Assemble(unit, map, sharedEffects, selectionRing, model, body.ToArray());
            if (model.Has("Turret"))
            {
                model.Part("Gun").SetParent(model.Part("Turret"), true);
                turret = model.Joint("Turret", transform);
                gun = model.Joint("Gun", transform);
            }
            if (model.Has("Leg_BL")) legs = new[] { model.Joint("Leg_BL", transform), model.Joint("Leg_BR", transform) };
            if (model.Has("Ramp")) ramp = model.Joint("Ramp", transform);
            if (model.Has("Mast")) mast = model.Joint("Mast", transform);
            muzzleLength = unit.Type.Kind == UnitKind.ArtilleryRover ? 3.55f : 3.0f;
            if (unit.Fighter != null && gun != null)
            {
                unit.Fighter.Muzzle = () => gun.Transform.position + transform.rotation * Quaternion.Euler(gunPitch, turretYaw, 0f) * Vector3.forward * muzzleLength;
                unit.Fighter.Aimed = () => Mathf.Abs(Mathf.DeltaAngle(turretYaw, aimYaw)) < 5f;
                unit.Fighter.Fired += OnFired;
            }
            LateUpdate();
        }

        void OnFired()
        {
            recoil = 1f;
            // The big guns kick up dust all around the vehicle
            effects.Dust(Unit.Position, 2.2f, 16, 3.2f, 0.4f);
            effects.Smoke(gun.Transform.position + transform.rotation * Quaternion.Euler(gunPitch, turretYaw, 0f) * Vector3.forward * muzzleLength, 1.6f, 0.45f);
        }

        protected override void Animate(float speed, float acceleration, float turnRate, float dt)
        {
            if (turret != null) MoveGun(speed, dt);
            if (legs.Length > 0)
            {
                // Rear legs swing down while the howitzer braces and stay down while it fires
                float brace = Unit.Fighter != null && Unit.Type.Weapon.Windup > 0f ? Unit.Fighter.Ready / Unit.Type.Weapon.Windup : 0f;
                foreach (ModelJoint leg in legs) leg.Rotate(Quaternion.Euler(-55f * Mathf.SmoothStep(0f, 1f, brace), 0f, 0f));
            }
            if (ramp != null) MoveRamp(dt);
            if (mast != null)
            {
                mastYaw = Mathf.Repeat(mastYaw + 25f * dt, 360f);
                mast.Rotate(Quaternion.Euler(0f, mastYaw, 0f));
            }
        }

        void MoveGun(float speed, float dt)
        {
            ITarget target = Unit.Fighter?.Target;
            bool artillery = Unit.Type.Kind == UnitKind.ArtilleryRover;
            float wantedPitch = 0f;
            if (target != null)
            {
                Vector3 local = transform.InverseTransformPoint(target.Center);
                aimYaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                turretYaw = Mathf.MoveTowardsAngle(turretYaw, aimYaw, (artillery ? 45f : 35f) * dt);
                Vector3 to = target.Center - gun.Transform.position;
                float flat = new Vector2(to.x, to.z).magnitude;
                // The howitzer lobs its shells: the barrel rises steeply with distance
                wantedPitch = artillery ? -Mathf.Lerp(18f, 48f, Mathf.InverseLerp(10f, 40f, flat)) : -Mathf.Atan2(to.y, flat) * Mathf.Rad2Deg;
            }
            else turretYaw = Mathf.MoveTowardsAngle(turretYaw, 0f, 30f * dt);
            gunPitch = Mathf.MoveTowards(gunPitch, Mathf.Clamp(wantedPitch, -50f, 8f), 25f * dt);
            recoil = Mathf.MoveTowards(recoil, 0f, dt * 2.2f);
            turret.Rotate(Quaternion.Euler(0f, turretYaw, 0f));
            gun.Rotate(Quaternion.Euler(gunPitch, 0f, 0f));
            gun.Move(Vector3.back * recoil * recoil * 0.45f);
        }

        void MoveRamp(float dt)
        {
            int now = Riding.Riders(UnitManagerOf(), Unit);
            if (now != riders || SomeoneBoarding()) rampUntil = Time.time + 1.6f;
            riders = now;
            float wanted = Time.time < rampUntil ? 1f : 0f;
            rampOpen = Mathf.MoveTowards(rampOpen, wanted, dt * 1.4f);
            ramp.Rotate(Quaternion.Euler(Mathf.SmoothStep(0f, 1f, rampOpen) * 95f, 0f, 0f));
        }

        UnitManager UnitManagerOf() => Unit.GetComponentInParent<UnitManager>();

        bool SomeoneBoarding()
        {
            foreach (Unit person in UnitManagerOf().Units)
            {
                if (person.Boarding == (ITarget)Unit && Vector3.Distance(person.Position, Unit.Position) < 7f) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Security Mech: a four-legged robot dog. Diagonal legs step together, the body sways and breathes,
    /// the head swings the rotary gun onto the target and the barrels spin up before the first shot.
    /// </summary>
    public sealed class MechVisual : UnitView
    {
        const float Stride = 1.25f;
        static readonly string[] Legs = { "FL", "FR", "BL", "BR" };
        static readonly float[] Phase = { 0f, 0.5f, 0.5f, 0f };

        readonly ModelJoint[] uppers = new ModelJoint[4];
        readonly ModelJoint[] lowers = new ModelJoint[4];
        ModelJoint head, turret, gun, barrels;
        Transform chassis;
        Effects effects;
        Material wreck;
        Vector3 facing;
        float gait, headYaw, turretYaw, aimYaw, gunPitch, spin, spinSpeed, bob, walk;

        public void Initialize(Unit unit, MapData map, GameAssets assets, Effects sharedEffects, Transform selectionRing)
        {
            Bind(unit, map, selectionRing);
            effects = sharedEffects;
            wreck = assets.WreckMaterial;
            var model = new ArtModel(assets.ModelOf(UnitKind.SecurityMech), transform, assets.ArtFor(unit.Owner), assets.GlassMaterial, unit.Owner.Faction);
            chassis = new GameObject("Chassis").transform;
            chassis.SetParent(transform, false);
            foreach (string part in new[] { "Body", "Head", "Turret" }) model.Part(part).SetParent(chassis, true);
            model.Part("Gun").SetParent(model.Part("Turret"), true);
            model.Part("Barrels").SetParent(model.Part("Gun"), true);
            for (int i = 0; i < 4; i++)
            {
                model.Part($"Upper_{Legs[i]}").SetParent(chassis, true);
                model.Part($"Lower_{Legs[i]}").SetParent(model.Part($"Upper_{Legs[i]}"), true);
                uppers[i] = model.Joint($"Upper_{Legs[i]}", transform);
                lowers[i] = model.Joint($"Lower_{Legs[i]}", transform);
            }
            head = model.Joint("Head", transform);
            turret = model.Joint("Turret", transform);
            gun = model.Joint("Gun", transform);
            barrels = model.Joint("Barrels", transform);
            facing = unit.transform.forward;
            unit.Fighter.Muzzle = () => barrels.Transform.position + transform.rotation * Quaternion.Euler(gunPitch, turretYaw, 0f) * Vector3.forward * 0.65f;
            unit.Fighter.Aimed = () => Mathf.Abs(Mathf.DeltaAngle(turretYaw, aimYaw)) < 8f;
            unit.Fighter.Fired += () => spinSpeed = Mathf.Max(spinSpeed, 1500f);
            gait = Random.value;
            LateUpdate();
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (!StillAlive())
            {
                Collapse(dt);
                return;
            }
            facing = Unit.transform.forward;
            FollowGround(true, facing, 0f);
            if (dt <= 0f) return;
            float speed = Vector3.Dot(Unit.Velocity, facing);
            walk = Mathf.MoveTowards(walk, Mathf.Clamp01(Mathf.Abs(speed) / 2f), dt * 3f);
            gait = Mathf.Repeat(gait + speed * dt / Stride, 1f);
            for (int i = 0; i < 4; i++) MoveLeg(i);
            // Body: bobs twice per stride while walking, breathes when standing
            bob = walk > 0.05f ? Mathf.Abs(Mathf.Sin(gait * Mathf.PI * 2f)) * 0.06f * walk : Mathf.Sin(Time.time * 1.6f) * 0.012f;
            chassis.localPosition = Vector3.up * bob;
            chassis.localRotation = Quaternion.Euler(Mathf.Sin(gait * Mathf.PI * 4f) * 1.5f * walk, 0f, Mathf.Sin(gait * Mathf.PI * 2f) * 2.5f * walk);
            MoveHead(dt);
        }

        void MoveLeg(int i)
        {
            float t = Mathf.Repeat(gait + Phase[i], 1f);
            // First half: foot on the ground pushing back; second half: lifted and swung forward
            bool swing = t >= 0.5f;
            float u = swing ? (t - 0.5f) * 2f : t * 2f;
            float hip = (swing ? Mathf.Lerp(-18f, 18f, Mathf.SmoothStep(0f, 1f, u)) : Mathf.Lerp(18f, -18f, u)) * walk;
            float lift = swing ? Mathf.Sin(u * Mathf.PI) * 32f * walk : 0f;
            bool front = i < 2;
            uppers[i].Rotate(Quaternion.Euler(-hip - lift * 0.4f, 0f, 0f));
            lowers[i].Rotate(Quaternion.Euler((front ? 1f : -1f) * lift, 0f, 0f));
        }

        /// <summary>The turret on the back swings the gun onto the target; the head looks the same way as far as the neck allows.</summary>
        void MoveHead(float dt)
        {
            ITarget target = Unit.Fighter.Target;
            float wantedPitch = 0f;
            if (target != null)
            {
                Vector3 local = transform.InverseTransformPoint(target.Center);
                aimYaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                turretYaw = Mathf.MoveTowardsAngle(turretYaw, aimYaw, 150f * dt);
                headYaw = Mathf.MoveTowardsAngle(headYaw, Mathf.Clamp(aimYaw, -60f, 60f), 200f * dt);
                Vector3 to = target.Center - gun.Transform.position;
                wantedPitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            }
            else
            {
                // On guard: the head sniffs around, the gun slowly follows
                headYaw = Mathf.MoveTowardsAngle(headYaw, Mathf.Sin(Time.time * 0.5f) * 35f + Mathf.Sin(Time.time * 1.7f) * 8f, 50f * dt);
                turretYaw = Mathf.MoveTowardsAngle(turretYaw, headYaw * 0.6f, 25f * dt);
            }
            gunPitch = Mathf.MoveTowards(gunPitch, Mathf.Clamp(wantedPitch, -25f, 15f), 60f * dt);
            turret.Rotate(Quaternion.Euler(0f, turretYaw, 0f));
            gun.Rotate(Quaternion.Euler(gunPitch, 0f, 0f));
            // Barrels spin up during the windup and keep spinning while firing
            float wanted = Unit.Fighter.Shooting ? 1400f * Mathf.Clamp01(Unit.Fighter.Ready / Mathf.Max(0.01f, Unit.Type.Weapon.Windup)) : 0f;
            spinSpeed = Mathf.MoveTowards(spinSpeed, wanted, (wanted > spinSpeed ? 1800f : 700f) * dt);
            spin = Mathf.Repeat(spin + spinSpeed * dt, 360f);
            head.Rotate(Quaternion.Euler(0f, headYaw, 0f));
            barrels.Rotate(Quaternion.Euler(0f, 0f, spin));
        }

        protected override void OnDeath()
        {
            effects.Explosion(Unit.Center, 1.2f);
            foreach (Renderer part in GetComponentsInChildren<Renderer>()) part.sharedMaterial = wreck;
        }

        void Collapse(float dt)
        {
            // The legs fold and the body sinks onto its belly
            float t = Mathf.Clamp01(DeathAge / 0.9f);
            for (int i = 0; i < 4; i++)
            {
                uppers[i].Rotate(Quaternion.Euler((i < 2 ? -1f : 1f) * 55f * t, 0f, (i % 2 == 0 ? 1f : -1f) * 25f * t));
                lowers[i].Rotate(Quaternion.Euler((i < 2 ? 1f : -1f) * 80f * t, 0f, 0f));
            }
            chassis.localPosition = Vector3.down * 0.75f * t * t;
            if (Random.value < dt * 6f * (1f - Mathf.Clamp01(DeathAge / 20f))) effects.Smoke(Unit.Center, 1f, 0.4f);
            FollowGround(true, facing, 0f);
            Sink(24f, 1.2f, 8f);
        }
    }

    /// <summary>
    /// Drones: hover with a gentle bob, lean into the direction of flight, spin their rotors.
    /// The swarm's eight minis circle their centre and close in when attacking; the cargo drone
    /// shows its crate when loaded; a shot-down drone tumbles to the ground.
    /// </summary>
    public sealed class DroneVisual : UnitView
    {
        ModelJoint[] rotors;
        ModelJoint[] minis;
        Vector3[] miniRest;
        Transform crate, eye, frame;
        Effects effects;
        Material wreck;
        Vector3 facing;
        const float LandedHeight = 0.45f;

        float bobSeed, spin, sparkTimer, fall, rotorSpeed = 2200f;
        Vector3 lean;

        public void Initialize(Unit unit, MapData map, GameAssets assets, Effects sharedEffects, Transform selectionRing)
        {
            Bind(unit, map, selectionRing);
            effects = sharedEffects;
            wreck = assets.WreckMaterial;
            frame = new GameObject("Frame").transform;
            frame.SetParent(transform, false);
            var model = new ArtModel(assets.ModelOf(unit.Type.Kind), frame, assets.ArtFor(unit.Owner), assets.GlassMaterial, unit.Owner.Faction);
            var found = new System.Collections.Generic.List<ModelJoint>();
            for (int i = 1; model.Has($"Rotor_{i}"); i++) found.Add(model.Joint($"Rotor_{i}", frame));
            rotors = found.ToArray();
            found.Clear();
            for (int i = 1; model.Has($"Mini_{i}"); i++) found.Add(model.Joint($"Mini_{i}", frame));
            minis = found.ToArray();
            miniRest = new Vector3[minis.Length];
            for (int i = 0; i < minis.Length; i++) miniRest[i] = minis[i].Transform.localPosition;
            if (model.Has("Crate")) crate = model.Part("Crate");
            if (model.Has("Eye")) eye = model.Part("Eye");
            bobSeed = Random.value * 10f;
            facing = unit.transform.forward;
            if (unit.Fighter != null) unit.Fighter.Muzzle = () => unit.Center + facing * 0.6f + Vector3.down * 0.2f;
            LateUpdate();
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (!StillAlive())
            {
                Tumble(dt);
                return;
            }
            Vector3 velocity = Unit.Velocity;
            if (velocity.sqrMagnitude > 0.3f) facing = Vector3.RotateTowards(facing, new Vector3(velocity.x, 0f, velocity.z), 4f * dt, 0f);
            ITarget target = Unit.Fighter?.Target;
            if (target != null && Unit.Fighter.Shooting) facing = Vector3.RotateTowards(facing, Flat(target.Position - Unit.Position), 5f * dt, 0f);
            // Landed in a storm: on its skids, rotors idling down
            float airborne = Unit.Altitude / Unit.FlightHeight;
            float bob = (Mathf.Sin(Time.time * 1.7f + bobSeed) * 0.18f + Mathf.Sin(Time.time * 2.9f + bobSeed * 2f) * 0.06f) * airborne;
            FollowGround(false, facing, Mathf.Max(LandedHeight, Unit.Altitude) + bob);
            if (dt <= 0f) return;

            // Lean into the flight like a quadcopter
            Vector3 local = transform.InverseTransformDirection(velocity);
            lean = Vector3.Lerp(lean, new Vector3(local.z * 2.2f, 0f, -local.x * 2.2f), 1f - Mathf.Exp(-4f * dt));
            frame.localRotation = Quaternion.Euler(Mathf.Clamp(lean.x, -18f, 18f), 0f, Mathf.Clamp(lean.z, -18f, 18f));
            rotorSpeed = Mathf.MoveTowards(rotorSpeed, airborne > 0.05f ? 2200f : 0f, 900f * dt);
            spin = Mathf.Repeat(spin + rotorSpeed * dt, 360f);
            for (int i = 0; i < rotors.Length; i++) rotors[i].Rotate(Quaternion.Euler(0f, (i % 2 == 0 ? 1f : -1f) * spin, 0f));
            if (minis.Length > 0) Circle(target, dt);
            if (crate != null) crate.gameObject.SetActive(Unit.Worker != null && Unit.Worker.Carrying);
            if (eye != null) eye.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.7f + bobSeed) * 60f, 0f);
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v : Vector3.forward;
        }

        void Circle(ITarget target, float dt)
        {
            bool attacking = target != null && Unit.Fighter.Shooting;
            for (int i = 0; i < minis.Length; i++)
            {
                float speed = attacking ? 2.6f : 0.9f;
                float angle = Time.time * speed + i * Mathf.PI * 2f / minis.Length;
                float radius = attacking ? 0.7f + Mathf.Sin(Time.time * 6f + i) * 0.5f : 1.1f + Mathf.Sin(Time.time * 0.8f + i) * 0.25f;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * radius, miniRest[i].y + Mathf.Sin(Time.time * 2.3f + i * 1.7f) * 0.25f, Mathf.Sin(angle) * radius);
                if (attacking) offset += Vector3.forward * (1.2f + Mathf.Sin(Time.time * 5f + i * 2f) * 0.8f);
                minis[i].Transform.localPosition = offset;
                minis[i].Transform.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
            }
        }

        protected override void OnDeath() => effects.Smoke(Unit.Center, 1f, 0.5f);

        void Tumble(float dt)
        {
            // Falls out of the sky spinning, bursts on the ground and stays as a smoking wreck
            float height = Mathf.Max(0f, Unit.FlightHeight - DeathAge * DeathAge * 6f);
            if (height <= 0f && fall == 0f)
            {
                fall = 1f;
                effects.Explosion(Unit.Position + Vector3.up * 0.3f, 0.9f);
                foreach (Renderer part in GetComponentsInChildren<Renderer>()) part.sharedMaterial = wreck;
            }
            frame.localRotation = Quaternion.Euler(DeathAge * 220f, DeathAge * 140f, 0f);
            if (fall > 0f) frame.localRotation = Quaternion.Euler(25f, 0f, 160f);
            else if (Random.value < dt * 20f) effects.Smoke(Unit.Center, 0.6f, 0.4f);
            FollowGround(false, facing, height + 0.2f);
            Sink(14f, 0.6f, 6f);
        }
    }
}
