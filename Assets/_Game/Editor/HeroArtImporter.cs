using UnityEditor;
using UnityEngine;

namespace DungeonJam.EditorTools
{
    // Картинки героев (Art/Heroes/<Класс>.png и <Класс>_Card.png): настраивает импорт как Sprite
    // и прописывает их в ClassDefinition.portrait / fullArt по имени ассета класса.
    public static class HeroArtImporter
    {
        private const string ArtDir = "Assets/_Game/Art/Heroes";
        private const string ClassDir = "Assets/_Game/Data/Classes";

        [MenuItem("Tools/Dungeon/Apply Hero Art")]
        public static void Apply()
        {
            int assigned = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:ClassDefinition", new[] { ClassDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var cls = AssetDatabase.LoadAssetAtPath<ClassDefinition>(path);
                if (cls == null) continue;
                var card = LoadSprite($"{ArtDir}/{cls.name}_Card.png", 512);
                var full = LoadSprite($"{ArtDir}/{cls.name}.png", 1024);
                if (card == null && full == null) continue;
                cls.portrait = card;
                cls.fullArt = full;
                EditorUtility.SetDirty(cls);
                assigned++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[HeroArt] Картинки назначены классам: {assigned}");
        }

        private static Sprite LoadSprite(string path, int maxSize)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return null;
            bool dirty = imp.textureType != TextureImporterType.Sprite || imp.mipmapEnabled || imp.maxTextureSize != maxSize
                         || imp.spriteImportMode != SpriteImportMode.Single || imp.textureCompression != TextureImporterCompression.CompressedHQ;
            if (dirty)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.mipmapEnabled = false;
                imp.filterMode = FilterMode.Bilinear;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.maxTextureSize = maxSize;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.alphaIsTransparency = false;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
