using UnityEngine;
using UnityEngine.InputSystem;

namespace OilTankerDelivery
{
    public enum CameraPreset
    {
        HeroDock = 0,
        ValvesAndPipes = 1,
        ManifoldCloseUp = 2,
        ShipFollow = 3,
        HarborOverview = 4
    }

    /// <summary>
    /// Smooth landscape orbit/zoom camera using New Input System mouse drag, wheel zoom,
    /// 5 curated presets (keys 1-5), and direct part-focus support.
    /// </summary>
    public class OrbitCameraController : MonoBehaviour
    {
        public Transform target;
        public CameraPreset activePreset = CameraPreset.HeroDock;

        [Header("Orbit Parameters")]
        public float yaw = 126f;
        public float pitch = 14f;
        public float distance = 76f;
        public float minDistance = 6f;
        public float maxDistance = 260f;
        public float smoothSpeed = 6f;

        private Vector3 currentFocus;
        private Vector3 targetOffset = new Vector3(16f, 5.5f, 1f);
        private float currentDist;
        private bool customFocusActive;
        private Vector3 customFocusWorld;

        private void Start()
        {
            currentDist = distance;
            if (target != null)
                currentFocus = target.position + targetOffset;
            ApplyPreset(CameraPreset.HeroDock);
        }

        public void FocusPoint(Vector3 worldPos, float dist)
        {
            customFocusActive = true;
            customFocusWorld = worldPos;
            distance = Mathf.Clamp(dist, minDistance, maxDistance);
            pitch = Mathf.Clamp(pitch, 12f, 38f);
        }

        public void ApplyPreset(CameraPreset preset)
        {
            customFocusActive = false;
            activePreset = preset;
            switch (preset)
            {
                case CameraPreset.HeroDock:
                    yaw = 126f;
                    pitch = 14f;
                    distance = 76f;
                    targetOffset = new Vector3(16f, 5.5f, 1f);
                    break;
                case CameraPreset.ValvesAndPipes:
                    // Close dramatic angle on Refinery A's Isolation Valves & Transparent Oil Pipes between Tanks & Ship!
                    customFocusActive = true;
                    customFocusWorld = new Vector3(45.5f, 5.2f, 0.5f);
                    yaw = 148f;
                    pitch = 22f;
                    distance = 16f;
                    break;
                case CameraPreset.ManifoldCloseUp:
                    yaw = 114f;
                    pitch = 22f;
                    distance = 20f;
                    targetOffset = new Vector3(6.5f, 5.8f, 0.5f);
                    break;
                case CameraPreset.ShipFollow:
                    yaw = (target != null ? target.eulerAngles.y : 0f) + 28f;
                    pitch = 14f;
                    distance = 48f;
                    targetOffset = new Vector3(0f, 6.2f, -1f);
                    break;
                case CameraPreset.HarborOverview:
                    yaw = 132f;
                    pitch = 30f;
                    distance = 205f;
                    targetOffset = new Vector3(-16f, 2f, 70f);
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
                if (kb.digit2Key.wasPressedThisFrame) ApplyPreset(CameraPreset.ValvesAndPipes);
                if (kb.digit3Key.wasPressedThisFrame) ApplyPreset(CameraPreset.ManifoldCloseUp);
                if (kb.digit4Key.wasPressedThisFrame) ApplyPreset(CameraPreset.ShipFollow);
                if (kb.digit5Key.wasPressedThisFrame) ApplyPreset(CameraPreset.HarborOverview);
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed || mouse.leftButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    if (delta.sqrMagnitude > 0.25f)
                    {
                        yaw += delta.x * 0.24f;
                        pitch = Mathf.Clamp(pitch - delta.y * 0.20f, 4f, 78f);
                    }
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    distance = Mathf.Clamp(distance - scroll * 0.05f, minDistance, maxDistance);
                }
            }

            Vector3 desiredFocus;
            if (customFocusActive)
            {
                desiredFocus = customFocusWorld;
            }
            else if (activePreset == CameraPreset.HarborOverview)
            {
                desiredFocus = new Vector3(-16f, 2f, 70f);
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
