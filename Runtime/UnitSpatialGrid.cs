using System;
using System.Diagnostics;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    internal sealed class UnitSpatialGrid : IDisposable
    {
        private readonly float2 origin;
        private readonly int2 size;
        private readonly float cellWidth;
        private NativeArray<int> starts;
        private NativeArray<int> writeHeads;
        private NativeArray<int> rows;
        private NativeArray<float2>.ReadOnly positions;
        private long nativePayloadBytes;

        public double BuildMilliseconds { get; private set; }
        public long NativePayloadBytes => nativePayloadBytes;

        public UnitSpatialGrid(float2 origin, int2 size, float cellWidth, int capacity)
        {
            if (!math.all(math.isfinite(origin)) || math.any(size <= 0) ||
                !math.isfinite(cellWidth) || cellWidth <= 0 || capacity <= 0)
                throw new ArgumentException("The grid requires finite bounds and a positive cell size and capacity.");

            this.origin = origin;
            this.size = size;
            this.cellWidth = cellWidth;
            int cells = checked(size.x * size.y);
            try
            {
                starts = new NativeArray<int>(checked(cells + 1), Allocator.Persistent);
                writeHeads = new NativeArray<int>(cells, Allocator.Persistent);
                rows = new NativeArray<int>(capacity, Allocator.Persistent);
                nativePayloadBytes =
                    (long)starts.Length * UnsafeUtility.SizeOf<int>() +
                    (long)writeHeads.Length * UnsafeUtility.SizeOf<int>() +
                    (long)rows.Length * UnsafeUtility.SizeOf<int>();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Rebuild(NativeArray<float2>.ReadOnly snapshot)
        {
            if (snapshot.Length > rows.Length)
                throw new ArgumentException("The snapshot exceeds grid capacity.", nameof(snapshot));

            long startTime = Stopwatch.GetTimestamp();
            positions = snapshot;
            for (int i = 0; i < writeHeads.Length; i++)
                writeHeads[i] = 0;

            for (int row = 0; row < positions.Length; row++)
            {
                if (math.all(math.isfinite(positions[row])))
                    writeHeads[CellIndex(positions[row])]++;
            }

            int offset = 0;
            for (int cell = 0; cell < writeHeads.Length; cell++)
            {
                starts[cell] = offset;
                offset += writeHeads[cell];
                writeHeads[cell] = starts[cell];
            }
            starts[writeHeads.Length] = offset;

            for (int row = 0; row < positions.Length; row++)
            {
                if (!math.all(math.isfinite(positions[row])))
                    continue;

                int cell = CellIndex(positions[row]);
                int index = writeHeads[cell];
                rows[index] = row;
                writeHeads[cell] = index + 1;
            }

            BuildMilliseconds = (Stopwatch.GetTimestamp() - startTime) * (1000d / Stopwatch.Frequency);
        }

        public RadiusQuery QueryRadius(float2 center, float radius)
        {
            if (!math.all(math.isfinite(center)) || !math.isfinite(radius) || radius < 0)
                return default;

            double2 queryCenter = center;
            return new RadiusQuery(positions, starts.AsReadOnly(), rows.AsReadOnly(),
                CellOf(queryCenter - radius), CellOf(queryCenter + radius), size.x, queryCenter, radius);
        }

        internal ReadOnlyView AsReadOnlyView() =>
            new ReadOnlyView(origin, size, cellWidth, positions, starts.AsReadOnly(), rows.AsReadOnly());

        internal readonly struct ReadOnlyView
        {
            private readonly float2 origin;
            private readonly int2 size;
            private readonly float cellWidth;
            private readonly NativeArray<float2>.ReadOnly positions;
            private readonly NativeArray<int>.ReadOnly starts;
            private readonly NativeArray<int>.ReadOnly rows;

            internal ReadOnlyView(float2 origin, int2 size, float cellWidth,
                NativeArray<float2>.ReadOnly positions, NativeArray<int>.ReadOnly starts,
                NativeArray<int>.ReadOnly rows)
            {
                this.origin = origin;
                this.size = size;
                this.cellWidth = cellWidth;
                this.positions = positions;
                this.starts = starts;
                this.rows = rows;
            }

            internal RadiusQuery QueryRadius(float2 center, float radius)
            {
                if (!math.all(math.isfinite(center)) || !math.isfinite(radius) || radius < 0)
                    return default;
                double2 queryCenter = center;
                return new RadiusQuery(positions, starts, rows,
                    CellOf(queryCenter - radius), CellOf(queryCenter + radius), size.x, queryCenter, radius);
            }

            private int2 CellOf(double2 point)
            {
                double2 cell = math.floor((point - (double2)origin) / cellWidth);
                return (int2)math.clamp(cell, new double2(0), new double2(size.x - 1, size.y - 1));
            }
        }

        private int CellIndex(float2 point)
        {
            int2 cell = CellOf(point);
            return cell.y * size.x + cell.x;
        }

        // Edge cells also hold finite positions beyond the configured map.
        private int2 CellOf(double2 point)
        {
            double2 cell = math.floor((point - (double2)origin) / cellWidth);
            return (int2)math.clamp(cell, new double2(0), new double2(size.x - 1, size.y - 1));
        }

        public void Dispose()
        {
            if (rows.IsCreated) rows.Dispose();
            if (writeHeads.IsCreated) writeHeads.Dispose();
            if (starts.IsCreated) starts.Dispose();
            positions = default;
            nativePayloadBytes = 0;
        }
    }
}
