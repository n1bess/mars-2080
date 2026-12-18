#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace MarsGame
{
    public sealed partial class PlayTest
    {
        /// <summary>Barracks, vehicle factory, wall line, gate and gun turret on a base of its own.</summary>
        IEnumerator Military()
        {
            Vector3 here = Arena(55f);
            Building Make(BuildingType type, Vector3 offset, float yaw = 0f) => game.Buildings.Create(type, here + offset, yaw, true, Colony);
            Make(BuildingType.PowerPylon, Vector3.zero);
            for (int i = 0; i < 4; i++) Make(BuildingType.SolarArray, new Vector3(-9f + i * 6.5f, 0f, -9f));
            Make(BuildingType.Habitat, new Vector3(-2f, 0f, -17f));
            Make(BuildingType.Electrolyzer, new Vector3(9f, 0f, -17f));
            Building barracks = Make(BuildingType.Barracks, new Vector3(-12f, 0f, 5f));
            Building factory = Make(BuildingType.VehicleFactory, new Vector3(12f, 0f, 6f));
            yield return LookAt(barracks.Position + new Vector3(0f, 0f, 2f), 26f);
            yield return Fast(3f, 1f);

            // Barracks: buttons, training, drill
            game.Selection.Select(barracks);
            yield return null;
            int before = game.Units.CountOwnedBy(Colony);
            yield return Press(Key.R);
            yield return Press(Key.T);
            Check("Barracks trains via R and T", barracks.Queue.Count == 2, string.Join(", ", barracks.Queue));
            yield return Shot("k09_barracks");
            Time.timeScale = 6f;
            float end = Time.time + 60f;
            while (barracks.Queue.Count > 0 && Time.time < end) yield return null;
            Time.timeScale = 1f;
            Check("Rifleman and Rocket Trooper leave the barracks", game.Units.CountOwnedBy(Colony) == before + 2,
                $"{game.Units.CountOwnedBy(Colony) - before} neu, {barracks.Waiting}");

            // Vehicle factory: the door rises when the rover comes out. Big units need silicon now, more than the start stock
            Colony.Add(ResourceKind.Silicon, 300);
            Colony.Add(ResourceKind.Iron, 800);
            yield return LookAt(factory.Position + new Vector3(0f, 0f, 6f), 30f);
            game.Selection.Select(factory);
            yield return null;
            yield return Press(Key.B);
            Check("Vehicle factory builds a Combat Rover via B", factory.Queue.Count == 1 && factory.Queue[0] == UnitKind.CombatRover, string.Join(", ", factory.Queue));
            Time.timeScale = 6f;
            end = Time.time + 80f;
            while (factory.Queue.Count > 0 && factory.TrainingProgress < 0.6f && Time.time < end) yield return null;
            Time.timeScale = 1f;
            yield return Shot("k10_factory");
            Time.timeScale = 6f;
            while (factory.Queue.Count > 0 && Time.time < end) yield return null;
            Time.timeScale = 1f;
            yield return Fast(1.2f, 1f);
            yield return Shot("k11_roller_door");
            Check("Combat Rover rolls out of the factory", factory.Queue.Count == 0, factory.Waiting);
            game.Selection.Clear();

            // Wall: drawn as a line, piece by piece, without a pylon
            Vector3 lineStart = FlatSpot(here, 6, false);
            List<Unit> crew = Squad(UnitKind.Colonist, 3, lineStart + new Vector3(4f, 0f, -6f), Colony, 0f);
            yield return LookAt(lineStart + new Vector3(8f, 0f, 0f), 34f);
            int walls = CountKind(BuildingKind.Wall);
            game.Selection.Select(crew);
            yield return Seconds(0.4f);
            // Defense is the fourth category
            Vector2 tabAt = game.Hud.ScreenCenterOf("build-tab-Defense");
            yield return ClickAt(tabAt, false);
            yield return Seconds(0.3f);
            // The simulated click on this tab sometimes does not arrive (only in this spot, and never while traced):
            // noted in the log and clicked once more, so the wall checks still run
            if (game.Hud.PickedAt(tabAt)?.ClassListContains("build-tab-on") != true)
            {
                Debug.Log("[Mars] Test note: the simulated click on the Defense tab did not arrive, clicking again");
                yield return ClickAt(tabAt, false);
                yield return Seconds(0.3f);
            }
            yield return Press(Key.N);
            Check("N starts the wall", game.Placer.IsActive && game.Placer.Type == BuildingType.Wall, game.Placer.Type?.Name);
            yield return DragWorld(lineStart, lineStart + new Vector3(15f, 0f, 0f), "k12_mauerplan");
            int placed = CountKind(BuildingKind.Wall) - walls;
            Check("Dragging places a whole wall line", placed >= 5, placed);
            Time.timeScale = 6f;
            end = Time.time + 90f;
            while (Time.time < end && !AllWallsDone()) yield return null;
            Time.timeScale = 1f;
            Check("Colonists finish the wall", AllWallsDone(), placed);
            yield return Fast(1f, 1f);
            yield return Shot("k13_wall");
            Clear(crew);

            // Gate: opens for own units, stays shut for the enemy
            Vector3 gateAt = FlatSpot(here, 1, true);
            Building gate = game.Buildings.Create(BuildingType.Gate, gateAt, 0f, true, Colony);
            NavMeshObstacle leaf = null;
            foreach (NavMeshObstacle obstacle in gate.GetComponentsInChildren<NavMeshObstacle>()) if (!obstacle.carving) leaf = obstacle;
            yield return LookAt(gateAt, 24f);
            List<Unit> intruder = Squad(UnitKind.Rifleman, 1, gateAt + new Vector3(0f, 0f, 5f), Enemy, 180f);
            intruder[0].Fighter.Stance = Stance.HoldPosition;
            yield return Fast(2.5f, 1f);
            Check("Gate stays shut for enemies", leaf != null && leaf.enabled, leaf != null && leaf.enabled);
            Clear(intruder);
            yield return Fast(0.5f, 1f);
            List<Unit> friend = Squad(UnitKind.Rifleman, 1, gateAt + new Vector3(0f, 0f, -9f), Colony, 0f);
            friend[0].MoveTo(gateAt + new Vector3(0f, 0f, 9f), 99f, false);
            yield return Fast(1.5f, 1f);
            yield return Shot("k14_gate");
            Check("Gate opens for own units", leaf != null && !leaf.enabled, leaf != null && leaf.enabled);
            yield return Fast(4f, 1f);
            Check("Own unit passes through the gate", friend[0].Position.z - gateAt.z > 3f || Vector3.Distance(friend[0].Position, gateAt + new Vector3(0f, 0f, 9f)) < 3f,
                $"{Vector3.Distance(friend[0].Position, gateAt + new Vector3(0f, 0f, 9f)):0.0} m before the goal");
            Clear(friend);

            // Gun turret: fires with power, silent without
            Building turret = Make(BuildingType.GunTurret, new Vector3(0f, 0f, 14f));
            yield return LookAt(turret.Position + new Vector3(0f, 0f, 6f), 30f);
            yield return Fast(1f, 1f);
            List<Unit> raiders = Squad(UnitKind.Rifleman, 3, turret.Position + new Vector3(0f, 0f, 17f), Enemy, 180f);
            foreach (Unit raider in raiders) raider.Fighter.Stance = Stance.HoldPosition;
            yield return Fast(2f, 1f);
            yield return Shot("k15_turret");
            Time.timeScale = 3f;
            end = Time.time + 40f;
            while (Living(raiders) > 0 && Time.time < end) yield return null;
            Time.timeScale = 1f;
            Check("Gun turret stops infantry", Living(raiders) == 0, $"{Living(raiders)} left, turret {turret.Health:0} HP, power {turret.Efficiency:0.00}");
            Clear(raiders);
            game.Selection.Clear();
            yield return Outpost();
        }

        /// <summary>The enemy outpost stands, lies in fog and only shows itself to a scout.</summary>
        IEnumerator Outpost()
        {
            Vector3 home = game.Map.Starts[1];
            Quaternion facing = Scenery.FacingCenter(home);
            // Earlier tests parked own vehicles nearby
            foreach (Unit unit in new List<Unit>(game.Units.Units))
            {
                if (unit.Owner == Colony && unit.Alive && Vector3.Distance(unit.Position, home) < 70f) unit.Hit(10000f, null, unit.Position);
            }
            yield return Fast(0.6f, 1f);
            int buildings = 0, hidden = 0;
            foreach (Building building in Enemy.Buildings)
            {
                buildings++;
                hidden += building.Shown ? 0 : 1;
            }
            Check("Outpost with wall, gate, turrets and barracks", buildings >= 20 && CountOwn(Enemy, BuildingKind.GunTurret) == 2 && CountOwn(Enemy, BuildingKind.Gate) == 1, buildings);
            Check("Outpost lies in fog", hidden == buildings, $"{hidden} of {buildings} hidden");
            Check("Guard stands ready", game.Units.CountOwnedBy(Enemy) >= 11, game.Units.CountOwnedBy(Enemy));
            List<Unit> scout = Squad(UnitKind.Rover, 1, game.Map.OnGround(home + facing * new Vector3(0f, 0f, 40f)), Colony, facing.eulerAngles.y + 180f);
            scout[0].Fighter.Stance = Stance.HoldPosition;
            yield return LookAt(home + facing * new Vector3(0f, 0f, 14f), 44f);
            yield return Fast(2f, 1f);
            int seen = 0;
            foreach (Building building in Enemy.Buildings) seen += building.Shown ? 1 : 0;
            Check("Scout reveals the front of the outpost", seen > 0, seen);
            yield return Shot("k16_outpost");
            Clear(scout);
        }

        /// <summary>Images for stage 3: outpost, assault on it, own barracks, factory, wall and gate.</summary>
        IEnumerator CombatShowcase()
        {
            yield return Press(Key.F1);
            Colony.SelfSufficient = true;
            foreach (ResourceKind kind in new[] { ResourceKind.Ice, ResourceKind.Iron, ResourceKind.Silicon }) Colony.Add(kind, 3000);
            Vector3 home = game.Map.Starts[1];
            Quaternion facing = Scenery.FacingCenter(home);
            Vector3 At(float x, float z) => game.Map.OnGround(home + facing * new Vector3(x, 0f, z));

            // A scout reveals the outpost
            // Scouts in front of and beside the outpost, just out of turret range
            var scouts = new List<Unit>();
            scouts.AddRange(Squad(UnitKind.Rover, 1, At(0f, 42f), Colony, facing.eulerAngles.y + 180f));
            scouts.AddRange(Squad(UnitKind.Rover, 1, At(-27f, -2f), Colony, facing.eulerAngles.y + 90f));
            scouts.AddRange(Squad(UnitKind.Rover, 1, At(27f, -2f), Colony, facing.eulerAngles.y - 90f));
            foreach (Unit unit in scouts) unit.Fighter.Stance = Stance.HoldPosition;
            yield return Fast(1f, 1f);
            yield return View(At(0f, 2f), 40f, "c01_outpost", 2f);
            yield return View(At(-9f, 6f), 19f, "c02_enemy_barracks", 3f);
            yield return View(At(6.5f, 16f), 11f, "c03_turret_wall");

            // Assault on the gate
            var army = new List<Unit>();
            army.AddRange(Squad(UnitKind.Rifleman, 8, At(-4f, 46f), Colony, facing.eulerAngles.y + 180f));
            army.AddRange(Squad(UnitKind.RocketTrooper, 4, At(-4f, 52f), Colony, facing.eulerAngles.y + 180f));
            army.AddRange(Squad(UnitKind.CombatRover, 2, At(10f, 50f), Colony, facing.eulerAngles.y + 180f));
            foreach (Unit unit in army) unit.Fighter.AttackMove(At(0f, 4f));
            Clear(scouts);
            yield return Fast(7f, 1f);
            yield return View(At(0f, 26f), 30f, "c04_attack", 0.3f);
            yield return Fast(2.5f, 1f);
            yield return View(At(-2f, 22f), 17f, "c05_battle_close", 0.2f);
            yield return Fast(3f, 1f);
            yield return View(At(4f, 18f), 14f, "c06_battle_gate", 0.2f);
            yield return Fast(18f, 2f);
            yield return View(At(0f, 14f), 28f, "c07_after_the_assault", 0.5f);

            // Own base, the camera looks at the fronts
            Vector3 start = game.Map.Starts[0];
            game.Camera.TurnTo(Yaw + 200f);
            if (FindPlace(BuildingType.Barracks, start + Toward(26f) + Quaternion.Euler(0f, Yaw, 0f) * new Vector3(-12f, 0f, 0f), Yaw, out Vector3 place))
            {
                Building barracks = game.Buildings.Create(BuildingType.Barracks, place, Yaw, true);
                yield return Fast(3f, 1f);
                yield return View(barracks.Position + Quaternion.Euler(0f, Yaw, 0f) * new Vector3(0f, 0f, 2f), 18f, "c08_drill", 2.5f);
                barracks.Enqueue(UnitKind.Rifleman);
            }
            if (FindPlace(BuildingType.VehicleFactory, start + Toward(26f) + Quaternion.Euler(0f, Yaw, 0f) * new Vector3(13f, 0f, 0f), Yaw, out place))
            {
                Building factory = game.Buildings.Create(BuildingType.VehicleFactory, place, Yaw, true);
                factory.Enqueue(UnitKind.CombatRover);
                Time.timeScale = 6f;
                float end = Time.realtimeSinceStartup + 30f;
                while (factory.TrainingProgress < 0.5f && Time.realtimeSinceStartup < end) yield return null;
                Time.timeScale = 1f;
                yield return View(factory.Position + Quaternion.Euler(0f, Yaw, 0f) * new Vector3(0f, 0f, 4f), 21f, "c09_factory_sparks", 2f);
                Time.timeScale = 6f;
                while (factory.Queue.Count > 0 && Time.realtimeSinceStartup < end + 30f) yield return null;
                Time.timeScale = 1f;
                yield return View(factory.Position + Quaternion.Euler(0f, Yaw, 0f) * new Vector3(0f, 0f, 7f), 24f, "c10_rover_rolls_out", 1.2f);
            }
        }

        int CountOwn(Colony owner, BuildingKind kind)
        {
            int count = 0;
            foreach (Building building in owner.Buildings) count += building.Type.Kind == kind ? 1 : 0;
            return count;
        }

        /// <summary>Level, free spot for a wall line along x or a gate with free access in front and behind.</summary>
        Vector3 FlatSpot(Vector3 around, int pieces, bool gate)
        {
            for (float radius = 26f; radius < 90f; radius += 6f)
            {
                for (int step = 0; step < 24; step++)
                {
                    float angle = step / 24f * Mathf.PI * 2f;
                    Vector3 candidate = game.Map.OnGround(around + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
                    if (Fits(candidate, pieces, gate)) return candidate;
                }
            }
            return around + new Vector3(0f, 0f, 30f);
        }

        bool Fits(Vector3 spot, int pieces, bool gate)
        {
            BuildingType type = gate ? BuildingType.Gate : BuildingType.Wall;
            for (int i = 0; i < pieces; i++)
            {
                if (!game.Buildings.CanPlace(type, spot + Vector3.right * (i * type.Size.x), 0f, out _)) return false;
            }
            // Foreign units nearby would hold the gate open
            foreach (Unit unit in game.Units.Units)
            {
                if (unit.Alive && Vector3.Distance(unit.Position, spot) < 16f) return false;
            }
            // One must be able to walk in front and behind
            for (int x = -2; x <= pieces * 2; x++)
            {
                for (int z = -4; z <= 4; z++)
                {
                    Vector3 point = spot + new Vector3(x * 1.5f, 0f, z * 2.5f);
                    if (Mathf.Abs(game.Map.HeightAt(point.x, point.z) - spot.y) > 1.2f) return false;
                }
            }
            return true;
        }

        int CountKind(BuildingKind kind)
        {
            int count = 0;
            foreach (Building building in Colony.Buildings) count += building.Type.Kind == kind ? 1 : 0;
            return count;
        }

        bool AllWallsDone()
        {
            foreach (Building building in Colony.Buildings)
            {
                if (building.Type.Kind == BuildingKind.Wall && !building.IsFinished) return false;
            }
            return true;
        }

        IEnumerator DragWorld(Vector3 from, Vector3 to, string shot)
        {
            pointer = ScreenAt(from);
            SendMouse();
            yield return null;
            yield return null;
            leftHeld = true;
            SendMouse();
            yield return null;
            for (int i = 1; i <= 16; i++)
            {
                pointer = ScreenAt(Vector3.Lerp(from, to, i / 16f));
                SendMouse();
                yield return null;
            }
            yield return null;
            yield return Shot(shot);
            leftHeld = false;
            SendMouse();
            yield return null;
            yield return null;
        }
    }
}
#endif
