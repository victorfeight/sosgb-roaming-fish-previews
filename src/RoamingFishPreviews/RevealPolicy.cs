using System;
using System.Collections.Generic;

namespace RoamingFishPreviews;

public enum RevealMode { Vanilla, Records, EveryCatch }
internal enum CatchKind { Ignore, First, Largest, Smallest, Repeat }

internal sealed class RevealPolicy
{
    private readonly Dictionary<uint, int> minima = new();

    internal static bool IsFish(uint id) => id is >= 114000 and <= 114040 or >= 114100 and <= 114103;

    internal CatchKind Classify(uint id, int size, float? pastMax)
    {
        if (!IsFish(id) || size <= 0) return CatchKind.Ignore;
        if (pastMax == null) return CatchKind.First;
        if (!float.IsFinite(pastMax.Value) || pastMax.Value <= 0) return CatchKind.Ignore;
        if (size > pastMax.Value) return CatchKind.Largest;
        return minima.TryGetValue(id, out int min) && size < min ? CatchKind.Smallest : CatchKind.Repeat;
    }

    internal void Record(uint id, int size)
    {
        if (IsFish(id) && size > 0 && (!minima.TryGetValue(id, out int old) || size < old))
            minima[id] = size;
    }

    internal static string Caption(string name, int size, CatchKind kind)
    {
        string article = "AEIOUaeiou".Contains(name[0]) ? "an" : "a";
        string caption = $"You caught {article} {name}! ({size} cm)";
        return kind == CatchKind.Smallest ? caption + "\nSmallest this session!" : caption;
    }

    // Readable Fish Shadows balanced preset. Interpolate independently on
    // each side of average size so the species' average stays at 1x.
    internal static float FlightScale(float size, float min, float average, float max, int rarity)
    {
        if (min > average || average > max || size <= 0f) return 1f;
        float length = size <= average
            ? 1f - 0.20f * Math.Clamp((average - size) / Math.Max(0.001f, average - min), 0f, 1f)
            : 1f + 0.25f * Math.Clamp((size - average) / Math.Max(0.001f, max - average), 0f, 1f);
        float factor = rarity switch { 1 => 1.15f, 2 => 1.35f, _ => 1f };
        return Math.Clamp(length * factor, 0.75f, 1.55f);
    }

    internal void Reset() => minima.Clear();
}

// A single presentation decision within one synchronous FishingWinResult.
// No override is available once the history writer starts.
internal sealed class CatchScope
{
    internal readonly uint Id;
    internal readonly int Size;
    internal readonly IntPtr Manager, Save;
    internal CatchKind Kind { get; private set; }
    internal bool Writing { get; private set; }
    internal bool Committed { get; private set; }
    internal bool ExtraReveal { get; private set; }
    private bool armed, observed;

    internal CatchScope(uint id, int size, IntPtr manager, IntPtr save) =>
        (Id, Size, Manager, Save) = (id, size, manager, save);

    internal void Observe(uint id, CatchKind kind, RevealMode mode)
    {
        if (Writing || observed || id != Id)
        {
            armed = false;
            return;
        }
        observed = true;
        Kind = kind;
        armed = kind == CatchKind.Smallest && mode is RevealMode.Records or RevealMode.EveryCatch
            || kind == CatchKind.Repeat && mode == RevealMode.EveryCatch;
    }

    internal bool TakeDecision(IntPtr save, uint id, bool exists)
    {
        bool show = armed && !Writing && exists && Save == save && Id == id;
        armed = false;
        if (show) ExtraReveal = true;
        return show;
    }

    internal void BeforeWrite()
    {
        armed = false;
        Writing = true;
    }

    internal bool Commit(IntPtr manager, uint id, float size)
    {
        if (!Writing || Committed || manager != Manager || id != Id || size != Size) return false;
        Committed = true;
        return true;
    }

    internal bool MatchesMessage(uint id, int size) =>
        ExtraReveal && Committed && Id == id && Size == size;
}
