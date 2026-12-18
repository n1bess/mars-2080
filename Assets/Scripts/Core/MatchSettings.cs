using System;
using UnityEngine;

namespace MarsGame
{
    public enum SeatKind { Closed, Human, Ai }

    /// <summary>One of the eight places at the table: who plays it and with whom (stages 9 and 10).</summary>
    public sealed class Seat
    {
        public SeatKind Kind;
        public Difficulty Difficulty = Difficulty.Normal;

        /// <summary>The AI's personality; null picks one at random when the match starts.</summary>
        public Personality? Personality;

        /// <summary>Null picks one at random when the match starts.</summary>
        public Faction? Faction;

        /// <summary>1 to 8; seats with the same number start as allies.</summary>
        public int Team;

        /// <summary>A LAN player's nickname, already cleaned; empty for AI seats and offline matches.</summary>
        public string Nickname = "";
    }

    public enum Difficulty { Easy, Normal, Hard }

    public enum Personality { Aggressive, Economic, Fortress }

    public enum VictoryPath { Annihilation, Terraforming, IceFields, Score }

    public enum Faction { Tharsis, SolarUnion }

    /// <summary>Choices made on the settings screen before a match. They survive "Play again".</summary>
    public static class MatchSettings
    {
        public const int MaxSeats = 8;

        /// <summary>Seat 0 is the player on this computer; seat 1 the first opponent (AI or the LAN guest).</summary>
        public static readonly Seat[] Seats =
        {
            new Seat { Kind = SeatKind.Human, Team = 1 },
            new Seat { Kind = SeatKind.Ai, Team = 2 },
            new Seat { Kind = SeatKind.Closed, Team = 3 },
            new Seat { Kind = SeatKind.Closed, Team = 4 },
            new Seat { Kind = SeatKind.Closed, Team = 5 },
            new Seat { Kind = SeatKind.Closed, Team = 6 },
            new Seat { Kind = SeatKind.Closed, Team = 7 },
            new Seat { Kind = SeatKind.Closed, Team = 8 },
        };

        public static readonly Color[] SeatColors =
        {
            new Color(0.1f, 0.36f, 0.85f),
            new Color(0.78f, 0.13f, 0.08f),
            new Color(0.12f, 0.6f, 0.24f),
            new Color(0.9f, 0.66f, 0.06f),
            // Stage 10: colours that stand out on the red ground and from the first four
            new Color(0.52f, 0.22f, 0.86f),
            new Color(0.06f, 0.72f, 0.74f),
            new Color(0.95f, 0.32f, 0.66f),
            new Color(0.93f, 0.93f, 0.9f),
        };

        static readonly string[] seatNames = { "Blue", "Red", "Green", "Yellow", "Violet", "Turquoise", "Pink", "White" };

        /// <summary>The seat's colour: "Red".</summary>
        public static string SeatName(int seat) => seatNames[seat];

        /// <summary>
        /// The name players read in the match: "Anna (Red)" for a LAN player with a nickname, "AI Red" for an AI
        /// seat, otherwise the colour (stage 10).
        /// </summary>
        public static string DisplayName(int seat)
        {
            Seat data = Seats[seat];
            if (!string.IsNullOrEmpty(data.Nickname)) return $"{data.Nickname} ({seatNames[seat]})";
            return data.Kind == SeatKind.Ai ? $"AI {seatNames[seat]}" : seatNames[seat];
        }

        public const int NicknameMin = 2, NicknameMax = 16;

        /// <summary>
        /// A nickname as it may show: letters, digits, spaces and a few marks, at most 16 characters. Anything that
        /// could change the screen, such as markup or control characters, is dropped. Too short gives "".
        /// </summary>
        public static string CleanNickname(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var clean = new System.Text.StringBuilder(NicknameMax);
            foreach (char c in text)
            {
                if (clean.Length >= NicknameMax) break;
                bool allowed = char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || c == '.' || c == '\'';
                if (!allowed || char.IsSurrogate(c)) continue;
                if (c == ' ' && (clean.Length == 0 || clean[clean.Length - 1] == ' ')) continue;
                clean.Append(c);
            }
            string name = clean.ToString().Trim();
            return name.Length >= NicknameMin ? name : "";
        }

        /// <summary>This computer's nickname for LAN games: the computer's name at first, then what the player typed.</summary>
        public static string Nickname
        {
            get
            {
                if (nickname != null) return nickname;
                string saved = CleanNickname(PlayerPrefs.GetString("nickname", ""));
                if (saved.Length == 0) saved = CleanNickname(Environment.MachineName);
                return nickname = saved.Length > 0 ? saved : "Player";
            }
        }

        static string nickname;

        /// <summary>Sets the nickname; tests leave the player's saved one alone.</summary>
        public static void SetNickname(string text, bool save = true)
        {
            string clean = CleanNickname(text);
            if (clean.Length == 0) return;
            nickname = clean;
            if (save) PlayerPrefs.SetString("nickname", clean);
        }

        /// <summary>The first opponent's difficulty (seat 1).</summary>
        public static Difficulty Difficulty
        {
            get => Seats[1].Difficulty;
            set => Seats[1].Difficulty = value;
        }

        /// <summary>The first opponent's personality (seat 1); null picks one at random when the match starts.</summary>
        public static Personality? Personality
        {
            get => Seats[1].Personality;
            set => Seats[1].Personality = value;
        }

        /// <summary>The player's faction; null picks one at random. With two players the opponent plays the other one.</summary>
        public static Faction? PlayerFaction
        {
            get => Seats[0].Faction;
            set => Seats[0].Faction = value;
        }

        /// <summary>
        /// The seats that take part in this match, in order; their colonies are numbered the same way. The practice
        /// map and the test outpost always have two: the player and seat 1. In a LAN match seats for players count too.
        /// </summary>
        public static int[] ActiveSeats()
        {
            if (Practice || DormantOpponent) return new[] { 0, 1 };
            var active = new System.Collections.Generic.List<int>();
            for (int i = 0; i < MaxSeats; i++) if (Seats[i].Kind != SeatKind.Closed) active.Add(i);
            return active.ToArray();
        }

        public static int PlayerCount => ActiveSeats().Length;

        /// <summary>Three or more players: the large map with the starts in the four corners, or from five on the huge map.</summary>
        public static bool FourCorners => PlayerCount >= 3;

        /// <summary>Five to eight players: the huge map with the starts in a ring (stage 10).</summary>
        public static bool Huge => PlayerCount >= 5;

        /// <summary>Minutes until the score decides: 45 on the small map, 90 on the large and 120 on the huge one.</summary>
        public static int ScoreMinutes => Huge ? 120 : LargeMap || FourCorners ? 90 : 45;

        static readonly bool[] paths = { true, true, true, true };

        /// <summary>Mars weather; each kind of storm can be switched off.</summary>
        /// <summary>Large map: about 2.4 times the area of the small one (MapData.SetSize).</summary>
        public static bool LargeMap;

        /// <summary>Plenty of resources: twice the contested fields, each half as rich again; a game of fast expansion.</summary>
        public static bool PlentyResources;

        public static bool Sandstorms = true;
        public static bool SolarStorms = true;

        /// <summary>Test runs replace the AI with the dormant outpost from stage 3.</summary>
        public static bool DormantOpponent;

        /// <summary>Test runs skip the settings screen.</summary>
        public static bool SkipSetup;

        /// <summary>The practice map: no opponent, no weather and no victory conditions; the settings stay as chosen.</summary>
        public static bool Practice;

        public static bool IsOn(VictoryPath path) => !Practice && paths[(int)path];

        public static void Set(VictoryPath path, bool on) => paths[(int)path] = on;

        public static int PathCount => Enum.GetValues(typeof(VictoryPath)).Length;

        public static string Describe(Personality personality) => personality switch
        {
            MarsGame.Personality.Aggressive => "Aggressive",
            MarsGame.Personality.Economic => "Economic",
            _ => "Fortress builder",
        };

        public static string Describe(Faction faction) => faction == Faction.Tharsis ? "Tharsis Consortium" : "Solar Union";

        public static string Strength(Faction faction) => faction == Faction.Tharsis
            ? "Economy and drones. Research 15 % cheaper. Drone Swarm and Security Mech"
            : "Fortification and heavy vehicles. Buildings 15 % sturdier. Siege Tank and Mobile Outpost";

        public static string Describe(VictoryPath path) => path switch
        {
            VictoryPath.Annihilation => "Annihilation",
            VictoryPath.Terraforming => "Terraforming",
            VictoryPath.IceFields => "Ice fields",
            _ => "Score",
        };

        public static string Rule(VictoryPath path) => path switch
        {
            VictoryPath.Annihilation => FourCorners ? "Destroy every enemy Command Center" : "Destroy the enemy Command Center",
            VictoryPath.Terraforming => "Complete the Terraforming Tower and hold it for 5 minutes",
            VictoryPath.IceFields => "Hold more than half of the ice fields for 6 minutes",
            _ => FourCorners ? $"After {ScoreMinutes} minutes the highest score wins; allies add up" : $"After {ScoreMinutes} minutes the higher score wins",
        };
    }
}
