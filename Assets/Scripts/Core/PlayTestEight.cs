#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MarsGame
{
    /// <summary>
    /// Stage 10: eight players on the huge map. You (Blue) and Violet start as one team, the six others play alone.
    /// Checks the seats, the ring of starts, the seventeen ice fields, the Diplomacy window, saving, and measures how
    /// fast the game runs with seven AIs at work and with eight full armies fighting in the middle.
    /// </summary>
    public sealed partial class PlayTest
    {
        /// <summary>The seats for -eight, set before the first scene loads.</summary>
        static void SeatEight()
        {
            Seat[] seats = MatchSettings.Seats;
            for (int i = 0; i < seats.Length; i++)
            {
                seats[i].Kind = i == 0 ? SeatKind.Human : SeatKind.Ai;
                seats[i].Team = i + 1;
                seats[i].Difficulty = i % 3 == 0 ? Difficulty.Hard : Difficulty.Normal;
            }
            seats[4].Team = 1;
        }

        IEnumerator EightPlayers()
        {
            yield return EightSetup();
            yield return EightMap();
            yield return EightDiplomacy();
            yield return EightAiAtWork();
            yield return EightSave();
            yield return EightArmies();
        }

        IEnumerator EightSetup()
        {
            Check("Settings show eight seats", game.Hud.Setup != null && game.Hud.Setup.Open && game.Hud.Has("seat-kind-7") && game.Hud.Has("seat-team-7"),
                game.Hud.Setup != null);
            yield return SetupSizes("Eight players", false, false, true, 2);
            Check("Five to eight players: the huge map", MapData.Huge && MapData.Ring && MapData.PlaySize == MapData.HugeSize, $"{MapData.PlaySize}, {MapData.Sides}");
            Check("The score decides after 120 minutes", Match.ScoreSeconds == 7200f && MatchSettings.Rule(VictoryPath.Score).Contains("120"), MatchSettings.Rule(VictoryPath.Score));
            yield return Seconds(1f);
            game.Hud.Setup.Reveal("seat-7");
            yield return Seconds(0.4f);
            yield return Shot("e01_settings");
            if (Application.isFocused)
            {
                // The team button of the last seat counts up to eight and back to one
                for (int i = 0; i < 8; i++) yield return ClickAt(game.Hud.ScreenCenterOf("seat-team-7"), false);
                Check("Team numbers go up to eight", MatchSettings.Seats[7].Team == 8, MatchSettings.Seats[7].Team);
                game.Hud.Setup.Reveal("start-match");
                yield return ClickAt(game.Hud.ScreenCenterOf("start-match"), false);
            }
            else
            {
                report.Add("SKIPPED Seat clicks, window without focus");
                game.Hud.Setup.Confirm();
            }
            yield return Seconds(1f);
            Check("Start Match begins the eight-player match", Match.State == MatchState.Running && !game.Hud.Setup.Open, Match.State);
        }

        IEnumerator EightMap()
        {
            Check("Eight colonies, eight starts", game.Colonies.Count == 8 && game.Map.Starts.Count == 8, $"{game.Colonies.Count}, {game.Map.Starts.Count}");
            Check("Seven AI opponents", game.Ais.Count == 7, game.Ais.Count);
            var names = new List<string>();
            var colours = new HashSet<Color>();
            foreach (Colony colony in game.Colonies)
            {
                names.Add(colony.Name);
                colours.Add(colony.Color);
            }
            Check("Seat names up to AI White", string.Join(",", names) == "Blue,AI Red,AI Green,AI Yellow,AI Violet,AI Turquoise,AI Pink,AI White", string.Join(",", names));
            // Nicknames come from other computers: markup and control characters are dropped, the length is cut
            Check("Nicknames are cleaned", MatchSettings.CleanNickname("<color=red>Eve</color>\n") == "colorredEvecolor"
                && MatchSettings.CleanNickname("  Anna  Lena  ") == "Anna Lena" && MatchSettings.CleanNickname("<>") == ""
                && MatchSettings.CleanNickname("Abcdefghijklmnopqrstuvwxyz").Length == 16,
                MatchSettings.CleanNickname("<color=red>Eve</color>\n"));
            Check("Eight different colours", colours.Count == 8, colours.Count);

            // The starts lie in a ring: all the same distance from the centre, neighbours the same distance apart
            float nearCentre = float.MaxValue, farCentre = 0f, shortest = float.MaxValue, longestNeighbour = 0f;
            foreach (Vector3 start in game.Map.Starts)
            {
                float fromCentre = Flat(start, Vector3.zero);
                nearCentre = Mathf.Min(nearCentre, fromCentre);
                farCentre = Mathf.Max(farCentre, fromCentre);
                float neighbour = float.MaxValue;
                foreach (Vector3 other in game.Map.Starts) if (other != start) neighbour = Mathf.Min(neighbour, Flat(start, other));
                shortest = Mathf.Min(shortest, neighbour);
                longestNeighbour = Mathf.Max(longestNeighbour, neighbour);
            }
            Check("Starts in a ring around the centre", farCentre - nearCentre < 1f && longestNeighbour - shortest < 1f && shortest > 150f,
                $"{nearCentre:0}..{farCentre:0} m from the centre, neighbours {shortest:0}..{longestNeighbour:0} m");
            Check("Seventeen ice fields, nine to win", Match.Fields.Count == 17 && Match.IceNeeded == 9, $"{Match.Fields.Count}, {Match.IceNeeded}");
            int homeIce = 0;
            foreach (Vector3 start in game.Map.Starts)
            {
                foreach (IceField field in Match.Fields)
                {
                    if (Flat(field.Position, start) < 45f) { homeIce++; break; }
                }
            }
            Check("An ice field at every base", homeIce == 8, homeIce);
            int iron = 0, silicon = 0;
            foreach (ResourceNode node in game.Buildings.Nodes)
            {
                if (node.Kind == ResourceKind.Iron) iron++;
                if (node.Kind == ResourceKind.Silicon) silicon++;
            }
            Check("Iron and silicon come in eights", iron % 8 == 0 && silicon % 8 == 0 && silicon > 0, $"{iron} iron, {silicon} silicon");
            int outside = 0;
            float edge = MapData.HalfPlaySize - 12f;
            foreach (ResourceNode node in game.Buildings.Nodes) if (Mathf.Abs(node.Position.x) > edge || Mathf.Abs(node.Position.z) > edge) outside++;
            Check("No deposit at the canyon walls", outside == 0, outside);
            Check("Eight vents or more", game.Map.Vents.Count >= 8 && game.Map.Vents.Count % 8 == 0, game.Map.Vents.Count);
            bool connected = true;
            for (int i = 1; i < 8; i++) connected &= NavigationMap.AreConnected(game.Map.Starts[0], game.Map.Starts[i]);
            Check("Every base reaches every other", connected, connected);
            Check("Blue and Violet allied by team, the others hostile",
                Diplomacy.Allied(Colony, Seated(4)) && Diplomacy.Hostile(Colony, Seated(1)) && Diplomacy.Hostile(Colony, Seated(7)) && Diplomacy.Hostile(Seated(4), Seated(5)),
                "teams");
            foreach (AiPlayer ai in game.Ais)
            {
                Check($"{ai.Colony.Name}'s AI starts at its own base", Flat(Center(ai.Colony).Position, game.Map.Starts[ai.Colony.Team]) < 2f, ai.Colony.Team);
            }
            report.Add($"INFO   {iron} iron, {silicon} silicon, {game.Map.Vents.Count} vents, {game.Map.Rocks.Count} rocks, starts {shortest:0} m apart");
            game.Camera.JumpTo(game.Map.Starts[0]);
            game.Camera.SetZoom(120f);
            yield return Seconds(1.5f);
            yield return Shot("e02_start");
        }

        IEnumerator EightDiplomacy()
        {
            yield return Press(Key.F3);
            yield return Seconds(0.5f);
            Check("F3 opens the Diplomacy window with seven others", game.Hud.DiplomacyOpen && game.Hud.Has("diplomacy-offer-1") && game.Hud.Has("diplomacy-offer-7"),
                game.Hud.DiplomacyOpen);
            yield return Shot("e03_diplomacy");
            yield return Press(Key.F3);
            yield return Seconds(0.3f);
        }

        IEnumerator EightAiAtWork()
        {
            // Seven AIs build their colonies: three game minutes at four times the speed, with the frame rate measured
            Time.timeScale = 4f;
            float until = Time.realtimeSinceStartup + 45f;
            int frames = 0;
            float worst = 0f;
            while (Time.realtimeSinceStartup < until)
            {
                frames++;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                yield return null;
            }
            Time.timeScale = 1f;
            float fps = frames / 45f;
            report.Add($"INFO   Seven AIs at work, 4x speed: {fps:0} fps, longest frame {worst * 1000f:0} ms, {game.Units.Units.Count} units, game clock {Match.Clock / 60f:0.0} min");
            Check("Seven AIs at four times the speed keep the game fluid", fps > 30f, $"{fps:0} fps");
            int building = 0;
            foreach (AiPlayer ai in game.Ais) if (ai.Colony.Buildings.Count > 3) building++;
            Check("Every AI builds", building == 7, building);
            game.Camera.SetZoom(220f);
            game.Camera.JumpTo(Vector3.zero);
            yield return Seconds(1.5f);
            yield return Shot("e04_overview");
        }

        IEnumerator EightSave()
        {
            string title = SaveGame.Save(game, false);
            string folderPath = Path.Combine(Application.persistentDataPath, "Saves");
            string newest = null;
            foreach (string file in Directory.GetFiles(folderPath, "*.json"))
            {
                if (newest == null || File.GetLastWriteTime(file) > File.GetLastWriteTime(newest)) newest = file;
            }
            var data = JsonUtility.FromJson<SaveGame.Data>(File.ReadAllText(newest));
            Check("The save holds eight colonies, eight seats and the alliance", data.Colonies.Length == 8 && data.Seats.Length == 8 && data.Alliances != null && data.Alliances.Length >= 2,
                $"{data.Colonies.Length}, {data.Seats.Length}, {data.Alliances?.Length}");
            SaveGame.Load(newest);
            yield return Seconds(5f);
            game = FindAnyObjectByType<GameBootstrap>();
            Check("Loaded: eight colonies on the huge map, Violet still allied",
                game.Colonies.Count == 8 && MapData.Huge && Diplomacy.Allied(Colony, Seated(4)) && Diplomacy.Hostile(Colony, Seated(6)) && game.Ais.Count == 7
                && Match.State == MatchState.Running,
                $"{game.Colonies.Count}, {MapData.PlaySize}, {game.Ais.Count}, {Match.State}");
            Check("Loaded colonies keep their colours", Seated(7).Color == MatchSettings.SeatColors[7] && Seated(5).Color == MatchSettings.SeatColors[5], Seated(7).Color);
        }

        /// <summary>
        /// Calls every game component's Update once more and adds up the time per kind, so a slow frame shows
        /// which part of the game costs it. A diagnosis only: one extra update does no harm to the test.
        /// </summary>
        void WhereTheTimeGoes()
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            var cost = new Dictionary<string, (double ms, int count)>();
            var watch = new System.Diagnostics.Stopwatch();
            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                System.Type type = behaviour.GetType();
                if (type.Namespace != "MarsGame" || type == typeof(PlayTest) || !behaviour.isActiveAndEnabled) continue;
                foreach (string name in new[] { "Update", "LateUpdate" })
                {
                    System.Reflection.MethodInfo method = type.GetMethod(name, flags, null, System.Type.EmptyTypes, null);
                    if (method == null) continue;
                    watch.Restart();
                    try { method.Invoke(behaviour, null); }
                    catch (System.Exception) { }
                    watch.Stop();
                    string key = $"{type.Name}.{name}";
                    cost.TryGetValue(key, out var sum);
                    cost[key] = (sum.ms + watch.Elapsed.TotalMilliseconds, sum.count + 1);
                }
            }
            var ranked = new List<KeyValuePair<string, (double ms, int count)>>(cost);
            ranked.Sort((a, b) => b.Value.ms.CompareTo(a.Value.ms));
            for (int i = 0; i < ranked.Count && i < 10; i++)
            {
                report.Add($"INFO   Time per frame: {ranked[i].Key} {ranked[i].Value.ms:0.0} ms ({ranked[i].Value.count}×)");
            }
            watch.Restart();
            game.Battle.RefreshSight();
            report.Add($"INFO   Time per frame: Battle.RefreshSight {watch.Elapsed.TotalMilliseconds:0.0} ms");
        }

        IEnumerator EightArmies()
        {
            // The worst case: every colony at its unit limit, all eight armies fighting in the middle at once
            foreach (AiPlayer ai in game.Ais) ai.enabled = false;
            UnitKind[] ground = { UnitKind.Rifleman, UnitKind.Rifleman, UnitKind.RocketTrooper, UnitKind.CombatRover, UnitKind.Sniper, UnitKind.Rifleman };
            foreach (Colony colony in game.Colonies)
            {
                int people = 0, machines = 0;
                foreach (Unit unit in game.Units.Units)
                {
                    if (unit.Owner != colony || !unit.Alive) continue;
                    if (unit.Type.IsMachine) machines++;
                    else people++;
                }
                Vector3 home = game.Map.Starts[colony.Team];
                Vector3 toward = (home - Vector3.zero).normalized;
                Vector3 across = Vector3.Cross(toward, Vector3.up);
                Vector3 front = toward * 48f;
                for (int i = 0; people + i < Colony.MaxUnits; i++)
                {
                    Vector3 at = front + toward * (i / 12 * 2.4f) + across * ((i % 12 - 5.5f) * 2.2f);
                    game.Units.Spawn(ground[i % ground.Length], game.Map.OnGround(at), 0f, colony);
                }
                for (int i = 0; machines + i < Colony.MaxMachines; i++)
                {
                    Vector3 at = front + toward * (26f + i / 10 * 3f) + across * ((i % 10 - 4.5f) * 3f);
                    game.Units.Spawn(UnitKind.StrikeDrone, game.Map.OnGround(at), 0f, colony);
                }
            }
            int total = game.Units.Units.Count;
            game.Camera.JumpTo(Vector3.zero);
            game.Camera.SetZoom(95f);
            yield return Seconds(1.5f);
            yield return MeasureFrames(4f);
            report.Add($"INFO   Eight full armies, {total} units, before the fight: {measuredFps:0} fps, longest frame {measuredWorst * 1000f:0} ms");
            Time.timeScale = 1f;
            yield return Seconds(6f);
            yield return MeasureFrames(6f);
            int alive = game.Units.Units.Count;
            report.Add($"INFO   Eight armies fighting in the middle: {measuredFps:0} fps, longest frame {measuredWorst * 1000f:0} ms, {alive} units left");
            yield return Shot("e05_battle");
            Check($"Eight full armies ({total} units) stay playable", measuredFps > 30f, $"{measuredFps:0} fps");
            WhereTheTimeGoes();
            // The same fight seen from a base far away: the simulation alone
            game.Camera.JumpTo(game.Map.Starts[0] + (game.Map.Starts[0] - Vector3.zero).normalized * 30f);
            game.Camera.SetZoom(60f);
            yield return Seconds(1f);
            yield return MeasureFrames(4f);
            report.Add($"INFO   The fight off screen: {measuredFps:0} fps, longest frame {measuredWorst * 1000f:0} ms");
            Time.timeScale = 3f;
            yield return MeasureFrames(4f);
            Time.timeScale = 1f;
            report.Add($"INFO   The fight off screen at 3x speed: {measuredFps:0} fps, longest frame {measuredWorst * 1000f:0} ms, {game.Units.Units.Count} units left");
        }
    }
}
#endif
