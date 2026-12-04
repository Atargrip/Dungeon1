using UnityEngine;
using UnityEngine.InputSystem;

namespace DungeonJam.Diorama
{
    /// <summary>
    /// Временный персонаж-проводник для просмотра сцены MapDiorama в Play Mode (WASD — ходьба по лестницам/мостам,
    /// Q/E — поворот камеры, колесо — масштаб, 1..5 — телепорт по биомам). Удалите этот объект, когда подключите GameManager.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class DioramaPreviewExplorer : MonoBehaviour
    {
        public DioramaMapData mapData;
        public Camera followCamera;
        public float walkSpeed = 7.5f;
        public float sprintSpeed = 13f;
        public float pitch = 50f;
        public float yaw = 45f;
        public float distance = 24f;

        private CharacterController cc;
        private Vector3 camVel;
        private float verticalVelocity;

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
        }

        private void Start()
        {
            if (mapData == null) mapData = FindFirstObjectByType<DioramaMapData>();
            if (followCamera == null) followCamera = Camera.main;
            if (mapData != null && mapData.heroStart != null) Teleport(mapData.heroStart.position + Vector3.up * 0.1f);
            SnapCamera();
        }

        public void Teleport(Vector3 pos)
        {
            cc.enabled = false;
            transform.position = pos;
            cc.enabled = true;
            verticalVelocity = 0f;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null)
            {
                float x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                float z = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
                Vector3 move = Quaternion.Euler(0f, yaw, 0f) * new Vector3(x, 0f, z);
                if (move.sqrMagnitude > 1f) move.Normalize();
                float spd = kb.leftShiftKey.isPressed ? sprintSpeed : walkSpeed;
                if (move.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(move), 12f * Time.deltaTime);

                verticalVelocity = cc.isGrounded ? -2f : verticalVelocity - 28f * Time.deltaTime;
                Vector3 vel = move * spd + Vector3.up * verticalVelocity;
                cc.Move(vel * Time.deltaTime);

                if (kb.qKey.isPressed) yaw -= 70f * Time.deltaTime;
                if (kb.eKey.isPressed) yaw += 70f * Time.deltaTime;

                if (mapData != null && mapData.zones.Count > 0)
                {
                    if (kb.digit1Key.wasPressedThisFrame && mapData.heroStart != null) Teleport(mapData.heroStart.position + Vector3.up * 0.2f);
                    for (int i = 0; i < 4 && i < mapData.zones.Count; i++)
                    {
                        Key k = Key.Digit2 + i;
                        if (kb[k].wasPressedThisFrame)
                        {
                            Vector3 wp = mapData.transform.TransformPoint(mapData.zones[i].previewSpawn);
                            Teleport(wp + Vector3.up * 0.25f);
                        }
                    }
                }
            }
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) distance = Mathf.Clamp(distance - scroll * 0.01f, 10f, 55f);
            }
        }

        private void LateUpdate()
        {
            if (followCamera == null) return;
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 desired = transform.position + Vector3.up * 1.2f - rot * Vector3.forward * distance;
            followCamera.transform.position = Vector3.SmoothDamp(followCamera.transform.position, desired, ref camVel, 0.14f);
            followCamera.transform.rotation = rot;
        }

        public void SnapCamera()
        {
            if (followCamera == null) return;
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            followCamera.transform.SetPositionAndRotation(transform.position + Vector3.up * 1.2f - rot * Vector3.forward * distance, rot);
            camVel = Vector3.zero;
        }
    }
}
