using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Combat Rover: the turret follows the target, the two barrels fire alternately and recoil one by one,
    /// when standing the turret calmly turns left and right, the radio antenna springs back.
    /// </summary>
    public sealed class CombatRoverVisual : VehicleView
    {
        // Muzzle: a good 1.7 m in front of the barrel's pivot
        static readonly Vector3 MuzzleOffset = new Vector3(0f, 0f, 1.75f);

        ModelJoint turret, antenna;
        readonly ModelJoint[] guns = new ModelJoint[2];
        readonly float[] recoil = new float[2];
        Spring antennaPitch, antennaRoll;
        float turretYaw, turretTarget, aimYaw, gunPitch, nextScan;
        int nextGun;

        public void Initialize(Unit unit, MapData map, GameAssets assets, Effects effects, Transform selectionRing)
        {
            var model = new ArtModel(assets.CombatRoverModel, transform, assets.ArtFor(unit.Owner), assets.GlassMaterial, unit.Owner.Faction);
            Wreck = assets.WreckMaterial;
            Assemble(unit, map, effects, selectionRing, model, "Body", "Turret", "Antenna");
            model.Part("GunL").SetParent(model.Part("Turret"), true);
            model.Part("GunR").SetParent(model.Part("Turret"), true);
            turret = model.Joint("Turret", transform);
            guns[0] = model.Joint("GunL", transform);
            guns[1] = model.Joint("GunR", transform);
            antenna = model.Joint("Antenna", transform);
            nextScan = Time.time + Random.Range(1f, 4f);

            unit.Fighter.Muzzle = () => guns[nextGun].Transform.position + transform.rotation * Quaternion.Euler(gunPitch, turretYaw, 0f) * MuzzleOffset;
            unit.Fighter.Aimed = () => Mathf.Abs(Mathf.DeltaAngle(turretYaw, aimYaw)) < 6f;
            unit.Fighter.Fired += () =>
            {
                recoil[nextGun] = 1f;
                nextGun = 1 - nextGun;
            };
            LateUpdate();
        }

        protected override void Animate(float speed, float acceleration, float turnRate, float dt)
        {
            MoveTurret(speed, dt);
            antennaPitch.Step(-acceleration * 2f - speed * 1.1f, 60f, 2.2f, dt);
            antennaRoll.Step(turnRate * speed * 0.025f + Mathf.Sin(Time.time * 1.3f) * 1.5f, 60f, 2.2f, dt);
            antenna.Rotate(Quaternion.Euler(antennaPitch.Value, 0f, antennaRoll.Value));
        }

        void MoveTurret(float speed, float dt)
        {
            ITarget target = Unit.Fighter.Target;
            float wantedPitch = 0f;
            if (target != null)
            {
                Vector3 local = transform.InverseTransformPoint(target.Center);
                aimYaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                turretYaw = Mathf.MoveTowardsAngle(turretYaw, aimYaw, 95f * dt);
                // Barrels rise and fall towards the target
                Vector3 from = turret.Transform.position;
                Vector3 to = target.Center - from;
                wantedPitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            }
            else
            {
                if (Mathf.Abs(speed) > 1f) turretTarget = 0f;
                else if (Time.time > nextScan)
                {
                    turretTarget = Random.Range(-100f, 100f);
                    nextScan = Time.time + Random.Range(3f, 8f);
                }
                float wanted = Mathf.LerpAngle(turretYaw, turretTarget, 1f - Mathf.Exp(-2.5f * dt));
                turretYaw = Mathf.MoveTowardsAngle(turretYaw, wanted, 50f * dt);
                wantedPitch = Mathf.Sin(Time.time * 0.4f) * 1.5f;
            }
            gunPitch = Mathf.MoveTowards(gunPitch, Mathf.Clamp(wantedPitch, -18f, 8f), 40f * dt);
            turret.Rotate(Quaternion.Euler(0f, turretYaw, 0f));
            for (int i = 0; i < 2; i++)
            {
                recoil[i] = Mathf.MoveTowards(recoil[i], 0f, dt * 4f);
                guns[i].Rotate(Quaternion.Euler(gunPitch, 0f, 0f));
                guns[i].Move(Vector3.back * (recoil[i] * recoil[i] * 0.28f));
            }
        }
    }
}
