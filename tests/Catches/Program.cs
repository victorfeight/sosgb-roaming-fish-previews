using RoamingFishPreviews;

int count = 0;
void Check(bool test, string label)
{
    if (!test) throw new Exception(label);
    count++;
}
const uint goldfish = 114011;
var policy = new RevealPolicy();
Check(Enumerable.Range(110000, 6000).Count(i => RevealPolicy.IsFish((uint)i)) == 45, "fish count");
Check(policy.Classify(114503, 12, 14) == CatchKind.Ignore, "exclude bones");
Check(policy.Classify(goldfish, 0, 14) == CatchKind.Ignore, "invalid size");
Check(policy.Classify(goldfish, 15, null) == CatchKind.First, "first");
Check(policy.Classify(goldfish, 15, 19) == CatchKind.Repeat, "no initial minimum");
policy.Record(goldfish, 15);
Check(policy.Classify(goldfish, 13, 19) == CatchKind.Smallest, "session low");
Check(policy.Classify(114001, 13, 19) == CatchKind.Repeat, "different species");
Check(policy.Classify(goldfish, 20, 19) == CatchKind.Largest, "personal best");
Check(policy.Classify(goldfish, 19, 19) == CatchKind.Repeat, "high tie");
Check(policy.Classify(goldfish, 15, 19) == CatchKind.Repeat, "low tie");
policy.Record(goldfish, 13);
policy.Record(goldfish, 17);
Check(policy.Classify(goldfish, 14, 19) == CatchKind.Repeat, "retain low");
policy.Reset();
Check(policy.Classify(goldfish, 12, 19) == CatchKind.Repeat, "save reload");
Check(RevealPolicy.Caption("Goldfish", 13, CatchKind.Smallest) ==
    "You caught a Goldfish! (13 cm)\nSmallest this session!", "minimum caption");
Check(RevealPolicy.Caption("Eel", 55, CatchKind.Repeat) ==
    "You caught an Eel! (55 cm)", "ordinary caption");

foreach (var (cm, rarity, expected) in new[]
{
    (12, 0, 0.8f), (15, 0, 1f), (23, 0, 1.25f), (15, 1, 1.15f),
    (15, 2, 1.35f), (23, 2, 1.55f), (19, 0, 1.125f)
})
    Check(Math.Abs(RevealPolicy.FlightScale(cm, 12, 15, 23, rarity) - expected) < 0.00001f, "flight scale");
Check(RevealPolicy.FlightScale(15, 15, 15, 15, 0) == 1f, "fixed size");
Check(RevealPolicy.FlightScale(15, 20, 15, 10, 0) == 1f, "invalid range");

IntPtr manager = new(1), save = new(2);
foreach (var mode in Enum.GetValues<RevealMode>())
foreach (var kind in Enum.GetValues<CatchKind>())
{
    var scope = new CatchScope(goldfish, 15, manager, save);
    bool expected = kind == CatchKind.Smallest && mode != RevealMode.Vanilla ||
        kind == CatchKind.Repeat && mode == RevealMode.EveryCatch;
    scope.Observe(goldfish, kind, mode);
    Check(scope.TakeDecision(save, goldfish, true) == expected, $"decision {mode} {kind}");
    Check(!scope.TakeDecision(save, goldfish, true), "at most one decision");
    Check(!scope.MatchesMessage(goldfish, 15), "no premature caption");
    scope.BeforeWrite();
    scope.Observe(goldfish, kind, mode);
    Check(!scope.TakeDecision(save, goldfish, true), "writer unchanged");
    Check(scope.Commit(manager, goldfish, 15), "writer confirmed");
    Check(!scope.Commit(manager, goldfish, 15), "duplicate ignored");
    Check(scope.MatchesMessage(goldfish, 15) == expected, "caption");
    Check(!scope.MatchesMessage(goldfish, 14), "wrong size");
}
foreach (var mismatch in new[] { "id", "save", "missing", "write", "duplicate" })
{
    var scope = new CatchScope(goldfish, 15, manager, save);
    scope.Observe(goldfish, CatchKind.Repeat, RevealMode.EveryCatch);
    if (mismatch == "write") scope.BeforeWrite();
    if (mismatch == "duplicate") scope.Observe(goldfish, CatchKind.Repeat, RevealMode.EveryCatch);
    Check(!scope.TakeDecision(mismatch == "save" ? manager : save,
        mismatch == "id" ? 114001u : goldfish, mismatch != "missing"), mismatch);
    Check(!scope.TakeDecision(save, goldfish, true), "no fallthrough");
}
Console.WriteLine($"PASS {count} offline reveal checks");
