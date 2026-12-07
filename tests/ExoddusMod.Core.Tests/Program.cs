using ExoddusMod.Core;

var failures = 0;
void Check(bool condition, [System.Runtime.CompilerServices.CallerArgumentExpression("condition")] string what = "")
{
    if (condition) return;
    failures++;
    Console.WriteLine($"FAIL: {what}");
}

// Brew: one bottle, one possession, one detonation; interruption does not explode.
{
    var gas = new BrewFartCycle();
    Check(!gas.Drink(true, 0));
    Check(!gas.Drink(false, 1));
    Check(gas.Drink(true, 1));
    Check(!gas.Drink(true, 99));
    gas.Advance(1f);
    Check(!gas.FinishDrink());
    Check(!gas.Possess());
    gas.Advance(BrewFartCycle.DrinkSeconds);
    Check(gas.FinishDrink());
    Check(!gas.FinishDrink());
    Check(gas.ReleaseCloud());
    Check(!gas.ReleaseCloud());
    Check(gas.Possess());
    Check(!gas.Possess());
    Check(gas.Detonate());
    Check(!gas.Detonate());
    Check(!gas.Busy);
    Check(gas.Drink(true, 1));
    gas.Advance(BrewFartCycle.DrinkSeconds); gas.FinishDrink(); gas.ReleaseCloud();
    gas.Advance(BrewFartCycle.WaitingSeconds);
    Check(gas.Expired && !gas.Possess());
    gas.Reset();
    Check(!gas.Detonate());
    gas.Drink(true, 1); gas.Advance(BrewFartCycle.DrinkSeconds); gas.FinishDrink(); gas.ReleaseCloud(); gas.Possess();
    gas.Advance(-10f);
    Check(gas.Elapsed == 0f);
    gas.Advance(BrewFartCycle.ControlSeconds);
    Check(gas.Expired);
    gas.Reset();
    Check(!gas.Detonate());
}

// The new control is advertised only when the feature is installed, using its configured key.
{
    var status = new ModStatus(1f, false, true, true, true);
    Check(HelpText.Lines(true, true, true, true, status, gas: true, drinkKey: "F11")
        .Any(line => line.Key == "F11" && line.Text.Contains("Brew")));
    Check(!HelpText.Lines(true, true, true, true, status).Any(line => line.Text.Contains("Drink Brew")));
}

// Gas has inertia without diagonal speed boosts, and responds consistently at 30/60 Hz.
{
    var a = new GasMotion();
    var b = new GasMotion();
    var first = a.Step(System.Numerics.Vector2.UnitX, 1f / 60f);
    Check(first.X > 0f && first.X < 0.2f);
    for (var i = 1; i < 60; i++) a.Step(System.Numerics.Vector2.UnitX, 1f / 60f);
    for (var i = 0; i < 30; i++) b.Step(System.Numerics.Vector2.UnitX, 1f / 30f);
    Check(System.Numerics.Vector2.Distance(a.Velocity, b.Velocity) < 0.00001f);
    var reversed = a.Step(-System.Numerics.Vector2.UnitX, 1f / 60f);
    Check(reversed.X > 0f); // no instant direction snap
    var coast = a.Step(System.Numerics.Vector2.Zero, 1f / 60f);
    Check(coast.X > 0f && coast.X < reversed.X);
    for (var i = 0; i < 360; i++) a.Step(System.Numerics.Vector2.Zero, 1f / 60f);
    Check(a.Velocity == System.Numerics.Vector2.Zero);
    for (var i = 0; i < 120; i++) b.Step(System.Numerics.Vector2.One, 1f / 60f);
    Check(b.Velocity.Length() <= 1.00001f);
    b.Reset(); Check(b.Velocity == System.Numerics.Vector2.Zero);
    Check(GasMotion.DrinkLift(0f) == 0f && GasMotion.DrinkLift(0.9f) == 1f);
    Check(GasMotion.DrinkLift(BrewFartCycle.DrinkSeconds) == 0f);
}

// Possessing is latched. Neither releasing the original chant nor tapping detonates the cloud.
{
    var hold = new GasDetonationHold();
    Check(!hold.Step(true, 2f));
    Check(!hold.Charging);
    Check(!hold.Step(false, 0.01f));
    Check(!hold.Step(true, 0.4f));
    Check(hold.Charging);
    Check(!hold.Step(false, 0.01f));
    Check(!hold.Step(true, 0.4f));
    Check(hold.Step(true, 0.41f));
    Check(!hold.Charging);
    Check(!hold.Step(true, 10f));
    hold.Reset();
    Check(!hold.Step(true, 10f));
    Check(!hold.Step(false, 0f));
    Check(hold.Step(true, GasDetonationHold.Seconds));
}

// Any visible manual foreground target (gas, Chi object, etc.) prevents a background auto-jump.
{
    var background = new[] { new ScreenPoint(0.5f, 0.5f, 35f) };
    var order = new[] { 0 };
    Check(PossessionMode.AutoTargets(10f, background, order).Count == 1);
    Check(PossessionMode.AutoTargets(10f, background, order, manualTargetPresent: true).Count == 0);
}

// The cloud stays compact over long times and cannot become an upward steam column.
{
    for (var i = 0; i < GasWisp.Count; i++)
        foreach (var t in new[] { 0f, 0.5f, 3f, 30f, 1000f })
        {
            var a = GasWisp.At(i, t);
            Check(Math.Abs(a.Position.X) <= 0.152f && Math.Abs(a.Position.Y) <= 0.093f && Math.Abs(a.Position.Z) <= 0.059f);
            Check(a.Size >= 0.277f && a.Size <= 0.395f && a.Alpha >= 0f && a.Alpha <= 0.046f);
            Check(System.Numerics.Vector3.Distance(a.Position, GasWisp.At(i, t + 0.01f).Position) < 0.002f);
        }
}

// An authored drinking arm keeps both segment lengths, a fixed bend side and anatomical flexion limits.
{
    foreach (var target in new[] { new System.Numerics.Vector3(0.25f,0.2f,0.03f), new System.Numerics.Vector3(-0.25f,0.2f,0.03f),
        new System.Numerics.Vector3(0f,1f,0f), System.Numerics.Vector3.Zero })
    {
        var arm = DrinkArm.Solve(System.Numerics.Vector3.Zero, target, new System.Numerics.Vector3(0f,-1f,0.35f), 0.24f,0.23f);
        Check(Math.Abs(arm.Elbow.Length()-0.24f) < 0.0001f);
        Check(Math.Abs(System.Numerics.Vector3.Distance(arm.Elbow,arm.Wrist)-0.23f) < 0.0001f);
        Check(arm.BendDegrees >= 19.99f && arm.BendDegrees <= 140.01f);
    }
    var previous = DrinkArm.Solve(System.Numerics.Vector3.Zero,new System.Numerics.Vector3(0.23f,0.19f,0f),new System.Numerics.Vector3(0f,-1f,0.35f),0.24f,0.23f);
    for (var i=1;i<=100;i++)
    {
        var next = DrinkArm.Solve(System.Numerics.Vector3.Zero,new System.Numerics.Vector3(0.23f+i*0.0002f,0.19f,0f),new System.Numerics.Vector3(0f,-1f,0.35f),0.24f,0.23f);
        Check(System.Numerics.Vector3.Distance(previous.Elbow,next.Elbow)<0.001f);
        previous=next;
    }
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

// SessionLog_OneFilePerSessionNeverOverwritten
{
    var dir = Path.Combine(Path.GetTempPath(), "exoddus-test-" + Guid.NewGuid().ToString("N"));
    var when = new DateTime(2026, 11, 30, 21, 5, 9);
    string first, second;
    using (var a = SessionLog.Create(dir, when))
    {
        first = a.Path;
        a.WriteLine("one");
        // Readable while still open and unflushed by the caller: a game crash must not lose lines.
        using var reader = new StreamReader(new FileStream(first, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        Check(reader.ReadToEnd().Trim() == "one");
    }
    using (var b = SessionLog.Create(dir, when)) { second = b.Path; b.WriteLine("two"); }
    Check(Path.GetFileName(first) == "session-20261130-210509.log");
    Check(Path.GetFileName(second) == "session-20261130-210509-2.log");
    Check(File.ReadAllText(first).Trim() == "one");
    Directory.Delete(dir, true);
}

// ProbeKey_IgnoresPositionAndInstanceNumber_ButSeparatesReceivers
{
    var a = ProbeKey.For("Projectile.HandleHit", 1, "Projectile:Bullet(Clone)@(-1.0,2.0,3.0)", "Greeter:Greeter (3)@(1.0,1.0,1.0)");
    var same = ProbeKey.For("Projectile.HandleHit", 1, "Projectile:Bullet(Clone)@(9.0,9.0,9.0)", "Greeter:Greeter (7)@(5.0,5.0,5.0)");
    var other = ProbeKey.For("Projectile.HandleHit", 1, "Projectile:Bullet(Clone)@(9.0,9.0,9.0)", "ChantSuppressor:Orb@(5.0,5.0,5.0)");
    Check(a == same);
    Check(a != other);
    Check(ProbeKey.For("M", 1, "x", "y") != ProbeKey.For("M", 2, "x", "y"));
}

// TestItems_SkipsPlaceholdersAndStoryItems
{
    var picked = TestItems.Select(new[] { "None", "Rock", "KeyA", "KeyI", "Quarma", "Shrykull", "EmptyHanded", "ItemTypeCount", "StunMine", "Kevlar" });
    Check(picked.SequenceEqual(new[] { "Rock", "StunMine", "Kevlar" }));
}

// SkipRules_OpensOnlyARunningCutscene
Check(SkipRules.ShouldOpenCutscene(true, false, false));
Check(!SkipRules.ShouldOpenCutscene(false, false, false));
Check(!SkipRules.ShouldOpenCutscene(true, true, false));   // the game closes skipping near the end
Check(!SkipRules.ShouldOpenCutscene(true, false, true));   // one skip per cutscene
// SkipRules_OpensOnlyAPlayingPreparedMovie
Check(SkipRules.ShouldOpenMovie(true, true));
Check(!SkipRules.ShouldOpenMovie(false, true));
Check(!SkipRules.ShouldOpenMovie(true, false));

// MineRules_DetonatesOnceAndOnlyLiveMines
Check(MineRules.ShouldDetonate(true, false));
Check(!MineRules.ShouldDetonate(true, true));    // a second hit must not restart the fuse
Check(!MineRules.ShouldDetonate(false, false));

// Sweep_ReachesWhenTheFlightPassesWithinTheRadius
{
    static System.Numerics.Vector3 V(float x, float y, float z = 0) => new(x, y, z);
    var mine = V(5, 0);
    Check(Sweep.Reaches(V(0, 0.9f), V(10, 0.9f), mine, 1f, out var closest, out var miss));     // grazes the spikes
    Check(System.Numerics.Vector3.Distance(closest, V(5, 0.9f)) < 0.001f && Math.Abs(miss - 0.9f) < 0.001f);
    Check(!Sweep.Reaches(V(0, 1.1f), V(10, 1.1f), mine, 1f, out _, out miss) && Math.Abs(miss - 1.1f) < 0.001f);
    Check(!Sweep.Reaches(V(0, 0), V(3, 0), mine, 1f, out closest, out _));                     // stops short
    Check(closest == V(3, 0));
    Check(Sweep.Reaches(V(0, 0), V(100, 0), mine, 1f, out _, out _));                          // fast: no tunnelling
    Check(Sweep.Reaches(V(5, 0.5f), V(5, 0.5f), mine, 1f, out _, out _));                      // not moving
    Check(!Sweep.Reaches(V(0, 0, 3), V(10, 0, 3), mine, 1f, out _, out _));                    // another depth lane
}
// MineRules_HitRadiusFollowsTheModelWithinSaneLimits
Check(MineRules.HitRadius(0.9f) == 0.9f + MineRules.ObjectMargin);
Check(MineRules.HitRadius(0.05f) == MineRules.MinRadius + MineRules.ObjectMargin);   // bad measurement
Check(MineRules.HitRadius(40f) == MineRules.MaxRadius + MineRules.ObjectMargin);     // a stray effect inflating bounds

// SkipLatch_OnePressSkipsOnlyOneScene
{
    var latch = new SkipLatch();
    Check(latch.MayOpen("movie", skipKeyDown: false));          // key up when the scene starts
    Check(latch.MayOpen("movie", true));                        // pressing now skips it
    Check(!latch.MayOpen("cutscene:7", true));                  // still the same press: next scene stays closed
    Check(!latch.MayOpen("cutscene:7", true));
    Check(latch.MayOpen("cutscene:7", false));                  // released
    Check(latch.MayOpen("cutscene:7", true));                   // a new press works
}
// SkipLatch_ASceneThatRunsAgainStartsFresh
{
    var latch = new SkipLatch();
    Check(latch.MayOpen("movie", false));
    latch.Forget("movie");                                      // the next movie reuses the same player
    Check(!latch.MayOpen("movie", true));
}

// Sweep_SightMustBeClearAlongTheFlightAndOnToTheMine
{
    var from = new System.Numerics.Vector3(0, 1, 0); var closest = new System.Numerics.Vector3(5, 1, 0); var mine = new System.Numerics.Vector3(5, 0, 0);
    Check(Sweep.SightLegs(from, closest, mine).SequenceEqual(new[] { (from, closest), (closest, mine) }));
}

// Sweep_EntryPointIsWhereTheFlightFirstTouches
{
    static System.Numerics.Vector3 V(float x, float y) => new(x, y, 0);
    static bool Near(System.Numerics.Vector3 a, System.Numerics.Vector3 b) => System.Numerics.Vector3.Distance(a, b) < 0.001f;
    var mine = V(5, 0);
    Check(Near(Sweep.EntryPoint(V(0, 0), V(10, 0), mine, 1f), V(4, 0)));        // the near side, not the middle
    Check(Near(Sweep.EntryPoint(V(10, 0), V(0, 0), mine, 1f), V(6, 0)));        // from the other side
    Check(Near(Sweep.EntryPoint(V(0, 0.6f), V(10, 0.6f), mine, 1f), V(4.2f, 0.6f)));
    Check(Near(Sweep.EntryPoint(V(4.5f, 0), V(10, 0), mine, 1f), V(4.5f, 0)));  // already touching
    Check(Near(Sweep.EntryPoint(V(5, 0.5f), V(5, 0.5f), mine, 1f), V(5, 0.5f))); // not moving
    Check(Near(Sweep.EntryPoint(V(0, 1), V(10, 1), mine, 1f), V(5, 1)));        // grazing
}

// Bounce_SendsTheObjectBackOffTheMine
{
    static System.Numerics.Vector3 V(float x, float y) => new(x, y, 0);
    var n = V(-1, 0);                                                        // mine surface faces left
    Check(Bounce.Off(V(10, 0), n, 0.5f) == V(-5, 0));                        // straight in, comes back slower
    Check(Bounce.Off(V(10, 4), n, 0.5f) == V(-5, 2));                        // glancing: the sideways part keeps its sign
    Check(Bounce.Off(V(-10, 0), n, 0.5f) == V(-10, 0));                      // already leaving: untouched
}
// GameSpeed_CyclesAndLeavesAPausedGameAlone
{
    var speed = new GameSpeed();
    Check(speed.Multiplier == 1f && speed.ValueToApply(1f) == null);         // untouched game stays untouched
    Check(speed.Next() == 2f && speed.ValueToApply(1f) == 2f);
    Check(speed.ValueToApply(2f) == null);
    Check(speed.ValueToApply(0f) == null);                                   // paused stays paused
    Check(speed.ValueToApply(1f) == 2f);                                     // the game reset it after a pause
    Check(speed.Next() == 5f);
    Check(speed.Next() == 10f);
    Check(speed.Next() == 1f && speed.ValueToApply(10f) == 1f);              // back to normal, restored once
    Check(speed.ValueToApply(0.3f) == null);                                 // then the game's own slow motion works
}

// SkipRules_OneTapSkipsOnlyARealCutsceneThatIsRunning
Check(SkipRules.TapSkips(open: true, tapped: true, playerKeepsControl: false, paused: false));
Check(!SkipRules.TapSkips(false, true, false, false));   // latched from the previous scene
Check(!SkipRules.TapSkips(true, false, false, false));
Check(!SkipRules.TapSkips(true, true, true, false));     // the player still controls Abe: Space is jump
Check(!SkipRules.TapSkips(true, true, false, true));     // pause menu

// SkipLatch_AfterASkipEverySceneNeedsAFreshPress
{
    var latch = new SkipLatch();
    Check(latch.MayOpen("movie", false));
    Check(latch.MayOpen("cutscene:1", false));           // already running behind the movie
    latch.BlockAllUntilRelease();                        // the movie was just skipped
    Check(!latch.MayOpen("cutscene:1", true));
    Check(latch.MayOpen("cutscene:1", false));
}

// TapToComplete_ACarriedOverPressDoesNotCloseANewWindow
{
    var tap = new TapToComplete();
    var frame = 100;
    bool Next(bool holding) => tap.ShouldComplete("tutorial", holding, frame++);
    // key already held when the window appears: the game's timer reads 0 once, then keeps counting
    Check(!Next(false));
    Check(!Next(true));
    Check(!Next(true));
    // released for two frames, then a fresh press
    Check(!Next(false));
    Check(!Next(false));
    Check(Next(true));
    // hidden for a while and shown again under a held key: it starts over (a skipped frame means a new window)
    frame += 30;
    Check(!Next(false));
    Check(!Next(true));
}

// HelpText_ListsEveryKeyAndOnlyTheFeaturesThatAreOn
{
    var on = new ModStatus(Speed: 1f, Invincible: false, OneTap: true, SkipAny: true, Hud: true);
    var all = HelpText.Lines(skip: true, tap: true, mines: true, auto: true, on);
    Check(all.Select(l => l.Key).SequenceEqual(new[] { "F2", "F3", "F4", "F6", "F7", "F8 / F9", "F10", "SPACE", "ONE TAP", "FLYING MINES", "CHANT", "RMB / S+RMB" }));
    Check(all.All(l => l.Text.Length > 0));
    var off = HelpText.Lines(skip: false, tap: false, mines: false, auto: false, on);
    Check(off.Select(l => l.Key).SequenceEqual(new[] { "F4", "F6", "F7", "F8 / F9", "F10" }));   // no switch for what is not installed

    // the menus show the state of every switch
    string TextOf(ModStatus status, string key) => HelpText.Lines(true, true, true, true, status).Single(l => l.Key == key).Text;
    Check(TextOf(on, "F2").EndsWith(": ON") && TextOf(on, "F3").EndsWith(": ON") && TextOf(on, "F4").EndsWith(": ON"));
    var changed = new ModStatus(5f, true, false, false, false);
    Check(TextOf(changed, "F2").EndsWith(": OFF") && TextOf(changed, "F3").EndsWith(": OFF") && TextOf(changed, "F4").EndsWith(": OFF"));
    Check(TextOf(changed, "F7").EndsWith(": ON") && TextOf(on, "F7").EndsWith(": OFF"));
    Check(TextOf(changed, "F10").Contains("x5") && TextOf(on, "F10").Contains("x1"));

    var (first, second) = HelpText.Columns(all);
    Check(first.Count + second.Count == all.Count && first.Count - second.Count is 0 or 1);
    Check(first.Concat(second).SequenceEqual(all));

    var rich = HelpText.Render("MOD", new[] { new HelpLine("F6", "Give items") });
    Check(rich.Contains("MOD") && rich.Contains(">F6<") && rich.Contains("Give items"));
    Check(rich.Split((char)10).Length == 2);                 // header line plus one entry
}
// HudText_ShowsOnlyWhatIsActive
{
    Check(HudText.Active(new ModStatus(1f, false, false, false, true)).Count == 0);
    Check(HudText.Active(new ModStatus(5f, true, true, true, true))
        .SequenceEqual(new[] { "SPEED x5", "INVINCIBLE", "ONE-TAP ACTIONS", "SKIP ANY CUTSCENE" }));
    Check(HudText.Active(new ModStatus(1f, false, true, false, true)).SequenceEqual(new[] { "ONE-TAP ACTIONS" }));
    Check(HudText.Active(new ModStatus(5f, true, true, true, Hud: false)).Count == 0);          // list switched off
}

// TargetChoice_NearestVisibleOnScreenWins
{
    var abe = new ScreenPoint(0.2f, 0.5f, 10f);
    var order = TargetChoice.Order(abe, new[] {
        new ScreenPoint(0.9f, 0.5f, 5f),     // 0: visible, far on screen
        new ScreenPoint(0.3f, 0.5f, 80f),    // 1: visible, near on screen but deep in the background
        new ScreenPoint(1.2f, 0.5f, 10f),    // 2: off screen
        new ScreenPoint(0.25f, 0.5f, -3f) }, // 3: behind the camera
        16f / 9f);
    Check(order.SequenceEqual(new[] { 1, 0 }));
    // aspect: 0.2 across a wide screen is farther than 0.3 up it
    Check(TargetChoice.Order(abe, new[] { new ScreenPoint(0.4f, 0.5f, 1f), new ScreenPoint(0.2f, 0.8f, 1f) }, 16f / 9f)
        .SequenceEqual(new[] { 1, 0 }));
}
// PossessionAttempt_TriesEachTargetThenGivesUp
{
    var a = new PossessionAttempt(2);
    Check(!a.Active && a.NextFrame() == null);
    a.Start(new[] { 4, 7 });
    Check(a.NextFrame() == 4); Check(a.NextFrame() == 4);
    Check(a.NextFrame() == 7); Check(a.NextFrame() == 7);
    Check(a.NextFrame() == null && !a.Active);
    a.Start(new[] { 1 }); a.Stop();
    Check(a.NextFrame() == null);
    a.Start(Array.Empty<int>());
    Check(!a.Active);
}

// PossessionMode_AutomaticOnlyWhenEverySligOnScreenIsOffAbesLane
{
    static ScreenPoint At(float depth) => new(0.5f, 0.5f, depth);
    var order = new[] { 1, 0 };
    Check(PossessionMode.AutoTargets(20f, new[] { At(48f), At(60f) }, order).SequenceEqual(order));   // all background
    Check(PossessionMode.AutoTargets(20f, new[] { At(21f), At(60f) }, order).Count == 0);             // one in Abe's lane: steer
    Check(PossessionMode.AutoTargets(20f, new[] { At(12f) }, new[] { 0 }).Count == 1);                // well in front counts too
    Check(PossessionMode.IsOffLane(20f, 28f) && !PossessionMode.IsOffLane(20f, 27.9f));
    Check(PossessionMode.AutoTargets(20f, new[] { At(21f) }, Array.Empty<int>()).Count == 0);         // nothing visible
    // a slig that is not visible does not force steering
    Check(PossessionMode.AutoTargets(20f, new[] { At(21f), At(60f) }, new[] { 1 }).SequenceEqual(new[] { 1 }));
}

// PossessionAttempt_NoTargetLosesItsTurnBeforeTheBallStartsSearching
{
    // The game's new ball counts a 0.5 s delay down and does not search at all until it is below zero.
    Check(!PossessionAttempt.BallIsSearching(0.5f));
    Check(!PossessionAttempt.BallIsSearching(0f));
    Check(PossessionAttempt.BallIsSearching(-0.001f));
    var a = new PossessionAttempt(1);
    a.Start(new[] { 3 });
    for (var delay = 0.5f; !PossessionAttempt.BallIsSearching(delay); delay -= 0.1f)
        Check(a.TargetFor(delay) == null && a.Active);              // waiting costs the target nothing
    Check(a.TargetFor(-0.1f) == 3);
    Check(a.TargetFor(-0.2f) == null && !a.Active);
}

// CameraHold_KeepsAbesViewOnlyWhileADistantPossessionIsReallyGoingOn
Check(CameraHold.ShouldHold(holdingDistantSlig: true, attempting: false, framesSinceBallRan: 100000));
Check(CameraHold.ShouldHold(false, true, 0));
Check(CameraHold.ShouldHold(false, true, CameraHold.BallGoneAfterFrames));
Check(!CameraHold.ShouldHold(false, true, CameraHold.BallGoneAfterFrames + 1));   // the ball died on the way
Check(!CameraHold.ShouldHold(false, false, 0));                                   // normal play and steered ball


// ForegroundAim_NeedsADistantSligCrouchKeyAndRightButton
Check(ForegroundAim.Active(distantSlig: true, crouchKey: true, rightButton: true));
Check(!ForegroundAim.Active(false, true, true));             // normal sligs shoot as before
Check(!ForegroundAim.Active(true, false, true));
Check(!ForegroundAim.Active(true, true, false));
// ForegroundAim_TakesWhatThePointerRestsOnNearAbesPlatform
{
    static AimHit Hit(float along, float offLane) => new(along, offLane);
    Check(ForegroundAim.PickSurface(new[] { Hit(40, 2.5f) }) == 0);                       // near edge of the platform
    Check(ForegroundAim.PickSurface(new[] { Hit(44, -3f), Hit(40, 0f) }) == 1);           // the nearer one is in front
    Check(ForegroundAim.PickSurface(new[] { Hit(5, 30f), Hit(40, 1f) }) == 1);            // a rock far in front is not meant
    Check(ForegroundAim.PickSurface(new[] { Hit(80, -25f) }) == -1);                      // background scenery: use the plane
    Check(ForegroundAim.PickSurface(Array.Empty<AimHit>()) == -1);
}
// ForegroundAim_PointsAtTheMouseOnAbesDepth
{
    static System.Numerics.Vector3 V(float x, float y, float z) => new(x, y, z);
    var forward = V(0, 0, 1);                                                 // camera looks along +z
    var hit = ForegroundAim.PointOnPlane(V(0, 0, 0), V(0.5f, 0.25f, 1f), V(100, 100, 20), forward);
    Check(hit == V(10, 5, 20));                                               // at Abe's depth, wherever Abe stands
    Check(ForegroundAim.PointOnPlane(V(0, 0, 0), V(1, 0, 0), V(0, 0, 20), forward) == null);    // parallel
    Check(ForegroundAim.PointOnPlane(V(0, 0, 30), V(0, 0, 1), V(0, 0, 20), forward) == null);   // behind the ray
}
// ForegroundAim_TheTargetPlaneRunsAlongAbesPlatformNotAcrossTheCamerasView
{
    static System.Numerics.Vector3 V(float x, float y, float z) => new(x, y, z);
    static bool Parallel(System.Numerics.Vector3 a, System.Numerics.Vector3 b) => Math.Abs(Math.Abs(System.Numerics.Vector3.Dot(a, b)) - 1f) < 0.001f;
    var yawedCamera = System.Numerics.Vector3.Normalize(V(0.4f, -0.2f, 0.9f));
    // Abe faces along his platform (the x axis): the plane's normal is z, however the camera is turned
    Check(Parallel(ForegroundAim.LaneNormal(V(1, 0, 0), yawedCamera), V(0, 0, 1)));
    Check(Parallel(ForegroundAim.LaneNormal(V(-1, 0.1f, 0), yawedCamera), V(0, 0, 1)));
    // Abe turned towards or away from the camera tells nothing about the platform: fall back to the camera, flattened
    Check(Parallel(ForegroundAim.LaneNormal(V(0.1f, 0, 1), V(0, -0.3f, 1)), V(0, 0, 1)));
    Check(Parallel(ForegroundAim.LaneNormal(V(0, 1, 0), V(0, -0.3f, 1)), V(0, 0, 1)));
}
// ForegroundAim_TheBulletStartsJustShortOfTheSpotSoItsOwnPlatformCannotStopIt
{
    static System.Numerics.Vector3 V(float x, float y, float z) => new(x, y, z);
    static bool Near(System.Numerics.Vector3 a, System.Numerics.Vector3 b) => System.Numerics.Vector3.Distance(a, b) < 0.001f;
    var shot = ForegroundAim.Shot(V(0, 0, 40), V(0, 30, 0), speed: 100f, startNearTarget: true);
    Check(Near(shot.Velocity, V(0, 60, -80)));
    // HitWindow short of the spot, on the straight line from the gun
    Check(Near(shot.Start, V(0, 30, 0) - V(0, 0.6f, -0.8f) * ForegroundAim.HitWindow));
    Check(shot.LifeTime * 100f > ForegroundAim.HitWindow);
    Check(Near(ForegroundAim.Shot(V(0, 0, 0), V(1, 0, 0), 100f, true).Start, V(0, 0, 0)));   // very close: no jump
}

// Gunner_LeftAndRightMeanLeftAndRightOnTheScreen
{
    static System.Numerics.Vector3 V(float x, float y, float z) => new(x, y, z);
    static bool Near(System.Numerics.Vector3? a, System.Numerics.Vector3 b) => a.HasValue && System.Numerics.Vector3.Distance(a.Value, b) < 0.001f;
    // the platform runs along x; whichever way the lane normal points, "right" is the camera's right
    Check(Near(Gunner.ScreenRight(V(0, 0, 1), V(0.9f, 0, -0.4f)), V(1, 0, 0)));
    Check(Near(Gunner.ScreenRight(V(0, 0, -1), V(0.9f, 0, -0.4f)), V(1, 0, 0)));
    Check(Near(Gunner.ScreenRight(V(0, 0, 1), V(-1, 0, 0)), V(-1, 0, 0)));      // camera looking from the other side

    var right = V(1, 0, 0);
    var slig = V(10, 5, 40);
    // not aiming: the keys turn it, nothing else does
    Check(Near(Gunner.Facing(slig, null, false, right, leftKey: true, rightKey: false), V(-1, 0, 0)));
    Check(Near(Gunner.Facing(slig, null, false, right, false, true), V(1, 0, 0)));
    Check(Gunner.Facing(slig, null, false, right, false, false) == null);
    Check(Gunner.Facing(slig, null, false, right, true, true) == null);
    // aiming sideways: it faces the side the pointer is on, staying in its own lane; keys do not matter
    Check(Near(Gunner.Facing(slig, V(2, 9, 38), false, right, false, true, pointerAcross: -0.2f), V(-1, 0, 0)));
    Check(Near(Gunner.Facing(slig, V(18, 1, 43), false, right, true, false, pointerAcross: 0.2f), V(1, 0, 0)));
    // aiming at the near platform: it leans towards the spot, but never further than the game's aiming can take
    static float DegreesFrom(System.Numerics.Vector3? heading, System.Numerics.Vector3 side)
        => MathF.Acos(Math.Clamp(System.Numerics.Vector3.Dot(heading!.Value, side), -1f, 1f)) * 180f / MathF.PI;
    var steep = Gunner.Facing(slig, V(12, -9, 10), true, right, false, false, 0.03f);   // almost straight at the camera
    Check(Math.Abs(DegreesFrom(steep, V(1, 0, 0)) - Gunner.MaxTiltDegrees) < 0.1f);
    Check(steep!.Value.Z < 0f && steep.Value.Y == 0f);                                   // leaning towards the spot, level
    var gentle = Gunner.Facing(slig, V(110, 0, 22), true, right, false, false, 0.4f);    // about 10 degrees
    Check(Math.Abs(DegreesFrom(gentle, V(1, 0, 0)) - 10.2f) < 0.3f);
    var farLeft = Gunner.Facing(slig, V(-30, -9, 10), true, right, false, false, -0.3f);
    Check(DegreesFrom(farLeft, V(-1, 0, 0)) <= Gunner.MaxTiltDegrees + 0.1f);            // it does cross to the other side
}
// Gunner_TheSideIsDecidedOnTheScreenAsTheGameDecidesIt
{
    static System.Numerics.Vector3 V(float x, float y, float z) => new(x, y, z);
    var right = V(1, 0, 0); var slig = V(10, 5, 40);
    // Seen in play: the camera stands at an angle and the spot is much nearer than the slig, so a pointer left of
    // the slig on screen can mean a spot that lies to its right in the world. The game goes by the screen.
    var leftOnScreen = Gunner.Facing(slig, V(14, -9, 10), true, right, false, false, pointerAcross: -0.03f);
    Check(leftOnScreen!.Value.X < 0f);
    var rightOnScreen = Gunner.Facing(slig, V(6, -9, 10), true, right, false, false, pointerAcross: 0.03f);
    Check(rightOnScreen!.Value.X > 0f);
}
// Gunner_StraightAheadItKeepsItsSideInsteadOfFlickering
{
    static System.Numerics.Vector3 V(float x, float y, float z) => new(x, y, z);
    var right = V(1, 0, 0); var slig = V(10, 5, 40); var spot = V(10, -9, 10);
    var facingLeft = V(-1, 0, 0); var facingRight = V(1, 0, 0);
    foreach (var wobble in new[] { -Gunner.KeepSideAcross * 0.8f, 0f, Gunner.KeepSideAcross * 0.8f })
    {
        Check(Gunner.Facing(slig, spot, true, right, false, false, wobble, facingLeft)!.Value.X < 0f);
        Check(Gunner.Facing(slig, spot, true, right, false, false, wobble, facingRight)!.Value.X > 0f);
    }
    Check(Gunner.Facing(slig, spot, true, right, false, false, Gunner.KeepSideAcross * 2f, facingLeft)!.Value.X > 0f);
    Check(Gunner.Facing(slig, spot, true, right, false, false, -Gunner.KeepSideAcross * 2f, facingRight)!.Value.X < 0f);
}

// Gunner_ASidewaysShotLeavesFromTheGunSoWhateverIsInTheWayIsHit
{
    static System.Numerics.Vector3 V(float x, float y, float z) => new(x, y, z);
    var muzzle = V(0, 0, 0); var spot = V(20, 0, 0);
    Check(ForegroundAim.Shot(muzzle, spot, 100f, startNearTarget: false).Start == muzzle);
    Check(ForegroundAim.Shot(muzzle, spot, 100f, startNearTarget: true).Start == V(20 - ForegroundAim.HitWindow, 0, 0));
}

// Gunner_TheGamesStoredFacingFollowsTheBodyHoweverThePlatformPathRuns
{
    static System.Numerics.Vector3 V(float x, float y, float z) => new(x, y, z);
    Check(Gunner.FacesAlongPath(V(1, 0, 0), V(1, 0, 0)));
    Check(!Gunner.FacesAlongPath(V(-1, 0, 0), V(1, 0, 0)));
    Check(!Gunner.FacesAlongPath(V(1, 0, 0), V(-1, 0, 0)));           // a path laid out right-to-left: "mirrored"
    Check(Gunner.FacesAlongPath(V(-1, 0, 0), V(-1, 0, 0)));
    Check(Gunner.FacesAlongPath(V(0.9f, 0, -0.42f), V(1, 0.2f, 0)));  // leaning towards the camera, sloping path
}

// AimTargets_WhateverIsUnderTheCrosshairIsHitAtAnyDepth
{
    static System.Numerics.Vector3 V(float x, float y, float z) => new(x, y, z);
    var eye = V(0, 0, 0); var look = V(0, 0, 1);                       // the pointer's ray, going into the screen
    AimBody Body(float x, float y, float z) => new(V(x, y - 0.5f, z), V(x, y + 0.5f, z), 0.8f);
    var far = Body(0.2f, 0, 90);                                       // a mine on a platform far behind Abe's
    var picked = AimTargets.Pick(eye, look, new[] { far }, 0f);
    Check(picked != null && picked.Value.Index == 0);
    Check(System.Numerics.Vector3.Distance(picked!.Value.Point, V(0, 0, 90)) < 0.01f);   // that deep, under the crosshair
    Check(AimTargets.Pick(eye, look, new[] { Body(0, 0, 12) }, 0f)!.Value.Point.Z == 12f); // and one nearer than Abe
    Check(AimTargets.Pick(eye, look, new[] { Body(3, 0, 40) }, 0f) == null);             // not under the crosshair
    Check(AimTargets.Pick(eye, look, new[] { Body(0, 0, -10) }, 0f) == null);            // behind the camera
    Check(AimTargets.Pick(eye, look, new[] { Body(0, 0, 50), Body(0, 0, 20) }, 0f)!.Value.Index == 1);   // the front one
    // a small far target may be missed by a few pixels: the allowance grows with the distance
    var near_miss = AimTargets.Pick(eye, look, new[] { Body(1.2f, 0, 90) }, 0.01f);
    Check(near_miss != null);
    // and the shot is then bent onto the target, well inside it
    Check(Math.Abs(near_miss!.Value.Point.X - 1.2f) <= 0.8f * AimTargets.CoreShare + 0.01f);
    // something really under the crosshair beats a nearer thing that is only close to it
    Check(AimTargets.Pick(eye, look, new[] { Body(1.2f, 0, 30), Body(0, 0, 60) }, 0.03f)!.Value.Index == 1);
}
// Help_F4HidesTheMenuDescriptionsToo
{
    var on = new ModStatus(1f, false, true, true, true);
    Check(HelpText.ShownInMenu(menuRoot: true, on));
    Check(!HelpText.ShownInMenu(menuRoot: false, on));                 // a submenu is open
    Check(!HelpText.ShownInMenu(menuRoot: true, on with { Hud = false }));
    Check(HelpText.Lines(true, true, true, true, on).Any(l => l.Key == "F4" && l.Text == "Show mod info: ON"));
}

// KeyboardPrompts_ControllerIconsInTextBecomeTheBoundKeys
{
    static string Token(string name) => $"<sprite=\"InputButton\" name=\"{name}\">";
    var bound = new Dictionary<string, string>
    {
        ["Gameplay/Interact"] = "e", ["Gameplay/Jump"] = "Space", ["Menu/Menu Select"] = "Return",
        ["Gameplay/Move Up"] = "W", ["Gameplay/Move Left"] = "A", ["Gameplay/Move Down"] = "S", ["Gameplay/Move Right"] = "D",
        ["Gameplay/Throw"] = "Left Mouse Button", ["Gameplay/Chant"] = "BAD_KEY",
    };
    string? Key(string category, string action) => bound.GetValueOrDefault($"{category}/{action}");

    var cure = KeyboardPrompts.Replace(Token("Face_Left") + " CURE MUDOKON", menu: false, Key);
    Check(cure.Text == "<b>[E]</b> CURE MUDOKON" && cure.Missing.Count == 0);     // the owner's example
    Check(KeyboardPrompts.Replace(Token("Face_Down"), false, Key).Text == "<b>[SPACE]</b>");
    Check(KeyboardPrompts.Replace(Token("Face_Down"), true, Key).Text == "<b>[RETURN]</b>");   // in menus: the menu key
    Check(KeyboardPrompts.Replace(Token("Face_Left"), true, Key).Text == "<b>[E]</b>");        // no menu binding: gameplay
    Check(KeyboardPrompts.Replace(Token("LeftStick"), false, Key).Text == "<b>[W/A/S/D]</b>");
    Check(KeyboardPrompts.Replace(Token("R2"), false, Key).Text == "<b>[LMB]</b>");
    // aiming with the mouse itself is bound to its two axes
    Check(KeyboardPrompts.Replace(Token("RightStick"), false, (_, _) => "Mouse Horizontal").Text == "<b>[MOUSE]</b>");
    Check(KeyboardPrompts.Replace(Token("R2"), false, (_, _) => "Right Mouse Button").Text == "<b>[RMB]</b>");
    // nothing bound: the icon stays, and it is reported
    var chant = KeyboardPrompts.Replace(Token("L2") + " / " + Token("Face_Left"), false, Key);
    Check(chant.Text == Token("L2") + " / <b>[E]</b>");
    Check(chant.Missing.SequenceEqual(new[] { "L2" }));
    Check(KeyboardPrompts.Replace("NO ICONS HERE", false, Key).Text == "NO ICONS HERE");
    Check(KeyboardPrompts.HasIcons(Token("R1")) && !KeyboardPrompts.HasIcons("PRESS ON"));
}
// Help_ListsTheKeyboardPromptsWhenInstalled
{
    var on = new ModStatus(1f, false, true, true, true);
    Check(HelpText.Lines(true, true, true, true, on, keys: true).Any(l => l.Key == "PROMPTS"));
    Check(!HelpText.Lines(true, true, true, true, on).Any(l => l.Key == "PROMPTS"));
}

// KeyboardPrompts_GamespeakIsOnFixedNumberKeys
{
    static string Token(string name) => $"<sprite=\"InputButton\" name=\"{name}\">";
    static string? Nothing(string category, string action) => "BAD_KEY";   // the game has no such bindings
    Check(KeyboardPrompts.Replace(Token("DPad_Up") + " HELLO", false, Nothing).Text == "<b>[1]</b> HELLO");
    Check(KeyboardPrompts.Replace(Token("DPad_Down"), false, Nothing).Text == "<b>[2]</b>");
    Check(KeyboardPrompts.Replace(Token("DPad_Left"), false, Nothing).Text == "<b>[3]</b>");
    Check(KeyboardPrompts.Replace(Token("DPad_Right"), false, Nothing).Text == "<b>[3]</b>");
    // in a menu the arrows are the menu's own bindings
    Check(KeyboardPrompts.Replace(Token("DPad_Up"), true, (c, a) => c == "Menu" ? "W" : null).Text == "<b>[W]</b>");
    Check(KeyboardPrompts.KeysFor("LeftStick", false, (_, a) => a == "Move Up" ? "w" : a == "Move Down" ? "s" : null)
        .SequenceEqual(new[] { "W", "S" }));
    Check(KeyboardPrompts.KeysFor("DPad_Up", false, Nothing, slig: true).SequenceEqual(new[] { "1", "2", "3", "4" }));
}
// Controls_TheGamesDiagramTextSaysWhichButtonDoesWhat
{
    static string Token(string name) => $"<sprite=\"InputButton\" name=\"{name}\">";
    var lines = ControlsText.Parse($"SNEAK {Token("L1")}<br>CHANT {Token("L2")}\n<br><b>{Token("R2")}</b>  THROW");
    Check(lines.Count == 3);
    Check(lines[0].Label == "SNEAK" && lines[0].Icons.SequenceEqual(new[] { "L1" }));
    Check(lines[2].Label == "THROW" && lines[2].Icons.SequenceEqual(new[] { "R2" }));
    Check(ControlsText.Parse("NO ICONS").Count == 0);
}
// KeyboardPicture_PointsAtTheKeyThatIsBoundNow
{
    Check(KeyboardPicture.Find("E") != null && KeyboardPicture.Find("LEFT SHIFT") != null);
    foreach (var name in new[] { "SPACE", "LEFT CONTROL", "TAB", "RETURN", "BACKSPACE", "ESC", "CAPS LOCK", "LMB", "RMB",
                 "MMB", "MOUSE", "UP ARROW", "1", "0", "RIGHT SHIFT", "LEFT ALT" })
        Check(KeyboardPicture.Find(name) != null, name);
    Check(KeyboardPicture.Find("KEYPAD 5") == null);
    var e = KeyboardPicture.Find("E")!.Value; var b = KeyboardPicture.Find("B")!.Value;
    var before = ControlsDrawing.Build(new[] { ("INTERACT", (IReadOnlyList<string>)new[] { "E" }) });
    var after = ControlsDrawing.Build(new[] { ("INTERACT", (IReadOnlyList<string>)new[] { "B" }) });
    Check(before.Callouts.Single().Key == e.Id && before.Lit.Contains("E"));
    Check(after.Callouts.Single().Key == b.Id && after.Lit.Contains("B") && !after.Lit.Contains("E"));
    Check(after.Callouts.Single().Text == "INTERACT  [B]");
}
// KeyboardPicture_OneNotePerKeyAndNoneOnTopOfAnother
{
    static (string, IReadOnlyList<string>) L(string label, params string[] keys) => (label, keys);
    var drawing = ControlsDrawing.Build(new[]
    {
        L("MOVE", "W", "A", "S", "D"), L("HELLO", "1"), L("AGGRO", "3"), L("PASSIVE", "3"), L("WAIT", "2"),
        L("INVENTORY", "Q"), L("INTERACT", "E"), L("CHANT", "F"), L("SWAP ITEM", "TAB"), L("THROW", "LMB"), L("AIM", "RMB"),
        L("SNEAK", "LEFT CONTROL"), L("RUN", "LEFT SHIFT"), L("CROUCH", "X"), L("JUMP", "SPACE"), L("HONK", "KEYPAD 5"),
    });
    Check(drawing.Callouts.Any(c => c.Text == "AGGRO / PASSIVE  [3]"));
    var move = drawing.Callouts.Single(c => c.Text.StartsWith("MOVE"));
    var s = KeyboardPicture.Find("S")!.Value;
    Check(move.Key == s.Id && move.Text == "MOVE  [W/A/S/D]");
    Check(new[] { "W", "A", "S", "D" }.All(drawing.Lit.Contains));
    Check(drawing.OffThePicture.SequenceEqual(new[] { "HONK  [KEYPAD 5]" }));
}
// Help_TheOutlineCopiesCarryNoColourOfTheirOwn
{
    var rendered = HelpText.Render("T", new[] { new HelpLine("F2", "text") });
    Check(rendered.Contains("<color=") && !HelpText.Plain(rendered).Contains("color"));
    Check(HelpText.Plain(rendered).Contains("<indent=32%>"));       // the layout stays the same
}

// KeyboardPicture_NoLineCrossesAnotherOrRunsOverANote_HoweverTheKeysAreBound
{
    static (string, IReadOnlyList<string>) L(string label, params string[] keys) => (label, keys);
    (string, IReadOnlyList<string>)[] Abe(string interact, string chant, string jump, string crouch, string run) => new[]
    {
        L("MOVE", "W", "A", "S", "D"), L("HELLO", "1"), L("AGGRO", "3"), L("PASSIVE", "3"), L("WAIT", "2"),
        L("INVENTORY", "Q"), L("INTERACT", interact), L("CHANT", chant), L("SWAP ITEM", "TAB"), L("THROW", "LMB"),
        L("AIM", "RMB"), L("SNEAK", "LEFT CONTROL"), L("RUN", run), L("CROUCH", crouch), L("JUMP", jump),
    };
    var variants = new[]
    {
        Abe("E", "F", "SPACE", "X", "LEFT SHIFT"),        // the game's own bindings
        Abe("B", "F", "SPACE", "X", "LEFT SHIFT"),
        Abe("E", "B", "SPACE", "C", "LEFT SHIFT"),
        Abe("P", "L", "M", "N", "RIGHT SHIFT"),           // everything over on the right
        Abe("R", "T", "Y", "G", "H"),                     // everything crowded in the middle
    };
    foreach (var actions in variants)
    {
        var drawing = ControlsDrawing.Build(actions);
        var calls = drawing.Callouts;
        var name = actions[6].Item2[0] + actions[7].Item2[0];
        Check(drawing.OffThePicture.Count == 0, name);
        for (var i = 0; i < calls.Count; i++)
        {
            var a = calls[i];
            // each line ends on its own key, short of the middle of the key where the letter is
            var cap = KeyboardPicture.Caps.Single(c => c.Id == a.Key);
            Check(a.End.X > cap.X && a.End.X < cap.X + cap.Width && a.End.Y > cap.Y && a.End.Y < cap.Y + cap.Height,
                name + " ends on " + a.Key);
            for (var j = 0; j < calls.Count; j++)
            {
                if (i == j) continue;
                var b = calls[j];
                Check(!Segments.Cross(a.Start, a.End, b.Start, b.End), $"{name}: {a.Text} crosses {b.Text}");
                Check(!Segments.EntersBox(a.Start, a.End, b.Note, ControlsDrawing.NoteWidth, ControlsDrawing.NoteHeight),
                    $"{name}: line of {a.Text} runs over {b.Text}");
                Check(Math.Abs(a.Note.X - b.Note.X) >= ControlsDrawing.NoteWidth - 0.01f
                    || Math.Abs(a.Note.Y - b.Note.Y) >= ControlsDrawing.NoteHeight - 0.01f, $"{name}: {a.Text} on {b.Text}");
            }
            Check(a.Note.X - ControlsDrawing.NoteWidth / 2 >= ControlsDrawing.Left - 0.01f
                && a.Note.X + ControlsDrawing.NoteWidth / 2 <= ControlsDrawing.Right + 0.01f, name + " inside");
        }
    }
    var usual = ControlsDrawing.Build(variants[0]);
    Check(usual.Callouts.Any(c => c.Text == "SNEAK  [CTRL]") && usual.Callouts.Any(c => c.Text == "RUN  [SHIFT]"));
}
// Gunner_TheGamesSideTestNeverAsksAnAimingDistantSligToTurn
{
    // the game turns an aiming slig when  aim.x * (facingRight ? 1 : -1) < 0
    foreach (var facingRight in new[] { true, false })
        foreach (var x in new[] { -1f, -0.02f, 0f, 0.02f, 1f })
        {
            var given = Gunner.AimAcrossThatKeepsFacing(x, facingRight);
            Check(!(given * (facingRight ? 1f : -1f) < 0f));
            Check(Math.Abs(given) == Math.Abs(x));      // only the side is changed, not how far
        }
}
// KeyboardPrompts_AnIconStandingAloneInARingGetsAShortNameThatFits
{
    static string Token(string name) => $"<sprite=\"InputButton\" name=\"{name}\">";
    Check(KeyboardPrompts.StandsAlone(Token("Face_Down")) && KeyboardPrompts.StandsAlone("<b> " + Token("Face_Left") + " </b>"));
    Check(!KeyboardPrompts.StandsAlone(Token("Face_Down") + " SELECT") && !KeyboardPrompts.StandsAlone("SELECT"));
    Check(KeyboardPrompts.Short("LEFT SHIFT") == "SHIFT" && KeyboardPrompts.Short("LEFT CONTROL") == "CTRL");
    Check(KeyboardPrompts.Short("RETURN") == "ENTER" && KeyboardPrompts.Short("E") == "E");
    Check(KeyboardPrompts.RingScale(1) == 0.85f);
    Check(KeyboardPrompts.RingScale(5) * 5 <= 2f && KeyboardPrompts.RingScale(5) >= 0.3f);
}
// MainMenu_TheLevelInfoAndTheHelpNeverMeet_HoweverTheMenuIsLaidOut
{
    // the entry centres as measured on the owner's 16:9 screen (shares of the height, from the bottom)
    var wide = new[] { 0.551f, 0.514f, 0.477f, 0.440f, 0.403f, 0.366f, 0.329f, 0.292f };
    // the same menu squeezed and stretched, as other shapes of screen and menu scales would lay it out
    foreach (var (scale, shift) in new[] { (1f, 0f), (0.8f, 0.1f), (1.2f, -0.12f), (0.6f, 0.2f) })
    {
        var entries = wide.Select(y => y * scale + shift).ToArray();
        var pitch = MenuLayout.Pitch(entries);
        Check(Math.Abs(pitch - 0.037f * scale) < 0.002f, $"pitch at {scale}");
        var helpTop = MenuLayout.HelpTop(entries, null);
        Check(helpTop < entries.Min() - pitch * 0.5f, $"help below the last entry at {scale}");
        var info = MenuLayout.InfoCentre(entries, null);
        Check(info > entries.Max() + pitch, $"info above the first entry at {scale}");
        Check(info > helpTop + pitch * 4);
        // if the info block cannot be moved, the help ends under it instead
        var stuck = MenuLayout.HelpTop(entries, entries.Min() - pitch * 3.5f);
        Check(stuck < entries.Min() - pitch * 3.5f, $"help under the unmoved info at {scale}");
    }
    // which texts are the info block: under the menu, on its side of the screen
    var shown = wide;
    Check(MenuLayout.IsUnderMenu(0.124f, 0.180f, shown) && MenuLayout.IsUnderMenu(0.194f, 0.153f, shown));
    Check(!MenuLayout.IsUnderMenu(0.125f, 0.292f, shown));    // QUIT
    Check(!MenuLayout.IsUnderMenu(0.94f, 0.038f, shown));     // the footer
    Check(!MenuLayout.IsUnderMenu(0.5f, 0.98f, shown));       // the mod's own list at the top
}
// Prompts_HoldBecomesPressOnlyWhereOneTapNowDoesIt
{
    Check(PromptWording.OneTap("HOLD TO CONTINUE") == "PRESS TO CONTINUE");
    Check(PromptWording.OneTap("Hold <b>[E]</b> to tie the Slig") == "Press <b>[E]</b> to tie the Slig");
    Check(PromptWording.OneTap("hold <sprite=\"InputButton\" name=\"Face_Left\"> to heal") ==
          "press <sprite=\"InputButton\" name=\"Face_Left\"> to heal");
    Check(PromptWording.OneTap("HOLD [SPACE] TO CLOSE") == "PRESS [SPACE] TO CLOSE");
    Check(PromptWording.OneTap("Hold E to pickpocket. Hold E to untie.") == "Press E to pickpocket. Press E to untie.");
    // levers and everything else that really needs holding stay as written
    Check(PromptWording.OneTap("Hold E to slow the pistons") == "Hold E to slow the pistons");
    Check(PromptWording.OneTap("Hold to talk to all") == "Hold to talk to all");
    Check(PromptWording.OneTap("Hold the lever. Press E to continue.") == "Hold the lever. Press E to continue.");
}

// OrbRules_TheOwnersNumbersOfThrownExplosives
{
    foreach (var (item, needed) in new[] { ("StunMine", 5), ("StunMinePlus", 2), ("Brewnade", 3), ("FizzyPop", 4),
                 ("FizzyPow", 2), ("StickyFizzyPow", 2) })
    {
        Check(OrbRules.IsThrownExplosive(item), item);
        var orb = new OrbDamage();
        for (var i = 1; i < needed; i++) Check(!orb.Add(OrbRules.ShareOf(item)), $"{item} {i} of {needed} is not enough");
        Check(orb.Add(OrbRules.ShareOf(item)), $"{item} number {needed} destroys it");
        Check(!orb.Add(OrbRules.ShareOf(item)), "destroyed only once");
    }
    // everything else does it no harm; the two bottles still break on it
    foreach (var item in new[] { "Rock", "BrewBottle", "WaterBottle", "Meat", "JawBreaker", "SmokeScreen", "Flare", "EmptyBottle" })
        Check(!OrbRules.IsThrownExplosive(item) && OrbRules.ShareOf(item) == 0f, item);
    Check(OrbRules.BreaksOnIt("BrewBottle") && OrbRules.BreaksOnIt("WaterBottle") && OrbRules.BreaksOnIt("StunMine"));
    Check(!OrbRules.BreaksOnIt("Rock") && !OrbRules.BreaksOnIt("StickyFizzyPow"));   // bounces; sticks
    Check(OrbRules.SetsItOnFire("Brewnade") && !OrbRules.SetsItOnFire("FizzyPop"));
}
// OrbRules_DifferentExplosivesAddUp_AndOneOtherBlastIsEnough
{
    var orb = new OrbDamage();
    Check(!orb.Add(OrbRules.ShareOf("FizzyPow")));       // half
    Check(!orb.Add(OrbRules.ShareOf("FizzyPop")));       // and a quarter
    Check(orb.Add(OrbRules.ShareOf("Brewnade")));        // and a third: more than the whole
    Check(new OrbDamage().Add(OrbRules.BlastShare));
}
// OrbRules_ThreeSecondsOfFlameAllTogether
{
    var orb = new OrbDamage();
    var flame = new FlameClock();
    var destroyedAt = -1f;
    var burned = 0f;
    const float frame = 0.02f;
    // 2 seconds of flames, a pause, then more; drops arrive every third frame while spraying
    for (var i = 0; i < 400 && destroyedAt < 0f; i++)
    {
        var time = i * frame;
        var spraying = time < 2f || time >= 4f;
        if (spraying && i % 3 == 0) flame.DropArrived(time);
        if (!flame.IsBurningAt(time)) continue;
        burned += frame;
        if (orb.Add(OrbRules.FlameShare(frame))) destroyedAt = time;
    }
    Check(destroyedAt > 4f, "not before the second spray");
    Check(burned > 2.9f && burned < 3.1f, $"burned {burned}");
}

// OrbRules_SteelTakesTwoMagazinesOfGunfire
{
    foreach (var magazine in new[] { 5, 12, 30, 50 })
    {
        var orb = new OrbDamage();
        for (var shot = 1; shot < magazine * 2; shot++)
            Check(!orb.Add(OrbRules.ShotShare(magazine)), $"magazine {magazine}: shot {shot}");
        Check(orb.Add(OrbRules.ShotShare(magazine)), $"magazine {magazine}: the last of two");
    }
    Check(OrbRules.ShotShare(0) == OrbRules.ShotShare(OrbRules.UsualMagazine));    // a gun that tells nothing
}
// MainMenu_TheLevelInfoStandsHalfWayBetweenTheTitleAndTheEntries
{
    var entries = new[] { 0.551f, 0.514f, 0.477f, 0.440f, 0.403f, 0.366f, 0.329f, 0.292f };
    var pitch = MenuLayout.Pitch(entries);
    var topOfEntries = entries.Max() + pitch / 2;
    // the title ends at 0.728 on the owner's screen; the block is two lines, about 0.045 tall
    var middle = MenuLayout.InfoCentre(entries, 0.728f);
    Check(Math.Abs(middle - (0.728f + topOfEntries) / 2) < 0.001f, $"middle {middle}");
    Check(middle + 0.025f < 0.728f && middle - 0.025f > topOfEntries);
    // the title moves, the block follows
    Check(MenuLayout.InfoCentre(entries, 0.75f) > middle);
    // no title found, or something that cannot be it: the usual distance, which is the same on this screen
    Check(Math.Abs(MenuLayout.InfoCentre(entries, null) - middle) < 0.004f);
    Check(MenuLayout.InfoCentre(entries, 0.99f) == MenuLayout.InfoCentre(entries, null));
    Check(MenuLayout.InfoCentre(entries, 0.56f) == MenuLayout.InfoCentre(entries, null));
}
// MainMenu_TheLevelInfoIsKnownByName_NotByWhatElseStandsThere
{
    foreach (var (group, name) in new[] { ("Level", "Label"), ("Level", "Data"), ("Badges", "Label"), ("Badges", "Data") })
        Check(MenuLayout.IsLevelInfo(group, name), group + "/" + name);
    Check(!MenuLayout.IsLevelInfo("text", "is brewing"));     // the loading screen's, taken along by mistake once
    Check(!MenuLayout.IsLevelInfo("text", "level name"));
    Check(!MenuLayout.IsLevelInfo("Level", "Title"));
}

// OrbRules_NothingBigOrFarOffIsTakenForPartOfAnOrb_SoThatNoFloorVanishesWithIt
{
    Check(OrbRules.IsPartOfOrb(away: 0.4f, halfSize: 0.8f));       // its body
    Check(OrbRules.IsPartOfOrb(away: 2f, halfSize: 0.3f));         // a knob, a small holder
    Check(!OrbRules.IsPartOfOrb(away: 0.5f, halfSize: 6f));        // a floor, even right under it
    Check(!OrbRules.IsPartOfOrb(away: 5f, halfSize: 0.3f));        // a lamp across the room
}

// OrbRules_OnlyThePossessedSligsGunHarmsAnOrb
{
    Check(OrbRules.GunfireHarms(firedBySlig: true, thatSligIsPossessed: true));
    Check(!OrbRules.GunfireHarms(true, false));     // a slig of its own mind, shooting at Abe
    Check(!OrbRules.GunfireHarms(false, false));    // any other gun
}
// OrbRules_WhatBreaksOnAnOrbLeavesNothingToFallBelow_AndStunMinesPopOnIt
{
    foreach (var item in new[] { "BrewBottle", "WaterBottle", "Brewnade" })
        Check(OrbRules.SwallowedByOrb(item), item);           // the game's own breaking would spill onto the floor
    foreach (var item in new[] { "Rock", "StunMine", "StunMinePlus", "FizzyPop", "FizzyPow", "StickyFizzyPow" })
        Check(!OrbRules.SwallowedByOrb(item), item);
    Check(OrbRules.PopsOnContact("StunMine") && OrbRules.PopsOnContact("StunMinePlus"));
    Check(!OrbRules.PopsOnContact("Rock") && !OrbRules.PopsOnContact("Brewnade"));
    // the fire is much smaller than the one it is a copy of, and the pop on the surface is tiny
    Check(OrbRules.FireSize > 0.2f && OrbRules.FireSize <= 0.4f);
    Check(OrbRules.PopSize > 0.1f && OrbRules.PopSize <= 0.35f);
}

// Sweep_TheGamesInvisibleSightBlockersAreNotWalls
{
    Check(MineRules.IsNoWall("Vision Blocker"));           // seen in the log: "blocked by Vision Blocker"
    Check(MineRules.IsNoWall("Vision Blocker (3)"));
    Check(!MineRules.IsNoWall("Mesh") && !MineRules.IsNoWall("GPI_LevelWall (35)"));
}
// Seen_AnOrbHangingBehindTheLaneIsHitByWhatFliesAcrossItOnScreen
{
    static System.Numerics.Vector3 V(float x, float y, float z) => new(x, y, z);
    // from the owner's log: the orb, and throws that flew 3.5 in front of it without ever counting
    var orb = V(-3294.6f, 82.3f, -54.5f);
    var camera = V(-3260f, 78f, -52f);
    var looking = V(-1f, 0f, 0f);
    var item = V(-3291.1f, 81.2f, -51.4f);
    Check(System.Numerics.Vector3.Distance(item, orb) > 3f);                 // in the world they never meet
    var seen = SeenOnScreen.AtDepthOf(camera, looking, orb, item);
    Check(seen != null);
    var (where, scale) = seen!.Value;
    Check(Math.Abs(where.X - item.X) < 0.001f);                               // brought to the depth of the throw
    // exactly on the camera's line to the orb: the same spot of the screen
    var toOrb = System.Numerics.Vector3.Normalize(orb - camera);
    Check(System.Numerics.Vector3.Distance(toOrb, System.Numerics.Vector3.Normalize(where - camera)) < 0.0001f);
    Check(scale < 1f && scale > 0.85f);                                      // it looks that much smaller there
    // a flight through that spot of the screen is a hit, one that passes beside it is not
    var radius = 1.06f * scale;
    Check(Sweep.Reaches(where + V(0, -2, 1), where + V(0, 2, -1), where, radius, out _, out _));
    Check(!Sweep.Reaches(where + V(0, -2, 4), where + V(0, 2, 4), where, radius, out _, out _));
    // things on another platform altogether are not brought together
    Check(SeenOnScreen.AtDepthOf(camera, looking, V(-3315f, 82f, -52f), item) == null);
    Check(SeenOnScreen.AtDepthOf(camera, looking, V(-3200f, 78f, -52f), item) == null);   // behind the camera
    // an orb standing at the throw's own depth stays where it is
    var level = SeenOnScreen.AtDepthOf(camera, looking, V(-3291.1f, 70f, -40f), item)!.Value;
    Check(System.Numerics.Vector3.Distance(level.Where, V(-3291.1f, 70f, -40f)) < 0.001f && level.Scale == 1f);
}

// OrbContacts_ARecycledObjectThrownAgainCountsAgain
{
    var contacts = new ContactMemory(1.5f);
    Check(contacts.First(thing: 7, target: 1, now: 10f));
    Check(!contacts.First(7, 1, 10.05f));          // the same flight, a frame later
    Check(contacts.First(7, 2, 10.05f));           // another orb is another matter
    // the owner's case: the rock breaks, the game hands the same object to the next throw at once
    contacts.Forget(7);
    Check(contacts.First(7, 1, 10.6f), "the next throw must count, however soon");
    Check(!contacts.First(7, 1, 10.65f));
    Check(contacts.First(7, 1, 13f));              // and without that, after the time is up
}
// OrbRules_AGreeterTakesMore
{
    foreach (var (item, needed) in new[] { ("FizzyPow", 4), ("StickyFizzyPow", 4), ("FizzyPop", 8), ("StunMine", 6),
                 ("StunMinePlus", 3), ("Brewnade", 6) })
    {
        var greeter = new OrbDamage();
        for (var i = 1; i < needed; i++) Check(!greeter.Add(OrbRules.ShareOf(item, greeter: true)), $"{item} {i}");
        Check(greeter.Add(OrbRules.ShareOf(item, true)), $"{item} number {needed}");
    }
    Check(OrbRules.ShareOf("FizzyPop") == 0.25f && OrbRules.ShareOf("Rock", true) == 0f);   // the zapper is as before
    // flames: a zapper three seconds, a Greeter a whole tank (here 100 units burnt at 8 a second)
    var tank = OrbRules.TankSeconds(100f, 8f);
    Check(Math.Abs(tank - 12.5f) < 0.001f);
    Check(OrbRules.TankSeconds(0f, 8f) == OrbRules.UsualTankSeconds && OrbRules.TankSeconds(100f, 0f) == OrbRules.UsualTankSeconds);
    var burning = new OrbDamage();
    var seconds = 0f;
    while (!burning.Add(OrbRules.GreeterFlameShare(0.02f, tank)) && seconds < 20f) seconds += 0.02f;
    // just short of the whole tank, since the first and last drops are partly lost
    Check(seconds > tank * 0.9f && seconds <= tank, $"greeter burnt {seconds} of {tank}");
}
// Items_StacksGoFromTenToNinetyNine
{
    Check(ItemRules.StackLimit(10, unique: false, unlimited: false) == 99);
    Check(ItemRules.StackLimit(5, false, false) == 99);
    Check(ItemRules.StackLimit(1, false, false) == 1);        // there is only ever one of these
    Check(ItemRules.StackLimit(10, true, false) == 10);       // unique things stay as they are
    Check(ItemRules.StackLimit(10, false, true) == 10);
    Check(ItemRules.StackLimit(500, false, false) == 500);    // already more
}
// Items_WhatTheLevelStartTookAwayComesBack_ButNeverMoreThanWasThere
{
    var before = new Dictionary<string, int> { ["Rock"] = 40, ["FizzyPop"] = 3, ["KeyA"] = 1, ["Quarma"] = 5, ["Meat"] = 0 };
    var after = new Dictionary<string, int> { ["Rock"] = 5, ["FizzyPop"] = 10, ["WaterBottle"] = 2 };
    var back = ItemRules.ToGiveBack(before, name => after.GetValueOrDefault(name));
    Check(back.Count == 1 && back["Rock"] == 35);             // the level gave more fizzy pops: kept, not added up
    Check(!ItemRules.Carries("KeyA") && !ItemRules.Carries("KeyI") && !ItemRules.Carries("Quarma"));
    Check(ItemRules.Carries("Rock") && ItemRules.Carries("FlameThrower"));
    // kept on disk between a finished level and the next one
    var read = ItemRules.Parse(ItemRules.Write(before));
    Check(read.Count == 2 && read["Rock"] == 40 && read["FizzyPop"] == 3);   // only what carries, and is there
    Check(ItemRules.Parse("rubbish\nRock=x\n=4\nMeat=-1\nTinCan=2").Single().Key == "TinCan");
}
// Help_ListsTheItemSwitch
{
    var on = new ModStatus(1f, false, true, true, true, true);
    Check(HelpText.Lines(true, true, true, true, on, items: true).Any(l => l.Key == "F5" && l.Text == "99 per stack, keep items: ON"));
    Check(!HelpText.Lines(true, true, true, true, on).Any(l => l.Key == "F5"));
    Check(HudText.Active(on).Contains("99 STACKS, ITEMS KEPT"));
    Check(!HudText.Active(on with { KeepItems = false }).Contains("99 STACKS, ITEMS KEPT"));
}

// Brew_CoatsAnOrb_AFlareThenSetsItAlight_AndAMinuteLaterItBlowsUp
{
    var brew = new BrewCoat();
    Check(!brew.Strike("Flare", now: 5f) && !brew.Burning);      // a flare on a clean orb does nothing
    Check(!brew.Coated);
    Check(!brew.Strike("BrewBottle", 10f));                      // coats it, does not light it
    Check(brew.Coated && !brew.Burning && !brew.BlowsUp(500f));  // and sticky it stays
    Check(!brew.Strike("Rock", 11f) && !brew.Strike("WaterBottle", 12f));
    Check(brew.Strike("Flare", 20f));                            // now it catches fire
    Check(brew.Burning);
    Check(!brew.Strike("Flare", 30f));                           // already alight: the minute does not start again
    Check(!brew.BlowsUp(20f + OrbRules.BrewBurnSeconds - 0.1f));
    Check(brew.BlowsUp(20f + OrbRules.BrewBurnSeconds));
    Check(OrbRules.BrewBurnSeconds == 60f);
}
// EffectCopy_ABurstKeepsParticlesOnly
{
    // what is animated by the removed scripts would stay as it starts: lamps as a red glow, flash sheets as a white film
    Check(EffectParts.Keep("ParticleSystem", lasting: false) && EffectParts.Keep("ParticleSystemRenderer", false));
    Check(EffectParts.Keep("Transform", false));
    Check(!EffectParts.Keep("Light", false) && !EffectParts.Keep("MeshRenderer", false) && !EffectParts.Keep("MeshFilter", false));
    Check(EffectParts.Keep("Light", true) && EffectParts.Keep("MeshRenderer", true));     // a lasting fire keeps them
    Check(!EffectParts.Keep("Explosion", true) && !EffectParts.Keep("SphereCollider", false));
}

// Shape_AThrowStrikesAGreeterWhereItIsSeen_NotAMetreOrTwoShortOfIt
{
    static System.Numerics.Vector3 V(float x, float y, float z) => new(x, y, z);
    // an upright body part: 0.8 wide, 2.4 tall, 0.8 deep
    var centre = V(0, 0, 0); var half = V(0.4f, 1.2f, 0.4f);
    var margin = MeshShape.ThrownSize;
    Check(margin <= 0.2f);
    // straight at its side: the throw stops at the surface, not before
    var hit = MeshShape.Meets(V(-5, 0, 0), V(5, 0, 0), centre, half, margin);
    Check(hit != null);
    Check(Math.Abs(hit!.Value.Entry.X - -(0.4f + margin)) < 0.001f, $"entry {hit.Value.Entry}");
    Check(hit.Value.Normal.X < -0.99f);                                  // it bounces back the way it came
    // high up the tall part still hits, because the shape is tall
    Check(MeshShape.Meets(V(-5, 1.0f, 0), V(5, 1.0f, 0), centre, half, margin) != null);
    // a metre beside it, where the old single big ball still caught it, nothing happens
    Check(MeshShape.Meets(V(-5, 0, 1.0f), V(5, 0, 1.0f), centre, half, margin) == null);
    Check(MeshShape.Meets(V(-5, 1.7f, 0), V(5, 1.7f, 0), centre, half, margin) == null);
    // a ball-shaped part is a ball
    var ball = MeshShape.Meets(V(-5, 0, 0), V(5, 0, 0), centre, V(0.6f, 0.6f, 0.6f), margin)!.Value;
    Check(Math.Abs(ball.Entry.Length() - (0.6f + margin)) < 0.001f);
    // a sheet with no thickness can still be struck
    Check(MeshShape.Meets(V(-5, 0, 0), V(5, 0, 0), centre, V(0f, 0.5f, 0.5f), margin) != null);
    // resting inside counts, with a direction to be pushed out
    var inside = MeshShape.Meets(centre, centre, centre, half, margin);
    Check(inside != null && inside.Value.Normal.Length() > 0.9f);
}

// Shape_OnlySolidPiecesCount_NotTheLightOrTheShadow
{
    // the pieces of the owner's Greeters, as logged
    Check(OrbRules.IsSolidPiece("Cube", 1.50f, 1.63f, 1.63f));                   // the orb
    Check(OrbRules.IsSolidPiece("Greeters_Rig:geo_Greeter", 1.27f, 3.14f, 1.68f)); // the body
    Check(OrbRules.IsSolidPiece("Cylinder", 0.26f, 0.29f, 0.27f));
    Check(!OrbRules.IsSolidPiece("Cube", 3.00f, 3.00f, 0.37f));                  // the light sheet: it was a wall
    Check(!OrbRules.IsSolidPiece("Cube", 3.00f, 2.95f, 0.77f));
    Check(!OrbRules.IsSolidPiece("Cube", 0.10f, 3.00f, 3.00f));
    Check(!OrbRules.IsSolidPiece("CheapBlob", 1.00f, 0.34f, 0.94f));             // the blob of a shadow
    Check(!OrbRules.IsSolidPiece("Zapper [code ref, leave as first child]", 0f, 0f, 0f));
    Check(MeshShape.ThrownSize <= 0.08f);                                        // contact where it is seen
}
// Sweep_AShotIsAPointAndMeetsTheSurfaceItself
{
    static System.Numerics.Vector3 V(float x, float y, float z) => new(x, y, z);
    var shot = MeshShape.Meets(V(-5, 0, 0), V(5, 0, 0), V(0, 0, 0), V(0.5f, 1, 0.5f), MeshShape.ShotSize)!.Value;
    Check(Math.Abs(shot.Entry.X - -(0.5f + MeshShape.ShotSize)) < 0.001f && MeshShape.ShotSize < MeshShape.ThrownSize);
}

// Greeter_BurnsForAMinuteFromAnySource_ThenBlowsUp
{
    var clock = new FireClock();
    Check(!clock.Add(burning: false, seconds: 30f));                   // not alight: nothing counts
    Check(!clock.Add(true, 40f));
    Check(!clock.Add(false, 100f));                                    // put out for a while
    Check(!clock.Add(true, 19f));                                      // 59 s in all
    Check(clock.Add(true, 1.5f));                                      // the minute is full
    Check(!clock.Add(true, 5f));                                       // and it only blows up once
    clock.Reset();
    Check(!clock.Add(true, 59f) && clock.Add(true, 1f));               // a restored checkpoint starts over
}
// OrbRules_TheGamesOwnCollisionOnAGreeterIsTakenOverFor
{
    foreach (var item in new[] { "StunMine", "StunMinePlus", "Brewnade", "FizzyPop", "FizzyPow", "StickyFizzyPow",
                 "BrewBottle", "WaterBottle", "Flare" })
        Check(OrbRules.NeedsTheModsHandling(item), item);
    foreach (var item in new[] { "Rock", "SmokeScreen", "BouncyBreaker", "JawBreaker" })
        Check(!OrbRules.NeedsTheModsHandling(item), item);        // the game's own bounce is just right
}

// Mines_FlamesAndAllSligShotsSetThemOff
{
    Check(MineRules.FlameSetsOffMines("Fire") && MineRules.FlameSetsOffMines("AbeFlameThrower"));   // sligs' and Abe's flames
    Check(MineRules.FlameSetsOffMines("Brew", onFire: true) && MineRules.FlameSetsOffMines("Water", true));   // any burning drop
    Check(!MineRules.FlameSetsOffMines("Brew", onFire: false));
    Check(!MineRules.FlameSetsOffMines("Water") && !MineRules.FlameSetsOffMines("Foam") && !MineRules.FlameSetsOffMines("Brew"));
    Check(MineRules.LongestFlightPerFrame >= 100f);          // the fastest bullets cover over thirty units in a frame
}

// Mines_SmokeBombsAreNotBrokenInTheBlast_ButBounceAwayAndSmokeLater
{
    Check(MineRules.ReleasesSmoke("SmokeScreen") && MineRules.ReleasesSmoke("SmokeScreenKnockout"));
    Check(!MineRules.ReleasesSmoke("Rock") && !MineRules.ReleasesSmoke("Flare"));
    Check(MineRules.MineKinds.SetEquals(new[] { "FlyingMine", "ProximityMine", "TimedMine", "ToggleMine" }));
    Check(MineRules.IsOnTheGround("ToggleMine") && MineRules.IsOnTheGround("ProximityMine") && !MineRules.IsOnTheGround("FlyingMine"));
}

// Mines_SixSecondsOfFoamFreezeAGroundMine_ForHalfAMinute
{
    var foam = new FoamClock();
    var frozenAt = -1f;
    const float frame = 0.02f;
    // 4 seconds of foam, a pause, then more; drops arrive every third frame while spraying
    for (var i = 0; i < 600 && frozenAt < 0f; i++)
    {
        var time = i * frame;
        var spraying = time < 4f || time >= 6f;
        if (spraying && i % 3 == 0) foam.DropArrived(time);
        if (foam.Add(time, frame)) frozenAt = time;
    }
    Check(frozenAt > 6f, "not before the second spray");
    Check(foam.Sprayed > 5.9f && foam.Sprayed < 6.3f, $"sprayed {foam.Sprayed}");
    Check(MineRules.FrozenSeconds == 30f && MineRules.FoamSeconds == 6f);
    Check(!foam.Add(100f, frame) && !foam.Frozen(frozenAt + 29f) == false);      // frozen for half a minute
    Check(foam.Frozen(frozenAt + 29.9f) && !foam.Frozen(frozenAt + 30.1f));
    foam.Reset();
    Check(!foam.Frozen(frozenAt + 1f) && foam.Sprayed == 0f);
}

// Blast_ThingsThatNeedToSurviveItAreHeldFor_ASecondAndAHalf_WithinReach
{
    static System.Numerics.Vector3 V(float x, float y, float z) => new(x, y, z);
    var blasts = new BlastWindow();
    Check(!blasts.Active(V(0, 0, 0), 5f));                           // no blast yet
    blasts.Record(V(0, 0, 0), now: 10f);
    Check(blasts.Active(V(3, 0, 0), 10.1f));
    Check(blasts.Active(V(0, 0, BlastWindow.Reach - 0.1f), 10.4f));
    Check(!blasts.Active(V(BlastWindow.Reach + 0.5f, 0, 0), 10.5f)); // out of reach
    Check(!blasts.Active(V(3, 0, 0), 10f + BlastWindow.Seconds + 0.05f));   // over
    blasts.Record(V(50, 0, 0), 20f);
    Check(blasts.Active(V(50, 1, 0), 20.5f) && !blasts.Active(V(3, 0, 0), 20.5f));
    Check(BlastWindow.Seconds >= 0.3f && BlastWindow.Seconds <= 0.8f);   // the smoke must not seem late
}
// Mines_OpenFireOnTheGroundSetsThemOff
{
    Check(MineRules.FireOnGroundSetsOff(onFire: true, frozen: false));
    Check(!MineRules.FireOnGroundSetsOff(false, false) && !MineRules.FireOnGroundSetsOff(true, true));
}

// Mines_FireIsAskedAboutOnTheFloorUnderAndBesideTheMine
{
    static System.Numerics.Vector3 V(float x, float y, float z) => new(x, y, z);
    var floor = V(10, 5, 20);
    var spots = MineRules.FireSpots(floor);
    Check(spots.Count == 9 && spots.Distinct().Count() == 9);
    Check(spots.Contains(floor + V(0, MineRules.OffTheFloor, 0)));                      // right under it
    Check(spots.All(spot => spot.Y > floor.Y && spot.Y < floor.Y + 0.5f));              // just above the surface, not below it
    Check(spots.All(spot => Math.Abs(spot.X - floor.X) <= 1.9f && Math.Abs(spot.Z - floor.Z) <= 1.9f));
    Check(spots.Any(spot => spot.X > floor.X + 0.5f) && spots.Any(spot => spot.X < floor.X - 0.5f)
          && spots.Any(spot => spot.Z > floor.Z + 0.5f) && spots.Any(spot => spot.Z < floor.Z - 0.5f));   // both lanes
}

// Mines_FlamesAreRecognisedByName
{
    Check(MineRules.IsFlameName("FX_Fire_Floor(Clone)") && MineRules.IsFlameName("Flame_Wave") && MineRules.IsFlameName("BurnableFire"));
    Check(!MineRules.IsFlameName("FX_Explosion_IED(Clone)") && !MineRules.IsFlameName("Foam") && !MineRules.IsFlameName("Firefly"));
    Check(!MineRules.IsFlameName("ExoddusMod orb fire") && !MineRules.IsFlameName("Extinguisher_Fire_Out"));
    Check(MineRules.FlamesReach(0.5f) && !MineRules.FlamesReach(MineRules.FlameReach + 0.5f));
}
// Effects_FlashPartsAreLeftOutOfBursts
{
    Check(EffectParts.IsFlash("FX_Flash_Bright") && EffectParts.IsFlash("screen_glow") && EffectParts.IsFlash("LensFlare"));
    Check(!EffectParts.IsFlash("Sparks") && !EffectParts.IsFlash("Smoke_Puff"));
}



// Natural expiry fades smoothly; taking control keeps the existing appearance age.
{
    Check(GasWisp.Visibility(0f, 20f, false) == 0f);
    Check(GasWisp.Visibility(0.225f, 19f, false) > 0.49f && GasWisp.Visibility(0.225f, 19f, false) < 0.51f);
    Check(GasWisp.Visibility(1f, 19f, false) == 1f);
    Check(GasWisp.Visibility(19.55f, 0.45f, false) > 0.49f && GasWisp.Visibility(19.55f, 0.45f, false) < 0.51f);
    Check(GasWisp.Visibility(20f, 0f, false) == 0f);
    Check(GasWisp.Visibility(5f, 0f, true) == 1f);
    for (var t = 0f; t <= 20f; t += 0.01f)
    {
        var a = GasWisp.Visibility(t, 20f-t, false);
        var b = GasWisp.Visibility(t+0.01f, 20f-t-0.01f, false);
        Check(a >= 0f && a <= 1f && Math.Abs(a-b) < 0.035f);
    }
}

// A playing empty/hidden weapon effect must not make approaching a disarmable mine lethal.
{
    Check(!MineRules.IsLiveWorldFlame(true, 0, true, false));
    Check(!MineRules.IsLiveWorldFlame(true, 20, false, false));
    Check(!MineRules.IsLiveWorldFlame(true, 20, true, true));
    Check(!MineRules.IsLiveWorldFlame(false, 20, true, false));
    Check(MineRules.IsLiveWorldFlame(true, 20, true, false));
    Check(!MineRules.IsFlameName("SharpMuzzleFire"));
    Check(!MineRules.FlamesReach(1.5f) && !MineRules.FlamesReach(2.2f));
    Check(MineRules.FlamesReach(0.25f));
}

// The cloud moves onto a curved lane's depth centre without changing altitude or along-lane position.
{
    var p = new System.Numerics.Vector3(5f, 7f, 3f);
    var c = GasMotion.CentreOnPath(p, new System.Numerics.Vector3(4f, 0f, 0f), System.Numerics.Vector3.UnitX);
    Check(c == new System.Numerics.Vector3(5f, 7f, 0f));
    var tangent = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(1f, 0f, 1f));
    var middle = new System.Numerics.Vector3(1f, 2f, -1f);
    c = GasMotion.CentreOnPath(p, middle, tangent);
    Check(Math.Abs(c.Y-p.Y) < 0.0001f);
    Check(Math.Abs(System.Numerics.Vector3.Dot(c-p, tangent)) < 0.0001f);
    var normal = System.Numerics.Vector3.Cross(System.Numerics.Vector3.UnitY,tangent);
    Check(Math.Abs(System.Numerics.Vector3.Dot(c-middle,normal)) < 0.0001f);
    Check(GasMotion.CentreOnPath(c,middle,tangent) == c);
    Check(GasMotion.CentreOnPath(p,middle,System.Numerics.Vector3.Zero) == p);
}

// Gas victims only complain after a real knockdown, once, and never after death or timeout.
{
    var r = new GasRecovery();
    Check(!r.Step(1f,true,false,true));
    Check(!r.Step(0.1f,true,true,true));
    Check(!r.Step(0.1f,true,false,true));
    Check(r.Step(0.11f,true,false,true));
    Check(!r.Step(1f,true,false,true) && r.Finished);
    r = new GasRecovery(); r.Step(0f,true,true,true);
    Check(!r.Step(1f,false,false,true) && r.Finished);
    r = new GasRecovery(); Check(!r.Step(46f,true,false,true) && r.Finished);
    r = new GasRecovery(); r.Step(0f,true,true,true); r.Step(0.15f,true,false,true);
    Check(!r.Step(0.1f,true,true,true));
    Check(!r.Step(0.1f,true,false,true));
    Check(r.Step(0.11f,true,false,true));
}

// Move laughter one second before the native transition, without preceding the fart cue.
{
    Check(Math.Abs(GasLaughTiming.Start(2.4f)-1.4f) < 0.0001f);
    Check(Math.Abs(GasLaughTiming.Start(1.7f)-0.7f) < 0.0001f);
    Check(GasLaughTiming.Start(0.5f) >= 0.22f);
}

// Movement diagnostics measure a real arc, ignore teleports, and stay quiet while idle.
{
    var trace = new MovementTrace();
    MovementFrame F(double t, float x, float y, bool ground, bool held = false, bool pressed = false, int state = 0)
        => new(t, new System.Numerics.Vector3(x,y,0), state, ground, held, pressed, 0.1f, 0.1f);
    Check(trace.Step(F(0,0,0,true)) == MovementEvent.Start);
    Check(trace.Step(F(0.1,0,0,true,true,true)).HasFlag(MovementEvent.Input));
    Check(trace.Step(F(0.2,0.5f,1,true,true)) == MovementEvent.None);
    Check(trace.Step(F(0.3,1,2,false,true,false,1)).HasFlag(MovementEvent.Takeoff));
    trace.Step(F(0.4,1.5f,3,false));
    Check(Math.Abs(trace.Height - 2f) < 0.001f);
    Check(Math.Abs(trace.Velocity.X - 5f) < 0.001f && Math.Abs(trace.Velocity.Y - 10f) < 0.001f);
    var landing = trace.Step(F(0.6,2,1,true));
    Check(landing.HasFlag(MovementEvent.Landing));
    Check(Math.Abs(trace.Distance - 1.5f) < 0.001f && Math.Abs(trace.AirSeconds - 0.4) < 0.001);
    Check(trace.Step(F(0.7,100,20,false)) == MovementEvent.Discontinuity);
    Check(trace.Height == 0f && trace.AirSeconds == 0 && trace.Velocity == System.Numerics.Vector3.Zero);
    trace.Reset(); trace.Step(F(0,0,0,true));
    Check(trace.Step(F(0.1,0,0,true)) == MovementEvent.None);
    Check(trace.Step(F(10,0,0,true)) == MovementEvent.SlowFrame);
    trace.Reset(); trace.Step(F(0,0,0,true));
    var lines = 0;
    for (var i=1;i<=600;i++)
        if(trace.Step(new MovementFrame(i/60.0,new System.Numerics.Vector3(i/60f,0,0),0,true,false,false,1f/60,1f/60)) != MovementEvent.None) lines++;
    Check(lines <= 20);
}

// Menu help advertises walking only when the feature and background possession are installed.
{
    var status = new ModStatus(1f, false, true, true, true);
    Check(HelpText.Lines(false,false,false,true,status,backgroundWalk:true).Any(x=>x.Key == "A / D"));
    Check(!HelpText.Lines(false,false,false,true,status,backgroundWalk:false).Any(x=>x.Key == "A / D"));
    Check(!HelpText.Lines(false,false,false,false,status,backgroundWalk:true).Any(x=>x.Key == "A / D"));
}

// A deliberate own-floor IgnoreCollision pair is valid only while native path locking supplies support.
{
    Check(PlatformWalk.CollisionSupport(true,false,true,true));
    Check(!PlatformWalk.CollisionSupport(true,false,true,false));
    Check(PlatformWalk.CollisionSupport(true,false,false,false));
    Check(PlatformWalk.CollisionSupport(true,true,true,true));
    Check(PlatformWalk.Supported(PlatformWalk.CollisionSupport(true,true,true,true), false, -0.060f, 1f));
    Check(!PlatformWalk.CollisionSupport(true,true,true,false));
    Check(PlatformWalk.CollisionSupport(true,true,false,true));
    Check(!PlatformWalk.CollisionSupport(true,true,false,false));
    Check(!PlatformWalk.CollisionSupport(false,false,true,true));
    Check(PlatformWalk.CollisionSupport(false,false,false,true));
    Check(PlatformWalk.CollisionSupport(false,false,false,false));
    Check(!PlatformWalk.CollisionSupport(false,true,false,true));
}

// Background walking needs contiguous, physical support and a complete survey.
{
    Check(!PlatformWalk.Qualifies(0.35f, 0.35f));
    Check(PlatformWalk.Qualifies(0f, 3.15f));
    Check(!PlatformWalk.Qualifies(float.NaN, 10f));
    Check(!PlatformWalk.Qualifies(-1f, 10f));
    Check(PlatformWalk.Supported(true,false,0.1f,1f));
    Check(!PlatformWalk.Supported(true,true,0f,1f));
    Check(!PlatformWalk.Supported(false,false,0f,1f));
    Check(!PlatformWalk.Supported(true,false,-0.5f,1f));
    Check(!PlatformWalk.Supported(true,false,0f,0.5f));
    Check(!PlatformWalk.Supported(true,false,float.NaN,1f));
    Check(PlatformWalk.Inside(0.5f,0f,1f) && !PlatformWalk.Inside(1.01f,0f,1f));
    Check(!PlatformWalk.Inside(float.NaN,0f,1f));
    Check(PlatformWalk.Samples(0.7f) >= 4 && PlatformWalk.Samples(2f) == 0);
    Check(PlatformWalk.Samples(float.NaN) == 0);
    Check(PlatformWalk.NativeLocomotion(true,true,true,false));
    Check(!PlatformWalk.NativeLocomotion(true,true,true,true));
    Check(!PlatformWalk.NativeLocomotion(false,true,true,false));
    Check(!PlatformWalk.NativeLocomotion(true,false,true,false));
    var longPlatform = new PlatformSurvey(40f); var probes = 0;
    while(!longPlatform.Complete && probes++ < 1000) longPlatform.Observe(true);
    Check(longPlatform.Walkable && probes < 240 && longPlatform.Ahead <= 40f && longPlatform.Behind <= 40f);
    var shortPlatform = new PlatformSurvey(40f);
    for (var i=0;!shortPlatform.Complete && i<1000;i++) shortPlatform.Observe(Math.Abs(shortPlatform.NextOffset) < 0.6f);
    Check(shortPlatform.Complete && !shortPlatform.Walkable);
    var oneSide = new PlatformSurvey(4f);
    while(!oneSide.Complete) oneSide.Observe(oneSide.NextOffset >= 0f);
    Check(oneSide.Walkable && oneSide.Behind == 0f && oneSide.Ahead <= 4f);
    var gap = new PlatformSurvey(40f); var sawBeyondGap=false;
    while(!gap.Complete)
    {
        var d=gap.NextOffset; if(d>1.8f) sawBeyondGap=true;
        gap.Observe(d>=0f && (d<1.6f || d>3f));
    }
    Check(!sawBeyondGap && !gap.Walkable);
    var invalid = new PlatformSurvey(40f); invalid.Observe(false);
    Check(invalid.Complete && !invalid.Walkable);
    var partial = new PlatformSurvey(40f); partial.Observe(true);
    for(var i=0;i<20;i++) partial.Observe(true);
    Check(!partial.Walkable); // discovering long ground on both sides is not enough until survey completes
}

// Walk_ALiftIsTheSamePlatform_AnythingElseThatMovesIsNot
{
    Check(PlatformWalk.SamePlatform(0f, 0f, 0f, 0f, 0f));
    Check(PlatformWalk.SamePlatform(0f, -4.47f, 0f, 0f, 0f));          // the log: only the height goes up and down
    Check(PlatformWalk.SamePlatform(0.001f, 8f, 0.001f, 0.05f, 0f));
    Check(!PlatformWalk.SamePlatform(0.1f, 0f, 0f, 0f, 0f) && !PlatformWalk.SamePlatform(0f, 0f, -0.1f, 0f, 0f));
    Check(!PlatformWalk.SamePlatform(0f, 1f, 0f, 2f, 0f) && !PlatformWalk.SamePlatform(0f, 0f, 0f, 0f, 0.1f));
    Check(!PlatformWalk.SamePlatform(0f, float.NaN, 0f, 0f, 0f));
}

// Possession_ASligJustOutsideThePictureIsStillReachable_OnlyWhenNoneIsOnIt
{
    var abe = new ScreenPoint(0.5f, 0.4f, 12f);
    var above = new ScreenPoint(0.3f, 1.2f, 22f);
    var farBelow = new ScreenPoint(0.5f, -1.5f, 27f);
    var behind = new ScreenPoint(0.5f, 0.5f, -3f);
    var all = new[] { above, farBelow, behind };
    Check(TargetChoice.Order(abe, all, 16f / 9f).Count == 0);
    Check(TargetChoice.Reachable(abe, all, 16f / 9f).SequenceEqual(new[] { 0 }));
    var onScreen = new ScreenPoint(0.9f, 0.9f, 22f);
    Check(TargetChoice.Reachable(abe, new[] { above, onScreen }, 16f / 9f).SequenceEqual(new[] { 1 }));
}

// CameraFocus_ZoomsInGentlyAndComesBack
{
    var amount = 0f;
    for (var i = 0; i < 120; i++) amount = CameraFocus.Step(amount, true, 1f / 60f);
    Check(amount > 0.99f && amount <= 1f);
    Check(CameraFocus.Step(0f, true, 1f / 60f) < 0.1f);          // no jump on the first frame
    Check(CameraFocus.Step(amount, false, 1f / 60f) < amount);
    Check(CameraFocus.Step(0.5f, true, 0f) == 0.5f);
    Check(Math.Abs(CameraFocus.FieldOfView(40f, 0f) - 40f) < 0.001f);
    var zoomed = CameraFocus.FieldOfView(40f, 1f);
    Check(zoomed < 32f && zoomed > 22f);
}

Console.WriteLine(failures == 0 ? "OK" : $"{failures} check(s) failed");
return failures == 0 ? 0 : 1;
