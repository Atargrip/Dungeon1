using UnityEditor;
using UnityEngine;

namespace DungeonJam.EditorTools
{
    // Префаб атмосферы основной карты: туман, блики, солнечные лучи. Бросить в сцену карты — дальше он
    // сам ездит за камерой и подстраивается под солнце/туман, которые выставляет атмосфера карты.
    public static class MapAtmosphereFxBuilder
    {
        public const string PrefabPath = "Assets/_Game/Prefabs/World/MapAtmosphereFx.prefab";

        [MenuItem("Tools/Dungeon/Build Map Atmosphere FX")]
        public static GameObject Build()
        {
            string dir = VoxelKit.MatDir;
            var mist = AssetDatabase.LoadAssetAtPath<Material>($"{dir}/FX_Mist.mat");
            if (mist == null)
            {
                // FX-материалы создаёт сборщик арен.
                ArenaPrefabBuilder.Build(false);
                mist = AssetDatabase.LoadAssetAtPath<Material>($"{dir}/FX_Mist.mat");
            }
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var root = existing != null ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("MapAtmosphereFx");
            try
            {
                var fx = root.GetComponent<MapAtmosphereFx>();
                if (fx == null) fx = root.AddComponent<MapAtmosphereFx>();
                fx.mist = mist;
                fx.glint = AssetDatabase.LoadAssetAtPath<Material>($"{dir}/FX_Glint.mat");
                fx.ray = AssetDatabase.LoadAssetAtPath<Material>($"{dir}/FX_Ray.mat");
                fx.pixelAdd = AssetDatabase.LoadAssetAtPath<Material>($"{dir}/FX_PixelAdd.mat");
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                if (existing != null) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
        }
    }
}
