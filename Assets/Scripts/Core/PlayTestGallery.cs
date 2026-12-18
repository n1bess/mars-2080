#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>
    /// Presentation screenshots: a grown colony, an army on the march, a battle, dusk, night and a sandstorm.
    /// Usage: "Mars 2080.exe" -screen-width 1920 -screen-height 1080 -gallery -playtest OUTPUT_FOLDER
    /// </summary>
    public sealed partial class PlayTest
    {
        IEnumerator Gallery()
        {
            game.Hud.HideHelp();
            Debug.developerConsoleEnabled = false;
            Vector3 home = game.Map.Starts[0];
            float facing = Scenery.FacingCenter(home).eulerAngles.y;

            // The start page as the player first sees it
            game.Hud.ShowTitle();
            yield return Seconds(2.5f);
            yield return Shot("g01_title");
            game.Hud.Title.Close();
            yield return Seconds(0.5f);

            DayCycle.SetForTest(120f);
            BuildColony(home, facing);
            List<Unit> workers = PutWorkersToWork(home);
            yield return Fast(12f, 3f);

            ShowHud(false);
            game.Camera.TurnTo(facing + 35f);
            yield return View(home + Toward(18f), 74f, "g02_colony_overview", 3f);
            game.Camera.TurnTo(facing - 50f);
            yield return View(home + Toward(10f), 34f, "g03_colony_close", 3f);

            ResourceNode ice = NearestField(ResourceKind.Ice);
            if (ice != null)
            {
                game.Camera.TurnTo(facing + 120f);
                yield return View(ice.Position, 19f, "g04_ice_mining", 3f);
            }

            // An army sets out from the gate
            Vector3 front = home + Toward(58f);
            List<Unit> army = March(front, facing);
            yield return Fast(3f, 1f);
            game.Camera.TurnTo(facing + 180f);
            yield return View(front + Toward(6f), 36f, "g05_army_march", 1.5f);
            game.Camera.TurnTo(facing + 90f);
            yield return View(front + Toward(10f), 32f, "g05b_army_march", 1.2f);

            // Battle in the middle of the valley
            yield return GalleryBattle();

            // The colony at dusk and at night
            game.Camera.TurnTo(facing + 35f);
            DayCycle.SetForTest(DayCycle.SunsetAt - 4f);
            yield return View(home + Toward(14f), 52f, "g08_colony_dusk", 3f);
            DayCycle.SetForTest(400f);
            game.Camera.TurnTo(facing - 20f);
            yield return View(home + Toward(8f), 40f, "g09_colony_night", 3f);

            // A sandstorm rolls towards the colony
            DayCycle.SetForTest(140f);
            Vector3 spot = game.Map.OnGround(home + Toward(30f));
            Weather.Advance(game.Match.Clock);
            Storm storm = Weather.Add(StormKind.Sand, game.Match.Clock + 20f, 40f);
            storm.Start = game.Match.Clock - (Weather.ArrivalAt(storm, spot) - storm.Start) + 12f;
            Weather.Advance(game.Match.Clock);
            game.Camera.TurnTo(facing + 200f);
            yield return LookAt(spot, 78f);
            yield return Fast(5f, 1f);
            yield return Shot("g10_sandstorm");
            storm.Start -= 400f;
            Weather.Advance(game.Match.Clock);
            yield return Fast(4f, 1f);

            // In play: the army selected, with the full interface
            ShowHud(true);
            game.Hud.HideHelp();
            List<Unit> living = army.FindAll(unit => unit != null && unit.Alive);
            game.Selection.Select(living);
            Vector3 center = Vector3.zero;
            foreach (Unit unit in living) center += unit.Position;
            if (living.Count > 0) center /= living.Count;
            game.Camera.TurnTo(facing + 180f);
            yield return View(center, 40f, "g11_in_play", 2f);
            game.Selection.Select(new List<Unit>());
            report.Add($"Gallery: {workers.Count} workers, {army.Count} soldiers");
        }

        void ShowHud(bool visible)
        {
            foreach (UIDocument document in FindObjectsByType<UIDocument>())
            {
                document.rootVisualElement.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        /// <summary>A grown colony around the Command Center: homes, power, industry, defence.</summary>
        void BuildColony(Vector3 home, float facing)
        {
            Colony.Add(ResourceKind.Ice, 2000);
            Colony.Add(ResourceKind.Iron, 2000);
            Colony.Add(ResourceKind.Silicon, 800);
            BuildingType[] inner =
            {
                BuildingType.Reactor, BuildingType.Habitat, BuildingType.Habitat, BuildingType.SolarArray, BuildingType.SolarArray,
                BuildingType.BatteryBank, BuildingType.Electrolyzer, BuildingType.Depot, BuildingType.Habitat, BuildingType.MedBay,
                BuildingType.SolarArray, BuildingType.SolarArray, BuildingType.Barracks, BuildingType.VehicleFactory,
                BuildingType.DroneHangar, BuildingType.RepairBay, BuildingType.SupplyPad, BuildingType.Habitat
            };
            int ring = 0;
            foreach (BuildingType type in inner) Raise(type, home, 20f + 4f * (ring++ % 3), 44f, facing);

            // Turrets and a wall with a gate across the way to the valley
            Raise(BuildingType.GunTurret, home + Toward(46f) + Side(14f), 0f, 8f, facing);
            Raise(BuildingType.GunTurret, home + Toward(46f) + Side(-14f), 0f, 8f, facing);
            Raise(BuildingType.MissileTurret, home + Toward(40f) + Side(26f), 0f, 8f, facing);
            Raise(BuildingType.SensorMast, home + Toward(34f) + Side(-28f), 0f, 8f, facing);
            Vector3 wall = home + Toward(50f), along = Side(1f).normalized;
            float wallYaw = Mathf.Atan2(-along.z, along.x) * Mathf.Rad2Deg;
            for (int i = -6; i <= 6; i++)
            {
                if (i == 1 || i == -1) continue;
                BuildingType type = i == 0 ? BuildingType.Gate : BuildingType.Wall;
                float offset = i == 0 ? 0f : (Mathf.Abs(i) * 3f + 1.5f) * Mathf.Sign(i);
                Vector3 piece = game.Map.OnGround(wall + along * offset);
                if (game.Buildings.CanPlace(type, piece, wallYaw, out _)) game.Buildings.Create(type, piece, wallYaw, true, Colony);
            }
            Building tower = Raise(BuildingType.TerraformingTower, home + Toward(-6f) + Side(36f), 0f, 14f, facing);
            if (tower == null) Raise(BuildingType.TerraformingTower, home, 34f, 60f, facing);
        }

        Vector3 Side(float distance) => Quaternion.Euler(0f, 90f, 0f) * Toward(distance);

        /// <summary>Finds the first free place on rings around the anchor and puts up a finished building there.</summary>
        Building Raise(BuildingType type, Vector3 anchor, float near, float far, float facing)
        {
            for (float radius = near; radius <= far; radius += 3f)
            {
                int samples = Mathf.Max(1, Mathf.RoundToInt(radius * 0.8f));
                for (int i = 0; i < samples; i++)
                {
                    float angle = (i * 137.5f + radius * 11f) * Mathf.Deg2Rad;
                    Vector3 spot = game.Map.OnGround(anchor + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
                    float yaw = Mathf.Round((facing + Random.Range(-1, 2) * 90f) / 15f) * 15f;
                    // Power comes once the pylons and the reactor stand, so only space and ground count here
                    if (!game.Buildings.CanPlace(type, spot, yaw, out string why)
                        && !(why != null && (why.StartsWith("Out of power") || why.StartsWith("The power line")))) continue;
                    if (!type.SpreadsPower && !type.Freestanding && !PowerNear(spot)) Raise(BuildingType.PowerPylon, spot, 6f, 14f, facing);
                    return game.Buildings.Create(type, spot, yaw, true, Colony);
                }
            }
            return null;
        }

        /// <summary>Open, level ground near the middle of the valley, away from deposits.</summary>
        Vector3 FlattestOpenGround(Vector3 across)
        {
            Vector3 best = Arena(0f);
            float bestScore = float.MaxValue;
            Vector3 side = Vector3.Cross(Vector3.up, across);
            for (float a = -60f; a <= 60f; a += 6f)
            {
                for (float b = -30f; b <= 30f; b += 6f)
                {
                    Vector3 spot = game.Map.OnGround(Arena(a) + across * b);
                    if (NearestDepositDistance(spot) < 24f) continue;
                    float low = float.MaxValue, high = float.MinValue;
                    for (int i = 0; i < 24; i++)
                    {
                        float angle = i * 15f * Mathf.Deg2Rad, radius = 8f + (i % 3) * 10f;
                        float y = game.Map.OnGround(spot + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius).y;
                        low = Mathf.Min(low, y);
                        high = Mathf.Max(high, y);
                    }
                    float score = high - low + Mathf.Abs(a) * 0.01f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = spot;
                    }
                }
            }
            return best;
        }

        float NearestDepositDistance(Vector3 spot)
        {
            float best = float.MaxValue;
            foreach (ResourceNode node in game.Buildings.Nodes) best = Mathf.Min(best, Vector3.Distance(node.Position, spot));
            return best;
        }

        bool PowerNear(Vector3 spot)
        {
            foreach (Building other in Colony.Buildings)
            {
                if (other.Alive && other.Type.SpreadsPower && other.EdgeDistance(spot) <= other.Type.SupplyRadius - 4f) return true;
            }
            return false;
        }

        /// <summary>Colonists at the nearest deposits, plus rovers bringing ice home.</summary>
        List<Unit> PutWorkersToWork(Vector3 home)
        {
            var workers = new List<Unit>();
            foreach (ResourceKind kind in new[] { ResourceKind.Ice, ResourceKind.Iron, ResourceKind.Ice, ResourceKind.Silicon })
            {
                ResourceNode node = NearestField(kind);
                if (node == null) continue;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 at = Vector3.Lerp(home, node.Position, 0.8f) + new Vector3(i * 1.6f, 0f, 0f);
                    UnityEngine.AI.NavMesh.SamplePosition(at, out UnityEngine.AI.NavMeshHit hit, 6f, UnityEngine.AI.NavMesh.AllAreas);
                    Unit worker = game.Units.Spawn(UnitKind.Colonist, hit.hit ? hit.position : at, 0f, Colony);
                    worker.Worker?.Gather(node);
                    workers.Add(worker);
                }
            }
            return workers;
        }

        /// <summary>A mixed army in wedge formation, marching out towards the valley.</summary>
        List<Unit> March(Vector3 front, float facing)
        {
            var army = new List<Unit>();
            army.AddRange(Squad(UnitKind.SiegeTank, 1, front, Colony, facing));
            army.AddRange(Squad(UnitKind.CombatRover, 3, front + Toward(-6f), Colony, facing));
            army.AddRange(Squad(UnitKind.SecurityMech, 2, front + Toward(-11f), Colony, facing));
            army.AddRange(Squad(UnitKind.Rifleman, 8, front + Toward(-16f), Colony, facing));
            army.AddRange(Squad(UnitKind.RocketTrooper, 4, front + Toward(-22f), Colony, facing));
            army.AddRange(Squad(UnitKind.ArtilleryRover, 2, front + Toward(-27f), Colony, facing));
            foreach (Unit unit in army) unit.Shape = FormationShape.Wedge;
            Vector3 goal = front + Toward(60f);
            foreach (Unit unit in army) unit.MoveTo(goal + (unit.Position - front), 3.2f, false);
            return army;
        }

        IEnumerator GalleryBattle()
        {
            Vector3 across = (game.Map.Starts[1] - game.Map.Starts[0]).normalized;
            Vector3 middle = FlattestOpenGround(across);
            float yaw = Quaternion.LookRotation(across).eulerAngles.y;
            var ours = new List<Unit>();
            ours.AddRange(Squad(UnitKind.Rifleman, 8, middle - across * 9f, Colony, yaw));
            ours.AddRange(Squad(UnitKind.CombatRover, 2, middle - across * 16f, Colony, yaw));
            ours.AddRange(Squad(UnitKind.SecurityMech, 2, middle - across * 20f, Colony, yaw));
            var theirs = new List<Unit>();
            theirs.AddRange(Squad(UnitKind.Rifleman, 8, middle + across * 9f, Enemy, yaw + 180f));
            theirs.AddRange(Squad(UnitKind.RocketTrooper, 4, middle + across * 15f, Enemy, yaw + 180f));
            theirs.AddRange(Squad(UnitKind.CombatRover, 2, middle + across * 20f, Enemy, yaw + 180f));
            game.Camera.TurnTo(yaw + 70f);
            game.Camera.JumpTo(middle);
            game.Camera.SetZoom(32f);
            yield return Fast(3f, 1f);
            yield return Shot("g06_battle");
            game.Camera.TurnTo(yaw - 60f);
            game.Camera.SetZoom(18f);
            yield return Fast(1.4f, 1f);
            yield return Shot("g07_battle_close");
            yield return Fast(10f, 3f);
            Clear(ours);
            Clear(theirs);
        }
    }
}
#endif
