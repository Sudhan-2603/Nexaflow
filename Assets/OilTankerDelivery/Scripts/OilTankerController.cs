using UnityEngine;
using UnityEngine.InputSystem;

namespace OilTankerDelivery
{
    /// <summary>
    /// Controls the PETRO TITAN oil tanker (manual New Input System controls OR Autopilot waypoints).
    /// Also animates propeller spin, rudder angle, radar scanners, deck crane idle sway, and wakes.
    /// </summary>
    public class OilTankerController : MonoBehaviour
    {
        [Header("Ship Performance")]
        public float maxForwardSpeed = 14.5f;   // m/s (scaled harbor cruise speed)
        public float maxReverseSpeed = 5.5f;
        public float acceleration = 4.2f;
        public float waterDrag = 0.65f;
        public float maxTurnRate = 24.0f;       // deg/s
        public float rudderResponse = 3.2f;

        [Header("Mechanical References (Auto-found if null)")]
        public Transform propeller;
        public Transform rudder;
        public Transform radarMain;
        public Transform radarAux;
        public Transform craneBoom;
        public ParticleSystem bowWakeParticles;
        public ParticleSystem sternWakeParticles;
        public ParticleSystem funnelSmokeParticles;

        [Header("Live Telemetry")]
        public float currentSpeed;
        public float throttle;          // -1 .. +1
        public float rudderAngle;       // -1 .. +1
        public bool engineLocked;       // True while moored & pumping oil
        public bool autopilotActive;

        private BuoyancyFloat buoyancy;
        private float headingDeg;
        private float craneBaseYaw;

        private Vector3[] autopilotWaypoints;
        private int waypointIndex;
        private float autopilotFinalYaw;
        private System.Action onAutopilotArrived;

        private void Awake()
        {
            buoyancy = GetComponent<BuoyancyFloat>();
            if (buoyancy != null)
            {
                buoyancy.readYawFromTransform = false;
                buoyancy.SetYaw(transform.eulerAngles.y);
            }
            headingDeg = transform.eulerAngles.y;
            AutoFindMechanicalParts();
            if (craneBoom != null) craneBaseYaw = craneBoom.localEulerAngles.y;
        }

        public void AutoFindMechanicalParts()
        {
            if (propeller == null) propeller = FindDeepChild(transform, "Propeller");
            if (rudder == null) rudder = FindDeepChild(transform, "Rudder");
            if (radarMain == null) radarMain = FindDeepChild(transform, "RadarScanner_Main");
            if (radarAux == null) radarAux = FindDeepChild(transform, "RadarScanner_Aux");
            if (craneBoom == null) craneBoom = FindDeepChild(transform, "CraneBoom");
        }

        private static Transform FindDeepChild(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = FindDeepChild(child, name);
                if (found != null) return found;
            }
            return null;
        }

        public void CommandAutopilotRoute(Vector3[] waypoints, float finalHeadingDeg, System.Action onArrived)
        {
            autopilotWaypoints = waypoints;
            waypointIndex = 0;
            autopilotFinalYaw = finalHeadingDeg;
            onAutopilotArrived = onArrived;
            autopilotActive = true;
            engineLocked = false;
        }

        public void CancelAutopilot()
        {
            autopilotActive = false;
            autopilotWaypoints = null;
            onAutopilotArrived = null;
        }

        public void StopShipImmediately()
        {
            currentSpeed = 0f;
            throttle = 0f;
            rudderAngle = 0f;
        }

        public void SetHeadingAndPosition(Vector3 pos, float yawDeg)
        {
            pos.y = transform.position.y;
            transform.position = pos;
            headingDeg = yawDeg;
            if (buoyancy != null) buoyancy.SetYaw(yawDeg);
            else transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float throttleCmd = 0f;
            float steerCmd = 0f;
            bool brake = false;

            if (engineLocked)
            {
                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, acceleration * 2.5f * dt);
                throttle = Mathf.Lerp(throttle, 0f, dt * 5f);
                rudderAngle = Mathf.Lerp(rudderAngle, 0f, dt * 4f);
            }
            else if (autopilotActive && autopilotWaypoints != null && autopilotWaypoints.Length > 0)
            {
                EvaluateAutopilot(dt, out throttleCmd, out steerCmd, out brake);
                IntegrateShipMotion(dt, throttleCmd, steerCmd, brake);
            }
            else
            {
                ReadManualInput(out throttleCmd, out steerCmd, out brake);
                IntegrateShipMotion(dt, throttleCmd, steerCmd, brake);
            }

            AnimateShipSystems(dt);
        }

        private void ReadManualInput(out float throttleCmd, out float steerCmd, out bool brake)
        {
            throttleCmd = 0f;
            steerCmd = 0f;
            brake = false;

            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttleCmd += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) throttleCmd -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steerCmd += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steerCmd -= 1f;
            if (kb.spaceKey.isPressed) brake = true;
        }

        private void EvaluateAutopilot(float dt, out float throttleCmd, out float steerCmd, out bool brake)
        {
            throttleCmd = 0f;
            steerCmd = 0f;
            brake = false;

            Vector3 target = autopilotWaypoints[waypointIndex];
            Vector3 toTarget = target - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;
            bool isLast = (waypointIndex == autopilotWaypoints.Length - 1);

            if (!isLast && dist < 14f)
            {
                waypointIndex++;
                target = autopilotWaypoints[waypointIndex];
                toTarget = target - transform.position;
                toTarget.y = 0f;
                dist = toTarget.magnitude;
                isLast = (waypointIndex == autopilotWaypoints.Length - 1);
            }

            if (isLast && dist < 3.6f)
            {
                // Final berth alignment
                float yawErr = Mathf.DeltaAngle(headingDeg, autopilotFinalYaw);
                headingDeg = Mathf.MoveTowardsAngle(headingDeg, autopilotFinalYaw, maxTurnRate * 1.4f * dt);
                Vector3 snapPos = Vector3.MoveTowards(transform.position, new Vector3(target.x, transform.position.y, target.z), 2.8f * dt);
                transform.position = snapPos;
                if (buoyancy != null) buoyancy.SetYaw(headingDeg);

                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, acceleration * 2.0f * dt);
                brake = true;

                if (dist < 0.75f && Mathf.Abs(yawErr) < 1.8f)
                {
                    SetHeadingAndPosition(new Vector3(target.x, transform.position.y, target.z), autopilotFinalYaw);
                    StopShipImmediately();
                    autopilotActive = false;
                    var cb = onAutopilotArrived;
                    onAutopilotArrived = null;
                    cb?.Invoke();
                }
                return;
            }

            float desiredYaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
            float angleErr = Mathf.DeltaAngle(headingDeg, desiredYaw);
            steerCmd = Mathf.Clamp(angleErr / 32f, -1f, 1f);

            float speedScale = isLast ? Mathf.Clamp01(dist / 28f) : 1.0f;
            float turnSlow = Mathf.Lerp(1.0f, 0.45f, Mathf.Abs(steerCmd));
            throttleCmd = Mathf.Clamp(0.28f + 0.72f * speedScale, 0.25f, 1.0f) * turnSlow;

            // Gentle crab-in assist right near final dock berth
            if (isLast && dist < 12f)
            {
                throttleCmd *= 0.65f;
                Vector3 lateral = Vector3.MoveTowards(transform.position, new Vector3(target.x, transform.position.y, target.z), 1.4f * dt);
                transform.position = new Vector3(lateral.x, transform.position.y, lateral.z);
            }
        }

        private void IntegrateShipMotion(float dt, float throttleCmd, float steerCmd, bool brake)
        {
            if (brake)
            {
                throttle = Mathf.MoveTowards(throttle, 0f, dt * 2.4f);
                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, acceleration * 2.2f * dt);
            }
            else
            {
                if (Mathf.Abs(throttleCmd) > 0.01f)
                {
                    throttle = Mathf.MoveTowards(throttle, throttleCmd, dt * 1.6f);
                    float targetSpd = throttle >= 0f ? throttle * maxForwardSpeed : throttle * maxReverseSpeed;
                    currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpd, acceleration * dt);
                }
                else
                {
                    throttle = Mathf.MoveTowards(throttle, 0f, dt * 0.9f);
                    currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, waterDrag * 2.2f * dt);
                }
            }

            rudderAngle = Mathf.Lerp(rudderAngle, steerCmd, dt * rudderResponse);

            // Allow gentle bow-thruster turn even when nearly stationary for smooth harbor docking
            float speedFactor = Mathf.Clamp01(Mathf.Abs(currentSpeed) / 6.0f);
            float dirSign = currentSpeed < -0.5f ? -1f : 1f;
            float turnStrength = Mathf.Lerp(0.35f, 1.0f, speedFactor);
            headingDeg += rudderAngle * maxTurnRate * turnStrength * dirSign * dt;

            if (buoyancy != null)
            {
                buoyancy.SetYaw(headingDeg);
            }
            else
            {
                transform.rotation = Quaternion.Euler(0f, headingDeg, 0f);
            }

            Vector3 forwardFlat = Quaternion.Euler(0f, headingDeg, 0f) * Vector3.forward;
            Vector3 moveDelta = forwardFlat * (currentSpeed * dt);
            if (!autopilotActive && moveDelta.sqrMagnitude > 1e-6f && IsHullPathBlocked(transform.position + moveDelta, headingDeg, out string blockerName))
            {
                // Solid obstacle block — prevent vessel from passing through jetties, buoys, islands, or debris!
                currentSpeed = 0f;
                throttle = 0f;
                var dtMon = DigitalTwinMonitor.Instance;
                if (dtMon != null)
                {
                    dtMon.shipObstacleWarning = true;
                    dtMon.nearestObstacleName = blockerName;
                    dtMon.nearestObstacleDist = 0.5f;
                }
            }
            else
            {
                transform.position += moveDelta;
            }
        }

        private readonly Collider[] hullHits = new Collider[24];

        private bool IsHullPathBlocked(Vector3 nextPos, float yawDeg, out string blockerName)
        {
            blockerName = "";
            Vector3 halfExt = new Vector3(4.8f, 3.0f, 22.0f);
            Vector3 center = new Vector3(nextPos.x, 3.0f, nextPos.z);
            int count = Physics.OverlapBoxNonAlloc(center, halfExt, hullHits, Quaternion.Euler(0f, yawDeg, 0f));
            for (int i = 0; i < count; i++)
            {
                var col = hullHits[i];
                if (col == null || col.transform == transform || col.transform.IsChildOf(transform)) continue;
                var ip = col.GetComponentInParent<InspectablePart>();
                if (ip != null && (ip.category == "CONNECTING PIPE" || ip.category == "LOADING ARM" || ip.category == "ISOLATION VALVE"))
                    continue;
                if (col.gameObject.name.Contains("ZoneRing") || col.gameObject.name.Contains("Ocean"))
                    continue;
                blockerName = ip != null ? ip.partName : col.gameObject.name;
                return true;
            }
            return false;
        }

        private void AnimateShipSystems(float dt)
        {
            // Propeller spins proportional to throttle / speed
            if (propeller != null)
            {
                float spinSpeed = (Mathf.Abs(currentSpeed) * 95f + Mathf.Abs(throttle) * 240f) * (currentSpeed < -0.1f ? -1f : 1f);
                propeller.Rotate(Vector3.forward, spinSpeed * dt, Space.Self);
            }

            // Rudder turns smoothly
            if (rudder != null)
            {
                rudder.localRotation = Quaternion.Euler(0f, -rudderAngle * 34f, 0f);
            }

            // Navigation radar scanners continuously rotate
            if (radarMain != null) radarMain.Rotate(Vector3.up, 72f * dt, Space.Self);
            if (radarAux != null) radarAux.Rotate(Vector3.up, -110f * dt, Space.Self);

            // Subtle crane boom idle sway
            if (craneBoom != null)
            {
                float sway = Mathf.Sin(Time.time * 0.35f) * 8f;
                craneBoom.localRotation = Quaternion.Euler(0f, craneBaseYaw + sway, 0f);
            }

            // Wake & exhaust particle emission rates
            float speedNorm = Mathf.Clamp01(Mathf.Abs(currentSpeed) / maxForwardSpeed);
            SetEmissionRate(bowWakeParticles, Mathf.Lerp(0f, 38f, speedNorm));
            SetEmissionRate(sternWakeParticles, Mathf.Lerp(4f, 55f, speedNorm));
            SetEmissionRate(funnelSmokeParticles, Mathf.Lerp(6f, 22f, Mathf.Max(speedNorm, Mathf.Abs(throttle))));
        }

        private static void SetEmissionRate(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTime = rate;
        }
    }
}
