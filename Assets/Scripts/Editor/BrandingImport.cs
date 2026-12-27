using UnityEditor;
using UnityEngine;

namespace GheeTown.EditorTools
{
    /// <summary>Keeps the logo and icon at their own size and shape, uncompressed.</summary>
    public class BrandingImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("Branding/")) return; var t = (TextureImporter)assetImporter; t.npotScale = TextureImporterNPOTScale.None; t.mipmapEnabled = true; t.filterMode = FilterMode.Trilinear;   // it is drawn much smaller than it is
            t.alphaIsTransparency = true; t.wrapMode = TextureWrapMode.Clamp; t.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
