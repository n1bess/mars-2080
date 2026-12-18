using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    public enum StormKind { Sand, Solar }

    /// <summary>One storm of the match. A sandstorm is a wall of dust that crosses the map in one direction.</summary>
    public sealed class Storm
    {
        public StormKind Kind;
        /// <summary>Match clock when it begins: the sandstorm's front enters the map, the solar storm strikes.</summary>
        public float Start;
        public float Duration;
        /// <summary>Sandstorms only: the way the wall travels, flat and normalised.</summary>
        public Vector3 Direction;
        public float End => Start + Duration;
    }

    /// <summary>
    /// The weather of the match: about two sandstorms and one solar storm, planned when the match begins.
    /// Only the rules live here; StormEffects applies them to units and buildings, StormView draws them.
    /// </summary>
    public static class Weather
    {
        // Sandstorm: the wall moves at 3 m/s and is 270 m deep, so it stays about 90 seconds at any one place
        public const float SandSpeed = 3f;
        public const float SandDepth = 270f;
        const float SandEdge = 25f;
        // The front starts just outside the map's corners
        static float SandReach => MapData.HalfPlaySize * 1.45f;
        public const float SandWarning = 60f;
        public const float RadarWarning = 120f;

        public const float SolarWarning = 30f;
        public const float SolarSeconds = 45f;
        const float SolarFade = 4f;

        /// <summary>People outdoors lose this share of their health over a whole solar storm.</summary>
        public const float SolarHarm = 0.4f;

        // Effects inside the sandstorm at full strength
        public const float SandSight = 0.5f;
        public const float SandPace = 0.25f;
        public const float SandSolar = 0.9f;

        static readonly List<Storm> storms = new List<Storm>();

        public static IReadOnlyList<Storm> Storms => storms;

        /// <summary>Match clock of the last update.</summary>
        public static float Now { get; private set; }

        [RuntimeInitializeOnLoadMethod]
        public static void Restart()
        {
            storms.Clear();
            Now = 0f;
        }

        /// <summary>Plans the storms of a new match; what the settings switched off stays away.</summary>
        public static void Plan(int seed)
        {
            storms.Clear();
            if (MatchSettings.Practice) return;
            var random = new System.Random(seed * 7919 + 17);
            if (MatchSettings.Sandstorms)
            {
                Add(StormKind.Sand, Between(random, 540f, 840f), (float)random.NextDouble() * 360f);
                Add(StormKind.Sand, Between(random, 1620f, 2040f), (float)random.NextDouble() * 360f);
            }
            if (MatchSettings.SolarStorms) Add(StormKind.Solar, Between(random, 1080f, 1380f));
        }

        static float Between(System.Random random, float from, float to) => from + (float)random.NextDouble() * (to - from);

        /// <summary>Adds a storm; the angle sets where a sandstorm travels (0 = towards +x).</summary>
        public static Storm Add(StormKind kind, float start, float angle = 0f)
        {
            var storm = new Storm
            {
                Kind = kind,
                Start = start,
                Duration = kind == StormKind.Sand ? (2f * SandReach + SandDepth) / SandSpeed : SolarSeconds,
                Direction = Quaternion.Euler(0f, -angle, 0f) * Vector3.right,
            };
            storms.Add(storm);
            storms.Sort((a, b) => a.Start.CompareTo(b.Start));
            return storm;
        }

        public static void Advance(float clock) => Now = clock;

        // ---- Questions ----

        public static Storm Active(StormKind kind)
        {
            foreach (Storm storm in storms)
            {
                if (storm.Kind == kind && Now >= storm.Start && Now < storm.End) return storm;
            }
            return null;
        }

        public static Storm Next(StormKind kind)
        {
            foreach (Storm storm in storms)
            {
                if (storm.Kind == kind && storm.Start > Now) return storm;
            }
            return null;
        }

        /// <summary>How deep this point lies in a sandstorm, 0 outside, 1 in the thick of it.</summary>
        public static float SandAt(Vector3 point)
        {
            float strongest = 0f;
            foreach (Storm storm in storms)
            {
                if (storm.Kind != StormKind.Sand || Now < storm.Start || Now >= storm.End) continue;
                float along = point.x * storm.Direction.x + point.z * storm.Direction.z;
                float front = Front(storm);
                float inside = Smooth((front - along) / SandEdge) * Smooth((along - (front - SandDepth)) / SandEdge);
                strongest = Mathf.Max(strongest, inside);
            }
            return strongest;
        }

        /// <summary>Distance of the sandstorm's front from the map centre, along its direction.</summary>
        public static float Front(Storm storm) => -SandReach + SandSpeed * (Now - storm.Start);

        /// <summary>Match clock when the sandstorm's front reaches this point.</summary>
        public static float ArrivalAt(Storm storm, Vector3 point) => storm.Start + (point.x * storm.Direction.x + point.z * storm.Direction.z + SandReach) / SandSpeed;

        static float Smooth(float value) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(value));

        /// <summary>0 without a solar storm, 1 at its height; fades in and out over a few seconds.</summary>
        public static float SolarStrength
        {
            get
            {
                Storm storm = Active(StormKind.Solar);
                return storm == null ? 0f : Mathf.Clamp01(Mathf.Min(Now - storm.Start, storm.End - Now) / SolarFade);
            }
        }

        /// <summary>During a solar storm unprotected electronics fail: drones land, turrets shut down.</summary>
        public static bool Blackout => Active(StormKind.Solar) != null;

        public static float SightFactor(Vector3 point) => 1f - SandSight * SandAt(point);

        public static float PaceFactor(Vector3 point) => 1f - SandPace * SandAt(point);

        public static float SolarFactor(Vector3 point) => 1f - SandSolar * SandAt(point);

        /// <summary>Drones cannot fly in a solar storm or in thick dust.</summary>
        public static bool Grounded(Vector3 point) => Blackout || SandAt(point) > 0.35f;

        /// <summary>How long before a storm this colony hears of it; the Weather Radar spots sandstorms earlier.</summary>
        public static float Warning(StormKind kind, Colony colony) => kind == StormKind.Solar ? SolarWarning
            : colony != null && colony.Research.Has(ResearchKind.WeatherRadar) ? RadarWarning : SandWarning;

        /// <summary>Storm known to this colony that has not begun yet, or null.</summary>
        public static Storm Announced(StormKind kind, Colony colony)
        {
            Storm next = Next(kind);
            return next != null && next.Start - Now <= Warning(kind, colony) ? next : null;
        }

        /// <summary>Line for the clock panel, or null when the sky is calm.</summary>
        public static string Status(Colony viewer)
        {
            if (Active(StormKind.Solar) is Storm solar) return $"Solar storm, {Clock(solar.End - Now)} left";
            if (Announced(StormKind.Solar, viewer) is Storm comingSolar) return $"Solar storm in {Clock(comingSolar.Start - Now)}";
            if (Active(StormKind.Sand) != null) return "Sandstorm";
            if (Announced(StormKind.Sand, viewer) is Storm comingSand) return $"Sandstorm in {Clock(comingSand.Start - Now)}";
            return null;
        }

        static string Clock(float seconds)
        {
            int whole = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return $"{whole / 60}:{whole % 60:00}";
        }
    }
}
