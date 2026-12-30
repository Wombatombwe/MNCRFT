using UnityEditor;
using UnityEngine;

namespace Glubina.Editor
{
    /// <summary>Import settings for generated art, so regenerated files need no manual work.</summary>
    sealed class ArtImport : AssetPostprocessor
    {
        bool Ours => assetPath.StartsWith("Assets/Game/Resources/");

        // Raise this after changing the rules below, so existing files are imported again.
        public override uint GetVersion() => 10;

        void OnPreprocessTexture()
        {
            if (!Ours) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = assetPath.Contains("sculpt_solid") ? 8192 : 4096;
            // A plain average of four never mixes neighbours of the atlas: their sides are powers of two.
            importer.mipmapEnabled = true;
            importer.mipmapFilter = TextureImporterMipFilter.BoxFilter;
            importer.mipMapsPreserveCoverage = assetPath.EndsWith("plants.png");
            importer.alphaTestReferenceValue = 0.4f;
            importer.sRGBTexture = !assetPath.EndsWith("relief.png");
            // On Linux the game is only tested, on machines that draw in software and are very slow at unpacking.
            bool packed = context.selectedBuildTarget != BuildTarget.StandaloneLinux64 && assetPath.Contains("Textures/sculpt") && !assetPath.EndsWith("plants.png");
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = packed ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
            bool drawn = assetPath.Contains("/ui/") || assetPath.Contains("Textures/items");
            importer.alphaIsTransparency = assetPath.EndsWith("cracks.png") || drawn;
            // Small pictures of the interface stay crisp.
            if (drawn) importer.mipMapBias = -0.6f;
        }

        void OnPreprocessModel()
        {
            if (!Ours) return;
            var importer = (ModelImporter)assetImporter;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importCameras = false;
            importer.importLights = false;
        }

        void OnPreprocessAudio()
        {
            if (!Ours) return;
            var importer = (AudioImporter)assetImporter;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            bool music = assetPath.Contains("/Music/"), stream = music || assetPath.Contains("ambience");
            // The two parts of a fight are read as numbers and mixed by the game, which needs them unpacked for a moment.
            bool fight = music && (assetPath.Contains("siege") || assetPath.Contains("keeper"));
            settings.loadType = stream && !fight ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.preloadAudioData = !fight;
            importer.loadInBackground = fight;
            settings.compressionFormat = stream ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            if (music) settings.quality = 0.6f;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = !music;
        }
    }
}
