using UnityEngine;

namespace MarsGame
{
    /// <summary>Player settings kept between sessions: volumes, graphics quality and game speed.</summary>
    public static class GameOptions
    {
        public static readonly string[] QualityNames = { "Low", "Medium", "High" };
        public static readonly float[] Speeds = { 0.75f, 1f, 1.5f };
        public static readonly string[] SpeedNames = { "Slow", "Normal", "Fast" };

        public static float MusicVolume
        {
            get => PlayerPrefs.GetFloat("music", 0.6f);
            set => PlayerPrefs.SetFloat("music", Mathf.Clamp01(value));
        }

        public static float EffectsVolume
        {
            get => PlayerPrefs.GetFloat("effects", 0.8f);
            set => PlayerPrefs.SetFloat("effects", Mathf.Clamp01(value));
        }

        public static int Quality
        {
            get => PlayerPrefs.GetInt("quality", 2);
            set
            {
                PlayerPrefs.SetInt("quality", Mathf.Clamp(value, 0, 2));
                Apply();
            }
        }

        public static int Speed
        {
            get => PlayerPrefs.GetInt("speed", 1);
            set => PlayerPrefs.SetInt("speed", Mathf.Clamp(value, 0, 2));
        }

        /// <summary>Time scale of a running match.</summary>
        public static float TimeScale => Speeds[Speed];

        /// <summary>Low: no shadows and a lower render scale; Medium: shorter shadows; High: everything.</summary>
        public static void Apply()
        {
            // In step with the screen: without it the game drew 450 to 650 frames a second and kept the graphics card
            // at full load (play test 18.12.2026). The frame cap holds where the driver turns vertical sync off.
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = 165;
            var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (pipeline == null) return;
            int quality = Quality;
            pipeline.renderScale = quality == 0 ? 0.75f : 1f;
            pipeline.shadowDistance = quality == 0 ? 0f : quality == 1 ? 90f : 160f;
            pipeline.msaaSampleCount = quality == 2 ? 4 : 1;
        }
    }

    /// <summary>
    /// Plays the generated sounds. Effects are heard by their distance to the camera's focus and panned left or right;
    /// the music plays calm and driving loops in step and leans towards the driving one while there is fighting nearby.
    /// </summary>
    public sealed class Sound : MonoBehaviour
    {
        const int Voices = 20;
        const float Hearing = 95f;

        static Sound instance;

        AudioSource[] voices;
        AudioSource calm, driving;
        RtsCamera rtsCamera;
        int next;
        float combat;
        readonly float[] lastPlayed = new float[32];

        public static void Create(RtsCamera camera)
        {
            if (instance != null) Destroy(instance.gameObject);
            instance = new GameObject("Sound").AddComponent<Sound>();
            instance.rtsCamera = camera;
        }

        void Awake()
        {
            SoundBank.Build();
            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++) voices[i] = Source();
            calm = Source();
            driving = Source();
            calm.clip = SoundBank.Calm;
            driving.clip = SoundBank.Driving;
            calm.loop = driving.loop = true;
            driving.volume = 0f;
            calm.Play();
            driving.Play();
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
        }

        AudioSource Source()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            return source;
        }

        void Update()
        {
            // Fighting nearby lifts the driving music; it settles again over about twenty seconds
            combat = Mathf.MoveTowards(combat, 0f, Time.unscaledDeltaTime / 20f);
            float music = GameOptions.MusicVolume * 0.55f;
            float drive = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(combat * 1.5f));
            calm.volume = music * (1f - drive * 0.6f);
            driving.volume = music * drive;
            if (Mathf.Abs(driving.timeSamples - calm.timeSamples) > SoundBank.Rate / 10) driving.timeSamples = calm.timeSamples;
        }

        /// <summary>A sound in the world, quieter with distance from the camera's focus.</summary>
        public static void At(SoundKind kind, Vector3 position, float volume = 1f)
        {
            if (instance == null || instance.rtsCamera == null) return;
            Vector3 offset = position - instance.rtsCamera.Focus;
            offset.y = 0f;
            float near = 1f - offset.magnitude / Hearing;
            if (near <= 0f) return;
            Transform view = instance.rtsCamera.View.transform;
            float pan = Mathf.Clamp(Vector3.Dot(offset, view.right) / 40f, -0.8f, 0.8f);
            instance.Play(kind, volume * near * near, pan, true);
        }

        /// <summary>A sound without a place: signals and the interface.</summary>
        public static void Flat(SoundKind kind, float volume = 1f) => instance?.Play(kind, volume, 0f, false);

        /// <summary>Gunfire within hearing pulls the music towards the driving loop.</summary>
        public static void Fighting(Vector3 position)
        {
            if (instance == null || instance.rtsCamera == null) return;
            Vector3 offset = position - instance.rtsCamera.Focus;
            if (offset.x * offset.x + offset.z * offset.z < Hearing * Hearing) instance.combat = Mathf.Min(1f, instance.combat + 0.04f);
        }

        public static void Shot(DamageKind kind, Vector3 position)
        {
            Fighting(position);
            switch (kind)
            {
                case DamageKind.Pistol: At(SoundKind.Pistol, position, 0.5f); break;
                case DamageKind.Rifle: At(SoundKind.Rifle, position, 0.55f); break;
                case DamageKind.Sniper: At(SoundKind.Sniper, position, 0.8f); break;
                case DamageKind.Cannon: At(SoundKind.Cannon, position, 0.8f); break;
                case DamageKind.Shell: At(SoundKind.Shell, position, 0.9f); break;
                default: At(SoundKind.Launch, position, 0.7f); break;
            }
        }

        /// <summary>Radio acknowledgement of an order.</summary>
        public static void Radio() => Flat(Random.value < 0.5f ? SoundKind.Radio1 : SoundKind.Radio2, 0.7f);

        public static void Click() => Flat(SoundKind.Click, 0.5f);

        /// <summary>A signal tone for a message to the player; the base speaks only in tones.</summary>
        public static void Signal(string text, AlertKind kind)
        {
            SoundKind tone = text.Contains("torm") ? SoundKind.SignalStorm
                : text.StartsWith("Research complete") ? SoundKind.SignalResearch
                : kind == AlertKind.Warning ? SoundKind.SignalAttack
                : text.EndsWith("complete") || text.EndsWith("ready") ? SoundKind.SignalDone : SoundKind.SignalInfo;
            Flat(tone, tone == SoundKind.SignalStorm ? 0.7f : 0.6f);
        }

        void Play(SoundKind kind, float volume, float pan, bool vary)
        {
            // The same sound at most twenty times a second, so a firefight does not turn into noise
            int index = (int)kind;
            float now = Time.unscaledTime;
            if (now - lastPlayed[index] < 0.05f) return;
            lastPlayed[index] = now;
            AudioSource source = voices[next];
            next = (next + 1) % voices.Length;
            source.clip = SoundBank.Get(kind);
            source.volume = Mathf.Clamp01(volume) * GameOptions.EffectsVolume;
            source.panStereo = pan;
            source.pitch = vary ? Random.Range(0.94f, 1.06f) : 1f;
            source.Play();
        }
    }
}
