using UnityEngine;

namespace OilTankerDelivery
{
    /// <summary>
    /// Shared ocean wave height formula synchronized with StylizedOceanWater.shader.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class WaterSurface : MonoBehaviour
    {
        public static WaterSurface Instance { get; private set; }

        [Header("Wave Settings (Synced with Ocean Material)")]
        public Material waterMaterial;
        public float waveHeight = 0.38f;
        public float waveSpeed = 1.05f;
        public float waveFreq = 0.11f;
        public float seaLevel = 0.0f;

        private static readonly int WaveHeightId = Shader.PropertyToID("_WaveHeight");
        private static readonly int WaveSpeedId  = Shader.PropertyToID("_WaveSpeed");
        private static readonly int WaveFreqId   = Shader.PropertyToID("_WaveFreq");

        private void Awake()
        {
            Instance = this;
            SyncMaterial();
        }

        private void OnValidate()
        {
            SyncMaterial();
        }

        public void SyncMaterial()
        {
            if (waterMaterial == null)
            {
                var rend = GetComponent<Renderer>();
                if (rend != null) waterMaterial = rend.sharedMaterial;
            }
            if (waterMaterial != null)
            {
                waterMaterial.SetFloat(WaveHeightId, waveHeight);
                waterMaterial.SetFloat(WaveSpeedId, waveSpeed);
                waterMaterial.SetFloat(WaveFreqId, waveFreq);
            }
        }

        public static float SampleHeight(float x, float z)
        {
            if (Instance != null)
                return Instance.SampleHeightInternal(x, z, Time.time);
            return SampleStatic(x, z, Time.time, 0.38f, 1.05f, 0.11f, 0.0f);
        }

        private float SampleHeightInternal(float x, float z, float time)
        {
            return SampleStatic(x, z, time, waveHeight, waveSpeed, waveFreq, seaLevel);
        }

        public static float SampleStatic(float x, float z, float time, float height, float speed, float freq, float baseLevel)
        {
            float t = time * speed;
            float w1 = Mathf.Sin((x * 0.85f + z * 0.52f) * freq + t * 1.15f) * 0.50f;
            float w2 = Mathf.Sin((x * -0.42f + z * 0.91f) * (freq * 1.65f) + t * 1.48f) * 0.30f;
            float w3 = Mathf.Sin((x * 0.96f + z * -0.28f) * (freq * 2.40f) + t * 1.92f) * 0.14f;
            float w4 = Mathf.Sin((x * -0.78f + z * -0.62f) * (freq * 3.80f) + t * 2.35f) * 0.06f;
            return baseLevel + (w1 + w2 + w3 + w4) * height;
        }
    }
}
