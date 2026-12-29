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

partial class Window {
    string lookGroup = "Grade sticks";
    void LookPage() {
        Title("CUSTOMISE MY DASHBOARD", 1370); Hollow("look back", "BACK", 1390, 175, 163, 46, 16, Back); string say = "";
        Box(267, 232, 1286, 102, 16, Panel_, Edge); T("QUICK PICKS", head, 20, White, 288, 256); float w = (1244 - 6 * 10) / 7f, x = 288; foreach (var p in DashLook.Picks) { var list = p.Value; Tab("look pick " + p.Key, p.Key, x, 272, w, 54, DashLook.Is(list), () => { DashLook.Pick(list); Look(true); }); x += w + 10; }

        // the groups, each with one switch for all of it
        Box(267, 346, 470, 470, 16, Panel_, Edge); T("GROUPS", head, 20, White, 288, 372); float y = 392; foreach (var g_ in DashLook.Groups) {
            string name = g_[0], id = "look group " + name; var list = g_.Skip(1).ToArray(); int n = list.Count(DashLook.Shows); bool here = name == lookGroup, all = n == list.Length; if (here || Hot(id)) Box(277, y, 450, 48, 10, here ? Dark : Faint, here ? (Color?)Yellow : null); if (Hot(id) || Hot("look all " + name)) say = DashLook.Means(name);
            N(name, bold, 18.5f, here ? Yellow : White, 294, y + 24, 270); T(n + " / " + list.Length, text, 16, Grey, 636, y + 24, 2); Spot_(id, 277, y, 372, 48, () => { lookGroup = name; Invalidate(); }); Toggle("look all " + name, all, 658, y + 10.5f, () => { DashLook.Switch(list, !all); Look(true); }); y += 52; }

        // what is in it
        var items = DashLook.Group(lookGroup); bool two = items.Length > 9; Box(749, 346, 804, 470, 16, Panel_, Edge); T(lookGroup.ToUpperInvariant(), head, 20, White, 770, 372); T("First on the screen", text, 16, Grey, 1532, 372, 2); float wide = two ? 382 : 772, step = two ? 52 : 46;
        for (int i = 0; i < items.Length; i++) {
            string k = items[i]; int row = two ? i % 8 : i; float left = 765 + (two ? i / 8 * 390 : 0), at = 392 + row * step; bool part = DashLook.Parts.Contains(k), yes = DashLook.Shows(k); string id = "look item " + k; if (Hot(id) || Hot("look on " + k) || Hot("look first " + k)) { Box(left - 4, at, wide + 4, step - 4, 8, Faint, null); say = DashLook.Means(k); }
            N(DashLook.Name(k), bold, 17.5f, yes ? White : Grey, left + 6, at + step / 2 - 2, wide - 176); Spot_(id, left - 4, at, wide - 160, step - 4, () => { DashLook.Switch(new[] { k }, !yes); Look(true); }); if (!part) Tab("look first " + k, "FIRST", left + wide - 160, at + step / 2 - 26, 78, 48, DashLook.First == k, () => { DashLook.Lead(k); Look(true); }); Toggle("look on " + k, yes, left + wide - 66, at + step / 2 - 15.5f, () => { DashLook.Switch(new[] { k }, !yes); Look(true); });
        }

        // the size, and what the thing under the mouse is
        T("Size", bold, 18, White, 267, 850); x = 320; foreach (var s in DashLook.Sizes) { string s_ = s; Tab("look size " + s, s.ToUpperInvariant(), x, 824, 130, 52, DashLook.Size == s, () => { DashLook.Sized(s_); Look(true); }); x += 138; }
        Box(749, 826, 804, 62, 12, Panel_, say != "" ? Yellow : Edge); N(say != "" ? say : "Put the mouse on anything to see what it is.", text, 18, say != "" ? White : Grey, 770, 857, 762);
        Words(Dash.Phones > 0 ? "Your phone changes while you click." : Dash.PhoneOpen ? "Your phone gets this as soon as it is connected." : "Live Dash gets this the next time it is open.", text, 17, Dash.Phones > 0 ? Green : Grey, 267, 898, 470); Words("For every vehicle. You can change it on the phone too: the last change counts.", text, 17, Grey, 749, 898, 804);
    }
}
