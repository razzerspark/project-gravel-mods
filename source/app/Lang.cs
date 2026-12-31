// Project Gravel Mod Manager in other languages: each text is looked up where it is drawn, in lang/de.txt and lang/fr.txt, by the English
// one. What is not in there stays English. "#" in a list stands for a number: "# updates ready" fits every count.
// Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

static class Lang {
    public static readonly string[][] All = { new[] { "en", "ENGLISH" }, new[] { "de", "DEUTSCH" }, new[] { "fr", "FRAN\u00c7AIS" } };
    static Dictionary<string, string> words; static string now = "en";
    static readonly Regex Number = new Regex(@"\d+");
    public static string Now { get { return now; } }
    // "" in the settings: as Windows, where there is a list for it
    public static void Use(string wanted) {
        string l = All.Any(a => a[0] == wanted) ? wanted : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName; if (!All.Any(a => a[0] == l)) l = "en";
        now = l; words = null; if (l == "en") return;
        var b = Core.Resource(l + ".txt"); if (b == null) { now = "en"; return; }
        words = Read(Encoding.UTF8.GetString(b));
    }
    public static Dictionary<string, string> Read(string list) {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in list.TrimStart('\uFEFF').Split('\n')) { var s = line.TrimEnd('\r'); int k = s.IndexOf('|'); if (k > 0 && k < s.Length - 1) d[s.Substring(0, k)] = s.Substring(k + 1); }
        foreach (var p in d.ToList()) { string up = p.Key.ToUpperInvariant(); if (!d.ContainsKey(up)) d[up] = p.Value.ToUpper(CultureInfo.InvariantCulture); }      // headings are the same words in capitals
        return d;
    }
    public static string Fill(string key,params object[] values) {
        // Values are inserted only after lookup. Never parse a player name as a template.
        try { return string.Format(CultureInfo.CurrentCulture,Of(key),values); }
        catch (FormatException) { return string.Format(CultureInfo.InvariantCulture,key,values); }
    }
    public static string Of(string s) {
        if (words == null || string.IsNullOrEmpty(s)) return s; string t; if (words.TryGetValue(s, out t)) return t;
        var n = Number.Matches(s).Cast<Match>().Select(m => m.Value).ToList();
        if (n.Count > 0 && words.TryGetValue(Number.Replace(s, "#"), out t)) { int i = 0; return Regex.Replace(t, "#", m => i < n.Count ? n[i++] : ""); }
#if TEST
        if (Missing != null && Regex.IsMatch(s, "[A-Za-z]{2}")) Missing.Add(Number.Replace(s, "#"));
#endif
        return s;
    }
#if TEST
    public static HashSet<string> Missing;
#endif
}

partial class Window {
    // the size at which a translated text takes no more room than the English one had, or than its button has
    string Fit(string s, Face f, ref float px, float room) {
        float set = px; string t = Fits(s, f, ref px, room); if (Letters <= 1) return t; float big = px * Letters; if (room > 0) { float w = Raw(t, f, big); if (w > room) big = Math.Max(px, big * room / w); } px = big; return t;
    }
    string Fits(string s, Face f, ref float px, float room) {
        string t = Lang.Of(s); if (ReferenceEquals(t, s) || t == s) return s; float own = Raw(s, f, px), most = room > 0 ? room : own < 220 ? own * 1.2f + 40 : own * 1.12f, w = Raw(t, f, px);
        if (w > most) px = Math.Max(px * (room > 0 ? .62f : .78f), px * most / w); return t;
    }
    string FitTall(string s, Face f, ref float px, float w) {
        string t = Lang.Of(s); if (ReferenceEquals(t, s) || t == s) return s; float most = RawTall(s, f, px, w) + 1; for (int i = 0; i < 8 && RawTall(t, f, px, w) > most; i++) px *= .96f; return t;
    }
    void NextLanguage() {
        int i = Array.FindIndex(Lang.All, a => a[0] == Lang.Now); string to = Lang.All[(i + 1) % Lang.All.Length][0];
        Core.Set["language"] = to; if (draft != null) draft["language"] = to; Core.SaveSettings(); Lang.Use(to); Invalidate();
    }
#if TEST
    // two texts on top of each other, or one that runs out of the window: clash.txt says where
    void Clash(string to, string name) {
        var l = Canvas.Seen.Where(q => q.Key.Trim() != "" && q.Value.Width > 1 && q.Value.Height > 1).ToList(); Canvas.Seen = null; var o = new List<string>();
        for (int i = 0; i < l.Count; i++) { if (l[i].Value.Right > ClientSize.Width + 1) o.Add(name + ": out: " + l[i].Key); for (int j = i + 1; j < l.Count; j++) { var r = RectangleF.Intersect(l[i].Value, l[j].Value); if (r.Width > 2.5f && r.Height > 2) o.Add(name + ": " + l[i].Key + " <> " + l[j].Key + " " + (int)r.Width + "x" + (int)r.Height); } }
        File.AppendAllLines(Path.Combine(to, "clash.txt"), o.ToArray());
    }
    // PG_TOUR=folder: a picture of every page, and what was drawn there without a translation, then the end
    void Tour() {
        string to = Environment.GetEnvironmentVariable("PG_TOUR"); if (to == null) return; Directory.CreateDirectory(to); Lang.Missing = new HashSet<string>(); intro = null; int n = 0;
        string[] all = { "home", "say", "zones", "zonemap", "paint", "cleanup", "rules", "limits", "jobs", "mypay", "whypay", "game", "people", "strengths", "groups", "dash", "phone", "look", "look tile", "look lying", "look pad", "look pad4", "look pad5", "look pc", "look pc4", "look pc5", "look padup5", "look pctile", "look menu", "look look", "look cars", "look share", "pick", "vehicles", "presets", "live", "history", "mods", "workshop", "settings", "card", "notes", "discordset", "backups", "versions", "patchnotes", "compare", "sites", "help", "health", "credits", "report", "options", "person", "fleet", "TROUBLE", "WHERE", "SIZES" }; { string only = Environment.GetEnvironmentVariable("PG_PAGES"); if (only != null) all = only.Split(','); }
        var t = new System.Windows.Forms.Timer { Interval = 700 }; t.Tick += (a, b) => {
            if (n == all.Length) { t.Stop(); File.WriteAllLines(Path.Combine(to, "missing.txt"), Lang.Missing.OrderBy(x => x).ToArray()); Environment.Exit(0); }
            if (all[n] == "WHERE") { OpenPage("home"); DashWhere(); } else if (all[n] == "SIZES") { OpenPage("home"); ScreenSizes(); } else if (all[n] == "TROUBLE") { OpenPage("mods"); Troubles(); } else { ask = null; fleet = all[n] == "fleet"; { var at = all[n].Split('@'); OpenPage(at[0] == "fleet" ? "game" : at[0] == "zonemap" ? "zones" : at[0] == "patchnotes" ? "versions" : at[0].StartsWith("home") ? "home" : at[0].StartsWith("people") ? "people" : at[0].StartsWith("crew") ? "crew" : at[0] == "mypayout" ? "mypay" : at[0].StartsWith("look") ? "look" : at[0]); if (at[0] == "crewyes" || at[0] == "crewmap") { Crew.Join = true; Wages.Yes = at[0] == "crewyes"; } if (at[0].EndsWith("play")) sideSaid = "play"; if (at[0].EndsWith("host")) sideSaid = "host"; if (at[0] == "homeyes" || at[0] == "homemap") { Crew.Join = true; Wages.Yes = at[0] == "homeyes"; } if (at[0].StartsWith("look")) { string w = at[0].Substring(4).Trim(); dTab = w == "look" || w == "cars" || w == "share" ? w : "design"; dSel = ""; dBig = w.StartsWith("pad") ? "pad" : w.StartsWith("pc") ? "pc" : ""; dMenu = w == "menu"; dLying = w == "lying" || dBig != "" && !w.StartsWith("padup"); if (dBig != "" && w.Length > dBig.Length && char.IsDigit(w[w.Length - 1])) { DashDesigns.Change("", s => { if (dBig == "pc") s.main.pc = w[2] - '0'; else s.main.pad = w[w.Length - 1] - '0'; }); DEdit("", y => DFill(DTiles(y, true), DGrid(y))); } if (w.EndsWith("tile")) { if (w.StartsWith("pc")) { dBig = "pc"; dLying = true; } dSel = DTiles(DNow)[3].k; } if (w == "share") using (var card = DCardOf(DNow)) card.Save(Path.Combine(to, "card.png")); } if (at[0] == "crewguest" || at[0] == "crewyes") { Crew.Join = true; Wages.Yes = at[0] == "crewyes"; Look(true); } if (at[0] == "mypayout" || at[0] == "mypay") payOut = at[0] == "mypayout"; if (at[0] == "peoplelunch") Hours.Pretend("76561198000000001", 42); if (at[0] == "peoplejobs" || at[0] == "peoplelow") jobFor = at[0] == "peoplelow" ? People.Book.Players.Last().Key : "76561198000000002"; if (at[0] == "zonemap") GridOpen(); if (at[0]=="patchnotes") PatchTab(true); if (at.Length > 1) scroll[at[0]] = float.Parse(at[1]); } if (all[n] == "person" && People.Book.Players.Count > 0) who = People.Book.Players[0].Key; } using (var i = new Bitmap(ClientSize.Width, ClientSize.Height)) { using (var x = Graphics.FromImage(i)) { Canvas.Seen = new List<KeyValuePair<string, RectangleF>>(); PaintPage(x); Clash(to, all[n]); if (Environment.GetEnvironmentVariable("PG_SPOTS") != null) using (var pen = new Pen(Color.Magenta, 2)) foreach (var s in spots) if (!s.Drag) x.DrawRectangle(pen, s.At.X * scale, s.At.Y * scale, s.At.Width * scale, s.At.Height * scale); } i.Save(Path.Combine(to, n.ToString("00") + " " + all[n] + ".png")); } n++;
        }; t.Start();
    }
#endif
    // ---- two things that cannot both have their way: another mod loader, or one key for two mods
    void Troubles() {
        string rival = Core.Rival(), t = ""; var keys = Core.Clashes();
        if (rival != "") t = "The mod loader in your Dirt Town folder is " + rival + ". Only one can run at a time, and these mods are made and tested with the Dirt Town Community Loader. If something does not work, that is the likely reason.";
        if (keys.Count > 0) t += (t == "" ? "" : "\n\n") + "Used twice: " + string.Join("; ", keys.Take(6).ToArray()) + ". One press does both. Pick another key in Settings, or in the other mod.";
        if (t == "") return; Ask("Not everything goes together", t, keys.Count > 0 ? "OPEN SETTINGS" : "OK", keys.Count > 0 ? (Action)(() => Go("settings")) : null);
    }
}

static partial class Core {
    // whose version.dll that is, when it is not the loader these mods are made for. "" = the right one, or none
    static string rivalMark = "", rival = "";
    public static string Rival() {
        if (Game == "") return ""; var p = Path.Combine(Game, "version.dll"); try {
            if (!File.Exists(p)) return ""; var i = new FileInfo(p); string m = p + i.Length + i.LastWriteTimeUtc.Ticks; if (m == rivalMark) return rival;
            string t = Latin.GetString(File.ReadAllBytes(p)); rival = RivalIn(t); rivalMark = m; return rival;
        } catch { return ""; }
    }
    public static string RivalIn(string t) {
        t = t.Replace("\0", ""); if (t.Contains("Dirt Town Community Loader")) return "";
        if (t.IndexOf("Universal Mod Loader", StringComparison.OrdinalIgnoreCase) >= 0) return "the Universal Mod Loader"; if (t.IndexOf("Savage Loader", StringComparison.OrdinalIgnoreCase) >= 0 || t.IndexOf("SavageLoader", StringComparison.OrdinalIgnoreCase) >= 0) return "the Savage Loader";
        if (t.IndexOf("Vehicle Spawn Menu", StringComparison.OrdinalIgnoreCase) >= 0) return "the one of Vehicle Spawn Menu"; if (t.Contains("Dirt Town Mod Loader") || t.Contains("DT-MOD-LOADER")) return "the Dirt Town Mod Loader"; return "one that I do not know";
    }
    // keys that two installed mods listen to. Every mod for this loader lists its keys in mod.toml, and what the player picked stands in mod_configs
    static readonly Regex KeyLike = new Regex(@"\A((ctrl|alt|shift)\+)*(F([1-9]|1\d|2[0-4])|[A-Z]|[0-9]|Num[0-9]|PgUp|PgDn|Home|End|Insert|Delete|Pause)\z", RegexOptions.IgnoreCase);
    public static List<string> Clashes() {
        var by = new SortedDictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase); string dir = Game == "" ? "" : Path.Combine(Game, "mods"); if (!Directory.Exists(dir)) return new List<string>();
        foreach (var d in Directory.GetDirectories(dir)) try {
            string id = Path.GetFileName(d), f = Path.Combine(d, "mod.toml"); if (!File.Exists(f)) continue; string t = File.ReadAllText(f); var m = Regex.Match(t, "(?m)^\\s*name\\s*=\\s*\"([^\"\\r\\n]{1,60})\""); string shown = m.Success ? m.Groups[1].Value : id;
            foreach (var part in Regex.Split(t, @"(?m)^\s*\[\[setting\]\]").Skip(1)) {
                var n = Regex.Match(part, "(?m)^\\s*name\\s*=\\s*\"([^\"\\r\\n]*)\""); var v = Regex.Match(part, "(?m)^\\s*default\\s*=\\s*\"([^\"\\r\\n]*)\""); if (!n.Success || !v.Success || !Regex.IsMatch(n.Groups[1].Value, @"\b(hot)?key\b|_key\b|\bkey_|hotkey", RegexOptions.IgnoreCase)) continue;
                string key = (GetIni(id, n.Groups[1].Value) ?? v.Groups[1].Value).Trim(); if (!KeyLike.IsMatch(key)) continue;
                List<string> l; if (!by.TryGetValue(key, out l)) by[key] = l = new List<string>(); if (!l.Contains(shown)) l.Add(shown);
            }
        } catch { }
        if (Rival().Contains("Universal")) foreach (var k in new[] { "F6", "F8" }) { List<string> l; if (by.TryGetValue(k, out l)) l.Add("Universal Mod Loader"); }
        if (Rival().Contains("Spawn Menu")) { List<string> l; if (by.TryGetValue("F6", out l)) l.Add("Vehicle Spawn Menu"); }
        return by.Where(p => p.Value.Count > 1).Select(p => (p.Key.Length <= 3 ? p.Key.ToUpperInvariant() : p.Key) + " (" + string.Join(", ", p.Value.OrderBy(x => x).ToArray()) + ")").ToList();
    }
}
