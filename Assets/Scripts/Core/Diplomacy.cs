using System;
using System.Collections.Generic;
using System.IO;

namespace MarsGame
{
    /// <summary>
    /// Who is allied with whom (stage 9). Allies never attack each other, share their view and win together.
    /// Teams set before the match start as alliances; during the match an alliance is offered and accepted,
    /// and ending one gives both sides a warning first, so nobody is attacked by surprise.
    /// </summary>
    public static class Diplomacy
    {
        public const float OfferSeconds = 60f;
        public const float EndSeconds = 30f;
        const int Max = MatchSettings.MaxSeats;

        static readonly List<Colony> players = new List<Colony>();
        static readonly bool[,] allied = new bool[Max, Max];
        static readonly float[,] offers = new float[Max, Max];
        static readonly float[,] ending = new float[Max, Max];

        public static IReadOnlyList<Colony> Players => players;

        /// <summary>An alliance was made, ended, offered or declined.</summary>
        public static event Action Changed;

        public static void Reset(IEnumerable<Colony> colonies)
        {
            players.Clear();
            players.AddRange(colonies);
            Array.Clear(allied, 0, allied.Length);
            Array.Clear(offers, 0, offers.Length);
            Array.Clear(ending, 0, ending.Length);
        }

        /// <summary>Same colony, or allied. A missing owner counts as no ally.</summary>
        public static bool Allied(Colony a, Colony b) => a == b || (a != null && b != null && allied[a.Team, b.Team]);

        public static bool Hostile(Colony a, Colony b) => !Allied(a, b);

        /// <summary>The player on this computer.</summary>
        public static Colony Local => players.Find(colony => colony.IsPlayer);

        public static bool HostileToPlayer(Colony colony) => Hostile(colony, Local);

        /// <summary>The teams whose sight a colony shares: its own and its allies', as a bit mask.</summary>
        public static int SightMask(Colony viewer)
        {
            int mask = 1 << viewer.Team;
            foreach (Colony other in players)
            {
                if (allied[viewer.Team, other.Team]) mask |= 1 << other.Team;
            }
            return mask;
        }

        /// <summary>The colony and all its allies still in the match.</summary>
        public static List<Colony> SideOf(Colony colony)
        {
            var side = new List<Colony>();
            foreach (Colony other in players)
            {
                if (Allied(colony, other) && !other.Defeated) side.Add(other);
            }
            if (!side.Contains(colony)) side.Insert(0, colony);
            return side;
        }

        /// <summary>Allies from the start, by team number; no warnings, no messages.</summary>
        public static void SetTeam(Colony a, Colony b)
        {
            if (a == b) return;
            allied[a.Team, b.Team] = allied[b.Team, a.Team] = true;
        }

        public static bool Offered(Colony from, Colony to) => offers[from.Team, to.Team] > 0f;

        public static float OfferLeft(Colony from, Colony to) => offers[from.Team, to.Team];

        /// <summary>Seconds until a cancelled alliance ends, or 0.</summary>
        public static float EndingIn(Colony a, Colony b) => ending[a.Team, b.Team];

        /// <summary>
        /// Why an alliance cannot be offered right now, or null. An alliance that would leave nobody to fight
        /// is not possible: someone must still stand in the way of a victory.
        /// </summary>
        public static string WhyNotOffer(Colony from, Colony to)
        {
            if (from == to || from.Defeated || to.Defeated) return "Not possible";
            if (Allied(from, to)) return EndingIn(from, to) > 0f ? "The alliance is ending" : "Already allied";
            if (Offered(from, to)) return "Offer sent";
            allied[from.Team, to.Team] = allied[to.Team, from.Team] = true;
            bool anyoneLeft = AnyHostilePair();
            allied[from.Team, to.Team] = allied[to.Team, from.Team] = false;
            return anyoneLeft ? null : "Nobody would be left to fight";
        }

        static bool AnyHostilePair()
        {
            foreach (Colony a in players)
            {
                foreach (Colony b in players)
                {
                    if (!a.Defeated && !b.Defeated && Hostile(a, b)) return true;
                }
            }
            return false;
        }

        public static bool Offer(Colony from, Colony to)
        {
            if (WhyNotOffer(from, to) != null) return false;
            // A standing offer the other way is simply accepted
            if (Offered(to, from)) return Accept(from, to);
            offers[from.Team, to.Team] = OfferSeconds;
            from.Notify($"Alliance offered to {to.Name}", AlertKind.Info, null, 0.5f);
            to.Notify($"{from.Name} offers an alliance. Answer in the Diplomacy window (F3)", AlertKind.Info, null, 0.5f);
            Changed?.Invoke();
            return true;
        }

        /// <summary>The offer from "from" to "by" is taken; both are allied at once.</summary>
        public static bool Accept(Colony by, Colony from)
        {
            if (!Offered(from, by)) return false;
            offers[from.Team, by.Team] = offers[by.Team, from.Team] = 0f;
            allied[from.Team, by.Team] = allied[by.Team, from.Team] = true;
            ending[from.Team, by.Team] = ending[by.Team, from.Team] = 0f;
            from.Notify($"{by.Name} accepts the alliance", AlertKind.Info, null, 0.5f);
            by.Notify($"Allied with {from.Name}", AlertKind.Info, null, 0.5f);
            Changed?.Invoke();
            return true;
        }

        public static void Decline(Colony by, Colony from)
        {
            if (!Offered(from, by)) return;
            offers[from.Team, by.Team] = 0f;
            from.Notify($"{by.Name} declines the alliance", AlertKind.Info, null, 0.5f);
            Changed?.Invoke();
        }

        /// <summary>Ends an alliance after a warning to both sides.</summary>
        public static bool End(Colony by, Colony other)
        {
            if (by == other || !allied[by.Team, other.Team] || ending[by.Team, other.Team] > 0f) return false;
            ending[by.Team, other.Team] = ending[other.Team, by.Team] = EndSeconds;
            by.Notify($"Alliance with {other.Name} ends in {EndSeconds:0} seconds", AlertKind.Warning, null, 0.5f);
            other.Notify($"{by.Name} ends the alliance. Hostile in {EndSeconds:0} seconds", AlertKind.Warning, null, 0.5f);
            Changed?.Invoke();
            return true;
        }

        /// <summary>A colony that is out of the match: its open offers lapse; its alliances stay for the shared victory.</summary>
        public static void ClearOffers(Colony colony)
        {
            foreach (Colony other in players)
            {
                offers[colony.Team, other.Team] = offers[other.Team, colony.Team] = 0f;
            }
            Changed?.Invoke();
        }

        /// <summary>LAN host: alliances, offers and warnings for the guests.</summary>
        public static void Write(BinaryWriter writer)
        {
            for (int a = 0; a < Max; a++)
            {
                for (int b = 0; b < Max; b++)
                {
                    writer.Write(allied[a, b]);
                    writer.Write(offers[a, b]);
                    writer.Write(ending[a, b]);
                }
            }
        }

        /// <summary>LAN guest: takes over the host's alliances.</summary>
        public static void Read(BinaryReader reader)
        {
            bool changed = false;
            for (int a = 0; a < Max; a++)
            {
                for (int b = 0; b < Max; b++)
                {
                    bool ally = reader.ReadBoolean();
                    float offer = reader.ReadSingle();
                    changed |= ally != allied[a, b] || (offer > 0f) != (offers[a, b] > 0f);
                    allied[a, b] = ally;
                    offers[a, b] = offer;
                    ending[a, b] = reader.ReadSingle();
                }
            }
            if (changed) Changed?.Invoke();
        }

        /// <summary>Runs the offer and warning clocks; called by the match while it runs.</summary>
        public static void Tick(float dt)
        {
            // On a LAN guest the clocks run on the host and arrive with its state
            if (NetSession.IsGuest) return;
            bool changed = false;
            foreach (Colony a in players)
            {
                foreach (Colony b in players)
                {
                    if (a == b) continue;
                    if (offers[a.Team, b.Team] > 0f)
                    {
                        offers[a.Team, b.Team] -= dt;
                        if (offers[a.Team, b.Team] <= 0f)
                        {
                            offers[a.Team, b.Team] = 0f;
                            a.Notify($"{b.Name} did not answer the alliance offer", AlertKind.Info, null, 0.5f);
                            changed = true;
                        }
                    }
                    // Each pair once: the lower team runs the shared warning clock
                    if (a.Team < b.Team && ending[a.Team, b.Team] > 0f)
                    {
                        float left = ending[a.Team, b.Team] - dt;
                        ending[a.Team, b.Team] = ending[b.Team, a.Team] = Math.Max(0f, left);
                        if (left <= 0f)
                        {
                            allied[a.Team, b.Team] = allied[b.Team, a.Team] = false;
                            a.Notify($"No longer allied with {b.Name}", AlertKind.Warning, null, 0.5f);
                            b.Notify($"No longer allied with {a.Name}", AlertKind.Warning, null, 0.5f);
                            changed = true;
                        }
                    }
                }
            }
            if (changed) Changed?.Invoke();
        }
    }
}
