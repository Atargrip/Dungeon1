using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonJam
{
    // Срез стен: верхняя часть стен и колонн между камерой и игроком плавно становится полупрозрачной
    // (тень остаётся). Настройки — в IsoCameraRig, секция «Срез стен». Генератор регистрирует «Upper»-рендереры.
    public class WallCutaway : MonoBehaviour
    {
        private class Occluder
        {
            public Vector3 pos;
            public Renderer[] renderers;
            public Material[][] original;
            public float alpha = 1f, target = 1f;
            public bool transparent;
        }

        [Header("Запасные значения (если нет IsoCameraRig)")]
        public float depth = 9f;
        public float halfWidth = 4.5f;
        [Range(0f, 1f)] public float minAlpha = 0.25f;
        public float fadeTime = 0.15f;
        public float interval = 0.1f;

        private static WallCutaway instance;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private readonly List<Occluder> occluders = new List<Occluder>();
        private readonly List<Occluder> fading = new List<Occluder>();
        private readonly List<Vector3> focus = new List<Vector3>();
        private readonly Dictionary<Material, Material> transparentCopies = new Dictionary<Material, Material>();
        private MaterialPropertyBlock block;
        private float timer;

        public static void Register(Vector3 position, Renderer[] renderers)
        {
            if (renderers == null || renderers.Length == 0) return;
            var o = new Occluder { pos = position, renderers = renderers, original = new Material[renderers.Length][] };
            for (int i = 0; i < renderers.Length; i++) o.original[i] = renderers[i] != null ? renderers[i].sharedMaterials : null;
            Ensure().occluders.Add(o);
        }

        public static void Clear()
        {
            if (instance == null) return;
            instance.occluders.Clear();
            instance.fading.Clear();
            foreach (var m in instance.transparentCopies.Values) if (m != null) Destroy(m);
            instance.transparentCopies.Clear();
        }

        /// <summary>Убрать срезаемые объекты внутри root (например, арену после боя), не трогая остальной мир.</summary>
        public static void RemoveUnder(Transform root)
        {
            if (instance == null || root == null) return;
            for (int i = instance.occluders.Count - 1; i >= 0; i--)
            {
                var o = instance.occluders[i];
                Renderer first = null;
                foreach (var r in o.renderers) if (r != null) { first = r; break; }
                if (first != null && !first.transform.IsChildOf(root)) continue;
                o.alpha = 1f;
                instance.Apply(o);
                instance.occluders.RemoveAt(i);
                instance.fading.Remove(o);
            }
        }

        private static WallCutaway Ensure()
        {
            if (instance != null) return instance;
            instance = new GameObject("WallCutaway").AddComponent<WallCutaway>();
            return instance;
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            Clear();
            instance = null;
        }

        private void Update()
        {
            var rig = IsoCameraRig.Instance;
            bool enabledCut = rig == null || rig.cutawayEnabled;
            float dDepth = rig != null ? rig.cutawayDepth : depth;
            float dWidth = rig != null ? rig.cutawayHalfWidth : halfWidth;
            float dMin = Mathf.Clamp01(rig != null ? rig.cutawayMinAlpha : minAlpha);
            float dFade = Mathf.Max(0.01f, rig != null ? rig.cutawayFadeTime : fadeTime);

            timer -= Time.unscaledDeltaTime;
            if (timer <= 0f)
            {
                timer = interval;
                UpdateTargets(enabledCut, dDepth, dWidth, dMin, rig);
            }

            // Плавное изменение прозрачности.
            float step = Time.unscaledDeltaTime / dFade;
            for (int i = fading.Count - 1; i >= 0; i--)
            {
                var o = fading[i];
                if (o.target < 1f) o.target = dMin; // настройку можно крутить на лету
                o.alpha = Mathf.MoveTowards(o.alpha, o.target, step);
                Apply(o);
                if (Mathf.Approximately(o.alpha, o.target)) fading.RemoveAt(i);
            }
        }

        private void UpdateTargets(bool enabledCut, float dDepth, float dWidth, float dMin, IsoCameraRig rig)
        {
            focus.Clear();
            var gm = GameManager.Instance;
            if (gm != null && enabledCut)
                foreach (var p in gm.Players)
                    if (p != null) focus.Add(p.transform.position);

            float yaw = rig != null ? rig.yaw : 45f;
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);

            foreach (var o in occluders)
            {
                bool hide = false;
                foreach (var f in focus)
                {
                    Vector3 d = o.pos - f;
                    d.y = 0f;
                    float along = Vector3.Dot(d, fwd); // < 0 — ближе к камере, чем игрок
                    if (along > 0.6f || along < -dDepth) continue;
                    if (Mathf.Abs(Vector3.Dot(d, right)) > dWidth + Mathf.Max(0f, -along) * 0.15f) continue;
                    hide = true;
                    break;
                }
                float target = hide ? dMin : 1f;
                if (Mathf.Approximately(target, o.target) && Mathf.Approximately(o.alpha, target)) continue;
                o.target = target;
                if (!fading.Contains(o)) fading.Add(o);
            }
        }

        private void Apply(Occluder o)
        {
            bool needTransparent = o.alpha < 0.999f;
            if (needTransparent != o.transparent)
            {
                o.transparent = needTransparent;
                for (int i = 0; i < o.renderers.Length; i++)
                {
                    var r = o.renderers[i];
                    if (r == null || o.original[i] == null) continue;
                    if (needTransparent)
                    {
                        var mats = new Material[o.original[i].Length];
                        for (int k = 0; k < mats.Length; k++) mats[k] = Transparent(o.original[i][k]);
                        r.sharedMaterials = mats;
                    }
                    else
                    {
                        r.sharedMaterials = o.original[i];
                        r.SetPropertyBlock(null);
                    }
                }
            }
            if (!needTransparent) return;

            block ??= new MaterialPropertyBlock();
            foreach (var r in o.renderers)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++)
                {
                    if (mats[k] == null) continue;
                    Color c = mats[k].HasProperty(BaseColorId) ? mats[k].GetColor(BaseColorId) : Color.white;
                    c.a = o.alpha;
                    block.Clear();
                    block.SetColor(BaseColorId, c);
                    r.SetPropertyBlock(block, k);
                }
            }
        }

        private Material Transparent(Material src)
        {
            if (src == null) return null;
            if (transparentCopies.TryGetValue(src, out var m) && m != null) return m;
            m = new Material(src) { name = src.name + " (Cutaway)" };
            MakeTransparent(m);
            transparentCopies[src] = m;
            return m;
        }

        /// <summary>Переводит материал URP Lit/Unlit в прозрачный режим (альфа-смешивание, без записи глубины).</summary>
        public static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_AlphaClip", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
    }
}
