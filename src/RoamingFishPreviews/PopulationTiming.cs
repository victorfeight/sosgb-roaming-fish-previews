using System;
using System.Diagnostics;

namespace RoamingFishPreviews;

public sealed partial class Plugin
{
    // The maxima can come from different frames. In particular, a native
    // prefab callback may arrive after its requesting tick has returned.
    private enum Stage { Conditions, Motion, Topology, Scan, Visual, Callback, Cast }
    private static readonly long[] Peak = new long[(int)Stage.Cast + 1];
    private static int _slowTicks;

    private readonly struct Timer : IDisposable
    {
        private readonly Stage _stage;
        private readonly long _start;

        public Timer(Stage stage)
        {
            _stage = stage;
            _start = _performanceLog.Value ? Stopwatch.GetTimestamp() : 0;
        }

        public void Dispose()
        {
            if (_start == 0) return;
            long elapsed = Stopwatch.GetTimestamp() - _start;
            ref long max = ref Peak[(int)_stage];
            max = Math.Max(max, elapsed);
        }
    }

    private static string StageSummary(double ms) =>
        $"over16ms={_slowTicks} peakMs[conditions={Peak[(int)Stage.Conditions] * ms:F2} motion={Peak[(int)Stage.Motion] * ms:F2} " +
        $"topology={Peak[(int)Stage.Topology] * ms:F2} scan={Peak[(int)Stage.Scan] * ms:F2} visual={Peak[(int)Stage.Visual] * ms:F2} " +
        $"callback={Peak[(int)Stage.Callback] * ms:F2} cast={Peak[(int)Stage.Cast] * ms:F2}]";
}
