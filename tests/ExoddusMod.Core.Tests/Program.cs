using ExoddusMod.Core;

var failures = 0;
void Check(bool condition, [System.Runtime.CompilerServices.CallerArgumentExpression("condition")] string what = "")
{
    if (condition) return;
    failures++;
    Console.WriteLine($"FAIL: {what}");
}

// CallGate_PassesFirstNThenThrottles
{
    var g = new CallGate(2, 1.0);
    Check(g.ShouldLog("a", 0.0, out var s) && s == 0);
    Check(g.ShouldLog("a", 0.1, out s) && s == 0);
    Check(!g.ShouldLog("a", 0.2, out _));
    Check(!g.ShouldLog("a", 0.9, out _));
    Check(g.ShouldLog("a", 1.2, out s) && s == 2);
    Check(g.ShouldLog("b", 1.2, out s) && s == 0);
}

// ProbeList_ParsesAndWarns
{
    var warns = new List<string>();
    var r = ProbeList.Parse(new[] { "# c", "", " Greeter.ReceiveDamage ",
        "PossessionJumpingBall.TargetComparer.Compare", "rossz", "A.", ".B",
        "Greeter.ReceiveDamage" }, warns.Add);
    Check(r.SequenceEqual(new[] {
        new ProbeTarget("Greeter", "ReceiveDamage"),
        new ProbeTarget("PossessionJumpingBall.TargetComparer", "Compare") }));
    Check(warns.Count == 3);
}

// TypeNames_CoverNestedTypes (reflection writes nested types as Outer+Inner)
{
    Check(ProbeList.TypeNameCandidates("Abe").SequenceEqual(new[] { "Abe" }));
    Check(ProbeList.TypeNameCandidates("A.B.C").SequenceEqual(new[] { "A.B.C", "A.B+C", "A+B+C" }));
}

Console.WriteLine(failures == 0 ? "OK" : $"{failures} check(s) failed");
return failures == 0 ? 0 : 1;
