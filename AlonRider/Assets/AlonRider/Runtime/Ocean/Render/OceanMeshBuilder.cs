using UnityEngine;
using UnityEngine.Rendering;

namespace AlonRider.Ocean
{
    /// <summary>
    /// Builds the camera-following water grid (prototype: PlaneGeometry with map s -> s*26 + s^3*374).
    /// Dense in the middle, stretching toward the horizon. Built once per quality tier.
    /// </summary>
    public static class OceanMeshBuilder
    {
        /// <param name="cells">Quads per side. (cells+1)^2 vertices.</param>
        /// <param name="inner">Linear extent in metres (prototype 26).</param>
        /// <param name="outer">Cubic extent in metres (prototype 374).</param>
        /// <param name="centerCell">Size in metres of the cell at the centre. The object must be snapped to multiples of this.</param>
        public static Mesh Build(int cells, float inner, float outer, out float centerCell)
        {
            int side = cells + 1;
            var verts = new Vector3[side * side];
            for (int j = 0; j < side; j++)
            {
                float sz = -1f + 2f * j / cells;
                float z = sz * inner + sz * sz * sz * outer;
                for (int i = 0; i < side; i++)
                {
                    float sx = -1f + 2f * i / cells;
                    float x = sx * inner + sx * sx * sx * outer;
                    verts[j * side + i] = new Vector3(x, 0f, z);
                }
            }

            var tris = new int[cells * cells * 6];
            int t = 0;
            for (int j = 0; j < cells; j++)
            {
                for (int i = 0; i < cells; i++)
                {
                    int v00 = j * side + i;
                    int v10 = v00 + 1;
                    int v01 = v00 + side;
                    int v11 = v01 + 1;
                    // Unity front faces are clockwise seen from the front: these two triangles face +Y.
                    tris[t++] = v00; tris[t++] = v01; tris[t++] = v10;
                    tris[t++] = v10; tris[t++] = v01; tris[t++] = v11;
                }
            }

            var mesh = new Mesh { name = "AR_OceanGrid" };
            mesh.indexFormat = verts.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = verts;
            mesh.SetTriangles(tris, 0, false);
            float reach = inner + outer;
            // Vertices are displaced by the shader (waves up to ~6 m, lean ~3 m) so give the culling bounds generous slack.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(2f * reach + 100f, 60f, 2f * reach + 100f));
            mesh.UploadMeshData(true);

            centerCell = 2f * inner / cells;
            return mesh;
        }
    }
}
