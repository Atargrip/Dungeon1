using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DungeonJam.EditorTools
{
    // Набор для блочной графики: пиксельные текстуры (Point-фильтр), материалы URP/Lit и меши из коробок.
    // UV считаются в метрах по осям коробки, а материал масштабирует их так, что везде 16 пикселей на метр —
    // поэтому «пиксель» одного размера на всех моделях, как в воксельном стиле.
    public static class VoxelKit
    {
        public const string TexDir = "Assets/_Game/Textures/Pixel";
        public const string MatDir = "Assets/_Game/Rendering/Materials/Voxel";
        public const string MeshDir = "Assets/_Game/Models/Generated";
        public const float TexelsPerMeter = 16f;

        public static void EnsureDirs()
        {
            Ensure(TexDir);
            Ensure(MatDir);
            Ensure(MeshDir);
        }

        public static void Ensure(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // ------------------------------------------------------------------ шум и цвет
        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>Цвет с яркостным шумом ±amount.</summary>
        public static Color Jitter(Color c, float n, float amount)
        {
            float k = 1f + (n - 0.5f) * 2f * amount;
            return new Color(c.r * k, c.g * k, c.b * k, 1f);
        }

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out var c);
            return c;
        }

        // ------------------------------------------------------------------ текстуры
        public static Texture2D Tex(string name, int size, Func<int, int, Color> pixel)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var c = pixel(x, y);
                    c.a = 1f;
                    px[y * size + x] = c;
                }
            t.SetPixels(px);
            string path = $"{TexDir}/{name}.png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Default;
            imp.filterMode = FilterMode.Point;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.mipmapEnabled = true;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.anisoLevel = 0;
            imp.sRGBTexture = true;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Текстура по «рисунку» из строк (снизу вверх задаётся строками сверху вниз) и палитре символов.</summary>
        public static Texture2D Sprite(string name, string[] rows, Dictionary<char, Color> palette, Color background, int seed = 0, float noise = 0.06f)
        {
            int size = rows.Length;
            return Tex(name, size, (x, y) =>
            {
                string row = rows[size - 1 - y];
                char ch = x < row.Length ? row[x] : '.';
                Color c = palette.TryGetValue(ch, out var pc) ? pc : background;
                return Jitter(c, Hash(x, y, seed), noise);
            });
        }

        // ------------------------------------------------------------------ материалы
        public static Material Mat(string name, Texture2D tex, float smoothness = 0.1f, float metallic = 0f,
            Color? emission = null, Texture2D emissionMap = null, Color? tint = null, float tiling = -1f)
        {
            string path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader) mat.shader = shader;

            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", tint ?? Color.white);
            float s = tiling > 0f ? tiling : tex != null ? TexelsPerMeter / tex.width : 1f;
            mat.SetTextureScale("_BaseMap", new Vector2(s, s));
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission ?? Color.black);
            mat.SetTexture("_EmissionMap", emissionMap);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Светящийся материал (огонь, глаза, руны): базовый цвет + HDR-эмиссия для Bloom.</summary>
        public static Material Glow(string name, Color baseColor, Color hdrEmission) =>
            Mat(name, null, 0.2f, 0f, hdrEmission, null, baseColor);

        // ------------------------------------------------------------------ меши
        private struct Face
        {
            public Vector3 n, u, v;
            public Face(Vector3 n, Vector3 u, Vector3 v) { this.n = n; this.u = u; this.v = v; }
        }

        // u — «вправо», v — «вверх» для зрителя, смотрящего на грань снаружи (текстуры не зеркалятся).
        private static readonly Face[] Faces =
        {
            new Face(Vector3.back, Vector3.right, Vector3.up),
            new Face(Vector3.forward, Vector3.left, Vector3.up),
            new Face(Vector3.right, Vector3.forward, Vector3.up),
            new Face(Vector3.left, Vector3.back, Vector3.up),
            new Face(Vector3.up, Vector3.right, Vector3.forward),
            new Face(Vector3.down, Vector3.right, Vector3.back),
        };

        /// <summary>Сборщик меша из коробок. Каждый материал — отдельный подмеш.</summary>
        public class VB
        {
            private readonly List<Vector3> verts = new List<Vector3>();
            private readonly List<Vector3> normals = new List<Vector3>();
            private readonly List<Vector2> uvs = new List<Vector2>();
            private readonly List<Material> mats = new List<Material>();
            private readonly List<List<int>> tris = new List<List<int>>();
            private int boxIndex;

            public bool IsEmpty => verts.Count == 0;

            /// <param name="fit">Растянуть текстуру на каждую грань целиком (эмблемы, обложки). Материал — с tiling 1.</param>
            /// <param name="uvSeed">Сдвиг узора, чтобы одинаковые коробки не выглядели копиями. -1 — по номеру коробки.</param>
            public VB Box(Vector3 center, Vector3 size, Material mat, Vector3 euler = default, bool fit = false, int uvSeed = -1)
            {
                if (mat == null) return this;
                int sub = mats.IndexOf(mat);
                if (sub < 0)
                {
                    mats.Add(mat);
                    tris.Add(new List<int>());
                    sub = mats.Count - 1;
                }
                var rot = Quaternion.Euler(euler);
                Vector3 h = size * 0.5f;
                int seed = uvSeed >= 0 ? uvSeed : boxIndex++;
                // Сдвиг на целое число «пикселей» — узор кирпича/камня не совпадает у соседних коробок.
                Vector2 shift = fit ? Vector2.zero : new Vector2(Mathf.Floor(Hash(seed, 3, 17) * 16f), Mathf.Floor(Hash(seed, 9, 41) * 16f)) / TexelsPerMeter;

                foreach (var f in Faces)
                {
                    float hn = Mathf.Abs(Vector3.Dot(h, f.n));
                    float hu = Mathf.Abs(Vector3.Dot(h, f.u));
                    float hv = Mathf.Abs(Vector3.Dot(h, f.v));
                    int start = verts.Count;
                    for (int i = 0; i < 4; i++)
                    {
                        float su = i >= 2 ? 1f : -1f;
                        float sv = i == 1 || i == 2 ? 1f : -1f;
                        Vector3 local = f.n * hn + f.u * (su * hu) + f.v * (sv * hv);
                        verts.Add(center + rot * local);
                        normals.Add(rot * f.n);
                        if (fit) uvs.Add(new Vector2(su * 0.5f + 0.5f, sv * 0.5f + 0.5f));
                        else
                        {
                            Vector3 p = center + local; // координаты по осям коробки (без поворота) — пиксели ровные
                            uvs.Add(new Vector2(Vector3.Dot(p, f.u), Vector3.Dot(p, f.v)) + shift);
                        }
                    }
                    var t = tris[sub];
                    t.Add(start); t.Add(start + 1); t.Add(start + 2);
                    t.Add(start); t.Add(start + 2); t.Add(start + 3);
                }
                return this;
            }

            /// <summary>Сохраняет меш ассетом (перезапись сохраняет GUID) и создаёт объект с рендерером.</summary>
            public MeshRenderer Spawn(string assetName, string goName, Transform parent, Vector3 localPos = default,
                ShadowCastingMode shadows = ShadowCastingMode.On)
            {
                var go = new GameObject(goName);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = localPos;
                if (IsEmpty) return null;
                var mesh = new Mesh { name = assetName };
                if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(verts);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.subMeshCount = mats.Count;
                for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i);
                mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, assetName);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = mats.ToArray();
                r.shadowCastingMode = shadows;
                return r;
            }
        }

        public static Mesh SaveMesh(Mesh mesh, string assetName)
        {
            string path = $"{MeshDir}/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            existing.name = assetName;
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        // ------------------------------------------------------------------ сохранение
        public static GameObject SavePrefab(GameObject go, string path)
        {
            Ensure(Path.GetDirectoryName(path).Replace('\\', '/'));
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        public static Light AddLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }
    }
}
