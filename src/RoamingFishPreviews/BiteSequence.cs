using System;

namespace RoamingFishPreviews;

// One instance per aligned cast. Only the rod can advance the bite count.
internal sealed class BiteSequence
{
    private enum Phase { Waiting, Committed, Reel, Hooked }
    private Phase _phase;
    private float _recoilStart = float.PositiveInfinity;

    public int Total { get; }
    public int Taps { get; private set; }
    public bool Waiting => _phase == Phase.Waiting;
    public bool Hooked => _phase == Phase.Hooked;
    public bool InReelWindow => _phase == Phase.Reel;

    // The rod rolls 100 on its first strike and forces a hit at its cap (4).
    // Setting the per-rod count leaves the shared hit odds and input window alone.
    public int StrikeCount => Taps + 1 < Total ? 0 : 4;

    public BiteSequence(Random random, int minimum, int maximum)
    {
        minimum = Math.Clamp(minimum, 1, 4);
        Total = random.Next(minimum, Math.Clamp(maximum, minimum, 4) + 1);
    }

    public void ObserveStrike()
    {
        if (!Waiting || StrikeCount != 0)
            return;
        Taps++;
        _recoilStart = float.PositiveInfinity;
    }

    // Several effect rows can fire in one animation. Recoil only once.
    public void Splash(float now)
    {
        if (Waiting && Taps > 0 && float.IsPositiveInfinity(_recoilStart))
            _recoilStart = now;
    }

    public float Contact(float timer, float interval, float now, float cycle)
    {
        if (!Waiting)
            return 1f;
        float duration = Math.Min(Math.Max(interval, 0.001f), Math.Clamp(cycle, 0.45f, 1.5f));
        // Start retreat on the splash. Resuming idle also releases the fish
        // when an animation has no buoy effect (or its effect frame was skipped).
        if (timer > 0f)
            Splash(now);
        float retreat = Taps == 0 ? 0f : 1f - Ease((now - _recoilStart) / (duration * 0.38f));
        float lunge = Ease(1f - (interval - timer) / (duration * 0.40f));
        return Math.Max(retreat, lunge);
    }

    private static float Ease(float value)
    {
        float t = Math.Clamp(value, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public void Commit() => _phase = Phase.Committed;

    public bool OpenWindow()
    {
        if (_phase != Phase.Committed)
            return false;
        _phase = Phase.Reel;
        return true;
    }

    public void StartBattle() => _phase = Phase.Hooked;

    // UpdateAction zeros the window timer on both timeout and accepted input.
    // Accepted input calls StartBattle before that same update returns.
    public bool Missed(float timer, float deltaTime) =>
        InReelWindow && timer == 0f && deltaTime > 0f;
}
