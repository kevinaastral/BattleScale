using Unity.Collections;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    // The cursor borrows the current frame. Consume it before advancing the simulation.
    public struct RadiusQuery
    {
        private readonly NativeArray<float2>.ReadOnly positions;
        private readonly NativeArray<int>.ReadOnly starts;
        private readonly NativeArray<int>.ReadOnly rows;
        private readonly int2 first;
        private readonly int2 last;
        private readonly int width;
        private readonly double2 center;
        private readonly double radiusSquared;
        private int2 cell;
        private int nextRow;
        private int rowEnd;

        public int Current { get; private set; }
        public int CandidatesExamined { get; private set; }

        internal RadiusQuery(NativeArray<float2>.ReadOnly positions, NativeArray<int>.ReadOnly starts,
            NativeArray<int>.ReadOnly rows, int2 first, int2 last, int width, double2 center, double radius)
        {
            this.positions = positions;
            this.starts = starts;
            this.rows = rows;
            this.first = first;
            this.last = last;
            this.width = width;
            this.center = center;
            radiusSquared = radius * radius;
            cell = first;
            nextRow = 0;
            rowEnd = 0;
            Current = -1;
            CandidatesExamined = 0;
        }

        public bool MoveNext()
        {
            while (width > 0)
            {
                while (nextRow < rowEnd)
                {
                    int row = rows[nextRow++];
                    CandidatesExamined++;
                    double2 delta = (double2)positions[row] - center;
                    if (math.lengthsq(delta) <= radiusSquared)
                    {
                        Current = row;
                        return true;
                    }
                }

                if (cell.y > last.y)
                    break;

                int index = cell.y * width + cell.x;
                nextRow = starts[index];
                rowEnd = starts[index + 1];
                if (cell.x == last.x)
                    cell = new int2(first.x, cell.y + 1);
                else
                    cell.x++;
            }

            Current = -1;
            return false;
        }
    }
}
