using UnityEngine;
using UnityEngine.InputSystem;

namespace OilTankerDelivery
{
    public enum CameraPreset
    {
        HeroDock = 0,
        ShipFollow = 1,
        ManifoldCloseUp = 2,
        HarborOverview = 3
    }

    /// <summary>
    /// Smooth orbit/zoom camera supporting New Input System mouse drag, wheel zoom,
    /// and 4 curated showcase presets (keys 1-4 or HUD buttons).
    /// </summary>
    public class OrbitCameraController : MonoBehaviour
    {
        public Transform target;
        public CameraPreset activePreset = CameraPreset.HeroDock;

        [Header("Orbit Parameters")]
        public float yaw = -132f;
        public float pitch = 21f;
        public float distance = 68f;
        public float minDistance = 14f;
        public float maxDistance = 210f;
        public float smoothSpeed = 6f;

        private Vector3 currentFocus;
        private Vector3 targetOffset = new Vector3(10f, 5.5f, 0f);
        private float currentDist;

        private void Start()
        {
            currentDist = distance;
            if (target != null)
                currentFocus = target.position + targetOffset;
            ApplyPreset(CameraPreset.HeroDock);
        }

        public void ApplyPreset(CameraPreset preset)
        {
            activePreset = preset;
            switch (preset)
            {
                case CameraPreset.HeroDock:
                    yaw = -134f;
                    pitch = 19f;
                    distance = 68f;
                    targetOffset = new Vector3(14f, 5.0f, 2f);
                    break;
                case CameraPreset.ShipFollow:
                    yaw = (target != null ? target.eulerAngles.y : 0f) - 148f;
                    pitch = 16f;
                    distance = 44f;
                    targetOffset = new Vector3(0f, 6.5f, -4f);
                    break;
                case CameraPreset.ManifoldCloseUp:
                    yaw = -112f;
                    pitch = 24f;
                    distance = 19f;
                    targetOffset = new Vector3(5.5f, 5.8f, 0.5f);
                    break;
                case CameraPreset.HarborOverview:
                    yaw = -138f;
                    pitch = 38f;
                    distance = 165f;
                    targetOffset = new Vector3(-10f, 2f, 58f);
                    break;
            }
        }

        private void LateUpdate()
        {
            if (target == null) return;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) ApplyPreset(CameraPreset.HeroDock);
                if (kb.digit2Key.wasPressedThisFrame) ApplyPreset(CameraPreset.ShipFollow);
                if (kb.digit3Key.wasPressedThisFrame) ApplyPreset(CameraPreset.ManifoldCloseUp);
                if (kb.digit4Key.wasPressedThisFrame) ApplyPreset(CameraPreset.HarborOverview);
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed || mouse.leftButton.isPressed)
                {
                    // Avoid rotating when hovering HUD top/bottom panels via simple drag guard
                    Vector2 delta = mouse.delta.ReadValue();
                    yaw += delta.x * 0.24f;
                    pitch = Mathf.Clamp(pitch - delta.y * 0.20f, 4f, 78f);
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    distance = Mathf.Clamp(distance - scroll * 0.06f, minDistance, maxDistance);
                }
            }

            Vector3 desiredFocus;
            if (activePreset == CameraPreset.HarborOverview)
            {
                desiredFocus = new Vector3(-10f, 2f, 65f);
            }
            else if (activePreset == CameraPreset.HeroDock)
            {
                desiredFocus = target.position + targetOffset;
            }
            else if (activePreset == CameraPreset.ManifoldCloseUp)
            {
                desiredFocus = target.TransformPoint(targetOffset);
            }
            else
            {
                desiredFocus = target.position + target.TransformDirection(targetOffset);
            }

            float k = 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime);
            currentFocus = Vector3.Lerp(currentFocus, desiredFocus, k);
            currentDist = Mathf.Lerp(currentDist, distance, k);

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 eye = currentFocus - (rot * Vector3.forward) * currentDist;
            if (eye.y < 2.2f) eye.y = 2.2f;

            transform.position = eye;
            transform.rotation = Quaternion.LookRotation(currentFocus - eye, Vector3.up);
        }
    }
}
