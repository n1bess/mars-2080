using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// How an AI opponent plays: its personality sets the plan, the difficulty sets pace, skill and pressure.
    /// All values are starting points for tuning.
    /// </summary>
    public sealed class AiProfile
    {
        public Personality Personality;
        public Difficulty Difficulty;

        /// <summary>Seconds between two decisions.</summary>
        public float Think;
        /// <summary>Extra random pause before each new construction; Easy dawdles.</summary>
        public float Hesitation;
        public int Colonists;
        public int Builders;
        public int ParallelSites;

        public float FirstAttack;
        public float AttackInterval;
        public int WaveSize;
        public int WaveGrowth;
        public float ScoutAt;

        public int Turrets;
        public bool Walls;
        /// <summary>Easy leaves the research tree alone.</summary>
        public bool Researches = true;
        public int MilitaryBuildings;
        public float TowerAt;
        public float RifleShare, RocketShare, RoverShare;

        public bool FocusFire, PullBack, SplitAttack;

        /// <summary>Most soldiers it keeps at once; Easy stops training beyond this unless it is attacked.</summary>
        public int ArmyCap = int.MaxValue;

        public static AiProfile Create(Personality personality, Difficulty difficulty)
        {
            var profile = new AiProfile { Personality = personality, Difficulty = difficulty };
            switch (personality)
            {
                case Personality.Aggressive:
                    profile.Colonists = 14;
                    profile.FirstAttack = 420f;
                    profile.AttackInterval = 150f;
                    profile.WaveSize = 7;
                    profile.WaveGrowth = 3;
                    profile.Turrets = 1;
                    profile.MilitaryBuildings = 3;
                    profile.TowerAt = 1800f;
                    profile.RifleShare = 0.5f;
                    profile.RocketShare = 0.2f;
                    profile.RoverShare = 0.3f;
                    break;
                case Personality.Economic:
                    profile.Colonists = 22;
                    profile.FirstAttack = 660f;
                    profile.AttackInterval = 240f;
                    profile.WaveSize = 10;
                    profile.WaveGrowth = 4;
                    profile.Turrets = 2;
                    profile.MilitaryBuildings = 2;
                    profile.TowerAt = 1260f;
                    profile.RifleShare = 0.4f;
                    profile.RocketShare = 0.3f;
                    profile.RoverShare = 0.3f;
                    break;
                default:
                    profile.Colonists = 18;
                    profile.FirstAttack = 780f;
                    profile.AttackInterval = 300f;
                    profile.WaveSize = 12;
                    profile.WaveGrowth = 4;
                    profile.Turrets = 5;
                    profile.Walls = true;
                    profile.MilitaryBuildings = 2;
                    profile.TowerAt = 1500f;
                    profile.RifleShare = 0.35f;
                    profile.RocketShare = 0.35f;
                    profile.RoverShare = 0.3f;
                    break;
            }

            switch (difficulty)
            {
                case Difficulty.Easy:
                    // Clearly weaker (user feedback 15.12.2026 twice, 16.12.2026 a third time): a tiny economy, no research,
                    // no Terraforming Tower, the first attack after about 22 minutes with three riflemen, long breaks after
                    profile.Think = 8f;
                    profile.Hesitation = 30f;
                    profile.Colonists = Mathf.Min(6, profile.Colonists - 9);
                    profile.Builders = 1;
                    profile.ParallelSites = 1;
                    profile.FirstAttack = Mathf.Max(profile.FirstAttack, 420f) + 900f;
                    profile.AttackInterval += 660f;
                    profile.WaveSize = 3;
                    profile.Researches = false;
                    profile.WaveGrowth = 0;
                    profile.Turrets = 0;
                    profile.Walls = false;
                    profile.MilitaryBuildings = 1;
                    profile.TowerAt = float.MaxValue;
                    profile.RifleShare = 1f;
                    profile.RocketShare = 0f;
                    profile.RoverShare = 0f;
                    // It used to save up for twenty minutes and then come with everything at once
                    profile.ArmyCap = 5;
                    break;
                case Difficulty.Hard:
                    profile.Think = 0.7f;
                    profile.Hesitation = 0f;
                    profile.Colonists += 4;
                    profile.Builders = 3;
                    profile.ParallelSites = 3;
                    profile.FirstAttack -= 180f;
                    profile.AttackInterval -= 60f;
                    profile.WaveSize = Mathf.RoundToInt(profile.WaveSize * 1.2f);
                    profile.MilitaryBuildings += 1;
                    profile.TowerAt -= 180f;
                    profile.FocusFire = profile.PullBack = profile.SplitAttack = true;
                    break;
                default:
                    profile.Think = 1.5f;
                    profile.Hesitation = 2f;
                    profile.Builders = 2;
                    profile.ParallelSites = 2;
                    break;
            }
            profile.ScoutAt = profile.FirstAttack * 0.35f;
            return profile;
        }

        public override string ToString() =>
            $"{MatchSettings.Describe(Personality)}, {Difficulty}: {Colonists} colonists, first attack {FirstAttack / 60f:0.0} min with {WaveSize}";
    }
}
