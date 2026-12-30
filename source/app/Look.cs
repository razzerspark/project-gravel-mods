// CUSTOMISE MY DASHBOARD in the app: what Live Dash shows, picked with the mouse. The phone gets it at once (js/custom.js, hearPc) and may
// change it again itself: the last change wins. The names and what each one means come out of the page's own files, so both always say the
// same. Kept in look.txt in the app's folder. Made by razzerspark, the page for the phone by Astra (ChatGPT).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

static class DashLook {
    public static readonly string[][] Groups = {
        new[] { "Driving", "speed", "gear", "throttle", "brake", "trip", "trackSpeed" }, new[] { "Engine", "rpm", "engineLoad" }, new[] { "Load", "payloadTonnes", "material" }, new[] { "Slope", "incline", "roll", "grade" },
        new[] { "Arms, bed and blade", "bedAngle", "gateAngle", "boomAngle", "stickAngle", "bucketTurn", "slewAngle", "bladeLift", "bladePitch", "bladeTurn", "bladeTilt", "armAngle", "bend", "hookSwing", "hookSlide", "hookLocked", "vibration" },
        new[] { "Grade sticks", "gradeGroup", "stickBlock", "gradeDiff", "gradeMode", "gradeTilt", "holdGrade", "holdHeight", "holdOffset", "tiltLock", "nearGroup", "nearSticks" }, new[] { "Place", "site", "zone", "position", "zoneRule", "nearest" }, new[] { "Whole parts", "picture", "map", "bar", "messages", "totals" } };
    public static readonly string[] Parts = { "picture", "map", "bar", "messages", "totals", "stickBlock" }, Sizes = { "Small", "Normal", "Big" };
    public static string[] Group(string name) { return Groups.First(g => g[0] == name).Skip(1).ToArray(); }
    public static readonly string[] All = Groups.SelectMany(g => g.Skip(1)).ToArray();
    static string[] With(string[] groups, params string[] more) { return groups.SelectMany(Group).Concat(more).Distinct().ToArray(); }
    public static readonly KeyValuePair<string, string[]>[] Picks = {
        new KeyValuePair<string, string[]>("EVERYTHING", All), new KeyValuePair<string, string[]>("JUST THE MAP", new[] { "map" }),
        new KeyValuePair<string, string[]>("DRIVING", With(new[] { "Driving", "Engine", "Place" }, "incline", "picture", "bar", "messages", "totals")),
        new KeyValuePair<string, string[]>("HAULING", With(new[] { "Place" }, "payloadTonnes", "material", "bedAngle", "gateAngle", "speed", "gear", "trip", "roll", "picture", "bar", "messages", "totals")),
        new KeyValuePair<string, string[]>("DIGGING", new[] { "boomAngle", "stickAngle", "bucketTurn", "slewAngle", "armAngle", "rpm", "engineLoad", "incline", "roll", "picture", "messages" }),
        new KeyValuePair<string, string[]>("GRADING", With(new[] { "Grade sticks", "Slope" }, "bladeLift", "bladePitch", "bladeTurn", "bladeTilt", "trackSpeed", "messages")),
        new KeyValuePair<string, string[]>("NOTHING", new string[0]) };

    static readonly object gate = new object(); static bool read; static long no; static HashSet<string> on = new HashSet<string>(Start); static string size = "Normal", first = "";
    static string[] Start { get { return With(new[] { "Grade sticks", "Place", "Whole parts" }, "speed", "gear", "rpm", "engineLoad", "payloadTonnes", "bedAngle", "incline", "roll", "boomAngle", "stickAngle", "bucketTurn", "bladeLift", "bladeTilt", "trackSpeed", "vibration").Where(k => k != "map").ToArray(); } }
    static string FileName { get { return Path.Combine(Core.Home, "look.txt"); } }
    static void Read() {
        if (read) return; read = true; try {
            var l = File.ReadAllLines(FileName); long n; if (l.Length < 4 || !long.TryParse(l[0], NumberStyles.None, CultureInfo.InvariantCulture, out n)) return;
            no = n; size = Sizes.Contains(l[1]) ? l[1] : "Normal"; first = All.Contains(l[2]) && !Parts.Contains(l[2]) ? l[2] : ""; on = new HashSet<string>(l.Skip(3).Where(k => All.Contains(k)));
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
    static void Keep() {
        no = Math.Max(no + 1, (DateTime.UtcNow.Ticks - 621355968000000000) / 10000); if (first != "" && !on.Contains(first)) first = "";
        try { File.WriteAllLines(FileName + ".new", new[] { no.ToString(CultureInfo.InvariantCulture), size, first }.Concat(All.Where(on.Contains)).ToArray()); if (File.Exists(FileName)) File.Delete(FileName); File.Move(FileName + ".new", FileName); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
    public static void Forget() { lock (gate) { read = false; no = 0; on = new HashSet<string>(Start); size = "Normal"; first = ""; } }      // for the checks
    public static long No { get { lock (gate) { Read(); return no; } } }                                                    // 0: nothing was ever picked here, and the phone keeps its own
    public static bool Shows(string k) { lock (gate) { Read(); return on.Contains(k); } }
    public static string Size { get { lock (gate) { Read(); return size; } } }
    public static string First { get { lock (gate) { Read(); return first; } } }
    public static bool Is(string[] list) { lock (gate) { Read(); return on.SetEquals(list); } }
    public static void Switch(IEnumerable<string> list, bool yes) { lock (gate) { Read(); foreach (var k in list) if (yes) on.Add(k); else on.Remove(k); if (yes && list.Any(Group("Place").Contains)) on.Add("bar"); Keep(); } }
    public static void Pick(string[] list) { lock (gate) { Read(); on = new HashSet<string>(list); Keep(); } }
    public static void Sized(string s) { lock (gate) { Read(); size = s; Keep(); } }
    public static void Lead(string k) { lock (gate) { Read(); first = first == k ? "" : k; if (first != "") { on.Add(k); if (Group("Place").Contains(k)) on.Add("bar"); } Keep(); } }
    public static string Json() { lock (gate) { Read(); return new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "no", no }, { "on", All.Where(on.Contains).ToArray() }, { "size", size }, { "first", first } }); } }

    // ---- the names and the words, as the page has them
    static Dictionary<string, string> names, words;
    static string Page(string file) { return Encoding.UTF8.GetString(Core.Resource("dash/js/" + file)); }
    static void Learn() {
        if (names != null) return; var n = new Dictionary<string, string>(); var f = Page("vehicles.js"); foreach (Match m in Regex.Matches(f.Substring(0, f.IndexOf("const priority", StringComparison.Ordinal)), @"(\w+):\['([^']+)'")) n[m.Groups[1].Value] = m.Groups[2].Value;
        var c = Page("custom.js"); foreach (Match m in Regex.Matches(c.Substring(c.IndexOf("const parts=", StringComparison.Ordinal), 220), @"(\w+):'([^']+)'")) n[m.Groups[1].Value] = m.Groups[2].Value;
        var e = Page("explain.js"); words = new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(e.Substring(e.IndexOf('{'))); names = n;
    }
    public static string Name(string k) { Learn(); string v; return names.TryGetValue(k, out v) ? v : k; }
    public static string Means(string k) { Learn(); string v; return words.TryGetValue(k, out v) ? v : ""; }
}
