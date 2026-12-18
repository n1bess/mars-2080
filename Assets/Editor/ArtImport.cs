using UnityEditor;
using UnityEngine;

namespace MarsGame.EditorTools
{
    /// <summary>Fixed import rules for all models from Blender (Assets/Art).</summary>
    public sealed class ArtImport : AssetPostprocessor
    {
        static readonly string[] People = { "Colonist", "Rifleman", "RocketTrooper", "Sniper" };

        static readonly string[] Gestures = { "Wave", "Stretch", "WipeVisor", "Tablet", "Hop", "Die", "Fire", "PistolFire" };

        bool IsArt => assetPath.StartsWith("Assets/Art/");

        public override uint GetVersion() => 5;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/UI/Icons/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }

        void OnPreprocessModel()
        {
            if (!IsArt) return;
            var importer = (ModelImporter)assetImporter;
            bool animated = System.Array.IndexOf(People, System.IO.Path.GetFileNameWithoutExtension(assetPath)) >= 0;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importTangents = ModelImporterTangents.None;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.preserveHierarchy = true;
            importer.isReadable = false;
            importer.generateMeshLods = true;
            importer.animationType = animated ? ModelImporterAnimationType.Legacy : ModelImporterAnimationType.None;
            importer.importAnimation = animated;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
        }

        void OnPreprocessAnimation()
        {
            if (!IsArt) return;
            var importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.name = clip.name.Substring(clip.name.LastIndexOf('|') + 1);
                clip.wrapMode = System.Array.IndexOf(Gestures, clip.name) < 0 ? WrapMode.Loop : WrapMode.ClampForever;
            }
            importer.clipAnimations = clips;
        }
    }
}
