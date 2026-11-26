using UnityEditor;
using UnityEngine;

namespace Editor
{
    /// <summary>
    /// Applies PC DXT5 + Crunch texture compression on world repeating surfaces while
    /// preserving uncompressed point/bilinear clarity for crisp HUD icons.
    /// </summary>
    public sealed class WorldTextureImportOptimizer : AssetPostprocessor
    {
        private const string FloorGridPath = "Assets/Textures/Tex_TacticalFloorGrid.png";

        private void OnPreprocessTexture()
        {
            if (assetPath != FloorGridPath) return;
            if (assetImporter is not TextureImporter importer) return;
            ApplyWorldCompression(importer);
        }

        [MenuItem("Vanguard/Tools/Optimize World Texture Compression")]
        public static void OptimizeWorldTextures()
        {
            var importer = AssetImporter.GetAtPath(FloorGridPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("[WorldTextureImportOptimizer] Missing world texture at " + FloorGridPath);
                return;
            }

            if (ApplyWorldCompression(importer))
            {
                importer.SaveAndReimport();
            }
            Debug.Log("[WorldTextureImportOptimizer] Applied DXT5 + Crunch compression to " + FloorGridPath);
        }

        private static bool ApplyWorldCompression(TextureImporter importer)
        {
            var dirty = false;

            if (importer.textureCompression != TextureImporterCompression.Compressed)
            {
                importer.textureCompression = TextureImporterCompression.Compressed;
                dirty = true;
            }
            if (!importer.crunchedCompression)
            {
                importer.crunchedCompression = true;
                dirty = true;
            }
            if (importer.compressionQuality != 75)
            {
                importer.compressionQuality = 75;
                dirty = true;
            }

            var standalone = importer.GetPlatformTextureSettings("Standalone");
            if (!standalone.overridden || standalone.format != TextureImporterFormat.DXT5 || !standalone.crunchedCompression || standalone.compressionQuality != 75)
            {
                standalone.name = "Standalone";
                standalone.overridden = true;
                standalone.maxTextureSize = 1024;
                standalone.format = TextureImporterFormat.DXT5;
                standalone.textureCompression = TextureImporterCompression.Compressed;
                standalone.crunchedCompression = true;
                standalone.compressionQuality = 75;
                importer.SetPlatformTextureSettings(standalone);
                dirty = true;
            }

            return dirty;
        }
    }
}
