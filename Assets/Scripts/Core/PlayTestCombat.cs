#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MarsGame
{
    /// <summary>Tests combat: counter principle, stances, sight, orders, death.</summary>
    public sealed partial class PlayTest
    {
        Colony Enemy => game.Enemy;

        // Battle grounds in the middle of the map, far away from both bases
        /// <summary>A colonist on its way through a narrow lane: our rover parked at its end steps aside (play test 18.12.2026).</summary>
        /// <summary>A stone that used to block a building site is cleared away by the building.</summary>
        IEnumerator StoneCheck()
        {
            Rock? stone = null;
            // Why the other stones do not fit, so a failure says what stands in the way
            var reasons = new Dictionary<string, int>();
            foreach (Rock rock in game.Map.Rocks)
            {
                if (rock.Boulder || rock.Scale < 0.8f) continue;
                // Power is checked last: a site only out of power range has passed the check for space, stone included
                bool fits = game.Buildings.CanPlace(BuildingType.Depot, rock.Position, 0f, out string reason, Colony);
                if (fits || reason.StartsWith("Out of power range")) { stone = rock; break; }
                reasons.TryGetValue(reason ?? "?", out int count);
                reasons[reason ?? "?"] = count + 1;
            }
            var why = new List<string>();
            foreach (KeyValuePair<string, int> pair in reasons) why.Add($"{pair.Key}: {pair.Value}");
            Check("A building can stand where a stone lies", stone != null, stone != null ? $"{game.Map.Rocks.Count} rocks" : string.Join(", ", why));
            if (stone == null) yield break;
            Vector3 place = stone.Value.Position;
            int before = game.Map.Rocks.Count;
            Building depot = game.Buildings.Create(BuildingType.Depot, place, 0f, true, Colony);
            yield return LookAt(place, 24f);
            yield return Seconds(0.5f);
            yield return Shot("c21_stone");
            bool gone = !game.Map.Rocks.Exists(rock => rock.Position == place);
            Check("The building clears the stones under it", gone, $"{before - game.Map.Rocks.Count} stones cleared");
            if (depot != null && depot.Alive) depot.Hit(depot.MaxHealth * 100f, null, depot.Position);
            yield return Seconds(0.5f);
        }

        IEnumerator MakeWayCheck()
        {
            Vector3 here = Arena(-60f);
            // A lane 3.6 m wide; the rover (3.4 m) stands in its far end and fills it
            Building left = game.Buildings.Create(BuildingType.Depot, here + new Vector3(-6.8f, 0f, 0f), 0f, true, Colony);
            Building right = game.Buildings.Create(BuildingType.Depot, here + new Vector3(6.8f, 0f, 0f), 0f, true, Colony);
            Unit rover = game.Units.Spawn(UnitKind.Rover, game.Map.OnGround(here + new Vector3(0f, 0f, 2.4f)), 0f, Colony);
            Unit colonist = game.Units.Spawn(UnitKind.Colonist, game.Map.OnGround(here + new Vector3(0f, 0f, -9f)), 0f, Colony);
            yield return Seconds(0.5f);
            Vector3 parked = rover.Position;
            colonist.GoTo(game.Map.OnGround(here + new Vector3(0f, 0f, 18f)));
            yield return LookAt(here, 30f);
            yield return Seconds(1.5f);
            yield return Shot("c20_lane");
            for (float waited = 0f; waited < 20f && colonist.Position.z < here.z + 8f; waited += 0.25f) yield return Seconds(0.25f);
            Check("A unit gets through a narrow lane with our rover parked at its end", colonist.Position.z >= here.z + 8f,
                $"colonist at {colonist.Position.z - here.z:0.0} m, rover moved {Vector3.Distance(parked, rover.Position):0.0} m");
            foreach (Unit unit in new[] { rover, colonist }) if (unit.Alive) unit.Hit(unit.MaxHealth * 100f, null, unit.Position);
            foreach (Building building in new[] { left, right }) if (building != null && building.Alive) building.Hit(building.MaxHealth * 100f, null, building.Position);
            yield return Seconds(1f);

            // A wall the paths do not know about, like a jam of units: the walker must not push against it for ever
            var wall = new GameObject("Test wall");
            wall.transform.position = game.Map.OnGround(here + new Vector3(0f, 0f, 2f));
            var obstacle = wall.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
            obstacle.size = new Vector3(40f, 4f, 1f);
            obstacle.carving = false;
            Unit walker = game.Units.Spawn(UnitKind.Colonist, game.Map.OnGround(here + new Vector3(0f, 0f, -6f)), 0f, Colony);
            yield return Seconds(0.3f);
            walker.GoTo(game.Map.OnGround(here + new Vector3(0f, 0f, 14f)));
            float stuckFor = 0f;
            while (stuckFor < 20f && walker.IsMoving)
            {
                stuckFor += 0.25f;
                yield return Seconds(0.25f);
            }
            Check("A unit stuck on its way gives up instead of walking on the spot", !walker.IsMoving && walker.Position.z < here.z + 2f,
                $"{(walker.IsMoving ? "still walking" : "stopped")} after {stuckFor:0} s at {walker.Position.z - here.z:0.0} m");
            Object.Destroy(wall);
            if (walker.Alive) walker.Hit(walker.MaxHealth * 100f, null, walker.Position);
            yield return Seconds(0.5f);
        }

        Vector3 Arena(float side)
        {
            Vector3 middle = Vector3.Lerp(game.Map.Starts[0], game.Map.Starts[1], 0.5f);
            Vector3 across = Vector3.Cross(Vector3.up, (game.Map.Starts[1] - game.Map.Starts[0]).normalized);
            return game.Map.OnGround(middle + across * side);
        }

        List<Unit> Squad(UnitKind kind, int count, Vector3 at, Colony owner, float facing)
        {
            var squad = new List<Unit>();
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = new Vector3((i % 4 - (Mathf.Min(count, 4) - 1) * 0.5f) * 2.4f, 0f, (i / 4) * 2.4f);
                squad.Add(game.Units.Spawn(kind, at + Quaternion.Euler(0f, facing, 0f) * offset, facing, owner));
            }
            return squad;
        }

        static int Living(List<Unit> squad)
        {
            int count = 0;
            foreach (Unit unit in squad) count += unit != null && unit.Alive ? 1 : 0;
            return count;
        }

        /// <summary>Lets two squads fight until one is wiped out.</summary>
        IEnumerator Fight(List<Unit> a, List<Unit> b, float limit)
        {
            Time.timeScale = 3f;
            float end = Time.time + limit;
            while (Living(a) > 0 && Living(b) > 0 && Time.time < end) yield return null;
            Time.timeScale = 1f;
        }

        void Clear(params List<Unit>[] squads)
        {
            foreach (List<Unit> squad in squads)
            {
                foreach (Unit unit in squad)
                {
                    if (unit != null && unit.Alive) unit.Hit(10000f, null, unit.Position);
                }
            }
        }

        IEnumerator Combat()
        {
            // The oxygen test before leaves the colony without air; weakened squads distort the fight
            Colony.SelfSufficient = true;
            yield return Fog();
            yield return Counters();
            yield return Stances();
            yield return Orders();
            yield return MakeWayCheck();
            yield return StoneCheck();
            yield return ColonistsDefend();
            yield return BuildingsFall();
            yield return Military();
            Colony.SelfSufficient = false;
        }

        IEnumerator Fog()
        {
            Vector3 here = Arena(-40f);
            List<Unit> scout = Squad(UnitKind.Rifleman, 1, here, Colony, 90f);
            List<Unit> hidden = Squad(UnitKind.Rifleman, 1, here + new Vector3(0f, 0f, 45f), Enemy, 180f);
            hidden[0].Fighter.Stance = Stance.HoldPosition;
            yield return LookAt(here, 40f);
            yield return Fast(0.6f, 1f);
            Check("Enemy invisible in fog", !hidden[0].Shown, hidden[0].Shown);
            Building outpost = game.Buildings.Create(BuildingType.PowerPylon, here + new Vector3(30f, 0f, 30f), 0f, true, Enemy);
            yield return Fast(0.6f, 1f);
            Check("Enemy building invisible in fog", !outpost.Shown, outpost.Shown);
            scout[0].MoveTo(hidden[0].Position + new Vector3(0f, 0f, -12f), 99f, false);
            yield return Fast(0.3f, 1f);
            Time.timeScale = 3f;
            yield return UntilIdle(scout, 30f);
            yield return new WaitForSeconds(3f);
            Time.timeScale = 1f;
            Check("Enemy in sight range appears", hidden[0].Shown, hidden[0].Shown);
            Check("Fight starts after arrival", hidden[0].Health < UnitType.Get(UnitKind.Rifleman).MaxHealth || !hidden[0].Alive, hidden[0].Health);
            Clear(scout, hidden);
            outpost.Hit(10000f, null, outpost.Position);
            yield return Fast(1f, 2f);
        }

        IEnumerator Counters()
        {
            Vector3 here = Arena(0f);
            yield return LookAt(here, 34f);

            List<Unit> riflemen = Squad(UnitKind.Rifleman, 4, here + new Vector3(0f, 0f, -7f), Colony, 0f);
            List<Unit> rockets = Squad(UnitKind.RocketTrooper, 4, here + new Vector3(0f, 0f, 7f), Enemy, 180f);
            yield return Fast(1.6f, 1f);
            yield return Shot("k01_battle");
            Check("Squads open fire on their own", Hurt(riflemen) + Hurt(rockets) > 0, Hurt(riflemen) + Hurt(rockets));
            yield return Fight(riflemen, rockets, 60f);
            Check("Riflemen beat Rocket Troopers", Living(riflemen) > 0 && Living(rockets) == 0, $"{Living(riflemen)} vs {Living(rockets)}");
            yield return Fast(1.5f, 1f);
            yield return Shot("k02_fallen");
            Clear(riflemen, rockets);

            here = Arena(30f);
            yield return LookAt(here, 34f);
            List<Unit> rover = Squad(UnitKind.CombatRover, 1, here + new Vector3(0f, 0f, -7f), Colony, 0f);
            riflemen = Squad(UnitKind.Rifleman, 3, here + new Vector3(0f, 0f, 7f), Enemy, 180f);
            yield return Fight(rover, riflemen, 60f);
            Check("Combat Rover beats Riflemen", Living(rover) == 1 && Living(riflemen) == 0, $"{Living(rover)} vs {Living(riflemen)}, {rover[0].Health} HP");

            rockets = Squad(UnitKind.RocketTrooper, 4, rover[0].Position + new Vector3(0f, 0f, 13f), Enemy, 180f);
            yield return Fast(2.5f, 1f);
            yield return Shot("k03_rockets");
            yield return Fight(rover, rockets, 60f);
            Check("Rocket Troopers beat the Combat Rover", Living(rover) == 0, $"{Living(rover)} vs {Living(rockets)}");
            yield return Fast(2f, 1f);
            yield return Shot("k04_wreck");
            Check("Wreck stays on the ground", rover[0] != null, rover[0] != null);
            Check("The fallen leave the unit list", !All(UnitKind.CombatRover).Contains(rover[0]), All(UnitKind.CombatRover).Count);
            Clear(rockets);
        }

        static int Hurt(List<Unit> squad)
        {
            int count = 0;
            foreach (Unit unit in squad) count += unit == null || unit.Health < unit.Type.MaxHealth ? 1 : 0;
            return count;
        }

        IEnumerator Stances()
        {
            Vector3 here = Arena(60f);
            yield return LookAt(here, 40f);
            List<Unit> holders = Squad(UnitKind.Rifleman, 2, here, Colony, 0f);
            foreach (Unit unit in holders) unit.Fighter.Stance = Stance.HoldPosition;
            List<Unit> defenders = Squad(UnitKind.Rifleman, 2, here + new Vector3(4f, 0f, 0f), Colony, 0f);
            foreach (Unit unit in defenders) unit.Fighter.Stance = Stance.Defensive;
            Vector3 holdAt = holders[0].Position;
            Vector3 defendAt = defenders[0].Position;

            // An enemy in sight but out of range: holding units stay put
            List<Unit> bait = Squad(UnitKind.Rifleman, 1, here + new Vector3(4f, 0f, 15.5f), Enemy, 180f);
            bait[0].Fighter.Stance = Stance.HoldPosition;
            yield return Fast(4f, 2f);
            Check("Hold: stays put despite enemy", Vector3.Distance(holders[0].Position, holdAt) < 1f, Vector3.Distance(holders[0].Position, holdAt));
            Check("Defend: advances on a nearby enemy", Vector3.Distance(defenders[0].Position, defendAt) > 1f || !bait[0].Alive, Vector3.Distance(defenders[0].Position, defendAt));
            Clear(bait);
            yield return Fast(10f, 3f);
            Check("Defend: returns to its spot afterwards", Vector3.Distance(defenders[0].Position, defendAt) < 3f, Vector3.Distance(defenders[0].Position, defendAt));

            // Distant enemy: defenders let it go, aggressors chase it
            List<Unit> far = Squad(UnitKind.Rifleman, 1, here + new Vector3(-12f, 0f, 29f), Enemy, 180f);
            far[0].Fighter.Stance = Stance.HoldPosition;
            List<Unit> hunters = Squad(UnitKind.Rifleman, 1, here + new Vector3(-12f, 0f, 14f), Colony, 0f);
            Vector3 huntAt = hunters[0].Position;
            yield return Fast(1f, 1f);
            yield return Fast(3f, 2f);
            float moved = Vector3.Distance(hunters[0].Position, huntAt);
            Check("Aggressive: engages enemies in sight", moved > 2f || far[0].Health < 60, $"{moved:0.0} m moved, enemy {far[0].Health} HP");
            Clear(holders, defenders, far, hunters);
            yield return Fast(0.5f, 1f);
        }

        IEnumerator Orders()
        {
            Vector3 here = Arena(-80f);
            yield return LookAt(here + new Vector3(0f, 0f, 17f), 46f);
            List<Unit> squad = Squad(UnitKind.Rifleman, 4, here, Colony, 0f);
            foreach (Unit unit in squad) unit.Fighter.Stance = Stance.HoldPosition;
            List<Unit> target = Squad(UnitKind.Rifleman, 1, here + new Vector3(0f, 0f, 24f), Enemy, 180f);
            target[0].Fighter.Stance = Stance.HoldPosition;
            game.Selection.Select(squad);
            yield return Fast(0.5f, 1f);

            // Right click on a visible enemy: attack, even if the stance is "Hold"
            squad[0].MoveTo(here + new Vector3(0f, 0f, 8f), 99f, false);
            yield return Fast(3f, 2f);
            game.Selection.Select(squad);
            yield return ClickAt(ScreenOf(target[0]), true);
            Check("Right click on enemy is an attack", squad[1].Fighter.Target == (ITarget)target[0], squad[1].Fighter.Target);
            yield return Fast(8f, 3f);
            Check("Attacked enemy falls", !target[0].Alive, target[0].Health);

            // F and left click: attack-move, every enemy on the way is fought
            List<Unit> blockers = Squad(UnitKind.Rifleman, 2, here + new Vector3(0f, 0f, 36f), Enemy, 180f);
            foreach (Unit unit in blockers) unit.Fighter.Stance = Stance.HoldPosition;
            yield return LookAt(here + new Vector3(0f, 0f, 44f), 50f);
            game.Selection.Select(squad);
            yield return Press(Key.F);
            Check("F waits for the target", game.Commands.Aiming, game.Commands.Aiming);
            yield return Shot("k05_attack_target");
            yield return ClickAt(ScreenAt(here + new Vector3(0f, 0f, 52f)), false);
            Check("Click starts the attack-move", !game.Commands.Aiming && CountMoving(squad) > 0, $"aiming {game.Commands.Aiming}, {CountMoving(squad)} moving");
            Time.timeScale = 3f;
            float end = Time.time + 40f;
            while (Living(blockers) > 0 && Time.time < end) yield return null;
            Time.timeScale = 1f;
            Check("Attack-move clears the way", Living(blockers) == 0, Living(blockers));
            yield return Fast(12f, 3f);
            Unit lead = squad.Find(unit => unit != null && unit.Alive);
            float left = lead == null ? -1f : Vector3.Distance(lead.Position, here + new Vector3(0f, 0f, 52f));
            Check("Squad then moves on to the goal", lead != null && left < 12f, $"{Living(squad)} left, {left:0.0} m before the goal");

            // Esc cancels aiming without pausing
            yield return Press(Key.F);
            yield return Press(Key.Escape);
            Check("Esc cancels aiming", !game.Commands.Aiming && !game.Paused, game.Paused);
            game.Selection.Clear();
            Clear(squad);
        }

        IEnumerator ColonistsDefend()
        {
            // A fresh Colonist away from the base, so only its pistol counts
            Unit colonist = Squad(UnitKind.Colonist, 1, Arena(100f), Colony, 0f)[0];
            Vector3 here = colonist.Position;
            yield return LookAt(here, 22f);
            List<Unit> raider = Squad(UnitKind.Rifleman, 1, here + colonist.transform.forward * 7f, Enemy, 0f);
            raider[0].Fighter.Stance = Stance.HoldPosition;
            int before = raider[0].Health;
            yield return Fast(3f, 1f);
            yield return Shot("k06_pistol");
            Check("Colonist draws the pistol and fights back", raider[0].Health < before, $"{before} -> {raider[0].Health}");
            Check("Pistol is weak", before - raider[0].Health <= 12, $"{before - raider[0].Health} damage in 3 s");
            Clear(raider);
            Clear(new List<Unit> { colonist });
            yield return Fast(1f, 1f);
        }

        IEnumerator BuildingsFall()
        {
            Vector3 here = Arena(-120f);
            Building target = game.Buildings.Create(BuildingType.SolarArray, here + new Vector3(0f, 0f, 15f), 180f, true, Enemy);
            List<Unit> rockets = Squad(UnitKind.RocketTrooper, 4, here, Colony, 0f);
            yield return LookAt(here + new Vector3(0f, 0f, 10f), 36f);
            yield return Fast(0.5f, 1f);
            Check("Enemy building in sight", target.Shown, target.Shown);
            game.Selection.Select(rockets);
            yield return ClickAt(ScreenAt(target.Center), true);
            Check("Right click on building is an attack", rockets[0].Fighter.Target == (ITarget)target, rockets[0].Fighter.Target);
            Time.timeScale = 3f;
            float end = Time.time + 60f;
            while (target.Alive && Time.time < end)
            {
                if (target.Health < target.Type.MaxHealth * 0.4f) break;
                yield return null;
            }
            Time.timeScale = 1f;
            yield return Fast(1.5f, 1f);
            yield return Shot("k07_damaged");
            Time.timeScale = 3f;
            while (target != null && target.Alive && Time.time < end) yield return null;
            Time.timeScale = 1f;
            Check("Building is destroyed", target == null || !target.Alive, target == null ? "gone" : $"{target.Health}");
            yield return Fast(1f, 1f);
            yield return Shot("k08_collapse");
            yield return Fast(4f, 1f);
            Check("Rubble is cleared", target == null, target == null);
            game.Selection.Clear();
            Clear(rockets);
        }
    }
}
#endif
