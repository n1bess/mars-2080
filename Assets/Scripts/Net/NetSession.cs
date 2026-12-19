using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace MarsGame
{
    public enum NetRole { Offline, Host, Guest }

    /// <summary>Kinds of messages between the computers.</summary>
    public enum NetMessage : byte
    {
        Hello = 1,      // guest → host: wants to play (version, token, nickname)
        Start = 2,      // host → guest: match settings and seats, load the map
        Ready = 3,      // guest → host: map loaded
        Snapshot = 4,   // host → guest: state of the world
        Order = 5,      // guest → host: a player's command
        Alert = 6,      // host → guest: a notification for the guest's colony
        End = 7,        // host → guest: the match is over
        Pause = 8,      // both ways: pause on or off, and by whom
        Bye = 9,        // both ways: leaving on purpose
        Lobby = 10,     // host → guest: the seats before the match
        Refuse = 11,    // host → guest: no seat (full, started, other version)
        Choose = 12,    // guest → host: the guest's faction
        GetReady = 13,  // guest → host: ready to start, or not any more (stage 10)
        Chat = 14,      // both ways: a chat line; the host cleans it and passes it on (stage 11)
        Mark = 15,      // both ways: a map ping for the allies (stage 11)
        Delta = 16,     // host → guest: what changed in the world since the last state (stage 11)
        Resync = 17,    // guest → host: its copy of the world went wrong, the whole state please (stage 11)
    }

    /// <summary>One connection: on the host one per guest, on a guest the one to the host.</summary>
    public sealed class NetPeer
    {
        public TcpClient Client;
        public NetworkStream Stream;
        public volatile bool Lost;
        public float LostSince = -1f;

        /// <summary>Host: the guest's identity, kept across reconnects, and the seat it plays.</summary>
        public string Token;
        public int Seat = -1;

        /// <summary>Host: the guest has loaded the map of the running match.</summary>
        public bool Ready;

        internal bool LostReported;

        // Sending happens on a thread of its own (stage 11), so a slow guest never holds up the game.
        // While a state of the world still waits to go out, the host sends no newer one: the guest skips one
        // and then gets the whole state, instead of falling further and further behind.
        internal sealed class Outgoing
        {
            public byte[] Data;
            public int Length;
        }

        internal readonly Queue<Outgoing> Outbox = new Queue<Outgoing>();
        internal readonly AutoResetEvent Wake = new AutoResetEvent(false);
        internal Outgoing WaitingSnapshot;
        internal long QueuedBytes;
        internal volatile bool Writing;

        /// <summary>States of the world skipped because the last one had not gone out: this connection is slower than the game.</summary>
        public int SkippedSnapshots { get; internal set; }

        /// <summary>The host's tick of the last state sent here; -1 when the next must be the whole state.</summary>
        internal int SnapshotTick = -1;

        internal bool SnapshotWaiting
        {
            get { lock (Outbox) return WaitingSnapshot != null; }
        }

        /// <summary>Tests: seconds the sending thread waits before each message, like a slow network.</summary>
        public volatile float SlowForTest;

        internal bool Idle
        {
            get { lock (Outbox) return Outbox.Count == 0 && !Writing; }
        }

        /// <summary>When the connection came in; the host drops connections that never take a seat.</summary>
        internal float Opened = -1f;

        public bool Connected => Client != null && Client.Connected && !Lost;
    }

    /// <summary>
    /// The LAN connection: one host and up to three guests, over TCP with length-prefixed messages.
    /// Running games announce themselves by UDP broadcast, so guests can list them.
    /// Lives across scene loads; messages are read on background threads and handed out on the main thread.
    /// </summary>
    public sealed class NetSession : MonoBehaviour
    {
        public const int GamePort = 47820;
        public const int DiscoveryPort = 47821;
        public const string Announcement = "MARS2080";

        public static NetSession Current { get; private set; }

        /// <summary>Host, guest or offline. The guests only show the world; the host decides everything.</summary>
        public static NetRole Role => Current != null ? Current.role : NetRole.Offline;
        public static bool IsGuest => Role == NetRole.Guest;
        public static bool IsHost => Role == NetRole.Host;
        public static bool Online => Role != NetRole.Offline;

        /// <summary>The colony this computer plays: 0 for the host and offline; a guest learns its own with the start.</summary>
        public static int LocalTeam => IsGuest ? guestTeam : 0;
        static int guestTeam = 1;

        public static void SetGuestTeam(int team) => guestTeam = team;

        /// <summary>This computer's identity for the host, so it gets its seat back after a drop.</summary>
        public static readonly string Token = Guid.NewGuid().ToString("N");

        /// <summary>True while the guest applies the host's state; then changes are allowed there.</summary>
        public static bool Applying { get; set; }

        /// <summary>On the guest, decisions belong to the host: damage, deaths, progress, stock.</summary>
        public static bool Shadow => IsGuest && !Applying;

        /// <summary>Guest: connected to the host. Host: at least one guest connected.</summary>
        public bool Connected
        {
            get
            {
                lock (peers) foreach (NetPeer peer in peers) if (peer.Connected) return true;
                return false;
            }
        }

        public string Problem { get; private set; }

        /// <summary>Guest: since when the host is gone, or -1.</summary>
        public float LostSince => role == NetRole.Guest && HostPeer != null ? HostPeer.LostSince : -1f;

        /// <summary>The connections: the guests on the host, the host on a guest.</summary>
        public List<NetPeer> Peers
        {
            get { lock (peers) return new List<NetPeer>(peers); }
        }

        NetPeer HostPeer
        {
            get { lock (peers) return peers.Count > 0 ? peers[0] : null; }
        }

        /// <summary>The host's note in the network ("MARS2080|name|version|players|seats"), or null while it is not looking for players.</summary>
        public string AnnounceText { get; set; }

        public event Action<NetMessage, BinaryReader, NetPeer> Received;
        public event Action<NetPeer> Joined;
        public event Action<NetPeer> Lost;

        NetRole role;
        TcpListener listener;
        Thread acceptThread;
        UdpClient announcer;
        volatile bool closing;
        float nextAnnouncement;
        string address;
        readonly List<NetPeer> peers = new List<NetPeer>();
        readonly ConcurrentQueue<(NetPeer peer, byte[] data)> inbox = new ConcurrentQueue<(NetPeer, byte[])>();
        readonly ConcurrentQueue<NetPeer> joined = new ConcurrentQueue<NetPeer>();

        static NetSession Make(NetRole role)
        {
            Close();
            var session = new GameObject("LAN session").AddComponent<NetSession>();
            DontDestroyOnLoad(session.gameObject);
            session.role = role;
            Current = session;
            return session;
        }

        /// <summary>Opens a game for guests. In tests only on this computer, so the firewall does not ask.</summary>
        public static NetSession Host(bool thisComputerOnly = false)
        {
            NetSession session = Make(NetRole.Host);
            try
            {
                session.listener = new TcpListener(thisComputerOnly ? IPAddress.Loopback : IPAddress.Any, GamePort);
                session.listener.Start();
                session.acceptThread = new Thread(session.AcceptLoop) { IsBackground = true, Name = "LAN accept" };
                session.acceptThread.Start();
                if (!thisComputerOnly) session.announcer = new UdpClient { EnableBroadcast = true };
            }
            catch (Exception error)
            {
                session.Problem = $"Could not open the game: {error.Message}";
            }
            return session;
        }

        /// <summary>Connects to a host by its address.</summary>
        public static NetSession Join(string address)
        {
            NetSession session = Make(NetRole.Guest);
            session.address = address.Trim();
            if (!session.ConnectToHost(4f)) session.Problem = $"No game found at {session.address}";
            return session;
        }

        bool ConnectToHost(float seconds)
        {
            try
            {
                var connection = new TcpClient { NoDelay = true };
                IAsyncResult attempt = connection.BeginConnect(address, GamePort, null, null);
                if (!attempt.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(seconds)) || !connection.Connected)
                {
                    connection.Close();
                    return false;
                }
                connection.EndConnect(attempt);
                lock (peers)
                {
                    foreach (NetPeer old in peers) try { old.Client?.Close(); } catch (Exception) { }
                    peers.Clear();
                }
                NetPeer peer = Attach(connection);
                SendTo(peer, NetMessage.Hello, writer =>
                {
                    writer.Write(BuildInfo.Id);
                    writer.Write(Token);
                    writer.Write(RawNicknameForTest ?? MatchSettings.Nickname);
                });
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
        /// <summary>Tests only: the cable is pulled, no goodbye.</summary>
        public void DropForTest()
        {
            foreach (NetPeer peer in Peers)
            {
                peer.Lost = true;
                try { peer.Client?.Close(); } catch (Exception) { }
            }
        }
#endif

        /// <summary>Guest after a drop: tries the host once more, briefly. The host then sends the start again.</summary>
        public bool Reconnect() => role == NetRole.Guest && !string.IsNullOrEmpty(address) && ConnectToHost(1.5f);

        /// <summary>Host: closes one guest's connection and forgets it.</summary>
        /// <summary>Text from the network for the screen: no markup, no control characters, not too long.</summary>
        public static string Clean(string text, int max)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var clean = new StringBuilder(Math.Min(text.Length, max));
            foreach (char c in text)
            {
                if (clean.Length >= max) break;
                if (c == '<' || c == '>' || (char.IsControl(c) && c != '\n')) continue;
                clean.Append(c);
            }
            return clean.ToString();
        }

        /// <summary>A count read from the network, checked against what the message can still hold.</summary>
        public static int ReadCount(BinaryReader reader, int bytesEach)
        {
            int count = reader.ReadInt32();
            long left = reader.BaseStream.Length - reader.BaseStream.Position;
            if (count < 0 || (long)count * bytesEach > left) throw new InvalidDataException($"Bad count {count}");
            return count;
        }

        public void Drop(NetPeer peer)
        {
            // A last word such as a refusal goes out first
            Flush(new[] { peer }, 300);
            lock (peers) peers.Remove(peer);
            try { peer.Client?.Close(); } catch (Exception) { }
        }

        /// <summary>Ends the session, telling the others when still connected.</summary>
        public static void Close()
        {
            if (Current == null) return;
            NetSession session = Current;
            Current = null;
            session.Send(NetMessage.Bye, null);
            session.Flush(session.Peers, 500);
            session.Shutdown();
            Destroy(session.gameObject);
            guestTeam = 1;
        }

        /// <summary>This computer's addresses in the local network (IPv4), the ones with a router first.</summary>
        public static List<string> LocalAddresses()
        {
            var routed = new List<string>();
            var other = new List<string>();
            try
            {
                foreach (System.Net.NetworkInformation.NetworkInterface card in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (card.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    if (card.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                    System.Net.NetworkInformation.IPInterfaceProperties properties = card.GetIPProperties();
                    bool hasRouter = properties.GatewayAddresses.Count > 0;
                    foreach (System.Net.NetworkInformation.UnicastIPAddressInformation entry in properties.UnicastAddresses)
                    {
                        if (entry.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(entry.Address)) continue;
                        string text = entry.Address.ToString();
                        if (text.StartsWith("169.254.")) continue;
                        (hasRouter ? routed : other).Add(text);
                    }
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Network addresses unavailable: {error.Message}");
            }
            routed.AddRange(other);
            return routed;
        }

        // ---- Finding games in the LAN ----

        /// <summary>Starts listening for games announced in the network.</summary>
        public static void StartSearch()
        {
            // Tests stay on this computer: listening in the network would bring up the firewall
            if (searcher != null || LanLobby.LoopbackOnly) return;
            searcher = new GameObject("LAN search").AddComponent<NetSearch>();
            DontDestroyOnLoad(searcher.gameObject);
        }

        public static void StopSearch()
        {
            if (searcher == null) return;
            Destroy(searcher.gameObject);
            searcher = null;
        }

        static NetSearch searcher;

        /// <summary>Games seen in the last few seconds: address, the host's computer name and "2 of 3 players".</summary>
        public static List<(string address, string name)> FoundGames => searcher != null ? searcher.Games : new List<(string, string)>();

        // ---- Sending and receiving ----

        /// <summary>Guest: to the host. Host: to every guest.</summary>
        public void Send(NetMessage kind, Action<BinaryWriter> write)
        {
            byte[] data = Pack(kind, write);
            foreach (NetPeer peer in Peers) Write(peer, data);
        }

        public void SendTo(NetPeer peer, NetMessage kind, Action<BinaryWriter> write)
        {
            if (peer != null) Write(peer, Pack(kind, write));
        }

        /// <summary>The same message to several guests, packed once.</summary>
        public void SendTo(IEnumerable<NetPeer> targets, NetMessage kind, Action<BinaryWriter> write)
        {
            byte[] data = Pack(kind, write);
            foreach (NetPeer peer in targets) Write(peer, data);
        }

        /// <summary>Tests: a nickname sent as it is, to check that the host cleans what it receives.</summary>
        public static string RawNicknameForTest;

        /// <summary>Size in bytes of the last message packed, for the snapshot measurement in the LAN tests.</summary>
        public static int LastPacked { get; private set; }

        /// <summary>A message packed once, to hand to several connections with <see cref="SendPacked"/>.</summary>
        public static byte[] Packed(NetMessage kind, Action<BinaryWriter> write) => Pack(kind, write);

        public void SendPacked(NetPeer peer, byte[] data)
        {
            if (peer != null) Write(peer, data);
        }

        static byte[] Pack(NetMessage kind, Action<BinaryWriter> write)
        {
            using var buffer = new MemoryStream();
            using (var writer = new BinaryWriter(buffer, Encoding.UTF8, true))
            {
                writer.Write(0);
                writer.Write((byte)kind);
                write?.Invoke(writer);
            }
            byte[] data = buffer.ToArray();
            BitConverter.GetBytes(data.Length - 4).CopyTo(data, 0);
            LastPacked = data.Length;
            return data;
        }

        /// <summary>More waiting for one connection than this, and it counts as lost: it has stopped taking anything.</summary>
        const long MaxQueued = 8L * 1024 * 1024;

        /// <summary>Hands a message to the connection's sending thread; the game never waits for the network.</summary>
        void Write(NetPeer peer, byte[] data)
        {
            if (peer.Stream == null || peer.Lost) return;
            bool snapshot = data.Length > 4 && (data[4] == (byte)NetMessage.Snapshot || data[4] == (byte)NetMessage.Delta);
            bool overflow = false;
            lock (peer.Outbox)
            {
                if (peer.QueuedBytes + data.Length > MaxQueued) overflow = true;
                else
                {
                    var message = new NetPeer.Outgoing { Data = data, Length = data.Length };
                    peer.Outbox.Enqueue(message);
                    peer.QueuedBytes += data.Length;
                    if (snapshot) peer.WaitingSnapshot = message;
                }
            }
            if (overflow)
            {
                MarkLost(peer);
                try { peer.Client?.Close(); } catch (Exception) { }
                return;
            }
            peer.Wake.Set();
        }

        void SendLoop(NetPeer peer)
        {
            NetworkStream target = peer.Stream;
            try
            {
                while (!closing && !peer.Lost)
                {
                    byte[] data = null;
                    bool any;
                    lock (peer.Outbox)
                    {
                        any = peer.Outbox.Count > 0;
                        if (any)
                        {
                            NetPeer.Outgoing next = peer.Outbox.Dequeue();
                            data = next.Data;
                            peer.QueuedBytes -= next.Length;
                            peer.Writing = true;
                        }
                    }
                    if (!any)
                    {
                        peer.Wake.WaitOne(250);
                        continue;
                    }
                    if (peer.SlowForTest > 0f) Thread.Sleep((int)(peer.SlowForTest * 1000f));
                    target.Write(data, 0, data.Length);
                    lock (peer.Outbox)
                    {
                        // Out at last: the host may send the next state
                        if (peer.WaitingSnapshot != null && peer.WaitingSnapshot.Data == data) peer.WaitingSnapshot = null;
                        peer.Writing = false;
                    }
                }
            }
            catch (Exception) { }
            peer.Writing = false;
            MarkLost(peer);
        }

        /// <summary>Waits a moment for the connections to send what is waiting, before they close.</summary>
        void Flush(IEnumerable<NetPeer> targets, int milliseconds)
        {
            var until = DateTime.UtcNow.AddMilliseconds(milliseconds);
            foreach (NetPeer peer in targets)
            {
                while (!peer.Lost && !peer.Idle && DateTime.UtcNow < until) Thread.Sleep(5);
            }
        }

        void Update()
        {
            while (joined.TryDequeue(out NetPeer peer))
            {
                peer.Opened = Time.unscaledTime;
                Joined?.Invoke(peer);
            }
            // Connections that never took a seat are closed
            if (IsHost)
            {
                foreach (NetPeer peer in Peers)
                {
                    if (peer.Seat < 0 && peer.Opened >= 0f && Time.unscaledTime - peer.Opened > HelloSeconds) Drop(peer);
                }
            }
            while (inbox.TryDequeue(out (NetPeer peer, byte[] data) message))
            {
                using var reader = new BinaryReader(new MemoryStream(message.data), Encoding.UTF8);
                var kind = (NetMessage)reader.ReadByte();
                try
                {
                    Received?.Invoke(kind, reader, message.peer);
                }
                catch (Exception error)
                {
                    // Malformed or hostile data: dropped, the game goes on
                    Debug.LogWarning($"LAN message {kind} ignored: {error.Message}");
                }
            }
            foreach (NetPeer peer in Peers)
            {
                if (!peer.Lost || peer.LostReported) continue;
                peer.LostReported = true;
                peer.LostSince = Time.unscaledTime;
                Lost?.Invoke(peer);
            }
            // The host announces itself once a second while it looks for players
            if (announcer != null && AnnounceText != null && Time.unscaledTime >= nextAnnouncement)
            {
                nextAnnouncement = Time.unscaledTime + 1f;
                byte[] note = Encoding.UTF8.GetBytes(AnnounceText);
                try { announcer.Send(note, note.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort)); }
                catch (Exception) { }
            }
        }

        void AcceptLoop()
        {
            while (!closing)
            {
                try
                {
                    TcpClient connection = listener.AcceptTcpClient();
                    connection.NoDelay = true;
                    if (Peers.Count >= MaxConnections)
                    {
                        connection.Close();
                        continue;
                    }
                    // Who this is shows with the hello: a new player, or one coming back after a drop
                    joined.Enqueue(Attach(connection));
                }
                catch (Exception)
                {
                    if (closing) return;
                }
            }
        }

        /// <summary>How many connections this session has had.</summary>
        public int Connections { get; private set; }

        /// <summary>
        /// More connections than seats are refused at once, so nobody can tie up the host with them: seven guests
        /// at most (stage 10), plus room for players coming back after a drop.
        /// </summary>
        const int MaxConnections = 12;

        /// <summary>Seconds a new connection has to say hello and take a seat.</summary>
        const float HelloSeconds = 20f;

        /// <summary>Largest message a guest may send (orders are tiny) and a host may send (snapshots).</summary>
        const int MaxFromGuest = 256 * 1024, MaxFromHost = 32 * 1024 * 1024;

        NetPeer Attach(TcpClient connection)
        {
            Connections++;
            // A guest that stops reading must not freeze the host: writing gives up after a few seconds
            connection.SendTimeout = 5000;
            var peer = new NetPeer { Client = connection, Stream = connection.GetStream() };
            peer.Stream.WriteTimeout = 5000;
            lock (peers) peers.Add(peer);
            var thread = new Thread(() => ReadLoop(peer)) { IsBackground = true, Name = "LAN read" };
            thread.Start();
            new Thread(() => SendLoop(peer)) { IsBackground = true, Name = "LAN send" }.Start();
            return peer;
        }

        void ReadLoop(NetPeer peer)
        {
            NetworkStream source = peer.Stream;
            var header = new byte[4];
            try
            {
                while (!closing)
                {
                    if (!ReadExactly(source, header, 4)) break;
                    int length = BitConverter.ToInt32(header, 0);
                    if (length <= 0 || length > (IsHost ? MaxFromGuest : MaxFromHost)) break;
                    var data = new byte[length];
                    if (!ReadExactly(source, data, length)) break;
                    inbox.Enqueue((peer, data));
                }
            }
            catch (Exception) { }
            MarkLost(peer);
        }

        static bool ReadExactly(NetworkStream source, byte[] buffer, int count)
        {
            int read = 0;
            while (read < count)
            {
                int got = source.Read(buffer, read, count - read);
                if (got <= 0) return false;
                read += got;
            }
            return true;
        }

        void MarkLost(NetPeer peer)
        {
            if (closing) return;
            peer.Lost = true;
        }

        void Shutdown()
        {
            closing = true;
            try { listener?.Stop(); } catch (Exception) { }
            foreach (NetPeer peer in Peers) try { peer.Client?.Close(); } catch (Exception) { }
            try { announcer?.Close(); } catch (Exception) { }
        }

        void OnDestroy()
        {
            Shutdown();
            if (Current == this) Current = null;
        }

        void OnApplicationQuit()
        {
            Send(NetMessage.Bye, null);
            Flush(Peers, 500);
            Shutdown();
        }
    }

    /// <summary>Listens for "MARS2080" announcements of hosts in the LAN.</summary>
    public sealed class NetSearch : MonoBehaviour
    {
        UdpClient socket;
        Thread thread;
        volatile bool closing;
        readonly Dictionary<string, (string name, float seen)> games = new Dictionary<string, (string, float)>();
        readonly ConcurrentQueue<(string address, string name)> heard = new ConcurrentQueue<(string, string)>();

        public List<(string address, string name)> Games
        {
            get
            {
                var list = new List<(string, string)>();
                foreach (KeyValuePair<string, (string name, float seen)> game in games)
                {
                    if (Time.unscaledTime - game.Value.seen < 4f) list.Add((game.Key, game.Value.name));
                }
                return list;
            }
        }

        void Start()
        {
            try
            {
                socket = new UdpClient();
                socket.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                socket.Client.Bind(new IPEndPoint(IPAddress.Any, NetSession.DiscoveryPort));
                thread = new Thread(Listen) { IsBackground = true, Name = "LAN search" };
                thread.Start();
            }
            catch (Exception error)
            {
                Debug.LogWarning($"LAN search unavailable: {error.Message}");
            }
        }

        void Listen()
        {
            var from = new IPEndPoint(IPAddress.Any, 0);
            while (!closing)
            {
                try
                {
                    byte[] data = socket.Receive(ref from);
                    if (data.Length > 512) continue;
                    string[] parts = Encoding.UTF8.GetString(data).Split('|');
                    if (parts.Length < 2 || parts[0] != NetSession.Announcement) continue;
                    // Anyone in the network can send this: only plain, short text gets shown
                    for (int i = 1; i < parts.Length; i++) parts[i] = NetSession.Clean(parts[i], 40);
                    // Newer hosts add how many players are in and how many seats there are
                    string name = parts.Length >= 5 ? $"{parts[1]}   ·   {parts[3]} of {parts[4]} players" : parts[1];
                    if (parts.Length >= 3 && parts[2] != BuildInfo.Id) name += $"   ·   other build ({BuildInfo.Describe(parts[2])})";
                    heard.Enqueue((from.Address.ToString(), name));
                }
                catch (Exception)
                {
                    if (closing) return;
                }
            }
        }

        void Update()
        {
            while (heard.TryDequeue(out (string address, string name) game)) games[game.address] = (game.name, Time.unscaledTime);
        }

        void OnDestroy()
        {
            closing = true;
            try { socket?.Close(); } catch (Exception) { }
        }
    }
}
