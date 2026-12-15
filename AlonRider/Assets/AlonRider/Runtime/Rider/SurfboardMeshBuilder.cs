using System.Collections.Generic;
using UnityEngine;

namespace AlonRider.Rider
{
    /// <summary>
    /// Anchors placed on the surfboard mesh for foot IK, rail grabs, and leash attachment.
    /// Zero allocations when queried per frame.
    /// </summary>
    public sealed class SurfboardAnchors : MonoBehaviour
    {
        public Transform frontFootRegular;
        public Transform rearFootRegular;
        public Transform frontFootGoofy;
        public Transform rearFootGoofy;
        public Transform grabRailRight;
        public Transform grabRailLeft;
        public Transform leashPlug;
    }

    /// <summary>
    /// Procedural high-craft surfboard mesh matching the HTML prototype's exact rocker, outline,
    /// stringer, traction pad, thruster fins, and leash plug.
    /// Submesh 0: Fiberglass deck/hull (vertex color R = wax area mask, G = cavity AO)
    /// Submesh 1: Center stringer + nose rail accent
    /// Submesh 2: Tail traction pad
    /// Submesh 3: 3 thruster fins + leash plug
    /// </summary>
    public static class SurfboardMeshBuilder
    {
        public static float EvaluateRocker(float t, float noseRocker, float tailRocker)
        {
            return noseRocker * Mathf.Pow(Mathf.Max(0f, t), 3f)
                 + tailRocker * Mathf.Pow(Mathf.Max(0f, -t), 3f);
        }

        public static float EvaluateHalfWidth(float t, float halfWidth)
        {
            if (t > 0f) return halfWidth * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(t, 2.3f)), 0.82f);
            return halfWidth * (1f - 0.55f * Mathf.Pow(-t, 2.6f));
        }

        public static Mesh BuildMesh(RiderVisualConfig cfg)
        {
            int sl = cfg != null ? cfg.boardLengthSegments : 52;
            int ring = cfg != null ? cfg.boardRingSegments : 28;
            float L = cfg != null ? cfg.boardLength : 2.5875f;
            float HW = cfg != null ? cfg.boardHalfWidth : 0.3565f;
            float noseR = cfg != null ? cfg.noseRocker : 0.1955f;
            float tailR = cfg != null ? cfg.tailRocker : 0.069f;
            float thick = cfg != null ? cfg.deckThickness : 0.056f;
            float offsetY = cfg != null ? cfg.deckOffsetY : 0.032f;
            float strFrac = cfg != null ? cfg.stringerWidthFraction : 0.075f;
            float padW = cfg != null ? cfg.tractionPadWidth : 0.34f;
            float padL = cfg != null ? cfg.tractionPadLength : 0.45f;
            float padZ = cfg != null ? cfg.tractionPadCenterZ : -0.84f;
            float finH = cfg != null ? cfg.finHeight : 0.135f;
            float finL = cfg != null ? cfg.finLength : 0.18f;
            float plugZ = cfg != null ? cfg.leashPlugZ : -1.16f;

            var verts = new List<Vector3>(8192);
            var uvs = new List<Vector2>(8192);
            var cols = new List<Color>(8192);

            var sub0 = new List<int>(8192); // Fiberglass body
            var sub1 = new List<int>(2048); // Stringer & rail nose stripe
            var sub2 = new List<int>(512);  // Traction pad
            var sub3 = new List<int>(1024); // Thruster fins & leash plug

            // ---- 1. Main body hull
            AddEllipticShell(verts, uvs, cols, sub0, sl, ring, L, HW, noseR, tailR, thick, offsetY, 1f, true);

            // ---- 2. Stringer strip along centerline + nose rail stripe
            AddEllipticShell(verts, uvs, cols, sub1, sl, 16, L * 0.996f, HW * strFrac, noseR, tailR, thick * 1.05f, offsetY + 0.002f, 1f, false);
            AddEllipticShell(verts, uvs, cols, sub1, sl, 16, L * 1.003f, HW * 1.012f, noseR, tailR, thick * 0.34f, offsetY, 1f, false);

            // ---- 3. Traction pad on tail (raised stepped kicktail pad)
            AddTractionPad(verts, uvs, cols, sub2, padW, padL, padZ, noseR, tailR, L, HW, thick, offsetY);

            // ---- 4. Thruster fins (center + 2 side rail fins) + leash plug
            float baseFinY = offsetY + EvaluateRocker(-0.85f, noseR, tailR) - thick * 0.65f;
            AddFin(verts, uvs, cols, sub3, new Vector3(0f, baseFinY, -L * 0.43f), 0f, finH, finL);
            AddFin(verts, uvs, cols, sub3, new Vector3(-HW * 0.56f, baseFinY + 0.01f, -L * 0.33f), -4f, finH * 0.92f, finL * 0.9f);
            AddFin(verts, uvs, cols, sub3, new Vector3(HW * 0.56f, baseFinY + 0.01f, -L * 0.33f), 4f, finH * 0.92f, finL * 0.9f);

            float plugT = Mathf.Clamp((plugZ / (L * 0.5f)), -0.98f, 0.98f);
            float plugY = offsetY + EvaluateRocker(plugT, noseR, tailR) + thick * (1f - 0.75f * Mathf.Pow(Mathf.Abs(plugT), 3f));
            AddCylinderCap(verts, uvs, cols, sub3, new Vector3(0f, plugY + 0.002f, plugZ), 0.022f, 0.01f, 12);

            var mesh = new Mesh
            {
                name = "AR_Surfboard",
                subMeshCount = 4
            };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(sub0, 0);
            mesh.SetTriangles(sub1, 1);
            mesh.SetTriangles(sub2, 2);
            mesh.SetTriangles(sub3, 3);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddEllipticShell(
            List<Vector3> verts, List<Vector2> uvs, List<Color> cols, List<int> tris,
            int sl, int ring, float L, float HW, float noseR, float tailR,
            float thick, float offsetY, float scaleW, bool includeWaxMask)
        {
            int start = verts.Count;
            for (int i = 0; i <= sl; i++)
            {
                float t = -1f + 2f * i / sl;
                float w = Mathf.Max(EvaluateHalfWidth(t, HW) * scaleW, 0.004f);
                float th = thick * (1f - 0.75f * Mathf.Pow(Mathf.Abs(t), 3f));
                float r = EvaluateRocker(t, noseR, tailR);
                float z = t * L * 0.5f;

                for (int j = 0; j < ring; j++)
                {
                    float a = (float)j / ring * Mathf.PI * 2f;
                    float ca = Mathf.Cos(a);
                    float sa = Mathf.Sin(a);

                    float x = w * Mathf.Sign(ca) * Mathf.Pow(Mathf.Abs(ca), 0.6f);
                    float y = offsetY + r + th * Mathf.Sign(sa) * Mathf.Pow(Mathf.Abs(sa), 0.8f);

                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2((float)j / ring, i / (float)sl));

                    float wax = 0f;
                    if (includeWaxMask && sa > 0.15f)
                    {
                        float longFactor = Mathf.SmoothStep(-0.48f, -0.25f, t) * (1f - Mathf.SmoothStep(0.32f, 0.58f, t));
                        float latFactor = 1f - Mathf.SmoothStep(0.55f, 0.92f, Mathf.Abs(ca));
                        wax = longFactor * latFactor;
                    }
                    float ao = sa < -0.2f ? 0.75f : 1f;
                    cols.Add(new Color(wax, ao, 1f, 1f));
                }
            }

            for (int i = 0; i < sl; i++)
            {
                for (int j = 0; j < ring; j++)
                {
                    int a = start + i * ring + j;
                    int b = start + i * ring + (j + 1) % ring;
                    int c = a + ring;
                    int d = b + ring;
                    // Outward winding in Unity left-handed coordinates
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            for (int j = 1; j < ring - 1; j++)
            {
                tris.Add(start); tris.Add(start + j); tris.Add(start + j + 1);
                int o = start + sl * ring;
                tris.Add(o); tris.Add(o + j + 1); tris.Add(o + j);
            }
        }

        private static void AddTractionPad(
            List<Vector3> verts, List<Vector2> uvs, List<Color> cols, List<int> tris,
            float padW, float padL, float padZ, float noseR, float tailR, float L, float HW, float thick, float offsetY)
        {
            const int nx = 6;
            const int nz = 10;
            int start = verts.Count;
            float padH = 0.011f;

            for (int iz = 0; iz <= nz; iz++)
            {
                float vz = (float)iz / nz;
                float z = padZ + (vz - 0.5f) * padL;
                float t = Mathf.Clamp(z / (L * 0.5f), -0.98f, 0.98f);
                float wAtZ = Mathf.Min(padW * 0.5f, EvaluateHalfWidth(t, HW) * 0.84f);
                float surfY = offsetY + EvaluateRocker(t, noseR, tailR) + thick * (1f - 0.75f * Mathf.Pow(Mathf.Abs(t), 3f));
                float kick = vz < 0.2f ? Mathf.Lerp(0.022f, 0f, vz / 0.2f) : 0f;

                for (int ix = 0; ix <= nx; ix++)
                {
                    float vx = (float)ix / nx;
                    float x = (vx - 0.5f) * 2f * wAtZ;
                    float arch = (1f - Mathf.Abs(vx - 0.5f) * 2f) * 0.006f;
                    verts.Add(new Vector3(x, surfY + padH + kick + arch, z));
                    uvs.Add(new Vector2(vx, vz));
                    cols.Add(new Color(0f, 0.9f, 1f, 1f));
                }
            }

            int row = nx + 1;
            for (int iz = 0; iz < nz; iz++)
            {
                for (int ix = 0; ix < nx; ix++)
                {
                    int a = start + iz * row + ix;
                    int b = a + 1;
                    int c = a + row;
                    int d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }
        }

        private static void AddFin(
            List<Vector3> verts, List<Vector2> uvs, List<Color> cols, List<int> tris,
            Vector3 root, float cantDeg, float height, float chord)
        {
            const int prof = 6;
            float thickness = 0.008f;
            Quaternion cant = Quaternion.Euler(0f, 0f, cantDeg);
            int start = verts.Count;

            // Left and right sides of a swept thruster fin
            for (int side = -1; side <= 1; side += 2)
            {
                int sideStart = verts.Count;
                for (int i = 0; i <= prof; i++)
                {
                    float v = (float)i / prof; // 0 = base, 1 = tip
                    float y = -v * height;
                    float leZ = Mathf.Lerp(chord * 0.5f, -chord * 0.45f, Mathf.Pow(v, 0.85f));
                    float teZ = Mathf.Lerp(-chord * 0.5f, -chord * 0.72f, Mathf.Pow(v, 1.15f));
                    float foil = thickness * (1f - v * 0.78f) * side;

                    Vector3 pLead = root + cant * new Vector3(foil * 0.4f, y, leZ);
                    Vector3 pMid = root + cant * new Vector3(foil, y, (leZ + teZ) * 0.5f);
                    Vector3 pTrail = root + cant * new Vector3(foil * 0.25f, y, teZ);

                    verts.Add(pLead); uvs.Add(new Vector2(0f, v)); cols.Add(new Color(0f, 0.75f, 1f, 1f));
                    verts.Add(pMid);  uvs.Add(new Vector2(0.5f, v)); cols.Add(new Color(0f, 0.75f, 1f, 1f));
                    verts.Add(pTrail); uvs.Add(new Vector2(1f, v)); cols.Add(new Color(0f, 0.75f, 1f, 1f));
                }

                for (int i = 0; i < prof; i++)
                {
                    int r0 = sideStart + i * 3;
                    int r1 = r0 + 3;
                    if (side > 0)
                    {
                        tris.Add(r0); tris.Add(r0 + 1); tris.Add(r1);
                        tris.Add(r0 + 1); tris.Add(r1 + 1); tris.Add(r1);
                        tris.Add(r0 + 1); tris.Add(r0 + 2); tris.Add(r1 + 1);
                        tris.Add(r0 + 2); tris.Add(r1 + 2); tris.Add(r1 + 1);
                    }
                    else
                    {
                        tris.Add(r0); tris.Add(r1); tris.Add(r0 + 1);
                        tris.Add(r0 + 1); tris.Add(r1); tris.Add(r1 + 1);
                        tris.Add(r0 + 1); tris.Add(r1 + 1); tris.Add(r0 + 2);
                        tris.Add(r0 + 2); tris.Add(r1 + 1); tris.Add(r1 + 2);
                    }
                }
            }
            _ = start;
        }

        private static void AddCylinderCap(
            List<Vector3> verts, List<Vector2> uvs, List<Color> cols, List<int> tris,
            Vector3 center, float radius, float height, int sides)
        {
            int topCenter = verts.Count;
            verts.Add(center + Vector3.up * height);
            uvs.Add(new Vector2(0.5f, 0.5f));
            cols.Add(new Color(0f, 0.65f, 1f, 1f));

            int ringStart = verts.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = (float)i / sides * Mathf.PI * 2f;
                verts.Add(center + new Vector3(Mathf.Cos(a) * radius, height, Mathf.Sin(a) * radius));
                uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                cols.Add(new Color(0f, 0.65f, 1f, 1f));
            }
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                tris.Add(topCenter); tris.Add(ringStart + next); tris.Add(ringStart + i);
            }
        }

        /// <summary>Creates or updates the SurfboardAnchors child transforms on a board root.</summary>
        public static SurfboardAnchors EnsureAnchors(Transform boardRoot, RiderVisualConfig cfg)
        {
            var anchors = boardRoot.GetComponent<SurfboardAnchors>();
            if (anchors == null) anchors = boardRoot.gameObject.AddComponent<SurfboardAnchors>();

            Vector3 frontPos = cfg != null ? cfg.frontFootLocalPos : new Vector3(0.012f, 0.082f, 0.25f);
            Vector3 rearPos = cfg != null ? cfg.rearFootLocalPos : new Vector3(0.005f, 0.088f, -0.68f);
            float frontYaw = cfg != null ? cfg.frontFootYawDeg : 28f;
            float rearYaw = cfg != null ? cfg.rearFootYawDeg : 78f;
            Vector3 grabR = cfg != null ? cfg.grabRailLocalOffset : new Vector3(0.28f, 0.08f, 0.02f);
            float plugZ = cfg != null ? cfg.leashPlugZ : -1.16f;
            float L = cfg != null ? cfg.boardLength : 2.5875f;
            float noseR = cfg != null ? cfg.noseRocker : 0.1955f;
            float tailR = cfg != null ? cfg.tailRocker : 0.069f;
            float thick = cfg != null ? cfg.deckThickness : 0.056f;
            float offY = cfg != null ? cfg.deckOffsetY : 0.032f;

            float plugT = Mathf.Clamp(plugZ / (L * 0.5f), -0.98f, 0.98f);
            float plugY = offY + EvaluateRocker(plugT, noseR, tailR) + thick * (1f - 0.75f * Mathf.Pow(Mathf.Abs(plugT), 3f)) + 0.012f;

            anchors.frontFootRegular = GetOrCreate(boardRoot, "FrontFootRegular", frontPos, Quaternion.Euler(0f, frontYaw, 0f));
            anchors.rearFootRegular = GetOrCreate(boardRoot, "RearFootRegular", rearPos, Quaternion.Euler(0f, rearYaw, 0f));
            anchors.frontFootGoofy = GetOrCreate(boardRoot, "FrontFootGoofy", new Vector3(-frontPos.x, frontPos.y, frontPos.z), Quaternion.Euler(0f, -frontYaw, 0f));
            anchors.rearFootGoofy = GetOrCreate(boardRoot, "RearFootGoofy", new Vector3(-rearPos.x, rearPos.y, rearPos.z), Quaternion.Euler(0f, -rearYaw, 0f));
            anchors.grabRailRight = GetOrCreate(boardRoot, "GrabRailRight", grabR, Quaternion.Euler(0f, 0f, -65f));
            anchors.grabRailLeft = GetOrCreate(boardRoot, "GrabRailLeft", new Vector3(-grabR.x, grabR.y, grabR.z), Quaternion.Euler(0f, 0f, 65f));
            anchors.leashPlug = GetOrCreate(boardRoot, "LeashPlug", new Vector3(0f, plugY, plugZ), Quaternion.identity);

            return anchors;
        }

        private static Transform GetOrCreate(Transform parent, string childName, Vector3 localPos, Quaternion localRot)
        {
            Transform t = parent.Find(childName);
            if (t == null)
            {
                var go = new GameObject(childName);
                t = go.transform;
                t.SetParent(parent, false);
            }
            t.localPosition = localPos;
            t.localRotation = localRot;
            return t;
        }
    }
}
