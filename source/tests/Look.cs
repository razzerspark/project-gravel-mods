// CUSTOMISE MY DASHBOARD: what is picked in the app, as the phone gets it, and that the app and the page know the same readings.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

static class LookTests {
    public static void Run() {
        Action<string, bool> ok = (n, v) => RunTests.Ok("Look: " + n, v); string home = Core.Home; Core.Home = Path.Combine(Path.GetTempPath(), "gravel look " + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(Core.Home); try {
            DashLook.Forget(); ok("nothing picked: the phone keeps its own", DashLook.No == 0 && !DashLook.Shows("map") && DashLook.Shows("gradeGroup")); DashLook.Pick(new[] { "map" }); long one = DashLook.No; ok("just the map", one > 0 && DashLook.Json().Contains("\"on\":[\"map\"]")); DashLook.Switch(new[] { "speed", "rpm" }, true); ok("each change has a higher number", DashLook.No > one);
            DashLook.Lead("zone"); ok("first, and what it needs", DashLook.First == "zone" && DashLook.Shows("zone") && DashLook.Shows("bar")); DashLook.Switch(new[] { "zone" }, false); ok("switched off is not first", DashLook.First == ""); DashLook.Sized("Big"); DashLook.Lead("speed"); string was = DashLook.Json(); DashLook.Forget(); ok("kept", DashLook.Json() == was && was.Contains("\"size\":\"Big\"") && was.Contains("\"first\":\"speed\""));
            File.WriteAllText(Path.Combine(Core.Home, "look.txt"), "rubbish\nx\n"); DashLook.Forget(); ok("a broken file is as none", DashLook.No == 0 && DashLook.Size == "Normal"); foreach (var p in DashLook.Picks) ok("quick pick " + p.Key, p.Value.All(k => DashLook.All.Contains(k)) && p.Value.Distinct().Count() == p.Value.Length);
            ok("each reading once", DashLook.All.Distinct().Count() == DashLook.All.Length); foreach (var k in DashLook.All) ok("name and words for " + k, DashLook.Name(k) != k && DashLook.Means(k).Length > 10); foreach (var g in DashLook.Groups) ok("words for " + g[0], DashLook.Means(g[0]).Length > 10);
            string page = Encoding.UTF8.GetString(Core.Resource("dash/js/vehicles.js")); var there = Regex.Matches(page.Substring(0, page.IndexOf("const priority", StringComparison.Ordinal)), @"(\w+):\['").Cast<Match>().Select(m => m.Groups[1].Value).Where(k => k != "zoneColour").ToList(); ok("every reading of the page is here: " + string.Join(" ", there.Except(DashLook.All).ToArray()), !there.Except(DashLook.All).Any() && !DashLook.All.Except(there).Except(DashLook.Parts).Any());
        } finally { try { Directory.Delete(Core.Home, true); } catch (IOException) { } Core.Home = home; DashLook.Forget(); }
    }
}
