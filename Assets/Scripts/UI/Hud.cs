using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>Display: holds resource bar, selection panel, minimap, messages, help and pause menu together.</summary>
    public sealed class Hud : MonoBehaviour
    {
        static readonly (string Key, string Action)[] Controls =
        {
            ("Left click / drag", "Select"),
            ("Double click", "Select all of this type"),
            ("Right click", "Move, mine, build, attack"),
            ("F, then click", "Attack-move: fight on the way"),
            ("G / J / K", "Aggressive, defensive, hold"),
            ("Shift", "Add, queue, place several"),
            ("X", "Stop"),
            ("Tab", "Next idle worker"),
            ("Ctrl + 1–9", "Set group, recall with 1–9"),
            ("WASD / screen edge", "Move camera"),
            ("Mouse wheel, Q / E", "Zoom, rotate"),
            ("Wheel or drag", "Turn a building while placing"),
            ("Space", "Jump to selection"),
            ("C", "Colonists: next building category"),
            ("F2", "Research tree"),
            ("F3", "Diplomacy: alliances"),
            ("F1", "Show or hide this help"),
            ("Esc", "Menu")
        };

        GameBootstrap game;
        VisualElement root;
        VisualElement dragBox;
        VisualElement help;
        VisualElement menu;
        ResourceBar bar;
        AlertFeed alerts;
        Minimap minimap;
        CommandPanel commands;
        ObjectivePanel objectives;
        EndScreen end;
        ResearchWindow research;
        DiplomacyWindow diplomacy;

        /// <summary>LAN chat and the lines of map pings (stage 11).</summary>
        public ChatPanel Chat { get; private set; }

        public void Initialize(GameBootstrap owner, PanelSettings settings)
        {
            game = owner;
            var document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = settings;
            root = document.rootVisualElement;
            root.AddToClassList("hud");
            root.pickingMode = PickingMode.Ignore;

            bar = new ResourceBar(root, game.Colony, ToggleResearch, ToggleHelp, game.Colonies.Count > 2 ? ToggleDiplomacy : null);
            alerts = new AlertFeed(root, game);
            BuildHelp();
            commands = new CommandPanel(root, game);
            minimap = new Minimap(root, game, alerts);
            Chat = new ChatPanel(root, game);
            dragBox = Ui.Add(root, "drag-box");
            objectives = new ObjectivePanel(root, game);
            BuildMenu();
            ShowMenu(false);
            end = new EndScreen(root, game);
        }

        public SetupScreen Setup { get; private set; }

        /// <summary>Tests: whether the minimap shows.</summary>
        public bool MinimapShown => root.Q("minimap")?.resolvedStyle.display != DisplayStyle.None;

        /// <summary>Shown while a map is built (1.1); a tip for the waiting player, picked at random.</summary>
        static readonly string[] Tips =
        {
            "Hold more than half of the ice fields for 6 minutes to win, even against a larger army.",
            "The Terraforming Tower wins the match if it stands complete for 5 minutes. Guard it well.",
            "Geothermal Plants stand on steam vents and need Atmosphere Processing from the research tree.",
            "A sandstorm halves sight, slows units and leaves little solar power. Keep some power in reserve.",
            "In a solar storm people outdoors take radiation, drones land and turrets fail. Bring them inside.",
            "Tab jumps to the next idle worker: idle colonists gather nothing.",
            "Ctrl and a number keep a group; the number alone calls it back.",
            "F, then a click: attack-move. Units fight everything on the way instead of walking past.",
            "Shift queues orders and places several buildings in a row.",
            "Turn a building with the mouse wheel while placing it.",
            "Seats with the same team number start as allies. F3 opens diplomacy during the match.",
            "Losing your Command Center means defeat. Never leave it unguarded.",
            "Plenty of resources puts twice the fields in the valley, for fast expansion.",
            "Hard opponents focus their fire and pull back their wounded. Do the same.",
            "F2 opens the research tree. Research costs time; start it early.",
            "In a LAN match Enter opens the chat and Alt + click marks a place for your allies.",
            "Each faction has its own strengths. Tharsis and the Solar Union play differently.",
            "Walls and gates slow an attack down, turrets finish it.",
        };

        static int tip = -1;

        /// <summary>The tip on the loading screen; the same one before and after the scene loads.</summary>
        public static string LoadingTip => Tips[Mathf.Clamp(tip, 0, Tips.Length - 1)];

        VisualElement loading;

        /// <summary>Tests: whether the loading screen shows.</summary>
        public bool LoadingShown => loading != null && loading.parent != null;

        /// <summary>
        /// The loading screen over everything (1.1): the title, what is happening and a random tip. With fade it
        /// takes over from the scene before, which showed the same tip, and fades out once the world stands.
        /// </summary>
        public void ShowLoading(bool fade)
        {
            if (!fade || tip < 0) tip = Random.Range(0, Tips.Length);
            loading?.RemoveFromHierarchy();
            loading = Ui.Add(root, "loading-screen");
            loading.name = "loading-screen";
            VisualElement box = Ui.Add(loading, "loading-box");
            Ui.AddTitle(box);
            Ui.AddLabel(box, "Building the map…", "loading-status");
            Ui.AddLabel(box, "Tip", "loading-tip-title");
            Ui.AddLabel(box, LoadingTip, "loading-tip").name = "loading-tip";
            if (!fade) return;
            VisualElement shown = loading;
            // Transitions and the scheduler run on real time: the clock may still be stopped
            shown.schedule.Execute(() => shown.AddToClassList("loading-gone")).StartingIn(400);
            shown.schedule.Execute(() =>
            {
                shown.RemoveFromHierarchy();
                if (loading == shown) loading = null;
            }).StartingIn(1200);
        }

        /// <summary>Tests: whether the notifications on the left show.</summary>
        public bool AlertsShown => alerts.Shown;

        /// <summary>Tests: whether the resource bar at the top shows.</summary>
        public bool BarShown => bar.Shown;

        public void ShowSetup() => Setup = new SetupScreen(root, game);

        public TitleScreen Title { get; private set; }

        /// <summary>The start page with the main menu, shown when the game launches.</summary>
        public void ShowTitle() => Title = new TitleScreen(root, game);

        public void ShowEnd()
        {
            ShowMenu(false);
            research?.Show(false);
            end.Show();
        }

        public void SkipEndFlight() => end.Skip();

        public void HideEnd() => end.Hide();

        void OnDestroy()
        {
            minimap?.Dispose();
            Chat?.Dispose();
        }

        void BuildHelp()
        {
            help = Ui.Add(root, "help", true);
            Ui.AddLabel(help, "Controls", "help-title");
            var rows = new System.Collections.Generic.List<(string, string)>(Controls);
            // LAN only (stage 11), just before the help key itself
            if (NetSession.Online) rows.Insert(rows.Count - 2, ("Enter / Alt + click", "Chat, mark a place for allies"));
            foreach ((string key, string action) in rows)
            {
                VisualElement row = Ui.Add(help, "help-row");
                Ui.AddLabel(row, key, "help-key");
                Ui.AddLabel(row, action, "help-action");
            }
        }

        VisualElement menuButtons, menuPanel;
        Button surrender;

        void BuildMenu()
        {
            menu = Ui.Add(root, "menu-backdrop", true);
            VisualElement box = Ui.Add(menu, "menu", true);
            Ui.AddTitle(box);
            Ui.AddLabel(box, MatchSettings.Practice ? "Paused · Practice" : $"Paused · Map {game.Map.Seed}", "menu-subtitle");
            menuButtons = Ui.Add(box, "menu-list");
            menuPanel = Ui.Add(box, "menu-list");
            Ui.AddButton(menuButtons, "resume", "Resume", "menu-button", () => game.SetPaused(false));
            if (!MatchSettings.Practice && !NetSession.Online) Ui.AddButton(menuButtons, "save", "Save Game", "menu-button", () =>
            {
                if (game.SaveNow()) game.SetPaused(false);
            });
            if (!NetSession.Online) Ui.AddButton(menuButtons, "load", "Load Game", "menu-button", () => ShowSaves(menuPanel, Back));
            Ui.AddButton(menuButtons, "settings", "Settings", "menu-button", () => ShowSettings(menuPanel, Back));
            if (!MatchSettings.Practice) surrender = Ui.AddButton(menuButtons, "surrender", "Surrender", "menu-button", AskSurrender);
            Ui.AddButton(menuButtons, "new-map", NetSession.Online ? "Leave Match" : "New Map", "menu-button", game.StartNewMap);
            // Back to the start page, without quitting the game (1.1)
            Ui.AddButton(menuButtons, "start-page", "Start Page", "menu-button", game.BackToTitle);
            Ui.AddButton(menuButtons, "quit", "Quit Game", "menu-button", GameBootstrap.Quit);
            Back();

            void Back()
            {
                menuPanel.Clear();
                Ui.Show(menuPanel, false);
                Ui.Show(menuButtons, true);
            }

            // Stage 11: giving up needs a second click
            void AskSurrender()
            {
                menuPanel.Clear();
                Ui.Show(menuButtons, false);
                Ui.Show(menuPanel, true);
                Ui.AddLabel(menuPanel, "Surrender?", "menu-heading");
                string what = game.Colonies.Count <= 2 ? "The match ends and the other side wins."
                    : "Everything you own falls apart and you watch the rest of the match with the whole map open. Your allies play on.";
                Ui.AddLabel(menuPanel, what, "menu-note");
                Ui.AddButton(menuPanel, "surrender-confirm", "Surrender", "menu-button", game.Surrender);
                Ui.AddButton(menuPanel, "surrender-back", "Back", "menu-button", Back);
            }
        }

        /// <summary>Saved games, newest first; a click loads one.</summary>
        public void ShowSaves(VisualElement panel, System.Action back)
        {
            panel.Clear();
            Ui.Show(panel, true);
            if (menuButtons != null && panel == menuPanel) Ui.Show(menuButtons, false);
            Ui.AddLabel(panel, "Load Game", "menu-heading");
            var saves = SaveGame.List();
            if (saves.Count == 0) Ui.AddLabel(panel, "No saved games yet", "menu-note");
            for (int i = 0; i < saves.Count && i < 8; i++)
            {
                string file = saves[i].file;
                Ui.AddButton(panel, $"save-{i}", saves[i].title, "menu-save", () => game.LoadGame(file));
            }
            Ui.AddButton(panel, "back", "Back", "menu-button", back);
        }

        /// <summary>Volumes, graphics quality and game speed; kept between sessions.</summary>
        public void ShowSettings(VisualElement panel, System.Action back)
        {
            panel.Clear();
            Ui.Show(panel, true);
            if (menuButtons != null && panel == menuPanel) Ui.Show(menuButtons, false);
            Ui.AddLabel(panel, "Settings", "menu-heading");
            Volume("Music", () => GameOptions.MusicVolume, value => GameOptions.MusicVolume = value);
            Volume("Effects", () => GameOptions.EffectsVolume, value => GameOptions.EffectsVolume = value);
            Choice("Graphics", GameOptions.QualityNames, () => GameOptions.Quality, value => GameOptions.Quality = value);
            Choice("Game speed", GameOptions.SpeedNames, () => GameOptions.Speed, value => GameOptions.Speed = value);
            Ui.AddButton(panel, "back", "Back", "menu-button", () =>
            {
                PlayerPrefs.Save();
                back();
            });

            void Volume(string name, System.Func<float> get, System.Action<float> set)
            {
                VisualElement row = Ui.Add(panel, "menu-row");
                Ui.AddLabel(row, name, "menu-row-name");
                Label value = null;
                Ui.AddButton(row, $"{name}-down", "−", "menu-step", () => Change(-0.1f));
                value = Ui.AddLabel(row, "", "menu-row-value");
                Ui.AddButton(row, $"{name}-up", "+", "menu-step", () => Change(0.1f));
                Show();

                void Change(float step)
                {
                    set(Mathf.Round((get() + step) * 10f) / 10f);
                    Show();
                }

                void Show() => Ui.SetText(value, $"{Mathf.RoundToInt(get() * 100f)} %");
            }

            void Choice(string name, string[] options, System.Func<int> get, System.Action<int> set)
            {
                VisualElement row = Ui.Add(panel, "menu-row");
                Ui.AddLabel(row, name, "menu-row-name");
                var buttons = new System.Collections.Generic.List<Button>();
                for (int i = 0; i < options.Length; i++)
                {
                    int index = i;
                    buttons.Add(Ui.AddButton(row, $"{name}-{options[i]}", options[i], "menu-choice", () =>
                    {
                        set(index);
                        for (int b = 0; b < buttons.Count; b++) buttons[b].EnableInClassList("menu-choice-on", b == get());
                    }));
                }
                for (int b = 0; b < buttons.Count; b++) buttons[b].EnableInClassList("menu-choice-on", b == get());
            }
        }

        /// <summary>The research window is made when the match begins, once the faction (and its prices) is settled.</summary>
        public void OpenResearchBook()
        {
            research ??= new ResearchWindow(root, game.Colony);
            diplomacy ??= new DiplomacyWindow(root, game);
        }

        public void ToggleDiplomacy()
        {
            if (diplomacy == null) return;
            bool opening = !diplomacy.IsOpen;
            diplomacy.Toggle();
            if (opening) research?.Show(false);
        }

        public bool DiplomacyOpen => diplomacy != null && diplomacy.IsOpen;

        public void CloseDiplomacy() => diplomacy?.Show(false);

        public void ToggleResearch()
        {
            if (research == null) return;
            bool opening = !research.IsOpen;
            research.Toggle();
            if (opening) diplomacy?.Show(false);
            // The help sits under the tree window and would shine through; it can be called back with F1
            if (opening) Ui.Show(help, false);
        }

        public bool ResearchOpen => research != null && research.IsOpen;

        public void CloseResearch() => research?.Show(false);

        public void HideHelp() => Ui.Show(help, false);

        public VisualElement Root => root;

        public void ToggleHelp() => Ui.Show(help, help.resolvedStyle.display == DisplayStyle.None);

        public void ShowMenu(bool visible)
        {
            if (visible) Chat.Close();
            if (surrender != null) Ui.Show(surrender, game.CanSurrender);
            Ui.Show(menu, visible);
            menuPanel.Clear();
            Ui.Show(menuPanel, false);
            Ui.Show(menuButtons, true);
        }

        /// <summary>The list of save games over the setup screen.</summary>
        public void ShowSavesFromSetup()
        {
            Ui.Show(menu, true);
            ShowSaves(menuPanel, () => ShowMenu(false));
            menu.BringToFront();
        }

        public bool IsPointerOverUi(Vector2 screenPosition) => PickedAt(screenPosition) != null;

        /// <summary>The element of the display under a screen point, or null over the map.</summary>
        public VisualElement PickedAt(Vector2 screenPosition) => root.panel?.Pick(ToPanel(screenPosition));

        /// <summary>Screen pixels (origin bottom left) to UI coordinates (origin top left).</summary>
        Vector2 ToPanel(Vector2 screenPosition) =>
            RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screenPosition.x, Screen.height - screenPosition.y));

        public bool Has(string elementName) => root.Q(elementName) != null;

        public Vector2 ScreenCenterOf(string elementName) => ScreenCenterOf(root.Q(elementName));

        public Vector2 ScreenCenterOf(VisualElement element)
        {
            Rect bounds = element.worldBound;
            float scale = Screen.width / root.worldBound.width;
            return new Vector2(bounds.center.x * scale, Screen.height - bounds.center.y * scale);
        }

        public void TickKeys(Keyboard keyboard) => commands.TickKeys(keyboard);

        Label lanNotice;

        /// <summary>LAN: waiting for the other player, a lost connection, or a pause by the other side.</summary>
        void ShowLanNotice()
        {
            string notice = LanMatch.Current != null ? LanMatch.Current.Notice : null;
            if (notice == null && lanNotice == null) return;
            if (lanNotice == null)
            {
                lanNotice = Ui.AddLabel(root, "", "lan-notice");
                lanNotice.name = "lan-notice";
                lanNotice.pickingMode = PickingMode.Ignore;
            }
            lanNotice.text = notice ?? "";
            Ui.Show(lanNotice, notice != null);
        }

        public void Tick()
        {
            Title?.Tick();
            Setup?.Tick();
            ShowLanNotice();
            bar.Tick();
            // Nothing of the match distracts while it is being set up
            bool settingUp = Setup != null && Setup.Open;
            alerts.Hide(settingUp);
            bar.Hide(settingUp);
            minimap.Hide(settingUp);
            alerts.Tick();
            Chat.Tick();
            minimap.Tick();
            commands.Tick();
            objectives.Tick();
            research?.Tick();
            diplomacy?.Tick();
            end.Tick();
            ShowDragBox(game.Selection.DragBox);
        }

        void ShowDragBox(Rect? box)
        {
            Ui.Show(dragBox, box.HasValue);
            if (!box.HasValue) return;
            Vector2 topLeft = ToPanel(new Vector2(box.Value.xMin, box.Value.yMax));
            Vector2 bottomRight = ToPanel(new Vector2(box.Value.xMax, box.Value.yMin));
            dragBox.style.left = topLeft.x;
            dragBox.style.top = topLeft.y;
            dragBox.style.width = bottomRight.x - topLeft.x;
            dragBox.style.height = bottomRight.y - topLeft.y;
        }
    }
}
