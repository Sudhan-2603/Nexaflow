using UnityEngine;

namespace OilTankerDelivery
{
    /// <summary>
    /// Floats a ship or channel buoy smoothly on the animated WaterSurface waves.
    /// Supports dynamic DraftOffset so the oil tanker sits lower when loaded with cargo.
    /// </summary>
    public class BuoyancyFloat : MonoBehaviour
    {
        [Header("Sampling Footprint (local meters)")]
        public float halfLength = 16.0f;
        public float halfBeam = 4.2f;

        [Header("Motion Tuning")]
        public float verticalOffset = 0.0f;
        public float draftOffset = 0.0f;          // Negative = sits deeper when loaded with oil
        public float targetDraftOffset = 0.0f;
        public float draftLerpSpeed = 0.8f;
        public float heaveDamping = 1.0f;
        public float pitchMultiplier = 0.72f;
        public float rollMultiplier = 0.85f;
        public float smoothSpeed = 4.0f;
        public bool readYawFromTransform = true;

        private float currentYaw;
        private float smoothedY;
        private float smoothedPitch;
        private float smoothedRoll;

        public void SetYaw(float yawDegrees)
        {
            currentYaw = yawDegrees;
        }

        public float GetYaw() => currentYaw;

        private void Start()
        {
            currentYaw = transform.eulerAngles.y;
            smoothedY = transform.position.y;
        }

        private void LateUpdate()
        {
            draftOffset = Mathf.Lerp(draftOffset, targetDraftOffset, Time.deltaTime * draftLerpSpeed);

            Vector3 p = transform.position;
            Quaternion yawRot = Quaternion.Euler(0f, currentYaw, 0f);
            Vector3 fwd = yawRot * Vector3.forward;
            Vector3 right = yawRot * Vector3.right;

            Vector3 pBow   = p + fwd * halfLength;
            Vector3 pStern = p - fwd * halfLength;
            Vector3 pStbd  = p + right * halfBeam;
            Vector3 pPort  = p - right * halfBeam;

            float hCenter = WaterSurface.SampleHeight(p.x, p.z);
            float hBow    = WaterSurface.SampleHeight(pBow.x, pBow.z);
            float hStern  = WaterSurface.SampleHeight(pStern.x, pStern.z);
            float hStbd   = WaterSurface.SampleHeight(pStbd.x, pStbd.z);
            float hPort   = WaterSurface.SampleHeight(pPort.x, pPort.z);

            float avgH = (hCenter * 2f + hBow + hStern + hStbd + hPort) / 6f;
            float targetY = avgH * heaveDamping + verticalOffset + draftOffset;

            float pitchRad = -Mathf.Atan2(hBow - hStern, Mathf.Max(0.5f, halfLength * 2f));
            float rollRad  =  Mathf.Atan2(hStbd - hPort, Mathf.Max(0.5f, halfBeam * 2f));

            float targetPitch = pitchRad * Mathf.Rad2Deg * pitchMultiplier;
            float targetRoll  = rollRad  * Mathf.Rad2Deg * rollMultiplier;

            float k = 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime);
            smoothedY     = Mathf.Lerp(smoothedY, targetY, k);
            smoothedPitch = Mathf.Lerp(smoothedPitch, targetPitch, k);
            smoothedRoll  = Mathf.Lerp(smoothedRoll, targetRoll, k);

            p.y = smoothedY;
            transform.position = p;
            if (readYawFromTransform)
                currentYaw = transform.eulerAngles.y;
            transform.rotation = Quaternion.Euler(smoothedPitch, currentYaw, smoothedRoll);
        }
    }
}
