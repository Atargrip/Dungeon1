using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonJam.Diorama
{
    /// <summary>
    /// Автономный срез крыш, крон деревьев и сводов пещеры («Upper») между камерой и персонажем в тестовой сцене.
    /// Если позже подключить основной WallCutaway из игры, этот компонент можно отключить или удалить.
    /// </summary>
    public class DioramaCutaway : MonoBehaviour
    {
        private class Occluder
        {
            public Vector3 pos;
            public Renderer[] renderers;
            public Material[][] original;
            public float alpha = 1f, target = 1f;
            public bool transparent;
        }

        public DioramaMapData mapData;
        public Transform target;
        public float depth = 10f;
        public float halfWidth = 4.8f;
        [Range(0f, 1f)] public float minAlpha = 0.22f;
        public float fadeTime = 0.16f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private readonly List<Occluder> occluders = new List<Occluder>();
        private readonly List<Occluder> fading = new List<Occluder>();
        private readonly Dictionary<Material, Material> transparentCopies = new Dictionary<Material, Material>();
        private MaterialPropertyBlock block;
        private float checkTimer;

        private void Start()
        {
            if (mapData == null) mapData = FindFirstObjectByType<DioramaMapData>();
            if (target == null)
            {
                var preview = FindFirstObjectByType<DioramaPreviewExplorer>();
                if (preview != null) target = preview.transform;
            }
            if (mapData == null) return;
            foreach (var (pos, renderers) in mapData.CollectCutawayOccluders())
            {
                var o = new Occluder { pos = pos, renderers = renderers, original = new Material[renderers.Length][] };
                for (int i = 0; i < renderers.Length; i++) o.original[i] = renderers[i] != null ? renderers[i].sharedMaterials : null;
                occluders.Add(o);
            }
        }

        private void OnDestroy()
        {
            foreach (var m in transparentCopies.Values) if (m != null) Destroy(m);
            transparentCopies.Clear();
        }

        private void Update()
        {
            if (target == null || !target.gameObject.activeInHierarchy) return;
            checkTimer -= Time.unscaledDeltaTime;
            if (checkTimer <= 0f)
            {
                checkTimer = 0.08f;
                UpdateTargets();
            }

            float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime);
            for (int i = fading.Count - 1; i >= 0; i--)
            {
                var o = fading[i];
                o.alpha = Mathf.MoveTowards(o.alpha, o.target, step);
                Apply(o);
                if (Mathf.Approximately(o.alpha, o.target)) fading.RemoveAt(i);
            }
        }

        private void UpdateTargets()
        {
            var cam = Camera.main;
            Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : new Vector3(0.707f, 0f, 0.707f);
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 focus = target.position;

            foreach (var o in occluders)
            {
                Vector3 d = o.pos - focus;
                d.y = 0f;
                float along = Vector3.Dot(d, fwd);
                bool hide = along <= 0.6f && along >= -depth && Mathf.Abs(Vector3.Dot(d, right)) <= halfWidth + Mathf.Max(0f, -along) * 0.15f;
                float want = hide ? minAlpha : 1f;
                if (Mathf.Approximately(want, o.target) && Mathf.Approximately(o.alpha, want)) continue;
                o.target = want;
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
            transparentCopies[src] = m;
            return m;
        }
    }
}
