using UnityEngine;

namespace OilTankerDelivery
{
    /// <summary>
    /// Detects solid obstacles (terminals, dolphins, buoys, floating debris, dropped cargo)
    /// around the oil tanker and reports live proximity warnings to the Digital Twin AI monitor.
    /// </summary>
    public class ObstacleProximitySensor : MonoBehaviour
    {
        public float warnRadius = 26f;
        public LayerMask obstacleLayers = ~0;

        private readonly Collider[] hits = new Collider[32];

        private void Update()
        {
            var dt = DigitalTwinMonitor.Instance;
            var ctrl = GetComponent<OilTankerController>();
            // Only warn about collision hazards when ship is moving away from berth
            if (dt == null || ctrl == null || Mathf.Abs(ctrl.currentSpeed) < 0.8f)
            {
                if (dt != null) dt.shipObstacleWarning = false;
                return;
            }

            Vector3 probeCenter = transform.position + transform.forward * 22f + Vector3.up * 2.5f;
            int count = Physics.OverlapSphereNonAlloc(probeCenter, warnRadius, hits, obstacleLayers);

            float bestDist = 999f;
            string bestName = "";

            for (int i = 0; i < count; i++)
            {
                var c = hits[i];
                if (c == null || c.transform.IsChildOf(transform) || c.transform == transform) continue;
                var ip = c.GetComponentInParent<InspectablePart>();
                if (ip != null && ip.category == "CONNECTING PIPE") continue;
                if (ip != null && ip.category == "HARBOR OBSTACLE")
                {
                    float d = Vector3.Distance(transform.position, c.transform.position);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestName = ip.partName;
                    }
                }
            }

            if (bestDist < warnRadius)
            {
                dt.shipObstacleWarning = true;
                dt.nearestObstacleDist = bestDist;
                dt.nearestObstacleName = bestName;
            }
            else
            {
                dt.shipObstacleWarning = false;
            }
        }
    }
}
