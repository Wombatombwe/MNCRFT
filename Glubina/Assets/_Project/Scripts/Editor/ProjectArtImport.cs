using UnityEditor;
using UnityEngine;

namespace Glubina.Project.Editor
{
    /// <summary>Import settings for everything in Assets/_Project/Art: crisp texels, flat sides, nothing to set by hand.</summary>
    sealed class ProjectArtImport : AssetPostprocessor
    {
        const string ArtFolder = "Assets/_Project/Art/";
        const float FlatShadingAngle = 0f;

        bool IsProjectArt => assetPath.StartsWith(ArtFolder, System.StringComparison.Ordinal);

        /// <summary>Raise this after changing the rules below, so existing files are imported again.</summary>
        public override uint GetVersion() => 3;

        void OnPreprocessTexture()
        {
            if (!IsProjectArt) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            // A picture without a whole .meta comes in as a cube map.
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            // Pieces of the picture lie one texel apart, so smaller copies would mix them.
            importer.mipmapEnabled = false;
        }

        void OnPreprocessModel()
        {
            if (!IsProjectArt) return;
            var importer = (ModelImporter)assetImporter;
            importer.importNormals = ModelImporterNormals.Calculate;
            importer.normalSmoothingAngle = FlatShadingAngle;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.importCameras = false;
            importer.importLights = false;
            // Models without bones get no Animator.
            if (assetPath.Contains("/Models/Blocks/")) importer.animationType = ModelImporterAnimationType.None;
        }
    }
}
