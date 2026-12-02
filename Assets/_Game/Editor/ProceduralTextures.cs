using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DungeonJam.EditorTools
{
    // Процедурные текстуры камня: карта высот → albedo + карта нормалей (PNG с правильным импортом).
    // Замените на свои текстуры в материалах Assets/_Game/Rendering/Materials — код менять не нужно.
    public static class ProceduralTextures
    {
        public const string TexDir = "Assets/_Game/Rendering/Textures";

        public struct Result
        {
            public Texture2D albedo;
            public Texture2D normal;
        }

        /// <summary>Каменные плиты: cells×cells плит со швами, вариацией цвета и трещинами.</summary>
        public static Result Flagstones(string name, int seed, int cells, Color baseColor, Color groutColor, int size = 512)
        {
            var rng = new System.Random(seed);
            int n = cells;
            // Немного «неровная» сетка — плиты разного размера.
            float[] cutsX = Cuts(n, rng), cutsY = Cuts(n, rng);
            var tint = new float[n * n];
            for (int i = 0; i < tint.Length; i++) tint[i] = 0.8f + (float)rng.NextDouble() * 0.35f;
            float ox = (float)rng.NextDouble() * 100f, oy = (float)rng.NextDouble() * 100f;

            return Build(name, size, 4f, (u, v) =>
            {
                int cx = Cell(u, cutsX), cy = Cell(v, cutsY);
                float edge = Mathf.Min(EdgeDist(u, cutsX, cx), EdgeDist(v, cutsY, cy)) * n;
                float stone = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((edge - 0.03f) / 0.07f));
                float noise = Fbm(u * 8f + ox, v * 8f + oy);
                float crack = Mathf.Clamp01(1f - Mathf.Abs(Fbm(u * 3f + oy, v * 3f + ox) - 0.5f) * 40f) * 0.5f;
                float h = stone * (0.75f + noise * 0.25f - crack * 0.3f);
                float t = tint[(cx * 7 + cy * 13) % tint.Length];
                Color c = Color.Lerp(groutColor, baseColor * t * (0.85f + noise * 0.3f), stone);
                c *= 1f - crack * 0.35f;
                return (h, c);
            });
        }

        /// <summary>Кирпичная кладка: rows рядов, cols кирпичей в ряду, со сдвигом через ряд.</summary>
        public static Result Bricks(string name, int seed, int rows, int cols, Color baseColor, Color mortarColor, int size = 512)
        {
            var rng = new System.Random(seed);
            var tint = new float[rows * cols * 2];
            for (int i = 0; i < tint.Length; i++) tint[i] = 0.75f + (float)rng.NextDouble() * 0.4f;
            float o = (float)rng.NextDouble() * 100f;

            return Build(name, size, 5f, (u, v) =>
            {
                float fy = v * rows;
                int row = Mathf.FloorToInt(fy);
                float fx = u * cols + (row % 2 == 0 ? 0f : 0.5f);
                int col = Mathf.FloorToInt(fx);
                float ex = Mathf.Min(fx - col, 1f - (fx - col)) / cols;
                float ey = Mathf.Min(fy - row, 1f - (fy - row)) / rows;
                float edge = Mathf.Min(ex, ey);
                float brick = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((edge - 0.008f) / 0.02f));
                float noise = Fbm(u * 10f + o, v * 10f + o);
                float h = brick * (0.8f + noise * 0.2f);
                float t = tint[Mathf.Abs(row * cols * 2 + col) % tint.Length];
                Color c = Color.Lerp(mortarColor, baseColor * t * (0.85f + noise * 0.3f), brick);
                return (h, c);
            });
        }

        // ---------------------------------------------------------------------

        private static Result Build(string name, int size, float normalStrength, Func<float, float, (float h, Color c)> sample)
        {
            var height = new float[size * size];
            var albedo = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var (h, c) = sample((x + 0.5f) / size, (y + 0.5f) / size);
                    height[y * size + x] = h;
                    c.a = 1f;
                    albedo[y * size + x] = c;
                }
            }

            var normals = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float l = height[y * size + (x - 1 + size) % size];
                    float r = height[y * size + (x + 1) % size];
                    float d = height[((y - 1 + size) % size) * size + x];
                    float u = height[((y + 1) % size) * size + x];
                    var nrm = new Vector3((l - r) * normalStrength, (d - u) * normalStrength, 1f).normalized;
                    normals[y * size + x] = new Color(nrm.x * 0.5f + 0.5f, nrm.y * 0.5f + 0.5f, nrm.z * 0.5f + 0.5f, 1f);
                }
            }

            string albedoPath = $"{TexDir}/{name}_Albedo.png";
            string normalPath = $"{TexDir}/{name}_Normal.png";
            WritePng(albedoPath, size, albedo);
            WritePng(normalPath, size, normals);
            AssetDatabase.ImportAsset(albedoPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(normalPath, ImportAssetOptions.ForceUpdate);

            var ai = (TextureImporter)AssetImporter.GetAtPath(albedoPath);
            ai.textureType = TextureImporterType.Default;
            ai.sRGBTexture = true;
            ai.wrapMode = TextureWrapMode.Repeat;
            ai.anisoLevel = 4;
            ai.SaveAndReimport();

            var ni = (TextureImporter)AssetImporter.GetAtPath(normalPath);
            ni.textureType = TextureImporterType.NormalMap;
            ni.wrapMode = TextureWrapMode.Repeat;
            ni.anisoLevel = 4;
            ni.SaveAndReimport();

            return new Result
            {
                albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath),
                normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath)
            };
        }

        private static void WritePng(string assetPath, int size, Color[] pixels)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            tex.SetPixels(pixels);
            tex.Apply();
            string full = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllBytes(full, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static float[] Cuts(int n, System.Random rng)
        {
            var c = new float[n + 1];
            for (int i = 0; i <= n; i++) c[i] = (float)i / n;
            for (int i = 1; i < n; i++) c[i] += ((float)rng.NextDouble() - 0.5f) * 0.4f / n;
            return c;
        }

        private static int Cell(float t, float[] cuts)
        {
            for (int i = 0; i < cuts.Length - 1; i++) if (t < cuts[i + 1]) return i;
            return cuts.Length - 2;
        }

        private static float EdgeDist(float t, float[] cuts, int i)
        {
            // Края тайла (0 и 1) — тоже шов, чтобы соседние плитки стыковались.
            return Mathf.Min(t - cuts[i], cuts[i + 1] - t);
        }

        private static float Fbm(float x, float y)
        {
            float sum = 0f, amp = 0.5f, freq = 1f;
            for (int i = 0; i < 4; i++)
            {
                sum += Mathf.PerlinNoise(x * freq, y * freq) * amp;
                amp *= 0.5f;
                freq *= 2f;
            }
            return sum / 0.9375f;
        }
    }
}
