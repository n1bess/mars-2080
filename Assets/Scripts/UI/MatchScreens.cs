using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>Settings before the match: difficulty, opponent personality and the victory paths.</summary>
    public sealed class SetupScreen
    {
        static readonly string[] DifficultyNotes =
        {
            "A small colony without research; a few riflemen after about 20 minutes. For learning the game",
            "A fair opponent with a steady economy",
            "Fast economy, focused fire, pulls back the wounded, attacks in several places",
        };

        static readonly string[] PersonalityNotes =
        {
            "Builds an army early and attacks often",
            "Grows a large economy and goes for the Terraforming Tower",
            "Walls, gates and turrets; attacks late but hard",
            "One of the three, revealed when the match is over",
        };

        readonly VisualElement backdrop;
        readonly Label seatNote, factionNote, sizeNote;
        readonly List<Button> factionButtons = new List<Button>();
        readonly List<Button> pathButtons = new List<Button>();

        /// <summary>Per seat: kind, faction, difficulty, personality and team buttons (null where a seat has none).</summary>
        readonly Button[,] seatButtons = new Button[MatchSettings.MaxSeats, 5];
        int lastSeat = 1;

        public SetupScreen(VisualElement root, GameBootstrap game)
        {
            backdrop = Ui.Add(root, "menu-backdrop", true);
            backdrop.AddToClassList("setup-backdrop");
            VisualElement frame = Ui.Add(backdrop, "setup", true);
            // The choices scroll when the window is low; title, start and the way back stay in view
            Ui.AddTitle(frame);
            var box = scroll = new ScrollView { name = "setup-scroll" };
            box.AddToClassList("setup-scroll");
            bool lan = NetSession.IsHost;
            Ui.AddLabel(frame, lan ? $"LAN match · Map {game.Map.Seed}" : $"New match · Map {game.Map.Seed}", "menu-subtitle");
            frame.Add(box);
            if (lan)
            {
                Ui.AddLabel(box, "LAN players", "setup-heading");
                string addresses = string.Join("  or  ", NetSession.LocalAddresses());
                Label address = Ui.AddLabel(box, addresses.Length > 0 ? $"This computer: {addresses}" : "This computer has no network address", "lan-address-label");
                address.name = "lan-own-address";
                Ui.AddLabel(box, "The other players pick this game from the list or type the address. Set a seat to \"Player\" for each of them", "setup-note");
                lanStatus = Ui.AddLabel(box, "", "lan-status");
                lanStatus.name = "lan-status";
            }

            // Two columns on the wide screen (1.1): faction and the number of players side by side
            VisualElement top = Ui.Add(box, "setup-columns");
            VisualElement left = Ui.Add(top, "setup-column");
            VisualElement right = Ui.Add(top, "setup-column");
            Ui.AddLabel(left, "Your faction", "setup-heading");
            VisualElement factions = Ui.Add(left, "setup-row");
            for (int i = 0; i <= 2; i++)
            {
                Faction? choice = i < 2 ? (Faction)i : null;
                string text = choice.HasValue ? MatchSettings.Describe(choice.Value) : "Random";
                string id = choice.HasValue ? choice.Value.ToString() : "Random";
                factionButtons.Add(Ui.AddButton(factions, $"faction-{id}", text, "setup-choice", () =>
                {
                    MatchSettings.PlayerFaction = choice;
                    Refresh();
                    LanLobby.SettingsChanged();
                    shownLobby = LanLobby.Version;
                }));
            }
            factionNote = Ui.AddLabel(left, "", "setup-note");

            Ui.AddLabel(right, "Number of players", "setup-heading");
            VisualElement counts = Ui.Add(right, "setup-row");
            for (int n = 2; n <= MatchSettings.MaxSeats; n++)
            {
                int count = n;
                Button button = Ui.AddButton(counts, $"players-{count}", count.ToString(), "setup-choice", () => game.SetPlayerCount(count));
                button.AddToClassList("setup-count");
                countButtons.Add(button);
            }
            countNote = Ui.AddLabel(right, "", "setup-note");

            VisualElement row;
            {
                // Up to eight players: you, and up to seven AIs or LAN players, each with its own settings (stages 9 and 10)
                Ui.AddLabel(box, "Players", "setup-heading");
                VisualElement head = Ui.Add(box, "seat-row");
                head.AddToClassList("seat-head");
                string[] titles = { "", "Player", "Faction", "Difficulty", "Opponent type", "Team" };
                for (int i = 0; i < titles.Length; i++) Ui.AddLabel(head, titles[i], "seat-title").AddToClassList($"seat-col-{i}");
                for (int seat = 0; seat < MatchSettings.MaxSeats; seat++) AddSeat(box, seat);
                seatNote = Ui.AddLabel(box, "", "setup-note");
            }

            // Below the seats three columns: map size and resources, weather, victory conditions
            VisualElement bottom = Ui.Add(box, "setup-columns");
            left = Ui.Add(bottom, "setup-column");
            VisualElement middle = Ui.Add(bottom, "setup-column");
            right = Ui.Add(bottom, "setup-column");
            // The rules of the victory paths stay on one line each
            right.AddToClassList("setup-column-wide");
            Ui.AddLabel(left, "Map size", "setup-heading");
            row = Ui.Add(left, "setup-row");
            // Small and large for two players, large for three or four, huge for five to eight: the others are greyed out
            sizeButtons.Add(Ui.AddButton(row, "size-Small", "Small map", "setup-choice", () => game.ResizeMap(false)));
            sizeButtons.Add(Ui.AddButton(row, "size-Large", "Large map", "setup-choice", () =>
            {
                if (!MatchSettings.FourCorners) game.ResizeMap(true);
            }));
            sizeButtons.Add(Ui.AddButton(row, "size-Huge", "Huge map", "setup-choice", () => { }));
            Ui.AddLabel(left, "Resources", "setup-heading");
            row = Ui.Add(left, "setup-row");
            foreach (bool plenty in new[] { false, true })
            {
                bool choice = plenty;
                resourceButtons.Add(Ui.AddButton(row, plenty ? "resources-Plenty" : "resources-Normal", plenty ? "Plenty" : "Normal", "setup-choice",
                    () => game.ChangeResources(choice)));
            }
            sizeNote = Ui.AddLabel(left, "", "setup-note");

            Ui.AddLabel(right, "Victory conditions", "setup-heading");
            foreach (VictoryPath path in Enum.GetValues(typeof(VictoryPath)))
            {
                VictoryPath choice = path;
                Button button = Ui.AddButton(right, $"path-{path}", "", "setup-path", () =>
                {
                    // At least one way to win stays on
                    if (MatchSettings.IsOn(choice) && OnCount() == 1) return;
                    MatchSettings.Set(choice, !MatchSettings.IsOn(choice));
                    LanLobby.SettingsChanged();
                    Refresh();
                });
                Ui.AddLabel(button, "", "setup-check");
                VisualElement text = Ui.Add(button, "setup-path-text");
                Ui.AddLabel(text, MatchSettings.Describe(path), "setup-path-name");
                Ui.AddLabel(text, MatchSettings.Rule(path), "setup-path-rule");
                pathButtons.Add(button);
            }

            Ui.AddLabel(middle, "Mars weather", "setup-heading");
            stormButtons.Add(StormButton(middle, "storm-Sand", "Sandstorms", "About twice a match a wall of dust crosses the map: half sight, slow units, little solar power",
                () => MatchSettings.Sandstorms = !MatchSettings.Sandstorms));
            stormButtons.Add(StormButton(middle, "storm-Solar", "Solar storms", "About once a match: radiation hurts people outdoors, drones land, turrets fail",
                () => MatchSettings.SolarStorms = !MatchSettings.SolarStorms));

            this.game = game;
            // In place of the minimap: the map these settings will build, without building it (1.1)
            preview = new MapPreview(backdrop, game.Map.Seed);
            // One row at the bottom: the ways out on the left, Start Match large on the right
            VisualElement more = Ui.Add(frame, "setup-more");
            Ui.AddButton(more, "back-to-title", lan ? "Leave LAN game" : "Start page", "menu-button", game.BackToTitle);
            if (!lan) Ui.AddButton(more, "load-game", "Load Game", "menu-button", game.Hud.ShowSavesFromSetup);
            start = Ui.AddButton(more, "start-match", "Start Match", "menu-button", Confirm);
            start.AddToClassList("setup-start");
            Refresh();
        }

        readonly GameBootstrap game;
        readonly MapPreview preview;

        /// <summary>Tests: the map preview in place of the minimap.</summary>
        public MapPreview Preview => preview;
        readonly ScrollView scroll;
        readonly Label lanStatus;

        static readonly string[] SeatKindNames = { "Closed", "Player", "AI" };

        /// <summary>
        /// The next kind of an open seat: in a LAN game a player or an AI, otherwise always an AI. Seats open and close
        /// with the number of players (1.1).
        /// </summary>
        static SeatKind NextKind(int seat, SeatKind kind)
        {
            if (!NetSession.IsHost || kind == SeatKind.Closed) return kind;
            return kind == SeatKind.Human ? SeatKind.Ai : SeatKind.Human;
        }


        void AddSeat(VisualElement box, int seat)
        {
            VisualElement row = Ui.Add(box, "seat-row");
            row.name = $"seat-{seat}";
            VisualElement swatch = Ui.Add(row, "seat-swatch");
            swatch.style.backgroundColor = MatchSettings.SeatColors[seat];
            Seat data = MatchSettings.Seats[seat];
            if (seat == 0)
            {
                Ui.AddLabel(row, $"{MatchSettings.SeatName(seat)} · You", "seat-name");
                Ui.AddLabel(row, "Chosen above", "seat-fixed");
                Ui.AddLabel(row, "", "seat-fixed");
                Ui.AddLabel(row, "", "seat-fixed");
            }
            else
            {
                // The first opponent is always there; the others are opened and closed here
                seatButtons[seat, 0] = Ui.AddButton(row, $"seat-kind-{seat}", "", "seat-cell", () =>
                {
                    SeatKind next = NextKind(seat, data.Kind);
                    if (next != data.Kind) game.ChangeSeat(seat, next);
                });
                seatButtons[seat, 0].AddToClassList("seat-kind");
                seatButtons[seat, 1] = Ui.AddButton(row, $"seat-faction-{seat}", "", "seat-cell", () =>
                {
                    data.Faction = data.Faction == null ? Faction.Tharsis : data.Faction == Faction.Tharsis ? Faction.SolarUnion : (Faction?)null;
                    Changed(seat);
                });
                seatButtons[seat, 2] = Ui.AddButton(row, $"seat-difficulty-{seat}", "", "seat-cell", () =>
                {
                    data.Difficulty = (Difficulty)(((int)data.Difficulty + 1) % 3);
                    Changed(seat);
                });
                seatButtons[seat, 3] = Ui.AddButton(row, $"seat-personality-{seat}", "", "seat-cell", () =>
                {
                    data.Personality = data.Personality == null ? Personality.Aggressive
                        : (int)data.Personality.Value < 2 ? (Personality)((int)data.Personality.Value + 1) : (Personality?)null;
                    Changed(seat);
                });
            }
            seatButtons[seat, 4] = Ui.AddButton(row, $"seat-team-{seat}", "", "seat-cell", () =>
            {
                data.Team = data.Team % MatchSettings.MaxSeats + 1;
                Changed(seat);
            });
            seatButtons[seat, 4].AddToClassList("seat-team");
        }

        void Changed(int seat)
        {
            lastSeat = seat;
            Refresh();
            // Teams and factions changed: the LAN players see it in their lobby and must confirm again
            LanLobby.SettingsChanged();
            shownLobby = LanLobby.Version;
        }

        /// <summary>At least two sides: someone must be an enemy.</summary>
        static bool TwoSides()
        {
            int[] active = MatchSettings.ActiveSeats();
            foreach (int a in active)
            {
                foreach (int b in active)
                {
                    if (MatchSettings.Seats[a].Team != MatchSettings.Seats[b].Team) return true;
                }
            }
            return false;
        }

        void RefreshSeats()
        {
            if (seatNote == null) return;
            bool many = MatchSettings.FourCorners;
            int players = MatchSettings.PlayerCount;
            for (int i = 0; i < countButtons.Count; i++) countButtons[i].EnableInClassList("setup-choice-on", i + 2 == players);
            countNote.text = players == 2 ? "Two players: the small or the large map"
                : players <= 4 ? $"{players} players: the large map with the starts in its corners"
                : $"{players} players: the huge map with the starts in a ring";
            for (int seat = 0; seat < MatchSettings.MaxSeats; seat++)
            {
                Seat data = MatchSettings.Seats[seat];
                bool open = data.Kind != SeatKind.Closed;
                // Only as many rows as there are players
                Ui.Show(scroll.Q($"seat-{seat}"), open);
                bool human = data.Kind == SeatKind.Human && seat > 0;
                if (seatButtons[seat, 0] != null)
                {
                    // A LAN player's seat shows whether someone has taken it
                    seatButtons[seat, 0].text = !human ? SeatKindNames[(int)data.Kind]
                        : !LanLobby.Filled(seat) ? "Player: open"
                        : (LanLobby.IsReady(seat) ? "✓ " : "") + (string.IsNullOrEmpty(data.Nickname) ? "Player" : data.Nickname);
                    seatButtons[seat, 0].EnableInClassList("seat-ready", human && LanLobby.IsReady(seat));
                    seatButtons[seat, 0].EnableInClassList("setup-choice-on", open);
                    seatButtons[seat, 0].EnableInClassList("seat-locked", !NetSession.IsHost);
                    // Two players: the opponent plays the other faction, as always. LAN players pick their own
                    seatButtons[seat, 1].text = !many ? "The other" : data.Faction.HasValue ? MatchSettings.Describe(data.Faction.Value) : "Random";
                    seatButtons[seat, 1].SetEnabled(open && many && !human);
                    seatButtons[seat, 2].text = data.Difficulty.ToString();
                    seatButtons[seat, 3].text = data.Personality.HasValue ? MatchSettings.Describe(data.Personality.Value) : "Random";
                    Ui.Show(seatButtons[seat, 1], open);
                    for (int i = 2; i <= 3; i++) Ui.Show(seatButtons[seat, i], open && !human);
                }
                seatButtons[seat, 4].text = $"Team {data.Team}";
                Ui.Show(seatButtons[seat, 4], open);
            }
            Seat last = MatchSettings.Seats[lastSeat];
            // Difficulty and opponent type only describe an AI seat
            string about = lastSeat == 0 || last.Kind != SeatKind.Ai ? ""
                : $"{MatchSettings.SeatName(lastSeat)}: {DifficultyNotes[(int)last.Difficulty]}. {PersonalityNotes[last.Personality.HasValue ? (int)last.Personality.Value : 3]}. ";
            seatNote.text = TwoSides()
                ? about + "The same team number makes allies from the start"
                : "Everyone is in one team: give at least one player another team number";
            seatNote.EnableInClassList("setup-warning", !TwoSides());
        }

        /// <summary>Scrolls a choice into view, e.g. before a test clicks it.</summary>
        public void Reveal(string name)
        {
            VisualElement element = scroll.Q(name);
            if (element != null) scroll.ScrollTo(element);
        }
        readonly Button start;
        readonly List<Button> stormButtons = new List<Button>();
        readonly List<Button> sizeButtons = new List<Button>();
        readonly List<Button> countButtons = new List<Button>();
        readonly Label countNote;
        readonly List<Button> resourceButtons = new List<Button>();

        Button StormButton(VisualElement box, string name, string title, string rule, Action toggle)
        {
            Button button = Ui.AddButton(box, name, "", "setup-path", () =>
            {
                toggle();
                LanLobby.SettingsChanged();
                Refresh();
            });
            Ui.AddLabel(button, "", "setup-check");
            VisualElement text = Ui.Add(button, "setup-path-text");
            Ui.AddLabel(text, title, "setup-path-name");
            Ui.AddLabel(text, rule, "setup-path-rule");
            return button;
        }

        public bool Open => backdrop.style.display != DisplayStyle.None;

        int shownLobby = -1;

        /// <summary>LAN host: shows who has joined; the match starts only when every seat for a player is taken.</summary>
        public void Tick()
        {
            if (lanStatus == null || !Open) return;
            if (shownLobby != LanLobby.Version)
            {
                shownLobby = LanLobby.Version;
                Refresh();
            }
            if (LanLobby.TickCountdown())
            {
                StartNow();
                return;
            }
            bool seated = LanLobby.AllSeated;
            int seats = LanLobby.HumanSeats, joined = LanLobby.JoinedPlayers;
            float left = LanLobby.CountdownLeft;
            List<string> waiting = LanLobby.NotReady();
            lanStatus.text = !seated
                ? seats == 0 ? "No seat is set to \"Player\"" : $"{LanLobby.Status}. {joined} of {seats} players have joined"
                : left > 0f ? $"Everyone is ready. The match starts in {Mathf.CeilToInt(left)}"
                : waiting.Count > 0 ? $"Waiting for {string.Join(", ", waiting)} to be ready" + (LanLobby.HostReady ? "" : ". Press Start Match when you are ready")
                : LanLobby.HostReady ? "Everyone is ready" : "Everyone is ready. Press Start Match to begin";
            lanStatus.EnableInClassList("lan-status-ready", seated && waiting.Count == 0);
            start.SetEnabled(seated && TwoSides());
            start.text = !LanLobby.HostReady ? "Start Match"
                : left > 0f ? $"Starting in {Mathf.CeilToInt(left)} · Cancel"
                : "Waiting for the others · Cancel";
        }

        /// <summary>
        /// Start Match. In a LAN game it says the host is ready, or takes that back; the match starts when everyone
        /// is ready and the countdown has run (stage 10).
        /// </summary>
        public void Confirm()
        {
            if (!Open) return;
            if (lanStatus != null && !LanLobby.AllSeated) return;
            if (!TwoSides()) return;
            if (lanStatus != null)
            {
                LanLobby.SetHostReady(!LanLobby.HostReady);
                Tick();
                return;
            }
            StartNow();
        }

        void StartNow()
        {
            if (!Open || !TwoSides()) return;
            Ui.Show(backdrop, false);
            // The map is built now if the settings changed it; Random is settled when the match begins
            game.StartFromSetup();
        }

        static int OnCount()
        {
            int count = 0;
            for (int i = 0; i < MatchSettings.PathCount; i++) count += MatchSettings.IsOn((VictoryPath)i) ? 1 : 0;
            return count;
        }

        public void Refresh()
        {
            int size = MatchSettings.Huge ? 2 : MatchSettings.LargeMap || MatchSettings.FourCorners ? 1 : 0;
            for (int i = 0; i < sizeButtons.Count; i++) sizeButtons[i].EnableInClassList("setup-choice-on", size == i);
            sizeButtons[0].SetEnabled(!MatchSettings.FourCorners);
            sizeButtons[1].SetEnabled(!MatchSettings.Huge);
            sizeButtons[2].SetEnabled(MatchSettings.Huge);
            sizeButtons[0].tooltip = MatchSettings.FourCorners ? "Only for two players" : "";
            sizeButtons[1].tooltip = MatchSettings.Huge ? "Only for two to four players" : "";
            sizeButtons[2].tooltip = MatchSettings.Huge ? "" : "Only for five to eight players";
            sizeNote.text = MatchSettings.Huge
                ? "Five to eight players: the huge map, 120 minutes. Plenty: twice the fields in the valley, for fast expansion"
                : MatchSettings.FourCorners
                ? "Three or four players: the large map, 90 minutes. Plenty: twice the fields in the valley, for fast expansion"
                : "Large: 2.4 × the area, 90 minutes. Plenty: twice the fields in the valley, for fast expansion";
            for (int i = 0; i < resourceButtons.Count; i++) resourceButtons[i].EnableInClassList("setup-choice-on", MatchSettings.PlentyResources == (i == 1));
            RefreshSeats();
            preview.Refresh();
            start.SetEnabled(TwoSides() && (!NetSession.IsHost || LanLobby.AllSeated));
            for (int i = 0; i < pathButtons.Count; i++)
            {
                bool on = MatchSettings.IsOn((VictoryPath)i);
                pathButtons[i].EnableInClassList("setup-path-on", on);
                pathButtons[i].Q<Label>(className: "setup-check").text = on ? "✓" : "";
            }
            for (int i = 0; i < stormButtons.Count; i++)
            {
                bool on = i == 0 ? MatchSettings.Sandstorms : MatchSettings.SolarStorms;
                stormButtons[i].EnableInClassList("setup-path-on", on);
                stormButtons[i].Q<Label>(className: "setup-check").text = on ? "✓" : "";
            }
            int faction = MatchSettings.PlayerFaction.HasValue ? (int)MatchSettings.PlayerFaction.Value : 2;
            for (int i = 0; i < factionButtons.Count; i++) factionButtons[i].EnableInClassList("setup-choice-on", faction == i);
            string others = MatchSettings.FourCorners ? "Each opponent plays the faction set below" : "The opponent plays the other faction";
            factionNote.text = MatchSettings.PlayerFaction.HasValue
                ? MatchSettings.Strength(MatchSettings.PlayerFaction.Value) + ". " + others
                : "Decided when the match starts. " + others;
        }
    }

    /// <summary>Top right during the match: clock and the state of every enabled victory path.</summary>
    public sealed class ObjectivePanel
    {
        readonly GameBootstrap game;
        readonly VisualElement panel;
        readonly Label clock, time, sun, weather, score, terraform, ice;
        readonly VisualElement icePips, iceRow;
        readonly List<VisualElement> pips = new List<VisualElement>();

        public ObjectivePanel(VisualElement root, GameBootstrap owner)
        {
            game = owner;
            panel = Ui.Add(root, "objectives");
            // Sol on the left, the running match time in its own box on the right
            VisualElement top = Ui.Add(panel, "objective-top");
            clock = Ui.AddLabel(top, "", "objective-clock");
            time = Ui.AddLabel(top, "", "objective-time");
            sun = Ui.AddLabel(panel, "", "objective-line");
            weather = Ui.AddLabel(panel, "", "objective-line");
            weather.AddToClassList("objective-weather");
            score = Ui.AddLabel(panel, "", "objective-line");
            iceRow = Ui.Add(panel, "objective-row");
            Ui.AddLabel(iceRow, "Ice fields", "objective-name");
            icePips = Ui.Add(iceRow, "objective-pips");
            ice = Ui.AddLabel(panel, "", "objective-line");
            terraform = Ui.AddLabel(panel, "", "objective-line");
        }

        public void Tick()
        {
            Match match = game.Match;
            bool running = match.State != MatchState.Setup;
            Ui.Show(panel, running);
            if (!running) return;

            // Sol (Mars day) of the planned 45 or 90 minutes, then the running match time
            int sol = Mathf.FloorToInt((match.Clock + DayCycle.StartAt) / DayCycle.CycleSeconds) + 1;
            int sols = Mathf.CeilToInt((Match.ScoreSeconds + DayCycle.StartAt) / DayCycle.CycleSeconds);
            Ui.SetText(clock, $"Sol {sol} / {sols}");
            Ui.SetText(time, Clock(match.Clock, true));
            Ui.SetText(sun, DayCycle.IsNight ? $"Night, sunrise in {Clock(DayCycle.UntilChange)}" : $"Day, sunset in {Clock(DayCycle.UntilChange)}");
            string storm = Weather.Status(game.Colony);
            Ui.SetText(weather, storm ?? "");
            Ui.Show(weather, storm != null);
            bool scored = MatchSettings.IsOn(VictoryPath.Score);
            Ui.SetText(score, scored ? $"Score count in {Clock(Mathf.Max(0f, Match.ScoreSeconds - match.Clock))}" : "");
            Ui.Show(score, scored);

            bool fields = MatchSettings.IsOn(VictoryPath.IceFields);
            Ui.Show(iceRow, fields);
            while (pips.Count < match.Fields.Count) pips.Add(Ui.Add(icePips, "objective-pip"));
            for (int i = 0; i < match.Fields.Count; i++)
            {
                IceField field = match.Fields[i];
                Color color = field.Contested ? new Color(1f, 0.62f, 0.12f) : field.Holder != null ? field.Holder.Color : new Color(0.55f, 0.5f, 0.47f);
                pips[i].style.backgroundColor = color;
            }
            Ui.SetText(ice, fields ? HoldText(match) : "");
            Ui.Show(ice, ice.text.Length > 0);

            Ui.SetText(terraform, MatchSettings.IsOn(VictoryPath.Terraforming) ? TowerText(match) : "");
            Ui.Show(terraform, terraform.text.Length > 0);
            bool danger = false;
            foreach (Colony colony in game.Colonies) danger |= Diplomacy.HostileToPlayer(colony) && match.Record(colony).Tower != null;
            terraform.EnableInClassList("objective-danger", danger);
        }

        /// <summary>Allies hold their fields together; the first hostile side counting down is shown before your own.</summary>
        string HoldText(Match match)
        {
            foreach (Colony colony in game.Colonies)
            {
                FactionRecord record = match.Record(colony);
                if (record.IceHeld <= 0f || !Diplomacy.HostileToPlayer(colony)) continue;
                return $"{match.Label(colony)} holds {record.FieldsHeld}: victory in {Clock(Match.IceHoldSeconds - record.IceHeld)}";
            }
            FactionRecord own = match.Record(game.Colony);
            if (own.IceHeld > 0f) return $"{(game.Colonies.Count > 2 ? "Your alliance holds" : "You hold")} {own.FieldsHeld}: victory in {Clock(Match.IceHoldSeconds - own.IceHeld)}";
            return "";
        }

        string TowerText(Match match)
        {
            var lines = new List<string>();
            foreach (Colony colony in game.Colonies)
            {
                Describe(match.Record(colony), colony == game.Colony ? "Your tower" : $"{match.Label(colony)} tower", lines);
            }
            return string.Join("\n", lines);
        }

        static void Describe(FactionRecord record, string name, List<string> lines)
        {
            if (record.Tower == null) return;
            if (!record.Tower.IsFinished) lines.Add($"{name}: stage {record.TowerStage} of 5");
            else lines.Add($"{name}: victory in {Clock(Match.TerraformHoldSeconds - record.TowerHeld)}");
        }

        /// <summary>m:ss, or mm:ss when padded (the running match clock).</summary>
        static string Clock(float seconds, bool padded = false)
        {
            int total = Mathf.Max(0, padded ? Mathf.FloorToInt(seconds) : Mathf.CeilToInt(seconds));
            return padded ? $"{total / 60:00}:{total % 60:00}" : $"{total / 60}:{total % 60:00}";
        }
    }

    /// <summary>End of the match: "Victory" or "Defeat" over the camera flight, then the statistics.</summary>
    public sealed class EndScreen
    {
        const float BannerSeconds = 5.5f;

        readonly GameBootstrap game;
        readonly VisualElement banner, stats;
        readonly Graph graph;
        readonly List<Button> tabs = new List<Button>();
        float shownAt = -1f;

        public EndScreen(VisualElement root, GameBootstrap owner)
        {
            game = owner;
            banner = Ui.Add(root, "end-banner");
            banner.name = "end-banner";
            stats = Ui.Add(root, "menu-backdrop", true);
            stats.name = "end-stats";
            graph = new Graph();
            Ui.Show(banner, false);
            Ui.Show(stats, false);
        }

        public bool StatsShown => stats.resolvedStyle.display == DisplayStyle.Flex;

        public void Show()
        {
            Match match = game.Match;
            bool won = match.PlayerWon;
            banner.Clear();
            Ui.AddLabel(banner, won ? "VICTORY" : match.Winner == null ? "MATCH OVER" : "DEFEAT", "end-title").AddToClassList(won ? "end-victory" : "end-defeat");
            Ui.AddLabel(banner, match.Reason, "end-reason");
            Ui.Show(banner, true);
            shownAt = Time.unscaledTime;
            BuildStats(match, won);
        }

        public void Tick()
        {
            if (shownAt < 0f) return;
            float age = Time.unscaledTime - shownAt;
            banner.style.opacity = Mathf.Clamp01(age / 0.8f);
            if (age < BannerSeconds || StatsShown) return;
            Ui.Show(banner, false);
            Ui.Show(stats, true);
        }

        public void Hide()
        {
            shownAt = -1f;
            Ui.Show(banner, false);
            Ui.Show(stats, false);
        }

        /// <summary>Skips the camera flight.</summary>
        public void Skip() => shownAt = Time.unscaledTime - BannerSeconds;

        void BuildStats(Match match, bool won)
        {
            stats.Clear();
            VisualElement box = Ui.Add(stats, "end-panel", true);
            Ui.AddLabel(box, won ? "VICTORY" : "DEFEAT", "end-small-title").AddToClassList(won ? "end-victory" : "end-defeat");
            string personality = "";
            foreach (AiPlayer ai in game.Ais)
            {
                string who = game.Colonies.Count > 2 ? $"{ai.Colony.Name}: " : "Opponent: ";
                personality += $" · {who}{MatchSettings.Describe(ai.Profile.Personality)}, {ai.Profile.Difficulty}";
            }
            Ui.AddLabel(box, $"{match.Reason}\nMatch length {(int)(match.Clock / 60f)}:{(int)match.Clock % 60:00}{personality}", "menu-subtitle");

            // One column per colony, the player's first
            VisualElement table = Ui.Add(box, "end-table");
            IReadOnlyList<Colony> all = game.Colonies;
            string[] Each(Func<Colony, string> value)
            {
                var values = new string[all.Count];
                for (int i = 0; i < all.Count; i++) values[i] = value(all[i]);
                return values;
            }
            Row(table, "", Each(colony => colony == game.Colony ? "You" : all.Count <= 2 ? "Enemy" : colony.Name), "end-head", all);
            Row(table, "Resources gathered", Each(colony => colony.GatheredTotal.ToString()));
            Row(table, "Units trained", Each(colony => match.Record(colony).Trained.ToString()));
            Row(table, "Units lost", Each(colony => match.Record(colony).Lost.ToString()));
            Row(table, "Enemies defeated", Each(colony => match.Record(colony).Kills.ToString()));
            Row(table, "Buildings completed", Each(colony => match.Record(colony).BuildingsBuilt.ToString()));
            Row(table, "Buildings lost", Each(colony => match.Record(colony).BuildingsLost.ToString()));
            Row(table, "Score", Each(colony => match.Score(colony).ToString()), "end-head");
            if (all.Count > 2) Row(table, "Winner", Each(colony => match.Won(colony) ? "✓" : ""), "end-head");

            VisualElement tabRow = Ui.Add(box, "end-tabs");
            tabs.Clear();
            foreach (string name in new[] { "Army", "Economy", "Units", "Buildings" })
            {
                string chosen = name;
                tabs.Add(Ui.AddButton(tabRow, $"graph-{name}", name, "setup-choice", () => ShowGraph(chosen)));
            }
            box.Add(graph);
            ShowGraph("Army");

            VisualElement buttons = Ui.Add(box, "end-buttons");
            Ui.AddButton(buttons, "play-again", "Play again", "menu-button", game.StartNewMap);
            Ui.AddButton(buttons, "end-quit", "Quit Game", "menu-button", GameBootstrap.Quit);
        }

        void ShowGraph(string name)
        {
            foreach (Button tab in tabs) tab.EnableInClassList("setup-choice-on", tab.text == name);
            Func<MatchSample, int> pick = name switch
            {
                "Economy" => sample => sample.Gathered,
                "Units" => sample => sample.Units,
                "Buildings" => sample => sample.Buildings,
                _ => sample => sample.Army,
            };
            var lines = new List<(IReadOnlyList<MatchSample>, Color)>();
            foreach (Colony colony in game.Colonies) lines.Add((game.Match.Record(colony).Samples, colony.Color));
            graph.Set(lines, pick);
        }

        static void Row(VisualElement table, string name, string[] values, string style = null, IReadOnlyList<Colony> colours = null)
        {
            VisualElement row = Ui.Add(table, "end-row");
            if (style != null) row.AddToClassList(style);
            Ui.AddLabel(row, name, "end-cell-name");
            for (int i = 0; i < values.Length; i++)
            {
                Label cell = Ui.AddLabel(row, values[i], "end-cell");
                if (colours != null) cell.style.color = Color.Lerp(colours[i].Color, Color.white, 0.35f);
            }
        }
    }

    /// <summary>One history line per colony over the match time, the player's on top.</summary>
    public sealed class Graph : VisualElement
    {
        readonly List<List<Vector2>> lines = new List<List<Vector2>>();
        readonly List<Color> colors = new List<Color>();

        public Graph()
        {
            AddToClassList("end-graph");
            generateVisualContent += Draw;
        }

        public void Set(List<(IReadOnlyList<MatchSample> samples, Color color)> series, Func<MatchSample, int> pick)
        {
            lines.Clear();
            colors.Clear();
            float end = 1f, top = 1f;
            foreach ((IReadOnlyList<MatchSample> samples, Color _) in series)
            {
                foreach (MatchSample sample in samples) { end = Mathf.Max(end, sample.Time); top = Mathf.Max(top, pick(sample)); }
            }
            foreach ((IReadOnlyList<MatchSample> samples, Color color) in series)
            {
                var points = new List<Vector2>();
                foreach (MatchSample sample in samples) points.Add(new Vector2(sample.Time / end, pick(sample) / (top * 1.1f)));
                lines.Add(points);
                colors.Add(Color.Lerp(color, Color.white, 0.22f));
            }
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            Rect area = contentRect;
            if (area.width < 2f || area.height < 2f) return;
            Painter2D painter = context.painter2D;
            painter.lineWidth = 1f;
            painter.strokeColor = new Color(1f, 0.86f, 0.75f, 0.12f);
            for (int i = 1; i < 4; i++)
            {
                float y = area.height * i / 4f;
                painter.BeginPath();
                painter.MoveTo(new Vector2(0f, y));
                painter.LineTo(new Vector2(area.width, y));
                painter.Stroke();
            }
            for (int i = lines.Count - 1; i >= 0; i--) Line(painter, area, lines[i], colors[i]);
        }

        static void Line(Painter2D painter, Rect area, List<Vector2> points, Color color)
        {
            if (points.Count < 2) return;
            painter.lineWidth = 3f;
            painter.lineJoin = LineJoin.Round;
            painter.strokeColor = color;
            painter.BeginPath();
            for (int i = 0; i < points.Count; i++)
            {
                var point = new Vector2(points[i].x * area.width, area.height * (1f - points[i].y));
                if (i == 0) painter.MoveTo(point);
                else painter.LineTo(point);
            }
            painter.Stroke();
        }
    }
}
