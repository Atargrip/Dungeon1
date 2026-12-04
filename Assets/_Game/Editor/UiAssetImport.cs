using UnityEditor;
using UnityEngine;

namespace DungeonJam.EditorTools
{
    // Картинки интерфейса (Resources/UI) — спрайты без сглаживания и сжатия, чтобы пиксели оставались чёткими.
    // Пиксельные шрифты (Resources/Fonts) — растеризация с хинтингом.
    public class UiAssetImport : AssetPostprocessor
    {
        private const string UiDir = "Assets/_Game/Resources/UI/";
        private const string FontDir = "Assets/_Game/Resources/Fonts/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(UiDir)) return;
            var imp = (TextureImporter)assetImporter;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.filterMode = FilterMode.Point;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.maxTextureSize = 2048;
        }

        private void OnPreprocessAsset()
        {
            if (!assetPath.StartsWith(FontDir) || !assetPath.EndsWith(".ttf")) return;
            if (assetImporter is TrueTypeFontImporter f)
            {
                f.fontRenderingMode = FontRenderingMode.HintedRaster;
                f.fontTextureCase = FontTextureCase.Dynamic;
            }
        }
    }
}
