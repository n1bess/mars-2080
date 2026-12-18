using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Referee of combat: who sees whom, who fires at what, where rockets fly.
    /// Enemies only show to the player within sight of the player's units and buildings.
    /// </summary>
    public sealed class Battle : MonoBehaviour
    {
        const float SightInterval = 0.2f;
        // The shooter must stand this much higher for the high ground to count
        public const float HighGround = 2.5f;
        public const float HighGroundDamage = 1.25f;
        public const float HighGroundRange = 2f;
        const float SplashShare = 0.5f;

        sealed class Rocket
        {
            public Vector3 Position;
            public Vector3 Start;
            public ITarget Target;
            public Vector3 Aim;
            public Weapon Weapon;
            public Colony From;
            public float Damage;
            public float Travelled;
            public float Length;
            public float Arc;
        }

        readonly List<Colony> colonies = new List<Colony>();
        readonly List<Rocket> rockets = new List<Rocket>();
        UnitManager units;
        Effects effects;
        Colony player;

        /// <summary>On the guest, sight is the guest's own.</summary>
        public void SetLocal(Colony local) => player = local;
        float sightTimer;

        public IReadOnlyList<Colony> Colonies => colonies;

        public void Initialize(UnitManager unitManager, Effects sharedEffects, Colony humanPlayer)
        {
            units = unitManager;
            effects = sharedEffects;
            player = humanPlayer;
        }

        public void Add(Colony colony) => colonies.Add(colony);

        public static bool Above(Vector3 shooter, ITarget target) => shooter.y - target.Position.y > HighGround;

        // ---- Sight ----

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            sightTimer -= dt;
            if (sightTimer <= 0f)
            {
                sightTimer = SightInterval;
                RefreshSight();
            }
            FlyRockets(dt);
        }

        public void RefreshSight()
        {
            foreach (Unit unit in units.Units) unit.SeenBy = 0;
            foreach (Colony colony in colonies)
            {
                foreach (Building building in colony.Buildings) building.SeenBy = 0;
            }

            // Each unit and building marks the enemies within its sight. The work grows with the units near each
            // other, not with every unit against every unit, which eight armies could not afford (stage 10)
            foreach (Unit looker in units.Units)
            {
                if (looker.Owner == null) continue;
                Mark(looker.Owner, looker.Position, looker.Sight);
            }
            foreach (Colony viewer in colonies)
            {
                foreach (Building building in viewer.Buildings)
                {
                    if (building.IsFinished) Mark(viewer, building.Position, building.Sight + building.Type.OuterRadius);
                }
            }

            foreach (Colony viewer in colonies)
            {
                int bit = 1 << viewer.Team;
                foreach (Colony other in colonies)
                {
                    if (Diplomacy.Allied(other, viewer)) continue;
                    foreach (Building building in other.Buildings)
                    {
                        bool seen = building.Type.Hidden ? Detects(viewer, building) : building.Type.Landmark || Sees(viewer, building);
                        if (seen) building.SeenBy |= bit;
                    }
                }
            }

            bool all = ShowAll || player.Defeated;
            foreach (Unit unit in units.Units) unit.Show(unit.Inside == null && (all || Targets.Visible(unit, player)));
            foreach (Colony colony in colonies)
            {
                if (colony == player) continue;
                foreach (Building building in colony.Buildings) building.Show(all || Targets.Visible(building, player));
            }
        }

        /// <summary>Hidden minefields only show within sight of a Recon Drone or a Sensor Mast.</summary>
        bool Detects(Colony viewer, Building hidden)
        {
            foreach (Unit unit in units.Units)
            {
                if (unit.Owner == viewer && unit.Type.Detector && hidden.EdgeDistance(unit.Position) <= unit.Sight) return true;
            }
            foreach (Building building in viewer.Buildings)
            {
                if (building.Type.Detector && building.IsFinished && hidden.EdgeDistance(building.Position) <= building.Sight) return true;
            }
            return false;
        }

        /// <summary>Test pictures only: draw everything, the rules of sight stay untouched.</summary>
        public static bool ShowAll;

        readonly List<Unit> nearby = new List<Unit>();
        readonly List<Unit> candidates = new List<Unit>();

        /// <summary>The enemy units within sight of one viewer's eye are seen by that viewer.</summary>
        void Mark(Colony viewer, Vector3 eye, float sight)
        {
            int bit = 1 << viewer.Team;
            units.Near(eye, sight + UnitManager.UnitReach, nearby);
            foreach (Unit unit in nearby)
            {
                if ((unit.SeenBy & bit) != 0 || Diplomacy.Allied(unit.Owner, viewer)) continue;
                if (unit.EdgeDistance(eye) <= sight) unit.SeenBy |= bit;
            }
        }

        /// <summary>A building is seen when one of the viewer's units or buildings has it within sight.</summary>
        bool Sees(Colony viewer, Building target)
        {
            units.Near(target.Position, units.LargestSight + target.Type.OuterRadius + 1f, nearby);
            foreach (Unit unit in nearby)
            {
                if (unit.Owner == viewer && target.EdgeDistance(unit.Position) <= unit.Sight) return true;
            }
            foreach (Building building in viewer.Buildings)
            {
                if (building.IsFinished && target.EdgeDistance(building.Position) <= building.Sight + building.Type.OuterRadius) return true;
            }
            return false;
        }

        // ---- Target choice ----

        /// <summary>
        /// Most worthwhile visible target in range: armed enemies before unarmed ones, units before buildings,
        /// the nearest one on a tie.
        /// </summary>
        public ITarget FindEnemy(Colony me, Vector3 from, float radius, Weapon weapon = null)
        {
            ITarget best = null;
            float bestScore = float.MaxValue;
            units.Near(from, radius + UnitManager.UnitReach, candidates);
            foreach (Unit unit in candidates)
            {
                if (!Diplomacy.Hostile(unit.Owner, me) || unit.Inside != null || !Targets.Visible(unit, me)) continue;
                if (weapon != null && !weapon.CanHit(unit.Armor)) continue;
                float distance = unit.EdgeDistance(from);
                if (distance > radius || (weapon != null && distance < weapon.MinRange)) continue;
                float score = distance + (unit.Type.Weapon != null ? 0f : 30f);
                if (score >= bestScore) continue;
                bestScore = score;
                best = unit;
            }
            foreach (Colony colony in colonies)
            {
                if (!Diplomacy.Hostile(colony, me)) continue;
                foreach (Building building in colony.Buildings)
                {
                    if (!Targets.Visible(building, me)) continue;
                    float distance = building.EdgeDistance(from);
                    if (distance > radius || (weapon != null && distance < weapon.MinRange)) continue;
                    float score = distance + (building.Type.Weapon != null ? 10f : 60f);
                    if (score >= bestScore) continue;
                    bestScore = score;
                    best = building;
                }
            }
            return best;
        }

        // ---- Fire ----

        /// <summary>One shot: a tracer and an instant hit, or a rocket on its way.</summary>
        public void Fire(Weapon weapon, Colony from, Vector3 muzzle, ITarget target, bool high)
        {
            float damage = Scaled(weapon, from, target) * (high ? HighGroundDamage : 1f);
            Vector3 aim = target.Center + Random.insideUnitSphere * (target.Armor == ArmorKind.Person ? 0.25f : 0.6f);
            Vector3 direction = (aim - muzzle).normalized;
            effects.MuzzleFlash(muzzle, direction, weapon.Kind);

            if (weapon.ProjectileSpeed > 0f)
            {
                rockets.Add(new Rocket
                {
                    Position = muzzle, Start = muzzle, Target = target, Aim = aim, Weapon = weapon, From = from, Damage = damage,
                    Length = Vector3.Distance(muzzle, aim), Arc = Random.Range(0.6f, 1.4f)
                });
                return;
            }
            effects.Tracer(muzzle, aim, weapon.TracerColor, weapon.Kind == DamageKind.Cannon ? 0.11f : 0.06f);
            effects.Impact(aim, -direction, target.Armor, weapon.Kind);
            target.Hit(damage, from, muzzle);
        }

        /// <summary>Damage after counters, the shooter's weapon research and the target's armour research.</summary>
        static float Scaled(Weapon weapon, Colony from, ITarget target)
        {
            float damage = weapon.Against(target.Armor);
            if (from != null) damage *= from.Research.DamageFactor;
            if (target.Owner != null) damage *= target.Owner.Research.Toughness(target.Armor);
            return damage;
        }

        /// <summary>A blast that hurts everything around it, own and foe, but spares allies: reactors, mines.</summary>
        public void Blast(Vector3 center, float radius, float damage, Colony from, Building source = null)
        {
            effects.Explosion(center + Vector3.up, Mathf.Clamp(radius / 4f, 1f, 3.5f));
            foreach (Unit unit in new List<Unit>(units.Units))
            {
                if (unit.Inside != null || unit.Type.Flies || SparedAlly(unit.Owner, from)) continue;
                float distance = unit.EdgeDistance(center);
                if (distance < radius) unit.Hit(damage * (1f - distance / radius * 0.6f), from, center);
            }
            foreach (Colony colony in colonies)
            {
                if (SparedAlly(colony, from)) continue;
                foreach (Building building in new List<Building>(colony.Buildings))
                {
                    if (building == source || !building.Alive) continue;
                    float distance = building.EdgeDistance(center);
                    if (distance < radius) building.Hit(damage * 0.5f * (1f - distance / radius * 0.6f), from, center);
                }
            }
        }

        static bool SparedAlly(Colony owner, Colony from) => from != null && owner != from && Diplomacy.Allied(owner, from);

        void FlyRockets(float dt)
        {
            for (int i = rockets.Count - 1; i >= 0; i--)
            {
                Rocket rocket = rockets[i];
                if (!Targets.Gone(rocket.Target)) rocket.Aim = Vector3.Lerp(rocket.Aim, rocket.Target.Center, dt * 3f);
                rocket.Travelled += rocket.Weapon.ProjectileSpeed * dt;
                float t = Mathf.Clamp01(rocket.Travelled / Mathf.Max(0.1f, rocket.Length));
                Vector3 last = rocket.Position;
                // Slight arc so the flight looks alive
                rocket.Position = Vector3.Lerp(rocket.Start, rocket.Aim, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * rocket.Arc;
                effects.RocketTrail(rocket.Position, rocket.Position - last);
                if (t < 1f) continue;
                rockets.RemoveAt(i);
                Explode(rocket);
            }
        }

        void Explode(Rocket rocket)
        {
            effects.Explosion(rocket.Position, 0.9f);
            if (!Targets.Gone(rocket.Target)) rocket.Target.Hit(rocket.Damage, rocket.From, rocket.Start);
            if (rocket.Weapon.Splash <= 0f) return;
            foreach (Unit unit in new List<Unit>(units.Units))
            {
                if (Diplomacy.Allied(unit.Owner, rocket.From) || unit == (Object)rocket.Target) continue;
                if (unit.EdgeDistance(rocket.Position) < rocket.Weapon.Splash)
                {
                    unit.Hit(Scaled(rocket.Weapon, rocket.From, unit) * SplashShare, rocket.From, rocket.Start);
                }
            }
        }
    }
}
