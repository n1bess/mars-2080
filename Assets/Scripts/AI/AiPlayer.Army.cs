using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>Troops of the AI: scouting, memory of what it has seen, training, defence and attack waves.</summary>
    public sealed partial class AiPlayer
    {
        const float ThreatRadius = 42f;
        const float RetreatShare = 0.35f;
        const float FieldGuard = 3;

        enum Mission { Muster, Attack, Defend }

        readonly List<Unit> soldiers = new List<Unit>();
        readonly List<Unit> wave = new List<Unit>();
        readonly List<Unit> pulledBack = new List<Unit>();
        readonly Dictionary<IceField, List<Unit>> guards = new Dictionary<IceField, List<Unit>>();
        readonly HashSet<Building> known = new HashSet<Building>();
        readonly float[] seenKinds = new float[3];
        Mission mission;
        Vector3 objective, secondObjective;
        float nextAttack;
        int waveSize, launched;
        Unit threat;
        Unit scout;
        bool scouted, probed;
        readonly List<Unit> probe = new List<Unit>();
        bool probeReturning;
        Vector3 probeGoal;
        float probeSent;
        int focusTick;

        public int ArmySize => soldiers.Count;
        public IReadOnlyList<Unit> Wave => wave;
        public bool Attacking => mission == Mission.Attack;
        public Vector3 Objective => objective;

        Vector3 Rally => home + toward * 22f;

        /// <summary>Remembers enemy buildings it has seen and what kinds of troops the enemy fields.</summary>
        void Watch()
        {
            known.RemoveWhere(building => building == null || !building.Alive || !Hostile(building.Colony));
            foreach (Building building in rival.Buildings)
            {
                if (building.Alive && Hostile(building.Colony) && Targets.Visible(building, me)) known.Add(building);
            }
            for (int i = 0; i < seenKinds.Length; i++) seenKinds[i] *= 0.98f;
            threat = null;
            float nearest = float.MaxValue;
            foreach (Unit unit in game.Units.Units)
            {
                // Any hostile colony can threaten the base, not only the rival
                if (!Hostile(unit.Owner) || !unit.Alive || !Targets.Visible(unit, me)) continue;
                if (unit.Type.Kind == UnitKind.Rifleman) seenKinds[0] += 0.1f;
                else if (unit.Type.Kind == UnitKind.RocketTrooper) seenKinds[1] += 0.1f;
                else if (unit.Type.IsVehicle) seenKinds[2] += 0.1f;
                float distance = DistanceToBase(unit.Position);
                if (distance < ThreatRadius && distance < nearest && !unit.Type.IsWorker)
                {
                    nearest = distance;
                    threat = unit;
                }
            }
        }

        float DistanceToBase(Vector3 point)
        {
            float distance = Flat(point, home);
            foreach (Building building in me.Buildings)
            {
                if (building.Alive) distance = Mathf.Min(distance, building.EdgeDistance(point));
            }
            return distance;
        }

        // ---- Orders ----

        void Army()
        {
            TrainTroops();
            Scout();
            Probe();
            PullBackWounded();
            Defending = false;
            if (threat != null) Defend();
            else if (mission == Mission.Defend) Regroup();

            if (mission == Mission.Attack) PressAttack();
            else if (mission == Mission.Muster)
            {
                ReactToVictoryPaths();
                // No attack into a solar storm: the troops would march through the radiation
                bool stormy = Weather.Blackout || Weather.Announced(StormKind.Solar, me) != null;
                if (mission == Mission.Muster && match.Clock >= nextAttack && Available() >= waveSize && !stormy) Launch(ChooseTarget());
                else if (mission == Mission.Muster) GuardFields();
            }
            if (profile.FocusFire && ++focusTick % 2 == 0) FocusFire();
            Gather();
        }

        void TrainTroops()
        {
            if (Saving && threat == null) return;
            if (soldiers.Count >= profile.ArmyCap && threat == null) return;
            foreach (Building building in me.Buildings)
            {
                if (!building.CanTrain || building.Type.Kind == BuildingKind.CommandCenter || building.Queue.Count >= 2) continue;
                UnitKind kind = building.Type.Kind switch
                {
                    BuildingKind.Barracks => InfantryExtra() ?? InfantryChoice(),
                    BuildingKind.DroneHangar => DroneChoice(),
                    _ => VehicleChoice(),
                };
                if (me.WhyNotTrain(UnitType.Get(kind)) != null || !me.CanAfford(UnitType.Get(kind).Cost)) continue;
                if (KeepsReserve(kind) || threat != null) building.Enqueue(kind);
            }
        }

        /// <summary>Units are bought only if the next planned building stays affordable.</summary>
        bool KeepsReserve(UnitKind kind)
        {
            Cost cost = UnitType.Get(kind).Cost;
            if (savingFor != null && me.Stock(ResourceKind.Iron) - cost.Iron < savingFor.Cost.Iron) return false;
            // With a fighting force at home, research comes before more of the same troops
            if (researchReserve is Cost research && soldiers.Count >= profile.WaveSize
                && (me.Stock(ResourceKind.Iron) - cost.Iron < research.Iron || me.Stock(ResourceKind.Silicon) - cost.Silicon < research.Silicon)) return false;
            return true;
        }

        /// <summary>Counters what it has seen: rockets against vehicles, rifles against rocket troops.</summary>
        UnitKind InfantryChoice()
        {
            float vehicles = seenKinds[2], rockets = seenKinds[1];
            float rocketShare = profile.RocketShare / (profile.RifleShare + profile.RocketShare);
            if (vehicles > rockets + seenKinds[0] * 0.5f) rocketShare += 0.3f;
            if (rockets > vehicles) rocketShare -= 0.25f;
            return Random.value < Mathf.Clamp(rocketShare, 0.1f, 0.85f) ? UnitKind.RocketTrooper : UnitKind.Rifleman;
        }

        UnitKind VehicleChoice()
        {
            bool needScout = (scout == null || !scout.Alive) && !scouted;
            if (needScout) return UnitKind.Rover;
            return HeavyChoice() ?? UnitKind.CombatRover;
        }

        /// <summary>The scout rover looks at the enemy base once before the first attack and comes back.</summary>
        void Scout()
        {
            if (scout == null || !scout.Alive)
            {
                scout = soldiers.Find(unit => unit.Type.Kind == UnitKind.Rover);
                if (scout == null) return;
            }
            if (scouted || match.Clock < profile.ScoutAt) return;
            scouted = true;
            Vector3 enemyHome = game.Map.Starts[rival.Team];
            Vector3 side = Vector3.Cross(Vector3.up, toward) * 30f;
            scout.Fighter.Stance = Stance.HoldPosition;
            scout.MoveTo(game.Map.OnGround(enemyHome - toward * 38f + side), float.MaxValue, false);
            scout.MoveTo(game.Map.OnGround(enemyHome - toward * 38f - side), float.MaxValue, true);
            scout.MoveTo(Rally, float.MaxValue, true);
            Plan = "Scouting the enemy base";
        }

        /// <summary>Before the first real attack two riflemen test the enemy at a contested ice field, then come back.</summary>
        void Probe()
        {
            probe.RemoveAll(unit => unit == null || !unit.Alive);
            if (probe.Count > 0)
            {
                bool there = probe.TrueForAll(unit => !unit.IsMoving && !unit.Fighter.Engaged);
                if (!probeReturning && (there || match.Clock - probeSent > 90f))
                {
                    probeReturning = true;
                    foreach (Unit unit in probe) unit.Fighter.AttackMove(Scatter(Rally, 6f));
                }
                else if (probeReturning && there) probe.Clear();
                return;
            }
            if (probed || match.Clock < profile.FirstAttack * 0.7f || Available() < 3) return;
            probed = true;
            probeSent = match.Clock;
            IceField field = NearestField(f => f.Holder != me && Flat(f.Position, home) > 40f);
            Vector3 goal = probeGoal = field != null ? field.Position : home + toward * 70f;
            foreach (Unit unit in soldiers)
            {
                if (probe.Count >= 2) break;
                if (!Free(unit) || unit.Type.Kind != UnitKind.Rifleman) continue;
                probe.Add(unit);
                unit.Fighter.Stance = Stance.Aggressive;
                unit.Fighter.AttackMove(Scatter(goal, 4f));
            }
            if (probe.Count > 0) Plan = "Probing with a small party";
        }

        int Available()
        {
            int count = 0;
            foreach (Unit unit in soldiers) count += Free(unit) ? 1 : 0;
            return count;
        }

        bool Free(Unit unit) => unit != scout && !pulledBack.Contains(unit) && !probe.Contains(unit) && !Guarding(unit);

        bool Guarding(Unit unit)
        {
            foreach (List<Unit> squad in guards.Values)
            {
                if (squad.Contains(unit)) return true;
            }
            return false;
        }

        /// <summary>Troops at home always defend; a running attack is called back only when the core is in danger.</summary>
        void Defend()
        {
            bool recall = mission != Mission.Attack || Flat(threat.Position, home) <= 30f || wave.Count <= 4;
            if (recall && mission == Mission.Attack)
            {
                wave.Clear();
                nextAttack = match.Clock + profile.AttackInterval * 0.5f;
            }
            if (recall) mission = Mission.Defend;
            Vector3 danger = threat.Position;
            int sent = 0;
            foreach (Unit unit in soldiers)
            {
                if (unit == scout || pulledBack.Contains(unit) || wave.Contains(unit)) continue;
                sent++;
                if (unit.Fighter.Engaged && Flat(unit.Position, danger) < 25f) continue;
                unit.Fighter.Stance = Stance.Aggressive;
                unit.Fighter.AttackMove(Scatter(danger, 5f));
            }
            Defending = sent > 0;
            if (Defending) Plan = "Defending the base";
        }

        /// <summary>Some of its troops are fighting off an attack on the base right now.</summary>
        public bool Defending { get; private set; }

        void Regroup()
        {
            mission = Mission.Muster;
            Plan = "Regrouping";
            foreach (Unit unit in soldiers)
            {
                if (Free(unit)) unit.Fighter.AttackMove(Scatter(Rally, 7f));
            }
        }

        /// <summary>The opponents' own victory attempts come first: their tower, or the ice fields they hold.</summary>
        void ReactToVictoryPaths()
        {
            foreach (Colony other in game.Colonies)
            {
                if (!Hostile(other)) continue;
                FactionRecord tower = match.Record(other);
                if (MatchSettings.IsOn(VictoryPath.Terraforming) && tower.Tower != null && tower.Tower.Alive && tower.Tower.Progress > 0.25f && Available() >= 4)
                {
                    Launch(tower.Tower.Position);
                    Plan = "Attacking the enemy Terraforming Tower";
                    return;
                }
            }
            FactionRecord theirs = match.Record(rival);
            if (MatchSettings.IsOn(VictoryPath.IceFields) && theirs.FieldsHeld >= Match.IceNeeded - 1 && Available() >= Mathf.Max(4, waveSize / 2))
            {
                IceField field = NearestField(field => field.Holder != null && Hostile(field.Holder));
                if (field != null)
                {
                    Launch(field.Position);
                    Plan = "Taking back an ice field";
                }
            }
        }

        /// <summary>Small squads stand on the ice fields nearest to the base, to hold them for the ice field victory.</summary>
        void GuardFields()
        {
            if (!MatchSettings.IsOn(VictoryPath.IceFields) || match.Clock < profile.FirstAttack * 0.6f) return;
            foreach (List<Unit> squad in guards.Values) squad.RemoveAll(unit => unit == null || !unit.Alive);
            var fields = new List<IceField>(match.Fields);
            fields.Sort((a, b) => Flat(a.Position, home).CompareTo(Flat(b.Position, home)));
            int wanted = profile.Personality == Personality.Aggressive ? 2 : 3;
            // Before the first attack the guards only get what the wave does not need
            int keep = launched == 0 ? waveSize : waveSize / 2;
            for (int i = 0; i < Mathf.Min(wanted, fields.Count); i++)
            {
                IceField field = fields[i];
                if (Flat(field.Position, home) < 30f) continue;
                if (!guards.TryGetValue(field, out List<Unit> squad)) guards[field] = squad = new List<Unit>();
                while (squad.Count < FieldGuard && Available() > keep)
                {
                    Unit unit = soldiers.Find(Free);
                    if (unit == null) break;
                    squad.Add(unit);
                    unit.Fighter.Stance = Stance.Defensive;
                    unit.Fighter.AttackMove(Scatter(field.Position, 6f));
                }
            }
        }

        Vector3 ChooseTarget()
        {
            Building best = null;
            float bestScore = float.MaxValue;
            foreach (Building building in known)
            {
                float score = Flat(building.Position, home);
                if (building.Type.Trains != null) score -= 25f;
                if (building.Type.Kind == BuildingKind.GunTurret) score += 15f;
                if (score >= bestScore) continue;
                bestScore = score;
                best = building;
            }
            return best != null ? best.Position : game.Map.Starts[rival.Team];
        }

        void Launch(Vector3 target)
        {
            wave.Clear();
            foreach (Unit unit in soldiers)
            {
                if (Free(unit)) wave.Add(unit);
            }
            if (wave.Count == 0) return;
            mission = Mission.Attack;
            objective = target;
            launched = wave.Count;
            legStarted = match.Clock;
            secondObjective = objective;
            if (profile.SplitAttack && wave.Count >= 10)
            {
                secondObjective = SecondTarget(target);
            }
            for (int i = 0; i < wave.Count; i++)
            {
                Unit unit = wave[i];
                unit.Fighter.Stance = Stance.Aggressive;
                bool flank = profile.SplitAttack && i % 3 == 2;
                unit.Fighter.AttackMove(Scatter(flank ? secondObjective : objective, 6f));
            }
            Plan = $"Attacking with {wave.Count} units";
            Debug.Log($"[Mars] AI attacks with {wave.Count} units at {match.Clock:0} s");
        }

        Vector3 SecondTarget(Vector3 main)
        {
            foreach (Building building in known)
            {
                if (Flat(building.Position, main) > 25f) return building.Position;
            }
            IceField field = NearestField(f => f.Holder != null && Hostile(f.Holder));
            return field != null ? field.Position : main + Vector3.Cross(Vector3.up, toward) * 25f;
        }

        void PressAttack()
        {
            wave.RemoveAll(unit => unit == null || !unit.Alive);
            if (wave.Count < Mathf.Max(2, launched * RetreatShare))
            {
                Plan = "Retreating";
                foreach (Unit unit in wave) unit.MoveTo(Scatter(Rally, 6f), float.MaxValue, false);
                EndWave();
                return;
            }
            // Most of the wave is there and nobody fights: the next target. A few stragglers (stuck behind rocks,
            // grounded drones) no longer hold up the whole army, and no leg takes longer than LegSeconds
            int away = 0;
            bool fighting = false;
            foreach (Unit unit in wave)
            {
                fighting |= unit.Fighter.Engaged;
                if (Flat(unit.Position, objective) > 12f && Flat(unit.Position, secondObjective) > 12f) away++;
            }
            bool timeUp = match.Clock - legStarted > LegSeconds;
            if ((fighting || away > wave.Count * 0.3f) && !timeUp) return;
            legStarted = match.Clock;
            // Target cleared: on to the next building it knows, or the enemy headquarters
            known.RemoveWhere(building => Flat(building.Position, objective) < 8f && (building == null || !building.Alive));
            Vector3 next = ChooseTarget();
            if (Flat(next, objective) < 6f && known.Count == 0)
            {
                foreach (Unit unit in wave) unit.Fighter.AttackMove(Scatter(Rally, 7f));
                EndWave();
                return;
            }
            objective = secondObjective = next;
            foreach (Unit unit in wave) unit.Fighter.AttackMove(Scatter(objective, 6f));
        }

        /// <summary>Longest march to one target before the wave moves on anyway.</summary>
        const float LegSeconds = 150f;

        float legStarted;

        void EndWave()
        {
            mission = Mission.Muster;
            nextAttack = match.Clock + profile.AttackInterval;
            waveSize += profile.WaveGrowth;
            wave.Clear();
        }

        /// <summary>Hard: badly hurt units leave the fight and rejoin once the wave is over.</summary>
        void PullBackWounded()
        {
            pulledBack.RemoveAll(unit => unit == null || !unit.Alive || (!unit.IsMoving && Flat(unit.Position, Rally) < 10f));
            if (!profile.PullBack) return;
            foreach (Unit unit in soldiers)
            {
                if (pulledBack.Contains(unit) || unit.Health > unit.Type.MaxHealth * 0.3f || !unit.Fighter.Engaged) continue;
                pulledBack.Add(unit);
                wave.Remove(unit);
                unit.MoveTo(Scatter(Rally, 5f), float.MaxValue, false);
            }
        }

        readonly List<Unit> enemies = new List<Unit>();

        /// <summary>Hard: squads in a fight shoot the weakest enemy they can all reach.</summary>
        void FocusFire()
        {
            foreach (Unit unit in soldiers)
            {
                if (!unit.Fighter.Engaged || pulledBack.Contains(unit)) continue;
                Unit weakest = null;
                float lowest = float.MaxValue;
                float reach = unit.Type.Weapon.Range;
                game.Units.Near(unit.Position, reach + UnitManager.UnitReach, enemies);
                foreach (Unit enemy in enemies)
                {
                    if (!Hostile(enemy.Owner) || !enemy.Alive || !Targets.Visible(enemy, me)) continue;
                    if (enemy.EdgeDistance(unit.Position) > reach) continue;
                    float health = enemy.Health / (float)enemy.Type.MaxHealth;
                    if (health >= lowest) continue;
                    lowest = health;
                    weakest = enemy;
                }
                if (weakest != null && unit.Fighter.Target != (ITarget)weakest) unit.Fighter.Attack(weakest);
            }
        }

        /// <summary>Fresh troops from the barracks join the muster point.</summary>
        void Gather()
        {
            if (mission != Mission.Muster) return;
            foreach (Unit unit in soldiers)
            {
                if (!Free(unit) || unit.IsMoving || unit.Fighter.Engaged || Flat(unit.Position, Rally) < 14f) continue;
                unit.Fighter.Stance = Stance.Defensive;
                unit.Fighter.AttackMove(Scatter(Rally, 7f));
            }
        }

        IceField NearestField(System.Predicate<IceField> fits)
        {
            IceField best = null;
            float distance = float.MaxValue;
            foreach (IceField field in match.Fields)
            {
                if (!fits(field)) continue;
                float d = Flat(field.Position, home);
                if (d >= distance) continue;
                distance = d;
                best = field;
            }
            return best;
        }

        bool EnemyNear(Vector3 point, float radius)
        {
            foreach (Unit unit in game.Units.Units)
            {
                if (Hostile(unit.Owner) && unit.Alive && !unit.Type.IsWorker && Targets.Visible(unit, me) && Flat(unit.Position, point) < radius) return true;
            }
            return false;
        }

        Vector3 Scatter(Vector3 point, float spread)
        {
            Vector2 offset = Random.insideUnitCircle * spread;
            return game.Map.OnGround(MapData.ClampToPlayArea(point + new Vector3(offset.x, 0f, offset.y), 6f));
        }
    }
}
