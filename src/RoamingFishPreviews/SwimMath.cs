using System;
using System.Numerics;

namespace RoamingFishPreviews;

// Values that depend only on a vertex's distance from the head. Expand the
// two sine waves as sin(phase + offset) so only the fish phase changes per tick.
internal readonly struct SwimWave
{
    private readonly Vector4 _offset, _slope;
    private readonly float _turnOffset, _turnSlope;

    internal SwimWave(float q)
    {
        var (s, c) = MathF.SinCos(q * 2.65f);
        var (s2, c2) = MathF.SinCos(q * 4.35f + 0.7f);
        float a = MathF.Pow(q, 1.55f), b = 0.13f * MathF.Pow(q, 2.60f);
        float da = 1.55f * MathF.Pow(q, 0.55f), db = 0.338f * MathF.Pow(q, 1.60f);
        _offset = new(a * c, a * s, b * c2, b * s2);
        _slope = new(da * c - 2.65f * a * s, da * s + 2.65f * a * c,
                     db * c2 - 4.35f * b * s2, db * s2 + 4.35f * b * c2);
        _turnOffset = 0.55f * MathF.Pow(q, 1.35f);
        _turnSlope = 0.7425f * MathF.Pow(q, 0.35f);
    }

    internal static Vector4 Phase(float angle)
    {
        var (s, c) = MathF.SinCos(angle);
        var (s2, c2) = MathF.SinCos(angle * 1.72f);
        return new(s, c, s2, c2);
    }

    internal void Evaluate(Vector4 phase, float turn, float amplitude, float scale,
        out float center, out float sine, out float cosine)
    {
        center = amplitude * (Vector4.Dot(_offset, phase) + turn * _turnOffset);
        float tangent = -scale * (Vector4.Dot(_slope, phase) + turn * _turnSlope);
        // sin(atan(t)) and cos(atan(t)), without three transcendental calls.
        cosine = 1f / MathF.Sqrt(1f + tangent * tangent);
        sine = tangent * cosine;
    }
}

internal static class SchoolPolicy
{
    internal static int Capacity(int cells, int minimum, int maximum)
    {
        minimum = Math.Clamp(minimum, 1, 12);
        maximum = Math.Clamp(maximum, minimum, 24);
        // Keep the original area curve for large presets. Scale it down for
        // small presets so medium ponds don't all saturate the new cap.
        float size = 2f + 0.65f * MathF.Sqrt(Math.Max(1, cells));
        return Math.Clamp((int)MathF.Round(size * Math.Min(maximum, 12) / 12f), minimum, maximum);
    }

    // Catches during an existing countdown must not push back the next fish.
    internal static float Schedule(float pending, float now, float seconds) =>
        pending == float.MaxValue ? Recovery(now, seconds) : pending;

    internal static float Recovery(float now, float seconds) => now + Math.Clamp(seconds, 15f, 600f);
}

internal static class SwimMath
{
    // After a hitch, stagger overdue work again instead of letting every
    // unloaded or late fish update on consecutive frames forever in sync.
    internal static float NextUpdate(float due, float now, float period, float offset)
    {
        float next = due + period;
        return next > now ? next : now + (0.5f + offset * 0.5f) * period;
    }

    internal static float DeltaHeading(float from, float to)
    {
        float delta = (to - from) % 360f;
        if (delta > 180f) return delta - 360f;
        if (delta <= -180f) return delta + 360f;
        return delta;
    }
}
