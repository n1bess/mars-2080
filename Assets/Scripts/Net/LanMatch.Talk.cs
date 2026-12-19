using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace MarsGame
{
    /// <summary>A chat line or a map ping as it reaches the player on this computer (stage 11).</summary>
    public readonly struct TalkLine
    {
        public readonly Colony From;
        public readonly bool All;
        public readonly string Text;
        public readonly Vector3? Place;

        public TalkLine(Colony from, bool all, string text, Vector3? place)
        {
            From = from;
            All = all;
            Text = text;
            Place = place;
        }
    }

    /// <summary>
    /// Chat and map pings in a LAN match (stage 11). Everything goes through the host: it cleans the text, drops floods
    /// and decides who hears it. Lines to the allies and pings reach the sender's allies, lines to all everyone.
    /// Players who are out see the whole map, so they talk only among themselves and cannot ping.
    /// </summary>
    public sealed partial class LanMatch
    {
        public const int ChatLength = 100;

        // At most this many lines and pings per guest within the window; more are dropped
        const int TalkBurst = 6;
        const float TalkWindow = 8f;

        /// <summary>A chat line or a ping for the player on this computer.</summary>
        public static event Action<TalkLine> Heard;

        readonly Dictionary<int, Queue<float>> talkTimes = new Dictionary<int, Queue<float>>();

        /// <summary>Tests: lines and pings the host dropped as a flood.</summary>
        public int TalkDropped { get; private set; }

        public bool CanTalk => session != null && game.Match.State == MatchState.Running;

        public bool CanMark => CanTalk && !game.Colony.Defeated;

        /// <summary>Sends a chat line from this computer: to the allies, or with all set to everyone.</summary>
        public void Say(string text, bool all)
        {
            if (!CanTalk) return;
            text = CleanChat(text);
            if (text.Length == 0) return;
            if (NetSession.IsHost) Deliver(game.Colony, all, text, null);
            else session.Send(NetMessage.Chat, writer => { writer.Write(all); writer.Write(text); });
        }

        /// <summary>Marks a place for the allies of the player on this computer.</summary>
        public void Mark(Vector3 place)
        {
            if (!CanMark) return;
            if (NetSession.IsHost) Deliver(game.Colony, false, "", OnMap(place.x, place.z));
            else session.Send(NetMessage.Mark, writer => { writer.Write(place.x); writer.Write(place.z); });
        }

        /// <summary>
        /// One line of plain text: no control or formatting characters, runs of spaces as one, at most
        /// <see cref="ChatLength"/> characters. Labels show it without markup, so tags stay visible as typed.
        /// </summary>
        public static string CleanChat(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var clean = new StringBuilder(Math.Min(text.Length, ChatLength));
            bool space = false;
            foreach (char c in text)
            {
                if (clean.Length >= ChatLength) break;
                if (char.IsWhiteSpace(c) || char.IsControl(c))
                {
                    space = clean.Length > 0;
                    continue;
                }
                // Invisible marks (zero-width, text direction) and halves of characters the font cannot show anyway
                if (char.IsSurrogate(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format) continue;
                if (space)
                {
                    clean.Append(' ');
                    space = false;
                    if (clean.Length >= ChatLength) break;
                }
                clean.Append(c);
            }
            return clean.ToString();
        }

        /// <summary>Who hears a line or a ping of another player.</summary>
        public static bool Hears(Colony from, Colony to, bool all, bool mark)
        {
            if (from == null || to == null) return false;
            // Players who are out see everything: they talk only with each other
            if (from.Defeated) return !mark && to.Defeated;
            return (all && !mark) || Diplomacy.Allied(from, to);
        }

        // ---- Host ----

        void HostHearsChat(BinaryReader reader, NetPeer peer)
        {
            bool all = reader.ReadBoolean();
            string text = CleanChat(reader.ReadString());
            Colony from = ColonyOfSeat(peer.Seat);
            if (from == null || text.Length == 0 || takenOver.Contains(peer.Seat) || Flooding(peer.Seat)) return;
            Deliver(from, all, text, null);
        }

        void HostHearsMark(BinaryReader reader, NetPeer peer)
        {
            float x = reader.ReadSingle(), z = reader.ReadSingle();
            Colony from = ColonyOfSeat(peer.Seat);
            if (from == null || from.Defeated || takenOver.Contains(peer.Seat) || !float.IsFinite(x) || !float.IsFinite(z) || Flooding(peer.Seat)) return;
            Deliver(from, false, "", OnMap(x, z));
        }

        bool Flooding(int seat)
        {
            if (!talkTimes.TryGetValue(seat, out Queue<float> times)) talkTimes[seat] = times = new Queue<float>();
            float now = Time.unscaledTime;
            while (times.Count > 0 && now - times.Peek() > TalkWindow) times.Dequeue();
            if (times.Count >= TalkBurst)
            {
                TalkDropped++;
                return true;
            }
            times.Enqueue(now);
            return false;
        }

        /// <summary>Host: hands a line or a ping to everyone who hears it, this computer included.</summary>
        void Deliver(Colony from, bool all, string text, Vector3? place)
        {
            int team = from.Team;
            foreach (Colony to in game.Colonies)
            {
                if (!Hears(from, to, all, place.HasValue)) continue;
                if (to == game.Colony)
                {
                    Heard?.Invoke(new TalkLine(from, all, text, place));
                    continue;
                }
                NetPeer peer = LanLobby.PeerAt(to.Seat);
                if (peer == null || !peer.Ready || takenOver.Contains(to.Seat)) continue;
                if (place.HasValue)
                {
                    Vector3 at = place.Value;
                    session.SendTo(peer, NetMessage.Mark, writer => { writer.Write(team); writer.Write(at.x); writer.Write(at.z); });
                }
                else session.SendTo(peer, NetMessage.Chat, writer => { writer.Write(team); writer.Write(all); writer.Write(text); });
            }
        }

        // ---- Guest ----

        void GuestHearsChat(BinaryReader reader)
        {
            int team = reader.ReadInt32();
            bool all = reader.ReadBoolean();
            string text = CleanChat(reader.ReadString());
            if (team < 0 || team >= game.Colonies.Count || text.Length == 0) return;
            Heard?.Invoke(new TalkLine(game.Colonies[team], all, text, null));
        }

        void GuestHearsMark(BinaryReader reader)
        {
            int team = reader.ReadInt32();
            float x = reader.ReadSingle(), z = reader.ReadSingle();
            if (team < 0 || team >= game.Colonies.Count || !float.IsFinite(x) || !float.IsFinite(z)) return;
            Heard?.Invoke(new TalkLine(game.Colonies[team], false, "", OnMap(x, z)));
        }

        Vector3 OnMap(float x, float z) => game.Map.OnGround(MapData.ClampToPlayArea(new Vector3(x, 0f, z)));
    }
}
