using System;
using UnityEngine;

namespace MarsGame
{
    public enum Stance { Aggressive, Defensive, HoldPosition }

    /// <summary>
    /// Combat behaviour of an armed unit: find targets, close in, fire.
    /// An explicit move order comes first; after that the stance decides.
    /// </summary>
    public sealed class Fighter : MonoBehaviour
    {
        const float ScanInterval = 0.25f;
        const float ChaseInterval = 0.5f;
        // This far defenders and Colonists move away from their spot
        const float Leash = 14f;
        const float WorkerLeash = 6f;

        Unit unit;
        Battle battle;
        ITarget target;
        bool ordered;
        Vector3? attackMove;
        Vector3 post;
        bool returning;
        float cooldown;
        float scanTimer;
        float chaseTimer;

        public Weapon Weapon { get; private set; }
        public Stance Stance { get; set; } = Stance.Aggressive;
        public ITarget Target => Targets.Gone(target) ? null : target;
        public bool Engaged => Target != null;

        /// <summary>Just in range and ready to fire; views then aim at the target.</summary>
        public bool Shooting { get; private set; }

        /// <summary>Muzzle of the weapon, supplied by the view.</summary>
        public Func<Vector3> Muzzle { get; set; }

        /// <summary>Views with a rotating turret report whether it already points at the target.</summary>
        public Func<bool> Aimed { get; set; }

        /// <summary>A shot was fired; for recoil and muzzle flash.</summary>
        public event Action Fired;

        public void Initialize(Unit owner, Battle referee)
        {
            unit = owner;
            battle = referee;
            Weapon = owner.Type.Weapon;
            post = owner.Position;
            scanTimer = UnityEngine.Random.Range(0f, ScanInterval);
            if (owner.Worker != null) Stance = Stance.Defensive;
        }

        // ---- Orders ----

        public void Attack(ITarget enemy)
        {
            unit.Worker?.Abandon();
            target = enemy;
            ordered = true;
            attackMove = null;
            returning = false;
        }

        public void AttackMove(Vector3 point)
        {
            unit.Worker?.Abandon();
            target = null;
            ordered = false;
            attackMove = point;
            returning = false;
            unit.GoTo(point);
        }

        /// <summary>The player gave a move or hold order.</summary>
        public void Release()
        {
            target = null;
            ordered = false;
            attackMove = null;
            returning = false;
            Shooting = false;
        }

        // ---- Tick ----

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || !unit.Alive) return;
            cooldown -= dt;
            Shooting = false;
            if (unit.Inside != null && !InShelter) return;

            // An enemy that has just become an ally is no target any more
            if (target != null && (Targets.Gone(target) || !Targets.Visible(target, unit.Owner) || !Diplomacy.Hostile(target.Owner, unit.Owner))) LoseTarget();
            if (target == null)
            {
                Settle();
                scanTimer -= dt;
                if (scanTimer > 0f || !MayEngage() || unit.Grounded) return;
                scanTimer = ScanInterval;
                bool holding = Stance == Stance.HoldPosition && attackMove == null;
                target = battle.FindEnemy(unit.Owner, unit.Position, holding || InShelter ? Reach : unit.Sight, Weapon);
                if (target == null) return;
                returning = false;
            }

            float distance = target.EdgeDistance(unit.Position);
            if (!Weapon.CanHit(target.Armor))
            {
                LoseTarget();
                return;
            }
            if (distance <= Reach + (Battle.Above(unit.Position, target) ? Battle.HighGroundRange : 0f) && distance >= Weapon.MinRange)
            {
                if (unit.IsMoving) unit.Halt();
                if (!InShelter) unit.Face(target.Position, dt);
                Shooting = true;
                // Artillery braces itself, rotary guns spin up first
                Ready = Mathf.Min(Weapon.Windup, Ready + dt);
                // Hidden in a Shelter there is no body to aim with: they fire from the hatch at once
                if (cooldown <= 0f && Ready >= Weapon.Windup && (Aimed == null || InShelter || Aimed())) Fire();
                return;
            }
            Ready = Mathf.Max(0f, Ready - dt * 2f);
            if (InShelter)
            {
                LoseTarget();
                return;
            }
            if (distance < Weapon.MinRange)
            {
                // Too close for the howitzer: back off a little
                Vector3 away = unit.Position - target.Position;
                away.y = 0f;
                unit.GoTo(unit.Position + away.normalized * (Weapon.MinRange + 2f - distance));
                return;
            }
            if (!MayChase())
            {
                LoseTarget();
                return;
            }
            chaseTimer -= dt;
            if (chaseTimer > 0f) return;
            chaseTimer = ChaseInterval;
            // Close in until just within range, not all the way to contact
            Vector3 toward = (unit.Position - target.Position).normalized;
            unit.GoTo(target is Building building ? building.OutsidePoint(unit.Position, Reach * 0.7f) : target.Position + toward * Reach * 0.7f);
        }

        float Reach => Weapon.Range + (InShelter ? 2f : 0f);

        /// <summary>Seconds of bracing or spin-up so far; the shot comes once it reaches the weapon's windup.</summary>
        public float Ready { get; private set; }

        /// <summary>Soldiers in a Shelter shoot from the hatches; in a rover they sit still.</summary>
        // Only a garrison shoots from inside; people waiting out a storm in a Habitat do not
        bool InShelter => unit.Inside is Building building && building.Type.Garrison > 0;

        bool MayEngage()
        {
            if (unit.Commanded || returning) return false;
            // Colonists only defend themselves when they have nothing else to do
            if (unit.Worker != null && !unit.Worker.IsIdle && attackMove == null) return false;
            return true;
        }

        bool MayChase()
        {
            if (ordered || attackMove != null) return true;
            // Defenders only leave their spot a little to get the enemy in range
            float leash = Reach + (unit.Worker != null ? WorkerLeash : Leash * 0.5f);
            return Stance switch
            {
                Stance.Aggressive => unit.Worker == null || Vector3.Distance(post, target.Position) < leash,
                Stance.Defensive => Vector3.Distance(post, target.Position) < leash,
                _ => false
            };
        }

        void Fire()
        {
            cooldown = Weapon.Cooldown * UnityEngine.Random.Range(0.92f, 1.08f) / Mathf.Max(0.5f, unit.Vigor);
            Vector3 muzzle = Muzzle != null ? Muzzle() : unit.Center + unit.transform.forward * 0.6f;
            if (unit.Inside is Building shelter)
            {
                Vector3 toward = target.Position - shelter.Position;
                toward.y = 0f;
                muzzle = shelter.Position + Vector3.up * (shelter.Type.Height + 0.4f) + toward.normalized * 0.8f;
            }
            battle.Fire(Weapon, unit.Owner, muzzle, target, Battle.Above(unit.Position, target));
            Fired?.Invoke();
        }

        void LoseTarget()
        {
            target = null;
            ordered = false;
            Shooting = false;
            if (attackMove.HasValue)
            {
                unit.GoTo(attackMove.Value);
                return;
            }
            // Defenders and Colonists return to their spot
            if ((Stance != Stance.Aggressive || unit.Worker != null) && Vector3.Distance(unit.Position, post) > 2f)
            {
                returning = true;
                unit.GoTo(post);
            }
        }

        /// <summary>Without a target: arrived means this is now the spot.</summary>
        void Settle()
        {
            if (unit.IsMoving) return;
            returning = false;
            attackMove = null;
            post = unit.Position;
        }
    }
}
