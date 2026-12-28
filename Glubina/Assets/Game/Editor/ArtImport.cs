using UnityEditor;
using UnityEngine;

namespace Glubina.Editor
{
    /// <summary>Import settings for generated art, so regenerated files need no manual work.</summary>
    sealed class ArtImport : AssetPostprocessor
    {
        bool Ours => assetPath.StartsWith("Assets/Game/Resources/");

        // Raise this after changing the rules below, so existing files are imported again.
        public override uint GetVersion() => 5;

        void OnPreprocessTexture()
        {
            if (!Ours) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = assetPath.EndsWith("cracks.png");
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
