using UnityEditor;
using UnityEngine;

namespace Glubina.Editor
{
    /// <summary>Import settings for generated art, so regenerated files need no manual work.</summary>
    sealed class ArtImport : AssetPostprocessor
    {
        bool Ours => assetPath.StartsWith("Assets/Game/Resources/");

        // Raise this after changing the rules below, so existing files are imported again.
        public override uint GetVersion() => 2;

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
            bool stream = assetPath.Contains("ambience");
            settings.loadType = stream ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = stream ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = true;
        }
    }
}
