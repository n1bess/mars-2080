using System;
using UnityEngine;

namespace MarsGame
{
    /// <summary>Fire control of a gun turret: finds targets in range and shoots as long as there is power.</summary>
    public sealed class Turret : MonoBehaviour
    {
        const float ScanInterval = 0.25f;
        // Below this supply the turret stays silent
        const float MinPower = 0.2f;

        Building building;
        Battle battle;
        ITarget target;
        float cooldown, scanTimer;

        public ITarget Target => target;
        // A solar storm knocks out the targeting electronics
        public bool Powered => building.IsFinished && building.Efficiency >= MinPower && !Weather.Blackout;
        public Func<Vector3> Muzzle { get; set; }
        public Func<bool> Aimed { get; set; }
        public event Action Fired;

        float Reach => building.Type.Weapon.Range + building.Type.OuterRadius;

        public void Initialize(Building owner, Battle referee)
        {
            building = owner;
            battle = referee;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            cooldown -= dt;
            if (!building.Alive || !Powered)
            {
                target = null;
                return;
            }
            if (target != null && (Targets.Gone(target) || !Targets.Visible(target, building.Colony) || !Diplomacy.Hostile(target.Owner, building.Colony)
                || target.EdgeDistance(building.Position) > Reach + Bonus(target)))
            {
                target = null;
            }
            scanTimer -= dt;
            if (target == null && scanTimer <= 0f)
            {
                scanTimer = ScanInterval;
                target = battle.FindEnemy(building.Colony, building.Position, Reach, building.Type.Weapon);
            }
            if (target == null || cooldown > 0f || (Aimed != null && !Aimed())) return;
            // With weak supply the gun reloads more slowly
            cooldown = building.Type.Weapon.Cooldown * UnityEngine.Random.Range(0.92f, 1.08f) / Mathf.Max(0.4f, building.Efficiency);
            Vector3 muzzle = Muzzle != null ? Muzzle() : building.Center + Vector3.up;
            battle.Fire(building.Type.Weapon, building.Colony, muzzle, target, Battle.Above(building.Position, target));
            Fired?.Invoke();
        }

        float Bonus(ITarget candidate) => Battle.Above(building.Position, candidate) ? Battle.HighGroundRange : 0f;
    }
}
