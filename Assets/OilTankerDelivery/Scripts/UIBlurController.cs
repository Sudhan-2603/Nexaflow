using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OilTankerDelivery
{
    /// <summary>
    /// Drives smooth Gaussian background blur using a dedicated runtime Volume
    /// when a Part Inspector Card or Process Report modal is open, keeping UI crisp
    /// against a soft frosted cinematic backdrop with zero destroyed-asset errors.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class UIBlurController : MonoBehaviour
    {
        public static UIBlurController Instance { get; private set; }
        public Volume postProcessVolume;
        public float blurBlend; // 0 = sharp harbor, 1 = frosted blurred backdrop
        public float blendSpeed = 6.5f;

        private Volume runtimeBlurVolume;
        private VolumeProfile runtimeProfile;
        private DepthOfField dof;
        private Texture2D frostScrimTex;

        private void Awake()
        {
            Instance = this;
            // Dedicated high-priority runtime blur Volume (avoids mutating shared asset profiles)
            var blurGo = new GameObject("UI_BlurOverlayVolume");
            blurGo.transform.SetParent(transform, false);
            blurGo.layer = 0; // Default layer included in Main Camera volumeLayerMask
            runtimeBlurVolume = blurGo.AddComponent<Volume>();
            runtimeBlurVolume.isGlobal = true;
            runtimeBlurVolume.priority = 10f;
            runtimeBlurVolume.weight = 0f;

            runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            dof = runtimeProfile.Add<DepthOfField>(true);
            dof.mode.overrideState = true;
            dof.mode.value = DepthOfFieldMode.Gaussian;
            dof.gaussianStart.overrideState = true;
            dof.gaussianStart.value = 0f;
            dof.gaussianEnd.overrideState = true;
            dof.gaussianEnd.value = 18f;
            dof.gaussianMaxRadius.overrideState = true;
            dof.gaussianMaxRadius.value = 1.5f;
            runtimeBlurVolume.sharedProfile = runtimeProfile;

            frostScrimTex = new Texture2D(1, 1);
            frostScrimTex.SetPixel(0, 0, new Color(0.04f, 0.08f, 0.14f, 1f));
            frostScrimTex.Apply();
        }

        private void Update()
        {
            var insp = PartInspectorUI.Instance;
            var rep = ProcessReportGenerator.Instance;
            bool wantFullBlur = (rep != null && rep.showModal);
            bool wantSoftBlur = (insp != null && insp.selectedPart != null);
            float target = wantFullBlur ? 1.0f : (wantSoftBlur ? 0.52f : 0.0f);

            blurBlend = Mathf.MoveTowards(blurBlend, target, Time.deltaTime * blendSpeed * 0.65f);
            if (runtimeBlurVolume != null)
                runtimeBlurVolume.weight = blurBlend;
        }

        private void OnGUI()
        {
            if (blurBlend > 0.02f && frostScrimTex != null)
            {
                GUI.depth = 50;
                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, blurBlend * 0.34f);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), frostScrimTex);
                GUI.color = old;
                GUI.depth = 0;
            }
        }

        private void OnDestroy()
        {
            if (runtimeProfile != null) Destroy(runtimeProfile);
        }
    }
}
