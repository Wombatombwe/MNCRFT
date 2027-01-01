using System;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Glubina.Project.Editor
{
    /// <summary>
    /// Import settings for people, enemies, weapons, trees and props in Assets/_Project/Art: crisp texels, flat sides, normal maps,
    /// and walking clips that go round. Blocks have settings of their own and are left alone.
    /// </summary>
    sealed class VoxelAssetPostprocessor : AssetPostprocessor
    {
        const string ArtFolder = "Assets/_Project/Art/", BlocksFolder = "/Models/Blocks/";
        static readonly string[] NormalMaps = { "_Normal", "_Bump" };
        /// <summary>Whole words, so "Prune" is no run; "Walking" and "walk01" are walks.</summary>
        static readonly Regex Loops = new Regex("(?:^|[^a-z])(?:idle|walk|walking|run|running|strafe|strafing)(?![a-z])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        bool IsOurs => assetPath.StartsWith(ArtFolder, StringComparison.Ordinal) && !assetPath.Contains(BlocksFolder);

        /// <summary>Raise this after changing the rules below, so existing files are imported again.</summary>
        public override uint GetVersion() => 1;
        /// <summary>After the general rules of the folder: what is set here counts.</summary>
        public override int GetPostprocessOrder() => 10;

        void OnPreprocessTexture()
        {
            if (!IsOurs) return;
            var importer = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            bool normals = Array.Exists(NormalMaps, end => name.EndsWith(end, StringComparison.OrdinalIgnoreCase));
            importer.textureType = normals ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normals;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }

        void OnPreprocessModel()
        {
            if (!IsOurs) return;
            var importer = (ModelImporter)assetImporter;
            importer.importNormals = ModelImporterNormals.Calculate;
            importer.normalCalculationMode = ModelImporterNormalCalculationMode.Unweighted;
            importer.normalSmoothingAngle = 0f;
            // Corners lie on the grid of 1/32 m and must stay there.
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.meshOptimizationFlags = MeshOptimizationFlags.Everything;
            importer.importCameras = false;
            importer.importLights = false;
        }

        void OnPreprocessAnimation()
        {
            if (!IsOurs) return;
            var importer = (ModelImporter)assetImporter;
            // Always from the file itself: clips stored by an earlier import would hide what was changed in Blender.
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            if (clips.Length == 0) return;
            foreach (ModelImporterClipAnimation clip in clips) clip.loopTime = GoesRound(clip.name);
            importer.clipAnimations = clips;
        }

        internal static bool GoesRound(string clip) => Loops.IsMatch(clip);
    }
}
