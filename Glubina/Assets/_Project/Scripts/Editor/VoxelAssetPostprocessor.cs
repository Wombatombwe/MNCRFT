using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Glubina.Project.Editor
{
    /// <summary>
    /// Import settings for people, enemies, weapons, trees, crops, bushes, greenhouses and props in Assets/_Project/Art: crisp texels, flat sides, normal maps,
    /// and walking clips that go round. Blocks have settings of their own and are left alone.
    /// </summary>
    sealed class VoxelAssetPostprocessor : AssetPostprocessor
    {
        const string ArtFolder = "Assets/_Project/Art/", BlocksFolder = "/Models/Blocks/", PeopleFolder = "/Characters/", TreesFolder = "/Trees/", CropsFolder = "/Crops/", WildFolder = "/Wild/", GreenhouseFolder = "/Greenhouse/";
        static readonly string[] NormalMaps = { "_Normal", "_Bump" };
        /// <summary>The words of a name: "HeroWalk", "hero_walk01" and "Hero|Walk" all have a walk, "Prune" has no run.</summary>
        static readonly Regex Words = new Regex("[A-Z]+(?![a-z])|[A-Z]?[a-z]+", RegexOptions.CultureInvariant);
        static readonly HashSet<string> Loops = new HashSet<string> { "idle", "idles", "idling", "walk", "walks", "walking", "run", "runs", "running", "strafe", "strafes", "strafing" };
        /// <summary>A clip that leads from one to another, or is over at some time, does not go round.</summary>
        static readonly HashSet<string> Once = new HashSet<string> { "start", "starting", "stop", "stopping", "begin", "end", "ending", "to", "attack", "attacking", "jump", "hit", "hits", "die", "dying", "death", "stagger" };

        bool IsOurs => assetPath.StartsWith(ArtFolder, StringComparison.Ordinal) && !assetPath.Contains(BlocksFolder);

        /// <summary>Raise this after changing the rules below, so existing files are imported again.</summary>
        public override uint GetVersion() => 9;
        /// <summary>After the general rules of the folder: what is set here counts.</summary>
        public override int GetPostprocessOrder() => 10;

        void OnPreprocessTexture()
        {
            if (!IsOurs) return;
            var importer = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            bool normals = Array.Exists(NormalMaps, end => name.EndsWith(end, StringComparison.OrdinalIgnoreCase));
            importer.textureType = normals ? TextureImporterType.NormalMap : TextureImporterType.Default;
            // A .meta without settings would make a cube of it.
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.sRGBTexture = !normals;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            if (!assetPath.Contains(TreesFolder)) return;
            // Bark goes on and on up the trunk; without this its last row is drawn out into stripes.
            importer.wrapModeU = TextureWrapMode.Clamp;
            importer.wrapModeV = TextureWrapMode.Repeat;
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
            bool plant = assetPath.Contains(TreesFolder) || assetPath.Contains(CropsFolder) || assetPath.Contains(WildFolder) || assetPath.Contains(GreenhouseFolder);
            if (!plant && !assetPath.Contains(PeopleFolder)) return;
            // Bones stay as they are, each with its name: weapons hang on them. Movements are played from code, frame by frame.
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.optimizeGameObjects = false;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            // Where the bones rest is read from the mesh.
            importer.isReadable = true;
        }

        void OnPreprocessAnimation()
        {
            if (!IsOurs) return;
            var importer = (ModelImporter)assetImporter;
            // Always from the file itself: clips stored by an earlier import would hide
            // what was changed in Blender. Clips are cut there, not by hand in Unity.
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            if (clips.Length == 0) return;
            foreach (ModelImporterClipAnimation clip in clips) clip.loopTime = GoesRound(clip.name);
            importer.clipAnimations = clips;
        }

        internal static bool GoesRound(string clip)
        {
            bool loops = false;
            foreach (Match word in Words.Matches(clip))
            {
                string lower = word.Value.ToLowerInvariant();
                if (Once.Contains(lower)) return false;
                loops |= Loops.Contains(lower);
            }
            return loops;
        }
    }
}
