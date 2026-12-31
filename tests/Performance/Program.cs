using RoamingFishPreviews;
using System.Diagnostics;

PopulationChecks.Run();

static void Check(bool ok, string reason)
{
    if (!ok) throw new InvalidOperationException(reason);
}

foreach (var (cells, oldCount, newCount) in new[]
    { (1,4,2), (67,7,2), (110,9,3), (164,10,3), (172,11,4), (800,12,4) })
{
    Check(SchoolPolicy.Capacity(cells, 4, 12) == oldCount, "Old capacity curve");
    Check(SchoolPolicy.Capacity(cells, 2, 4) == newCount, "Reduced capacity curve");
}
Check(SchoolPolicy.Capacity(-1, -4, 0) == 1, "Clamp minimum");
Check(SchoolPolicy.Capacity(100000, 8, 3) == 8, "Inverted bounds");
Check(SchoolPolicy.Recovery(10, 120) == 130 && SchoolPolicy.Recovery(10, 0) == 25 &&
    SchoolPolicy.Recovery(10, 900) == 610, "Recovery interval");

float first = SchoolPolicy.Schedule(float.MaxValue, 5, 120);
Check(first == 125 && SchoolPolicy.Schedule(first, 29, 120) == 125 &&
    SchoolPolicy.Schedule(first, 127, 120) == 125, "Staggered recovery with multiple catches");

// Compare the precomputed coefficients with the original equations, including
// the tangent used to rotate both positions and normals. No Unity runtime needed.
static (float center, float sin, float cos) Reference(float q, float phase, float turn)
{
    float a = phase + q * 2.65f, b = phase * 1.72f + q * 4.35f + 0.7f;
    float e = MathF.Pow(q, 1.55f), e2 = MathF.Pow(q, 2.60f);
    float center = 0.065f * (e * MathF.Sin(a) + 0.13f * e2 * MathF.Sin(b) +
        0.55f * turn * MathF.Pow(q, 1.35f));
    float slope = 1.55f * MathF.Pow(q, 0.55f) * MathF.Sin(a) + 2.65f * e * MathF.Cos(a)
        + 0.13f * (2.60f * MathF.Pow(q, 1.60f) * MathF.Sin(b) + 4.35f * e2 * MathF.Cos(b))
        + 0.7425f * turn * MathF.Pow(q, 0.35f);
    float angle = MathF.Atan(-0.065f * slope);
    return (center, MathF.Sin(angle), MathF.Cos(angle));
}

var positions = new List<float>();
if (args.Length > 0)
{
    foreach (string path in Directory.GetFiles(args[0], "*.rfmesh"))
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        Check(reader.ReadUInt32() == 0x314D4652, "Invalid RFM1");
        int count = reader.ReadInt32();
        reader.ReadInt32();
        float[] y = new float[count];
        for (int i = 0; i < count; ++i)
        {
            reader.ReadSingle();
            y[i] = reader.ReadSingle();
            reader.BaseStream.Position += 24;
        }
        float min = y.Min(), max = y.Max();
        foreach (float value in y)
            positions.Add(1f - (value - min) / (max - min));
        Console.WriteLine($"{Path.GetFileName(path)} {count} vertices");
    }
}
else
    for (int i = 0; i <= 1024; i++) positions.Add(i / 1024f);

Check(positions.Count > 0, "No vertices to check");
var q = positions.ToArray();
var waves = q.Select(x => new SwimWave(x)).ToArray();
float worst = 0;
for (int sample = 0; sample < 100; sample++)
{
    float phase = sample * 0.39f, turn = sample / 49.5f - 1f;
    var phaseVector = SwimWave.Phase(phase);
    for (int i = 0; i < q.Length; i++)
    {
        var expected = Reference(q[i], phase, turn);
        waves[i].Evaluate(phaseVector, turn, 0.065f, 0.065f, out var c, out var s, out var co);
        worst = Math.Max(worst, Math.Max(Math.Abs(expected.center - c),
            Math.Max(Math.Abs(expected.sin - s), Math.Abs(expected.cos - co))));
    }
}
Check(worst < 0.00001f, $"Wave error {worst}");
Console.WriteLine($"PASS policy and {100 * q.Length} wave comparisons, largest absolute error {worst:E3}");

(double ms, long bytes, float sum) Run(bool cached)
{
    float sum = 0;
    long start = Stopwatch.GetTimestamp(), bytes = GC.GetAllocatedBytesForCurrentThread();
    for (int sample = 0; sample < 400; sample++)
    {
        float phase = sample * 0.09f;
        var vector = SwimWave.Phase(phase);
        for (int i = 0; i < q.Length; i++)
        {
            float c, s, co;
            if (cached) waves[i].Evaluate(vector, 0.4f, 0.065f, 0.065f, out c, out s, out co);
            else (c, s, co) = Reference(q[i], phase, 0.4f);
            sum += c + s + co;
        }
    }
    return ((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency,
        GC.GetAllocatedBytesForCurrentThread() - bytes, sum);
}
Run(false);
Run(true);
var baseline = new List<double>();
var optimized = new List<double>();
for (int repeat = 0; repeat < 7; repeat++)
{
    var old = Run(false);
    var current = Run(true);
    Check(current.bytes == 0 && Math.Abs(current.sum - old.sum) < 5f, "Allocation or checksum discrepancy");
    baseline.Add(old.ms);
    optimized.Add(current.ms);
}
baseline.Sort();
optimized.Sort();
Console.WriteLine($"Wave math only, median of 7 for {400*q.Length} evaluations. " +
    $"Reference {baseline[3]:F2} ms, cached {optimized[3]:F2} ms, zero managed bytes in cached loop.");
