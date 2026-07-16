using System;
using UnityEditor;

namespace ObliteratusAI.EditorTools
{
    /// <summary>
    /// Import settings for the stylized city packs (ITHappy Cartoon City
    /// Free and the KayKit City Builder Bits / Forest Nature packs). Same
    /// conventions as the Quaternius processor: static scenery only, no
    /// animation or scene extras, readable meshes for baking.
    /// </summary>
    internal sealed class StylizedCityImportProcessor : AssetPostprocessor
    {
        internal const string CartoonCityRoot = "Assets/ThirdParty/ITHappy/CartoonCityFree";
        internal const string CityBitsRoot = "Assets/ThirdParty/KayLousberg/CityBuilderBits";
        internal const string ForestRoot = "Assets/ThirdParty/KayLousberg/ForestNaturePack";
        internal const string StylizedNatureRoot =
            "Assets/ThirdParty/Quaternius/UltimateStylizedNature";

        public override uint GetVersion()
        {
            return 2;
        }

        private static bool IsStylizedPack(string path)
        {
            return path.StartsWith(CartoonCityRoot, StringComparison.Ordinal)
                || path.StartsWith(CityBitsRoot, StringComparison.Ordinal)
                || path.StartsWith(ForestRoot, StringComparison.Ordinal)
                || path.StartsWith(StylizedNatureRoot, StringComparison.Ordinal);
        }

        private void OnPreprocessModel()
        {
            if (!IsStylizedPack(assetPath))
            {
                return;
            }

            ModelImporter importer = (ModelImporter)assetImporter;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.importConstraints = false;
            importer.addCollider = false;
            importer.isReadable = true;
            importer.meshCompression = ModelImporterMeshCompression.Off;
        }

        private void OnPreprocessTexture()
        {
            if (!IsStylizedPack(assetPath))
            {
                return;
            }

            TextureImporter importer = (TextureImporter)assetImporter;
            importer.maxTextureSize = assetPath.StartsWith(
                StylizedNatureRoot, StringComparison.Ordinal)
                    ? 1024
                    : 2048;
            importer.mipmapEnabled = true;
            importer.isReadable = false;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.compressionQuality = 70;
            importer.wrapMode = UnityEngine.TextureWrapMode.Repeat;

            string fileName = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (assetPath.StartsWith(StylizedNatureRoot, StringComparison.Ordinal)
                && (fileName.IndexOf("Leaves", StringComparison.OrdinalIgnoreCase) >= 0
                    || fileName.IndexOf("Flowers", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                importer.alphaIsTransparency = true;
            }
            if (fileName.EndsWith("_Normal", StringComparison.OrdinalIgnoreCase))
            {
                importer.textureType = TextureImporterType.NormalMap;
            }
            else if (fileName.EndsWith("_Roughness", StringComparison.OrdinalIgnoreCase))
            {
                importer.sRGBTexture = false;
            }
        }
    }
}
