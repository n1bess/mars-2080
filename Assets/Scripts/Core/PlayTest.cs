#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace MarsGame
{
    /// <summary>
    /// Plays through the game by itself with simulated mouse and keyboard, development builds only.
    /// Usage: "Mars 2080.exe" -playtest OUTPUT_FOLDER, or -showcase OUTPUT_FOLDER for close-ups of the models
    /// </summary>
    public sealed partial class PlayTest : MonoBehaviour
    {
        const int FixedSeed = 2080;

        readonly List<string> report = new List<string>();
        string folder;
        bool showcase;
        Mouse mouse;
        Keyboard keyboard;
        Vector2 pointer;
        bool leftHeld;
        bool rightHeld;
        int failures;
        float measuredFps;
        float measuredWorst;
        int focusChanges;
        GameBootstrap game;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void StartIfRequested()
        {
            string[] arguments = Environment.GetCommandLineArgs();
            bool showcase = Array.IndexOf(arguments, "-showcase") >= 0;
            int index = Array.IndexOf(arguments, showcase ? "-showcase" : "-playtest");
            if (index < 0 || index + 1 >= arguments.Length) return;

            GameBootstrap.RequestMap(FixedSeed);
            // The older tests need the dormant outpost; -ai plays against the real opponent from the settings screen on
            // -four plays four colonies against each other with the real AIs (stage 9), -eight eight on the huge map (stage 10)
            bool eight = Array.IndexOf(arguments, "-eight") >= 0;
            bool four = Array.IndexOf(arguments, "-four") >= 0 || eight;
            bool duel = SetUpDuel(arguments);
            bool ai = Array.IndexOf(arguments, "-ai") >= 0 || four || duel;
            MatchSettings.DormantOpponent = !ai;
            if (eight) SeatEight();
            else if (four) SeatFour();
            // The older tests expect steady sunshine; the AI match runs through day and night
            DayCycle.Paused = !ai;
            // Storms only come when a test asks for them, except in the AI match
            MatchSettings.Sandstorms = MatchSettings.SolarStorms = ai && !four;
            // A duel needs no settings screen click, but plays with the default rules
            if (duel) MatchSettings.SkipSetup = false;
            MatchSettings.SkipSetup = !ai;
            // The start page has its own check in the final test
            TitleScreen.Seen = true;
            if (!ai)
            {
                // Nobody may win while the older tests knock down the outpost
                for (int i = 0; i < MatchSettings.PathCount; i++) MatchSettings.Set((VictoryPath)i, false);
            }
            Application.runInBackground = true;
            var runner = new GameObject("PlayTest").AddComponent<PlayTest>();
            runner.folder = arguments[index + 1];
            runner.showcase = showcase;
            DontDestroyOnLoad(runner.gameObject);
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.logMessageReceived += OnLog;
            // The tests run the match three or four times faster: whole frames at the screen's pace would make every
            // step of the simulation that much coarser
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (InputDevice device in InputSystem.devices.ToArray()) InputSystem.DisableDevice(device);
            mouse = InputSystem.AddDevice<Mouse>("TestMouse");
            keyboard = InputSystem.AddDevice<Keyboard>("TestKeyboard");
            pointer = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            SendMouse();
            yield return Seconds(2f);

            game = FindAnyObjectByType<GameBootstrap>();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-gallery") >= 0) yield return Gallery();
            else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-speed") >= 0) yield return Performance();
            else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-eight") >= 0) yield return EightPlayers();
            else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-four") >= 0) yield return FourPlayers();
            else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ai") >= 0) yield return showcase ? AiShowcase() : AiMatch();
            else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-expansion") >= 0) yield return Expansion();
            else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-weather") >= 0) yield return WeatherTest();
            else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-final") >= 0) yield return FinalTest();
            else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-vents") >= 0) yield return VentCheck();
            else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-combat") >= 0) yield return showcase ? CombatShowcase() : Combat();
            else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-balance") >= 0) yield return Balance();
            else if (duel != null) yield return Duel();
            else yield return showcase ? EconomyShowcase() : Scenario();

            report.Add(failures == 0 ? "RESULT: all passed" : $"RESULT: {failures} failures");
            File.WriteAllLines(Path.Combine(folder, "report.txt"), report);
            yield return null;
            Application.Quit(failures == 0 ? 0 : 1);
        }

        IEnumerator Scenario()
        {
            // Own units only; the outpost guard stays out
            var units = new List<Unit>();
            foreach (Unit unit in game.Units.Units) if (unit.Owner == Colony) units.Add(unit);
            IReadOnlyList<Unit> selected = game.Selection.Selected;
            Check("Starteinheiten vorhanden", units.Count == 6, units.Count);
            yield return Shot("01_start");

            // Box selection
            yield return DragBox(new Vector2(0.12f, 0.12f), new Vector2(0.8f, 0.97f), "02_rahmen");
            Check("Box selects all units", selected.Count == 6, selected.Count);
            yield return Shot("03_selected");

            // Store group, clear selection, recall group
            yield return Press(Key.LeftCtrl, Key.Digit1);
            game.Camera.JumpTo(game.Map.Starts[0] + Toward(40f));
            yield return Seconds(1.2f);
            yield return ClickAt(FreeGround(), false);
            Check("Click on empty ground clears selection", selected.Count == 0, selected.Count);
            yield return Press(Key.Digit1);
            Check("Gruppe 1 abrufbar", selected.Count == 6, selected.Count);

            // Move together
            Vector2 goalScreen = FreeGround();
            game.Map.Raycast(game.Camera.View.ScreenPointToRay(goalScreen), out Vector3 goal);
            yield return ClickAt(goalScreen, true);
            yield return Seconds(1.6f);
            Check("Units start moving", CountMoving(units) > 4, CountMoving(units));
            yield return Shot("04_on_the_way");
            yield return UntilIdle(units, 40f);
            Check("All come to rest", CountMoving(units) == 0, CountMoving(units));
            float farthest = Farthest(units, goal);
            Check("Group stands at the goal", farthest < 13f, farthest);
            Check("Units do not overlap", SmallestGap(units) > -0.35f, SmallestGap(units));
            game.Camera.JumpTo(goal);
            yield return Seconds(1f);
            yield return Shot("05_arrived");

            // Single click and double click
            Unit soldier = First(units, UnitKind.Colonist);
            game.Camera.JumpTo(soldier.Position);
            game.Camera.SetZoom(20f);
            yield return Seconds(1.5f);
            yield return ClickAt(ScreenOf(soldier), false);
            Check("Click selects exactly one unit", selected.Count == 1 && selected[0] == soldier, selected.Count);
            yield return Shot("06_close");
            yield return Seconds(0.5f);
            yield return ClickAt(ScreenOf(soldier), false);
            yield return ClickAt(ScreenOf(soldier), false);
            bool onlySoldiers = selected.Count > 1;
            foreach (Unit unit in selected) onlySoldiers &= unit.Type.Kind == UnitKind.Colonist;
            Check("Double click selects same kind", onlySoldiers, selected.Count);

            // Rover across the map, with a waypoint
            Unit rover = First(units, UnitKind.Rover);
            // In front of the enemy outpost, out of range of its turrets; the scout should drive, not fight
            rover.Fighter.Stance = Stance.HoldPosition;
            Vector3 far = game.Map.Starts[1] + Scenery.FacingCenter(game.Map.Starts[1]) * Vector3.forward * 40f;
            rover.MoveTo(Vector3.Lerp(rover.Position, far, 0.3f), 99f, false);
            rover.MoveTo(far, 99f, true);
            Check("Waypoint is queued", rover.QueuedOrders == 1, rover.QueuedOrders);
            game.Camera.SetZoom(26f);
            for (float t = 0f; t < 5f; t += Time.deltaTime)
            {
                game.Camera.JumpTo(rover.Position);
                yield return null;
            }
            yield return Shot("07_rover");
            Time.timeScale = 5f;
            yield return UntilIdle(units, 90f);
            Time.timeScale = 1f;
            float rest = Vector3.Distance(rover.Position, game.Map.OnGround(far));
            Check("Rover reaches the other map corner", rest < 4f, rest);

            // Camera
            Vector3 before = game.Camera.Focus;
            yield return Hold(Key.UpArrow, 0.7f);
            Check("Arrow key moves the camera", Vector3.Distance(before, game.Camera.Focus) > 4f, Vector3.Distance(before, game.Camera.Focus));
            game.Camera.JumpTo(Vector3.zero);
            game.Camera.SetZoom(RtsCamera.MaxDistance);
            yield return Seconds(1.8f);
            yield return Shot("08_overview");
            foreach (Deposit deposit in game.Map.Deposits)
            {
                if (deposit.Kind != ResourceKind.Ice) continue;
                game.Camera.JumpTo(deposit.Position);
                game.Camera.SetZoom(32f);
                yield return Seconds(1.8f);
                yield return Shot("09_ice");
                break;
            }

            // Menu
            yield return Press(Key.Escape);
            yield return Seconds(0.3f);
            Check("Esc pausiert", game.Paused, game.Paused);
            yield return Shot("10_menu");
            yield return ResumeButton();

            yield return EdgeScroll();
            yield return Economy();
            yield return Combat();
            yield return Performance();
            yield return NewMaps();
        }

        IEnumerator View(Vector3 target, float zoom, string label, float wait = 1.4f)
        {
            game.Camera.JumpTo(target);
            game.Camera.SetZoom(zoom);
            yield return Seconds(wait);
            yield return Shot(label);
        }

        /// <summary>Presses the button many times in a row to find sporadic misses.</summary>
        IEnumerator ResumeButton()
        {
            if (!Application.isFocused)
            {
                // Unity only forwards mouse clicks to menus in the active window
                report.Add("SKIPPED Menu buttons, window without focus");
                game.SetPaused(false);
                yield break;
            }
            const int rounds = 20;
            int worked = 0;
            var details = new List<string>();
            for (int i = 0; i < rounds; i++)
            {
                if (!game.Paused)
                {
                    yield return Press(Key.Escape);
                    yield return Seconds(0.1f + i * 0.03f);
                }
                bool focusBefore = Application.isFocused;
                int changesBefore = focusChanges;
                yield return ClickAt(game.Hud.ScreenCenterOf("resume"), false);
                if (!game.Paused) worked++;
                else details.Add($"Round {i}: focus {focusBefore}->{Application.isFocused}, changes {focusChanges - changesBefore}");
            }
            if (game.Paused) game.SetPaused(false);
            Check("Button resumes the game every time", worked == rounds, $"{worked} of {rounds}; {string.Join("; ", details)}");
        }

        void OnApplicationFocus(bool focused) => focusChanges++;

        IEnumerator EdgeScroll()
        {
            if (!Application.isFocused)
            {
                report.Add("SKIPPED Edge scrolling, window without focus");
                yield break;
            }
            game.Camera.JumpTo(Vector3.zero);
            yield return Seconds(1f);
            Vector3 before = game.Camera.Focus;
            pointer = new Vector2(Screen.width - 2f, Screen.height * 0.5f);
            SendMouse();
            yield return Seconds(0.6f);
            pointer = new Vector2(Screen.width, Screen.height) * 0.5f;
            SendMouse();
            float moved = Vector3.Distance(before, game.Camera.Focus);
            Check("Screen edge pans the camera", moved > 4f, moved);
        }

        /// <summary>Loads further maps via the menu and checks each one for playability.</summary>
        IEnumerator NewMaps()
        {
            if (!Application.isFocused)
            {
                report.Add("SKIPPED New maps, window without focus");
                yield break;
            }
            foreach (int seed in new[] { 7, 42, 1234, 5150, 31337, 77777 })
            {
                yield return Press(Key.Escape);
                yield return Seconds(0.2f);
                GameBootstrap old = game;
                GameBootstrap.RequestMap(seed);
                float start = Time.realtimeSinceStartup;
                yield return ClickAt(game.Hud.ScreenCenterOf("new-map"), false);
                while (game == null || game == old)
                {
                    game = FindAnyObjectByType<GameBootstrap>();
                    if (Time.realtimeSinceStartup - start > 20f) break;
                    yield return null;
                }
                float seconds = Time.realtimeSinceStartup - start;
                yield return Seconds(1f);
                bool grounded = game.Units.CountOwnedBy(game.Colony) == 6;
                foreach (Unit unit in game.Units.Units) grounded &= unit.GetComponent<UnityEngine.AI.NavMeshAgent>().isOnNavMesh;
                Vector3 exit = game.Map.Starts[1] + Scenery.FacingCenter(game.Map.Starts[1]) * Vector3.forward * 16f;
                bool connected = NavigationMap.AreConnected(game.Units.Units[0].Position, exit);
                Check($"Map {seed} playable", grounded && connected && !game.Paused, $"{game.Map.Deposits.Count} deposits, {seconds:0.0} s load time, map {game.Map.Seed}");
                yield return Shot($"12_map_{seed}");
            }
        }

        IEnumerator Performance()
        {
            // Measures the headroom: without the screen's frame cap
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Vector3 center = game.Map.Starts[0] + Toward(30f);
            var crowd = new List<Unit>();
            for (int i = 0; i < 200; i++)
            {
                var offset = new Vector3(i % 20 - 10, 0f, i / 20 - 5) * 2.2f;
                crowd.Add(game.Units.Spawn(i % 8 == 0 ? UnitKind.Rover : i % 2 == 0 ? UnitKind.Colonist : UnitKind.Rifleman, center + offset, 0f));
            }
            game.Camera.JumpTo(center);
            game.Camera.SetZoom(60f);
            yield return Seconds(1.5f);
            Formation.Move(crowd, game.Map.Starts[0] + Toward(70f), false);
            yield return Seconds(1f);

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            yield return Seconds(0.5f);
            yield return MeasureFrames(4f);
            Check($"Over 60 fps with {game.Units.Units.Count} units", measuredFps > 60f, $"{measuredFps:0} fps, longest frame {measuredWorst * 1000f:0} ms");
            yield return Shot("11_crowd");

            // If it is slow, find out why: hide kinds one after another
            foreach (UnitKind kind in new[] { UnitKind.Colonist, UnitKind.Rover, UnitKind.Rifleman })
            {
                foreach (Unit unit in game.Units.Units)
                {
                    if (unit.Type.Kind == kind) unit.GetComponentInChildren<UnitView>(true)?.gameObject.SetActive(false);
                }
                yield return MeasureFrames(1.5f);
                report.Add($"INFO   Without {kind}: {measuredFps:0} fps");
            }
        }

        IEnumerator MeasureFrames(float seconds)
        {
            int frames = 0;
            measuredWorst = 0f;
            yield return null;
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < seconds)
            {
                yield return null;
                frames++;
                measuredWorst = Mathf.Max(measuredWorst, Time.unscaledDeltaTime);
            }
            measuredFps = frames / (Time.realtimeSinceStartup - start);
        }

        // ---- Helpers ----

        void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning) return;
            failures++;
            report.Add($"ERROR MESSAGE {message} | {stack.Split('\n')[0]}");
        }

        void Check(string label, bool passed, object value)
        {
            if (!passed) failures++;
            report.Add($"{(passed ? "OK    " : "FAIL  ")} {label} ({value})");
        }

        Vector3 Toward(float distance) => Scenery.FacingCenter(game.Map.Starts[0]) * Vector3.forward * distance;

        Vector2 ScreenOf(Unit unit) => game.Camera.View.WorldToScreenPoint(unit.Center);

        /// <summary>A free, walkable spot near the screen centre without a unit on it.</summary>
        Vector2 FreeGround()
        {
            for (int i = 0; i < 200; i++)
            {
                float angle = i * 2.4f;
                Vector2 screen = new Vector2(Screen.width, Screen.height) * 0.5f + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (i * 1.6f);
                if (!game.Map.Raycast(game.Camera.View.ScreenPointToRay(screen), out Vector3 hit)) continue;
                if (!NavigationMap.AreConnected(hit, game.Units.Units[0].Position)) continue;
                bool free = true;
                foreach (Unit unit in game.Units.Units) free &= Vector2.Distance(ScreenOf(unit), screen) > 90f;
                if (free) return screen;
            }
            return new Vector2(Screen.width, Screen.height) * 0.5f;
        }

        static int CountMoving(IReadOnlyList<Unit> units)
        {
            int count = 0;
            foreach (Unit unit in units) count += unit.IsMoving ? 1 : 0;
            return count;
        }

        static float Farthest(IReadOnlyList<Unit> units, Vector3 target)
        {
            float result = 0f;
            foreach (Unit unit in units) result = Mathf.Max(result, Vector3.Distance(unit.Position, target));
            return result;
        }

        static float SmallestGap(IReadOnlyList<Unit> units)
        {
            float gap = float.MaxValue;
            for (int i = 0; i < units.Count; i++)
            {
                for (int k = i + 1; k < units.Count; k++)
                {
                    gap = Mathf.Min(gap, Vector3.Distance(units[i].Position, units[k].Position) - units[i].Type.Radius - units[k].Type.Radius);
                }
            }
            return gap;
        }

        static Unit First(IReadOnlyList<Unit> units, UnitKind kind)
        {
            foreach (Unit unit in units)
            {
                if (unit.Type.Kind == kind) return unit;
            }
            return null;
        }

        static IEnumerator Seconds(float seconds) { yield return new WaitForSecondsRealtime(seconds); }

        static IEnumerator UntilIdle(IReadOnlyList<Unit> units, float timeout)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (CountMoving(units) > 0 && Time.realtimeSinceStartup < end) yield return null;
        }

        IEnumerator Shot(string label)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, label + ".png"));
            yield return null;
            yield return null;
        }

        void SendMouse()
        {
            var state = new MouseState { position = pointer };
            state = state.WithButton(MouseButton.Left, leftHeld).WithButton(MouseButton.Right, rightHeld);
            InputSystem.QueueStateEvent(mouse, state);
        }

        IEnumerator ClickAt(Vector2 position, bool right)
        {
            pointer = position;
            SendMouse();
            yield return HumanPause();
            if (right) rightHeld = true;
            else leftHeld = true;
            SendMouse();
            yield return HumanPause();
            leftHeld = rightHeld = false;
            SendMouse();
            yield return HumanPause();
        }

        /// <summary>At least two frames and 30 ms, as long as a real click: at hundreds of frames a second the
        /// display missed a press that lasted only two of them.</summary>
        static IEnumerator HumanPause()
        {
            float until = Time.realtimeSinceStartup + 0.03f;
            yield return null;
            yield return null;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        IEnumerator DragBox(Vector2 from, Vector2 to, string shot)
        {
            var screen = new Vector2(Screen.width, Screen.height);
            pointer = from * screen;
            SendMouse();
            yield return null;
            leftHeld = true;
            SendMouse();
            yield return null;
            for (int i = 1; i <= 12; i++)
            {
                pointer = Vector2.Lerp(from, to, i / 12f) * screen;
                SendMouse();
                yield return null;
            }
            yield return Shot(shot);
            leftHeld = false;
            SendMouse();
            yield return null;
            yield return null;
        }

        IEnumerator Press(params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        IEnumerator Hold(Key key, float seconds)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return Seconds(seconds);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }
    }
}
#endif
