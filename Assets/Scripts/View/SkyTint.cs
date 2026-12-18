using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Running Terraforming Towers slowly turn the dusty pink Martian sky towards a pale, earthly blue.
    /// The strongest tower decides; when it falls the sky returns. DayNight applies the share to the lighting.
    /// </summary>
    public static class SkyTint
    {
        public static readonly Color TargetFog = new Color(0.56f, 0.64f, 0.74f);
        public static readonly Color TargetAmbient = new Color(0.74f, 0.8f, 0.9f);
        public static readonly Color TargetSun = new Color(0.98f, 0.97f, 0.95f);
        public static readonly Color TargetEquator = new Color(0.62f, 0.6f, 0.62f);
        const float MaxShare = 0.55f;

        static readonly Dictionary<Object, float> shares = new Dictionary<Object, float>();

        /// <summary>How far the sky has turned blue, 0 to MaxShare.</summary>
        public static float Share { get; private set; }

        public static void Set(Object source, float share)
        {
            shares[source] = Mathf.Clamp01(share);
            Apply();
        }

        public static void Release(Object source)
        {
            if (shares.Remove(source)) Apply();
        }

        static void Apply()
        {
            float share = 0f;
            foreach (float value in shares.Values) share = Mathf.Max(share, value);
            Share = share * MaxShare;
        }

        /// <summary>A new match starts with the plain Martian sky.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            shares.Clear();
            Share = 0f;
        }

        public static void Restore() => Reset();
    }
}
