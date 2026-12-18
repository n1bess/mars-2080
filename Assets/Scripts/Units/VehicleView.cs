using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Shared chassis: six wheels follow the ground individually, the body is sprung,
    /// front and rear wheels steer, tracks remain behind the tyres.
    /// </summary>
    public abstract class VehicleView : UnitView
    {
        const float WheelRadius = 0.6f;
        const float MaxTravel = 0.3f;

        sealed class Wheel
        {
            public ModelJoint Hub;
            public ModelJoint Arm;
            public Vector3 Rest;
            public float Steering;
            public float Side;
            public bool LeavesTrack;
            public Spring Travel;
            public Vector3? LastMark;
            public Vector3 LastSide;
        }

        readonly Wheel[] wheels = new Wheel[6];
        Spring heave, pitch, roll;
        float spin, steer, trackLength, lastSpeed;
        Vector3 lastForward;

        protected Effects Effects { get; private set; }

        /// <summary>Charred surface for the wreck.</summary>
        protected Material Wreck { get; set; }

        /// <summary>Sprung body, carries all parts except the wheels.</summary>
        protected Transform Chassis { get; private set; }

        protected void Assemble(Unit unit, MapData map, Effects effects, Transform selectionRing, ArtModel model, params string[] bodyParts)
        {
            Bind(unit, map, selectionRing);
            Effects = effects;
            Chassis = new GameObject("Chassis").transform;
            Chassis.SetParent(transform, false);
            foreach (string part in bodyParts) model.Part(part).SetParent(Chassis, true);
            // Vehicle Plating I and II show as extra armour plates on the body
            for (int level = 1; level <= 2; level++)
            {
                if (!model.Has($"Upg_Plating{level}")) continue;
                Transform plates = model.Part($"Upg_Plating{level}");
                plates.SetParent(Chassis, true);
                plating[level - 1] = plates.gameObject;
                plates.gameObject.SetActive(false);
            }

            int index = 0;
            foreach ((string axle, float steering) in new[] { ("F", 1f), ("M", 0f), ("B", -0.7f) })
            {
                foreach (string side in new[] { "L", "R" })
                {
                    ModelJoint hub = model.Joint($"Wheel_{axle}{side}", transform);
                    wheels[index++] = new Wheel
                    {
                        Hub = hub,
                        Arm = model.Joint($"Arm_{axle}{side}", transform),
                        Rest = transform.InverseTransformPoint(hub.Transform.position),
                        Steering = steering,
                        Side = side == "L" ? -1f : 1f,
                        LeavesTrack = axle == "B"
                    };
                }
            }
            lastForward = unit.transform.forward;
        }

        readonly GameObject[] plating = new GameObject[2];

        void ShowPlating()
        {
            int level = Unit.Owner.Research.PlatingLevel;
            for (int i = 0; i < 2; i++)
            {
                if (plating[i] != null && plating[i].activeSelf != level > i) plating[i].SetActive(level > i);
            }
        }

        protected abstract void Animate(float speed, float acceleration, float turnRate, float dt);

        protected override void OnDeath()
        {
            Effects.Explosion(Unit.Center, 1.6f);
            foreach (Renderer part in GetComponentsInChildren<Renderer>())
            {
                if (part.name.EndsWith("Glass")) part.enabled = false;
                else if (Wreck != null) part.sharedMaterial = Wreck;
            }
            heave.Velocity += 2.5f;
            pitch.Velocity += Random.Range(-60f, 60f);
            roll.Velocity += Random.Range(-80f, 80f);
        }

        /// <summary>The wreck smokes and glows until it sinks into the sand.</summary>
        void Burn(float dt)
        {
            heave.Step(0f, 60f, 4f, dt);
            pitch.Step(-3f, 60f, 4f, dt);
            roll.Step(4f, 60f, 4f, dt);
            Chassis.localPosition = Vector3.up * heave.Value;
            Chassis.localRotation = Quaternion.Euler(pitch.Value, 0f, roll.Value);
            float heat = 1f - Mathf.Clamp01(DeathAge / 26f);
            if (Random.value < dt * (3f + heat * 14f)) Effects.Smoke(Unit.Center + Vector3.up * 0.6f + Random.insideUnitSphere * 0.6f, 1.2f + heat, 0.55f * (0.4f + heat));
            if (heat > 0.6f && Random.value < dt * 10f) Effects.Embers(Unit.Center + Random.insideUnitSphere * 0.8f);
            Sink(28f, 1.4f, 8f);
        }

        protected void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (!StillAlive())
            {
                if (dt > 0f) Burn(dt);
                return;
            }
            Vector3 forward = Unit.transform.forward;
            FollowGround(true, forward, 0f);
            ShowPlating();
            if (dt <= 0f) return;

            float speed = Vector3.Dot(Unit.Velocity, forward);
            float acceleration = Mathf.Clamp((speed - lastSpeed) / dt, -14f, 14f);
            float turnRate = Vector3.SignedAngle(lastForward, forward, Vector3.up) / dt;
            lastSpeed = speed;
            lastForward = forward;

            spin = Mathf.Repeat(spin + speed / WheelRadius * Mathf.Rad2Deg * dt, 360f);
            steer = Mathf.Lerp(steer, Mathf.Clamp(turnRate * 0.45f, -28f, 28f), 1f - Mathf.Exp(-9f * dt));

            MoveWheels(speed, dt);
            MoveChassis(speed, acceleration, turnRate, dt);
            Animate(speed, acceleration, turnRate, dt);
        }

        void MoveWheels(float speed, float dt)
        {
            foreach (Wheel wheel in wheels)
            {
                Vector3 contact = transform.TransformPoint(new Vector3(wheel.Rest.x, 0f, wheel.Rest.z));
                float ground = Mathf.Clamp(Map.HeightAt(contact.x, contact.z) - contact.y, -MaxTravel, MaxTravel);
                // Small bumps the height grid does not know about
                float bump = (Mathf.PerlinNoise(contact.x * 1.3f, contact.z * 1.3f) - 0.5f) * 0.11f * Mathf.Clamp01(Mathf.Abs(speed) / 4f);
                float travel = wheel.Travel.Step(ground + bump, 420f, 26f, dt);

                wheel.Hub.Move(Vector3.up * travel);
                wheel.Hub.Rotate(Quaternion.AngleAxis(steer * wheel.Steering, Vector3.up) * Quaternion.AngleAxis(spin, Vector3.right));
                wheel.Arm.Rotate(Quaternion.AngleAxis(Mathf.Atan2(travel, 0.5f) * Mathf.Rad2Deg * wheel.Side, Vector3.forward));
                if (wheel.LeavesTrack) LeaveTrack(wheel, contact);
            }
        }

        void LeaveTrack(Wheel wheel, Vector3 contact)
        {
            Vector3 side = transform.right * 0.21f;
            if (wheel.LastMark is Vector3 last)
            {
                float length = Vector3.Distance(contact, last);
                if (length < 0.4f) return;
                if (length < 3f) Effects.Marks.Track(last, contact, wheel.LastSide, side, trackLength, length);
                if (wheel.Side > 0f) trackLength = Mathf.Repeat(trackLength + length, 1000f);
            }
            wheel.LastMark = contact;
            wheel.LastSide = side;
        }

        void MoveChassis(float speed, float acceleration, float turnRate, float dt)
        {
            float height = 0f, frontMinusBack = 0f, rightMinusLeft = 0f;
            foreach (Wheel wheel in wheels)
            {
                height += wheel.Travel.Value / 6f;
                if (wheel.Steering != 0f) frontMinusBack += wheel.Travel.Value * Mathf.Sign(wheel.Rest.z) * 0.25f;
                rightMinusLeft += wheel.Travel.Value * wheel.Side / 6f;
            }
            float engineHum = Mathf.Sin(Time.time * 47f) * 0.0025f;
            heave.Step(height, 130f, 9f, dt);
            pitch.Step(-frontMinusBack * 22f - acceleration * 0.42f, 85f, 7f, dt);
            roll.Step(rightMinusLeft * 34f + turnRate * speed * 0.006f, 85f, 7f, dt);
            Chassis.localPosition = Vector3.up * (heave.Value + engineHum);
            Chassis.localRotation = Quaternion.Euler(pitch.Value, 0f, roll.Value);
        }
    }
}
