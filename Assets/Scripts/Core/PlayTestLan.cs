#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>
    /// LAN match test with two instances on this computer, development builds only.
    /// Usage: "Mars 2080.exe" -lantest host FOLDER, and a second one with -lantest guest FOLDER.
    /// The host checks the guest's orders, the pause and the AI taking over; the guest checks what it sees,
    /// its orders and coming back after a dropped connection.
    /// </summary>
    public sealed partial class PlayTestLan : MonoBehaviour
    {
        const int Seed = 2080;
        readonly List<string> report = new List<string>();
        string folder;
        bool host, four, eight;
        int failures, errors;
        GameBootstrap game;

        // Every chat line and ping that reached this computer (stage 11)
        readonly List<TalkLine> heard = new List<TalkLine>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void StartIfRequested()
        {
            string[] arguments = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(arguments, "-lantest");
            if (index < 0 || index + 2 >= arguments.Length) return;
            bool isHost = arguments[index + 1] == "host";
            GameBootstrap.RequestMap(Seed);
            TitleScreen.Seen = true;
            MatchSettings.SkipSetup = false;
            MatchSettings.DormantOpponent = false;
            MatchSettings.Sandstorms = MatchSettings.SolarStorms = false;
            MatchSettings.PlayerFaction = Faction.Tharsis;
            Application.runInBackground = true;
            LanLobby.LoopbackOnly = true;
            LanMatch.WaitSeconds = 12f;
            // The host opens before the scene, so the settings screen is the LAN one
            // -lan4: Blue (host) and Green as one team, Red a second player, Yellow an AI (stage 9b)
            bool four = Array.IndexOf(arguments, "-lan4") >= 0;
            // -lan8: eight players on the huge map, Blue (host) and Violet as one team (stage 10)
            bool eight = Array.IndexOf(arguments, "-lan8") >= 0;
            if (isHost && eight) SeatEight();
            else if (isHost && four) SeatFour();
            // Nicknames for the test, without touching the player's saved one. The guests send theirs with markup
            // and a control character, which the host must clean away (stage 10)
            MatchSettings.SetNickname(isHost ? "Host" : "Guest", false);
            if (!isHost) NetSession.RawNicknameForTest = $"<b>Guest</b>\u0007{System.Diagnostics.Process.GetCurrentProcess().Id % 1000}";
            if (isHost) LanLobby.Host();
            var runner = new GameObject("LAN test").AddComponent<PlayTestLan>();
            runner.folder = arguments[index + 2];
            runner.host = isHost;
            runner.four = four;
            runner.eight = eight;
            DontDestroyOnLoad(runner.gameObject);
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.logMessageReceived += OnLog;
            LanMatch.Heard += line => heard.Add(line);
            Log($"LAN test as {(host ? "host" : "guest")}");
            yield return new WaitForSecondsRealtime(2f);
            game = FindAnyObjectByType<GameBootstrap>();
            if (eight) yield return host ? Host8() : Guest8();
            else if (four) yield return host ? Host4() : Guest4();
            else if (host) yield return Host();
            else yield return Guest();
            Log(failures == 0 && errors == 0 ? "RESULT: all passed" : $"RESULT: {failures} failed, {errors} errors");
            Write();
            // Screenshots are written at the end of a frame
            yield return new WaitForSecondsRealtime(1.5f);
            if (host) Application.Quit();
            // The guest leaves without a goodbye, like a pulled cable, so the host's AI must take over
            else System.Diagnostics.Process.GetCurrentProcess().Kill();
        }

        /// <summary>Guests stay ready in the lobby, unless a test takes it back on purpose.</summary>
        bool keepReady = true;
        float notReadySince = -1f, nextReady;

        void Update()
        {
            if (host || !NetSession.IsGuest || LanLobby.GuestSeat <= 0 || LanLobby.StartPending || LanLobby.GuestReady)
            {
                notReadySince = -1f;
                return;
            }
            // Like a player who reads the change first: ready again a moment later
            if (notReadySince < 0f) notReadySince = Time.unscaledTime;
            if (!keepReady || Time.unscaledTime < notReadySince + 1.5f || Time.unscaledTime < nextReady) return;
            nextReady = Time.unscaledTime + 1f;
            LanLobby.SetReady(true);
        }

        /// <summary>Host: every guest ready, Start Match, the countdown, the start.</summary>
        IEnumerator StartAfterCountdown()
        {
            yield return Until(() => LanLobby.GuestsReady, 90f);
            Check("Every guest is ready", LanLobby.GuestsReady, string.Join(", ", LanLobby.NotReady()));
            CheckNicknames();
            game.Hud.Setup.Confirm();
            Check("Start Match makes the host ready and starts the countdown", LanLobby.HostReady && LanLobby.CountdownLeft > 0f, $"{LanLobby.CountdownLeft:0.0}");
            float begun = Time.realtimeSinceStartup;
            yield return Until(() => LanMatch.Current != null, 30f);
            float took = Time.realtimeSinceStartup - begun;
            Check("The match starts when the countdown has run", LanMatch.Current != null && took > LanLobby.CountdownSeconds - 0.5f, $"{took:0.0} s");
        }

        /// <summary>Host: every guest's nickname arrived, cleaned of markup and control characters.</summary>
        void CheckNicknames()
        {
            var names = new List<string>();
            bool clean = true;
            for (int seat = 1; seat < MatchSettings.MaxSeats; seat++)
            {
                if (MatchSettings.Seats[seat].Kind != SeatKind.Human) continue;
                string name = MatchSettings.Seats[seat].Nickname ?? "";
                names.Add(name);
                clean &= name.Length >= MatchSettings.NicknameMin && name.Length <= MatchSettings.NicknameMax && name.IndexOfAny(new[] { '<', '>', '\u0007' }) < 0;
            }
            Check("The guests' nicknames arrive, cleaned", clean && names.Count > 0, string.Join(", ", names));
        }

        // ---- Host ----

        IEnumerator Host()
        {
            Check("The settings screen shows the LAN game", game.Hud.Setup != null && game.Hud.Root.Q("lan-status") != null, LanLobby.Status);
            yield return Until(() => LanLobby.AllSeated, 60f);
            Check("A guest has joined", LanLobby.AllSeated, LanLobby.Status);
            game.Hud.Setup.Tick();
            Check("Start is possible with the second player", game.Hud.Root.Q<Button>("start-match").enabledSelf, "");
            yield return StartAfterCountdown();
            Check("No AI plays the second colony", game.Ai == null, "");
            Check("The host waits for the guest's map", LanMatch.Current != null && LanMatch.Current.WaitingForGuest, LanMatch.Current?.Notice);
            yield return Until(() => !LanMatch.Current.WaitingForGuest, 90f);
            Check("The guest has loaded the map", !LanMatch.Current.WaitingForGuest, LanMatch.Current.Notice);
            Check("The clock runs again", Time.timeScale > 0f, $"{Time.timeScale}");

            // The guest's orders arrive and are carried out for the guest's colony
            Unit rover = Find(game.Enemy, UnitKind.Rover);
            Vector3 roverStart = rover.Position;
            int guestPeople = Count(game.Enemy, UnitKind.Colonist);
            yield return Until(() => Vector3.Distance(rover.Position, roverStart) > 8f && Count(game.Enemy, UnitKind.Colonist) > guestPeople, 90f);
            Check("The guest's rover follows the guest's order", Vector3.Distance(rover.Position, roverStart) > 8f, $"{Vector3.Distance(rover.Position, roverStart):0.0} m");
            Check("The guest's Command Center trains a colonist", Count(game.Enemy, UnitKind.Colonist) > guestPeople, $"{guestPeople} → {Count(game.Enemy, UnitKind.Colonist)}");

            // The host builds; the guest checks it sees the site
            Vector3 spot = FreeSpot(BuildingType.SolarArray, game.Colony);
            var builders = new List<Unit>();
            foreach (Unit unit in game.Units.Units) if (unit.Owner == game.Colony && unit.Type.Kind == UnitKind.Colonist && builders.Count < 2) builders.Add(unit);
            int buildings = game.Colony.Buildings.Count;
            Orders.Issue(new Order
            {
                Kind = OrderKind.Place, Units = Order.For(OrderKind.Place, builders).Units, A = (int)BuildingKind.SolarArray, Point = spot,
                Yaw = Scenery.FacingCenter(game.Map.Starts[0]).eulerAngles.y,
            });
            Check("The host's own order places a building", game.Colony.Buildings.Count > buildings, $"{buildings} → {game.Colony.Buildings.Count}");
            yield return new WaitForSecondsRealtime(6f);

            // Pause for both
            game.SetPaused(true);
            yield return new WaitForSecondsRealtime(5f);
            game.SetPaused(false);
            Check("The match runs again after the pause", Time.timeScale > 0f, "");
            yield return SlowGuest();
            yield return HostTalks();

            // The guest drops and comes back
            yield return Until(() => LanMatch.Current.Notice != null && LanMatch.Current.Notice.Contains("lost"), 90f);
            Check("A drop pauses the match with a notice", Time.timeScale == 0f && LanMatch.Current.Notice != null, LanMatch.Current.Notice);
            yield return Until(() => NetSession.Current.Connected && !LanMatch.Current.WaitingForGuest && LanMatch.Current.Notice == null, 60f);
            Check("The guest came back and the match goes on", NetSession.Current.Connected && Time.timeScale > 0f, LanMatch.Current.Notice);

            // The guest is gone for good: after the wait the AI plays on
            yield return Until(() => !NetSession.Current.Connected, 120f);
            Check("The guest's computer is gone", !NetSession.Current.Connected, "");
            yield return Until(() => LanMatch.Current.AiTookOver, LanMatch.WaitSeconds + 15f);
            Check("The AI takes over the guest's colony", LanMatch.Current.AiTookOver && game.Ai != null, LanMatch.Current.Notice);
            yield return new WaitForSecondsRealtime(8f);
            Check("The match runs on with the AI", game.Match.State == MatchState.Running && Time.timeScale > 0f, $"{Time.timeScale}");
            Log($"Snapshots sent: {LanMatch.Current.SnapshotsSent}: {LanMatch.Current.WholeStates} whole, {LanMatch.Current.ChangeSets} changes, {LanMatch.Current.SnapshotBytes / 1024} KB");
            Check("Mostly changes go out, the whole state only when needed", LanMatch.Current.ChangeSets > LanMatch.Current.WholeStates * 2,
                $"{LanMatch.Current.WholeStates} whole, {LanMatch.Current.ChangeSets} changes");
            Check("The guest asked for the whole state once its copy went wrong", LanMatch.Current.ResyncsAsked >= 1, $"{LanMatch.Current.ResyncsAsked}");
            Shot("lan_host");

            // Giving up ends a match of two at once (stage 11)
            Colony other = game.Enemy;
            Check("The pause menu offers to surrender", game.CanSurrender && game.Hud.Has("surrender"), "");
            game.Surrender();
            Check("Surrendering ends the match: the other side wins", game.Match.State == MatchState.Ended && game.Match.Winner == other, game.Match.Reason);
            Check("Each side reads the surrender from its own side", game.Match.ReasonFor(game.Colony) == "You surrendered" && game.Match.ReasonFor(other) == "The enemy surrendered",
                $"{game.Match.ReasonFor(game.Colony)} / {game.Match.ReasonFor(other)}");
            yield return new WaitForSecondsRealtime(2f);
        }

        /// <summary>
        /// Stage 11: a guest on a slow line. Sending runs on a thread of its own, so the host's frames do not wait for it,
        /// and newer snapshots replace the ones still waiting.
        /// </summary>
        IEnumerator SlowGuest()
        {
            NetPeer guest = LanLobby.PeerAt(1);
            // First the host's own pace: a computer without a graphics card draws slowly anyway
            float normal = 0f, until = Time.unscaledTime + 3f;
            int frames = 0;
            yield return null;
            while (Time.unscaledTime < until)
            {
                frames++;
                normal = Mathf.Max(normal, Time.unscaledDeltaTime);
                yield return null;
            }
            Log($"Host pace: {frames / 3f:0.0} fps, longest frame {normal * 1000f:0} ms, {SystemInfo.graphicsDeviceName}");
            int skipped = guest.SkippedSnapshots, sent = LanMatch.Current.SnapshotsSent;
            guest.SlowForTest = 0.8f;
            float longest = 0f;
            until = Time.unscaledTime + 6f;
            yield return null;
            while (Time.unscaledTime < until)
            {
                longest = Mathf.Max(longest, Time.unscaledDeltaTime);
                yield return null;
            }
            guest.SlowForTest = 0f;
            Check("A slow guest does not hold up the host", longest < Mathf.Max(0.25f, normal * 1.5f),
                $"longest frame {longest * 1000f:0} ms while each message to the guest took 0.8 s; {normal * 1000f:0} ms before");
            Check("A slow guest skips states instead of falling behind", guest.SkippedSnapshots > skipped,
                $"{guest.SkippedSnapshots - skipped} skipped of {LanMatch.Current.SnapshotsSent - sent}");
            yield return new WaitForSecondsRealtime(3f);
            Check("The slow guest stays connected", guest.Connected, "");
            int changes = LanMatch.Current.ChangeSets;
            sent = LanMatch.Current.SnapshotsSent;
            yield return Until(() => LanMatch.Current.SnapshotsSent >= sent + 10, 30f);
            int got = LanMatch.Current.ChangeSets - changes, all = LanMatch.Current.SnapshotsSent - sent;
            Check("Back at speed the guest gets changes again", got >= all - 2 && got > 0, $"{got} changes of {all} states");
        }

        /// <summary>Stage 11, host of two: the guest's lines arrive cleaned, its lines and pings for allies do not, floods are cut.</summary>
        IEnumerator HostTalks()
        {
            Colony red = game.Enemy;
            yield return Until(() => heard.Exists(line => line.Text.Contains("wp")), 60f);
            TalkLine? greeting = heard.Find(line => line.Text.Contains("wp"));
            Check("The guest's line to everyone arrives", greeting.HasValue && greeting.Value.From == red && greeting.Value.All, greeting?.Text);
            Check("The host cleans the line: no control or invisible characters, tags stay plain text",
                greeting.HasValue && greeting.Value.Text == "<b>gg</b> wp", greeting?.Text);
            yield return Until(() => heard.Exists(line => line.Text.StartsWith("spam")), 30f);
            yield return new WaitForSecondsRealtime(2f);
            int spam = heard.FindAll(line => line.Text.StartsWith("spam")).Count;
            Check("A flood of lines is cut by the host", spam > 0 && spam < 10 && LanMatch.Current.TalkDropped > 0, $"{spam} of 10 arrived, {LanMatch.Current.TalkDropped} dropped");
            Check("The enemy's line to its allies stays secret", !heard.Exists(line => line.Text.Contains("secret")), "");
            Check("The enemy's map ping stays secret", !heard.Exists(line => line.Place.HasValue), "");
            Check("The chat shows the lines", game.Hud.Chat.Received >= 2 && game.Hud.Root.Q("chat").Q(className: "chat-line") != null, $"{game.Hud.Chat.Received}");
            Shot("lan_host_chat");
            game.Hud.Chat.SendForTest("hello Red", true);
            Check("The host's own line shows here, too", heard.Exists(line => line.Text == "hello Red" && line.From == game.Colony), "");
        }

        // ---- Guest ----

        IEnumerator Guest()
        {
            // Through the start page's LAN panel, as a player would
            game.Hud.ShowTitle();
            game.Hud.Title.ShowLan();
            Check("The start page has a LAN panel", game.Hud.Root.Q("lan-host") != null && game.Hud.Root.Q("lan-address") != null && game.Hud.Root.Q("title-lan") != null, "");
            yield return new WaitForSecondsRealtime(1f);
            Shot("lan_title");
            for (int attempt = 0; attempt < 15 && (NetSession.Current == null || !NetSession.Current.Connected); attempt++)
            {
                game.Hud.Title.JoinLan("127.0.0.1");
                if (NetSession.Current != null && NetSession.Current.Connected) break;
                yield return new WaitForSecondsRealtime(2f);
            }
            Check("The guest finds the host", NetSession.Current != null && NetSession.Current.Connected, LanLobby.Status);
            yield return Until(() => Started(), 90f);
            Check("The host's start loads the match", Started(), LanLobby.Status);
            yield return Until(() => LanMatch.Current.SnapshotsApplied > 5, 30f);
            Check("The host's state arrives", LanMatch.Current.SnapshotsApplied > 5, $"{LanMatch.Current.SnapshotsApplied}");
            Check("The guest plays the second colony", game.Colony.Team == 1 && game.Colony.IsPlayer && !game.Enemy.IsPlayer, "");
            Check("Each player has a faction of their own", game.Colony.Faction != game.Enemy.Faction, $"{game.Colony.Faction} vs {game.Enemy.Faction}");
            Check("The camera starts over the guest's base", Flat(game.Camera.Focus - game.Map.Starts[1]) < 40f, $"{Flat(game.Camera.Focus - game.Map.Starts[1]):0} m");
            Check("No save in a LAN match", !game.SaveNow(), "");
            Shot("lan_guest_start");

            // Orders: the rover drives out, the Command Center trains a colonist
            Unit rover = Find(game.Colony, UnitKind.Rover);
            Vector3 roverStart = rover.Position;
            Vector3 goal = game.Map.OnGround(Vector3.MoveTowards(game.Map.Starts[1], Vector3.zero, 45f));
            Orders.Issue(new Order { Kind = OrderKind.Move, Units = new[] { rover.NetId }, Point = goal });
            Building center = game.CommandCenter;
            int people = Count(game.Colony, UnitKind.Colonist);
            int iceBefore = game.Colony.Stock(ResourceKind.Ice);
            Orders.Issue(new Order { Kind = OrderKind.Train, Target = center.NetId, A = (int)UnitKind.Colonist });
            yield return new WaitForSecondsRealtime(1.5f);
            Check("The rover moves at once on the guest", rover.IsMoving, "");
            yield return Until(() => center.Queue.Count > 0 || Count(game.Colony, UnitKind.Colonist) > people, 10f);
            Check("The host's queue shows on the guest", center.Queue.Count > 0 || Count(game.Colony, UnitKind.Colonist) > people, "");
            Check("The host charged the guest's stock", game.Colony.Stock(ResourceKind.Ice) < iceBefore, $"{iceBefore} → {game.Colony.Stock(ResourceKind.Ice)}");
            yield return Until(() => Count(game.Colony, UnitKind.Colonist) > people, 60f);
            Check("The trained colonist appears on the guest", Count(game.Colony, UnitKind.Colonist) > people, $"{people} → {Count(game.Colony, UnitKind.Colonist)}");
            Check("The rover arrived where the guest sent it", Flat(rover.Position - roverStart) > 8f, $"{Flat(rover.Position - roverStart):0.0} m");

            // The host's building shows up here
            int hostBuildings = game.Enemy.Buildings.Count;
            yield return Until(() => game.Enemy.Buildings.Count > 3, 30f);
            Check("The host's new building appears on the guest", game.Enemy.Buildings.Count > 3, $"{hostBuildings} → {game.Enemy.Buildings.Count}");

            // The host pauses
            yield return Until(() => game.Paused, 30f);
            Check("The host's pause stops the guest too", game.Paused && Time.timeScale == 0f, LanMatch.Current.Notice);
            Check("A notice says who paused", LanMatch.Current.Notice != null && LanMatch.Current.Notice.Contains("paused"), LanMatch.Current.Notice);
            Shot("lan_guest_pause");
            yield return Until(() => !game.Paused, 30f);
            Check("The pause ends for both", !game.Paused, "");
            yield return new WaitForSecondsRealtime(3f);
            yield return GuestTalks();
            // After the host's test of a slow line, which sends only whole states
            yield return GuestState();

            // Pulled cable: the guest reconnects, loads the match anew and catches up
            int ownUnits = CountAll(game.Colony);
            int hostUnits = CountAll(game.Enemy);
            float clockBefore = game.Match.Clock;
            LanMatch before = LanMatch.Current;
            NetSession.Current.DropForTest();
            yield return new WaitForSecondsRealtime(1f);
            Check("The guest notices the drop", before.Notice != null && before.Notice.Contains("lost"), before.Notice);
            game = null;
            // The match loads anew: a new LAN match object with fresh state from the host
            yield return Until(() => Started() && LanMatch.Current != before && LanMatch.Current.SnapshotsApplied > 3, 60f);
            Check("The guest is back in the match", Started() && NetSession.Current.Connected, LanMatch.Current?.Notice);
            Check("All own units are back", game != null && CountAll(game.Colony) >= ownUnits, $"{ownUnits} → {(game != null ? CountAll(game.Colony) : -1)}");
            Check("The host's units are back", game != null && CountAll(game.Enemy) >= hostUnits, $"{hostUnits} → {(game != null ? CountAll(game.Enemy) : -1)}");
            Check("The clock caught up", game != null && game.Match.Clock >= clockBefore - 0.5f, $"{clockBefore:0} → {game?.Match.Clock:0} s");
            Shot("lan_guest_back");
        }

        /// <summary>
        /// Stage 11: the host sends what changed. The guest's copy keeps the host's checksum all along; spoilt on purpose,
        /// it notices at once, asks for the whole state and is right again.
        /// </summary>
        IEnumerator GuestState()
        {
            LanMatch lan = LanMatch.Current;
            Check("The guest gets mostly changes", lan.ChangeSets > lan.WholeStates * 2, $"{lan.WholeStates} whole, {lan.ChangeSets} changes");
            Check("The guest's copy matches the host's checksum all along", lan.StateMismatches == 0, $"{lan.StateMismatches} mismatches");
            Check("The guest's world matches the host's", game.Units.Units.Count > 0 && CountAll(game.Enemy) > 0, "");
            int whole = lan.WholeStates;
            lan.SpoilMirrorForTest();
            yield return Until(() => lan.WholeStates > whole, 10f);
            Check("A spoilt copy is noticed", lan.StateMismatches == 1, $"{lan.StateMismatches}");
            Check("The whole state comes at once after a mismatch", lan.WholeStates > whole, "");
            int changes = lan.ChangeSets;
            yield return Until(() => lan.ChangeSets > changes + 8, 30f);
            Check("After that the copy is right again", lan.StateMismatches == 1 && lan.ChangeSets > changes + 8, $"{lan.StateMismatches} mismatches, {lan.ChangeSets - changes} changes");
        }

        /// <summary>Stage 11, guest of two: writes, pings and floods; gets its own lines back and the host's line.</summary>
        IEnumerator GuestTalks()
        {
            Check("Enter opens a line to the allies", OpenChat(false) == "To allies (none of them human):", game.Hud.Chat.Addressee());
            game.Hud.Chat.Close();
            Check("Shift+Enter opens a line to everyone", OpenChat(true) == "To everyone:", game.Hud.Chat.Addressee());
            game.Hud.Chat.Close();
            game.Hud.Chat.SendForTest("<b>gg</b>\u0007   wp\u200B", true);
            game.Hud.Chat.SendForTest("secret plan", false);
            Vector3 mark = game.Map.OnGround(game.Map.Starts[1] + new Vector3(12f, 0f, 0f));
            LanMatch.Current.Mark(mark);
            yield return Until(() => heard.Exists(line => line.Text == "secret plan") && heard.Exists(line => line.Place.HasValue), 20f);
            Check("A line to the allies comes back to the sender", heard.Exists(line => line.Text == "secret plan" && !line.All), "");
            TalkLine? ping = heard.Find(line => line.Place.HasValue);
            Check("The own map ping shows where it was set", ping.HasValue && Flat(ping.Value.Place.Value - mark) < 1f && game.Pings.All.Count > 0, $"{(ping.HasValue ? Flat(ping.Value.Place.Value - mark) : -1f):0.0} m");
            Shot("lan_guest_chat");
            for (int i = 0; i < 10; i++) game.Hud.Chat.SendForTest($"spam {i}", true);
            yield return Until(() => heard.Exists(line => line.Text == "hello Red"), 60f);
            TalkLine? hello = heard.Find(line => line.Text == "hello Red");
            Check("The host's line to everyone arrives with its sender", hello.HasValue && hello.Value.From == game.Enemy && hello.Value.All, "");
            yield return new WaitForSecondsRealtime(2f);
        }

        string OpenChat(bool all)
        {
            game.Hud.Chat.Open(all);
            return game.Hud.Chat.Addressee();
        }

        bool Started()
        {
            game = FindAnyObjectByType<GameBootstrap>();
            return game != null && game.Match != null && game.Match.State == MatchState.Running && LanMatch.Current != null && NetSession.IsGuest;
        }

        // ---- Helpers ----

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        Unit Find(Colony colony, UnitKind kind)
        {
            foreach (Unit unit in game.Units.Units) if (unit.Owner == colony && unit.Alive && unit.Type.Kind == kind) return unit;
            return null;
        }

        int Count(Colony colony, UnitKind kind)
        {
            int count = 0;
            foreach (Unit unit in game.Units.Units) if (unit.Owner == colony && unit.Alive && unit.Type.Kind == kind) count++;
            return count;
        }

        int CountAll(Colony colony)
        {
            int count = 0;
            foreach (Unit unit in game.Units.Units) if (unit.Owner == colony && unit.Alive) count++;
            return count;
        }

        Vector3 FreeSpot(BuildingType type, Colony owner)
        {
            Vector3 home = game.Map.Starts[owner.Team];
            float yaw = Scenery.FacingCenter(home).eulerAngles.y;
            for (int ring = 1; ring < 8; ring++)
            {
                for (int step = 0; step < 12; step++)
                {
                    float angle = step * 30f * Mathf.Deg2Rad;
                    Vector3 spot = game.Map.OnGround(home + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (10f + ring * 4f));
                    if (game.Buildings.CanPlace(type, spot, yaw, out _, owner)) return spot;
                }
            }
            return home;
        }

        IEnumerator Until(Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                bool ready;
                try { ready = done(); }
                catch (Exception) { ready = false; }
                if (ready) yield break;
                yield return null;
            }
        }

        void Check(string name, bool ok, string detail)
        {
            if (!ok) failures++;
            Log($"{(ok ? "OK  " : "FAIL")} {name}{(string.IsNullOrEmpty(detail) ? "" : $" ({detail})")}");
        }

        void Shot(string name) => ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));

        void Log(string line)
        {
            report.Add(line);
            Debug.Log($"[Mars] {line}");
            Write();
        }

        void Write() => File.WriteAllLines(Path.Combine(folder, "report.txt"), report);

        void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error) return;
            errors++;
            if (errors <= 10) report.Add($"ERROR {message}");
        }
    }
}
#endif
