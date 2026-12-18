#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace MarsGame
{
    /// <summary>Tests the economy: mining, building, power, oxygen, training.</summary>
    public sealed partial class PlayTest
    {
        Colony Colony => game.Colony;

        IEnumerator Economy()
        {
            yield return Gathering();
            yield return Constructing();
            yield return Demolition();
            yield return PlacementRules();
            yield return Training();
            yield return Shortages();
        }

        List<Unit> All(UnitKind kind)
        {
            var result = new List<Unit>();
            foreach (Unit unit in game.Units.Units)
            {
                if (unit.Type.Kind == kind) result.Add(unit);
            }
            return result;
        }

        ResourceNode NearestField(ResourceKind kind)
        {
            ResourceNode best = null;
            foreach (ResourceNode node in game.Buildings.Nodes)
            {
                if (node.Kind != kind) continue;
                if (best == null || Vector3.Distance(node.Position, game.Map.Starts[0]) < Vector3.Distance(best.Position, game.Map.Starts[0])) best = node;
            }
            return best;
        }

        IEnumerator Fast(float gameSeconds, float scale = 6f)
        {
            Time.timeScale = scale;
            yield return new WaitForSeconds(gameSeconds);
            Time.timeScale = 1f;
        }

        Vector2 ScreenAt(Vector3 world) => game.Camera.View.WorldToScreenPoint(world);

        IEnumerator LookAt(Vector3 target, float zoom)
        {
            game.Camera.JumpTo(target);
            game.Camera.SetZoom(zoom);
            yield return Seconds(1.3f);
        }

        IEnumerator Gathering()
        {
            List<Unit> colonists = All(UnitKind.Colonist);
            ResourceNode ice = NearestField(ResourceKind.Ice);
            int before = Colony.Stock(ResourceKind.Ice);
            int amount = ice.Amount;
            // Bring them home first, the tests before sent them away
            for (int i = 0; i < colonists.Count; i++) colonists[i].MoveTo(game.Map.Starts[0] + Toward(13f) + Vector3.right * i * 1.6f, 99f, false);
            Time.timeScale = 5f;
            yield return UntilIdle(colonists, 30f);
            Time.timeScale = 1f;
            yield return LookAt(colonists[2].Position, 30f);
            yield return ClickAt(ScreenOf(colonists[2]), false);
            yield return ClickAt(ScreenOf(colonists[2]), false);
            Check("Colonists selected", game.Selection.Selected.Count == 5, game.Selection.Selected.Count);
            yield return LookAt(ice.Position, 30f);
            yield return ClickAt(ScreenAt(ice.Position + Vector3.up * 0.6f), true);
            Check("Right click sends to mining", !colonists[0].Worker.IsIdle, colonists[0].Worker.Activity);
            yield return Fast(60f);
            Check("Ice arrives at the base", Colony.Stock(ResourceKind.Ice) > before + 30, Colony.Stock(ResourceKind.Ice) - before);
            Check("Vorkommen schrumpft", ice.Amount < amount - 30, amount - ice.Amount);
            yield return Shot("e01_mining");
            foreach (Unit unit in colonists) unit.Worker.Gather(NearestField(ResourceKind.Iron));
            int iron = Colony.Stock(ResourceKind.Iron);
            yield return Fast(60f);
            Check("Iron arrives at the base", Colony.Stock(ResourceKind.Iron) > iron + 30, Colony.Stock(ResourceKind.Iron) - iron);
            foreach (Unit unit in colonists) unit.Stop();
        }

        /// <summary>Free building spot near a place.</summary>
        bool FindPlace(BuildingType type, Vector3 near, float yaw, out Vector3 place)
        {
            for (int i = 0; i < 900; i++)
            {
                float angle = i * 2.39996f;
                place = game.Map.OnGround(near + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (Mathf.Sqrt(i) * 1.1f));
                if (game.Buildings.CanPlace(type, place, yaw, out _)) return true;
            }
            place = near;
            return false;
        }

        float Yaw => Scenery.FacingCenter(game.Map.Starts[0]).eulerAngles.y;

        IEnumerator Constructing()
        {
            foreach (ResourceKind kind in new[] { ResourceKind.Ice, ResourceKind.Iron, ResourceKind.Silicon }) Colony.Add(kind, 3000);
            List<Unit> colonists = All(UnitKind.Colonist);
            for (int i = 0; i < colonists.Count; i++) colonists[i].MoveTo(game.Map.Starts[0] + Toward(13f) + Vector3.right * i * 1.5f, 99f, false);
            yield return Fast(8f);

            // Pylon via keyboard and mouse
            yield return LookAt(colonists[0].Position, 44f);
            yield return ClickAt(ScreenOf(colonists[0]), false);
            Check("Build menu visible, Energy first", game.Hud.Has("build-PowerPylon") && game.Hud.Has("build-tab-Defense")
                && !game.Hud.Has("build-Habitat"), game.Selection.Selected.Count);
            yield return Press(Key.P);
            Check("Key P starts the pylon", game.Placer.IsActive && game.Placer.Type.Kind == BuildingKind.PowerPylon, game.Placer.IsActive);
            FindPlace(BuildingType.PowerPylon, game.Map.Starts[0] + Toward(17f), Yaw, out Vector3 place);
            pointer = ScreenAt(place);
            SendMouse();
            yield return Seconds(0.5f);
            yield return Shot("e02_blueprint");
            float yaw = game.Placer.Yaw;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer, scroll = new Vector2(0f, 120f) });
            yield return null;
            yield return null;
            SendMouse();
            yield return null;
            Check("Mouse wheel turns the blueprint", Mathf.Abs(Mathf.DeltaAngle(game.Placer.Yaw, yaw)) > 10f, $"{yaw:0} -> {game.Placer.Yaw:0}");
            int count = Colony.Buildings.Count;
            int iron = Colony.Stock(ResourceKind.Iron);

            // Press, drag, release: the building faces the drag direction
            Vector2 anchor = pointer;
            leftHeld = true;
            SendMouse();
            yield return null;
            yield return null;
            Vector2 aim = ScreenAt(place + Vector3.right * 8f);
            for (int i = 1; i <= 10; i++)
            {
                pointer = Vector2.Lerp(anchor, aim, i / 10f);
                SendMouse();
                yield return null;
            }
            leftHeld = false;
            SendMouse();
            yield return null;
            yield return null;
            Check("Baustelle angelegt", Colony.Buildings.Count == count + 1 && !game.Placer.IsActive, Colony.Buildings.Count - count);
            Check("Kosten abgezogen", Colony.Stock(ResourceKind.Iron) == iron - 15, iron - Colony.Stock(ResourceKind.Iron));
            Building pylon = Colony.Buildings[Colony.Buildings.Count - 1];
            Check("Dragging turns the building", Mathf.Abs(Mathf.DeltaAngle(pylon.transform.eulerAngles.y, 90f)) < 6f && Vector3.Distance(pylon.Position, place) < 1f, $"{pylon.transform.eulerAngles.y:0} degrees");
            yield return Fast(16f, 4f);
            Check("Pylon finished and on the grid", pylon.IsFinished && pylon.Net != null, $"{pylon.Progress:0.00}");

            // The Colonists raise all buildings
            yield return Raise(BuildingType.SolarArray, colonists, "e03_solar");
            yield return Raise(BuildingType.Depot, colonists, "e04_depot");
            yield return Raise(BuildingType.BatteryBank, colonists, "e05_batterie");
            int limit = Colony.UnitLimit;
            yield return Raise(BuildingType.Habitat, colonists, "e06_habitat");
            yield return Fast(0.6f, 1f);
            Check("Habitat adds room", Colony.UnitLimit == limit + 8, Colony.UnitLimit);
            yield return Raise(BuildingType.Electrolyzer, colonists, "e07_elektrolyseur");
            yield return Fast(0.6f, 1f);
            Check("Electrolyzer supplies oxygen", Colony.OxygenSupply > 14.5f, Colony.OxygenSupply);
        }

        IEnumerator Raise(BuildingType type, List<Unit> crew, string label)
        {
            bool found = FindPlace(type, game.Map.Starts[0] + Toward(19f), Yaw, out Vector3 place);
            Building site = found ? game.Buildings.Order(type, place, Yaw) : null;
            Check($"Room for {type.Name}", site != null, found);
            if (site == null) yield break;
            foreach (Unit unit in crew) unit.Worker.Build(site, false);
            yield return LookAt(site.Position, 24f);
            Time.timeScale = 4f;
            float end = Time.realtimeSinceStartup + 40f;
            while (site.Progress < 0.55f && Time.realtimeSinceStartup < end) yield return null;
            Time.timeScale = 1f;
            yield return Seconds(0.4f);
            yield return Shot(label);
            Time.timeScale = 5f;
            while (!site.IsFinished && Time.realtimeSinceStartup < end) yield return null;
            Time.timeScale = 1f;
            Check($"{type.Name} finished", site.IsFinished, $"{site.Progress:0.00}");
        }

        int Demolishers()
        {
            int count = 0;
            foreach (Unit unit in All(UnitKind.Colonist)) count += unit.Worker.Activity.StartsWith("Demolishing") ? 1 : 0;
            return count;
        }

        IEnumerator Demolition()
        {
            Building battery = null;
            foreach (Building building in Colony.Buildings)
            {
                if (building.Type.Kind == BuildingKind.BatteryBank && building.IsFinished) battery = building;
            }
            List<Unit> colonists = All(UnitKind.Colonist);
            foreach (Unit unit in colonists) unit.Worker.Gather(NearestField(ResourceKind.Ice));
            yield return Fast(4f, 2f);
            int iron = Colony.Stock(ResourceKind.Iron);
            int silicon = Colony.Stock(ResourceKind.Silicon);
            yield return LookAt(battery.Position, 24f);
            game.Selection.Select(battery);
            yield return Seconds(0.3f);
            yield return Press(Key.Delete);
            Check("Demolition starts, building stops", battery.Demolishing && !battery.IsFinished && battery.Net == null, battery.Demolishing);
            Check("Two Colonists come to demolish", Demolishers() == 2, Demolishers());

            Time.timeScale = 3f;
            float end = Time.realtimeSinceStartup + 40f;
            while (battery != null && battery.Progress > 0.5f && Time.realtimeSinceStartup < end) yield return null;
            Time.timeScale = 1f;
            yield return Seconds(0.4f);
            yield return Shot("e06b_demolition");
            Time.timeScale = 4f;
            // Track the stock up to the last frame before the demolition, so deliveries do not count
            while (battery != null && Time.realtimeSinceStartup < end)
            {
                if (battery.Progress > 0f)
                {
                    iron = Colony.Stock(ResourceKind.Iron);
                    silicon = Colony.Stock(ResourceKind.Silicon);
                }
                yield return null;
            }
            int ironBack = Colony.Stock(ResourceKind.Iron) - iron;
            int siliconBack = Colony.Stock(ResourceKind.Silicon) - silicon;
            Time.timeScale = 1f;
            yield return Seconds(0.3f);
            Check("Building demolished", battery == null, battery == null ? "gone" : $"{battery.Progress:0.00}");
            Check("Demolition refunds half", ironBack == 30 && siliconBack == 10, $"+{ironBack} Iron, +{siliconBack} Silicon");
            Check("Selection cleared", game.Hud.Has("remove") == false, game.Selection.SelectedBuilding is null);
            yield return Fast(6f, 3f);
            int mining = 0;
            foreach (Unit unit in colonists) mining += unit.Worker.Activity.EndsWith("Ice") ? 1 : 0;
            Check("Helpers return to mining", mining == colonists.Count, $"{mining} of {colonists.Count}");
            foreach (Unit unit in colonists) unit.Stop();
        }

        IEnumerator PlacementRules()
        {
            Vector3 start = game.Map.Starts[0];
            Check("No building inside the Command Center", !game.Buildings.CanPlace(BuildingType.Depot, start, 0f, out string reason), reason);
            Check("No building on deposits", !game.Buildings.CanPlace(BuildingType.PowerPylon, NearestField(ResourceKind.Ice).Position, 0f, out reason), reason);
            Check("No building without a power grid", !game.Buildings.CanPlace(BuildingType.Depot, game.Map.OnGround(Vector3.zero), 0f, out reason), reason);
            FindPlace(BuildingType.SolarArray, start + Toward(19f), Yaw, out Vector3 place);
            int iron = Colony.Stock(ResourceKind.Iron);
            Building site = game.Buildings.Order(BuildingType.SolarArray, place, Yaw);
            game.Buildings.Remove(site);
            yield return null;
            Check("Cancelling refunds everything", Colony.Stock(ResourceKind.Iron) == iron, Colony.Stock(ResourceKind.Iron) - iron);
        }

        IEnumerator Training()
        {
            yield return LookAt(game.Map.Starts[0], 50f);
            game.Selection.Clear();
            yield return ClickAt(ScreenAt(game.CommandCenter.Position + Vector3.up * 3f), false);
            Check("Command Center clickable", game.Selection.SelectedBuilding == game.CommandCenter, game.Selection.SelectedBuilding);
            int before = game.Units.Units.Count;
            yield return Press(Key.C);
            yield return Press(Key.C);
            Check("Training queued", game.CommandCenter.Queue.Count == 2, game.CommandCenter.Queue.Count);
            game.CommandCenter.SetRally(NearestField(ResourceKind.Ice).Position, NearestField(ResourceKind.Ice));
            yield return Fast(6f, 4f);
            yield return Shot("e08_training");
            yield return Fast(34f);
            Check("New units are there", game.Units.Units.Count == before + 2, game.Units.Units.Count - before);
            List<Unit> colonists = All(UnitKind.Colonist);
            Check("New Colonist starts mining at once", !colonists[colonists.Count - 1].Worker.IsIdle, colonists[colonists.Count - 1].Worker.Activity);
        }

        IEnumerator Shortages()
        {
            // More consumers than power: everything runs slower, but keeps going
            for (int i = 0; i < 5; i++)
            {
                if (FindPlace(BuildingType.Electrolyzer, game.Map.Starts[0] + Toward(20f), Yaw, out Vector3 place)) game.Buildings.Create(BuildingType.Electrolyzer, place, Yaw, true);
            }
            foreach (Building building in Colony.Buildings) building.Charge = 0f;
            // At night, since the buildings need little power now
            float daytime = DayCycle.Time;
            DayCycle.SetForTest(400f);
            yield return Fast(2f, 1f);
            Building consumer = null;
            foreach (Building building in Colony.Buildings)
            {
                if (building.Type.Kind == BuildingKind.Electrolyzer) consumer = building;
            }
            Check("Power shortage slows down", Colony.PowerShort && consumer.Efficiency > 0.1f && consumer.Efficiency < 0.95f, $"{consumer.Efficiency:0.00}");
            DayCycle.SetForTest(daytime);
            yield return LookAt(consumer.Position, 40f);
            yield return Shot("e09_power_shortage");

            // Without electrolyzers the air only lasts for fourteen: weaker, but nobody dies
            foreach (Building building in new List<Building>(Colony.Buildings))
            {
                if (building.Type.Kind == BuildingKind.Electrolyzer) game.Buildings.Remove(building);
            }
            for (int i = Colony.Persons; i < 19; i++) game.Units.Spawn(UnitKind.Colonist, game.Map.Starts[0] + Toward(34f) + new Vector3(i % 8 * 1.6f, 0f, i / 8 * 1.6f), 0f);
            int count = game.Units.Units.Count;
            yield return Fast(260f, 10f);
            Unit weak = First(game.Units.Units, UnitKind.Colonist);
            Check("Oxygen shortage weakens", Colony.Suffocating && weak.Vigor < 0.9f, $"{weak.Vigor:0.00}, reserve {Colony.OxygenReserve:0.00}");
            Check("Nobody dies, health stays at half", game.Units.Units.Count == count && weak.Health == weak.Type.MaxHealth / 2, weak.Health);
            // Enough room, so only the air holds training back
            for (int i = 0; i < 3; i++)
            {
                if (FindPlace(BuildingType.Habitat, game.Map.Starts[0] + Toward(20f), Yaw, out Vector3 room)) game.Buildings.Create(BuildingType.Habitat, room, Yaw, true);
            }
            yield return Fast(1f, 1f);
            string reason = Colony.WhyNotTrain(UnitType.Get(UnitKind.Colonist));
            Check("Training waits for air", reason != null && reason.Contains("oxygen"), $"{reason}, room {count} of {Colony.UnitLimit}");
        }

        // ---- Close-ups ----

        IEnumerator EconomyShowcase()
        {
            yield return Press(Key.F1);
            foreach (ResourceKind kind in new[] { ResourceKind.Ice, ResourceKind.Iron, ResourceKind.Silicon }) Colony.Add(kind, 3000);
            Vector3 start = game.Map.Starts[0];
            yield return View(start, 40f, "w01_base");

            // Mining at all three deposits
            List<Unit> colonists = All(UnitKind.Colonist);
            foreach (ResourceKind kind in new[] { ResourceKind.Ice, ResourceKind.Iron, ResourceKind.Silicon })
            {
                ResourceNode node = NearestField(kind);
                foreach (Unit unit in colonists) unit.Worker.Gather(node);
                yield return Fast(kind == ResourceKind.Silicon ? 24f : 12f, 4f);
                yield return View(node.Position, 15f, $"w02_{kind}");
            }
            ResourceNode half = NearestField(ResourceKind.Ice);
            half.Take(half.Capacity * 11 / 20);
            foreach (Unit unit in colonists) unit.Worker.Gather(half);
            yield return Fast(14f, 4f);
            yield return View(half.Position, 15f, "w03_ice_half");

            // Colonist construction sites
            foreach (BuildingType type in new[] { BuildingType.Habitat, BuildingType.Electrolyzer, BuildingType.Depot, BuildingType.SolarArray, BuildingType.BatteryBank, BuildingType.PowerPylon })
            {
                if (!FindPlace(type, start + Toward(21f), Yaw + 180f, out Vector3 place)) continue;
                Building site = game.Buildings.Order(type, place, Yaw + 180f);
                foreach (Unit unit in colonists) unit.Worker.Build(site, false);
                float zoom = 9f + type.OuterRadius * 1.9f;
                yield return LookAt(site.Position, zoom);
                Time.timeScale = 3f;
                float end = Time.realtimeSinceStartup + 40f;
                while (site.Progress < 0.45f && Time.realtimeSinceStartup < end) yield return null;
                Time.timeScale = 1f;
                yield return Seconds(0.5f);
                yield return Shot($"w04_{type.Kind}_site");
                Time.timeScale = 4f;
                while (!site.IsFinished && Time.realtimeSinceStartup < end) yield return null;
                Time.timeScale = 1f;
                Check($"{type.Name} finished", site.IsFinished, $"{site.Progress:0.00}");
                yield return Seconds(4.5f);
                yield return Shot($"w05_{type.Kind}");
                if (type.Kind != BuildingKind.Habitat) continue;
                // A look through the window into the living room
                yield return LookAt(site.transform.TransformPoint(new Vector3(0.75f, 1.6f, 2.62f)), 5f);
                for (int i = 0; i < 4; i++)
                {
                    yield return Seconds(2.2f);
                    yield return Shot($"w05_Habitat_window{i}");
                }
            }

            // The depot crane at work
            foreach (Building building in Colony.Buildings)
            {
                if (building.Type.Kind != BuildingKind.Depot) continue;
                building.GetComponentInChildren<DepotVisual>().Receive(ResourceKind.Ice);
                yield return LookAt(building.Position, 15f);
                yield return Seconds(1.7f);
                yield return Shot("w06_depot_crane");
            }
            // Demolition: the Colonists take the battery bank apart
            foreach (Building building in Colony.Buildings)
            {
                if (building.Type.Kind != BuildingKind.BatteryBank) continue;
                game.Buildings.Demolish(building);
                yield return LookAt(building.Position, 14f);
                Time.timeScale = 2f;
                float end = Time.realtimeSinceStartup + 30f;
                while (building != null && building.Progress > 0.55f && Time.realtimeSinceStartup < end) yield return null;
                Time.timeScale = 1f;
                yield return Seconds(0.3f);
                yield return Shot("w07_demolition");
                break;
            }
            game.Selection.Select(game.CommandCenter);
            yield return View(start + Toward(12f), 62f, "w08_colony");
        }
    }
}
#endif
