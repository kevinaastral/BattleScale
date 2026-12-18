using System.Collections.Generic;
using UnityEngine;

namespace BattleScale.UnityHost
{
    /// <summary>Builds the three reusable, flat shaded soldier meshes used by the instanced battlefield renderer.</summary>
    internal static class LowPolySoldierMeshFactory
    {
        private enum Surface : byte { Team, Shade, Steel }

        internal static Mesh Infantry(bool flagbearer = false) => Build(false, false, flagbearer);
        internal static Mesh Archer() => Build(true, false, false);
        internal static Mesh Guardian() => Build(false, true, false);

        private static Mesh Build(bool archer, bool guardian, bool flagbearer)
        {
            var vertices = new List<Vector3>(256);
            var triangles = new List<int>(512);
            var surfaces = new List<Vector2>(256);

            // Greaves and boots: dark, separated lower silhouette.
            Box(vertices, triangles, surfaces, new Vector3(-0.115f, 0.16f, 0), new Vector3(0.17f, 0.31f, 0.26f), Surface.Shade);
            Box(vertices, triangles, surfaces, new Vector3(0.115f, 0.16f, 0), new Vector3(0.17f, 0.31f, 0.26f), Surface.Shade);
            Box(vertices, triangles, surfaces, new Vector3(-0.115f, 0.055f, 0.045f), new Vector3(0.2f, 0.11f, 0.34f), Surface.Shade);
            Box(vertices, triangles, surfaces, new Vector3(0.115f, 0.055f, 0.045f), new Vector3(0.2f, 0.11f, 0.34f), Surface.Shade);

            // Waist, flared mail hem and tapered breastplate are layered octagonal prisms.
            RingPrism(vertices, triangles, surfaces, 0.40f, 0.13f, 0.25f, 0.15f, 0.20f, 0.13f, Surface.Team, 8);
            RingPrism(vertices, triangles, surfaces, 0.575f, 0.04f, 0.205f, 0.14f, 0.205f, 0.14f, Surface.Shade, 8);
            RingPrism(vertices, triangles, surfaces, 0.78f, 0.17f, 0.185f, 0.13f, 0.265f, 0.14f, Surface.Team, 8);
            Box(vertices, triangles, surfaces, new Vector3(0, 0.78f, 0.22f), new Vector3(0.36f, 0.035f, 0.035f), Surface.Steel);
            // Neck and faceted helmet with a projecting brow and dark face slit.
            RingPrism(vertices, triangles, surfaces, 1.02f, 0.075f, 0.09f, 0.08f, 0.09f, 0.08f, Surface.Shade, 8);
            RingPrism(vertices, triangles, surfaces, 1.155f, 0.105f, 0.15f, 0.13f, 0.105f, 0.09f, Surface.Team, 8);
            RingPrism(vertices, triangles, surfaces, 1.255f, 0.035f, 0.105f, 0.09f, 0.025f, 0.025f, Surface.Team, 8);
            Box(vertices, triangles, surfaces, new Vector3(0, 1.14f, 0.14f), new Vector3(0.28f, 0.05f, 0.04f), Surface.Shade);
            Box(vertices, triangles, surfaces, new Vector3(0, 1.105f, 0.16f), new Vector3(0.16f, 0.016f, 0.018f), Surface.Shade);

            int armStart = 0;
            // Shoulder pauldrons, articulated arms and forearm guards.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.33f;
                RingPrism(vertices, triangles, surfaces, 0.88f, 0.10f, 0.08f, 0.085f, 0.11f, 0.10f, Surface.Team, 6, x, 0);
                if (side == 1) armStart = vertices.Count;
                Box(vertices, triangles, surfaces, new Vector3(side * 0.37f, 0.68f, 0.01f), new Vector3(0.14f, 0.25f, 0.15f), Surface.Shade);
                Box(vertices, triangles, surfaces, new Vector3(side * 0.39f, 0.49f, 0.04f), new Vector3(0.14f, 0.22f, 0.17f), Surface.Team);
                Box(vertices, triangles, surfaces, new Vector3(side * 0.40f, 0.37f, 0.08f), new Vector3(0.15f, 0.08f, 0.18f), Surface.Team);
            }

            int armEnd = vertices.Count;
            int weaponStart = int.MaxValue;
            if (guardian)
            {
                // Broad heraldic shield: steel rim, team-colored face, and a bright diamond device.
                Box(vertices, triangles, surfaces, new Vector3(-0.43f, 0.67f, 0.18f), new Vector3(0.48f, 0.63f, 0.12f), Surface.Steel);
                Box(vertices, triangles, surfaces, new Vector3(-0.43f, 0.67f, 0.255f), new Vector3(0.39f, 0.53f, 0.035f), Surface.Team);
                Diamond(vertices, triangles, surfaces, new Vector3(-0.43f, 0.69f, 0.282f), 0.12f, 0.20f, 0.018f, Surface.Steel);
                Box(vertices, triangles, surfaces, new Vector3(0.34f, 0.66f, 0.11f), new Vector3(0.15f, 0.16f, 0.15f), Surface.Shade);
                weaponStart = vertices.Count;
                // A short sword gives guardians a distinct secondary weapon silhouette.
                Rod(vertices, triangles, surfaces, new Vector3(0.42f, 0.48f, 0.16f), new Vector3(0.63f, 1.16f, 0.19f), 0.045f, Surface.Steel);
            }
            else if (archer)
            {
                // Tall recurved bow and three readable fletched arrows in a back quiver.
                Rod(vertices, triangles, surfaces, new Vector3(-0.40f, 0.36f, 0.23f), new Vector3(-0.51f, 0.67f, 0.23f), 0.026f, Surface.Steel);
                Rod(vertices, triangles, surfaces, new Vector3(-0.51f, 0.67f, 0.23f), new Vector3(-0.42f, 0.98f, 0.23f), 0.026f, Surface.Steel);
                Rod(vertices, triangles, surfaces, new Vector3(0.20f, 0.75f, -0.18f), new Vector3(0.28f, 1.21f, -0.22f), 0.065f, Surface.Shade);
                for (int i = 0; i < 3; i++)
                {
                    float x = 0.22f + i * 0.045f;
                    Rod(vertices, triangles, surfaces, new Vector3(x, 0.97f, -0.23f), new Vector3(x + 0.02f, 1.35f, -0.23f), 0.009f, Surface.Steel);
                    Diamond(vertices, triangles, surfaces, new Vector3(x + 0.02f, 1.37f, -0.23f), 0.025f, 0.075f, 0.012f, Surface.Steel);
                }
            }
            else
            {
                weaponStart = vertices.Count;
                // Long narrow pike with a conspicuous silver diamond head.
                Rod(vertices, triangles, surfaces, new Vector3(0.44f, 0.28f, 0.20f), new Vector3(0.59f, 1.86f, 0.21f), 0.018f, Surface.Shade);
                Diamond(vertices, triangles, surfaces, new Vector3(0.59f, 1.98f, 0.21f), 0.075f, 0.24f, 0.045f, Surface.Steel);
                Box(vertices, triangles, surfaces, new Vector3(0.59f, 1.82f, 0.21f), new Vector3(0.065f, 0.055f, 0.07f), Surface.Steel);
            }

            int weaponEnd = vertices.Count;
            int flagClothStart = -1;
            if (flagbearer)
            {
                Rod(vertices, triangles, surfaces, new Vector3(-0.30f, 0.35f, -0.1f), new Vector3(-0.30f, 3.0f, -0.1f), 0.023f, Surface.Steel);
                flagClothStart = vertices.Count;
                Flag(vertices, triangles, surfaces, new Vector3(-0.28f, 2.72f, -0.1f), 1.30f, 0.92f);
            }

            var mesh = new Mesh { name = guardian ? "Faceted guardian with heraldic shield" : archer ? "Faceted archer with recurved bow" : "Faceted pike infantry" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            var colors = new List<Color32>(vertices.Count);
            var windUv = new List<Vector2>(vertices.Count);
            for (int i = 0; i < vertices.Count; i++)
            {
                colors.Add(new Color32(255, 255, 255, flagClothStart >= 0 && i >= flagClothStart ? (byte)10 : (byte)0));
                float joint = !archer && i >= armStart && i < armEnd ? 1f :
                    i >= weaponStart && i < weaponEnd ? (guardian ? 3f : 2f) : 0f;
                windUv.Add(new Vector2(flagClothStart >= 0 && i >= flagClothStart ? 1f : 0f, joint));
            }
            mesh.SetColors(colors);
            mesh.SetUVs(0, windUv);
            mesh.SetUVs(1, surfaces);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void Box(List<Vector3> v, List<int> t, List<Vector2> s, Vector3 center, Vector3 size, Surface surface)
        {
            int start = v.Count; Vector3 h = size * 0.5f;
            for (int z = -1; z <= 1; z += 2) for (int y = -1; y <= 1; y += 2) for (int x = -1; x <= 1; x += 2)
                v.Add(center + Vector3.Scale(h, new Vector3(x, y, z)));
            int[] faces = { 0,2,3,0,3,1, 4,5,7,4,7,6, 0,1,5,0,5,4, 2,6,7,2,7,3, 0,4,6,0,6,2, 1,3,7,1,7,5 };
            for (int i = 0; i < faces.Length; i++) t.Add(start + faces[i]);
            AddSurface(s, 8, surface);
        }

        private static void RingPrism(List<Vector3> v, List<int> t, List<Vector2> s, float centerY, float halfHeight,
            float bottomHalfWidth, float bottomHalfDepth, float topHalfWidth, float topHalfDepth,
            Surface surface, int sides, float x = 0, float z = 0)
        {
            int start = v.Count;
            for (int ring = 0; ring < 2; ring++)
            {
                float halfWidth = ring == 0 ? bottomHalfWidth : topHalfWidth;
                float halfDepth = ring == 0 ? bottomHalfDepth : topHalfDepth;
                float yy = centerY + (ring == 0 ? -halfHeight : halfHeight);
                for (int i = 0; i < sides; i++)
                {
                    float a = (i + 0.5f) * Mathf.PI * 2f / sides;
                    v.Add(new Vector3(x + Mathf.Cos(a) * halfWidth, yy, z + Mathf.Sin(a) * halfDepth));
                }
            }
            for (int i = 0; i < sides; i++)
            {
                int n = (i + 1) % sides;
                t.Add(start + i); t.Add(start + sides + i); t.Add(start + sides + n);
                t.Add(start + i); t.Add(start + sides + n); t.Add(start + n);
            }
            int bottomCenter = v.Count; v.Add(new Vector3(x, centerY - halfHeight, z));
            int topCenter = v.Count; v.Add(new Vector3(x, centerY + halfHeight, z));
            for (int i = 0; i < sides; i++)
            {
                int n = (i + 1) % sides;
                t.Add(bottomCenter); t.Add(start + n); t.Add(start + i);
                t.Add(topCenter); t.Add(start + sides + i); t.Add(start + sides + n);
            }
            AddSurface(s, sides * 2 + 2, surface);
        }

        private static void Rod(List<Vector3> v, List<int> t, List<Vector2> s, Vector3 from, Vector3 to, float radius, Surface surface)
        {
            Vector3 delta = to - from; Quaternion rotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
            Vector3 center = (from + to) * 0.5f; Vector3 half = new Vector3(radius, delta.magnitude * 0.5f, radius);
            int start = v.Count; Vector3 h = half;
            for (int z = -1; z <= 1; z += 2) for (int y = -1; y <= 1; y += 2) for (int x = -1; x <= 1; x += 2)
                v.Add(center + rotation * Vector3.Scale(h, new Vector3(x, y, z)));
            int[] faces = { 0,2,3,0,3,1, 4,5,7,4,7,6, 0,1,5,0,5,4, 2,6,7,2,7,3, 0,4,6,0,6,2, 1,3,7,1,7,5 };
            for (int i = 0; i < faces.Length; i++) t.Add(start + faces[i]);
            AddSurface(s, 8, surface);
        }

        private static void Diamond(List<Vector3> v, List<int> t, List<Vector2> s, Vector3 center, float width, float height, float depth, Surface surface)
        {
            int start = v.Count;
            v.Add(center + Vector3.up * height * 0.5f); v.Add(center + Vector3.right * width * 0.5f);
            v.Add(center - Vector3.up * height * 0.5f); v.Add(center - Vector3.right * width * 0.5f);
            v.Add(center + Vector3.forward * depth); v.Add(center - Vector3.forward * depth);
            int[] faces = { 0,4,1, 0,3,4, 0,5,3, 0,1,5, 2,1,4, 2,4,3, 2,3,5, 2,5,1 };
            for (int i = 0; i < faces.Length; i++) t.Add(start + faces[i]);
            AddSurface(s, 6, surface);
        }

        private static void Flag(List<Vector3> v, List<int> t, List<Vector2> s, Vector3 top, float width, float height)
        {
            int start = v.Count; const int sections = 5;
            for (int i = 0; i <= sections; i++)
            {
                float x = i / (float)sections * width;
                float sag = i == sections ? height * 0.15f : 0f;
                v.Add(top + Vector3.right * x); v.Add(top + Vector3.right * x + Vector3.down * (height - sag));
                if (i == 0) continue;
                int p = start + (i - 1) * 2, c = start + i * 2;
                t.Add(p); t.Add(c); t.Add(c + 1); t.Add(p); t.Add(c + 1); t.Add(p + 1);
            }
            AddSurface(s, (sections + 1) * 2, Surface.Team);
            Diamond(v, t, s, top + new Vector3(width * 0.48f, -height * 0.48f, 0.018f), width * 0.18f, height * 0.34f, 0.012f, Surface.Steel);
        }

        private static void AddSurface(List<Vector2> surfaces, int count, Surface surface)
        {
            float mode = surface == Surface.Team ? 0 : surface == Surface.Shade ? 1 : 2;
            for (int i = 0; i < count; i++) surfaces.Add(new Vector2(0, mode));
        }
    }
}
