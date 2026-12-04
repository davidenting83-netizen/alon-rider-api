using Unity.Mathematics;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace AlonRider.Ocean
{
    /// <summary>
    /// Scene-view gizmos: crest line of every wave (current = yellow, upcoming = cyan, others = grey),
    /// the peel line (red) and a label with size / height / distance. Works in Play mode.
    /// </summary>
    public sealed class WaveGizmos : MonoBehaviour
    {
        [SerializeField] private WaveManager waves;
        [SerializeField, Tooltip("Crest line is drawn this many metres left and right of the focus.")] private float halfLength = 160f;
        [SerializeField, Tooltip("Metres between crest line points.")] private float step = 4f;
        [SerializeField, Tooltip("Peel line is drawn from this far behind the crest...")] private float peelFrom = -8f;
        [SerializeField, Tooltip("...to this far in front of it.")] private float peelTo = 16f;
        [SerializeField] private bool drawLabels = true;

        private void OnDrawGizmos()
        {
            if (!Application.isPlaying || waves == null || !OceanSurface.IsReady) return;
            OceanFrame frame = waves.RenderFrame;
            Transform focus = waves.Focus;
            float fx = focus != null ? focus.position.x : 0f;
            float stepM = Mathf.Max(0.5f, step);

            for (int slot = 0; slot < waves.SlotCount; slot++)
            {
                WaveInfo info;
                if (!waves.TryGetWave(slot, out info) || info.amplitude <= 0.01f) continue;

                Color c = slot == waves.CurrentSlot ? Color.yellow : (slot == waves.UpcomingSlot ? Color.cyan : Color.gray);
                c.a = Mathf.Clamp01(info.amplitude);
                Gizmos.color = c;

                // crest line
                bool has = false;
                Vector3 prev = Vector3.zero;
                for (float x = fx - halfLength; x <= fx + halfLength; x += stepM)
                {
                    float crestZ = waves.GetCrestZ(slot, x);
                    float3 p = OceanSurface.Displace(frame, x, crestZ);
                    Vector3 v = new Vector3(p.x, p.y + 0.1f, p.z);
                    if (has) Gizmos.DrawLine(prev, v);
                    prev = v;
                    has = true;
                }

                // peel line (across the wave at u = peel)
                Gizmos.color = new Color(1f, 0.15f, 0.1f, c.a);
                float crestAtPeel = waves.GetCrestZ(slot, info.peelX);
                has = false;
                for (float d = peelFrom; d <= peelTo; d += 1f)
                {
                    float3 p = OceanSurface.Displace(frame, info.peelX, crestAtPeel + d);
                    Vector3 v = new Vector3(p.x, p.y + 0.15f, p.z);
                    if (has) Gizmos.DrawLine(prev, v);
                    prev = v;
                    has = true;
                }
                float3 tip = OceanSurface.Displace(frame, info.peelX, crestAtPeel);
                Gizmos.DrawWireSphere(new Vector3(tip.x, tip.y + 0.3f, tip.z), 0.8f);

#if UNITY_EDITOR
                if (drawLabels)
                {
                    Handles.color = c;
                    Handles.Label(new Vector3(tip.x, tip.y + 3f, tip.z),
                        info.size + "  H=" + info.height.ToString("0.0") + "  d=" + info.distanceFromCrest.ToString("0") + "m");
                }
#endif
            }
        }
    }
}
