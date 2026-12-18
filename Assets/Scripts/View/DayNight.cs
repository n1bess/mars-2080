using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Lighting through the Martian day: the sun climbs and sinks across the sky, dusk and dawn glow
    /// orange-pink, and the night is a cool, dim blue under a small moon light, with the windows glowing.
    /// Also applies the blue sky of running Terraforming Towers (SkyTint).
    /// </summary>
    public sealed class DayNight : MonoBehaviour
    {
        static readonly Color MoonLight = new Color(0.55f, 0.66f, 1f);
        static readonly Color DuskLight = new Color(1f, 0.52f, 0.32f);
        static readonly Color NightFog = new Color(0.09f, 0.1f, 0.17f);
        static readonly Color DuskFog = new Color(0.62f, 0.36f, 0.3f);
        static readonly Color NightSky = new Color(0.28f, 0.34f, 0.55f);
        static readonly Color NightEquator = new Color(0.2f, 0.22f, 0.34f);
        static readonly Color NightGround = new Color(0.12f, 0.11f, 0.15f);
        const float MoonIntensity = 0.5f;
        static readonly Color SandFog = new Color(0.66f, 0.42f, 0.26f);
        static readonly Color SandSky = new Color(0.75f, 0.5f, 0.32f);
        static readonly Color AuroraSky = new Color(0.25f, 0.75f, 0.5f);
        static readonly Color AuroraEquator = new Color(0.55f, 0.3f, 0.7f);

        Light sun;
        Camera view;
        Color sunColor, fog, sky, equator, ground, background;
        float intensity, shadow, yaw, fogStart, fogEnd;

        void Start()
        {
            sun = RenderSettings.sun;
            view = Camera.main;
            sunColor = sun.color;
            intensity = sun.intensity;
            shadow = sun.shadowStrength;
            yaw = sun.transform.eulerAngles.y;
            fog = RenderSettings.fogColor;
            fogStart = RenderSettings.fogStartDistance;
            fogEnd = RenderSettings.fogEndDistance;
            sky = RenderSettings.ambientSkyColor;
            equator = RenderSettings.ambientEquatorColor;
            ground = RenderSettings.ambientGroundColor;
            background = view != null ? view.backgroundColor : fog;
            LateUpdate();
        }

        void LateUpdate()
        {
            float day = DayCycle.Sunlight;
            // Strongest halfway through dusk and dawn
            float glow = 4f * day * (1f - day);
            float tint = SkyTint.Share;

            Color daySun = Color.Lerp(sunColor, SkyTint.TargetSun, tint);
            Color dayFog = Color.Lerp(fog, SkyTint.TargetFog, tint);
            Color daySky = Color.Lerp(sky, SkyTint.TargetAmbient, tint);
            Color dayEquator = Color.Lerp(equator, SkyTint.TargetEquator, tint * 0.7f);
            Color dayBackground = Color.Lerp(background, SkyTint.TargetFog, tint);

            sun.color = Color.Lerp(Color.Lerp(MoonLight, daySun, day), DuskLight, glow * 0.7f);
            sun.intensity = Mathf.Lerp(MoonIntensity, intensity, day);
            sun.shadowStrength = Mathf.Lerp(0.55f, shadow, day);
            sun.transform.rotation = Quaternion.Slerp(MoonRotation(), SunRotation(), day);

            RenderSettings.fogColor = Color.Lerp(Color.Lerp(NightFog, dayFog, day), DuskFog, glow * 0.45f);
            RenderSettings.ambientSkyColor = Color.Lerp(NightSky, daySky, day);
            RenderSettings.ambientEquatorColor = Color.Lerp(Color.Lerp(NightEquator, dayEquator, day), DuskLight * 0.6f, glow * 0.3f);
            RenderSettings.ambientGroundColor = Color.Lerp(NightGround, ground, day);
            if (view != null) view.backgroundColor = Color.Lerp(Color.Lerp(NightFog, dayBackground, day), DuskFog, glow * 0.45f);
            Storms(day);
        }

        /// <summary>Inside a sandstorm the world closes in, brown and dim; a solar storm tints everything green and violet.</summary>
        void Storms(float day)
        {
            float haze = StormView.Haze;
            Color sandFog = SandFog * Mathf.Lerp(0.3f, 1f, day);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, sandFog, haze * 0.9f);
            RenderSettings.fogStartDistance = Mathf.Lerp(fogStart, 4f, haze);
            RenderSettings.fogEndDistance = Mathf.Lerp(fogEnd, 95f, haze);
            sun.intensity *= 1f - 0.55f * haze;
            sun.shadowStrength *= 1f - 0.65f * haze;
            RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, SandSky * Mathf.Lerp(0.35f, 1f, day), haze * 0.6f);
            if (view != null) view.backgroundColor = Color.Lerp(view.backgroundColor, sandFog, haze * 0.9f);

            float aurora = StormView.Aurora;
            if (aurora <= 0f) return;
            float flicker = 0.85f + 0.15f * Mathf.Sin(Time.time * 2.3f) * Mathf.Sin(Time.time * 5.1f);
            RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, AuroraSky, aurora * 0.6f * flicker);
            RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, AuroraEquator, aurora * 0.45f * flicker);
            sun.color = Color.Lerp(sun.color, new Color(0.62f, 1f, 0.82f), aurora * 0.35f * flicker);
        }

        /// <summary>Rises in the east, highest at midday, sets in the west.</summary>
        Quaternion SunRotation()
        {
            float progress = DayCycle.DayProgress;
            float height = Mathf.Lerp(9f, 58f, Mathf.Sin(progress * Mathf.PI));
            return Quaternion.Euler(height, yaw + (progress - 0.5f) * 130f, 0f);
        }

        /// <summary>Phobos and the starlight come from the other side, high up, so shadows stay readable.</summary>
        Quaternion MoonRotation() => Quaternion.Euler(52f, yaw + 160f, 0f);
    }
}
