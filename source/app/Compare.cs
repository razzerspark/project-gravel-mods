// Project Gravel Mod Manager: what is different between two presets, in words, and the preset that belongs to a site.
// Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using ProjectGravel;

static class Diffs {
    public class Diff { public string Group, What, Left, Right; public bool Counts = true; }      // Counts: loading a preset changes it
    static readonly Dictionary<string, string> Clean = new Dictionary<string, string> { { "cleanup on", "Clean up by itself" }, { "cleanup minutes", "Not used for, minutes" }, { "cleanup keep", "Always leave on site" }, { "cleanup left", "Only from players who have left" }, { "cleanup careful", "Leave what may be loaded" }, { "cleanup warn", "Tell the guests a minute before" } };
    static readonly HashSet<string> NoLimit = new HashSet<string> { "vehicles per player", "vehicles on the site", "modded vehicles" };
    static string Big(string s) { return s == "" ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }
    static string Say(string v) { return v == null ? "Not set" : v == "true" ? "On" : v == "false" ? "Off" : v == "" ? "None" : v; }
    static string Named(string id) { if (id.StartsWith("=")) return id.Substring(1); var v = Cars.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase)); return v == null ? id : v.Name; }
    static List<Core.Vehicle> cars; static DateTime carsAt; static List<Core.Vehicle> Cars { get { if (cars == null || DateTime.UtcNow - carsAt > TimeSpan.FromSeconds(30)) { try { cars = Core.Whitelist().Concat(Core.ForQ()).ToList(); } catch { cars = cars ?? new List<Core.Vehicle>(); } carsAt = DateTime.UtcNow; } return cars; } }
    static Dictionary<string, object> Map(SitePreset p, string part) { try { return Sets.Part(p, part) as Dictionary<string, object>; } catch { return null; } }
    static HashSet<string> List(object o) { var l = o as object[]; return l == null ? null : new HashSet<string>(l.OfType<string>(), StringComparer.OrdinalIgnoreCase); }
    static HashSet<string> List(SitePreset p, string part) { try { return List(Sets.Part(p, part)); } catch { return null; } }
    static object Get(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) ? o : null; }

    // a part that one of them does not have was made by an older app: loading it leaves that as it is, so it is no difference
    public static List<Diff> Of(SitePreset a, SitePreset b) {
        var r = new List<Diff>(); Action<string, string, string, string> add = (g, w, x, y) => { if (x != y) r.Add(new Diff { Group = g, What = w, Left = x, Right = y }); };
        foreach (var id in a.ModSettings.Keys.Union(b.ModSettings.Keys).ToList()) {
            Dictionary<string, string> x, y; if (!a.ModSettings.TryGetValue(id, out x) || !b.ModSettings.TryGetValue(id, out y)) continue; var m = Core.Find(id);
            foreach (var k in x.Keys.Union(y.Keys).Where(k => !Sets.Own(k)).OrderBy(k => k)) { string p, q; if (!x.TryGetValue(k, out p) || !y.TryGetValue(k, out q)) continue; Func<string, string> say = v => NoLimit.Contains(k) && v == "0" ? "No limit" : k == "q vehicle" ? v == "" ? "None" : Named(v) : Say(v); add(m == null ? id : m.Name, Big(k), say(p), say(q)); }
        }
        var l = Map(a, "limits"); var n = Map(b, "limits"); if (l != null && n != null) foreach (var k in l.Keys.Union(n.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(Named)) add("Limits", "Most: " + Named(k), Most(Get(l, k)), Most(Get(n, k)));
        Two(r, "Protected", List(a, "protected kinds"), List(b, "protected kinds"), "Guests may send back", "Protected"); Two(r, "Vehicle list", List(a, "blocked vehicles"), List(b, "blocked vehicles"), "Allowed", "Blocked");
        var g1 = Map(a, "groups"); var g2 = Map(b, "groups"); if (g1 != null && g2 != null) foreach (var pair in Pairs(g1, g2)) {
            var x = pair[0] as Dictionary<string, object>; var y = pair[1] as Dictionary<string, object>; string name = "Group " + (string)pair[2]; if (x == null || y == null) { if (x == null) r.Add(new Diff { Group = name, What = "The group itself", Left = "Not there", Right = "There" }); continue; }      // one that only the left has stays as it is
            var m1 = List(Get(x, "may")) ?? new HashSet<string>(); var m2 = List(Get(y, "may")) ?? new HashSet<string>(); foreach (var right in People.Rights) if (right[0] != People.Zones) add(name, right[1], m1.Contains(right[0]) ? "On" : "Off", m2.Contains(right[0]) ? "On" : "Off"); else if (Get(x, "zones") is bool && Get(y, "zones") is bool) add(name, right[1], (bool)Get(x, "zones") ? "On" : "Off", (bool)Get(y, "zones") ? "On" : "Off");
            add(name, "Vehicles at a time", Most0(Get(x, "most")), Most0(Get(y, "most"))); Func<object, string> q = o => o as string == null || (string)o == "" ? "As usual" : Named((string)o); add(name, "Q vehicle", q(Get(x, "q")), q(Get(y, "q"))); Two(r, name, List(Get(x, "not")), List(Get(y, "not")), "Allowed", "Blocked");
        }
        var c1 = Map(a, "cleanup"); var c2 = Map(b, "cleanup"); if (c1 != null && c2 != null) foreach (var k in Clean.Keys) if (Get(c1, k) is string && Get(c2, k) is string) add("Cleanup", Clean[k], Say((string)Get(c1, k)), Say((string)Get(c2, k)));
        foreach (var id in a.ModVersions.Keys.Union(b.ModVersions.Keys)) { string p, q; a.ModVersions.TryGetValue(id, out p); b.ModVersions.TryGetValue(id, out q); if (p == q) continue; var m = Core.Find(id); r.Add(new Diff { Group = m == null ? id : m.Name, What = "Version, not changed by loading", Left = p ?? "Not installed", Right = q ?? "Not installed", Counts = false }); }
        return r;
    }
    static string Most(object o) { return !(o is int) ? "No limit" : (int)o == 0 ? "None" : o.ToString(); }
    static string Most0(object o) { return !(o is int) || (int)o <= 0 ? "No limit of its own" : o.ToString(); }
    static void Two(List<Diff> r, string group, HashSet<string> a, HashSet<string> b, string no, string yes) { if (a != null && b != null) foreach (var k in a.Union(b, StringComparer.OrdinalIgnoreCase).Where(k => a.Contains(k) != b.Contains(k)).OrderBy(Named)) r.Add(new Diff { Group = group, What = Named(k), Left = a.Contains(k) ? yes : no, Right = b.Contains(k) ? yes : no }); }
    // the groups of both, side by side: by id, else by name, as when a preset is loaded
    static List<object[]> Pairs(Dictionary<string, object> a, Dictionary<string, object> b) {
        Func<string, object, string> title = (id, o) => People.Groups.Contains(id) ? People.Title(id) : Get(o as Dictionary<string, object>, "name") as string ?? id; var l = new List<object[]>(); var left = a.Keys.ToList();
        foreach (var k in b.Keys) { string t = title(k, b[k]), m = left.Contains(k) ? k : People.Groups.Contains(k) ? null : left.FirstOrDefault(z => !People.Groups.Contains(z) && string.Equals(title(z, a[z]), t, StringComparison.CurrentCultureIgnoreCase)); if (m != null) left.Remove(m); l.Add(new[] { m == null ? null : a[m], b[k], t }); }
        foreach (var k in left) l.Add(new[] { a[k], null, title(k, a[k]) }); return l;
    }
}

// ---- which preset a site gets by itself when the host starts it
static class BySites {
    static Dictionary<string, string> all; static string Store { get { return Files.In("preset by site.json"); } }
    public static Dictionary<string, string> All { get { return all ?? (all = Files.Get<Dictionary<string, string>>(Store) ?? new Dictionary<string, string>()); } }
    public static string Of(string site) { string id; return All.TryGetValue(site, out id) ? id : ""; }
    public static void Set(string site, string id) { if (id == "") All.Remove(site); else All[site] = id; Files.Put(Store, Files.Json().Serialize(All)); }
    public static List<string> Known(string now) { return new[] { now }.Concat(All.Keys).Concat(Places.All.Select(p => p.Site)).Concat(Journal.Sessions.OrderByDescending(s => s.StartUtc).Select(s => s.SiteName)).Where(s => !string.IsNullOrEmpty(s) && s != "Unknown site").Distinct().Take(200).ToList(); }
}

partial class Window {
    // ---- two presets side by side. "" is what is set now
    string leftOf = "", rightOf = "", cmpKey = ""; List<Diffs.Diff> cmp = new List<Diffs.Diff>();
    void ComparePage() {
        if (sets == null) ReadSets(); Title("COMPARE PRESETS", 1370); Hollow("compare back", "BACK", 1390, 175, 163, 46, 16, Back); T("What is different between two sets of rules.", text, 18, White, 267, 251);
        if (sets.All(p => p.Id != leftOf)) leftOf = ""; if (sets.All(p => p.Id != rightOf)) rightOf = sets.Count > 0 ? sets[0].Id : ""; var ids = new[] { "" }.Concat(sets.Select(p => p.Id)).ToList();
        Func<string, string> name = id => id == "" ? "What you have now" : sets.First(p => p.Id == id).Name; Action<string, float, string, Action<string>> pick = (key, x, now, put) => { int i = ids.IndexOf(now); Arrow("less " + key, false, x, 305, ids.Count > 1, () => { put(ids[(i + ids.Count - 1) % ids.Count]); Invalidate(); }); Box(x + 48, 285, 330, 40, 0, Dark, Edge); N(name(now), bold, 17, now == "" ? Yellow : White, x + 62, 305, 304); Arrow("more " + key, true, x + 386, 305, ids.Count > 1, () => { put(ids[(i + 1) % ids.Count]); Invalidate(); }); };
        pick("left", 654, leftOf, s => leftOf = s); pick("right", 1105, rightOf, s => rightOf = s);
        string mark = leftOf + "|" + rightOf + "|" + (leftOf == "" || rightOf == "" ? (DateTime.UtcNow.Ticks / 30000000).ToString() : ""); if (mark != cmpKey) { cmpKey = mark; Func<string, SitePreset> get = id => id == "" ? Sets.Capture("now") : sets.First(p => p.Id == id); try { cmp = Diffs.Of(get(leftOf), get(rightOf)); } catch { cmp = new List<Diffs.Diff>(); } }
        int n = cmp.Count(d => d.Counts); T(leftOf == rightOf ? "Pick two different ones." : n == 0 ? "No differences." : n == 1 ? "1 difference" : n + " differences", bold, 19, n > 0 ? Yellow : White, 288, 305);
        Box(267, 339, 1286, 541, 16, Panel_, Edge); const float top = 346, view = 527, row = 46; var clip = g.Clip; var inside = new RectangleF(270, top, 1262, view); g.SetClip(inside);
        for (int i = 0; i < cmp.Count; i++) { float y = top + row / 2 + i * row - Off("compare"); if (y < top - row || y > top + view + row) continue; var d = cmp[i]; bool first = i == 0 || cmp[i - 1].Group != d.Group; if (first) N(d.Group, bold, 16.5f, Yellow, 288, y, 170); N(d.What, text, 16.5f, d.Counts ? White : Grey, 468, y, 218); N(d.Left, text, 16.5f, d.Counts ? White : Grey, 702, y, 370); N(d.Right, bold, 16.5f, d.Counts ? White : Grey, 1153, y, 370); Rule(288, y + row / 2, 1531, y + row / 2, Edge); }
        g.Clip = clip; Bar("compare", 1534, top, view, cmp.Count * row, view); T("Loading a preset does not change the versions of your mods, your key binds, notes, or groups that it does not know.", text, 16.5f, Grey, 267, 909);
        if (rightOf != "" && leftOf == "" && n > 0) { var p = sets.First(q => q.Id == rightOf); Solid("compare load", "LOAD THIS ONE", 1363, 888, 190, 44, 16, () => Ask("Load this preset?", Differs(p) + " Your settings are backed up first. It counts within a few seconds, also while you host.", "LOAD", () => LoadSet(p)), !busy); }
    }

    void Arrow(string id, bool right, float x, float y, bool on, Action a) { var was = g.Fix(x + 20, y); Box(x + 4, y - 16, 32, 32, 7, Hot(id) && on ? Faint : Dark, !on ? Edge : Hot(id) ? Yellow : White); float d = right ? 4 : -4; using (var p = new Pen(on ? White : Edge, 2.4f)) g.DrawLines(p, new[] { new PointF(x + 20 - d, y - 8), new PointF(x + 20 + d, y), new PointF(x + 20 - d, y + 8) }); if (on) Spot_(id, x, y - 20, 40, 40, a); else Explain(id,x,y-20,40,40); g.Transform = was; }

    // ---- a preset for each site
    void SitesPage() {
        if (sets == null) ReadSets(); Title("A PRESET FOR EACH SITE", 1370); Hollow("sites back", "BACK", 1390, 175, 163, 46, 16, Back); T("When you start hosting a site, its preset is loaded by itself. This app has to be open for that.", text, 18, White, 267, 251);
        bool live = game != null && game.State == "hosting"; string here = live ? Core.SiteName() : ""; var l = BySites.Known(here); var ids = new[] { "" }.Concat(sets.Select(p => p.Id)).ToList();
        Box(267, 281, 1286, 599, 16, Panel_, Edge); T("Site", bold, 16, Grey, 288, 307); T("Preset", bold, 16, Grey, 948, 307); Rule(288, 328, 1531, 328, Edge); if (l.Count == 0) T("No sites yet. Host one with this app open, and it shows up here.", text, 17, Grey, 288, 358); else if (sets.Count == 0) T("You have no presets yet. Make one on the Presets page first.", text, 17, Orange, 1531, 307, 2);
        const float top = 330, view = 543, row = 60; var clip = g.Clip; var inside = new RectangleF(270, top, 1262, view); int before = spots.Count; g.SetClip(inside);
        for (int i = 0; i < l.Count; i++) {
            float y = top + row / 2 + i * row - Off("sites"); if (y < top - row || y > top + view + row) continue; string s = l[i], now = BySites.Of(s); int at = ids.IndexOf(now); bool gone = at < 0; if (gone) at = 0; float x = T(Cut(s, bold, 19, 520), bold, 19, White, 288, y); if (s == here) T("You are here", text, 16, Green, x + 16, y);
            Action<int> put = z => Safe(() => { BySites.Set(s, ids[(z + ids.Count) % ids.Count]); if (s == here && game != null) { Core.Set["site done"] = game.Run + "|" + s; Core.SaveSettings(); } Look(true); });      // from the next start on, not in the middle of this one
            Arrow("less site " + s, false, 900, y, ids.Count > 1, () => put(at - 1)); Box(948, y - 16, 420, 32, 0, Dark, at > 0 ? Yellow : Edge); N(at > 0 ? sets.First(p => p.Id == ids[at]).Name : gone ? "None, the preset was deleted" : "None", bold, 17, at > 0 ? White : Grey, 964, y, 390); Arrow("more site " + s, true, 1376, y, ids.Count > 1, () => put(at + 1)); Rule(288, y + row / 2, 1531, y + row / 2, Edge);
        }
        Keep(before, inside); g.Clip = clip; Bar("sites", 1534, top, view, l.Count * row, view); T("It happens once each time you start a site. What you change afterwards stays. On the Presets page you can go back to how it was before.", text, 16.5f, Grey, 267, 909);
    }
    // once a second: a site that has just been started gets its preset. The site's name comes from the game's own log, so it is read fresh
    DateTime siteSeen; string siteFor = "";
    void BySite() {
        if (game == null || game.State != "hosting") { siteFor = ""; return; } if (busy || BySites.All.Count == 0) return; string site = Core.SiteName(game.Seconds < 60); if (site == "" || site == "Unknown site") return;
        string key = game.Run + "|" + site; if (key == Core.Set["site done"]) return; if (siteFor != key) { siteFor = key; siteSeen = DateTime.UtcNow; } if (DateTime.UtcNow - siteSeen < TimeSpan.FromSeconds(3)) return;      // the same answer for three seconds
        Core.Set["site done"] = key; Safe(Core.SaveSettings); if (game.Seconds > 180) return;      // the app was opened later on: no change in the middle of a game
        string id = BySites.Of(site); if (id == "") return; if (sets == null) ReadSets(); var p = sets.FirstOrDefault(q => q.Id == id); if (p == null) return; try { if (Diffs.Of(Sets.Capture("now"), p).All(d => !d.Counts)) { Say(p.Name + " is set already"); return; } } catch { }
        List<string> no = null; Run("Loading " + p.Name, say => { say("Loading " + p.Name + " for " + site, 40); no = Sets.Apply(p, false); }, () => { Look(true); string left = no.Count == 0 ? "" : " " + Lang.Fill("Some changes were skipped. {0}.", string.Join(". ", no.ToArray())); Say(Lang.Fill("Loaded {0} for {1}.", p.Name, site) + left); Note.Show("preset", Lang.Fill("{0} is loaded", p.Name), Lang.Fill("This is the preset for {0}.", site) + left); });
    }
}
