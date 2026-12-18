using UnityEngine;

namespace MarsGame
{
    /// <summary>Scout Rover: the turret scans the horizon, the dish turns, the antenna bobs.</summary>
    public sealed class RoverVisual : VehicleView
    {
        // The barrel points forward in the model; the muzzle lies a good metre in front of the pivot
        static readonly Vector3 MuzzleOffset = new Vector3(0f, 0f, 1.25f);

        ModelJoint turret, barrel, antenna, dish;
        float aimYaw, recoil;
        Spring antennaPitch, antennaRoll;
        float turretYaw, turretTarget, barrelPitch, nextScan, dishOffset;

        public void Initialize(Unit unit, MapData map, GameAssets assets, Effects effects, Transform selectionRing)
        {
            var model = new ArtModel(assets.RoverModel, transform, assets.ArtFor(unit.Owner), assets.GlassMaterial, unit.Owner.Faction);
            Wreck = assets.WreckMaterial;
            Assemble(unit, map, effects, selectionRing, model, "Body", "Glass", "Turret", "Antenna", "Dish");
            model.Part("Barrel").SetParent(model.Part("Turret"), true);
            turret = model.Joint("Turret", transform);
            barrel = model.Joint("Barrel", transform);
            antenna = model.Joint("Antenna", transform);
            dish = model.Joint("Dish", transform);
            nextScan = Time.time + Random.Range(1f, 4f);
            if (unit.Fighter != null)
            {
                unit.Fighter.Muzzle = () => barrel.Transform.position + transform.rotation * Quaternion.Euler(0f, turretYaw, 0f) * MuzzleOffset;
                unit.Fighter.Aimed = () => Mathf.Abs(Mathf.DeltaAngle(turretYaw, aimYaw)) < 8f;
                unit.Fighter.Fired += () => recoil = 1f;
            }
            dishOffset = Random.value * 20f;
            LateUpdate();
        }

        protected override void Animate(float speed, float acceleration, float turnRate, float dt)
        {
            MoveTurret(speed, dt);
            antennaPitch.Step(-acceleration * 1.6f - speed * 0.9f, 70f, 2.6f, dt);
            antennaRoll.Step(turnRate * speed * 0.02f + Mathf.Sin(Time.time * 1.7f) * 1.2f, 70f, 2.6f, dt);
            antenna.Rotate(Quaternion.Euler(antennaPitch.Value, 0f, antennaRoll.Value));
            dish.Rotate(Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.23f + dishOffset) * 140f, 0f));
        }

        void MoveTurret(float speed, float dt)
        {
            bool driving = Mathf.Abs(speed) > 1f;
            ITarget target = Unit.Fighter?.Target;
            recoil = Mathf.MoveTowards(recoil, 0f, dt * 5f);
            if (target != null)
            {
                // In combat the turret follows the target
                Vector3 local = transform.InverseTransformPoint(target.Center);
                aimYaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                turretYaw = Mathf.MoveTowardsAngle(turretYaw, aimYaw, 150f * dt);
                turret.Rotate(Quaternion.Euler(0f, turretYaw, 0f));
                barrel.Rotate(Quaternion.Euler(-2f, 0f, 0f));
                barrel.Move(Vector3.back * recoil * 0.18f);
                return;
            }
            if (driving)
            {
                turretTarget = 0f;
                barrelPitch = 0f;
            }
            else if (Time.time > nextScan)
            {
                // When standing the turret scans the horizon
                turretTarget = Random.Range(-130f, 130f);
                barrelPitch = Random.Range(-14f, 2f);
                nextScan = Time.time + Random.Range(2.5f, 7f);
            }
            float wanted = Mathf.LerpAngle(turretYaw, turretTarget, 1f - Mathf.Exp(-3f * dt));
            turretYaw = Mathf.MoveTowardsAngle(turretYaw, wanted, 70f * dt);
            turret.Rotate(Quaternion.Euler(0f, turretYaw, 0f));
            float sway = Mathf.Sin(Time.time * 0.5f) * 1.5f;
            barrel.Rotate(Quaternion.Euler(sway + barrelPitch * Mathf.InverseLerp(0f, 60f, Mathf.Abs(turretYaw)), 0f, 0f));
        }
    }
}
