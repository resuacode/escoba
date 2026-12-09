using System.IO;
using UnityEditor;
using UnityEngine;

namespace Escoba.Editor.Art
{
    /// <summary>
    /// Ajustes de importación automáticos de los sprites de interfaz (<c>Assets/_Project/Art/UI/</c>):
    /// pixel art (filtro Point, sin mipmaps ni compresión), <see cref="UiSpriteGenerator.PixelScale"/>
    /// unidades del Canvas por píxel y bordes 9-slice de <see cref="UiSpriteGenerator.Borders"/>.
    /// </summary>
    public sealed class UiArtPostprocessor : AssetPostprocessor
    {
        private const string UiRoot = UiSpriteGenerator.UiFolder + "/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(UiRoot, System.StringComparison.Ordinal))
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f / UiSpriteGenerator.PixelScale;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.spriteBorder = UiSpriteGenerator.Borders.TryGetValue(Path.GetFileNameWithoutExtension(assetPath), out Vector4 border)
                ? border
                : Vector4.zero;
        }
    }
}
