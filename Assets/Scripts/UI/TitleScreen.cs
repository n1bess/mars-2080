using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>
    /// The start page when the game launches: the real Martian landscape at dusk behind a slowly circling camera,
    /// the title and the main menu (New Game, Tutorial, Load Game, Field Guide, Settings, Quit).
    /// </summary>
    public sealed class TitleScreen
    {
        /// <summary>Shown once per launch; "Play again" and loading go straight on.</summary>
        public static bool Seen;

        const float OrbitDegrees = 3f;
        const float OrbitDistance = 62f;

        readonly GameBootstrap game;
        readonly VisualElement screen;
        readonly VisualElement buttons;
        readonly VisualElement panel;
        readonly List<VisualElement> hidden = new List<VisualElement>();
        readonly float homeYaw;

        public bool Open { get; private set; } = true;
        public FieldGuide Guide { get; private set; }

        public TitleScreen(VisualElement root, GameBootstrap game)
        {
            this.game = game;
            Seen = true;

            // The game's own display stays out of the picture
            foreach (VisualElement child in root.Children())
            {
                if (child.resolvedStyle.visibility == Visibility.Hidden) continue;
                child.style.visibility = Visibility.Hidden;
                hidden.Add(child);
            }

            screen = Ui.Add(root, "title-screen", true);
            screen.name = "title-screen";
            VisualElement side = Ui.Add(screen, "title-side", true);
            Ui.AddLabel(side, "MARS", "title-name");
            Ui.AddLabel(side, "2080", "title-year");
            Ui.AddLabel(side, "Build a colony. Hold the ice. Win the red planet.", "title-tagline");
            buttons = Ui.Add(side, "title-buttons");
            Ui.AddButton(buttons, "title-new", "New Game", "title-button", NewGame).AddToClassList("title-button-main");
            Ui.AddButton(buttons, "title-tutorial", "Tutorial", "title-button", Tutorial);
            Ui.AddButton(buttons, "title-lan", "LAN Game", "title-button", ShowLan);
            Ui.AddButton(buttons, "title-load", "Load Game", "title-button", () => game.Hud.ShowSaves(OpenPanel(), ClosePanel));
            Ui.AddButton(buttons, "title-guide", "Field Guide", "title-button", ShowGuide);
            Ui.AddButton(buttons, "title-settings", "Settings", "title-button", () => game.Hud.ShowSettings(OpenPanel(), ClosePanel));
            Ui.AddButton(buttons, "title-quit", "Quit", "title-button", GameBootstrap.Quit);
            Ui.AddLabel(side, "Against up to seven AIs or LAN players · Windows and Linux", "title-foot");
            // Small, at the very bottom: which version and build this is, to compare before a LAN game
            Ui.AddLabel(side, BuildInfo.Label, "title-version").name = "title-version";

            panel = Ui.Add(screen, "title-panel", true);
            panel.name = "title-panel";
            Ui.Show(panel, false);

            // Dusk over the home base, seen from a slow circling flight
            Time.timeScale = 0f;
            homeYaw = game.Camera.Yaw;
            DayCycle.SetForTest(DayCycle.SunsetAt - 6f);
            game.Camera.FlyTo(game.Map.Starts[0], OrbitDistance);
        }

        public void Tick()
        {
            if (!Open) return;
            game.Camera.TurnTo(game.Camera.Yaw + OrbitDegrees);
            TickLan();
        }

        // ---- LAN game ----

        VisualElement lanGames;
        Label lanStatus;
        TextField lanAddress;
        VisualElement lanFactions;
        readonly List<Button> factionButtons = new List<Button>();
        Faction? guestFaction;
        Button lanReady;
        int shownLobby = -1;
        float nextLanRefresh;
        string shownGames = "";

        /// <summary>Host a game, pick one found in the network, or type the host's address.</summary>
        public void ShowLan()
        {
            VisualElement target = OpenPanel();
            Ui.AddLabel(target, "LAN game", "menu-heading");
            Ui.AddLabel(target, "Up to eight players on computers in the same network. The host chooses the map, the rules and the seats", "lan-status");
            // The nickname the others see, kept for next time (stage 10)
            VisualElement nameRow = Ui.Add(target, "lan-row");
            Ui.AddLabel(nameRow, "Your name", "lan-name-label");
            var nameField = new TextField { name = "lan-name", value = MatchSettings.Nickname, maxLength = MatchSettings.NicknameMax };
            nameField.AddToClassList("lan-address");
            nameField.RegisterValueChangedCallback(change => MatchSettings.SetNickname(change.newValue));
            nameField.RegisterCallback<FocusOutEvent>(_ => nameField.SetValueWithoutNotify(MatchSettings.Nickname));
            nameRow.Add(nameField);
            Ui.AddButton(target, "lan-host", "Host a game", "menu-button", HostLan);
            string addresses = string.Join("  or  ", NetSession.LocalAddresses());
            Ui.AddLabel(target, addresses.Length > 0 ? $"This computer: {addresses}" : "This computer has no network address", "lan-address-label").name = "lan-own-address";
            Ui.AddLabel(target, "Games in your network", "setup-heading");
            lanGames = Ui.Add(target, "lan-games");
            Ui.AddLabel(lanGames, "Searching…", "setup-note");
            Ui.AddLabel(target, "Or type the host's address", "setup-heading");
            VisualElement row = Ui.Add(target, "lan-row");
            lanAddress = new TextField { name = "lan-address", value = LanLobby.HostAddress ?? "" };
            lanAddress.AddToClassList("lan-address");
            row.Add(lanAddress);
            Ui.AddButton(row, "lan-join", "Join", "menu-button", () => JoinLan(lanAddress.value));
            lanStatus = Ui.AddLabel(target, LanLobby.Status, "lan-status");
            lanStatus.name = "lan-guest-status";
            // Ready: the host's countdown begins when every player has pressed it (stage 10)
            lanReady = Ui.AddButton(target, "lan-ready", "Ready", "menu-button", () =>
            {
                LanLobby.SetReady(!LanLobby.GuestReady);
                shownLobby = -1;
            });
            Ui.Show(lanReady, false);
            // With three or four players a guest picks a faction of their own
            lanFactions = Ui.Add(target, "setup-row");
            for (int i = 0; i <= 2; i++)
            {
                Faction? choice = i < 2 ? (Faction)i : null;
                string id = choice.HasValue ? choice.Value.ToString() : "Random";
                Button button = Ui.AddButton(lanFactions, $"lan-faction-{id}", choice.HasValue ? MatchSettings.Describe(choice.Value) : "Random", "setup-choice", () =>
                {
                    guestFaction = choice;
                    LanLobby.Choose(choice);
                    shownLobby = -1;
                });
                factionButtons.Add(button);
            }
            Ui.Show(lanFactions, false);
            Ui.AddButton(target, "lan-back", "Back", "menu-button", () =>
            {
                NetSession.StopSearch();
                if (NetSession.IsGuest) NetSession.Close();
                lanGames = null;
                ClosePanel();
            });
            shownGames = "";
            NetSession.StartSearch();
        }

        void HostLan()
        {
            LanLobby.Host();
            if (NetSession.Current == null || NetSession.Current.Problem != null)
            {
                if (lanStatus != null) lanStatus.text = LanLobby.Status;
                NetSession.Close();
                return;
            }
            lanGames = null;
            // The same map again, now built for the LAN: settings screen and menu know about the second player
            Seen = true;
            GameBootstrap.RequestMap(game.Map.Seed);
            game.Reload();
        }

        public void JoinLan(string address)
        {
            if (string.IsNullOrWhiteSpace(address)) return;
            LanLobby.Join(address);
            if (lanStatus != null) lanStatus.text = LanLobby.Status;
        }

        void TickLan()
        {
            if (lanGames == null || Time.unscaledTime < nextLanRefresh) return;
            nextLanRefresh = Time.unscaledTime + 0.5f;
            if (lanStatus != null) lanStatus.text = LanLobby.Status;
            if (lanReady != null)
            {
                bool seated = NetSession.IsGuest && LanLobby.GuestSeat > 0 && !LanLobby.StartPending;
                Ui.Show(lanReady, seated);
                lanReady.text = LanLobby.GuestReady ? "✓ Ready · press to take back" : "Ready";
                lanReady.EnableInClassList("setup-choice-on", LanLobby.GuestReady);
            }
            if (lanFactions != null && shownLobby != LanLobby.Version)
            {
                shownLobby = LanLobby.Version;
                bool picks = NetSession.IsGuest && LanLobby.GuestPicksFaction;
                Ui.Show(lanFactions, picks);
                int chosen = guestFaction.HasValue ? (int)guestFaction.Value : 2;
                for (int i = 0; i < factionButtons.Count; i++) factionButtons[i].EnableInClassList("setup-choice-on", chosen == i);
            }
            var games = NetSession.FoundGames;
            string list = string.Join(";", games);
            if (list == shownGames) return;
            shownGames = list;
            lanGames.Clear();
            if (games.Count == 0) Ui.AddLabel(lanGames, "No game found yet. The host may need to allow the game in the Windows firewall", "setup-note");
            foreach ((string address, string name) in games)
            {
                string chosen = address;
                Ui.AddButton(lanGames, $"lan-game-{address}", $"{name}   ·   {address}", "lan-game", () => JoinLan(chosen));
            }
        }

        public void ShowGuide()
        {
            VisualElement target = OpenPanel();
            target.AddToClassList("title-panel-wide");
            Guide = new FieldGuide(target, game.Assets, ClosePanel);
        }

        VisualElement OpenPanel()
        {
            panel.Clear();
            panel.RemoveFromClassList("title-panel-wide");
            Ui.Show(panel, true);
            return panel;
        }

        void ClosePanel()
        {
            panel.Clear();
            Guide = null;
            Ui.Show(panel, false);
        }

        void NewGame()
        {
            Close();
            game.Hud.ShowSetup();
        }

        void Tutorial()
        {
            Close();
            game.StartPractice();
        }

        /// <summary>Back to the game's own display, the camera over the home base in the morning.</summary>
        public void Close()
        {
            if (!Open) return;
            Open = false;
            screen.RemoveFromHierarchy();
            foreach (VisualElement element in hidden) element.style.visibility = StyleKeyword.Null;
            DayCycle.Restart();
            game.Camera.StopFlight();
            game.Camera.TurnTo(homeYaw);
            game.Camera.JumpTo(game.Map.Starts[0] + Quaternion.Euler(0f, homeYaw, 0f) * new Vector3(0f, 0f, 9f));
            game.Camera.SetZoom(40f);
        }
    }
}
