using Unity.Mathematics;
using UnityEngine;

namespace AlonRider.Ocean
{
    /// <summary>
    /// Test probe: keeps this object's X/Z where it is and puts it on the water surface with
    /// OceanSurface.GetSurface(). A sphere with Height Offset 0 must look exactly half-sunk everywhere,
    /// including on the steep face, under the lip and in the foam.
    /// Runs in LateUpdate so it uses the interpolated Render frame - the same one the GPU draws.
    /// </summary>
    public sealed class OceanFloater : MonoBehaviour
    {
        [SerializeField, Tooltip("Metres above the surface along world up. 0 = centre exactly on the water.")]
        private float heightOffset;

        [SerializeField, Tooltip("Tilt to match the water normal (use for boards / boxes).")]
        private bool alignToNormal;

        private void LateUpdate()
        {
            if (!OceanSurface.IsReady) return;
            Vector3 p = transform.position;
            float3 n;
            p.y = OceanSurface.GetSurface(p.x, p.z, out n) + heightOffset;
            transform.position = p;
            if (alignToNormal)
                transform.rotation = Quaternion.FromToRotation(Vector3.up, new Vector3(n.x, n.y, n.z));
        }
    }
}
