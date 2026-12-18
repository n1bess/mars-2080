#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MarsGame
{
    /// <summary>Stage 5: research, the new buildings and units, riding, drones, upgrades and factions. Run with -expansion.</summary>
    public sealed partial class PlayTest
    {
        IEnumerator Expansion()
        {
            Colony.Add(ResourceKind.Ice, 5000);
            Colony.Add(ResourceKind.Iron, 5000);
            Colony.Add(ResourceKind.Silicon, 5000);
            yield return Research();
            yield return NewBuildings();
            yield return NewUnits();
            yield return Riding();
            yield return Specials();
            yield return Upgrades();
            yield return Factions();
            yield return DayAndNight();
            yield return Walls();
        }

        /// <summary>Solar power follows the sun, batteries carry the night, the electrolyzers' ice use shows in the bar.</summary>
        IEnumerator DayAndNight()
        {
            Building solar = null, lab = hall;
            foreach (Building building in Colony.Buildings)
            {
                if (building.Type.Kind == BuildingKind.SolarArray && solar == null) solar = building;
            }
            // Two banks carry the barracks and the factory through the night
            Building battery = Make(BuildingType.BatteryBank, lab.Position + new Vector3(0f, 0f, -16f));
            Building spare = Make(BuildingType.BatteryBank, lab.Position + new Vector3(-5f, 0f, -16f));
            DayCycle.SetForTest(150f);
            yield return Fast(4f, 1f);
            float daySupply = Colony.PowerSupply;
            Check("Solar Array gives full power at noon", Mathf.Approximately(solar.Output, solar.Type.Power), solar.Output);
            battery.Charge = battery.Storage;
            spare.Charge = spare.Storage;

            // Electrolyzer working for extra colonists
            Make(BuildingType.Electrolyzer, lab.Position + new Vector3(0f, 0f, 16f));
            List<Unit> crowd = Squad(UnitKind.Colonist, 12, lab.Position + new Vector3(-16f, 0f, 16f), Colony, 0f);
            yield return Fast(3f, 1f);
            Check("Ice use of the electrolyzers is shown", Colony.IcePerMinute > 0f, $"{Colony.IcePerMinute:0.0}/min, {Colony.Persons} people");
            yield return Shot("x20_ice_drain");

            // Dusk
            DayCycle.SetForTest(DayCycle.SunsetAt - 4f);
            yield return LookAt(lab.Position + new Vector3(0f, 0f, 10f), 46f);
            yield return Fast(2f, 1f);
            yield return Shot("x21_dusk");

            // Night
            DayCycle.SetForTest(400f);
            yield return Fast(3f, 1f);
            Check("Solar Array gives nothing at night", solar.Output == 0f, solar.Output);
            Check("Night supply is lower", Colony.PowerSupply < daySupply, $"{daySupply:0} -> {Colony.PowerSupply:0}");
            float before = battery.Charge;
            yield return Fast(5f, 1f);
            Check("Battery Bank carries the night", battery.Charge < before && lab.Efficiency > 0.99f, $"{before:0} -> {battery.Charge:0}, lab {lab.Efficiency:0.00}");
            Check("Clock shows the night", DayCycle.IsNight && DayCycle.UntilChange > 0f, DayCycle.UntilChange);
            yield return Shot("x22_night");
            Building pad = null;
            foreach (Building building in Colony.Buildings) if (building.Type.Kind == BuildingKind.SupplyPad) pad = building;
            yield return LookAt(pad.Position, 40f);
            yield return Fast(8f, 1f);
            yield return Shot("x23_night_base");

            // Dawn: the arrays unfold again
            DayCycle.SetForTest(DayCycle.CycleSeconds - 6f);
            DayCycle.Paused = false;
            yield return LookAt(solar.Position, 18f);
            yield return Fast(4f, 1f);
            yield return Shot("x24_dawn");
            yield return Fast(30f, 3f);
            DayCycle.Paused = true;
            Check("Sun is back after dawn", DayCycle.Sunlight > 0.9f && !DayCycle.IsNight, DayCycle.Sunlight);
            Clear(crowd);
        }

        /// <summary>Lab, tree window, ordering, completion, effect and an unlocked unit.</summary>
        IEnumerator Walls()
        {
            // A free strip of ground for a few wall pieces
            Vector3 start = Vector3.zero;
            bool found = false;
            for (float r = 0f; r < 40f && !found; r += 4f)
            {
                for (int a = 0; a < 12 && !found; a++)
                {
                    Vector3 spot = game.Map.OnGround(Arena(-30f) + new Vector3(0f, 0f, -30f) + Quaternion.Euler(0f, a * 30f, 0f) * Vector3.forward * r);
                    bool free = true;
                    for (int k = -1; k <= 3 && free; k++) free = game.Buildings.CanPlace(BuildingType.Wall, spot + new Vector3(k * 3f, 0f, 0f), 0f, out _, Colony)
                        && game.Buildings.CanPlace(BuildingType.Wall, spot + new Vector3(k * 3f, 0f, 4f), 0f, out _, Colony);
                    if (!free) continue;
                    start = spot;
                    found = true;
                }
            }
            Check("Free ground for the wall test", found, start);
            if (!found) yield break;
            Building first = Make(BuildingType.Wall, start);
            Building second = Make(BuildingType.Wall, start + new Vector3(3f, 0f, 0f));
            yield return null;

            // Past the end of the line: carry on the same way
            bool snapped = game.Buildings.WallSnap(start + new Vector3(-3.8f, 0f, 0.2f), Colony, out Vector3 at, out Vector3 way);
            Check("Wall suggestion past the end carries the line on", snapped && Vector3.Dot(way, Vector3.left) > 0.99f && Flat(at - (start + new Vector3(-3f, 0f, 0f))) < 0.2f, $"{at - start} {way}");
            // Beside the wall: a new line at a right angle, towards the cursor
            snapped = game.Buildings.WallSnap(start + new Vector3(-0.6f, 0f, -2.2f), Colony, out at, out way);
            Check("Wall suggestion beside the wall turns towards the cursor", snapped && Vector3.Dot(way, Vector3.back) > 0.99f && Vector3.Dot(at - start, Vector3.back) > 1.5f, $"{at - start} {way}");
            snapped = game.Buildings.WallSnap(start + new Vector3(4f, 0f, 2.2f), Colony, out at, out way);
            Check("Wall suggestion on the other side turns the other way", snapped && Vector3.Dot(way, Vector3.forward) > 0.99f, $"{at - start} {way}");
            Check("Suggested piece fits", game.Buildings.CanPlace(BuildingType.Wall, at, Mathf.Atan2(-way.z, way.x) * Mathf.Rad2Deg, out string why, Colony), why);
            Check("No suggestion far from walls", !game.Buildings.WallSnap(start + new Vector3(0f, 0f, 12f), Colony, out _, out _), "");

            // A gate set into the wall takes the place of both pieces
            Check("Gate snaps onto two wall pieces", game.Buildings.GateSnap(start + new Vector3(0.8f, 0f, 0.4f), Colony, out Vector3 gateAt, out float gateYaw)
                && Flat(gateAt - (start + new Vector3(1.5f, 0f, 0f))) < 0.2f && Mathf.Abs(Mathf.DeltaAngle(gateYaw, 0f)) < 1f, $"{gateAt - start} {gateYaw:0}");
            Check("Gate fits into the wall", game.Buildings.CanPlace(BuildingType.Gate, gateAt, gateYaw, out why, Colony), why);
            // Longer wall for the picture: the gate goes into the middle
            Make(BuildingType.Wall, start + new Vector3(-3f, 0f, 0f));
            Make(BuildingType.Wall, start + new Vector3(6f, 0f, 0f));
            Colony.Add(ResourceKind.Iron, 100);
            int iron = Colony.Stock(ResourceKind.Iron);
            Building gate = game.Buildings.Order(BuildingType.Gate, gateAt, gateYaw, Colony);
            // Checked at once: the Auto Drill from before keeps delivering iron
            int after = Colony.Stock(ResourceKind.Iron);
            yield return null;
            Check("Gate replaces the wall pieces", gate != null && first == null && second == null, $"gate {gate != null}, walls {first != null} {second != null}");
            Check("Iron of the wall pieces comes back", after == iron - BuildingType.Gate.Cost.Iron + 2 * BuildingType.Wall.Cost.Iron, $"{iron} -> {after}");
            Check("A lone wall piece takes no gate", !game.Buildings.GateSnap(start + new Vector3(30f, 0f, 30f), Colony, out _, out _), "");
            if (gate != null) gate.SetProgressForTest(1f);
            yield return LookAt(start + new Vector3(1.5f, 0f, 0f), 30f);
            yield return Shot("x25_gate_in_wall");
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        // Barracks set up next to the research arena, used again for the day and night and the faction kits
        Building hall;

        IEnumerator Research()
        {
            Vector3 here = Arena(-60f);
            Make(BuildingType.PowerPylon, here);
            for (int i = 0; i < 3; i++) Make(BuildingType.SolarArray, here + new Vector3(-7f + i * 7f, 0f, -10f));
            Building factory = Make(BuildingType.VehicleFactory, here + new Vector3(12f, 0f, 6f));
            ResearchBook book = Colony.Research;
            UnitKind own = Colony.Faction == Faction.Tharsis ? UnitKind.DroneSwarm : UnitKind.SiegeTank;
            Check("Only the faction speciality needs research", Colony.WhyLocked(UnitType.Get(own)) != null
                && Colony.WhyLocked(UnitType.Get(UnitKind.ArtilleryRover)) == null && Colony.WhyLocked(UnitType.Get(UnitKind.StrikeDrone)) == null
                && Colony.WhyLocked(UnitType.Get(UnitKind.CargoDrone)) == null, Colony.WhyLocked(UnitType.Get(own)));
            Check("Locked tower cannot be placed", Colony.WhyLocked(BuildingType.TerraformingTower) != null, Colony.WhyLocked(BuildingType.TerraformingTower));

            yield return Press(Key.F2);
            Check("F2 opens the research window", game.Hud.ResearchOpen, game.Hud.ResearchOpen);
            yield return Shot("x01_research_window");
            yield return Press(Key.F2);

            hall = Make(BuildingType.Barracks, here + new Vector3(-12f, 0f, 6f));
            yield return LookAt(game.CommandCenter.Position, 30f);
            bool ordered = book.Order(ResearchKind.DrillBits) && book.Order(ResearchKind.VehiclePlating) && book.Order(ResearchKind.Speciality1);
            Check("Entries can be ordered, also on top of planned ones", ordered && book.Queue.Count + (book.WorkOf(game.CommandCenter) != null ? 1 : 0) == 3, string.Join(", ", book.Queue));
            Check("No research needs another one first", book.Order(ResearchKind.CarryingFrames), book.WhyNot(ResearchKind.CarryingFrames));
            yield return Fast(2f, 1f);
            Check("The Command Center researches", book.WorkOf(game.CommandCenter) == ResearchKind.DrillBits, book.WorkOf(game.CommandCenter));
            yield return Press(Key.F2);
            yield return Shot("x02_research_running");
            yield return Press(Key.F2);
            Time.timeScale = 20f;
            float end = Time.time + 900f;
            while (!book.Has(ResearchKind.Speciality1) && Time.time < end) yield return null;
            Time.timeScale = 1f;
            Check("One entry after the other", book.Has(ResearchKind.DrillBits) && book.Has(ResearchKind.Speciality1), book.DoneCount);
            Check("Drill Bits speed up mining", Mathf.Approximately(book.MiningSpeed, 1.2f), book.MiningSpeed);
            UnitKind special = Colony.Faction == Faction.Tharsis ? UnitKind.DroneSwarm : UnitKind.SiegeTank;
            Check("Researched speciality is unlocked", Colony.WhyLocked(UnitType.Get(special)) == null, Colony.WhyLocked(UnitType.Get(special)));
            Clear(factory);
        }

        /// <summary>Every new building stands, works and plays its animation without errors.</summary>
        IEnumerator NewBuildings()
        {
            Vector3 here = Arena(-60f) + new Vector3(0f, 0f, 34f);
            here = game.Map.OnGround(here);
            Make(BuildingType.PowerPylon, here);
            Make(BuildingType.Reactor, here + new Vector3(-12f, 0f, 0f));
            var standing = new List<Building>
            {
                Make(BuildingType.SupplyPad, here + new Vector3(12f, 0f, 0f)),
                Make(BuildingType.DroneHangar, here + new Vector3(12f, 0f, 12f)),
                Make(BuildingType.RepairBay, here + new Vector3(-12f, 0f, 12f)),
                Make(BuildingType.MedBay, here + new Vector3(0f, 0f, -12f)),
                Make(BuildingType.MissileTurret, here + new Vector3(-6f, 0f, -22f)),
                Make(BuildingType.SensorMast, here + new Vector3(6f, 0f, -22f)),
                Make(BuildingType.Shelter, here + new Vector3(20f, 0f, -12f)),
            };
            Check("New buildings stand", standing.TrueForAll(b => b != null && b.Alive && b.IsFinished), standing.Count);
            yield return LookAt(here, 44f);
            yield return Fast(3f, 1f);
            yield return Shot("x03_new_buildings");

            Vector3 vent = game.Map.Vents[0];
            Check("Geothermal Plant needs a vent", !game.Buildings.CanPlace(BuildingType.GeothermalPlant, here + new Vector3(0f, 0f, 30f), 0f, out string why, Colony), why);
            Make(BuildingType.PowerPylon, vent + new Vector3(8f, 0f, 0f));
            Check("Geothermal Plant fits on a vent", game.Buildings.CanPlace(BuildingType.GeothermalPlant, vent, 0f, out why, Colony), why);
            Building plant = Make(BuildingType.GeothermalPlant, vent);
            yield return LookAt(plant.Position, 24f);
            yield return Fast(2f, 1f);
            yield return Shot("x04_geothermal");
            Check("Geothermal Plant gives power", plant.Type.Power > 0f && plant.IsFinished, plant.Type.Power);
        }

        /// <summary>All new units spawn with their visuals; drones fly at height and travel.</summary>
        IEnumerator NewUnits()
        {
            Vector3 here = Arena(60f);
            UnitKind[] kinds =
            {
                UnitKind.Sniper, UnitKind.ArtilleryRover, UnitKind.TransportRover, UnitKind.SecurityMech,
                UnitKind.SiegeTank, UnitKind.MobileOutpost, UnitKind.ReconDrone, UnitKind.StrikeDrone,
                UnitKind.CargoDrone, UnitKind.DroneSwarm,
            };
            var all = new List<Unit>();
            for (int i = 0; i < kinds.Length; i++)
            {
                all.Add(game.Units.Spawn(kinds[i], game.Map.OnGround(here + new Vector3((i % 6 - 2.5f) * 6f, 0f, (i / 6) * 9f)), 180f, Colony));
            }
            Check("All new units spawn", all.TrueForAll(u => u != null && u.Alive), all.Count);
            yield return LookAt(here + new Vector3(0f, 0f, 4f), 40f);
            yield return Fast(2f, 1f);
            yield return Shot("x05_new_units");

            Unit drone = all.Find(u => u.Type.Kind == UnitKind.StrikeDrone);
            float lift = drone.Center.y - game.Map.OnGround(drone.Position).y;
            Check("Drones fly high above the ground", lift > 5f, lift);
            Vector3 goal = game.Map.OnGround(here + new Vector3(0f, 0f, -30f));
            drone.MoveTo(goal, float.MaxValue, false);
            yield return Fast(12f, 3f);
            float left = Vector2.Distance(new Vector2(drone.Position.x, drone.Position.z), new Vector2(goal.x, goal.z));
            Check("Drone flies to its goal", left < 4f, left);

            // Mech against riflemen: spins up and fires
            Unit mech = all.Find(u => u.Type.Kind == UnitKind.SecurityMech);
            List<Unit> foes = Squad(UnitKind.Rifleman, 3, mech.Position + new Vector3(0f, 0f, -12f), Enemy, 0f);
            yield return LookAt(mech.Position + new Vector3(0f, 0f, -6f), 22f);
            yield return Fast(1.6f, 1f);
            yield return Shot("x06_mech_fires");
            yield return Fight(new List<Unit> { mech }, foes, 40f);
            Check("Security Mech beats riflemen", Living(foes) == 0 && mech.Alive, $"{Living(foes)} left, mech {mech.Health}");

            // Artillery: never fires below its minimum range, but reaches far
            Unit gun = all.Find(u => u.Type.Kind == UnitKind.ArtilleryRover);
            List<Unit> near = Squad(UnitKind.Rifleman, 1, gun.Position + new Vector3(0f, 0f, -5f), Enemy, 0f);
            near[0].Fighter.Stance = Stance.HoldPosition;
            Squad(UnitKind.Rifleman, 1, gun.Position + new Vector3(30f, 0f, -26f), Enemy, 0f)[0].Fighter.Stance = Stance.HoldPosition;
            yield return Fast(4f, 1f);
            ITarget target = gun.Fighter.Target;
            Check("Artillery ignores enemies too close", target == null || target != (ITarget)near[0], target);
            Clear(all, near, foes);
            foreach (Unit unit in new List<Unit>(game.Units.Units)) if (unit.Owner == Enemy && unit.Alive && Vector3.Distance(unit.Position, gun.Position) < 50f) unit.Hit(10000f, null, unit.Position);
            yield return Fast(1f, 1f);
        }

        /// <summary>Transport Rover and Shelter take people in and let them out again.</summary>
        IEnumerator Riding()
        {
            Vector3 here = Arena(60f) + new Vector3(0f, 0f, 30f);
            here = game.Map.OnGround(here);
            Unit rover = game.Units.Spawn(UnitKind.TransportRover, here, 0f, Colony);
            List<Unit> squad = Squad(UnitKind.Rifleman, 4, here + new Vector3(0f, 0f, -9f), Colony, 0f);
            yield return LookAt(here, 24f);
            game.Selection.Select(squad);
            yield return null;
            foreach (Unit unit in squad) unit.Board(rover);
            yield return Fast(1.2f, 1f);
            yield return Shot("x07_boarding");
            yield return Fast(8f, 2f);
            Check("Four riflemen board the Transport Rover", MarsGame.Riding.Riders(game.Units, rover) == 4, MarsGame.Riding.Riders(game.Units, rover));
            Vector3 goal = game.Map.OnGround(here + new Vector3(20f, 0f, 0f));
            rover.MoveTo(goal, float.MaxValue, false);
            yield return Fast(10f, 3f);
            Check("Riders travel inside", squad.TrueForAll(u => Vector3.Distance(u.Position, rover.Position) < 3f), Vector3.Distance(squad[0].Position, rover.Position));
            MarsGame.Riding.Unload(game.Units, rover);
            yield return Fast(1.5f, 1f);
            yield return Shot("x08_unloaded");
            Check("Unload lets everybody out", MarsGame.Riding.Riders(game.Units, rover) == 0 && squad.TrueForAll(u => u.Inside == null), MarsGame.Riding.Riders(game.Units, rover));

            // Shelter: up to six people, fire from inside
            Building shelter = Make(BuildingType.Shelter, here + new Vector3(-16f, 0f, 0f));
            foreach (Unit unit in squad) unit.Board(shelter);
            yield return Fast(20f, 3f);
            Unit outside = squad.Find(u => u.Inside == null);
            Check("Riflemen take cover in the Shelter", MarsGame.Riding.Riders(game.Units, shelter) == 4,
                outside == null ? "all in" : $"{MarsGame.Riding.Riders(game.Units, shelter)} in, outside {shelter.EdgeDistance(outside.Position):0.0} m away: {outside.Diagnose()}");
            List<Unit> raiders = Squad(UnitKind.Rifleman, 2, shelter.Position + new Vector3(0f, 0f, -16f), Enemy, 0f);
            yield return Fight(squad, raiders, 30f);
            Check("Sheltered riflemen fire from inside", Living(raiders) == 0, Living(raiders));
            MarsGame.Riding.Unload(game.Units, shelter);
            Clear(squad, raiders, new List<Unit> { rover });
            yield return Fast(1f, 1f);
        }

        /// <summary>Supply Pad, Auto Drill, Med Bay, Repair Bay, Minefield and the Mobile Outpost.</summary>
        IEnumerator Specials()
        {
            // Supply Pad
            Building pad = null;
            foreach (Building building in Colony.Buildings) if (building.Type.Kind == BuildingKind.SupplyPad) pad = building;
            SupplyPadTrade trade = pad.GetComponent<SupplyPadTrade>();
            int ice = Colony.Stock(ResourceKind.Ice);
            Check("Supply Pad takes an order", trade.Order(ResourceKind.Iron, ResourceKind.Ice), trade.WhyNot(ResourceKind.Iron));
            yield return LookAt(pad.Position, 26f);
            yield return Fast(1.5f, 1f);
            yield return Shot("x09_capsule_launch");
            Time.timeScale = 6f;
            float end = Time.time + 60f;
            while (trade.Flight < 0.93f && trade.Ordered.HasValue && Time.time < end) yield return null;
            Time.timeScale = 1f;
            yield return Shot("x10_capsule_landing");
            yield return Fast(3f, 1f);
            Check("Capsule brings Ice", Colony.Stock(ResourceKind.Ice) >= ice + 70, Colony.Stock(ResourceKind.Ice) - ice);

            // Auto Drill beside a free iron deposit
            ResourceNode node = null;
            foreach (ResourceNode candidate in game.Buildings.Nodes)
            {
                if (candidate.Kind == ResourceKind.Iron && Vector3.Distance(candidate.transform.position, game.Map.Starts[0]) > 40f
                    && Vector3.Distance(candidate.transform.position, game.Map.Starts[1]) > 40f) node = candidate;
            }
            Vector3 drillSpot = Vector3.zero;
            Make(BuildingType.PowerPylon, game.Map.OnGround(node.transform.position + new Vector3(0f, 0f, 9f)));
            Make(BuildingType.SolarArray, game.Map.OnGround(node.transform.position + new Vector3(0f, 0f, 15f)));
            bool found = false;
            for (float r = 5f; r < 12f && !found; r += 1f)
            {
                for (int a = 0; a < 16 && !found; a++)
                {
                    Vector3 spot = game.Map.OnGround(node.transform.position + Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward * r);
                    if (game.Buildings.CanPlace(BuildingType.AutoDrill, spot, 0f, out _, Colony))
                    {
                        drillSpot = spot;
                        found = true;
                    }
                }
            }
            Check("Auto Drill finds a place by the deposit", found, node.transform.position);
            if (found)
            {
                Building drill = Make(BuildingType.AutoDrill, drillSpot);
                int iron = Colony.Stock(ResourceKind.Iron);
                yield return LookAt(drill.Position, 20f);
                yield return Fast(2f, 1f);
                yield return Shot("x11_auto_drill");
                yield return Fast(26f, 6f);
                Check("Auto Drill mines on its own", Colony.Stock(ResourceKind.Iron) > iron, Colony.Stock(ResourceKind.Iron) - iron);
            }

            // Med Bay and Repair Bay
            Building med = null, bay = null;
            foreach (Building building in Colony.Buildings)
            {
                if (building.Type.Kind == BuildingKind.MedBay) med = building;
                if (building.Type.Kind == BuildingKind.RepairBay) bay = building;
            }
            Unit patient = game.Units.Spawn(UnitKind.Rifleman, med.Position + med.transform.forward * (med.Type.Size.y * 0.5f + 2f), 0f, Colony);
            Unit wreck = game.Units.Spawn(UnitKind.CombatRover, bay.Position + bay.transform.forward * (bay.Type.Size.y * 0.5f + 3f), 0f, Colony);
            patient.Hit(patient.MaxHealth * 0.6f, null, patient.Position);
            wreck.Hit(wreck.MaxHealth * 0.6f, null, wreck.Position);
            int hurt = patient.Health, broken = wreck.Health;
            yield return LookAt(bay.Position, 26f);
            yield return Fast(2f, 1f);
            yield return Shot("x12_repair_bay");
            yield return Fast(10f, 3f);
            Check("Med Bay heals people", patient.Health > hurt, $"{hurt} -> {patient.Health}");
            Check("Repair Bay repairs vehicles", wreck.Health > broken, $"{broken} -> {wreck.Health}");
            Clear(new List<Unit> { patient, wreck });


            // Minefield
            // On a proper building spot, like a player would place it
            Vector3 field = game.Map.OnGround(Arena(30f));
            for (int i = 0; i < 40 && !game.Buildings.CanPlace(BuildingType.Minefield, field, 0f, out _, Colony); i++)
            {
                field = game.Map.OnGround(Arena(30f) + Quaternion.Euler(0f, i * 37f, 0f) * Vector3.forward * (2f + i * 0.6f));
            }
            Building mines = Make(BuildingType.Minefield, field);
            Unit victim = game.Units.Spawn(UnitKind.Rifleman, field + new Vector3(0f, 0f, -12f), 0f, Enemy);
            victim.MoveTo(field + new Vector3(0f, 0f, 12f), float.MaxValue, false);
            yield return LookAt(field, 22f);
            float closest = float.MaxValue;
            Time.timeScale = 2f;
            end = Time.time + 24f;
            while (Time.time < end && mines.Alive && victim.Alive)
            {
                closest = Mathf.Min(closest, mines.EdgeDistance(victim.Position));
                yield return null;
            }
            Time.timeScale = 1f;
            Check("Minefield goes off under an enemy", !mines.Alive && (!victim.Alive || victim.Health < victim.MaxHealth),
                $"mines {mines.Alive}, hp {victim.Health}, closest {closest:0.0} m, {victim.Diagnose()}");
            Clear(new List<Unit> { victim });

            // Mobile Outpost unfolds into a Forward Base
            Unit outpost = game.Units.Spawn(UnitKind.MobileOutpost, game.Map.OnGround(Arena(0f) + new Vector3(0f, 0f, -20f)), 0f, Colony);
            yield return Fast(1f, 1f);
            Check("Mobile Outpost may unfold here", game.Buildings.WhyNotDeploy(outpost) == null, game.Buildings.WhyNotDeploy(outpost));
            Building forward = game.Buildings.Deploy(outpost);
            yield return LookAt(forward.Position, 22f);
            Time.timeScale = 4f;
            end = Time.time + 60f;
            while (!forward.IsFinished && Time.time < end) yield return null;
            Time.timeScale = 1f;
            yield return Fast(1.5f, 1f);
            yield return Shot("x14_forward_base_unfolding");
            yield return Fast(4f, 1f);
            Check("Forward Base sets itself up", forward.IsFinished, forward.Progress);
            yield return Shot("x15_forward_base");
        }

        /// <summary>Upgrade levels show on the models.</summary>
        IEnumerator Upgrades()
        {
            Vector3 here = game.Map.OnGround(Arena(60f) + new Vector3(0f, 0f, -26f));
            Unit rover = game.Units.Spawn(UnitKind.CombatRover, here, 200f, Colony);
            Unit soldier = game.Units.Spawn(UnitKind.Rifleman, here + new Vector3(4f, 0f, 0f), 200f, Colony);
            yield return LookAt(here, 14f);
            yield return Fast(1f, 1f);
            Check("Vehicle Plating shows, Infantry Armour not yet", Shown(rover, "Upg_Plating1") && Shown(rover, "Upg_Plating2") && !Shown(soldier, "Upg_Armour1"),
                $"{Shown(rover, "Upg_Plating1")} {Shown(rover, "Upg_Plating2")} {Shown(soldier, "Upg_Armour1")}");
            yield return Shot("x16_before_upgrades");
            Colony.Research.GrantForTest(ResearchKind.InfantryArmour);
            yield return Fast(1f, 1f);
            Check("Vehicle Plating shows both levels", Shown(rover, "Upg_Plating1") && Shown(rover, "Upg_Plating2"), Shown(rover, "Upg_Plating2"));
            Check("Infantry Armour shows both levels", Shown(soldier, "Upg_Armour1") && Shown(soldier, "Upg_Armour2"), Shown(soldier, "Upg_Armour2"));
            yield return Shot("x17_after_upgrades");
            Clear(new List<Unit> { rover, soldier });
        }

        static bool Shown(Unit unit, string part)
        {
            foreach (Transform child in unit.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == part) return child.gameObject.activeInHierarchy;
            }
            return false;
        }

        /// <summary>The faction switch repaints skins and swaps the add-ons; the opponent takes the other one.</summary>
        IEnumerator Factions()
        {
            Building lab = hall;
            yield return LookAt(lab.Position, 22f);
            game.SetPlayerFaction(Faction.Tharsis);
            yield return Fast(1f, 1f);
            Check("Tharsis kit shows", KitShown(lab, "Tharsis_") && !KitShown(lab, "Union_"), Colony.Faction);
            yield return Shot("x18_tharsis");
            game.SetPlayerFaction(Faction.SolarUnion);
            yield return Fast(1f, 1f);
            Check("Union kit shows after the switch", KitShown(lab, "Union_") && !KitShown(lab, "Tharsis_"), Colony.Faction);
            Check("Opponent plays the other faction", Enemy.Faction == Faction.Tharsis, Enemy.Faction);
            yield return Shot("x19_union");
        }

        static bool KitShown(Building building, string prefix)
        {
            foreach (Transform child in building.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.StartsWith(prefix) && child.gameObject.activeInHierarchy) return true;
            }
            return false;
        }

        Building Make(BuildingType type, Vector3 position, float yaw = 0f) => game.Buildings.Create(type, game.Map.OnGround(position), yaw, true, Colony);

        void Clear(Building factory)
        {
            while (factory.Queue.Count > 0) factory.CancelTraining(0);
        }
    }
}
#endif
