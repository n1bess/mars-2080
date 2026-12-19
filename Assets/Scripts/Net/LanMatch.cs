using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Getting into a LAN match. The host opens up to seven seats for players; each guest that says hello with its
    /// nickname takes the first open one and sees who else is there. When every guest is ready and the host has
    /// pressed Start Match, a short countdown runs for all, then the match starts (stage 10). With the start the guests take over the host's settings and seats
    /// and load the same map. A guest that comes back after a drop gets its seat back by its token.
    /// Lives as long as the session, across scene loads.
    /// </summary>
    public static class LanLobby
    {
        /// <summary>Set on the guest when the host's start arrived; the next scene begins the match at once.</summary>
        public static bool StartPending;

        /// <summary>Tests: the host only listens on this computer, so the firewall does not ask.</summary>
        public static bool LoopbackOnly;

        /// <summary>The address the guest joined, for coming back after a drop.</summary>
        public static string HostAddress;

        /// <summary>What the LAN screens show. A seated guest's lobby text is made fresh, so its countdown runs.</summary>
        public static string Status
        {
            get => NetSession.IsGuest && GuestSeat >= 0 && !StartPending ? LobbyText() : status;
            private set => status = value;
        }

        static string status = "";

        /// <summary>Seconds of the start countdown (stage 10).</summary>
        public const float CountdownSeconds = 5f;

        /// <summary>Counts every change of seats and players, so the screens know when to redraw.</summary>
        public static int Version { get; private set; }

        /// <summary>Host: the match has begun; new players are turned away.</summary>
        public static bool Started { get; set; }

        /// <summary>Host: a guest came back after a drop and has its seat again.</summary>
        public static event Action<NetPeer> Rejoined;

        // Host: which guest (by token) sits on which seat
        static readonly Dictionary<int, string> tokens = new Dictionary<int, string>();

        // Guest: the seats as the host last told them
        public static int GuestSeat { get; private set; } = -1;
        public static readonly SeatKind[] LobbyKinds = new SeatKind[MatchSettings.MaxSeats];
        public static readonly bool[] LobbyFilled = new bool[MatchSettings.MaxSeats];
        public static readonly int[] LobbyTeams = new int[MatchSettings.MaxSeats];
        public static readonly int[] LobbyFactions = new int[MatchSettings.MaxSeats];
        public static readonly string[] LobbyNames = new string[MatchSettings.MaxSeats];
        public static readonly bool[] LobbyReady = new bool[MatchSettings.MaxSeats];

        /// <summary>Guest: when the host's countdown ends, in unscaled time; 0 while none runs.</summary>
        static float guestCountdownEnd;

        /// <summary>Guest: the host has this guest as ready.</summary>
        public static bool GuestReady => GuestSeat > 0 && LobbyReady[GuestSeat];

        /// <summary>Seconds left of the start countdown, on host and guest; 0 while none runs.</summary>
        public static float CountdownLeft
        {
            get
            {
                float end = NetSession.IsHost ? countdownEnd : guestCountdownEnd;
                return end > 0f ? Mathf.Max(0.01f, end - Time.unscaledTime) : 0f;
            }
        }

        /// <summary>Guest: ready to start, or not any more.</summary>
        public static void SetReady(bool ready)
        {
            if (!NetSession.IsGuest || NetSession.Current == null || GuestSeat < 0) return;
            NetSession.Current.Send(NetMessage.GetReady, writer => writer.Write(ready));
        }

        // ---- Guest ----

        public static void Join(string address)
        {
            NetSearchStop();
            HostAddress = address.Trim();
            GuestSeat = -1;
            NetSession session = NetSession.Join(HostAddress);
            if (session.Problem != null)
            {
                Status = session.Problem;
                NetSession.Close();
                return;
            }
            Status = "Connected. Waiting for a seat";
            session.Received += OnGuestMessage;
        }

        /// <summary>Guest: the faction this player wants; it counts with three or more players.</summary>
        public static void Choose(Faction? faction)
        {
            if (!NetSession.IsGuest || NetSession.Current == null) return;
            NetSession.Current.Send(NetMessage.Choose, writer => writer.Write(faction.HasValue ? (int)faction.Value : -1));
        }

        static void OnGuestMessage(NetMessage kind, BinaryReader reader, NetPeer from)
        {
            switch (kind)
            {
                case NetMessage.Lobby:
                    GuestSeat = reader.ReadInt32();
                    for (int i = 0; i < MatchSettings.MaxSeats; i++)
                    {
                        LobbyKinds[i] = (SeatKind)reader.ReadByte();
                        LobbyTeams[i] = reader.ReadInt32();
                        LobbyFactions[i] = reader.ReadInt32();
                        LobbyFilled[i] = reader.ReadBoolean();
                        LobbyNames[i] = MatchSettings.CleanNickname(reader.ReadString());
                        LobbyReady[i] = reader.ReadBoolean();
                    }
                    float countdown = Mathf.Clamp(reader.ReadSingle(), 0f, CountdownSeconds);
                    guestCountdownEnd = countdown > 0f ? Time.unscaledTime + countdown : 0f;
                    Version++;
                    break;
                case NetMessage.Refuse:
                    Status = NetSession.Clean(reader.ReadString(), 200);
                    GuestSeat = -1;
                    Version++;
                    NetSession.Close();
                    break;
                case NetMessage.Bye when LanMatch.Current == null:
                    Status = "The host has closed the game";
                    GuestSeat = -1;
                    Version++;
                    NetSession.Close();
                    break;
                // A second start while the map already loads changes nothing
                case NetMessage.Start when !StartPending:
                    ReadStart(reader);
                    break;
            }
        }

        /// <summary>Guest: three or more seats are taken, so the guest picks a faction.</summary>
        public static bool GuestPicksFaction
        {
            get
            {
                int players = 0;
                foreach (SeatKind kind in LobbyKinds) players += kind != SeatKind.Closed ? 1 : 0;
                return GuestSeat > 0 && players > 2;
            }
        }

        /// <summary>Guest: "You are Anna (Red)", who sits where and who is ready.</summary>
        static string LobbyText()
        {
            if (GuestSeat < 0) return "Connected. Waiting for a seat";
            var seats = new List<string>();
            for (int i = 0; i < MatchSettings.MaxSeats; i++)
            {
                string colour = MatchSettings.SeatName(i);
                string name = string.IsNullOrEmpty(LobbyNames[i]) ? colour : $"{LobbyNames[i]} ({colour})";
                switch (LobbyKinds[i])
                {
                    case SeatKind.Closed: continue;
                    case SeatKind.Ai: seats.Add($"AI {colour}"); break;
                    default:
                        string state = !LobbyFilled[i] ? "open" : LobbyReady[i] ? "ready ✓" : i == 0 ? "host" : "not ready";
                        seats.Add($"{name}: {(i == GuestSeat ? "you, " : "")}{state}");
                        break;
                }
            }
            string team = $"team {LobbyTeams[GuestSeat]}";
            float left = CountdownLeft;
            string what = left > 0f ? $"The match starts in {Mathf.CeilToInt(left)}"
                : GuestReady ? "You are ready. Waiting for the others and the host"
                : "Press Ready when you are";
            string faction = GuestPicksFaction ? "Pick your faction below" : "With two players you play the other faction";
            return $"You are {MatchSettings.SeatName(GuestSeat)}, {team}. {what}\n{string.Join("  ·  ", seats)}\n{faction}";
        }

        static void ReadStart(BinaryReader reader)
        {
            int seed = reader.ReadInt32();
            MatchSettings.LargeMap = reader.ReadBoolean();
            MatchSettings.PlentyResources = reader.ReadBoolean();
            for (int i = 0; i < 4; i++) MatchSettings.Set((VictoryPath)i, reader.ReadBoolean());
            MatchSettings.Sandstorms = reader.ReadBoolean();
            MatchSettings.SolarStorms = reader.ReadBoolean();
            // The guest's world is built from the host's point of view: the same seats, colonies and factions
            for (int i = 0; i < MatchSettings.MaxSeats; i++)
            {
                Seat seat = MatchSettings.Seats[i];
                seat.Kind = (SeatKind)reader.ReadByte();
                seat.Team = reader.ReadInt32();
                int faction = reader.ReadInt32();
                seat.Faction = faction >= 0 ? (Faction)faction : (Faction?)null;
                seat.Nickname = MatchSettings.CleanNickname(reader.ReadString());
            }
            GuestSeat = reader.ReadInt32();
            guestCountdownEnd = 0f;
            NetSession.SetGuestTeam(Array.IndexOf(MatchSettings.ActiveSeats(), GuestSeat));
            MatchSettings.Practice = false;
            MatchSettings.SkipSetup = false;
            TitleScreen.Seen = true;
            StartPending = true;
            Status = "Loading the map";
            GameBootstrap.RequestMap(seed);
            UnityEngine.Object.FindAnyObjectByType<GameBootstrap>()?.Reload();
        }

        // ---- Host ----

        public static void Host()
        {
            NetSearchStop();
            tokens.Clear();
            ClearReady();
            Started = false;
            MatchSettings.Seats[0].Nickname = MatchSettings.Nickname;
            // A LAN game waits for a second player on the second seat
            MatchSettings.Seats[1].Kind = SeatKind.Human;
            NetSession session = NetSession.Host(LoopbackOnly);
            Status = session.Problem ?? "Waiting for players in the LAN";
            if (session.Problem != null) return;
            session.Received += OnHostMessage;
            session.Lost += OnHostLost;
            Announce();
        }

        /// <summary>Host: the connected guest on a seat, or null.</summary>
        public static NetPeer PeerAt(int seat)
        {
            if (!NetSession.IsHost) return null;
            foreach (NetPeer peer in NetSession.Current.Peers)
            {
                if (peer.Seat == seat && peer.Connected) return peer;
            }
            return null;
        }

        /// <summary>Host: seats waiting for a LAN player.</summary>
        public static int HumanSeats
        {
            get
            {
                int count = 0;
                for (int i = 1; i < MatchSettings.MaxSeats; i++) count += MatchSettings.Seats[i].Kind == SeatKind.Human ? 1 : 0;
                return count;
            }
        }

        /// <summary>Host: a player has taken the seat.</summary>
        public static bool Filled(int seat) => tokens.ContainsKey(seat) && PeerAt(seat) != null;

        public static int JoinedPlayers
        {
            get
            {
                int count = 0;
                for (int i = 1; i < MatchSettings.MaxSeats; i++) count += MatchSettings.Seats[i].Kind == SeatKind.Human && Filled(i) ? 1 : 0;
                return count;
            }
        }

        /// <summary>Host: every seat for a player has one; then the match can start.</summary>
        public static bool AllSeated => HumanSeats > 0 && JoinedPlayers == HumanSeats;

        // ---- Ready and the countdown (stage 10) ----

        static readonly bool[] ready = new bool[MatchSettings.MaxSeats];
        static float countdownEnd;

        /// <summary>Host: has pressed Start Match and waits for the others, or counts down.</summary>
        public static bool HostReady { get; private set; }

        /// <summary>Host: this guest has said it is ready.</summary>
        public static bool IsReady(int seat) => seat > 0 && ready[seat] && Filled(seat);

        /// <summary>Host: every seat for a player is taken and every guest is ready.</summary>
        public static bool GuestsReady
        {
            get
            {
                if (!AllSeated) return false;
                for (int i = 1; i < MatchSettings.MaxSeats; i++)
                {
                    if (MatchSettings.Seats[i].Kind == SeatKind.Human && !IsReady(i)) return false;
                }
                return true;
            }
        }

        /// <summary>Host: the guests not yet ready, by name.</summary>
        public static List<string> NotReady()
        {
            var names = new List<string>();
            for (int i = 1; i < MatchSettings.MaxSeats; i++)
            {
                if (MatchSettings.Seats[i].Kind == SeatKind.Human && Filled(i) && !ready[i]) names.Add(MatchSettings.DisplayName(i));
            }
            return names;
        }

        /// <summary>Host: Start Match pressed, or pressed again to take it back.</summary>
        public static void SetHostReady(bool on)
        {
            HostReady = on;
            SendLobby();
        }

        /// <summary>
        /// Host, once a frame on the settings screen: runs the countdown while everyone is ready and stops it as
        /// soon as someone is not. True when it has run out and the match must start now.
        /// </summary>
        public static bool TickCountdown()
        {
            if (!NetSession.IsHost || Started) return false;
            bool everyone = HostReady && GuestsReady;
            if (everyone && countdownEnd <= 0f)
            {
                countdownEnd = Time.unscaledTime + CountdownSeconds;
                SendLobby();
            }
            else if (!everyone && countdownEnd > 0f)
            {
                countdownEnd = 0f;
                SendLobby();
            }
            if (countdownEnd <= 0f || Time.unscaledTime < countdownEnd) return false;
            countdownEnd = 0f;
            return true;
        }

        /// <summary>Host: the settings changed, so everyone must look again: all ready falls back.</summary>
        public static void SettingsChanged()
        {
            if (!NetSession.IsHost || Started) return;
            ClearReady();
            SendLobby();
        }

        static void ClearReady()
        {
            Array.Clear(ready, 0, ready.Length);
            HostReady = false;
            countdownEnd = 0f;
        }

        static void OnHostMessage(NetMessage kind, BinaryReader reader, NetPeer peer)
        {
            switch (kind)
            {
                case NetMessage.Hello:
                    Welcome(peer, reader);
                    break;
                case NetMessage.Choose when !Started && peer.Seat > 0:
                    int faction = reader.ReadInt32();
                    MatchSettings.Seats[peer.Seat].Faction = faction >= 0 ? (Faction)faction : (Faction?)null;
                    SendLobby();
                    break;
                case NetMessage.GetReady when !Started && peer.Seat > 0 && tokens.ContainsKey(peer.Seat):
                    ready[peer.Seat] = reader.ReadBoolean();
                    SendLobby();
                    break;
                case NetMessage.Bye when !Started:
                    Free(peer);
                    break;
            }
        }

        static void Welcome(NetPeer peer, BinaryReader reader)
        {
            string version = reader.ReadString();
            string token = reader.BaseStream.Position < reader.BaseStream.Length ? reader.ReadString() : Guid.NewGuid().ToString("N");
            // The nickname comes from another computer: only a short, clean name is kept (stage 10)
            string nickname = reader.BaseStream.Position < reader.BaseStream.Length ? MatchSettings.CleanNickname(reader.ReadString()) : "";
            // Only the very same build plays together: the worlds must match to the last number
            if (version != BuildInfo.Id)
            {
                Refuse(peer, $"Different builds. The host has {BuildInfo.Describe(BuildInfo.Id)}, this computer {BuildInfo.Describe(version)}");
                return;
            }
            // Coming back after a drop: the same seat again
            foreach (KeyValuePair<int, string> taken in tokens)
            {
                if (taken.Value != token) continue;
                if (LanMatch.Current != null && LanMatch.Current.TookOver(taken.Key))
                {
                    Refuse(peer, "The AI has taken over your colony");
                    return;
                }
                foreach (NetPeer old in NetSession.Current.Peers)
                {
                    if (old != peer && old.Seat == taken.Key) NetSession.Current.Drop(old);
                }
                peer.Token = token;
                peer.Seat = taken.Key;
                if (Started) Rejoined?.Invoke(peer);
                else
                {
                    ready[taken.Key] = false;
                    if (nickname.Length > 0) MatchSettings.Seats[taken.Key].Nickname = nickname;
                    SendLobby();
                }
                return;
            }
            if (Started)
            {
                Refuse(peer, "The match has already started");
                return;
            }
            int seat = -1;
            for (int i = 1; i < MatchSettings.MaxSeats && seat < 0; i++)
            {
                if (MatchSettings.Seats[i].Kind == SeatKind.Human && !tokens.ContainsKey(i)) seat = i;
            }
            if (seat < 0)
            {
                Refuse(peer, "The game is full");
                return;
            }
            tokens[seat] = token;
            peer.Token = token;
            peer.Seat = seat;
            ready[seat] = false;
            MatchSettings.Seats[seat].Nickname = nickname;
            Status = $"{MatchSettings.DisplayName(seat)} has joined";
            Debug.Log($"[Mars] LAN: a player joined as {MatchSettings.SeatName(seat)}");
            SendLobby();
        }

        static void Refuse(NetPeer peer, string reason)
        {
            NetSession.Current.SendTo(peer, NetMessage.Refuse, writer => writer.Write(reason));
            NetSession.Current.Drop(peer);
        }

        static void OnHostLost(NetPeer peer)
        {
            // In the match the host waits for the player; before it the seat is open again
            if (!Started) Free(peer);
        }

        static void Free(NetPeer peer)
        {
            if (peer.Seat > 0 && tokens.TryGetValue(peer.Seat, out string token) && token == peer.Token)
            {
                Status = $"{MatchSettings.DisplayName(peer.Seat)} has left";
                tokens.Remove(peer.Seat);
                ready[peer.Seat] = false;
                MatchSettings.Seats[peer.Seat].Nickname = "";
            }
            NetSession.Current?.Drop(peer);
            SendLobby();
        }

        /// <summary>Host: seats were changed on the settings screen. Players on a seat that is no longer theirs must go.</summary>
        public static void SeatsChanged()
        {
            if (!NetSession.IsHost) return;
            foreach (int seat in new List<int>(tokens.Keys))
            {
                if (MatchSettings.Seats[seat].Kind == SeatKind.Human) continue;
                NetPeer peer = PeerAt(seat);
                tokens.Remove(seat);
                MatchSettings.Seats[seat].Nickname = "";
                if (peer != null) Refuse(peer, "The host has given your seat to the AI or closed it");
            }
            ClearReady();
            SendLobby();
        }

        /// <summary>Host: tells every guest who sits where.</summary>
        public static void SendLobby()
        {
            Version++;
            Announce();
            NetSession session = NetSession.Current;
            if (!NetSession.IsHost || session == null) return;
            float countdown = countdownEnd > 0f ? Mathf.Max(0.01f, countdownEnd - Time.unscaledTime) : 0f;
            foreach (NetPeer peer in session.Peers)
            {
                if (peer.Seat < 0) continue;
                int seat = peer.Seat;
                session.SendTo(peer, NetMessage.Lobby, writer =>
                {
                    writer.Write(seat);
                    for (int i = 0; i < MatchSettings.MaxSeats; i++)
                    {
                        Seat data = MatchSettings.Seats[i];
                        bool taken = i == 0 || tokens.ContainsKey(i);
                        writer.Write((byte)data.Kind);
                        writer.Write(data.Team);
                        writer.Write(data.Faction.HasValue ? (int)data.Faction.Value : -1);
                        writer.Write(taken);
                        writer.Write(taken && data.Kind == SeatKind.Human ? data.Nickname ?? "" : "");
                        writer.Write(i == 0 ? HostReady : ready[i]);
                    }
                    writer.Write(countdown);
                });
            }
        }

        /// <summary>Host: the note in the network, "2 of 3 players", while seats are open.</summary>
        public static void Announce()
        {
            NetSession session = NetSession.Current;
            if (!NetSession.IsHost || session == null) return;
            int seats = 1 + HumanSeats, players = 1 + tokens.Count;
            session.AnnounceText = !Started && players < seats
                ? $"{NetSession.Announcement}|{Environment.MachineName}|{BuildInfo.Id}|{players}|{seats}"
                : null;
        }

        static void NetSearchStop() => NetSession.StopSearch();

        /// <summary>The settings and seats the host sends with the start; the guest's own seat last.</summary>
        public static void WriteStart(BinaryWriter writer, GameBootstrap game, NetPeer peer)
        {
            writer.Write(game.Map.Seed);
            writer.Write(MatchSettings.LargeMap);
            writer.Write(MatchSettings.PlentyResources);
            for (int i = 0; i < 4; i++) writer.Write(MatchSettings.IsOn((VictoryPath)i));
            writer.Write(MatchSettings.Sandstorms);
            writer.Write(MatchSettings.SolarStorms);
            for (int i = 0; i < MatchSettings.MaxSeats; i++)
            {
                Seat seat = MatchSettings.Seats[i];
                writer.Write((byte)seat.Kind);
                writer.Write(seat.Team);
                // The factions as they were settled, so every computer builds the same colonies
                Colony colony = null;
                foreach (Colony candidate in game.Colonies) if (candidate.Seat == i) colony = candidate;
                writer.Write(colony != null ? (int)colony.Faction : -1);
                writer.Write(seat.Kind == SeatKind.Human ? seat.Nickname ?? "" : "");
            }
            writer.Write(peer.Seat);
        }

        /// <summary>The session is over: seats for players become AI seats again.</summary>
        public static void Reset()
        {
            tokens.Clear();
            ClearReady();
            Started = false;
            StartPending = false;
            GuestSeat = -1;
            guestCountdownEnd = 0f;
            for (int i = 0; i < MatchSettings.MaxSeats; i++)
            {
                MatchSettings.Seats[i].Nickname = "";
                if (i > 0 && MatchSettings.Seats[i].Kind == SeatKind.Human) MatchSettings.Seats[i].Kind = SeatKind.Ai;
            }
        }
    }

    /// <summary>
    /// A running LAN match on every computer. The host sends the state of the world five times a second to each guest
    /// and runs the guests' orders; a guest follows that state, shows the host's notes and asks the host for everything
    /// it does. A lost connection pauses the match for a minute; then the host's AI takes over that colony.
    /// </summary>
    public sealed partial class LanMatch : MonoBehaviour
    {
        public const float SnapshotSeconds = 0.2f;
        public static float WaitSeconds = 60f;

        public static bool Running => current != null && current.game != null && current.game.Match != null && current.game.Match.State == MatchState.Running;
        public static LanMatch Current => current;

        /// <summary>What the overlay shows: a lost player, a player loading the map, or a pause by someone else.</summary>
        public string Notice => lossNotice ?? waitNotice ?? hostNotice ?? pauseNotice;

        /// <summary>Host: a guest has not loaded the map yet.</summary>
        public bool WaitingForGuest => waitingSeats.Count > 0;

        /// <summary>Host: the AI plays at least one colony of a player who left.</summary>
        public bool AiTookOver => takenOver.Count > 0;
        public bool TookOver(int seat) => takenOver.Contains(seat);

        public int SnapshotsSent { get; private set; }

        /// <summary>The largest snapshot sent so far, in bytes (stage 10: eight colonies at their unit limit).</summary>
        public int LargestSnapshot { get; private set; }
        public int SnapshotsApplied { get; private set; }

        static LanMatch current;
        GameBootstrap game;
        NetSession session;
        float nextSnapshot, nextRetry, guestLostAt = -1f;
        string lossNotice, waitNotice, pauseNotice;

        // Guest: why the host holds the match (a player lost or loading), from the host's state
        string hostNotice;
        bool held;
        readonly HashSet<int> waitingSeats = new HashSet<int>();
        readonly HashSet<int> takenOver = new HashSet<int>();
        readonly Dictionary<int, float> seatLostAt = new Dictionary<int, float>();
        readonly Dictionary<int, float> lastUnitHealth = new Dictionary<int, float>();
        readonly Dictionary<int, float> lastBuildingHealth = new Dictionary<int, float>();
        readonly List<(Colony colony, Action<string, AlertKind, Vector3?> forward)> forwards = new List<(Colony, Action<string, AlertKind, Vector3?>)>();

        public static LanMatch Attach(GameBootstrap owner)
        {
            var match = new GameObject("LAN match").AddComponent<LanMatch>();
            match.game = owner;
            match.Bind(NetSession.Current);
            current = match;
            return match;
        }

        void Bind(NetSession newSession)
        {
            session = newSession;
            if (session == null) return;
            session.Received += OnMessage;
            session.Lost += OnLost;
            if (!NetSession.IsHost) return;
            LanLobby.Rejoined += OnRejoined;
            // Notes for a player's colony go to that player's computer
            foreach (Colony colony in game.Colonies)
            {
                if (colony == game.Colony) continue;
                Colony owner = colony;
                Action<string, AlertKind, Vector3?> forward = (text, kind, where) => ForwardAlert(owner, text, kind, where);
                colony.Alert += forward;
                forwards.Add((colony, forward));
            }
        }

        void OnDestroy()
        {
            if (session != null)
            {
                session.Received -= OnMessage;
                session.Lost -= OnLost;
            }
            LanLobby.Rejoined -= OnRejoined;
            foreach ((Colony colony, Action<string, AlertKind, Vector3?> forward) in forwards)
            {
                if (colony != null) colony.Alert -= forward;
            }
            if (current == this) current = null;
        }

        Colony ColonyOfSeat(int seat)
        {
            foreach (Colony colony in game.Colonies) if (colony.Seat == seat) return colony;
            return null;
        }

        /// <summary>"The other player" with two players, else the seat's colour.</summary>
        string Who(int seat) => game.Colonies.Count <= 2 && string.IsNullOrEmpty(MatchSettings.Seats[seat].Nickname) ? "The other player" : MatchSettings.DisplayName(seat);

        // ---- Host ----

        /// <summary>The host starts: every guest loads the map, the clock waits until all are there.</summary>
        public void HostBegins()
        {
            LanLobby.Started = true;
            LanLobby.Announce();
            foreach (NetPeer peer in session.Peers)
            {
                if (peer.Seat < 0 || !peer.Connected) continue;
                peer.Ready = false;
                waitingSeats.Add(peer.Seat);
                NetPeer target = peer;
                session.SendTo(peer, NetMessage.Start, writer => LanLobby.WriteStart(writer, game, target));
            }
            game.Match.Ended += SendEnd;
        }

        void OnRejoined(NetPeer peer)
        {
            // A guest coming back after a drop gets the start again and catches up from the state
            if (game.Match.State != MatchState.Running || takenOver.Contains(peer.Seat)) return;
            peer.Ready = false;
            waitingSeats.Add(peer.Seat);
            seatLostAt.Remove(peer.Seat);
            session.SendTo(peer, NetMessage.Start, writer => LanLobby.WriteStart(writer, game, peer));
        }

        void ForwardAlert(Colony colony, string text, AlertKind kind, Vector3? where)
        {
            NetPeer peer = LanLobby.PeerAt(colony.Seat);
            if (peer == null || !peer.Ready) return;
            session.SendTo(peer, NetMessage.Alert, writer =>
            {
                writer.Write(text);
                writer.Write((int)kind);
                writer.Write(where.HasValue);
                Vector3 place = where ?? Vector3.zero;
                writer.Write(place.x); writer.Write(place.y); writer.Write(place.z);
            });
        }

        void SendEnd()
        {
            Match match = game.Match;
            SendSnapshot();
            foreach (NetPeer peer in ReadyPeers())
            {
                // Each player reads the end from their own side
                string reason = match.ReasonFor(ColonyOfSeat(peer.Seat));
                session.SendTo(peer, NetMessage.End, writer =>
                {
                    writer.Write(match.Winner != null ? match.Winner.Team : -1);
                    writer.Write(reason ?? "");
                    writer.Write(match.Decisive.x); writer.Write(match.Decisive.y); writer.Write(match.Decisive.z);
                });
            }
        }

        List<NetPeer> ReadyPeers()
        {
            var ready = new List<NetPeer>();
            foreach (NetPeer peer in session.Peers) if (peer.Ready && peer.Connected) ready.Add(peer);
            return ready;
        }

        // ---- Both ----

        void Update()
        {
            if (session == null) return;
            if (NetSession.IsHost) HostTick();
            else GuestTick();
        }

        void HostTick()
        {
            if (game.Match.State != MatchState.Running) return;
            // Players whose connection is gone: everyone waits for them, at most a minute
            for (int seat = 1; seat < MatchSettings.MaxSeats; seat++)
            {
                if (MatchSettings.Seats[seat].Kind != SeatKind.Human || takenOver.Contains(seat) || ColonyOfSeat(seat) == null) continue;
                if (LanLobby.PeerAt(seat) == null)
                {
                    if (!seatLostAt.ContainsKey(seat))
                    {
                        seatLostAt[seat] = Time.unscaledTime;
                        Debug.Log($"[Mars] LAN: {MatchSettings.SeatName(seat)} lost the connection");
                    }
                    waitingSeats.Remove(seat);
                }
                else seatLostAt.Remove(seat);
            }
            lossNotice = null;
            float soonest = float.MaxValue;
            foreach (KeyValuePair<int, float> lost in new List<KeyValuePair<int, float>>(seatLostAt))
            {
                float left = WaitSeconds - (Time.unscaledTime - lost.Value);
                if (left <= 0f)
                {
                    TakeOver(lost.Key);
                    continue;
                }
                if (left >= soonest) continue;
                soonest = left;
                lossNotice = $"{Who(lost.Key)} lost the connection. Waiting {Mathf.CeilToInt(left)} s, then the AI takes over";
            }
            waitNotice = null;
            foreach (int seat in waitingSeats)
            {
                waitNotice = $"Waiting for {(game.Colonies.Count <= 2 && string.IsNullOrEmpty(MatchSettings.Seats[seat].Nickname) ? "the other player" : MatchSettings.DisplayName(seat))} to load the map";
                break;
            }
            if (lossNotice != null || waitNotice != null)
            {
                // Everyone waits; the guests still get the state, with the reason
                Time.timeScale = 0f;
                held = true;
            }
            else if (held)
            {
                held = false;
                if (!game.Paused) Time.timeScale = GameOptions.TimeScale;
            }
            if (Time.unscaledTime < nextSnapshot) return;
            nextSnapshot = Time.unscaledTime + SnapshotSeconds;
            SendSnapshot();
        }

        void TakeOver(int seat)
        {
            if (!takenOver.Add(seat)) return;
            seatLostAt.Remove(seat);
            waitingSeats.Remove(seat);
            Colony colony = ColonyOfSeat(seat);
            NetPeer peer = LanLobby.PeerAt(seat);
            if (peer != null) session.Drop(peer);
            if (colony == null || colony.Defeated) return;
            game.HandOverToAi(colony);
            game.Colony.Notify(game.Colonies.Count <= 2 ? "The AI took over the other colony" : $"The AI took over {colony.Name}", AlertKind.Info, null, 1f);
            Debug.Log($"[Mars] LAN: the AI took over {colony.Name}");
        }

        void GuestTick()
        {
            if (game.Match.State == MatchState.Ended) return;
            if (session.Connected)
            {
                guestLostAt = -1f;
                return;
            }
            if (guestLostAt < 0f)
            {
                guestLostAt = Time.unscaledTime;
                // A moment for the host to notice the drop, too
                nextRetry = Time.unscaledTime + 2f;
            }
            float lostFor = Time.unscaledTime - guestLostAt;
            Time.timeScale = 0f;
            lossNotice = $"Connection to the host lost. Trying again… {Mathf.CeilToInt(Mathf.Max(0f, WaitSeconds - lostFor))} s";
            if (lostFor > WaitSeconds)
            {
                lossNotice = null;
                game.LeaveLan("Connection to the host lost");
                return;
            }
            if (Time.unscaledTime < nextRetry) return;
            nextRetry = Time.unscaledTime + 3f;
            // Back in: the host sends the start again, the map loads anew and the state catches up
            if (session.Reconnect()) lossNotice = "Connected again. Loading the match";
        }

        void OnLost(NetPeer peer)
        {
            if (game.Match.State == MatchState.Running && NetSession.IsGuest) Debug.Log("[Mars] LAN: the host lost the connection");
        }

        void OnMessage(NetMessage kind, BinaryReader reader, NetPeer peer)
        {
            if (NetSession.IsHost) OnHostMessage(kind, reader, peer);
            else OnGuestMessage(kind, reader);
        }

        void OnHostMessage(NetMessage kind, BinaryReader reader, NetPeer peer)
        {
            if (peer.Seat < 0) return;
            switch (kind)
            {
                case NetMessage.Order when !takenOver.Contains(peer.Seat):
                    Colony actor = ColonyOfSeat(peer.Seat);
                    if (actor != null && !actor.Defeated) Orders.Execute(Order.Read(reader), actor);
                    break;
                case NetMessage.Ready:
                    waitingSeats.Remove(peer.Seat);
                    peer.Ready = true;
                    SendSnapshot();
                    break;
                case NetMessage.Pause:
                    bool paused = reader.ReadBoolean();
                    game.SetPaused(paused, false);
                    pauseNotice = paused ? $"{Who(peer.Seat)} paused the match" : null;
                    // The other guests hear of it, too
                    int seat = peer.Seat;
                    foreach (NetPeer other in ReadyPeers())
                    {
                        if (other == peer) continue;
                        session.SendTo(other, NetMessage.Pause, writer => { writer.Write(paused); writer.Write(seat); });
                    }
                    break;
                case NetMessage.Bye when game.Match.State == MatchState.Running:
                    // Leaving on purpose: no point in waiting
                    TakeOver(peer.Seat);
                    break;
                case NetMessage.Chat when game.Match.State == MatchState.Running:
                    HostHearsChat(reader, peer);
                    break;
                case NetMessage.Mark when game.Match.State == MatchState.Running:
                    HostHearsMark(reader, peer);
                    break;
            }
        }

        void OnGuestMessage(NetMessage kind, BinaryReader reader)
        {
            switch (kind)
            {
                case NetMessage.Pause:
                    bool paused = reader.ReadBoolean();
                    int seat = reader.BaseStream.Position < reader.BaseStream.Length ? reader.ReadInt32() : 0;
                    game.SetPaused(paused, false);
                    pauseNotice = paused ? $"{Who(seat)} paused the match" : null;
                    break;
                case NetMessage.Bye when game.Match.State == MatchState.Running:
                    game.LeaveLan("The host has left the match");
                    break;
                case NetMessage.Snapshot:
                    ApplySnapshot(reader);
                    break;
                case NetMessage.Chat:
                    GuestHearsChat(reader);
                    break;
                case NetMessage.Mark:
                    GuestHearsMark(reader);
                    break;
                case NetMessage.Alert:
                    string text = reader.ReadString();
                    var alert = (AlertKind)reader.ReadInt32();
                    bool placed = reader.ReadBoolean();
                    var place = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    game.Colony.Notify(text, alert, placed ? place : (Vector3?)null, 1f);
                    break;
                case NetMessage.End:
                    int winner = reader.ReadInt32();
                    string reason = reader.ReadString();
                    var decisive = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    NetSession.Applying = true;
                    try { game.Match.End(winner >= 0 && winner < game.Colonies.Count ? game.Colonies[winner] : null, reason, decisive); }
                    finally { NetSession.Applying = false; }
                    break;
            }
        }

        /// <summary>Tells the others about a pause from this computer.</summary>
        public void SendPause(bool paused)
        {
            if (session == null) return;
            int seat = game.Colony.Seat;
            pauseNotice = null;
            if (NetSession.IsHost)
            {
                foreach (NetPeer peer in ReadyPeers()) session.SendTo(peer, NetMessage.Pause, writer => { writer.Write(paused); writer.Write(seat); });
            }
            else session.Send(NetMessage.Pause, writer => { writer.Write(paused); writer.Write(seat); });
        }

        // ---- The state of the world ----

        void SendSnapshot()
        {
            List<NetPeer> ready = ReadyPeers();
            if (ready.Count == 0) return;
            SnapshotsSent++;
            session.SendTo(ready, NetMessage.Snapshot, writer =>
            {
                writer.Write(game.Match.Clock);
                writer.Write(DayCycle.Time);
                writer.Write(WaitingForGuest || game.Paused ? 0f : Time.timeScale);
                writer.Write(lossNotice ?? waitNotice ?? "");
                writer.Write(game.Colonies.Count);
                foreach (Colony colony in game.Colonies)
                {
                    writer.Write(colony.Defeated);
                    for (int i = 0; i < Cost.Kinds; i++) writer.Write(colony.Stock((ResourceKind)i));
                    colony.Research.Export(out int[] finished, out float[] shares, out int[] waiting);
                    WriteInts(writer, finished);
                    writer.Write(shares.Length);
                    foreach (float share in shares) writer.Write(share);
                    WriteInts(writer, waiting);
                }
                Diplomacy.Write(writer);

                IReadOnlyList<ResourceNode> nodes = game.Buildings.Nodes;
                writer.Write(nodes.Count);
                foreach (ResourceNode node in nodes) writer.Write(node != null ? node.Amount : 0);

                var units = new List<Unit>();
                foreach (Unit unit in game.Units.Units) if (unit != null && unit.Alive) units.Add(unit);
                writer.Write(units.Count);
                foreach (Unit unit in units)
                {
                    writer.Write(unit.NetId);
                    writer.Write((byte)unit.Type.Kind);
                    writer.Write((byte)unit.Owner.Team);
                    Vector3 position = unit.Position;
                    writer.Write(position.x); writer.Write(position.z);
                    writer.Write(unit.transform.eulerAngles.y);
                    writer.Write(unit.RawHealth);
                    writer.Write(unit.IsMoving);
                    Vector3 destination = unit.Destination;
                    writer.Write(destination.x); writer.Write(destination.z);
                    writer.Write(unit.OrderedSpeed);
                    writer.Write(IdOf(unit.Inside));
                    writer.Write(unit.Worker != null ? unit.Worker.Load : 0);
                    writer.Write((byte)(unit.Worker != null ? unit.Worker.LoadKind : 0));
                    writer.Write((byte)(unit.Fighter != null ? unit.Fighter.Stance : 0));
                    writer.Write((byte)unit.Shape);
                }

                var buildings = new List<Building>();
                foreach (Building building in game.Buildings.All) if (building != null && building.Alive) buildings.Add(building);
                writer.Write(buildings.Count);
                foreach (Building building in buildings)
                {
                    writer.Write(building.NetId);
                    writer.Write((byte)building.Type.Kind);
                    writer.Write((byte)building.Colony.Team);
                    Vector3 position = building.Position;
                    writer.Write(position.x); writer.Write(position.z);
                    writer.Write(building.transform.eulerAngles.y);
                    writer.Write(building.Progress);
                    writer.Write(building.Health);
                    writer.Write(building.Demolishing);
                    writer.Write((byte)building.Queue.Count);
                    foreach (UnitKind kind in building.Queue) writer.Write((byte)kind);
                    writer.Write(building.TrainingProgress);
                }
            });
            LargestSnapshot = Mathf.Max(LargestSnapshot, NetSession.LastPacked);
        }

        static int IdOf(ITarget target) => target is Unit unit ? unit.NetId : target is Building building ? building.NetId : -1;

        static void WriteInts(BinaryWriter writer, int[] values)
        {
            writer.Write(values.Length);
            foreach (int value in values) writer.Write(value);
        }

        static int[] ReadInts(BinaryReader reader)
        {
            var values = new int[NetSession.ReadCount(reader, 4)];
            for (int i = 0; i < values.Length; i++) values[i] = reader.ReadInt32();
            return values;
        }

        Colony TeamColony(int team) => team >= 0 && team < game.Colonies.Count ? game.Colonies[team] : game.Enemy;

        void ApplySnapshot(BinaryReader reader)
        {
            NetSession.Applying = true;
            try { Apply(reader); }
            finally { NetSession.Applying = false; }
            SnapshotsApplied++;
            if (lossNotice != null && lossNotice.StartsWith("Connect")) lossNotice = null;
        }

        void Apply(BinaryReader reader)
        {
            float clock = reader.ReadSingle();
            float daytime = reader.ReadSingle();
            float speed = reader.ReadSingle();
            string notice = reader.ReadString();
            hostNotice = notice.Length > 0 ? notice : null;
            game.Match.SetClock(clock);
            DayCycle.SetForTest(daytime);
            if (!game.Paused) Time.timeScale = speed;

            int colonies = reader.ReadInt32();
            for (int team = 0; team < colonies; team++)
            {
                Colony colony = TeamColony(team);
                colony.Defeated = reader.ReadBoolean();
                colony.NetStock(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
                int[] finished = ReadInts(reader);
                var shares = new float[NetSession.ReadCount(reader, 4)];
                for (int i = 0; i < shares.Length; i++) shares[i] = reader.ReadSingle();
                int[] waiting = ReadInts(reader);
                colony.Research.Import(finished, shares, waiting);
            }
            Diplomacy.Read(reader);

            int nodeCount = reader.ReadInt32();
            IReadOnlyList<ResourceNode> nodes = game.Buildings.Nodes;
            for (int i = 0; i < nodeCount; i++)
            {
                int amount = reader.ReadInt32();
                if (i < nodes.Count && nodes[i] != null) nodes[i].NetAmount(amount);
            }

            // Units: follow, make the new ones, let the missing ones go
            var seenUnits = new HashSet<int>();
            var inside = new List<(Unit unit, int carrier, Vector3 at)>();
            int unitCount = reader.ReadInt32();
            for (int i = 0; i < unitCount; i++)
            {
                int id = reader.ReadInt32();
                var kind = (UnitKind)reader.ReadByte();
                int team = reader.ReadByte();
                var position = new Vector3(reader.ReadSingle(), 0f, reader.ReadSingle());
                float yaw = reader.ReadSingle();
                float health = reader.ReadSingle();
                bool moving = reader.ReadBoolean();
                var destination = new Vector3(reader.ReadSingle(), 0f, reader.ReadSingle());
                float speed2 = reader.ReadSingle();
                int carrier = reader.ReadInt32();
                int load = reader.ReadInt32();
                var loadKind = (ResourceKind)reader.ReadByte();
                var stance = (Stance)reader.ReadByte();
                var shape = (FormationShape)reader.ReadByte();

                seenUnits.Add(id);
                Unit unit = NetIds.Unit(id);
                if (unit == null)
                {
                    NetIds.Forced = id;
                    unit = game.Units.Spawn(kind, game.Map.OnGround(position), yaw, TeamColony(team));
                }
                if (unit == null || !unit.Alive) continue;
                destination = game.Map.OnGround(destination);
                unit.NetFollow(game.Map.OnGround(position), health, moving, destination, speed2);
                unit.Worker?.NetLoad(load, loadKind);
                if (unit.Fighter != null && !unit.Owner.IsPlayer) unit.Fighter.Stance = stance;
                unit.Shape = shape;
                inside.Add((unit, carrier, game.Map.OnGround(position)));
                lastUnitHealth[id] = health / Mathf.Max(1f, unit.MaxHealth);
            }

            var seenBuildings = new HashSet<int>();
            int buildingCount = reader.ReadInt32();
            var queue = new List<UnitKind>();
            for (int i = 0; i < buildingCount; i++)
            {
                int id = reader.ReadInt32();
                BuildingType type = BuildingType.Get((BuildingKind)reader.ReadByte());
                int team = reader.ReadByte();
                var position = new Vector3(reader.ReadSingle(), 0f, reader.ReadSingle());
                float yaw = reader.ReadSingle();
                float progress = reader.ReadSingle();
                float health = reader.ReadSingle();
                bool demolishing = reader.ReadBoolean();
                queue.Clear();
                int queued = reader.ReadByte();
                for (int q = 0; q < queued; q++) queue.Add((UnitKind)reader.ReadByte());
                float training = reader.ReadSingle();

                seenBuildings.Add(id);
                Building building = NetIds.Building(id);
                if (building == null)
                {
                    NetIds.Forced = id;
                    building = game.Buildings.Create(type, game.Map.OnGround(position), yaw, progress >= 1f, TeamColony(team));
                }
                if (building == null) continue;
                building.NetFollow(progress, health, demolishing, queue, training);
                lastBuildingHealth[id] = health / Mathf.Max(1f, building.MaxHealth);
            }

            // People inside a rover or shelter
            foreach ((Unit unit, int carrierId, Vector3 at) in inside)
            {
                ITarget carrier = (ITarget)NetIds.Unit(carrierId) ?? NetIds.Building(carrierId);
                if (carrier != null && unit.Inside == null) unit.Enter(carrier);
                else if (carrier == null && unit.Inside != null) unit.Leave(at);
            }

            foreach (Unit unit in new List<Unit>(game.Units.Units))
            {
                if (unit == null || !unit.Alive || seenUnits.Contains(unit.NetId)) continue;
                // Healthy units that vanish were packed up or retired; the others fell, and so does all of a colony that is out
                bool quietly = (!lastUnitHealth.TryGetValue(unit.NetId, out float share) || share > 0.5f) && !unit.Owner.Defeated;
                unit.NetDie(quietly);
                // A quiet end leaves no death behind to take the unit off the list: without this the list kept destroyed units
                if (quietly) game.Units.Forget(unit);
            }
            foreach (Building building in new List<Building>(game.Buildings.All))
            {
                if (building == null || !building.Alive || seenBuildings.Contains(building.NetId)) continue;
                bool quietly = (!lastBuildingHealth.TryGetValue(building.NetId, out float share) || share > 0.35f) && !building.Colony.Defeated;
                if (quietly) game.Buildings.Remove(building, 0f);
                else building.Hit(building.Health + building.MaxHealth, null, building.Position);
            }
        }
    }
}
