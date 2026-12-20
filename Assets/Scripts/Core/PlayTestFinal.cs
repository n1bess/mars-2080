#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine.UIElements;
using UnityEngine;

namespace MarsGame
{
    /// <summary>Stage 7 and the feedback round after it: sound, settings, saving, the practice map and the new rules. Run with -final.</summary>
    public sealed partial class PlayTest
    {
        IEnumerator FinalTest()
        {
            game.Hud.HideHelp();
            yield return OpenView("match start");
            yield return TitleCheck();
            yield return OpenView("after the start page");
            yield return SoundCheck();
            yield return SettingsCheck();
            yield return FeedbackRound();
            yield return PowerLineCheck();
            yield return FormationCheck();
            yield return SaveAndLoad();
            yield return PracticeCheck();
            yield return LargeMap();
        }

        /// <summary>Formations with heavy units in front, and taking units out of the selection with a right click.</summary>
        IEnumerator FormationCheck()
        {
            // Open, level ground with a clear way 28 m ahead
            Vector3 spot = Arena(12f), ahead = new Vector3(0f, 0f, 28f);
            for (int i = 0; i < 200; i++)
            {
                float angle = i * 0.61f, radius = 30f + i * 0.5f;
                Vector3 candidate = game.Map.OnGround(game.Map.Starts[0] + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
                Vector3 end = game.Map.OnGround(candidate + ahead);
                if (Vector3.Distance(candidate, game.Map.Starts[0]) < 34f || !UnityEngine.AI.NavMesh.SamplePosition(candidate, out _, 0.8f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                if (Mathf.Abs(end.y - candidate.y) > 1.2f || !Level(candidate) || !Level(end)) continue;
                if (UnityEngine.AI.NavMesh.Raycast(candidate + new Vector3(-9f, 0f, 0f), end + new Vector3(9f, 0f, 0f), out _, UnityEngine.AI.NavMesh.AllAreas)) continue;
                if (UnityEngine.AI.NavMesh.Raycast(candidate + new Vector3(9f, 0f, 0f), end + new Vector3(-9f, 0f, 0f), out _, UnityEngine.AI.NavMesh.AllAreas)) continue;
                spot = candidate;
                break;
            }
            UnitKind[] kinds = { UnitKind.ArtilleryRover, UnitKind.Rifleman, UnitKind.Rifleman, UnitKind.CombatRover, UnitKind.Rifleman, UnitKind.Sniper };
            var group = new System.Collections.Generic.List<Unit>();
            for (int i = 0; i < kinds.Length; i++)
            {
                // On walkable ground, not on a deposit or a building
                Vector3 place = game.Map.OnGround(spot + new Vector3((i - 2.5f) * 3f, 0f, 0f));
                NavigationMap.TryFindGround(place, 6f, out place);
                group.Add(game.Units.Spawn(kinds[i], place, 0f));
            }
            game.Selection.Select(group);
            yield return Seconds(0.4f);
            Check("A group gets formation buttons", game.Hud.Has("formation-Line") && game.Hud.Has("formation-Block") && game.Hud.Has("formation-Wedge"), "");
            // UI Toolkit takes clicks only in the window in front, as with the other clicks of this test
            bool focused = Application.isFocused;
            if (focused) yield return ClickAt(game.Hud.ScreenCenterOf("formation-Wedge"), false);
            else
            {
                report.Add("SKIPPED Formation and card clicks, window without focus");
                foreach (Unit unit in group) unit.Shape = FormationShape.Wedge;
            }
            yield return Seconds(0.3f);
            Check("The group takes the chosen shape", group.All(unit => unit.Shape == FormationShape.Wedge), group[0].Shape);
            Vector3 goal = game.Map.OnGround(spot + ahead);
            Formation.Move(group, goal, false);
            yield return Fast(30f, 5f);
            // The planned places, heading north: the rover at the tip, the artillery in the last row
            var places = new System.Collections.Generic.Dictionary<Unit, float>();
            foreach ((Unit unit, Vector3 slot) in Formation.Plan(group, goal, Vector3.forward)) places[unit] = slot.z - goal.z;
            float rover = places[group[3]], artillery = places[group[0]];
            float lastRow = places.Values.Min();
            bool roverLeads = places.Where(entry => entry.Key != group[3]).All(entry => entry.Value < rover - 1f);
            Check("Heavy units lead, artillery follows at the back", roverLeads && Mathf.Approximately(artillery, lastRow),
                $"rover {rover:0.0}, artillery {artillery:0.0}, last row {lastRow:0.0}");
            Check("A wedge widens row by row", string.Join(",", Formation.Rows(FormationShape.Wedge, 6)) == "1,2,3"
                && string.Join(",", Formation.Rows(FormationShape.Line, 6)) == "6", string.Join(",", Formation.Rows(FormationShape.Wedge, 6)));
            yield return LookAt(goal, 34f);
            yield return Shot("f14_wedge");

            Check("Mixed selection shows a card per kind", game.Hud.Has("card-Rifleman") && game.Hud.Has("card-CombatRover"), "");
            yield return ClickAt(game.Hud.ScreenCenterOf("card-Rifleman"), true);
            yield return Seconds(0.3f);
            int riflemenLeft = game.Selection.Selected.Count(unit => unit.Type.Kind == UnitKind.Rifleman);
            Check("A right click on a card takes one unit out", game.Selection.Selected.Count == 5 && riflemenLeft == 2, $"{game.Selection.Selected.Count} selected, {riflemenLeft} riflemen");
            if (focused) yield return ClickAt(game.Hud.ScreenCenterOf("card-Sniper"), false);
            else game.Selection.Select(game.Selection.Selected.Where(unit => unit.Type.Kind == UnitKind.Sniper).ToList());
            yield return Seconds(0.3f);
            Check("A click on a card keeps only that kind", game.Selection.Selected.Count == 1 && game.Selection.Selected[0].Type.Kind == UnitKind.Sniper, game.Selection.Selected.Count);
            game.Selection.Clear();
            foreach (Unit unit in group) if (unit.Alive) unit.Hit(unit.MaxHealth * 100f, null, unit.Position);
            yield return Seconds(0.5f);
        }

        /// <summary>Level ground in a square of 20 m around the point.</summary>
        bool Level(Vector3 center)
        {
            for (float x = -10f; x <= 10f; x += 5f)
            {
                for (float z = -10f; z <= 10f; z += 5f)
                {
                    if (game.Map.NormalAt(center.x + x, center.z + z).y < 0.975f) return false;
                    if (Mathf.Abs(game.Map.HeightAt(center.x + x, center.z + z) - center.y) > 1f) return false;
                }
            }
            return true;
        }

        /// <summary>The start page: menu over the landscape, the Field Guide with every chapter, back to the game.</summary>
        IEnumerator TitleCheck()
        {
            float speed = Time.timeScale;
            game.Hud.ShowTitle();
            yield return Seconds(4f);
            Check("Start page shows the main menu", game.Hud.Has("title-new") && game.Hud.Has("title-tutorial") && game.Hud.Has("title-guide")
                && game.Hud.Has("title-settings") && game.Hud.Has("title-load"), "");
            Check("Start page hides the game display", game.Hud.Root.Q(className: "bar")?.resolvedStyle.visibility != Visibility.Visible, "");
            string foot = game.Hud.Root.Q<Label>(className: "title-foot")?.text;
            Check("Start page names up to seven AIs or LAN players", foot != null && foot.Contains("seven") && foot.Contains("Linux"), foot);
            yield return Shot("f10_title");
            if (Application.isFocused) yield return ClickAt(game.Hud.ScreenCenterOf("title-guide"), false);
            else
            {
                report.Add("SKIPPED Field Guide click, window without focus");
                game.Hud.Title.ShowGuide();
            }
            yield return Seconds(0.5f);
            FieldGuide guide = game.Hud.Title.Guide;
            Check("Field Guide opens", guide != null && game.Hud.Has("field-guide"), guide != null);
            if (guide != null)
            {
                int resources = guide.EntryCount(0), buildings = guide.EntryCount(1), units = guide.EntryCount(2), research = guide.EntryCount(3), weather = guide.EntryCount(4);
                Check("Field Guide covers every building, unit and research", buildings == System.Enum.GetValues(typeof(BuildingKind)).Length
                    && units == UnitType.All.Count && research > ResearchType.All.Length && resources >= 5 && weather >= 3,
                    $"{resources} / {buildings} / {units} / {research} / {weather}");
                guide.Open(1);
                yield return Seconds(0.5f);
                yield return Shot("f11_field_guide");
                guide.Open(4);
                yield return Seconds(0.3f);
                yield return Shot("f12_field_guide_weather");
                guide.Open(3);
                yield return Seconds(0.3f);
                yield return Shot("f15_field_guide_research");
            }
            game.Hud.Title.Close();
            Time.timeScale = speed;
            yield return Seconds(0.5f);
            Check("Closing the start page brings the game back", !game.Hud.Has("title-screen")
                && game.Hud.Root.Q(className: "bar")?.resolvedStyle.visibility == Visibility.Visible, "");
        }

        /// <summary>The large map: built, playable, with more deposits, and the time beside the Sol.</summary>
        IEnumerator LargeMap()
        {
            int smallDeposits = game.Buildings.Nodes.Count;
            GameBootstrap old = game;
            MatchSettings.LargeMap = true;
            float start = Time.realtimeSinceStartup;
            game.StartNewMap();
            while (game == null || game == old)
            {
                game = FindAnyObjectByType<GameBootstrap>();
                if (Time.realtimeSinceStartup - start > 60f) break;
                yield return null;
            }
            yield return Seconds(1.5f);
            float seconds = Time.realtimeSinceStartup - start;
            game.Hud.HideHelp();
            Vector3 exit = game.Map.Starts[1] + Scenery.FacingCenter(game.Map.Starts[1]) * Vector3.forward * 16f;
            bool connected = NavigationMap.AreConnected(game.CommandCenter.Position + game.CommandCenter.transform.forward * 14f, exit);
            Check("Large map is built and playable", MapData.PlaySize == MapData.LargeSize && connected && Vector3.Distance(game.Map.Starts[0], game.Map.Starts[1]) > 300f,
                $"{MapData.PlaySize} m, starts {Vector3.Distance(game.Map.Starts[0], game.Map.Starts[1]):0} m apart, {seconds:0.0} s load time");
            Check("Large map has more deposits", game.Buildings.Nodes.Count > smallDeposits + 10, $"{game.Buildings.Nodes.Count} (small {smallDeposits})");
            Check("Large map: every deposit can be reached", Unreachable() == "", Unreachable());
            Check("Large map: the score decides after 90 minutes", Mathf.Approximately(Match.ScoreSeconds, 5400f), Match.ScoreSeconds);
            Check("Match time sits beside the Sol", game.Hud.Root.Q(className: "objective-time") != null, game.Hud.Root.Q(className: "objective-time") != null);
            yield return Fast(3f, 1f);
            yield return Shot("f07_large_map");
            MatchSettings.LargeMap = false;
            yield return PlentyMap(smallDeposits);
        }

        /// <summary>Plenty of resources: far more and richer fields in the valley, the home fields unchanged.</summary>
        IEnumerator PlentyMap(int normalDeposits)
        {
            GameBootstrap old = game;
            MatchSettings.PlentyResources = true;
            float start = Time.realtimeSinceStartup;
            game.StartNewMap();
            while (game == null || game == old)
            {
                game = FindAnyObjectByType<GameBootstrap>();
                if (Time.realtimeSinceStartup - start > 60f) break;
                yield return null;
            }
            yield return Seconds(1.5f);
            game.Hud.HideHelp();
            int richest = 0;
            foreach (ResourceNode node in game.Buildings.Nodes) richest = Mathf.Max(richest, node.Amount);
            Check("Plenty of resources: many more and richer fields", MapData.Plenty && game.Buildings.Nodes.Count >= normalDeposits + 14 && richest >= 4800,
                $"{game.Buildings.Nodes.Count} deposits (normal {normalDeposits}), richest {richest}");
            yield return Fast(3f, 1f);
            yield return Shot("f13_plenty_minimap");
            Check("Plenty map: every deposit can be reached", Unreachable() == "", Unreachable());
            MatchSettings.PlentyResources = false;
            yield return ReachOnMoreMaps();
        }

        /// <summary>Deposits whose work places nobody can walk to from the home base, e.g. on a mesa (user feedback 16.12.2026).</summary>
        string Unreachable()
        {
            Vector3 exit = game.Map.Starts[0] + Scenery.FacingCenter(game.Map.Starts[0]) * Vector3.forward * 16f;
            NavigationMap.TryFindGround(exit, 12f, out Vector3 home);
            var missing = new System.Collections.Generic.List<string>();
            foreach (ResourceNode node in game.Buildings.Nodes)
            {
                bool reached = false;
                for (int i = 0; i < 12 && !reached; i++)
                {
                    float angle = i * Mathf.PI / 6f;
                    Vector3 spot = node.Position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 4.7f;
                    if (!UnityEngine.AI.NavMesh.SamplePosition(spot, out UnityEngine.AI.NavMeshHit hit, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                    var path = new UnityEngine.AI.NavMeshPath();
                    reached = UnityEngine.AI.NavMesh.CalculatePath(home, hit.position, UnityEngine.AI.NavMesh.AllAreas, path)
                        && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
                }
                if (!reached) missing.Add($"{node.Kind} at {node.Position.x:0},{node.Position.z:0}");
            }
            return string.Join("; ", missing);
        }

        /// <summary>Six more maps, small and large, each with every deposit in reach.</summary>
        IEnumerator ReachOnMoreMaps()
        {
            int[] seeds = { 11, 222, 3333, 44444, 55555, 77777 };
            int bad = 0;
            var details = new System.Collections.Generic.List<string>();
            for (int i = 0; i < seeds.Length; i++)
            {
                GameBootstrap old = game;
                MatchSettings.LargeMap = i % 2 == 1;
                GameBootstrap.RequestMap(seeds[i]);
                game.LoadAgainForTest();
                float start = Time.realtimeSinceStartup;
                while (game == null || game == old)
                {
                    game = FindAnyObjectByType<GameBootstrap>();
                    if (Time.realtimeSinceStartup - start > 60f) break;
                    yield return null;
                }
                yield return Seconds(1f);
                string missing = Unreachable();
                if (missing != "")
                {
                    bad++;
                    details.Add($"map {seeds[i]}: {missing}");
                }
            }
            MatchSettings.LargeMap = false;
            Check("Every deposit can be reached on six more maps", bad == 0, bad == 0 ? "6 maps" : string.Join(" | ", details));
            GameBootstrap.RequestMap(FixedSeed);
            GameBootstrap back = game;
            game.LoadAgainForTest();
            while (game == null || game == back)
            {
                game = FindAnyObjectByType<GameBootstrap>();
                yield return null;
            }
            yield return Seconds(1f);
        }

        IEnumerator SoundCheck()
        {
            Check("All sounds are generated", SoundBank.Get(SoundKind.Explosion) != null && SoundBank.Get(SoundKind.SignalAttack) != null
                && SoundBank.Calm != null && SoundBank.Driving != null && Mathf.Approximately(SoundBank.Calm.length, SoundBank.Driving.length),
                $"music {SoundBank.Calm?.length:0.0} s");
            var sources = FindAnyObjectByType<Sound>()?.GetComponents<AudioSource>();
            bool music = false;
            if (sources != null) foreach (AudioSource source in sources) music |= source.loop && source.isPlaying;
            Check("Music plays", music, sources?.Length);
            // An order answers with a radio click, a warning with a signal tone
            Colony.Say("Test warning", AlertKind.Warning, null, 0f);
            yield return Seconds(0.3f);
            VisualElement note = null;
            foreach (Label text in game.Hud.Root.Query<Label>(className: "note-text").ToList()) if (text.text.StartsWith("Test warning")) note = text.parent;
            Check("Warnings stay as notifications until dismissed", note != null && note.ClassListContains("note-warning"), note != null);
            if (note != null)
            {
                int before = game.Hud.Root.Query(className: "note").ToList().Count;
                yield return ClickAt(game.Hud.ScreenCenterOf(note), true);
                yield return Seconds(0.3f);
                int after = game.Hud.Root.Query(className: "note").ToList().Count;
                Check("A right click removes a notification", note.parent == null && after == before - 1, $"{before} -> {after}");
            }
        }

        IEnumerator SettingsCheck()
        {
            if (!Application.isFocused)
            {
                // Unity only forwards mouse clicks to menus in the active window
                report.Add("SKIPPED Settings clicks, window without focus");
                yield break;
            }
            yield return Press(UnityEngine.InputSystem.Key.Escape);
            yield return Seconds(0.3f);
            bool menuOpen = game.Paused;
            yield return ClickAt(game.Hud.ScreenCenterOf("settings"), false);
            yield return Seconds(0.3f);
            if (!game.Hud.Has("Game speed-Fast") && !Application.isFocused)
            {
                // The window lost its focus on the way: the click never reached the menu
                report.Add("SKIPPED Settings clicks, window lost its focus");
                game.SetPaused(false);
                yield break;
            }
            Check("Settings in the pause menu", game.Hud.Has("Graphics-High") && game.Hud.Has("Music-up"), $"menu open {menuOpen}, settings {game.Hud.Has("Graphics-High")}, focus {Application.isFocused}");
            if (!game.Hud.Has("Game speed-Fast"))
            {
                game.SetPaused(false);
                yield break;
            }
            yield return ClickAt(game.Hud.ScreenCenterOf("Game speed-Fast"), false);
            yield return Shot("f01_settings");
            yield return Press(UnityEngine.InputSystem.Key.Escape);
            yield return Seconds(0.3f);
            Check("Fast game speed", Mathf.Approximately(Time.timeScale, 1.5f), Time.timeScale);
            GameOptions.Speed = 1;
            game.SetPaused(true);
            game.SetPaused(false);
            Check("Normal game speed again", Mathf.Approximately(Time.timeScale, 1f), Time.timeScale);
        }

        /// <summary>The wishes after stage 7: resources, machines, trade, walls, the Sensor Mast, ranges, idle miners, the build tabs.</summary>
        /// <summary>Buildings only go up on a finished power line; pylons may still be laid out in a row (user feedback 17.12.2026).</summary>
        IEnumerator PowerLineCheck()
        {
            Building center = game.CommandCenter;
            BuildingType pylon = BuildingType.PowerPylon, habitat = BuildingType.Habitat;
            Vector3 first = Vector3.zero, beyond = Vector3.zero, direction = Vector3.zero;
            float yaw = 0f;
            bool found = false;
            for (int step = 0; step < 24 && !found; step++)
            {
                float angle = step * 15f;
                direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                first = game.Map.OnGround(center.Position + direction * 28f);
                beyond = game.Map.OnGround(center.Position + direction * 44f);
                yaw = angle;
                found = game.Buildings.CanPlace(pylon, first, yaw, out _)
                    && !game.Buildings.CanPlace(habitat, beyond, yaw, out string why) && why.StartsWith("Out of power");
            }
            if (!found)
            {
                report.Add("SKIPPED Power line check, no free direction around the Command Center");
                yield break;
            }
            game.Colony.Add(ResourceKind.Ice, 400);
            game.Colony.Add(ResourceKind.Iron, 400);
            Building site = game.Buildings.Order(pylon, first, yaw);
            yield return Seconds(0.3f);
            bool refused = !game.Buildings.CanPlace(habitat, beyond, yaw, out string reason);
            Check("No building on a pylon that is only planned", site != null && refused && reason != null && reason.Contains("not built yet"), reason);
            Vector3 next = game.Map.OnGround(first + direction * 14f);
            Check("Pylons can still be laid out in a row", game.Buildings.CanPlace(pylon, next, yaw, out string rowReason), rowReason);
            site.SetProgressForTest(1f);
            yield return Seconds(0.6f);
            Check("Once the pylon stands, the building may go up", game.Buildings.CanPlace(habitat, beyond, yaw, out string after), after);
            game.Buildings.Remove(site, 0f);
            yield return Seconds(0.3f);
        }

        IEnumerator FeedbackRound()
        {
            Check("Every deposit can be reached, none on a mesa", Unreachable() == "", Unreachable());
            // More deposits, and more ice around the middle
            int iceInMiddle = 0;
            foreach (ResourceNode node in game.Buildings.Nodes) iceInMiddle += node.Kind == ResourceKind.Ice && new Vector2(node.Position.x, node.Position.z).magnitude < 60f ? 1 : 0;
            Check("Enough deposits, several ice fields in the middle", game.Buildings.Nodes.Count >= 20 && game.Buildings.Nodes.Count <= 30 && iceInMiddle >= 3, $"{game.Buildings.Nodes.Count} deposits, {iceInMiddle} ice fields in the middle");
            // Iron common, silicon rare: rich silicon only in the middle, a small seam at home
            int iron = 0, silicon = 0, siliconOutside = 0, siliconAtHome = 0;
            foreach (ResourceNode node in game.Buildings.Nodes)
            {
                float fromMiddle = new Vector2(node.Position.x, node.Position.z).magnitude;
                if (node.Kind == ResourceKind.Iron) iron++;
                if (node.Kind != ResourceKind.Silicon) continue;
                silicon++;
                if (Vector3.Distance(node.Position, game.Map.Starts[0]) < 35f) siliconAtHome++;
                else if (Vector3.Distance(node.Position, game.Map.Starts[1]) < 35f) continue;
                else if (fromMiddle > MapGenerator.SiliconReach * MapData.Scale + 1f) siliconOutside++;
            }
            Check("Iron is common, silicon rare and in the middle", iron >= 2 * silicon && siliconAtHome == 1 && siliconOutside == 0,
                $"{iron} iron, {silicon} silicon, {siliconOutside} outside the middle");
            Check("Cheap units need no silicon, big ones need both", UnitType.Get(UnitKind.Rifleman).Cost.Silicon == 0 && UnitType.Get(UnitKind.RocketTrooper).Cost.Silicon == 0
                && UnitType.Get(UnitKind.SiegeTank).Cost.Silicon > 0 && UnitType.Get(UnitKind.SiegeTank).Cost.Iron > 0
                && ResearchType.Get(ResearchKind.DrillBits).Cost.Iron > 0, "");

            // Machines need neither a place nor air
            int slots = Colony.UnitCount, people = Colony.Persons;
            Vector3 field = Arena(40f);
            Unit drone = game.Units.Spawn(UnitKind.StrikeDrone, field, 0f, Colony);
            yield return Fast(1f, 1f);
            Check("Drones need no unit place and no oxygen", Colony.UnitCount == slots && Colony.Persons == people
                && Colony.WhyLocked(UnitType.Get(UnitKind.ReconDrone)) == null, $"{slots} -> {Colony.UnitCount}");
            drone.Hit(1e6f, Enemy, drone.Position);

            // The Supply Pad trades every way
            Check("Supply Pad trades every resource for every other", SupplyPadTrade.Yield(ResourceKind.Ice, ResourceKind.Iron, false) == 70
                && SupplyPadTrade.Yield(ResourceKind.Silicon, ResourceKind.Ice, false) == 120 && SupplyPadTrade.Yield(ResourceKind.Iron, ResourceKind.Silicon, false) == 40,
                $"{SupplyPadTrade.Yield(ResourceKind.Ice, ResourceKind.Iron, false)} {SupplyPadTrade.Yield(ResourceKind.Silicon, ResourceKind.Ice, false)} {SupplyPadTrade.Yield(ResourceKind.Iron, ResourceKind.Silicon, false)}");

            // Walls, gates and the Sensor Mast away from any power
            bool wall = false, gate = false, mast = false;
            string whyWall = null, whyGate = null, whyMast = null;
            for (int i = 0; i < 24 && !(wall && gate && mast); i++)
            {
                // Open ground in the middle of the valley, far from any pylon; stones and slopes may be in the way of one try
                Vector3 far = Arena(-40f + i * 4f);
                if (!wall) wall = game.Buildings.CanPlace(BuildingType.Wall, far, 0f, out whyWall);
                if (!gate) gate = game.Buildings.CanPlace(BuildingType.Gate, far + new Vector3(6f, 0f, 0f), 0f, out whyGate);
                if (!mast) mast = game.Buildings.CanPlace(BuildingType.SensorMast, far + new Vector3(0f, 0f, 8f), 0f, out whyMast);
            }
            Check("Walls, gates and Sensor Masts stand outside the power range", wall && gate && mast && BuildingType.SensorMast.PowerUse == 0f,
                $"{whyWall} / {whyGate} / {whyMast}");
            int stones = 0;
            foreach (Rock rock in game.Map.Rocks)
            {
                if (rock.Scale < 0.5f || rock.Scale > 1.2f || Vector3.Distance(rock.Position, game.Map.Starts[0]) < 30f) continue;
                if (game.Buildings.CanPlace(BuildingType.Wall, rock.Position, 0f, out _)) stones++;
                if (stones >= 1) break;
            }
            Check("Walls stand over small stones", stones >= 1, stones);

            // Ranges on the ground
            Vector3 home = game.CommandCenter.Position;
            Building turret = game.Buildings.Create(BuildingType.GunTurret, game.Map.OnGround(home + new Vector3(-16f, 0f, -16f)), 0f, true, Colony);
            game.Selection.Select(turret);
            yield return LookAt(turret.Position, 34f);
            yield return Seconds(0.6f);
            Vector4 range = Shader.GetGlobalVector("_RangeCircle");
            Check("A selected turret shows its range", Mathf.Approximately(range.z, Weapon.TurretGun.Range) && range.w > 0.9f, range);
            yield return Shot("f05_turret_range");

            // An idle colonist beside a deposit starts mining
            ResourceNode ice = null;
            foreach (ResourceNode node in game.Buildings.Nodes) if (node.Kind == ResourceKind.Ice && (ice == null || Vector3.Distance(node.Position, home) < Vector3.Distance(ice.Position, home))) ice = node;
            Vector3 beside = ice.Position + (home - ice.Position).normalized * 7f;
            NavigationMap.TryFindGround(beside, 6f, out beside);
            Unit miner = game.Units.Spawn(UnitKind.Colonist, beside, 0f, Colony);
            yield return Fast(6f, 1f);
            Check("An idle colonist next to a deposit mines on his own", miner.Worker.Activity.StartsWith("Mining") || miner.Worker.Carrying, miner.Worker.Activity);
            game.Selection.Select(new[] { miner });
            yield return LookAt(miner.Position, 22f);
            yield return Seconds(0.5f);
            yield return Shot("f06_build_tabs");
            Check("Build menu has category tabs with pictures and no next button", game.Hud.Root.Q(className: "build-tab-icon") != null && !game.Hud.Has("build-page"),
                game.Hud.Root.Query(className: "build-tab-icon").ToList().Count);
        }

        IEnumerator SaveAndLoad()
        {
            Colony.Add(ResourceKind.Iron, 777);
            Building pylon = game.Buildings.Create(BuildingType.PowerPylon, game.Map.OnGround(game.Map.Starts[0] + new Vector3(14f, 0f, 14f)), 0f, true);
            yield return Fast(20f, 4f);
            int buildings = game.Buildings.All.Count(), units = 0, iron = Colony.Stock(ResourceKind.Iron);
            foreach (Unit unit in game.Units.Units) units += unit.Alive ? 1 : 0;
            float clock = game.Match.Clock;
            string title = SaveGame.Save(game, false);
            var saves = SaveGame.List();
            Check("Game saved", saves.Count > 0 && saves[0].title == title, title);

            GameBootstrap old = game;
            game.LoadGame(saves[0].file);
            float start = Time.realtimeSinceStartup;
            while (game == null || game == old)
            {
                game = FindAnyObjectByType<GameBootstrap>();
                if (Time.realtimeSinceStartup - start > 30f) break;
                yield return null;
            }
            yield return Seconds(1.5f);
            game.Hud.HideHelp();
            int loadedUnits = 0;
            foreach (Unit unit in game.Units.Units) loadedUnits += unit.Alive ? 1 : 0;
            Check("Loaded game has the same buildings", game.Buildings.All.Count() == buildings, $"{game.Buildings.All.Count()} of {buildings}");
            Check("Loaded game has the same units", loadedUnits == units, $"{loadedUnits} of {units}");
            Check("Loaded game has the same stock", Mathf.Abs(Colony.Stock(ResourceKind.Iron) - iron) < 30, $"{Colony.Stock(ResourceKind.Iron)} of {iron}");
            Check("Clock goes on from the save", game.Match.Clock >= clock - 1f && game.Match.State == MatchState.Running, $"{game.Match.Clock:0} from {clock:0}");
            yield return Shot("f02_loaded");
            File.Delete(saves[0].file);
        }

        IEnumerator PracticeCheck()
        {
            GameBootstrap old = game;
            game.StartPractice();
            float start = Time.realtimeSinceStartup;
            while (game == null || game == old)
            {
                game = FindAnyObjectByType<GameBootstrap>();
                if (Time.realtimeSinceStartup - start > 30f) break;
                yield return null;
            }
            yield return Seconds(1.5f);
            Practice practice = FindAnyObjectByType<Practice>();
            Check("Practice map starts without an opponent", practice != null && game.Ai == null && game.Map.Seed == Practice.Seed && game.Enemy.Buildings.Count() == 0,
                $"AI {game.Ai != null}, enemy buildings {game.Enemy.Buildings.Count()}");
            Check("Practice shows its first step", practice != null && practice.Current == 0 && game.Hud.Root.Q(className: "practice") != null, practice?.Current);
            var colonists = new System.Collections.Generic.List<Unit>();
            foreach (Unit unit in game.Units.Units) if (unit.Owner == Colony && unit.Type.Kind == UnitKind.Colonist) colonists.Add(unit);
            game.Selection.Select(colonists);
            yield return Seconds(1f);
            Check("Selecting colonists ticks off step one", practice != null && practice.Current == 1, practice?.Current);
            yield return Shot("f03_practice");
            MatchSettings.Practice = false;
        }
    }
}
#endif
