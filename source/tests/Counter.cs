// The count: once ever and once a day, never when it is switched off, and again later when it did not work.
using System;
using System.Collections.Generic;
using System.IO;

static class CounterTests {
    public static void Run() {
        string home = Core.Home, dir = Path.Combine(Path.GetTempPath(), "gravel count " + Guid.NewGuid().ToString("N")); var got = new List<string>(); var day = new DateTime(2026, 12, 29);
        try {
            Core.Home = dir; Counter.Run(day, got.Add); RunTests.Ok("First day: both", string.Join(" ", got.ToArray()) == Counter.Once + " " + Counter.Daily); got.Clear(); Counter.Run(day, got.Add); RunTests.Ok("The same day again: nothing", got.Count == 0);
            Counter.Run(day.AddDays(1), got.Add); RunTests.Ok("The next day: only the daily one", got.Count == 1 && got[0] == Counter.Daily); got.Clear();
            bool failed = false; try { Counter.Run(day.AddDays(2), f => { throw new IOException(); }); } catch (IOException) { failed = true; } Counter.Run(day.AddDays(2), got.Add); RunTests.Ok("No internet: tried again, not counted before", failed && got.Count == 1); got.Clear();
            string kept = File.ReadAllText(Path.Combine(dir, "counted.txt")); RunTests.Ok("Only a word and a day are kept", kept == "once\n2026-12-31\n"); File.WriteAllText(Path.Combine(dir, "counted.txt"), "\0rubbish"); Counter.Run(day, got.Add); RunTests.Ok("A damaged file does no harm", got.Count == 2);
            var was = new Dictionary<string, string>(Core.Set); Core.Set["count me"] = "false"; Core.Set["check on startup"] = "true"; bool off = !Counter.On; Core.Set["count me"] = "true"; bool on = Counter.On; Core.Set["check on startup"] = "false"; RunTests.Ok("Switched off means off", off && on && !Counter.On); Core.Set.Clear(); foreach (var x in was) Core.Set[x.Key] = x.Value;
        } finally { Core.Home = home; try { Directory.Delete(dir, true); } catch { } }
    }
}
