using UnityEngine;
using UnityEngine.Rendering;

namespace MarsGame
{
    /// <summary>Shared particles for all models: sparks, chips, steam and dust, plus the tracks in the sand.</summary>
    public sealed class Effects : MonoBehaviour
    {
        static readonly Color SparkColor = new Color(1f, 0.72f, 0.34f, 1f);
        static readonly Color DustColor = new Color(0.8f, 0.5f, 0.32f, 1f);

        ParticleSystem sparks;
        ParticleSystem chips;
        ParticleSystem steam;
        ParticleSystem dust;
        ParticleSystem tracers;
        ParticleSystem flashes;
        ParticleSystem smoke;
        readonly Light[] lights = new Light[8];
        readonly float[] lightTimes = new float[8];
        readonly float[] lightPower = new float[8];
        int nextLight;

        public GroundMarks Marks { get; private set; }

        public void Initialize(MapData map, GameAssets assets)
        {
            Marks = new GameObject("Tracks").AddComponent<GroundMarks>();
            Marks.transform.SetParent(transform, false);
            Marks.Initialize(map, assets.GroundMarkMaterial);

            sparks = CreateSystem("Sparks", transform, assets.SparkMaterial, 2500, false);
            SetGravity(sparks, 0.9f);
            var stretched = sparks.GetComponent<ParticleSystemRenderer>();
            stretched.renderMode = ParticleSystemRenderMode.Stretch;
            stretched.velocityScale = 0.035f;
            stretched.lengthScale = 1.6f;

            chips = CreateSystem("Chips", transform, assets.ChipMaterial, 800, false);
            SetGravity(chips, 0.6f);

            steam = CreateSystem("Steam", transform, assets.DustMaterial, 900, true);
            dust = CreateSystem("Dust clouds", transform, assets.DustMaterial, 1200, true);
            foreach (ParticleSystem system in new[] { steam, dust })
            {
                ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1f));
                ParticleSystem.LimitVelocityOverLifetimeModule drag = system.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.drag = 1.1f;
                drag.limit = 100f;
            }
            tracers = CreateSystem("Tracers", transform, assets.SparkMaterial, 800, false);
            var streak = tracers.GetComponent<ParticleSystemRenderer>();
            streak.renderMode = ParticleSystemRenderMode.Stretch;
            streak.velocityScale = 0.014f;
            streak.lengthScale = 1f;
            flashes = CreateSystem("Muzzle flash", transform, assets.SparkMaterial, 600, false);
            smoke = CreateSystem("Smoke", transform, assets.DustMaterial, 2400, true);
            ParticleSystem.SizeOverLifetimeModule grow = smoke.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 1f));
            ParticleSystem.LimitVelocityOverLifetimeModule slow = smoke.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.drag = 0.7f;
            slow.limit = 100f;
            for (int i = 0; i < lights.Length; i++)
            {
                lights[i] = new GameObject("Flash").AddComponent<Light>();
                lights[i].transform.SetParent(transform, false);
                lights[i].type = LightType.Point;
                lights[i].shadows = LightShadows.None;
                lights[i].enabled = false;
            }
            foreach (ParticleSystem system in new[] { sparks, chips, steam, dust, tracers, flashes, smoke }) system.Play();
        }

        static void SetGravity(ParticleSystem system, float strength)
        {
            ParticleSystem.MainModule main = system.main;
            main.gravityModifier = strength;
        }

        /// <summary>Particle system that only emits particles on demand.</summary>
        public static ParticleSystem CreateSystem(string label, Transform parent, Material material, int maxParticles, bool softStart)
        {
            var child = new GameObject(label);
            child.transform.SetParent(parent, false);
            var system = child.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(softStart ? 0f : 1f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = fade;

            var renderer = child.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.maxParticleSize = 2f;
            return system;
        }

        public void Sparks(Vector3 position, Vector3 direction, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Emit(sparks, position, (direction + Random.insideUnitSphere * 0.9f) * Random.Range(1.5f, 5f),
                    Random.Range(0.15f, 0.65f), Random.Range(0.03f, 0.075f), SparkColor);
            }
        }

        public void Chips(Vector3 position, Color color, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 side = Random.insideUnitSphere;
                Emit(chips, position, new Vector3(side.x * 1.6f, Random.Range(1.2f, 2.8f), side.z * 1.6f),
                    Random.Range(0.4f, 0.8f), Random.Range(0.05f, 0.14f), color);
            }
        }

        public void Steam(Vector3 position, Vector3 velocity, float size) =>
            Emit(steam, position + Random.insideUnitSphere * 0.08f, velocity + Random.insideUnitSphere * 0.35f,
                Random.Range(1.3f, 2.6f), size * Random.Range(0.8f, 1.5f), new Color(0.95f, 0.93f, 0.92f, 0.34f));

        public void Dust(Vector3 position, float size, int count, float spread, float alpha = 0.3f)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 side = Random.insideUnitCircle * spread;
                Emit(dust, position + new Vector3(side.x, 0.1f, side.y) * 0.4f, new Vector3(side.x, Random.Range(0.2f, 0.9f), side.y),
                    Random.Range(0.9f, 2f), size * Random.Range(0.7f, 1.4f), new Color(DustColor.r, DustColor.g, DustColor.b, alpha));
            }
        }

        // ---- Combat ----

        public void Tracer(Vector3 from, Vector3 to, Color color, float width)
        {
            const float Speed = 190f;
            Vector3 path = to - from;
            Emit(tracers, from, path.normalized * Speed, path.magnitude / Speed, width, color);
        }

        public void MuzzleFlash(Vector3 position, Vector3 direction, DamageKind kind)
        {
            Sound.Shot(kind, position);
            bool heavy = kind == DamageKind.Cannon || kind == DamageKind.Rocket;
            Color color = kind == DamageKind.Pistol || kind == DamageKind.Rifle ? new Color(0.7f, 0.9f, 1.8f, 1f) : new Color(1.9f, 1.1f, 0.45f, 1f);
            Emit(flashes, position + direction * 0.15f, direction * 2f, 0.05f, heavy ? 0.85f : 0.4f, color);
            Sparks(position, direction * 1.5f, heavy ? 3 : 1);
            if (heavy) Flash(position, color, 2.4f, 5f, 0.07f);
            if (kind == DamageKind.Rocket) Smoke(position - direction * 0.5f, 1.1f, 0.4f);
        }

        public void Impact(Vector3 position, Vector3 normal, ArmorKind armor, DamageKind kind)
        {
            if (armor == ArmorKind.Person)
            {
                Dust(position, 0.35f, 2, 0.3f, 0.35f);
                if (kind == DamageKind.Pistol || kind == DamageKind.Rifle) Emit(flashes, position, Vector3.zero, 0.05f, 0.22f, new Color(0.6f, 0.9f, 1.8f, 1f));
                return;
            }
            Sound.At(SoundKind.Ping, position, 0.25f);
            Sparks(position, normal, kind == DamageKind.Cannon ? 6 : 3);
            Chips(position, new Color(0.35f, 0.35f, 0.37f), 2);
        }

        public void Explosion(Vector3 position, float size)
        {
            Sound.Fighting(position);
            Sound.At(SoundKind.Explosion, position, Mathf.Min(1f, 0.45f + size * 0.4f));
            Emit(flashes, position, Vector3.zero, 0.16f, 2.2f * size, new Color(2f, 1.2f, 0.5f, 1f));
            Emit(flashes, position + Vector3.up * 0.3f * size, Vector3.up, 0.3f, 1.4f * size, new Color(1.6f, 0.6f, 0.2f, 1f));
            Sparks(position, Vector3.up, Mathf.RoundToInt(28 * size));
            Chips(position, new Color(0.12f, 0.11f, 0.1f), Mathf.RoundToInt(10 * size));
            for (int i = 0; i < 8 * size; i++) Smoke(position + Random.insideUnitSphere * 0.6f * size, 1.6f * size, 0.6f);
            Dust(position, 1.4f * size, Mathf.RoundToInt(8 * size), 2.5f * size, 0.4f);
            Flash(position + Vector3.up, new Color(1f, 0.62f, 0.3f), 7f, 9f * size, 0.3f);
        }

        public void RocketTrail(Vector3 position, Vector3 step)
        {
            Emit(flashes, position, Vector3.zero, 0.04f, 0.45f, new Color(1.9f, 1.2f, 0.55f, 1f));
            Emit(smoke, position - step * 0.5f, Random.insideUnitSphere * 0.3f, Random.Range(0.8f, 1.4f), 0.35f, new Color(0.75f, 0.72f, 0.7f, 0.5f));
        }

        /// <summary>Rising smoke; darker the larger alpha.</summary>
        public void Smoke(Vector3 position, float size, float alpha)
        {
            float shade = Random.Range(0.13f, 0.24f);
            Emit(smoke, position, new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(1f, 2.2f), Random.Range(-0.3f, 0.3f)),
                Random.Range(2.2f, 4f), size * Random.Range(0.8f, 1.3f), new Color(shade, shade * 0.95f, shade * 0.9f, alpha));
        }

        public void Embers(Vector3 position)
        {
            Emit(sparks, position, new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(1f, 2.5f), Random.Range(-0.5f, 0.5f)),
                Random.Range(0.5f, 1.2f), Random.Range(0.04f, 0.08f), new Color(1.8f, 0.7f, 0.25f, 1f));
            if (Random.value < 0.3f) Emit(flashes, position, Vector3.up * 0.4f, 0.25f, 0.5f, new Color(1.4f, 0.55f, 0.15f, 0.8f));
        }

        void Flash(Vector3 position, Color color, float intensity, float range, float seconds)
        {
            int i = nextLight;
            nextLight = (nextLight + 1) % lights.Length;
            Light light = lights[i];
            light.transform.position = position;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.enabled = true;
            lightTimes[i] = seconds;
            lightPower[i] = intensity / seconds;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < lights.Length; i++)
            {
                if (!lights[i].enabled) continue;
                lightTimes[i] -= dt;
                lights[i].intensity = Mathf.Max(0f, lights[i].intensity - lightPower[i] * dt);
                if (lightTimes[i] <= 0f) lights[i].enabled = false;
            }
        }

        static void Emit(ParticleSystem system, Vector3 position, Vector3 velocity, float lifetime, float size, Color color) =>
            system.Emit(new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startLifetime = lifetime,
                startSize = size,
                startColor = color
            }, 1);
    }
}
