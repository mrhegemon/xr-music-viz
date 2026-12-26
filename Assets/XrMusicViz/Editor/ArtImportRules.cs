using System;
using UnityEditor;
using UnityEngine;

namespace XrMusicViz.EditorTools
{
    /// <summary>Import settings for the generated app icons and the scene browser's thumbnails.</summary>
    sealed class ArtImportRules : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            bool icon = assetPath.StartsWith("Assets/XrMusicViz/Icon/", StringComparison.Ordinal);
            bool thumbnail = assetPath.StartsWith("Assets/XrMusicViz/Resources/Thumbs/", StringComparison.Ordinal);
            if (!icon && !thumbnail) return;

            var importer = (TextureImporter)assetImporter;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = icon;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.textureCompression = icon ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
        }
    }
}
