using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// The Martian day: 8 minutes per cycle, about 5 minutes of day and 3 of night. Dusk and dawn each take
    /// 40 seconds and are centred on sunset and sunrise. A match starts shortly after sunrise.
    /// </summary>
    public static class DayCycle
    {
        public const float CycleSeconds = 480f;
        public const float SunsetAt = 300f;
        public const float TwilightSeconds = 40f;
        public const float StartAt = 18f;

        /// <summary>Seconds since the last sunrise, 0 to CycleSeconds.</summary>
        public static float Time { get; private set; } = StartAt;

        /// <summary>Strength of the sun from 0 (night) to 1 (full day).</summary>
        public static float Sunlight => SunlightAt(Time);

        public static bool IsNight => Sunlight < 0.5f;

        /// <summary>0 at sunrise, 1 at sunset; only meaningful during the day.</summary>
        public static float DayProgress => Mathf.Clamp01(Time / SunsetAt);

        /// <summary>Seconds until the next sunset (by day) or sunrise (by night).</summary>
        public static float UntilChange => IsNight ? CycleSeconds - Time : SunsetAt - Time;

        public static float SunlightAt(float time)
        {
            float half = TwilightSeconds * 0.5f;
            // Dawn straddles the wrap from the end of the cycle to its start
            if (time >= CycleSeconds - half) time -= CycleSeconds;
            if (time < half) return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-half, half, time));
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SunsetAt + half, SunsetAt - half, time));
        }

        /// <summary>Stops the clock of the day, for tests that need steady solar power.</summary>
        public static bool Paused { get; set; }

        public static void Advance(float dt)
        {
            if (!Paused) Time = Mathf.Repeat(Time + dt, CycleSeconds);
        }

        public static void SetForTest(float time) => Time = Mathf.Repeat(time, CycleSeconds);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Restart() => Time = StartAt;
    }
}
