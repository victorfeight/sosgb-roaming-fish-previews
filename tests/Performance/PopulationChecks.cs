using System.Diagnostics;
using RoamingFishPreviews;

internal static class PopulationChecks
{
    internal static void Run()
    {
        static void Check(bool ok, string name)
        {
            if (!ok) throw new InvalidOperationException(name);
        }

        var random = new Random(120);
        int checkedCells = 0;
        foreach (int width in new[] { 1, 7, 32, 55, 129, 256 })
        foreach (float size in new[] { 0.5f, 0.7f, 1.0f, 2.0f })
        {
            PoolGrid grid = new(width, size, 56.5f, 38f);
            uint[] mask = new uint[256];
            for (int i = 0; i < mask.Length; i++)
                mask[i] = (uint)random.NextInt64(1L << 32);
            mask[0] = 0x80000001;
            mask[1] = 0;
            mask[2] = uint.MaxValue;
            mask[^1] = 0x80000000;
            var cells = grid.Cells(mask);
            for (int i = 0; i < mask.Length * 32; ++i)
            {
                if ((mask[i / 32] & (1u << (i % 32))) == 0) continue;
                int x = i % width, y = i / width;
                Check(cells.Remove((x, y)), "Missing grid cell");
                var (wx, wz) = grid.Center(x, y);
                Check(wx == -(x * size + size / 2f - 56.5f) && wz == y * size + size / 2f - 38f,
                    "Cell center differs from FieldData");
                checkedCells++;
            }
            Check(cells.Count == 0 && grid.Cells(Array.Empty<uint>()).Count == 0, "Phantom water");
        }
        Check(SwimMath.DeltaHeading(359, 1) == 2 && SwimMath.DeltaHeading(1, 359) == -2 &&
            SwimMath.DeltaHeading(180, 0) == 180, "Wrap heading");
        foreach (int hz in new[] { 6, 12, 15, 24, 30 })
        {
            float period = 1f / hz;
            Check(SwimMath.NextUpdate(1, 1.001f, period, .8f) == 1 + period, "Steady cadence");
            var deadlines = new HashSet<float>();
            for (int i = 0; i < 6; ++i)
            {
                float due = SwimMath.NextUpdate(1, 1.5f, period, i / 6f);
                Check(due > 1.5f && due <= 1.5f + period, "Burst after a hitch");
                deadlines.Add(due);
            }
            Check(deadlines.Count == 6, "Lost stagger");
        }
        CompareGridSetup();
        Console.WriteLine($"PASS {checkedCells} grid cells, empty masks, angle wrap and five update rates");
    }

    // Compare managed work alone, excluding the old Unity calls. The old
    // path materialized BitIndices and then mapped each index to a grid cell.
    private static void CompareGridSetup()
    {
        var grid = new PoolGrid(256, 1, 128, 128);
        var bits = new uint[2048];
        for (int i = 0; i < bits.Length; i += 3) bits[i] = 0x80008081u;
        HashSet<(int, int)> Reference()
        {
            var indices = new List<int>();
            for (int i = 0; i < bits.Length; i++)
            {
                uint word = bits[i];
                for (int bit = 0; word != 0; bit++, word >>= 1)
                    if ((word & 1) != 0) indices.Add(i * 32 + bit);
            }
            var cells = new HashSet<(int, int)>();
            foreach (int index in indices)
                cells.Add((index % grid.Width, index / grid.Width));
            return cells;
        }
        if (!Reference().SetEquals(grid.Cells(bits))) throw new InvalidOperationException("Cell mismatch");
        (double ms, long bytes) Measure(bool bulk)
        {
            long start = Stopwatch.GetTimestamp(), before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
                GC.KeepAlive(bulk ? grid.Cells(bits) : Reference());
            return ((Stopwatch.GetTimestamp() - start) * 1000d / Stopwatch.Frequency,
                (GC.GetAllocatedBytesForCurrentThread() - before) / 100);
        }
        Measure(false);
        Measure(true);
        var timings = Enumerable.Range(0, 7).Select(i => (Old: Measure(false), New: Measure(true))).ToArray();
        var old = timings.OrderBy(x => x.Old.ms).ElementAt(3).Old;
        var current = timings.OrderBy(x => x.New.ms).ElementAt(3).New;
        if (current.bytes >= old.bytes) throw new InvalidOperationException("Extra grid allocation");
        Console.WriteLine($"Managed grid simulation ({Reference().Count} cells, 100 runs, median of 7). " +
            $"List {old.ms:F2} ms / {old.bytes} bytes per grid, bulk {current.ms:F2} ms / {current.bytes} bytes per grid.");
    }
}
