using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DungeonJam.Diorama.EditorTools
{
    /// <summary>
    /// Автономный генератор пиксельных текстур, нормалей, материалов URP и мешей только внутри Assets/_Game/DioramaMap.
    /// Никак не затрагивает основные ассеты и генераторы проекта.
    /// </summary>
    public static class DioramaKit
    {
        public const string RootDir = "Assets/_Game/DioramaMap";
        public const string TexDir = RootDir + "/Textures";
        public const string MatDir = RootDir + "/Materials";
        public const string MeshDir = RootDir + "/Models";
        public const string PrefabDir = RootDir + "/Prefabs";
        public const string RenderDir = RootDir + "/Rendering";
        public const float TexelsPerMeter = 16f;

        public static void EnsureDirs()
        {
            Ensure(TexDir);
            Ensure(MatDir);
            Ensure(MeshDir);
            Ensure(PrefabDir);
            Ensure(RenderDir);
        }

        public static void Ensure(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // ---------------- шум и цвета ----------------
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

        public static int Mod(int v, int m) => ((v % m) + m) % m;

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out var c);
            return c;
        }

        public static Color Jitter(Color c, float n, float amount)
        {
            float k = 1f + (n - 0.5f) * 2f * amount;
            return new Color(c.r * k, c.g * k, c.b * k, 1f);
        }

        public static float TileNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int W(int v) => Mod(v, period);
            float a = Hash(W(x0), W(y0), seed), b = Hash(W(x0 + 1), W(y0), seed);
            float c = Hash(W(x0), W(y0 + 1), seed), d = Hash(W(x0 + 1), W(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        public static float TileFbm(int px, int py, int size, int cells, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += TileNoise(px * cells / (float)size, py * cells / (float)size, cells, seed + o * 31) * amp;
                norm += amp;
                amp *= 0.5f;
                cells *= 2;
            }
            return sum / norm;
        }

        // ---------------- текстуры ----------------
        public struct TexPair { public Texture2D albedo, normal; }

        public static Texture2D Tex(string name, int size, Func<int, int, Color> pixel)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var c = pixel(x, y);
                    c.a = 1f;
                    px[y * size + x] = c;
                }
            return WriteTex(name, size, size, px, false);
        }

        public static TexPair TexH(string name, int size, Func<int, int, (Color c, float h)> pixel, float strength = 2.6f)
        {
            var px = new Color[size * size];
            var hgt = new float[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var (c, h) = pixel(x, y);
                    c.a = 1f;
                    px[y * size + x] = c;
                    hgt[y * size + x] = h;
                }
            var nrm = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float l = hgt[y * size + Mod(x - 1, size)], r = hgt[y * size + Mod(x + 1, size)];
                    float d = hgt[Mod(y - 1, size) * size + x], u = hgt[Mod(y + 1, size) * size + x];
                    var n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                    nrm[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            return new TexPair { albedo = WriteTex(name, size, size, px, false), normal = WriteTex(name + "_N", size, size, nrm, true) };
        }

        public static Texture2D TexAlpha(string name, int w, int h, Func<int, int, Color> pixel, bool point)
        {
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) px[y * w + x] = pixel(x, y);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels(px);
            string path = $"{TexDir}/{name}.png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Default;
            imp.filterMode = point ? FilterMode.Point : FilterMode.Bilinear;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.mipmapEnabled = !point;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.alphaIsTransparency = true;
            imp.sRGBTexture = true;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D WriteTex(string name, int w, int h, Color[] px, bool normalMap)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, normalMap);
            t.SetPixels(px);
            string path = $"{TexDir}/{name}.png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.filterMode = FilterMode.Point;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.mipmapEnabled = true;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.anisoLevel = 0;
            imp.sRGBTexture = !normalMap;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------- процедурные узоры ----------------
        public static TexPair GrassTex(string name, int seed, Color dark, Color mid, Color light, Color? speck = null, float speckChance = 0f)
        {
            return TexH(name, 128, (x, y) =>
            {
                int q = x & ~1, r = y & ~1;
                float big = TileFbm(q, r, 128, 4, 3, seed);
                float fine = Hash(q, r, seed + 1);
                Color c = big < 0.42f ? dark : big > 0.62f ? light : mid;
                c = Color.Lerp(c, mid, fine * 0.25f);
                float h = 0.45f + (big - 0.5f) * 0.5f + (fine - 0.5f) * 0.2f;
                if (speck.HasValue && Hash(q, r, seed + 9) < speckChance) { c = speck.Value; h = 0.85f; }
                return (Jitter(c, Hash(x, y, seed + 2), 0.05f), h);
            }, 2.0f);
        }

        public static TexPair SoilTex(string name, int seed, Color dark, Color mid, Color light)
        {
            return TexH(name, 64, (x, y) =>
            {
                int q = x & ~1, r = y & ~1;
                float f = TileFbm(q, r, 64, 4, 3, seed);
                Color c = f < 0.42f ? dark : f > 0.6f ? light : mid;
                if (Hash(q, r, seed + 3) < 0.04f) c = light * 1.15f;
                return (Jitter(c, Hash(x, y, seed + 1), 0.06f), f);
            }, 2.0f);
        }

        public static TexPair CobbleTex(string name, int seed, Color stone, Color grout, Color? moss = null, float mossChance = 0f)
        {
            return TexH(name, 128, (x, y) =>
            {
                int cell = 16;
                int row = y / cell, ox = (row % 2) * (cell / 2);
                int xx = x + ox, col = xx / cell;
                int lx = Mod(xx, cell), ly = y % cell;
                bool edge = lx == 0 || ly == 0;
                float tone = 0.82f + 0.34f * Hash(col, row, seed);
                if (edge)
                {
                    bool m = moss.HasValue && TileFbm(x, y, 128, 6, 2, seed + 5) > (1f - mossChance);
                    return (Jitter(m ? moss.Value : grout, Hash(x, y, seed + 1), 0.07f), m ? 0.4f : 0.1f);
                }
                float bevel = Mathf.Min(Mathf.Min(lx, cell - 1 - lx), Mathf.Min(ly, cell - 1 - ly));
                Color c = stone * tone;
                float h = 0.55f + Mathf.Clamp01(bevel / 3f) * 0.35f;
                return (Jitter(c, Hash(x, y, seed + 2), 0.05f), h);
            }, 2.2f);
        }

        public static TexPair PlanksTex(string name, int seed, int size, int plank, Color wood, Color gap, bool alongX = true)
        {
            return TexH(name, size, (px, py) =>
            {
                int x = alongX ? px : py, y = alongX ? py : px;
                int row = y / plank, ly = y % plank;
                int len = size >> (int)(Hash(row, 1, seed) * 2f);
                int along = Mod(x + (int)(Hash(row, 0, seed) * size), size);
                int seg = along / len, inSeg = along % len;
                if (ly == 0 || inSeg == 0) return (Jitter(gap, Hash(px, py, seed + 1), 0.06f), 0.1f);
                float tone = 0.84f + 0.32f * Hash(row * 7 + seg, 2, seed);
                Color c = wood * tone;
                if (Mod(ly, 3) == 0 && Hash(x / 4, row, seed + 3) < 0.4f) c *= 0.88f;
                return (Jitter(c, Hash(px, py, seed + 4), 0.05f), 0.7f);
            }, 2.0f);
        }

        public static TexPair RockTex(string name, int seed, int size, Color dark, Color mid, Color light, Color accent,
            bool wet, bool mossy, Color[] oreColors, float oreChance, out Texture2D glow)
        {
            var ore = new Color[size * size];
            bool anyOre = false;
            var pair = TexH(name, size, (x, y) =>
            {
                int q = x & ~1, r = y & ~1;
                float warp = TileFbm(q, r, size, 2, 2, seed + 5);
                float band = (r + warp * 18f) / 8f;
                int layer = Mod(Mathf.FloorToInt(band), size / 8);
                float inBand = band - Mathf.Floor(band);
                float layerTint = 0.84f + 0.28f * Hash(layer, 0, seed + 3);
                float baseN = TileFbm(q, r, size, 8, 3, seed);
                float crackN = TileFbm(q, r, size, 4, 3, seed + 11);
                bool crack = Mathf.Abs(crackN - 0.5f) < 0.02f;
                bool groove = inBand < 0.12f && Hash(q / 4, layer, seed + 13) < 0.65f;

                Color c = (baseN < 0.4f ? dark : baseN > 0.6f ? light : mid) * layerTint;
                float big = TileFbm(x, y, size, 2, 2, seed + 21);
                c = Color.Lerp(c, accent, Mathf.Clamp01((big - 0.45f) * 1.2f));
                float h = 0.45f + (baseN - 0.5f) * 0.8f;

                if (mossy && TileFbm(q, r, size, 4, 3, seed + 41) > 0.56f)
                {
                    c = Color.Lerp(Hex("285240"), Hex("447d58"), Hash(q, r, seed + 42));
                    h += 0.18f;
                }
                if (wet && Hash(q / 2, 0, seed + 52) < 0.22f && TileNoise(q / 2f, r / 16f, size / 2, seed + 51) > 0.45f)
                    c = Color.Lerp(c, Hex("13343b"), 0.5f);
                if (groove) { c *= 0.75f; h -= 0.25f; }
                if (crack) { c = dark * 0.5f; h = 0.05f; }

                int idx = y * size + x;
                if (!crack && oreColors != null && baseN > 0.5f && Hash(q / 2, r / 2, seed + 7) < oreChance)
                {
                    ore[idx] = oreColors[(int)(Hash(q / 2, r / 2, seed + 9) * oreColors.Length) % oreColors.Length];
                    c = ore[idx];
                    h += 0.28f;
                    anyOre = true;
                }
                else ore[idx] = Color.black;
                return (Jitter(c, Hash(x, y, seed + 1), 0.05f), h);
            }, 2.4f);
            glow = anyOre ? Tex(name + "Glow", size, (x, y) => ore[y * size + x]) : null;
            return pair;
        }

        // ---------------- материалы ----------------
        public static Material Mat(string name, Texture2D tex, float smoothness = 0.12f, float metallic = 0f,
            Color? emission = null, Texture2D emissionMap = null, Color? tint = null, float tiling = -1f)
        {
            string path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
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
            mat.SetTexture("_BumpMap", null);
            mat.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material MatN(string name, TexPair tex, float smoothness = 0.12f, float bumpScale = 1f,
            Color? emission = null, Texture2D emissionMap = null, float tiling = -1f)
        {
            var mat = Mat(name, tex.albedo, smoothness, 0f, emission, emissionMap, null, tiling);
            mat.SetTexture("_BumpMap", tex.normal);
            mat.SetFloat("_BumpScale", bumpScale);
            mat.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material Glow(string name, Color baseColor, Color hdrEmission) =>
            Mat(name, null, 0.2f, 0f, hdrEmission, null, baseColor);

        public static Material WaterMat(string name, Texture2D tex, Color emission, float smoothness = 0.84f, float alpha = 0.88f)
        {
            var mat = Mat(name, tex, smoothness, 0f, emission, null, new Color(1f, 1f, 1f, alpha));
            if (alpha < 0.99f)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------- сборщик мешей (коробки + бесшовные грани) ----------------
        public struct Face
        {
            public Vector3 n, u, v;
            public Face(Vector3 n, Vector3 u, Vector3 v) { this.n = n; this.u = u; this.v = v; }
        }

        public static readonly Face[] Faces =
        {
            new Face(Vector3.back, Vector3.right, Vector3.up),     // 0: -Z
            new Face(Vector3.forward, Vector3.left, Vector3.up),   // 1: +Z
            new Face(Vector3.right, Vector3.forward, Vector3.up),  // 2: +X
            new Face(Vector3.left, Vector3.back, Vector3.up),      // 3: -X
            new Face(Vector3.up, Vector3.right, Vector3.forward),  // 4: +Y
            new Face(Vector3.down, Vector3.right, Vector3.back),   // 5: -Y
        };

        public class VB
        {
            private readonly List<Vector3> verts = new List<Vector3>();
            private readonly List<Vector3> normals = new List<Vector3>();
            private readonly List<Vector2> uvs = new List<Vector2>();
            private readonly List<Material> mats = new List<Material>();
            private readonly List<List<int>> tris = new List<List<int>>();
            private int boxIndex;

            public bool IsEmpty => verts.Count == 0;

            private int Sub(Material mat)
            {
                int sub = mats.IndexOf(mat);
                if (sub < 0) { mats.Add(mat); tris.Add(new List<int>()); sub = mats.Count - 1; }
                return sub;
            }

            /// <summary>Добавляет одну грань (для бесшовного ландшафта без внутренних перегородок и швов).</summary>
            public VB Quad(Vector3 center, int faceIndex, float width, float height, Material mat, bool worldUv = true)
            {
                if (mat == null) return this;
                int sub = Sub(mat);
                var f = Faces[faceIndex];
                float hw = width * 0.5f, hh = height * 0.5f;
                int start = verts.Count;
                for (int i = 0; i < 4; i++)
                {
                    float su = i >= 2 ? 1f : -1f;
                    float sv = i == 1 || i == 2 ? 1f : -1f;
                    Vector3 p = center + f.u * (su * hw) + f.v * (sv * hh);
                    verts.Add(p);
                    normals.Add(f.n);
                    uvs.Add(worldUv ? new Vector2(Vector3.Dot(p, f.u), Vector3.Dot(p, f.v)) : new Vector2(su * 0.5f + 0.5f, sv * 0.5f + 0.5f));
                }
                var t = tris[sub];
                t.Add(start); t.Add(start + 1); t.Add(start + 2);
                t.Add(start); t.Add(start + 2); t.Add(start + 3);
                return this;
            }

            public VB Box(Vector3 center, Vector3 size, Material mat, Vector3 euler = default, bool worldUv = false, int uvSeed = -1)
            {
                if (mat == null) return this;
                int sub = Sub(mat);
                var rot = Quaternion.Euler(euler);
                Vector3 h = size * 0.5f;
                int seed = uvSeed >= 0 ? uvSeed : boxIndex++;
                Vector2 shift = worldUv ? Vector2.zero : new Vector2(Mathf.Floor(Hash(seed, 3, 17) * 256f), Mathf.Floor(Hash(seed, 9, 41) * 256f)) / TexelsPerMeter;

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
                        Vector3 wp = center + rot * local;
                        verts.Add(wp);
                        normals.Add(rot * f.n);
                        Vector3 uvSource = worldUv ? wp : center + local;
                        uvs.Add(new Vector2(Vector3.Dot(uvSource, f.u), Vector3.Dot(uvSource, f.v)) + shift);
                    }
                    var t = tris[sub];
                    t.Add(start); t.Add(start + 1); t.Add(start + 2);
                    t.Add(start); t.Add(start + 2); t.Add(start + 3);
                }
                return this;
            }

            public MeshRenderer Spawn(string assetName, string goName, Transform parent, Vector3 localPos = default,
                ShadowCastingMode shadows = ShadowCastingMode.On)
            {
                if (IsEmpty) return null;
                var go = new GameObject(goName);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = localPos;
                var mesh = new Mesh { name = assetName };
                if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(verts);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.subMeshCount = mats.Count;
                for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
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
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            existing.name = assetName;
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        public static GameObject SavePrefab(GameObject go, string path)
        {
            Ensure(Path.GetDirectoryName(path).Replace('\\', '/'));
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        public static Light AddLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range, bool flicker = false)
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
            if (flicker) go.AddComponent<TorchFlicker>();
            return l;
        }
    }
}
