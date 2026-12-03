using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonJam
{
    // Бросок d20: кубик падает на доску, подпрыгивает и кувыркается, над ним всплывает выпавшее число.
    // Результат известен заранее (честный Random.Range), анимация только показывает его.
    public static class DiceRoll
    {
        public static IEnumerator Roll(Vector3 landAt, Vector3 throwDir, int result, Color tint, System.Action<int> onSettled)
        {
            var gm = GameManager.Instance;
            var prefab = gm != null && gm.theme != null ? gm.theme.dice : null;
            GameObject die;
            if (prefab != null) die = Object.Instantiate(prefab);
            else
            {
                die = GameObject.CreatePrimitive(PrimitiveType.Cube);
                die.transform.localScale = Vector3.one * 0.9f;
                die.GetComponent<MeshRenderer>().sharedMaterial = VFX.CreateMaterial(tint * 1.5f);
            }
            foreach (var c in die.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            foreach (var r in die.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
            die.name = "D20";

            var glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(die.transform, false);
            glow.type = LightType.Point;
            glow.color = tint;
            glow.intensity = 2.5f;
            glow.range = 4f;

            throwDir = CombatUtil.Flat(throwDir).normalized;
            Vector3 start = landAt - throwDir * 5f + Vector3.up * 6f;
            Vector3 spinAxis = Vector3.Cross(Vector3.up, throwDir).normalized;
            if (spinAxis.sqrMagnitude < 0.01f) spinAxis = Vector3.right;
            float spinSpeed = Random.Range(720f, 1080f);

            // Три отскока с затуханием: 0.55 с, 0.3 с, 0.18 с.
            float[] hops = { 0.55f, 0.3f, 0.18f };
            float[] heights = { 0f, 1.1f, 0.4f };
            Vector3 from = start;
            for (int i = 0; i < hops.Length; i++)
            {
                Vector3 to = landAt - throwDir * (hops.Length - 1 - i) * 0.9f;
                float t = 0f;
                while (t < 1f)
                {
                    t += Time.unscaledDeltaTime / hops[i];
                    float k = Mathf.Clamp01(t);
                    Vector3 p = Vector3.Lerp(from, to, k);
                    p.y = i == 0 ? Mathf.Lerp(from.y, to.y, k * k) + 0.45f : to.y + 0.45f + Mathf.Sin(k * Mathf.PI) * heights[i];
                    die.transform.position = p;
                    die.transform.Rotate(spinAxis, spinSpeed * Time.unscaledDeltaTime * (1f - i * 0.3f), Space.World);
                    yield return null;
                }
                AudioManager.PlayAt(SoundId.Hit, to, 0.5f, 1.6f - i * 0.15f);
                Juice.Sparks(to + Vector3.up * 0.2f, tint, 6, 3f);
                from = to;
            }
            // Кубик «ложится» гранью вверх.
            Quaternion settle = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            float s = 0f;
            Quaternion r0 = die.transform.rotation;
            while (s < 1f)
            {
                s += Time.unscaledDeltaTime / 0.15f;
                die.transform.rotation = Quaternion.Slerp(r0, settle, s);
                yield return null;
            }

            Color numColor = result == 20 ? new Color(1f, 0.85f, 0.2f) : result == 1 ? new Color(1f, 0.3f, 0.25f) : Color.white;
            var label = WorldText.Create(die.transform, new Vector3(0f, 1.4f, 0f), result.ToString(), numColor, 2.2f);
            label.transform.SetParent(null, true);
            label.transform.localScale = Vector3.one;
            VFX.Ring(landAt, 2f, tint * 3f, 0.5f);
            if (result == 20 || result == 1)
            {
                VFX.Burst(landAt + Vector3.up, 0.3f, 2.2f, (result == 20 ? new Color(3f, 2.4f, 0.4f) : new Color(3f, 0.3f, 0.2f)), 0.4f);
                Juice.Shake(0.25f, 0.2f);
            }
            AudioManager.PlayAt(result >= 15 ? SoundId.LevelUp : result <= 5 ? SoundId.PlayerDown : SoundId.UiConfirm, landAt, 0.8f);
            onSettled?.Invoke(result);

            yield return new WaitForSecondsRealtime(2.2f);
            float f = 0f;
            Vector3 baseScale = die.transform.localScale;
            while (f < 1f)
            {
                f += Time.unscaledDeltaTime / 0.3f;
                die.transform.localScale = baseScale * (1f - f);
                yield return null;
            }
            Object.Destroy(die);
            if (label != null) Object.Destroy(label.gameObject);
        }
    }
}
