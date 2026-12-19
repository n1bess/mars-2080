using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// The state of the world on the LAN (stage 11: slimmer snapshots). The host sends each guest the whole state once,
    /// then five times a second only what changed since the last one, in compact numbers: positions in 16 bits
    /// (about 1.6 cm), health and speed as half floats. A guest that misses a step (it was too slow, or it is new)
    /// gets the whole state again. Each message carries a checksum of the whole state; a guest whose copy comes out
    /// different asks for the whole state at once.
    /// The guest keeps a mirror of the host's state and, after every message, makes its world follow the mirror
    /// exactly as it followed the full snapshots before.
    /// </summary>
    public sealed partial class LanMatch
    {
        const float PositionRange = 512f;

        // What changed in a unit or building; New carries the parts that never change
        const byte UnitPosition = 1, UnitHealth = 2, UnitMove = 4, UnitCarrier = 8, UnitLoad = 16, UnitStance = 32, Fresh = 128;
        const byte UnitAll = Fresh | UnitPosition | UnitHealth | UnitMove | UnitCarrier | UnitLoad | UnitStance;
        const byte BuildingProgress = 1, BuildingHealth = 2, BuildingDemolish = 4, BuildingQueue = 8;
        const byte BuildingAll = Fresh | BuildingProgress | BuildingHealth | BuildingDemolish | BuildingQueue;

        struct UnitState
        {
            public int Id, Carrier;
            public byte Kind, Team, Yaw, LoadKind, Stance, Shape;
            public ushort X, Z, Health, DestX, DestZ, Speed, Load;
            public bool Moving;

            public byte Changes(in UnitState old)
            {
                byte mask = 0;
                if (X != old.X || Z != old.Z) mask |= UnitPosition;
                if (Health != old.Health) mask |= UnitHealth;
                if (Moving != old.Moving || DestX != old.DestX || DestZ != old.DestZ || Speed != old.Speed) mask |= UnitMove;
                if (Carrier != old.Carrier) mask |= UnitCarrier;
                if (Load != old.Load || LoadKind != old.LoadKind) mask |= UnitLoad;
                if (Stance != old.Stance || Shape != old.Shape) mask |= UnitStance;
                return mask;
            }

            public void Write(BinaryWriter writer, byte mask)
            {
                writer.Write(Id);
                writer.Write(mask);
                if ((mask & Fresh) != 0) { writer.Write(Kind); writer.Write(Team); writer.Write(Yaw); }
                if ((mask & UnitPosition) != 0) { writer.Write(X); writer.Write(Z); }
                if ((mask & UnitHealth) != 0) writer.Write(Health);
                if ((mask & UnitMove) != 0) { writer.Write(Moving); writer.Write(DestX); writer.Write(DestZ); writer.Write(Speed); }
                if ((mask & UnitCarrier) != 0) writer.Write(Carrier);
                if ((mask & UnitLoad) != 0) { writer.Write(Load); writer.Write(LoadKind); }
                if ((mask & UnitStance) != 0) { writer.Write(Stance); writer.Write(Shape); }
            }

            public void Read(BinaryReader reader, byte mask)
            {
                if ((mask & Fresh) != 0) { Kind = reader.ReadByte(); Team = reader.ReadByte(); Yaw = reader.ReadByte(); }
                if ((mask & UnitPosition) != 0) { X = reader.ReadUInt16(); Z = reader.ReadUInt16(); }
                if ((mask & UnitHealth) != 0) Health = reader.ReadUInt16();
                if ((mask & UnitMove) != 0) { Moving = reader.ReadBoolean(); DestX = reader.ReadUInt16(); DestZ = reader.ReadUInt16(); Speed = reader.ReadUInt16(); }
                if ((mask & UnitCarrier) != 0) Carrier = reader.ReadInt32();
                if ((mask & UnitLoad) != 0) { Load = reader.ReadUInt16(); LoadKind = reader.ReadByte(); }
                if ((mask & UnitStance) != 0) { Stance = reader.ReadByte(); Shape = reader.ReadByte(); }
            }

            // The facing is only sent with a new unit and is left out
            public uint Hash()
            {
                uint h = 2166136261u;
                h = Mix(h, (uint)Id); h = Mix(h, Kind); h = Mix(h, Team); h = Mix(h, X); h = Mix(h, Z); h = Mix(h, Health);
                h = Mix(h, Moving ? 1u : 0u); h = Mix(h, DestX); h = Mix(h, DestZ); h = Mix(h, Speed); h = Mix(h, (uint)Carrier);
                h = Mix(h, Load); h = Mix(h, LoadKind); h = Mix(h, Stance); h = Mix(h, Shape);
                return h;
            }
        }

        struct BuildingState
        {
            public int Id;
            public byte Kind, Team;
            public float X, Z, Yaw;
            public ushort Progress, Health, Training;
            public bool Demolishing;
            public byte[] Queue;

            public byte Changes(in BuildingState old)
            {
                byte mask = 0;
                if (Progress != old.Progress) mask |= BuildingProgress;
                if (Health != old.Health) mask |= BuildingHealth;
                if (Demolishing != old.Demolishing) mask |= BuildingDemolish;
                if (Training != old.Training || !Same(Queue, old.Queue)) mask |= BuildingQueue;
                return mask;
            }

            public void Write(BinaryWriter writer, byte mask)
            {
                writer.Write(Id);
                writer.Write(mask);
                if ((mask & Fresh) != 0) { writer.Write(Kind); writer.Write(Team); writer.Write(X); writer.Write(Z); writer.Write(Yaw); }
                if ((mask & BuildingProgress) != 0) writer.Write(Progress);
                if ((mask & BuildingHealth) != 0) writer.Write(Health);
                if ((mask & BuildingDemolish) != 0) writer.Write(Demolishing);
                if ((mask & BuildingQueue) != 0)
                {
                    writer.Write(Training);
                    writer.Write((byte)Queue.Length);
                    writer.Write(Queue);
                }
            }

            public void Read(BinaryReader reader, byte mask)
            {
                if ((mask & Fresh) != 0)
                {
                    Kind = reader.ReadByte(); Team = reader.ReadByte();
                    X = reader.ReadSingle(); Z = reader.ReadSingle(); Yaw = reader.ReadSingle();
                    Queue = Array.Empty<byte>();
                }
                if ((mask & BuildingProgress) != 0) Progress = reader.ReadUInt16();
                if ((mask & BuildingHealth) != 0) Health = reader.ReadUInt16();
                if ((mask & BuildingDemolish) != 0) Demolishing = reader.ReadBoolean();
                if ((mask & BuildingQueue) != 0)
                {
                    Training = reader.ReadUInt16();
                    Queue = reader.ReadBytes(reader.ReadByte());
                }
            }

            // Place and facing never change and are left out
            public uint Hash()
            {
                uint h = 2166136261u;
                h = Mix(h, (uint)Id); h = Mix(h, Kind); h = Mix(h, Team); h = Mix(h, Progress); h = Mix(h, Health); h = Mix(h, Training);
                h = Mix(h, Demolishing ? 1u : 0u);
                if (Queue != null) foreach (byte kind in Queue) h = Mix(h, kind);
                return h;
            }
        }

        /// <summary>The state as the host last sent it, or as a guest last received it.</summary>
        sealed class WorldCopy
        {
            public bool Valid;
            public int Tick = -1;
            public readonly Dictionary<int, UnitState> Units = new Dictionary<int, UnitState>();
            public readonly Dictionary<int, BuildingState> Buildings = new Dictionary<int, BuildingState>();
            public int[] Nodes = Array.Empty<int>();
            public bool[] Defeated = Array.Empty<bool>();
            public int[] Stocks = Array.Empty<int>();
            public byte[][] Research = Array.Empty<byte[]>();
            public byte[] Diplomacy = Array.Empty<byte>();

            public void Clear()
            {
                Valid = false;
                Tick = -1;
                Units.Clear();
                Buildings.Clear();
            }

            public void Size(int colonies, int nodes)
            {
                if (Defeated.Length != colonies)
                {
                    Defeated = new bool[colonies];
                    Stocks = new int[colonies * Cost.Kinds];
                    Research = new byte[colonies][];
                    for (int i = 0; i < colonies; i++) Research[i] = Array.Empty<byte>();
                }
                if (Nodes.Length != nodes) Nodes = new int[nodes];
            }

            /// <summary>The same on host and guest when both hold the same state; the order of things does not matter.</summary>
            public uint Hash()
            {
                uint sum = 0;
                unchecked
                {
                    foreach (UnitState unit in Units.Values) sum += unit.Hash();
                    foreach (BuildingState building in Buildings.Values) sum += building.Hash() * 31u;
                    uint h = 2166136261u;
                    foreach (int amount in Nodes) h = Mix(h, (uint)amount);
                    for (int i = 0; i < Defeated.Length; i++) h = Mix(h, Defeated[i] ? 1u : 0u);
                    foreach (int stock in Stocks) h = Mix(h, (uint)stock);
                    foreach (byte[] research in Research) foreach (byte b in research) h = Mix(h, b);
                    foreach (byte b in Diplomacy) h = Mix(h, b);
                    sum += h * 17u;
                }
                return sum;
            }
        }

        static uint Mix(uint h, uint value)
        {
            unchecked
            {
                h ^= value;
                h *= 16777619u;
                h ^= h >> 15;
                return h;
            }
        }

        static bool Same(byte[] a, byte[] b)
        {
            if (a == b) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static ushort Encode(float value) => (ushort)Mathf.Clamp(Mathf.RoundToInt((value + PositionRange) / (2f * PositionRange) * 65535f), 0, 65535);

        static float Decode(ushort value) => value / 65535f * 2f * PositionRange - PositionRange;

        static int IdOf(ITarget target) => target is Unit unit ? unit.NetId : target is Building building ? building.NetId : -1;

        // ---- Measurements and checks ----

        /// <summary>Host: bytes of world state handed to the guests, all together.</summary>
        public long SnapshotBytes { get; private set; }

        /// <summary>Host: whole states and changes sent; guest: received.</summary>
        public int WholeStates { get; private set; }
        public int ChangeSets { get; private set; }

        /// <summary>Guest: times its copy came out different from the host's checksum.</summary>
        public int StateMismatches { get; private set; }

        /// <summary>Host: guests that asked for the whole state again.</summary>
        public int ResyncsAsked { get; private set; }

        // ---- Host ----

        WorldCopy sent = new WorldCopy();
        WorldCopy now = new WorldCopy();
        int tick;

        void SendSnapshot()
        {
            List<NetPeer> ready = ReadyPeers();
            if (ready.Count == 0) return;
            SnapshotsSent++;
            tick++;
            Capture(now);
            uint hash = now.Hash();
            byte[] whole = null, changes = null;
            foreach (NetPeer peer in ready)
            {
                // The last one has not gone out yet: this guest is slower than the game. It skips one and then
                // gets the whole state, instead of a queue of changes that grows and grows
                if (peer.SnapshotWaiting)
                {
                    peer.SkippedSnapshots++;
                    peer.SnapshotTick = -1;
                    continue;
                }
                bool chained = sent.Valid && peer.SnapshotTick == tick - 1;
                byte[] data = chained ? (changes ??= Pack(false, hash)) : (whole ??= Pack(true, hash));
                session.SendPacked(peer, data);
                peer.SnapshotTick = tick;
                SnapshotBytes += data.Length;
                if (chained) ChangeSets++;
                else WholeStates++;
                LargestSnapshot = Mathf.Max(LargestSnapshot, data.Length);
            }
            Swap();
        }

        /// <summary>The host's world in the numbers that go over the network.</summary>
        void Capture(WorldCopy copy)
        {
            copy.Units.Clear();
            copy.Buildings.Clear();
            copy.Size(game.Colonies.Count, game.Buildings.Nodes.Count);
            for (int i = 0; i < game.Colonies.Count; i++)
            {
                Colony colony = game.Colonies[i];
                copy.Defeated[i] = colony.Defeated;
                for (int k = 0; k < Cost.Kinds; k++) copy.Stocks[i * Cost.Kinds + k] = colony.Stock((ResourceKind)k);
                colony.Research.Export(out int[] finished, out float[] shares, out int[] waiting);
                copy.Research[i] = ResearchBytes(finished, shares, waiting);
            }
            copy.Diplomacy = DiplomacyBytes();
            IReadOnlyList<ResourceNode> nodes = game.Buildings.Nodes;
            for (int i = 0; i < nodes.Count; i++) copy.Nodes[i] = nodes[i] != null ? nodes[i].Amount : 0;
            foreach (Unit unit in game.Units.Units)
            {
                if (unit == null || !unit.Alive) continue;
                Vector3 position = unit.Position, destination = unit.Destination;
                copy.Units[unit.NetId] = new UnitState
                {
                    Id = unit.NetId,
                    Kind = (byte)unit.Type.Kind,
                    Team = (byte)unit.Owner.Team,
                    Yaw = (byte)(Mathf.RoundToInt(Mathf.Repeat(unit.transform.eulerAngles.y, 360f) / 360f * 256f) & 255),
                    X = Encode(position.x),
                    Z = Encode(position.z),
                    Health = Mathf.FloatToHalf(unit.RawHealth),
                    Moving = unit.IsMoving,
                    DestX = Encode(destination.x),
                    DestZ = Encode(destination.z),
                    Speed = Mathf.FloatToHalf(unit.OrderedSpeed),
                    Carrier = IdOf(unit.Inside),
                    Load = (ushort)Mathf.Clamp(unit.Worker != null ? unit.Worker.Load : 0, 0, 65535),
                    LoadKind = (byte)(unit.Worker != null ? unit.Worker.LoadKind : 0),
                    Stance = (byte)(unit.Fighter != null ? unit.Fighter.Stance : 0),
                    Shape = (byte)unit.Shape,
                };
            }
            foreach (Building building in game.Buildings.All)
            {
                if (building == null || !building.Alive) continue;
                var queue = new byte[Mathf.Min(building.Queue.Count, 255)];
                for (int i = 0; i < queue.Length; i++) queue[i] = (byte)building.Queue[i];
                // Only a finished building says 1: rounding must not finish it early on the guests
                float progress = Mathf.Clamp01(building.Progress);
                Vector3 position = building.Position;
                copy.Buildings[building.NetId] = new BuildingState
                {
                    Id = building.NetId,
                    Kind = (byte)building.Type.Kind,
                    Team = (byte)building.Colony.Team,
                    X = position.x,
                    Z = position.z,
                    Yaw = building.transform.eulerAngles.y,
                    Progress = progress >= 1f ? (ushort)65535 : (ushort)Mathf.Min(65534, Mathf.RoundToInt(progress * 65535f)),
                    Health = Mathf.FloatToHalf(building.Health),
                    Training = Mathf.FloatToHalf(building.TrainingProgress),
                    Demolishing = building.Demolishing,
                    Queue = queue,
                };
            }
            copy.Valid = true;
            copy.Tick = tick;
        }

        /// <summary>What was captured now is what the guests have from here on; the old copy is filled anew next time.</summary>
        void Swap() => (sent, now) = (now, sent);

        /// <summary>The whole state, or the changes since the last tick.</summary>
        byte[] Pack(bool whole, uint hash) => NetSession.Packed(whole ? NetMessage.Snapshot : NetMessage.Delta, writer =>
        {
            writer.Write(tick);
            if (!whole) writer.Write(tick - 1);
            writer.Write(hash);
            writer.Write(game.Match.Clock);
            writer.Write(DayCycle.Time);
            writer.Write(WaitingForGuest || game.Paused ? 0f : Time.timeScale);
            writer.Write(lossNotice ?? waitNotice ?? "");

            int colonies = now.Defeated.Length;
            writer.Write(colonies);
            for (int i = 0; i < colonies; i++)
            {
                writer.Write(now.Defeated[i]);
                for (int k = 0; k < Cost.Kinds; k++) writer.Write(now.Stocks[i * Cost.Kinds + k]);
                bool research = whole || i >= sent.Research.Length || !Same(now.Research[i], sent.Research[i]);
                writer.Write(research);
                if (research)
                {
                    writer.Write(now.Research[i].Length);
                    writer.Write(now.Research[i]);
                }
            }
            bool diplomacy = whole || !Same(now.Diplomacy, sent.Diplomacy);
            writer.Write(diplomacy);
            if (diplomacy)
            {
                writer.Write(now.Diplomacy.Length);
                writer.Write(now.Diplomacy);
            }

            writer.Write(now.Nodes.Length);
            if (whole) foreach (int amount in now.Nodes) writer.Write(amount);
            else
            {
                int changed = 0;
                for (int i = 0; i < now.Nodes.Length; i++) if (i >= sent.Nodes.Length || now.Nodes[i] != sent.Nodes[i]) changed++;
                writer.Write(changed);
                for (int i = 0; i < now.Nodes.Length; i++)
                {
                    if (i < sent.Nodes.Length && now.Nodes[i] == sent.Nodes[i]) continue;
                    writer.Write(i);
                    writer.Write(now.Nodes[i]);
                }
            }

            WriteUnits(writer, whole);
            WriteBuildings(writer, whole);
        });

        void WriteUnits(BinaryWriter writer, bool whole)
        {
            long countAt = writer.BaseStream.Position;
            writer.Write(0);
            int count = 0;
            foreach (UnitState unit in now.Units.Values)
            {
                byte mask = UnitAll;
                if (!whole && sent.Units.TryGetValue(unit.Id, out UnitState old)) mask = unit.Changes(old);
                if (mask == 0) continue;
                unit.Write(writer, mask);
                count++;
            }
            Patch(writer, countAt, count);
            countAt = writer.BaseStream.Position;
            writer.Write(0);
            count = 0;
            if (!whole)
            {
                foreach (int id in sent.Units.Keys)
                {
                    if (now.Units.ContainsKey(id)) continue;
                    writer.Write(id);
                    count++;
                }
            }
            Patch(writer, countAt, count);
        }

        void WriteBuildings(BinaryWriter writer, bool whole)
        {
            long countAt = writer.BaseStream.Position;
            writer.Write(0);
            int count = 0;
            foreach (BuildingState building in now.Buildings.Values)
            {
                byte mask = BuildingAll;
                if (!whole && sent.Buildings.TryGetValue(building.Id, out BuildingState old)) mask = building.Changes(old);
                if (mask == 0) continue;
                building.Write(writer, mask);
                count++;
            }
            Patch(writer, countAt, count);
            countAt = writer.BaseStream.Position;
            writer.Write(0);
            count = 0;
            if (!whole)
            {
                foreach (int id in sent.Buildings.Keys)
                {
                    if (now.Buildings.ContainsKey(id)) continue;
                    writer.Write(id);
                    count++;
                }
            }
            Patch(writer, countAt, count);
        }

        /// <summary>Writes a count in front of the entries once it is known.</summary>
        static void Patch(BinaryWriter writer, long at, int count)
        {
            writer.Flush();
            long end = writer.BaseStream.Position;
            writer.BaseStream.Position = at;
            writer.Write(count);
            writer.Flush();
            writer.BaseStream.Position = end;
        }

        static byte[] ResearchBytes(int[] finished, float[] shares, int[] waiting)
        {
            using var buffer = new MemoryStream();
            using (var writer = new BinaryWriter(buffer))
            {
                writer.Write(finished.Length);
                foreach (int value in finished) writer.Write(value);
                writer.Write(shares.Length);
                foreach (float share in shares) writer.Write(share);
                writer.Write(waiting.Length);
                foreach (int value in waiting) writer.Write(value);
            }
            return buffer.ToArray();
        }

        static byte[] DiplomacyBytes()
        {
            using var buffer = new MemoryStream();
            using (var writer = new BinaryWriter(buffer)) MarsGame.Diplomacy.Write(writer);
            return buffer.ToArray();
        }

        /// <summary>Host: a guest found its copy different and wants the whole state with the next tick.</summary>
        void OnResyncAsked(NetPeer peer)
        {
            ResyncsAsked++;
            peer.SnapshotTick = -1;
        }

        // ---- Guest ----

        readonly WorldCopy mirror = new WorldCopy();
        float askedForWholeAt = -100f;
        readonly List<(Unit unit, int carrier, Vector3 at)> inside = new List<(Unit, int, Vector3)>();
        readonly List<UnitKind> queueKinds = new List<UnitKind>();

        void ApplySnapshot(BinaryReader reader, bool whole)
        {
            NetSession.Applying = true;
            try
            {
                if (Read(reader, whole)) Follow();
            }
            catch (Exception error)
            {
                // A copy that could not be read to the end is not to be trusted
                mirror.Valid = false;
                AskForWholeState();
                Debug.LogWarning($"[Mars] LAN: state message not readable ({error.Message}), asking for the whole state");
            }
            finally { NetSession.Applying = false; }
            SnapshotsApplied++;
            if (lossNotice != null && lossNotice.StartsWith("Connect")) lossNotice = null;
        }

        void AskForWholeState()
        {
            // Once, and again after a while if nothing came
            if (Time.unscaledTime - askedForWholeAt < 2f) return;
            askedForWholeAt = Time.unscaledTime;
            session.Send(NetMessage.Resync, null);
        }

        /// <summary>Reads one message into the mirror; false when it does not fit the mirror.</summary>
        bool Read(BinaryReader reader, bool whole)
        {
            int newTick = reader.ReadInt32();
            int baseTick = whole ? -1 : reader.ReadInt32();
            uint hash = reader.ReadUInt32();
            if (!whole && (!mirror.Valid || baseTick != mirror.Tick))
            {
                AskForWholeState();
                return false;
            }
            float clock = reader.ReadSingle();
            float daytime = reader.ReadSingle();
            float speed = reader.ReadSingle();
            string notice = reader.ReadString();
            hostNotice = notice.Length > 0 ? notice : null;
            game.Match.SetClock(clock);
            DayCycle.SetForTest(daytime);
            if (!game.Paused) Time.timeScale = speed;

            if (whole)
            {
                mirror.Clear();
                askedForWholeAt = -100f;
                WholeStates++;
            }
            else ChangeSets++;

            int colonies = reader.ReadInt32();
            if (colonies != game.Colonies.Count) throw new InvalidDataException($"{colonies} colonies");
            mirror.Size(colonies, mirror.Nodes.Length);
            for (int team = 0; team < colonies; team++)
            {
                Colony colony = game.Colonies[team];
                mirror.Defeated[team] = colony.Defeated = reader.ReadBoolean();
                for (int k = 0; k < Cost.Kinds; k++) mirror.Stocks[team * Cost.Kinds + k] = reader.ReadInt32();
                colony.NetStock(mirror.Stocks[team * Cost.Kinds], mirror.Stocks[team * Cost.Kinds + 1], mirror.Stocks[team * Cost.Kinds + 2]);
                if (!reader.ReadBoolean()) continue;
                byte[] research = reader.ReadBytes(NetSession.ReadCount(reader, 1));
                mirror.Research[team] = research;
                using var book = new BinaryReader(new MemoryStream(research));
                int[] finished = ReadInts(book);
                var shares = new float[NetSession.ReadCount(book, 4)];
                for (int i = 0; i < shares.Length; i++) shares[i] = book.ReadSingle();
                int[] waiting = ReadInts(book);
                colony.Research.Import(finished, shares, waiting);
            }
            if (reader.ReadBoolean())
            {
                mirror.Diplomacy = reader.ReadBytes(NetSession.ReadCount(reader, 1));
                using var alliances = new BinaryReader(new MemoryStream(mirror.Diplomacy));
                MarsGame.Diplomacy.Read(alliances);
            }

            int nodeCount = whole ? NetSession.ReadCount(reader, 4) : reader.ReadInt32();
            if (whole && nodeCount != mirror.Nodes.Length) mirror.Nodes = new int[nodeCount];
            if (nodeCount != mirror.Nodes.Length) throw new InvalidDataException($"{nodeCount} deposits");
            if (whole) for (int i = 0; i < nodeCount; i++) mirror.Nodes[i] = reader.ReadInt32();
            else
            {
                int changed = NetSession.ReadCount(reader, 8);
                for (int c = 0; c < changed; c++)
                {
                    int index = reader.ReadInt32();
                    int amount = reader.ReadInt32();
                    if (index < 0 || index >= nodeCount) throw new InvalidDataException($"deposit {index}");
                    mirror.Nodes[index] = amount;
                }
            }

            int units = NetSession.ReadCount(reader, 5);
            for (int i = 0; i < units; i++)
            {
                int id = reader.ReadInt32();
                byte mask = reader.ReadByte();
                UnitState unit;
                if ((mask & Fresh) != 0) unit = new UnitState { Id = id };
                else if (!mirror.Units.TryGetValue(id, out unit)) throw new InvalidDataException($"unknown unit {id}");
                unit.Read(reader, mask);
                mirror.Units[id] = unit;
            }
            int gone = NetSession.ReadCount(reader, 4);
            for (int i = 0; i < gone; i++) mirror.Units.Remove(reader.ReadInt32());

            int buildings = NetSession.ReadCount(reader, 5);
            for (int i = 0; i < buildings; i++)
            {
                int id = reader.ReadInt32();
                byte mask = reader.ReadByte();
                BuildingState building;
                if ((mask & Fresh) != 0) building = new BuildingState { Id = id };
                else if (!mirror.Buildings.TryGetValue(id, out building)) throw new InvalidDataException($"unknown building {id}");
                building.Read(reader, mask);
                mirror.Buildings[id] = building;
            }
            gone = NetSession.ReadCount(reader, 4);
            for (int i = 0; i < gone; i++) mirror.Buildings.Remove(reader.ReadInt32());

            mirror.Tick = newTick;
            mirror.Valid = true;
            if (mirror.Hash() != hash)
            {
                // Something went wrong on the way: the world still follows what arrived, the whole state comes next
                StateMismatches++;
                mirror.Valid = false;
                AskForWholeState();
                Debug.LogWarning($"[Mars] LAN: state checksum differs at tick {newTick}, asking for the whole state");
            }
            return true;
        }

        /// <summary>The guest's world follows the mirror: new things appear, the rest follows, the missing ones go.</summary>
        void Follow()
        {
            IReadOnlyList<ResourceNode> nodes = game.Buildings.Nodes;
            for (int i = 0; i < mirror.Nodes.Length && i < nodes.Count; i++)
            {
                ResourceNode node = nodes[i];
                if (node != null) node.NetAmount(mirror.Nodes[i]);
            }

            inside.Clear();
            foreach (UnitState state in mirror.Units.Values)
            {
                var position = game.Map.OnGround(Decode(state.X), Decode(state.Z));
                Unit unit = NetIds.Unit(state.Id);
                if (unit == null)
                {
                    NetIds.Forced = state.Id;
                    unit = game.Units.Spawn((UnitKind)state.Kind, position, state.Yaw * 360f / 256f, TeamColony(state.Team));
                }
                if (unit == null || !unit.Alive) continue;
                float health = Mathf.HalfToFloat(state.Health);
                unit.NetFollow(position, health, state.Moving, game.Map.OnGround(Decode(state.DestX), Decode(state.DestZ)), Mathf.HalfToFloat(state.Speed));
                unit.Worker?.NetLoad(state.Load, (ResourceKind)state.LoadKind);
                if (unit.Fighter != null && !unit.Owner.IsPlayer) unit.Fighter.Stance = (Stance)state.Stance;
                unit.Shape = (FormationShape)state.Shape;
                inside.Add((unit, state.Carrier, position));
                lastUnitHealth[state.Id] = health / Mathf.Max(1f, unit.MaxHealth);
            }

            foreach (BuildingState state in mirror.Buildings.Values)
            {
                Building building = NetIds.Building(state.Id);
                float progress = state.Progress / 65535f;
                if (building == null)
                {
                    NetIds.Forced = state.Id;
                    building = game.Buildings.Create(BuildingType.Get((BuildingKind)state.Kind), game.Map.OnGround(state.X, state.Z), state.Yaw, progress >= 1f, TeamColony(state.Team));
                }
                if (building == null) continue;
                queueKinds.Clear();
                if (state.Queue != null) foreach (byte kind in state.Queue) queueKinds.Add((UnitKind)kind);
                float health = Mathf.HalfToFloat(state.Health);
                building.NetFollow(progress, health, state.Demolishing, queueKinds, Mathf.HalfToFloat(state.Training));
                lastBuildingHealth[state.Id] = health / Mathf.Max(1f, building.MaxHealth);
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
                if (unit == null || !unit.Alive || mirror.Units.ContainsKey(unit.NetId)) continue;
                // Healthy units that vanish were packed up or retired; the others fell, and so does all of a colony that is out
                bool quietly = (!lastUnitHealth.TryGetValue(unit.NetId, out float share) || share > 0.5f) && !unit.Owner.Defeated;
                unit.NetDie(quietly);
                // A quiet end leaves no death behind to take the unit off the list: without this the list kept destroyed units
                if (quietly) game.Units.Forget(unit);
            }
            foreach (Building building in new List<Building>(game.Buildings.All))
            {
                if (building == null || !building.Alive || mirror.Buildings.ContainsKey(building.NetId)) continue;
                bool quietly = (!lastBuildingHealth.TryGetValue(building.NetId, out float share) || share > 0.35f) && !building.Colony.Defeated;
                if (quietly) game.Buildings.Remove(building, 0f);
                else building.Hit(building.Health + building.MaxHealth, null, building.Position);
            }
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
        /// <summary>
        /// Tests: the guest's copy goes wrong on purpose, as a lost change would leave it. The owner of a building
        /// counts only when it appears, so no later change puts this right by chance.
        /// </summary>
        public void SpoilMirrorForTest()
        {
            foreach (int id in mirror.Buildings.Keys)
            {
                BuildingState building = mirror.Buildings[id];
                building.Team ^= 0x40;
                mirror.Buildings[id] = building;
                return;
            }
        }
#endif

        static int[] ReadInts(BinaryReader reader)
        {
            var values = new int[NetSession.ReadCount(reader, 4)];
            for (int i = 0; i < values.Length; i++) values[i] = reader.ReadInt32();
            return values;
        }
    }
}
