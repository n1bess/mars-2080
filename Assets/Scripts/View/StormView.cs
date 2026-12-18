using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Draws the weather: the sandstorm as a rolling wall of dust with gusts inside it, the solar storm as
    /// green and violet aurora light drifting over the ground. DayNight reads Haze and Aurora to darken and
    /// tint the light. The camera never shows the sky, so the aurora is seen through its light.
    /// </summary>
    public sealed class StormView : MonoBehaviour
    {
        static readonly Color DustColor = new Color(0.82f, 0.52f, 0.33f);
        static readonly Color AuroraGreen = new Color(0.25f, 1f, 0.55f);
        static readonly Color AuroraViolet = new Color(0.85f, 0.3f, 1f);

        /// <summary>How deep the camera's view lies in a sandstorm, smoothed; 0 to 1.</summary>
        public static float Haze { get; private set; }

        /// <summary>Strength of the solar storm's light, smoothed; 0 to 1.</summary>
        public static float Aurora { get; private set; }

        GameBootstrap game;
        RtsCamera rtsCamera;
        ParticleSystem wall, gusts;
        readonly Light[] glows = new Light[3];

        public void Initialize(GameBootstrap owner, RtsCamera camera)
        {
            game = owner;
            rtsCamera = camera;
            Haze = Aurora = 0f;
            var dust = new Material(owner.Assets.DustMaterial);
            wall = Effects.CreateSystem("Sandstorm wall", transform, dust, 2600, true);
            Configure(wall, 4.5f);
            gusts = Effects.CreateSystem("Sandstorm gusts", transform, dust, 900, true);
            Configure(gusts, 3f);
            for (int i = 0; i < glows.Length; i++)
            {
                var light = new GameObject("Aurora glow").AddComponent<Light>();
                light.transform.SetParent(transform, false);
                light.type = LightType.Point;
                light.range = 90f;
                light.shadows = LightShadows.None;
                light.color = i == 1 ? AuroraViolet : AuroraGreen;
                light.enabled = false;
                glows[i] = light;
            }
        }

        static void Configure(ParticleSystem system, float maxSize)
        {
            system.GetComponent<ParticleSystemRenderer>().maxParticleSize = maxSize;
            system.Play();
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (game == null || rtsCamera == null) return;
            Vector3 focus = rtsCamera.Focus;
            Haze = Mathf.MoveTowards(Haze, Weather.SandAt(focus), 0.6f * dt);
            Aurora = Mathf.MoveTowards(Aurora, Weather.SolarStrength, 0.5f * dt);
            if (dt <= 0f) return;
            Storm sand = Weather.Active(StormKind.Sand);
            if (sand != null) Blow(sand, focus, dt);
            ShowAurora(focus);
        }

        // ---- Sandstorm ----

        void Blow(Storm storm, Vector3 focus, float dt)
        {
            Vector3 direction = storm.Direction;
            Vector3 across = new Vector3(-direction.z, 0f, direction.x);
            float front = Weather.Front(storm);
            float along = Vector3.Dot(new Vector3(focus.x, 0f, focus.z), direction);
            float sideways = Vector3.Dot(new Vector3(focus.x, 0f, focus.z), across);
            // The rolling front and the trailing edge, both only near the camera
            EmitEdge(front, along, sideways, direction, across, 140f * dt, 1f);
            EmitEdge(front - Weather.SandDepth, along, sideways, direction, across, 35f * dt, 0.6f);
            // Inside: gusts racing past the camera
            float haze = Weather.SandAt(focus);
            float wanted = 140f * haze * dt;
            int count = Mathf.FloorToInt(wanted) + (Random.value < wanted % 1f ? 1 : 0);
            for (int i = 0; i < count; i++)
            {
                Vector3 at = focus + new Vector3(Random.Range(-70f, 70f), 0f, Random.Range(-70f, 70f));
                at.y = game.Map.HeightAt(at.x, at.z) + Random.Range(0.5f, 14f);
                gusts.Emit(new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = direction * Random.Range(7f, 13f) + across * Random.Range(-2f, 2f) + Vector3.up * Random.Range(-0.3f, 0.6f),
                    startLifetime = Random.Range(2.5f, 4.5f),
                    startSize = Random.Range(5f, 14f),
                    startColor = Tint(Random.Range(0.18f, 0.34f)),
                }, 1);
            }
        }

        void EmitEdge(float edge, float along, float sideways, Vector3 direction, Vector3 across, float rate, float alpha)
        {
            // Too far from the camera to be seen
            if (Mathf.Abs(edge - along) > 170f) return;
            int count = Mathf.FloorToInt(rate) + (Random.value < rate % 1f ? 1 : 0);
            for (int i = 0; i < count; i++)
            {
                // Billows: low ones dark and dense, high ones paler; together a towering wall with a sharp foot
                float rise = Random.value;
                Vector3 at = direction * (edge + Random.Range(-10f, 3f) - rise * 6f) + across * (sideways + Random.Range(-130f, 130f));
                at.y = game.Map.HeightAt(at.x, at.z) + Mathf.Lerp(-2f, 34f, rise);
                Color color = Tint(Mathf.Lerp(0.85f, 0.45f, rise) * alpha);
                float shade = Mathf.Lerp(0.62f, 1.05f, rise) * Random.Range(0.85f, 1.1f);
                color.r *= shade;
                color.g *= shade;
                color.b *= shade;
                wall.Emit(new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = direction * Weather.SandSpeed + across * Random.Range(-1.5f, 1.5f) + Vector3.up * Random.Range(0.4f, 2f),
                    startLifetime = Random.Range(5f, 8f),
                    startSize = Mathf.Lerp(14f, 40f, rise) * Random.Range(0.8f, 1.3f),
                    startColor = color,
                }, 1);
            }
        }

        static Color Tint(float alpha)
        {
            Color color = DustColor * Random.Range(0.85f, 1.1f);
            color.a = alpha;
            return color;
        }

        // ---- Solar storm ----

        void ShowAurora(Vector3 focus)
        {
            bool on = Aurora > 0.01f;
            foreach (Light glow in glows) glow.enabled = on;
            if (!on) return;
            float time = Time.time;
            // Coloured light wandering over the ground
            for (int i = 0; i < glows.Length; i++)
            {
                float phase = time * (0.12f + i * 0.05f) + i * 2.1f;
                Vector3 spot = focus + new Vector3(Mathf.Cos(phase) * 35f, 0f, Mathf.Sin(phase * 1.3f) * 30f);
                spot.y = game.Map.HeightAt(spot.x, spot.z) + 28f;
                glows[i].transform.position = spot;
                // Point light falls off with the square of the distance: from this height it needs a lot
                glows[i].intensity = Aurora * (900f + 450f * Mathf.Sin(time * (0.9f + i * 0.4f) + i));
            }
        }
    }
}
