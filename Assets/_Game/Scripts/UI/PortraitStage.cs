using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DungeonJam
{
    public enum PortraitFraming { Bust, Full }

    /// <summary>Живой портрет: копия модели перед своей камерой, рендер в RenderTexture.</summary>
    public class PortraitSlot
    {
        public RenderTexture Texture;
        public Camera Camera;
        public GameObject Model;
        public BlockyAnimator Animator;
        public float LastUse;

        /// <summary>Портрет на экране — камера рендерит, пока его «трогают» каждый кадр.</summary>
        public void Touch() => LastUse = Time.unscaledTime;

        public float Talk
        {
            set { if (Animator != null) Animator.Talk = value; }
        }
    }

    // «Фотостудия» далеко за картой: модели говорящих и героев без иллюстраций стоят перед своими камерами
    // и дышат / кивают (BlockyAnimator по реальному времени — диалоги ставят игру на паузу).
    // Камеры включены, только пока портрет кто-то показывает (PortraitSlot.Touch).
    public class PortraitStage : MonoBehaviour
    {
        public const int Layer = 30;
        private static readonly Vector3 Origin = new Vector3(6000f, -800f, 6000f);
        private static PortraitStage inst;
        private readonly Dictionary<(GameObject, PortraitFraming), PortraitSlot> slots = new Dictionary<(GameObject, PortraitFraming), PortraitSlot>();
        private Transform holder;

        private static PortraitStage Inst
        {
            get
            {
                if (inst != null) return inst;
                var go = new GameObject("PortraitStage");
                go.transform.position = Origin;
                inst = go.AddComponent<PortraitStage>();
                var hold = new GameObject("Holder");
                hold.SetActive(false);
                hold.transform.SetParent(go.transform, false);
                inst.holder = hold.transform;
                return inst;
            }
        }

        private void OnDestroy()
        {
            if (inst == this) inst = null;
            foreach (var s in slots.Values)
                if (s.Texture != null) { s.Texture.Release(); Destroy(s.Texture); }
        }

        /// <summary>Портрет модели (кэшируется по префабу и кадру). null — нет префаба.</summary>
        public static PortraitSlot Get(GameObject prefab, PortraitFraming framing = PortraitFraming.Bust)
        {
            if (prefab == null) return null;
            var stage = Inst;
            if (stage.slots.TryGetValue((prefab, framing), out var slot) && slot.Model != null) return slot;
            slot = stage.Create(prefab, framing, stage.slots.Count);
            stage.slots[(prefab, framing)] = slot;
            return slot;
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            foreach (var s in slots.Values)
            {
                bool on = now - s.LastUse < 0.25f;
                if (s.Camera != null && s.Camera.enabled != on) s.Camera.enabled = on;
                if (s.Model != null && s.Model.activeSelf != on) s.Model.SetActive(on);
            }
        }

        private PortraitSlot Create(GameObject prefab, PortraitFraming framing, int index)
        {
            var spot = new GameObject("Slot_" + prefab.name).transform;
            spot.SetParent(transform, false);
            spot.localPosition = new Vector3(index * 25f, 0f, 0f);

            // Копия создаётся под неактивным держателем: Awake геймплейных скриптов не вызывается, их удаляем.
            var model = Instantiate(prefab, holder, false);
            model.name = prefab.name;
            Strip(model);
            SetLayer(model.transform, Layer);
            model.transform.SetParent(spot, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            var anim = model.GetComponentInChildren<BlockyAnimator>(true);
            if (anim != null) anim.unscaledTime = true;

            // Рамка кадра — по рендерерам в позе покоя.
            var b = new Bounds(spot.position + Vector3.up, Vector3.one * 0.1f);
            bool any = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            float h = Mathf.Max(0.6f, b.max.y - spot.position.y);
            float top = spot.position.y + h;
            float visH, centerY;
            if (framing == PortraitFraming.Bust) { visH = h * 0.66f; centerY = top - h * 0.3f; }
            else { visH = h * 1.12f; centerY = spot.position.y + h * 0.5f; }
            var focus = new Vector3(spot.position.x, centerY, spot.position.z);

            int size = framing == PortraitFraming.Bust ? 384 : 448;
            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { name = "Portrait_" + prefab.name, antiAliasing = 4 };
            rt.Create();

            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(spot, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.cullingMask = 1 << Layer;
            cam.fieldOfView = 20f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 40f;
            cam.targetTexture = rt;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            cam.enabled = false;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.renderPostProcessing = false;
                data.renderShadows = false;
                data.antialiasing = AntialiasingMode.None;
            }
            // Три четверти спереди, чуть сверху.
            float dist = visH * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) + 0.3f;
            var dir = Quaternion.Euler(framing == PortraitFraming.Bust ? 6f : 10f, -24f, 0f) * Vector3.forward;
            camGo.transform.position = focus + dir * dist;
            camGo.transform.LookAt(focus);
            // Плоскости отсечения вплотную к модели: точность глубины выше, близкие грани коробок не мерцают.
            cam.nearClipPlane = Mathf.Max(0.1f, dist - h * 1.2f);
            cam.farClipPlane = dist + h * 1.2f;

            // Свой свет: тёплый ключевой спереди-слева и холодный контровой сзади.
            AddLight(spot, focus + Quaternion.Euler(20f, -55f, 0f) * Vector3.forward * 2.2f + Vector3.up * 0.4f, new Color(1f, 0.92f, 0.8f), 3.2f, h);
            AddLight(spot, focus + Quaternion.Euler(10f, 150f, 0f) * Vector3.forward * 2f + Vector3.up * 0.8f, new Color(0.6f, 0.75f, 1f), 2.2f, h);

            model.SetActive(false);
            return new PortraitSlot { Texture = rt, Camera = cam, Model = model, Animator = anim };
        }

        private static void AddLight(Transform parent, Vector3 pos, Color color, float intensity, float h)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = 3.5f + h;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << Layer;
        }

        /// <summary>Оставляет только визуал: меши, частицы, BlockyAnimator и анимацию плаща/огоньков.</summary>
        private static void Strip(GameObject go)
        {
            // Сначала скрипты (они могут требовать коллайдер / агента), с конца списка, затем остальное.
            for (int pass = 0; pass < 2; pass++)
            {
                var all = go.GetComponentsInChildren<Component>(true);
                for (int i = all.Length - 1; i >= 0; i--)
                {
                    var c = all[i];
                    if (c == null || c is Transform || c is MeshFilter || c is Renderer || c is ParticleSystem || c is BlockyAnimator
                        || c is TorchFlicker) continue;
                    if (c is Light light) { light.cullingMask = 1 << Layer; continue; }
                    if (pass == 0 && !(c is MonoBehaviour)) continue;
                    DestroyImmediate(c);
                }
            }
        }

        private static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform ch in t) SetLayer(ch, layer);
        }
    }

    /// <summary>Кто говорит → чья модель. Заполняют NPC, тренеры и сюжет при появлении на карте.</summary>
    public static class SpeakerPortraits
    {
        private static readonly Dictionary<string, GameObject> models = new Dictionary<string, GameObject>(System.StringComparer.OrdinalIgnoreCase);

        public static void Register(string speaker, GameObject prefab)
        {
            if (string.IsNullOrEmpty(speaker) || prefab == null) return;
            models[speaker.Trim()] = prefab;
        }

        /// <summary>Префаб говорящего: зарегистрированный NPC, иначе класс героя с таким именем (Наследник, Легенда…).</summary>
        public static GameObject Find(string speaker)
        {
            if (string.IsNullOrEmpty(speaker)) return null;
            speaker = speaker.Trim();
            if (models.TryGetValue(speaker, out var p) && p != null) return p;
            var gm = GameManager.Instance;
            if (gm == null) return null;
            if (gm.heroClass != null && (speaker == gm.heroClass.displayName || speaker == "Наследник")) return gm.heroClass.modelPrefab;
            if (gm.classes != null)
                foreach (var c in gm.classes)
                    if (c != null && c.displayName == speaker) return c.modelPrefab;
            var legend = GameManager.FindClass("Legend");
            if (legend != null && legend.displayName == speaker) return legend.modelPrefab;
            return null;
        }
    }
}
