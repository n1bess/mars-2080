using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace MarsGame
{
    /// <summary>Sets up the game at start and ticks input and display in a fixed order.</summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        const int MaxMapAttempts = 12;

        static readonly Cost StartStock = new Cost(150, 350, 40);
        static readonly Cost EnemyStock = new Cost(3000, 1000, 200);

        static int? requestedSeed;

        /// <summary>
        /// Set before the scene loads for a match that should begin at once (Start Match with new settings, 1.1):
        /// the settings screen does not open again, the match starts as soon as the world stands.
        /// </summary>
        static bool beginOnLoad;

        /// <summary>The loading screen shows while the next scene builds its map, and a moment after.</summary>
        static bool loadingScreen;

        /// <summary>The settings this world was built for; the settings screen changes them without building anew.</summary>
        string builtFor;

        /// <summary>What the map and the colonies depend on: the open seats, the map size and the resources.</summary>
        static string WorldKey() =>
            $"{string.Join(",", MatchSettings.ActiveSeats())}|{MatchSettings.LargeMap}|{MatchSettings.PlentyResources}";

        /// <summary>Whether the world on screen was built for the settings as they are now.</summary>
        public bool WorldFitsSettings => builtFor == WorldKey();

        [SerializeField] GameAssets assets;
        [SerializeField] RtsCamera rtsCamera;

        Effects effects;

        public MapData Map { get; private set; }
        public UnitManager Units { get; private set; }
        public BuildingManager Buildings { get; private set; }
        public Colony Colony { get; private set; }

        /// <summary>The first opponent, played by the AI (or the dormant outpost in the older tests, or the LAN guest).</summary>
        public Colony Enemy { get; private set; }

        /// <summary>Every colony in the match, in the order of the start positions; the player's first (stage 9).</summary>
        public IReadOnlyList<Colony> Colonies => colonies;
        readonly List<Colony> colonies = new List<Colony>();
        public Match Match { get; private set; }

        /// <summary>The first AI opponent; Ais holds all of them.</summary>
        public AiPlayer Ai => ais.Count > 0 ? ais[0] : null;
        public IReadOnlyList<AiPlayer> Ais => ais;
        readonly List<AiPlayer> ais = new List<AiPlayer>();
        public Battle Battle { get; private set; }
        public Building CommandCenter { get; private set; }
        public SelectionController Selection { get; private set; }
        public CommandController Commands { get; private set; }
        public BuildPlacer Placer { get; private set; }
        public MoveMarkers Markers { get; private set; }

        /// <summary>Map pings of the LAN allies (stage 11).</summary>
        public MapPings Pings { get; private set; }
        public RtsCamera Camera => rtsCamera;
        public Hud Hud { get; private set; }
        public GameAssets Assets => assets;
        public bool Paused { get; private set; }

#if UNITY_EDITOR
        public void Configure(GameAssets gameAssets, RtsCamera gameCamera)
        {
            assets = gameAssets;
            rtsCamera = gameCamera;
        }
#endif

        /// <summary>Sets the next map; without a value chance decides.</summary>
        public static void RequestMap(int seed) => requestedSeed = seed;

        void Awake()
        {
            Time.timeScale = 1f;
            int seed = requestedSeed ?? Random.Range(1, 100000);
            requestedSeed = null;
            bool loading = SaveGame.Pending != null;
            if (loading) SaveGame.ApplySettings();
            // Three or four players always play the large map with the starts in the corners, five to eight the huge one
            MapData.SetPlayers(MatchSettings.PlayerCount);
            MapData.SetSize((MatchSettings.LargeMap || MatchSettings.FourCorners) && !MatchSettings.Practice, MatchSettings.Huge && !MatchSettings.Practice);
            MapData.SetResources(MatchSettings.PlentyResources && !MatchSettings.Practice);

            NetIds.Reset();
            Orders.Bind(this);
            CreateWorld(seed);
            builtFor = WorldKey();
            // The opening world is the same on both LAN computers, numbers included
            NetSession.Applying = true;
            try { FoundColony(); }
            finally { NetSession.Applying = false; }
            if (NetSession.IsGuest) TakeGuestSide();

            var markers = new GameObject("Target markers").AddComponent<MoveMarkers>();
            markers.Initialize(assets.MarkerMaterial);
            Markers = markers;
            Pings = new GameObject("Map pings").AddComponent<MapPings>();
            Pings.Initialize(assets.MarkerMaterial, Map);

            Vector3 start = Map.Starts[NetSession.LocalTeam];
            Quaternion facing = Scenery.FacingCenter(start);
            rtsCamera.Initialize(Map, start + facing * new Vector3(0f, 0f, 9f), facing.eulerAngles.y);

            GameOptions.Apply();
            Sound.Create(rtsCamera);
            Selection = new SelectionController(Units, Buildings, rtsCamera);
            Commands = new CommandController(Map, rtsCamera, Selection, Buildings, markers);
            Placer = new BuildPlacer(Map, rtsCamera, Selection, Buildings, Colony, assets, facing.eulerAngles.y) { Markers = markers };
            new GameObject("Dust").AddComponent<DustEffects>().Initialize(Units, rtsCamera, assets.DustMaterial);
            new GameObject("Day and night").AddComponent<DayNight>();
            new GameObject("Storm effects").AddComponent<StormEffects>().Initialize(this);
            new GameObject("Storm view").AddComponent<StormView>().Initialize(this, rtsCamera);
            new GameObject("Fog of war").AddComponent<FogOfWarView>().Initialize(this);

            Hud = new GameObject("Display").AddComponent<Hud>();
            Hud.Initialize(this, assets.PanelSettings);

            Match.Ended += OnMatchEnded;
            if (loading)
            {
                BeginMatch();
                SaveGame.Finish(this);
                Colony.Say("Game loaded", AlertKind.Info, null, 1f);
            }
            else if (NetSession.IsGuest && LanLobby.StartPending)
            {
                // The host has started: the guest plays at once and reports the map loaded
                LanLobby.StartPending = false;
                TitleScreen.Seen = true;
                BeginMatch();
                NetSession.Current.Send(NetMessage.Ready, null);
            }
            else if (beginOnLoad)
            {
                // Start Match with new settings: the world was built for them, the match begins at once
                beginOnLoad = false;
                TitleScreen.Seen = true;
                StartChosenMatch();
            }
            else if (MatchSettings.SkipSetup || MatchSettings.Practice)
            {
                BeginMatch();
                if (MatchSettings.Practice)
                {
                    Hud.HideHelp();
                    new GameObject("Practice").AddComponent<Practice>().Initialize(this, Hud.Root);
                }
            }
            else
            {
                Time.timeScale = 0f;
                if (TitleScreen.Seen) Hud.ShowSetup();
                else Hud.ShowTitle();
            }
            // The last frame of the scene before still shows the loading screen; this one takes over, on top of
            // everything, and fades out
            if (loadingScreen) Hud.ShowLoading(true);
            loadingScreen = false;
        }

        /// <summary>
        /// The player's faction. With two players the opponent always plays the other one; with more each seat
        /// plays its chosen faction, or a random one.
        /// </summary>
        void AssignFactions(Faction faction)
        {
            Colony.Faction = faction;
            Faction other = faction == Faction.Tharsis ? Faction.SolarUnion : Faction.Tharsis;
            for (int i = 1; i < colonies.Count; i++)
            {
                Faction? chosen = colonies.Count > 2 ? MatchSettings.Seats[colonies[i].Seat].Faction : null;
                colonies[i].Faction = chosen ?? (colonies.Count > 2 ? FactionByChance(colonies[i]) : other);
            }
        }

        /// <summary>Random, but the same on every computer for the same map.</summary>
        Faction FactionByChance(Colony colony) => (Faction)new System.Random(Map.Seed * 7 + colony.Seat).Next(2);

        /// <summary>Changes the factions after the opening buildings stand, and repaints everything.</summary>
        public void SetPlayerFaction(Faction faction)
        {
            // Solar Union buildings are sturdier: the opening buildings keep their share of health, not the number
            // (play test 18.12.2026: the Command Center started at 1500 of 1725)
            var shares = new Dictionary<Building, float>();
            foreach (Colony colony in colonies)
            {
                foreach (Building building in colony.Buildings) shares[building] = building.Health / building.MaxHealth;
            }
            AssignFactions(faction);
            foreach (Colony colony in colonies)
            {
                assets.RefreshLook(colony);
                foreach (Building building in colony.Buildings)
                {
                    building.GetComponentInChildren<BuildingView>()?.RefreshFaction();
                    if (shares.TryGetValue(building, out float share)) building.SetHealthShare(share);
                }
            }
        }

        /// <summary>
        /// Start Match on the settings screen (1.1). Changing the settings builds nothing; only here, and only when the
        /// world no longer fits them, the map is built anew behind the loading screen and the match begins right after.
        /// </summary>
        public void StartFromSetup()
        {
            if (WorldFitsSettings)
            {
                StartChosenMatch();
                return;
            }
            beginOnLoad = true;
            RequestMap(Map.Seed);
            LoadAgain();
        }

        /// <summary>The factions as chosen, Random settled now, then the clock starts.</summary>
        void StartChosenMatch()
        {
            // Each seat's own faction is applied here too, now that the settings screen no longer rebuilds the world
            if (!NetSession.IsGuest) SetPlayerFaction(MatchSettings.PlayerFaction ?? (Faction)Random.Range(0, 2));
            BeginMatch();
        }

        /// <summary>Starts the clock and wakes the opponent; called by the settings screen.</summary>
        public void BeginMatch()
        {
            Time.timeScale = GameOptions.TimeScale;
            if (!NetSession.IsGuest && Colony.Faction != (MatchSettings.PlayerFaction ?? Colony.Faction)) SetPlayerFaction(MatchSettings.PlayerFaction.Value);
            Hud.OpenResearchBook();
            // Seats with the same team number start allied
            Diplomacy.Reset(colonies);
            if (!MatchSettings.Practice && !MatchSettings.DormantOpponent && SaveGame.Pending == null)
            {
                foreach (Colony a in colonies)
                {
                    foreach (Colony b in colonies)
                    {
                        if (MatchSettings.Seats[a.Seat].Team == MatchSettings.Seats[b.Seat].Team) Diplomacy.SetTeam(a, b);
                    }
                }
            }
            SaveGame.RestoreAlliances(this);
            // In a LAN match people play the seats for players; the AIs all run on the host
            if (!MatchSettings.DormantOpponent && !MatchSettings.Practice && !NetSession.IsGuest)
            {
                for (int i = 1; i < colonies.Count; i++)
                {
                    if (colonies[i].Defeated) continue;
                    Seat seat = MatchSettings.Seats[colonies[i].Seat];
                    if (NetSession.IsHost && seat.Kind == SeatKind.Human) continue;
                    Personality personality = seat.Personality ?? (Personality)Random.Range(0, 3);
                    StartAi(colonies[i], AiProfile.Create(personality, seat.Difficulty));
                }
            }
            Weather.Plan(Map.Seed);
            Match.Begin();
            if (NetSession.Online)
            {
                LanMatch lan = LanMatch.Attach(this);
                if (NetSession.IsHost) lan.HostBegins();
            }
        }

        /// <summary>LAN guest: the world is built as the host sees it; then this computer takes over the second colony.</summary>
        void TakeGuestSide()
        {
            int team = Mathf.Clamp(NetSession.LocalTeam, 0, colonies.Count - 1);
            Colony = colonies[team];
            Enemy = team == 0 ? colonies[1] : colonies[0];
            Units.SetLocal(Colony);
            Buildings.SetLocal(Colony);
            Battle.SetLocal(Colony);
            foreach (Building building in Colony.Buildings)
            {
                if (building.Type.Kind == BuildingKind.CommandCenter) CommandCenter = building;
            }
        }

        /// <summary>A LAN player has gone for good: the AI (Normal) plays their colony from here on.</summary>
        public void HandOverToAi(Colony colony = null)
        {
            colony ??= Enemy;
            if (ais.Exists(ai => ai.Colony == colony)) return;
            Personality personality = (Personality)Random.Range(0, 3);
            StartAi(colony, AiProfile.Create(personality, Difficulty.Normal));
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
        public void StartAiForTest(Colony colony, AiProfile profile) => StartAi(colony, profile);
#endif

        void StartAi(Colony colony, AiProfile profile)
        {
            var ai = new GameObject($"AI {colony.Name}").AddComponent<AiPlayer>();
            ai.Initialize(this, Match, colony, profile);
            ais.Add(ai);
        }

        /// <summary>A colony is out of the match: its AI stops.</summary>
        public void StopAi(Colony colony)
        {
            AiPlayer ai = ais.Find(player => player.Colony == colony);
            if (ai == null) return;
            ais.Remove(ai);
            Destroy(ai.gameObject);
        }

        /// <summary>LAN guest: the host is gone; the match ends without a winner.</summary>
        public void LeaveLan(string reason)
        {
            NetSession.Applying = true;
            try { Match.End(null, reason, CommandCenter != null ? CommandCenter.Position : Map.Starts[NetSession.LocalTeam]); }
            finally { NetSession.Applying = false; }
        }

        /// <summary>Ends a LAN session before something else begins.</summary>
        static void LeaveNet()
        {
            LanLobby.Reset();
            NetSession.StopSearch();
            NetSession.Close();
        }

        /// <summary>Back to the start page from the settings screen; a LAN game is closed first.</summary>
        public void BackToTitle()
        {
            LeaveNet();
            TitleScreen.Seen = false;
            RequestMap(Map.Seed);
            LoadAgain();
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
        public void LoadAgainForTest() => LoadAgain();
#endif

        /// <summary>The same scene again with what MatchSettings now say (LAN start), behind the loading screen.</summary>
        public void Reload() => LoadAgain();

        void OnMatchEnded()
        {
            Selection.Cancel();
            Placer.Cancel();
            Commands.CancelAim();
            rtsCamera.FlyTo(Match.Decisive, 30f);
            Hud.ShowEnd();
        }

        /// <summary>Discards maps on which the start positions cannot reach each other.</summary>
        void CreateWorld(int seed)
        {
            for (int attempt = 0; attempt < MaxMapAttempts; attempt++)
            {
                MapData map = MapGenerator.Generate(seed + attempt);
                GameObject world = BuildWorld(map);

                Vector3 ownExit = map.Starts[0] + Scenery.FacingCenter(map.Starts[0]) * Vector3.forward * 16f;
                bool connected = true;
                for (int i = 1; i < map.Starts.Count; i++)
                {
                    Vector3 otherExit = map.Starts[i] + Scenery.FacingCenter(map.Starts[i]) * Vector3.forward * 16f;
                    connected &= NavigationMap.AreConnected(ownExit, otherExit);
                }
                if (connected || attempt == MaxMapAttempts - 1)
                {
                    // Deposits and steam vents nobody can walk to move to the nearest reachable place; the ground is laid again for them
                    if (DepositReach.Repair(map, ownExit) + DepositReach.RepairVents(map, ownExit) > 0)
                    {
                        DestroyImmediate(world);
                        BuildWorld(map);
                    }
                    Debug.Log($"[Mars] Map {map.Seed} ready after {attempt + 1} attempt(s)");
                    return;
                }
                DestroyImmediate(world);
            }
        }

        GameObject BuildWorld(MapData map)
        {
            var world = new GameObject("World");
            effects = new GameObject("Effects").AddComponent<Effects>();
            effects.transform.SetParent(world.transform, false);
            effects.Initialize(map, assets);
            var navigation = world.AddComponent<NavigationMap>();
            List<Mesh> terrain = TerrainView.Build(map, assets.TerrainMaterial, world.transform);
            navigation.AddTerrain(terrain);
            Scenery.Build(map, assets, navigation, world.transform);
            navigation.Build();
            Map = map;
            return world;
        }

        void FoundColony()
        {
            Units = new GameObject("Units").AddComponent<UnitManager>();
            Buildings = new GameObject("Buildings").AddComponent<BuildingManager>();
            bool dormant = MatchSettings.DormantOpponent;
            int[] seats = MatchSettings.ActiveSeats();
            for (int i = 0; i < seats.Length; i++)
            {
                var colony = new GameObject(i == 0 ? "Colony" : $"Colony {MatchSettings.SeatName(seats[i])}").AddComponent<Colony>();
                colony.Initialize(Units, dormant && i == 1 ? EnemyStock : StartStock, i, MatchSettings.SeatColors[seats[i]], seats[i]);
                colonies.Add(colony);
            }
            Colony = colonies[0];
            Enemy = colonies[1];
            Enemy.SelfSufficient = dormant;
            AssignFactions(MatchSettings.PlayerFaction ?? (Faction)Random.Range(0, 2));
            Battle = new GameObject("Battle").AddComponent<Battle>();
            Battle.Initialize(Units, effects, Colony);
            foreach (Colony colony in colonies) Battle.Add(colony);
            Units.Initialize(Map, assets, effects, Colony, Buildings, Battle);
            Buildings.Initialize(Map, assets, effects, Colony, Units);
            for (int i = 1; i < colonies.Count; i++) Buildings.AddOwner(colonies[i]);
            Diplomacy.Reset(colonies);

            if (SaveGame.Pending != null)
            {
                CommandCenter = SaveGame.Spawn(this);
                Match = new GameObject("Match").AddComponent<Match>();
                Match.Initialize(this);
                return;
            }
            Vector3 start = Map.Starts[0];
            Quaternion facing = Scenery.FacingCenter(start);
            float yaw = facing.eulerAngles.y;
            CommandCenter = Buildings.Create(BuildingType.CommandCenter, start, yaw, true);
            Buildings.Create(BuildingType.SolarArray, start + facing * new Vector3(-4.5f, 0f, -13f), yaw, true);
            Buildings.Create(BuildingType.SolarArray, start + facing * new Vector3(4.5f, 0f, -13f), yaw, true);

            SpawnRow(UnitKind.Colonist, 5, 13f, 1.9f, Colony);
            SpawnRow(UnitKind.Rover, 1, 25f, 0f, Colony);
            if (MatchSettings.Practice) { }
            else if (MatchSettings.DormantOpponent) FoundOutpost();
            else for (int i = 1; i < colonies.Count; i++) FoundRival(colonies[i]);

            Match = new GameObject("Match").AddComponent<Match>();
            Match.Initialize(this);
        }

        /// <summary>The AI starts exactly like the player: Command Center, two solar arrays, five colonists and a scout.</summary>
        void FoundRival(Colony rival)
        {
            Vector3 start = Map.Starts[rival.Team];
            Quaternion facing = Scenery.FacingCenter(start);
            float yaw = facing.eulerAngles.y;
            Buildings.Create(BuildingType.CommandCenter, start, yaw, true, rival);
            Buildings.Create(BuildingType.SolarArray, start + facing * new Vector3(-4.5f, 0f, -13f), yaw, true, rival);
            Buildings.Create(BuildingType.SolarArray, start + facing * new Vector3(4.5f, 0f, -13f), yaw, true, rival);
            SpawnRow(UnitKind.Colonist, 5, 13f, 1.9f, rival);
            SpawnRow(UnitKind.Rover, 1, 25f, 0f, rival);
        }

        /// <summary>
        /// Dormant enemy outpost at the other start position: barracks and supply behind a wall with a gate,
        /// two gun turrets, a guard that defends itself but does not attack.
        /// </summary>
        void FoundOutpost()
        {
            Vector3 home = Map.Starts[1];
            Quaternion facing = Scenery.FacingCenter(home);
            float yaw = facing.eulerAngles.y;
            void Place(BuildingType type, float x, float z, float turn = 0f) =>
                Buildings.Create(type, home + facing * new Vector3(x, 0f, z), yaw + turn, true, Enemy);

            Place(BuildingType.PowerPylon, 0f, 0f);
            Place(BuildingType.Barracks, -9f, 4f);
            Place(BuildingType.Depot, 9.5f, 5f);
            Place(BuildingType.Habitat, 10f, -6.5f, 180f);
            Place(BuildingType.Electrolyzer, -9.5f, -7.5f, 180f);
            Place(BuildingType.BatteryBank, 0f, -6f, 180f);
            for (int i = 0; i < 3; i++) Place(BuildingType.SolarArray, -7f + i * 7f, -15f, 180f);
            Place(BuildingType.GunTurret, -6.5f, 13.5f);
            Place(BuildingType.GunTurret, 6.5f, 13.5f);
            Place(BuildingType.Gate, 0f, 18f);
            for (int i = 0; i < 4; i++)
            {
                float x = 5f + i * 3f;
                Place(BuildingType.Wall, x, 18f);
                Place(BuildingType.Wall, -x, 18f);
            }

            // Guard: riflemen in front, rockets behind, rovers on the flanks
            Guard(UnitKind.Rifleman, 6, 10f, 2.2f);
            Guard(UnitKind.RocketTrooper, 3, 7.5f, 2.6f);
            foreach (float x in new[] { -12.5f, 12.5f })
            {
                Unit rover = Units.Spawn(UnitKind.CombatRover, home + facing * new Vector3(x, 0f, 12f), yaw, Enemy);
                rover.Fighter.Stance = Stance.Defensive;
            }

            void Guard(UnitKind kind, int count, float z, float spacing)
            {
                for (int i = 0; i < count; i++)
                {
                    var offset = new Vector3((i - (count - 1) * 0.5f) * spacing, 0f, z);
                    Unit unit = Units.Spawn(kind, home + facing * offset, yaw, Enemy);
                    unit.Fighter.Stance = Stance.Defensive;
                }
            }
        }

        void SpawnRow(UnitKind kind, int count, float distance, float spacing, Colony owner)
        {
            Vector3 start = Map.Starts[owner.Team];
            Quaternion facing = Scenery.FacingCenter(start);
            for (int i = 0; i < count; i++)
            {
                var offset = new Vector3((i - (count - 1) * 0.5f) * spacing, 0f, distance);
                Units.Spawn(kind, start + facing * offset, facing.eulerAngles.y, owner);
            }
        }

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            bool playing = Match.State == MatchState.Running;
            // LAN chat first: while its line is open, the keys are letters, not commands
            LanMatch lan = LanMatch.Current;
            Hud.Chat.TickKeys(keyboard, playing && !Paused && lan != null && lan.CanTalk);
            if (ChatPanel.Typing) keyboard = null;
            if (!playing)
            {
                if (Match.State == MatchState.Ended && keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Hud.SkipEndFlight();
                rtsCamera.Tick(true);
                Hud.Tick();
                return;
            }
            AutoSave();
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                if (Placer.IsActive) Placer.Cancel();
                else if (Commands.Aiming) Commands.CancelAim();
                else if (Hud.ResearchOpen) Hud.CloseResearch();
                else if (Hud.DiplomacyOpen) Hud.CloseDiplomacy();
                else SetPaused(!Paused);
            }
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame) Hud.ToggleHelp();
            if (keyboard != null && keyboard.f2Key.wasPressedThisFrame && !Paused) Hud.ToggleResearch();
            if (keyboard != null && keyboard.f3Key.wasPressedThisFrame && !Paused) Hud.ToggleDiplomacy();

            if (!Paused)
            {
                bool overUi = Mouse.current != null && Hud.IsPointerOverUi(Mouse.current.position.ReadValue());
                // While placing, the mouse wheel turns the building instead of zooming
                rtsCamera.ZoomLocked = Placer.IsActive;
                rtsCamera.Tick(overUi);
                // While placing a building, mouse clicks belong to the blueprint alone
                bool placing = Placer.IsActive;
                bool marked = !placing && !Commands.Aiming && TryMark(overUi);
                Placer.Tick(overUi);
                if (Commands.Aiming) Commands.TickAim(overUi);
                else if (!placing && !marked)
                {
                    Selection.Tick(overUi);
                    Commands.Tick(overUi);
                }
                Hud.TickKeys(keyboard);
            }
            Hud.Tick();
        }

        /// <summary>LAN: Alt+click on the ground marks the place for the allies (stage 11). Offline it selects as ever.</summary>
        bool TryMark(bool overUi)
        {
            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;
            if (overUi || mouse == null || keyboard == null || !keyboard.altKey.isPressed || !mouse.leftButton.wasPressedThisFrame) return false;
            LanMatch lan = LanMatch.Current;
            if (lan == null || !lan.CanMark) return false;
            if (Map.Raycast(rtsCamera.View.ScreenPointToRay(mouse.position.ReadValue()), out Vector3 point)) lan.Mark(point);
            return true;
        }

        /// <summary>The player on this computer gives up (stage 11); on a LAN guest the host decides.</summary>
        public void Surrender()
        {
            if (Paused) SetPaused(false);
            Orders.Issue(new Order { Kind = OrderKind.Surrender });
        }

        public bool CanSurrender => !MatchSettings.Practice && Match.State == MatchState.Running && !Colony.Defeated && Colonies.Count >= 2;

        public void SetPaused(bool paused) => SetPaused(paused, true);

        /// <summary>Pauses for both players in a LAN match; tell is false when the other side asked.</summary>
        public void SetPaused(bool paused, bool tell)
        {
            if (tell) LanMatch.Current?.SendPause(paused);
            Paused = paused;
            Time.timeScale = paused ? 0f : GameOptions.TimeScale;
            if (paused)
            {
                Selection.Cancel();
                Placer.Cancel();
                Commands.CancelAim();
            }
            Hud.ShowMenu(paused);
        }

        public void StartNewMap()
        {
            LeaveNet();
            MatchSettings.Practice = false;
            SkyTint.Restore();
            LoadAgain();
        }

        /// <summary>The other map size (setup screen); the map is built when the match starts.</summary>
        public void ResizeMap(bool large)
        {
            if (MatchSettings.LargeMap == large || (!large && MatchSettings.FourCorners)) return;
            MatchSettings.LargeMap = large;
            LanLobby.SettingsChanged();
            Hud.Setup?.Refresh();
        }

        /// <summary>A seat taken by a LAN player or the AI (setup screen); the colonies are founded when the match starts.</summary>
        public void ChangeSeat(int seat, SeatKind kind)
        {
            if (seat <= 0 || seat >= MatchSettings.MaxSeats || MatchSettings.Seats[seat].Kind == kind) return;
            MatchSettings.Seats[seat].Kind = kind;
            // A LAN player whose seat goes to the AI or closes has to leave
            LanLobby.SeatsChanged();
            Hud.Setup?.Refresh();
        }

        /// <summary>
        /// The number of players on the settings screen (1.1): the first seats are open, the rest closed. Seats that
        /// open come as AIs; the map is built only when the match starts.
        /// </summary>
        public void SetPlayerCount(int count)
        {
            count = Mathf.Clamp(count, 2, MatchSettings.MaxSeats);
            bool changed = false;
            for (int seat = 1; seat < MatchSettings.MaxSeats; seat++)
            {
                Seat data = MatchSettings.Seats[seat];
                SeatKind kind = seat >= count ? SeatKind.Closed : data.Kind == SeatKind.Closed ? SeatKind.Ai : data.Kind;
                changed |= kind != data.Kind;
                data.Kind = kind;
            }
            if (!changed) return;
            LanLobby.SeatsChanged();
            Hud.Setup?.Refresh();
        }

        /// <summary>Normal or plenty of resources (setup screen); the map is built when the match starts.</summary>
        public void ChangeResources(bool plenty)
        {
            if (MatchSettings.PlentyResources == plenty) return;
            MatchSettings.PlentyResources = plenty;
            LanLobby.SettingsChanged();
            Hud.Setup?.Refresh();
        }

        /// <summary>The practice map with the guided steps.</summary>
        public void StartPractice()
        {
            LeaveNet();
            MatchSettings.Practice = true;
            RequestMap(Practice.Seed);
            SkyTint.Restore();
            LoadAgain();
        }

        /// <summary>Loads a save game: the scene starts again and puts it back.</summary>
        public void LoadGame(string file)
        {
            LeaveNet();
            MatchSettings.Practice = false;
            if (!SaveGame.Load(file))
            {
                Colony.Say("This save game cannot be read", AlertKind.Warning, null, 1f);
                return;
            }
            SkyTint.Restore();
            LoadAgain();
        }

        /// <summary>Saves under a new name; returns false in the practice map.</summary>
        public bool SaveNow()
        {
            if (MatchSettings.Practice || Match.State != MatchState.Running) return false;
            if (NetSession.Online)
            {
                Colony.Notify("LAN matches cannot be saved", AlertKind.Info, null, 0.5f);
                return false;
            }
            try
            {
                SaveGame.Save(this, false);
                Colony.Say("Game saved", AlertKind.Info, null, 0.5f);
                return true;
            }
            catch (System.Exception problem)
            {
                Debug.LogWarning($"[Mars] Save failed: {problem.Message}");
                Colony.Say("Saving failed", AlertKind.Warning, null, 0.5f);
                return false;
            }
        }

        float nextAutoSave = -1f;

        void AutoSave()
        {
            if (MatchSettings.Practice || MatchSettings.SkipSetup || NetSession.Online) return;
            if (nextAutoSave < 0f) nextAutoSave = Match.Clock + SaveGame.AutoSeconds;
            if (Match.Clock < nextAutoSave) return;
            nextAutoSave = Match.Clock + SaveGame.AutoSeconds;
            try
            {
                SaveGame.Save(this, true);
                Colony.Say("Autosave", AlertKind.Info, null, 1f);
            }
            catch (System.Exception problem)
            {
                Debug.LogWarning($"[Mars] Autosave failed: {problem.Message}");
            }
        }

        /// <summary>
        /// The scene again, behind the loading screen (1.1): it is drawn for two frames first, so it stays on screen
        /// while the next scene builds its map, and that scene fades it out.
        /// </summary>
        void LoadAgain()
        {
            if (loadingNow) return;
            loadingNow = true;
            if (Hud == null || !isActiveAndEnabled)
            {
                LoadNow();
                return;
            }
            Hud.ShowLoading(false);
            StartCoroutine(LoadAfterFrames());
        }

        bool loadingNow;

        IEnumerator LoadAfterFrames()
        {
            yield return null;
            yield return null;
            LoadNow();
        }

        void LoadNow()
        {
            loadingScreen = true;
            // Every match begins in the early morning with the plain Martian sky
            SkyTint.Restore();
            DayCycle.Restart();
            Weather.Restart();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public static void Quit()
        {
            LeaveNet();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
