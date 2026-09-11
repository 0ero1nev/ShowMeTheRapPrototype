using UnityEditor;
using UnityEngine;

public sealed class ViralGiftTextureImporter : AssetPostprocessor
{
    private const string GiftFolder =
        "Assets/Resources/Art/Viral/Gifts/";

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(GiftFolder,
                System.StringComparison.Ordinal)) return;
        var importer = (TextureImporter)assetImporter;
        importer.alphaIsTransparency = true;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 256;
        importer.wrapMode = TextureWrapMode.Clamp;
    }
}
