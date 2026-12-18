using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace MarsGame.EditorTools
{
    /// <summary>Creates materials, scene and the Windows and Linux builds; in the menu under "Mars".</summary>
    public static class ProjectSetup
    {
        const string Generated = "Assets/Generated";
        const string ScenePath = "Assets/Scenes/Game.unity";

        static readonly Color FogColor = new Color(0.74f, 0.47f, 0.32f);

        [MenuItem("Mars/Set up project")]
        public static void Run()
        {
            AssetDatabase.Refresh();
            GameAssets assets = CreateAssets();
            VolumeProfile profile = CreateVolumeProfile();
            CreateScene(assets, profile);
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
            Debug.Log("[Mars] Project set up");
        }

        [MenuItem("Mars/Build Windows version")]
        public static void BuildRelease() => Build("Build/Windows", BuildOptions.None);

        /// <summary>Needs the Unity module "Linux Build Support (Mono)".</summary>
        [MenuItem("Mars/Build Linux version")]
        public static void BuildLinux() => Build("Build/Linux", BuildOptions.None, target: BuildTarget.StandaloneLinux64);

        /// <summary>Both release versions with one build stamp, so Windows and Linux players can meet in a LAN game.</summary>
        [MenuItem("Mars/Build Windows and Linux versions")]
        public static void BuildReleases()
        {
            WriteBuildStamp();
            Build("Build/Windows", BuildOptions.None, stamp: false);
            Build("Build/Linux", BuildOptions.None, target: BuildTarget.StandaloneLinux64, stamp: false);
        }

        /// <summary>Release-like player with the playtest code, for screenshots without the development watermark.</summary>
        public static void BuildGallery() => Build("Build/Gallery", BuildOptions.None, new[] { "GALLERY" });

        [MenuItem("Mars/Build test version")]
        public static void BuildDevelopment() => Build("Build/Test", BuildOptions.Development);

        /// <summary>Windows and Linux test versions with one build stamp, for a LAN test across both systems.</summary>
        public static void BuildDevelopmentBoth()
        {
            WriteBuildStamp();
            Build("Build/Test", BuildOptions.Development, stamp: false);
            Build("Build/TestLinux", BuildOptions.Development, target: BuildTarget.StandaloneLinux64, stamp: false);
        }

        static void Build(string folder, BuildOptions options, string[] defines = null,
            BuildTarget target = BuildTarget.StandaloneWindows64, bool stamp = true)
        {
            if (stamp) WriteBuildStamp();
            Run();
            Directory.CreateDirectory(folder);
            string program = target == BuildTarget.StandaloneLinux64 ? "Mars 2080.x86_64" : "Mars 2080.exe";
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = $"{folder}/{program}",
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                options = options,
                extraScriptingDefines = defines
            });
            if (report.summary.result != BuildResult.Succeeded) throw new BuildFailedException($"Build failed: {report.summary.totalErrors} errors");
            Debug.Log($"[Mars] Build finished: {folder}, {report.summary.totalSize / 1048576} MB");
        }

        /// <summary>The build time for the start page, so players can compare their builds (BuildInfo.Stamp).</summary>
        static void WriteBuildStamp()
        {
            const string path = "Assets/Resources/" + BuildInfo.StampResource + ".txt";
            Directory.CreateDirectory("Assets/Resources");
            File.WriteAllText(path, DateTime.Now.ToString("yyyyMMdd-HHmm", System.Globalization.CultureInfo.InvariantCulture));
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        static GameAssets CreateAssets()
        {
            var assets = LoadOrCreate<GameAssets>("GameAssets.asset");
            assets.TerrainMaterial = CreateMaterial("Terrain", "Mars/Terrain");
            assets.ModelMaterial = CreateMaterial("Model", "Mars/Model");
            assets.ModelMaterial.SetFloat("_DustHeight", 0.8f);
            assets.RockMaterial = CreateMaterial("Rock", "Mars/Model");
            assets.RockMaterial.SetFloat("_DustHeight", 0.01f);

            assets.SelectionMaterial = CreateMaterial("Selection", "Mars/Overlay");
            assets.SelectionMaterial.SetColor("_Color", new Color(0.35f, 1.5f, 1.9f, 0.9f));
            assets.SelectionMaterial.SetFloat("_ZOffset", -2f);
            assets.MarkerMaterial = CreateMaterial("Marker", "Mars/Overlay");
            assets.MarkerMaterial.SetColor("_Color", new Color(0.6f, 2f, 0.8f, 1f));
            assets.MarkerMaterial.SetFloat("_ZOffset", -2f);
            assets.DustMaterial = CreateMaterial("Dust", "Mars/Overlay");
            assets.DustMaterial.SetFloat("_Soft", 1f);

            assets.ArtMaterial = CreateMaterial("Art", "Mars/Art");
            assets.ArtMaterial.SetColor("_TeamColor", UnitManager.PlayerColor);
            assets.GlassMaterial = CreateMaterial("Glass", "Mars/Glass");
            assets.GhostMaterial = CreateMaterial("Ghost", "Mars/Ghost");
            assets.GroundMarkMaterial = CreateMaterial("GroundMark", "Mars/GroundMark");
            assets.SparkMaterial = CreateMaterial("Spark", "Mars/Overlay");
            assets.SparkMaterial.SetFloat("_Soft", 1f);
            assets.SparkMaterial.SetColor("_Color", new Color(6f, 5f, 4f, 3f));
            assets.ChipMaterial = CreateMaterial("Chip", "Mars/Overlay");
            assets.ChipMaterial.SetFloat("_Soft", 1f);
            assets.ChipMaterial.SetColor("_Color", new Color(1.1f, 1.1f, 1.1f, 2.5f));
            assets.ColonistModel = LoadModel("Colonist");
            assets.RiflemanModel = LoadModel("Rifleman");
            assets.RocketTrooperModel = LoadModel("RocketTrooper");
            assets.RoverModel = LoadModel("ScoutRover");
            assets.CombatRoverModel = LoadModel("CombatRover");
            assets.ScaffoldModel = LoadModel("Scaffold");
            assets.DepositsModel = LoadModel("Deposits");
            string[] buildings = Enum.GetNames(typeof(BuildingKind));
            assets.BuildingModels = Array.ConvertAll(buildings, LoadModel);
            assets.BuildingIcons = Array.ConvertAll(buildings, LoadIcon);
            // The Scout Rover's files keep their old name
            string[] units = Array.ConvertAll(Enum.GetNames(typeof(UnitKind)), name => name == nameof(UnitKind.Rover) ? "ScoutRover" : name);
            assets.UnitIcons = Array.ConvertAll(units, LoadIcon);
            assets.UnitModels = Array.ConvertAll(units, LoadModel);

            var panel = LoadOrCreate<PanelSettings>("PanelSettings.asset");
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/UI/MarsTheme.tss");
            if (panel.themeStyleSheet == null) throw new Exception("UI theme missing");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.match = 0.5f;
            EditorUtility.SetDirty(panel);

            assets.PanelSettings = panel;
            EditorUtility.SetDirty(assets);
            return assets;
        }

        static GameObject LoadModel(string name)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/{name}.fbx");
            return model != null ? model : throw new Exception($"Model {name} missing");
        }

        static Texture2D LoadIcon(string name)
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/UI/Icons/{name}.png");
            return icon != null ? icon : throw new Exception($"Icon {name} missing");
        }

        static Material CreateMaterial(string name, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new Exception($"Shader {shaderName} missing");
            string path = $"{Generated}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            EditorUtility.SetDirty(material);
            return material;
        }

        static T LoadOrCreate<T>(string fileName) where T : ScriptableObject
        {
            string path = $"{Generated}/{fileName}";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static VolumeProfile CreateVolumeProfile()
        {
            string path = $"{Generated}/MarsVolume.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var tonemapping = AddOverride<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.ACES);
            var bloom = AddOverride<Bloom>(profile);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.62f);
            var color = AddOverride<ColorAdjustments>(profile);
            color.postExposure.Override(0.18f);
            color.contrast.Override(2f);
            color.saturation.Override(-6f);
            var vignette = AddOverride<Vignette>(profile);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.5f);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        static T AddOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T component = profile.Add<T>();
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        static void CreateScene(GameAssets assets, VolumeProfile profile)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.86f, 0.74f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.74f, 0.52f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.46f, 0.26f, 0.18f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = 60f;
            RenderSettings.fogEndDistance = 290f;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.87f, 0.73f);
            sun.intensity = 2.1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.92f;
            sun.transform.rotation = Quaternion.Euler(40f, -62f, 0f);
            RenderSettings.sun = sun;

            var camera = new GameObject("Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            var view = camera.GetComponent<Camera>();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = FogColor;
            view.fieldOfView = 42f;
            view.nearClipPlane = 0.5f;
            view.farClipPlane = 420f;
            view.allowMSAA = true;
            camera.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            var rtsCamera = camera.AddComponent<RtsCamera>();

            var volume = new GameObject("Post processing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            var bootstrap = new GameObject("Game").AddComponent<GameBootstrap>();
            bootstrap.Configure(assets, rtsCamera);
            EditorUtility.SetDirty(bootstrap);

            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new Exception("Scene could not be saved");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.productName = "Mars 2080";
            PlayerSettings.companyName = "MarsGame";
            PlayerSettings.bundleVersion = BuildInfo.Version;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            SetAppIcon();
        }

        const string AppIconPath = "Assets/UI/AppIcon.png";

        /// <summary>Low-poly Mars for the taskbar, the window and the .exe (rendered in Blender).</summary>
        static void SetAppIcon()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(AppIconPath);
            if (importer == null) throw new Exception($"{AppIconPath} missing");
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconPath);
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        }
    }
}
