// The launch button: what it says, and that a game that never starts gives the button back.
using System;

static class LaunchTests {
    public static void Run() {
        var l = new LaunchState(); var t = new DateTime(2026, 1, 1);
        RunTests.Ok("Before a click it can be clicked", l.Now(false, t) == LaunchState.Ready);
        l.Press(t); RunTests.Ok("After a click it says so", l.Now(false, t) == LaunchState.Starting && l.Now(false, t.AddSeconds(59)) == LaunchState.Starting);
        RunTests.Ok("The game is there", l.Now(true, t.AddSeconds(20)) == LaunchState.Open);
        RunTests.Ok("The game was closed: it can be clicked again", l.Now(false, t.AddSeconds(30)) == LaunchState.Ready);
        l.Press(t); RunTests.Ok("It never started", l.Now(false, t.AddSeconds(60)) == LaunchState.Late); l.Clear(); RunTests.Ok("...and it can be clicked again", l.Now(false, t.AddSeconds(61)) == LaunchState.Ready);
        l.Press(t); RunTests.Ok("The clock was put back", l.Now(false, t.AddHours(-1)) == LaunchState.Late);
        RunTests.Ok("Started without this app", new LaunchState().Now(true, t) == LaunchState.Open);
    }
}
