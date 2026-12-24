using System.Collections.Generic;
using UnityEngine;

namespace OilTankerDelivery
{
    /// <summary>
    /// Animates the 3 Chiksan-style Marine Loading Arms on an Oil Terminal jetty
    /// from parked upright position to coupled position onto the tanker manifold.
    /// Uses handedness-proof world-direction rotations so it works for any jetty orientation.
    /// </summary>
    public class LoadingArmAnimator : MonoBehaviour
    {
        [System.Serializable]
        public struct ArmRig
        {
            public Transform inboard;
            public Transform outboard;
            public Quaternion inboardRestLocal;
            public Quaternion outboardRestLocal;
            public Vector3 inboardDirLocal;   // Direction from inboard pivot to outboard pivot in root space
            public Vector3 outboardDirLocal;  // Rest direction of outboard arm in root space
        }

        [Header("Arm Coupling Angles (degrees from vertical toward water)")]
        public float inboardTiltDeg = 38f;
        public float outboardWorldTiltDeg = 15f;
        public float armMoveSpeed = 1.6f;

        [Header("Runtime State")]
        [Range(0f, 1f)] public float couplingProgress;
        public bool targetCoupled;
        public bool oilFlowActive;
        public Color flowColor = new Color(1.0f, 0.58f, 0.10f, 1f);
        public float flowDirection = 1.0f; // +1 into ship (load), -1 into terminal (unload)

        public List<ArmRig> arms = new List<ArmRig>();
        public List<Renderer> flowTubeRenderers = new List<Renderer>();
        public ParticleSystem transferSparksOrMist;

        private static readonly int FlowActiveId = Shader.PropertyToID("_FlowActive");
        private static readonly int FlowSpeedId  = Shader.PropertyToID("_FlowSpeed");
        private static readonly int FlowColorId  = Shader.PropertyToID("_FlowColor");

        private void Awake()
        {
            AutoDiscoverArms();
        }

        public void AutoDiscoverArms()
        {
            if (arms.Count > 0) return;
            for (int i = 0; i < 3; i++)
            {
                Transform inb = FindDeep(transform, $"LoadingArm_{i}_Inboard");
                Transform outb = FindDeep(transform, $"LoadingArm_{i}_Outboard");
                if (inb != null && outb != null)
                {
                    arms.Add(new ArmRig
                    {
                        inboard = inb,
                        outboard = outb,
                        inboardRestLocal = inb.localRotation,
                        outboardRestLocal = outb.localRotation,
                        inboardDirLocal = transform.InverseTransformVector(outb.position - inb.position).normalized,
                        outboardDirLocal = Vector3.down
                    });
                }
            }
        }

        private static Transform FindDeep(Transform root, string targetName)
        {
            if (root.name == targetName) return root;
            foreach (Transform c in root)
            {
                var r = FindDeep(c, targetName);
                if (r != null) return r;
            }
            return null;
        }

        private void Update()
        {
            float target = targetCoupled ? 1f : 0f;
            couplingProgress = Mathf.MoveTowards(couplingProgress, target, Time.deltaTime * armMoveSpeed * 0.5f);
            float t = Mathf.SmoothStep(0f, 1f, couplingProgress);

            // Water-facing outward direction is jetty local -X (transform.TransformDirection(-Vector3.right))
            Vector3 waterDir = (-transform.right).normalized;
            Vector3 upDir = transform.up;
            // Desired inboard arm leans from +upDir toward +waterDir by inboardTiltDeg
            Vector3 inGoalDir = (upDir * Mathf.Cos(inboardTiltDeg * Mathf.Deg2Rad) +
                                 waterDir * Mathf.Sin(inboardTiltDeg * Mathf.Deg2Rad)).normalized;
            // Desired outboard arm points down with a gentle outward lean toward the ship manifold
            Vector3 outGoalDir = (-upDir * Mathf.Cos(outboardWorldTiltDeg * Mathf.Deg2Rad) +
                                  waterDir * Mathf.Sin(outboardWorldTiltDeg * Mathf.Deg2Rad)).normalized;

            for (int i = 0; i < arms.Count; i++)
            {
                var rig = arms[i];
                if (rig.inboard == null || rig.outboard == null) continue;

                // Reset to rest before computing world rotation delta
                rig.inboard.localRotation = rig.inboardRestLocal;
                rig.outboard.localRotation = rig.outboardRestLocal;

                Vector3 curInDir = (rig.outboard.position - rig.inboard.position).normalized;
                if (curInDir.sqrMagnitude > 0.001f)
                {
                    Quaternion deltaInWorld = Quaternion.FromToRotation(curInDir, inGoalDir);
                    Quaternion fullInWorld = deltaInWorld * rig.inboard.rotation;
                    rig.inboard.rotation = Quaternion.Slerp(rig.inboard.rotation, fullInWorld, t);
                }

                // Outboard swings smoothly from vertical down toward outGoalDir (accounting for rotated inboard parent!)
                Vector3 curOutDir = -upDir;
                Transform flange = rig.outboard.Find($"LoadingArm_{i}_CouplerElbow");
                if (flange != null)
                {
                    curOutDir = (flange.position - rig.outboard.position).normalized;
                }
                else
                {
                    curOutDir = rig.outboard.TransformDirection(Vector3.down).normalized;
                }

                if (curOutDir.sqrMagnitude > 0.001f)
                {
                    Quaternion deltaOutWorld = Quaternion.FromToRotation(curOutDir, outGoalDir);
                    Quaternion fullOutWorld = deltaOutWorld * rig.outboard.rotation;
                    rig.outboard.rotation = Quaternion.Slerp(rig.outboard.rotation, fullOutWorld, t);
                }
            }

            float activeVal = (oilFlowActive && couplingProgress > 0.85f) ? 1.0f : 0.0f;
            for (int i = 0; i < flowTubeRenderers.Count; i++)
            {
                var r = flowTubeRenderers[i];
                if (r == null) continue;
                r.enabled = activeVal > 0.05f;
                if (r.enabled && r.material != null)
                {
                    r.material.SetFloat(FlowActiveId, activeVal);
                    r.material.SetFloat(FlowSpeedId, 2.8f * flowDirection);
                    r.material.SetColor(FlowColorId, flowColor);
                }
            }

            if (transferSparksOrMist != null)
            {
                var em = transferSparksOrMist.emission;
                em.rateOverTime = activeVal > 0.05f ? 14f : 0f;
            }
        }
    }
}
