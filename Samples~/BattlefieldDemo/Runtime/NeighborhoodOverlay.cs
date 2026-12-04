using BattleScale.Simulation;
using Unity.Mathematics;
using UnityEngine;

namespace BattleScale.UnityHost
{
    internal sealed class NeighborhoodOverlay
    {
        private const float Radius = 5f;
        private const int CircleSegments = 48;
        private const float Height = 1.03f;
        private readonly Matrix4x4[] matrices = new Matrix4x4[128];
        private int count;

        public int Neighbors { get; private set; }
        public int Candidates { get; private set; }

        public void Draw(BattleFrame frame, Mesh mesh, Material material)
        {
            Neighbors = Candidates = 0;
            int selected = frame.InspectedUnitRow;
            if (selected < 0)
                return;

            var draw = new RenderParams(material);
            float2 center = frame.Positions[selected];
            var query = frame.QueryRadius(center, Radius);
            while (query.MoveNext())
            {
                bool isSelected = query.Current == selected;
                if (!isSelected)
                    Neighbors++;

                float size = isSelected ? 0.6f : 0.32f;
                Add(mesh, draw, frame.Positions[query.Current], Quaternion.identity, new Vector3(size, 0.07f, size));
            }
            Candidates = query.CandidatesExamined;

            float angleStep = 2 * Mathf.PI / CircleSegments;
            float segmentLength = 2 * Radius * Mathf.Tan(angleStep / 2);
            for (int segment = 0; segment < CircleSegments; segment++)
            {
                float angle = segment * angleStep;
                float2 position = center + Radius * new float2(Mathf.Cos(angle), Mathf.Sin(angle));
                Add(mesh, draw, position, Quaternion.Euler(0, -angle * Mathf.Rad2Deg, 0),
                    new Vector3(0.075f, 0.05f, segmentLength));
            }
            Flush(mesh, draw);
        }

        private void Add(Mesh mesh, RenderParams draw, float2 position, Quaternion rotation, Vector3 scale)
        {
            matrices[count++] = Matrix4x4.TRS(new Vector3(position.x, Height, position.y), rotation, scale);
            if (count == matrices.Length)
                Flush(mesh, draw);
        }

        private void Flush(Mesh mesh, RenderParams draw)
        {
            if (count == 0)
                return;

            Graphics.RenderMeshInstanced(draw, mesh, 0, matrices, count);
            count = 0;
        }
    }
}
