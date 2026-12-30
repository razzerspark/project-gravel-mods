// Project Gravel Mod Manager: a design for Live Dash. Pages with tiles, their size, style, colour and warnings, and the look of it all. One design
// counts for every vehicle. A vehicle gets its own only when somebody saves one for it, and then the page changes by itself. What a vehicle's
// payload really is, is kept beside that. Everything is in design.json in the app's folder; js/design.js shows it. Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

class DashTile {                                          // w: 1 half, 2 wide, 4 the whole width when the phone lies down. z: 1 small, 2 normal, 3 tall
    public string k = "", s = "num", c = ""; public int w = 1, z = 2; public double? lo, hi;
    public DashTile Copy() { return (DashTile)MemberwiseClone(); }
}
class DashPage { public string name = "", when = ""; public List<DashTile> p = new List<DashTile>(), l, t, m; }      // l: lying down, t: in the grid of an iPad, m: in the grid of a monitor. null: the same tiles
class DashDesign {
    public string look = "normal", night = "red", auto = "off", size = "Normal", grade = "edge"; public int from = 21, to = 7, pad, pc; public bool peaks, smart, messages = true;
    public List<DashPage> pages = new List<DashPage>();      // pad, pc: so many readings along and down on an iPad and on the PC's screen, 4 or 5. 0: as on the phone
}
class DashOwn { public string name = ""; public DashDesign design; public double? says, really, full; }
class DashNamed { public string name = ""; public DashDesign design; }
class DashStore { public int v = 1; public long no; public bool on; public DashDesign main; public Dictionary<string, DashOwn> own = new Dictionary<string, DashOwn>(); public List<DashNamed> kept = new List<DashNamed>(); }

static class DashDesigns {
    // the place in this list is part of a design's code: new ones only at the end, and none is ever taken out
    public static readonly string[] Keys = { "picture", "map", "place", "cut", "speed", "gear", "throttle", "brake", "trip", "trackSpeed", "rpm", "engineLoad", "payloadTonnes", "material", "incline", "roll", "grade", "bedAngle", "gateAngle", "boomAngle", "stickAngle", "bucketTurn", "slewAngle", "bladeLift", "bladePitch", "bladeTurn", "bladeTilt", "armAngle", "bend", "hookSwing", "hookSlide", "hookLocked", "vibration",
        "gradeGroup", "gradeDiff", "gradeMode", "gradeTilt", "holdGrade", "holdHeight", "holdOffset", "tiltLock", "nearGroup", "nearSticks", "site", "zone", "position", "zoneRule", "nearest" };
    public static readonly string[] Looks = { "normal", "day", "black", "red", "amber" }, Styles = { "num", "bar", "dial", "beer" }, Grades = { "edge", "words", "corner", "strip", "off" }, Whens = { "", "grade", "load", "tip" }, Autos = { "off", "phone", "times" };
    public const int MostPages = 6, MostTiles = 24, MostGrid = 25, MostOwn = 200, MostKept = 40;
    static readonly HashSet<string> Whole = new HashSet<string> { "picture", "map", "place", "cut" };
    public static bool IsPart(string k) { return Whole.Contains(k); }
    // what a full bar means, and what the picture of the phone in the app says. 0: no bar and no warning, it is a word
    static readonly Dictionary<string, object[]> About = new Dictionary<string, object[]> {
        { "speed", new object[] { 100, "31", "km/h" } }, { "gear", new object[] { 0, "3", "" } }, { "throttle", new object[] { 100, "64", "%" } }, { "brake", new object[] { 0, "Released", "" } }, { "trip", new object[] { -1, "2.415", "km" } }, { "trackSpeed", new object[] { 40, "4.2", "km/h" } }, { "rpm", new object[] { 3000, "1640", "rpm" } }, { "engineLoad", new object[] { 100, "62", "%" } }, { "payloadTonnes", new object[] { 40, "24.6", "t" } }, { "material", new object[] { 0, "Gravel", "" } },
        { "incline", new object[] { 45, "4.1", "°" } }, { "roll", new object[] { 45, "2.6", "°" } }, { "grade", new object[] { 100, "7.2", "%" } }, { "bedAngle", new object[] { 90, "0.0", "°" } }, { "gateAngle", new object[] { 90, "0.0", "°" } }, { "boomAngle", new object[] { 90, "38.5", "°" } }, { "stickAngle", new object[] { 180, "71.0", "°" } }, { "bucketTurn", new object[] { 180, "44.2", "°" } }, { "slewAngle", new object[] { -1, "112.4", "°" } },
        { "bladeLift", new object[] { 45, "3.1", "°" } }, { "bladePitch", new object[] { 45, "1.2", "°" } }, { "bladeTurn", new object[] { 45, "8.0", "°" } }, { "bladeTilt", new object[] { 45, "0.6", "°" } }, { "armAngle", new object[] { 90, "22.8", "°" } }, { "bend", new object[] { 45, "12.0", "°" } }, { "hookSwing", new object[] { -1, "15.0", "°" } }, { "hookSlide", new object[] { -1, "0.4", "m" } }, { "hookLocked", new object[] { 0, "On", "" } }, { "vibration", new object[] { 0, "On", "" } },
        { "gradeGroup", new object[] { 0, "Purple", "" } }, { "gradeDiff", new object[] { -1, "0.12", "m" } }, { "gradeMode", new object[] { 0, "sticks", "" } }, { "gradeTilt", new object[] { -1, "0.3", "°" } }, { "holdGrade", new object[] { 0, "On", "" } }, { "holdHeight", new object[] { -1, "41.20", "m" } }, { "holdOffset", new object[] { -1, "0.00", "m" } }, { "tiltLock", new object[] { 0, "On", "" } }, { "nearGroup", new object[] { 0, "Purple", "" } }, { "nearSticks", new object[] { -1, "6.3", "m" } },
        { "site", new object[] { 0, "My site", "" } }, { "zone", new object[] { 0, "Crusher", "" } }, { "position", new object[] { 0, "120, -45", "" } }, { "zoneRule", new object[] { 0, "Light only", "" } }, { "nearest", new object[] { 0, "Car park, 30 m", "" } }, { "picture", new object[] { 0, "", "" } }, { "map", new object[] { 0, "", "" } }, { "place", new object[] { 0, "Crusher", "" } }, { "cut", new object[] { 0, "Cut 0.12 m", "" } } };
    public static double Full(string k) { return Convert.ToDouble(About[k][0]); }
    public static string Sample(string k) { return (string)About[k][1]; }
    public static string Unit(string k) { return (string)About[k][2]; }
    public static bool IsNumber(string k) { return Full(k) != 0; }
    public static bool Has(string k, string style) { return style == "num" || !IsPart(k) && (style == "beer" ? k == "payloadTonnes" : Full(k) > 0); }
    public static string Name(string k) { return k == "place" ? "Site and zone" : k == "cut" ? "Cut or fill, big" : DashLook.Name(k); }
    public static string Means(string k) { return k == "place" ? "Where you are, in one line." : k == "cut" ? "CUT, FILL or ON GRADE in big letters. It says which sticks, too." : DashLook.Means(k); }
    // what one can pick from, in groups
    public static readonly string[][] Groups = new[] { new[] { "Big pieces", "picture", "map", "place", "cut" } }.Concat(DashLook.Groups.Where(g => g[0] != "Whole parts").Select(g => g.Where(k => k == g[0] || k != "stickBlock").ToArray())).ToArray();

    // ---- colours
    public static readonly string[] Colours = { "#ffcb02", "#f6f7f8", "#72e6af", "#5ab4ff", "#ff9640", "#ff7ac0", "#b79bff", "#4de0e6", "#ff6b5e", "#c8e04a" };
    public static readonly KeyValuePair<string, string[]>[] Palettes = {      // driving, engine, load, slope, arms and blade, grade and place
        P("Gravel", "#ffcb02 #f6f7f8 #ffcb02 #f6f7f8 #f6f7f8 #ffcb02"), P("Site", "#5ab4ff #ff9640 #ffcb02 #72e6af #b79bff #f6f7f8"), P("Ice", "#9fd8ff #5ab4ff #e8f6ff #4de0e6 #7fb2ff #c3f0ff"), P("Sunset", "#ffb347 #ff7a5c #ffd166 #ff9640 #ff7ac0 #ffe3b0"),
        P("Forest", "#9ee493 #c8e04a #ffcb02 #72e6af #b7d9a8 #e9f5d0"), P("Neon", "#4de0e6 #ff7ac0 #c8e04a #b79bff #5ab4ff #ff9640"), P("Plain white", "#f6f7f8 #f6f7f8 #f6f7f8 #f6f7f8 #f6f7f8 #f6f7f8"), P("Colour-blind friendly", "#56b4e9 #e69f00 #f0e442 #cc79a7 #f6f7f8 #56b4e9") };
    static KeyValuePair<string, string[]> P(string n, string l) { return new KeyValuePair<string, string[]>(n, l.Split(' ')); }
    static int Kind(string k) { for (int i = 1; i < Groups.Length; i++) if (Groups[i].Skip(1).Contains(k)) return Math.Min(5, i - 1); return 5; }
    public static void Paint(DashDesign d, string[] palette) { foreach (var t in Tiles(d)) if (!IsPart(t.k)) t.c = palette[Kind(t.k)]; }
    public static IEnumerable<DashTile> Tiles(DashDesign d) { return d.pages.SelectMany(p => p.p.Concat(p.l ?? None).Concat(p.t ?? None).Concat(p.m ?? None)); }
    static readonly List<DashTile> None = new List<DashTile>();
    public static string[] Theme(string look) {           // background, tile, line, ink, quiet text. js/design.js has the same
        switch (look) { case "day": return new[] { "#e4e8ed", "#ffffff", "#bec6d1", "#131921", "#465363" }; case "black": return new[] { "#000000", "#000000", "#30343b", "#f6f7f8", "#9aa4b2" }; case "red": return new[] { "#000000", "#000000", "#3d120d", "#ff6a55", "#c9503f" }; case "amber": return new[] { "#000000", "#000000", "#3d2804", "#ffa836", "#b9791f" }; default: return new[] { "#0d0f13", "#191d24", "#343941", "#f6f7f8", "#a8b2c1" }; }
    }
    static double Light(Color c) { Func<int, double> f = v => { double x = v / 255.0; return x <= .03928 ? x / 12.92 : Math.Pow((x + .055) / 1.055, 2.4); }; return .2126 * f(c.R) + .7152 * f(c.G) + .0722 * f(c.B); }
    public static double Contrast(Color a, Color b) { double x = Light(a), y = Light(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }
    // a picked colour that cannot be read on its tile is moved towards white, or towards black in the bright look, until it can
    public static Color Readable(string colour, string back) {
        Color c = ColorTranslator.FromHtml(colour), b = ColorTranslator.FromHtml(back), to = Light(b) > .4 ? Color.Black : Color.White, now = c;
        for (int i = 1; i <= 20 && Contrast(now, b) < 4.5; i++) now = Color.FromArgb(c.R + (to.R - c.R) * i / 20, c.G + (to.G - c.G) * i / 20, c.B + (to.B - c.B) * i / 20); return now;
    }

    // ---- where the tiles go: each into the first place that has room, two columns upright and four lying down. js/design.js does it the same way
    public class Cell { public int X, Y, W, H; }
    public static readonly int[] Rows = { 0, 2, 3, 5 }, GridRows = { 0, 1, 1, 2 };      // in the grid of an iPad a reading takes one place, a tall one two
    public static readonly int[] Grids = { 0, 4, 5 };
    public static List<Cell> Pack(IList<DashTile> tiles, int cols, bool grid = false) {
        var taken = new List<bool[]>(); var l = new List<Cell>(); Func<int, int, bool> free = (x, y) => { while (taken.Count <= y) taken.Add(new bool[cols]); return !taken[y][x]; };
        foreach (var t in tiles) {
            int w = Math.Min(cols, t.w), h = (grid ? GridRows : Rows)[t.z]; Cell c = null; for (int y = 0; c == null; y++) for (int x = 0; x + w <= cols && c == null; x++) { bool ok = true; for (int a = 0; a < h && ok; a++) for (int b = 0; b < w && ok; b++) ok = free(x + b, y + a); if (ok) c = new Cell { X = x, Y = y, W = w, H = h }; }
            for (int a = 0; a < c.H; a++) for (int b = 0; b < c.W; b++) taken[c.Y + a][c.X + b] = true; l.Add(c);
        }
        foreach (var c in l) while (c.X + c.W < cols && Enumerable.Range(c.Y, c.H).All(y => free(c.X + c.W, y))) { for (int a = 0; a < c.H; a++) taken[c.Y + a][c.X + c.W] = true; c.W++; }      // no holes at the side
        int rows = l.Count == 0 ? 1 : l.Max(c => c.Y + c.H); foreach (var c in l) while (c.Y + c.H < rows && Enumerable.Range(c.X, c.W).All(x => free(x, c.Y + c.H))) { for (int b = 0; b < c.W; b++) taken[c.Y + c.H][c.X + b] = true; c.H++; }      // and none at the bottom
        return l;
    }

    // a page in the grid of an iPad or a monitor, also before anybody arranged it there
    public static List<DashTile> ForGrid(DashPage p, bool pc = false) { return (pc ? p.m : p.t) ?? p.p.Select(t => { var c = t.Copy(); if (c.z == 1) c.z = 2; if (c.z == 3 && c.w == 1) c.z = 2; return c; }).ToList(); }
    // how many places of the grid are still empty
    public static int Room(IList<DashTile> tiles, int grid) { return grid * grid - tiles.Sum(t => Math.Min(grid, t.w) * GridRows[t.z]); }

    // ---- to begin with
    static DashTile Tile(string t) { var a = t.Trim().Split(' '); var d = new DashTile { k = a[0], w = int.Parse(a[1]), z = int.Parse(a[2]) }; if (a.Length > 3 && a[3] != "-") d.s = a[3]; if (a.Length > 4) d.c = a[4]; return d; }
    static List<DashTile> TileList(string l) { return l.Split(',').Select(Tile).ToList(); }
    static DashPage Page(string name, string when, string tiles, string lying = null) { return new DashPage { name = name, when = when, p = TileList(tiles), l = lying == null ? null : TileList(lying) }; }
    static readonly Func<DashPage> MapPage = () => Page("Map", "", "place 2 1, map 2 3, speed 1 1, gear 1 1", "map 2 3, place 2 1, speed 1 2, gear 1 2");
    public static readonly KeyValuePair<string, Func<DashDesign>>[] Starters = {
        S("All-round", () => new DashDesign { pages = { Page("Drive", "", "picture 2 3, speed 1 2, gear 1 2, rpm 1 2 bar, engineLoad 1 2 bar, incline 1 1, roll 1 1"), Page("Load", "load", "payloadTonnes 2 3 bar #ffcb02, bedAngle 1 2, speed 1 2, gear 1 1, roll 1 1"), Page("Grade", "grade", "cut 2 3, trackSpeed 1 2, bladeTilt 1 2, incline 1 1, roll 1 1"), MapPage() } }),
        S("Hauler", () => new DashDesign { pages = { Page("Haul", "", "payloadTonnes 2 3 bar #ffcb02, speed 1 2 - #5ab4ff, gear 1 2, engineLoad 1 2 bar #72e6af, bedAngle 1 2 - #ff9640, roll 1 1, incline 1 1"), MapPage() } }),
        S("Digger", () => new DashDesign { pages = { Page("Dig", "", "picture 2 3, boomAngle 1 2 - #ffcb02, stickAngle 1 2 - #ffcb02, bucketTurn 1 2 - #ffcb02, slewAngle 1 2, engineLoad 2 1 bar #72e6af, roll 1 1, incline 1 1"), MapPage() } }),
        S("Dozer", () => new DashDesign { pages = { Page("Grade", "grade", "cut 2 3, bladeLift 1 2, bladeTilt 1 2, trackSpeed 1 2 - #5ab4ff, engineLoad 1 2 bar #72e6af, incline 1 1, roll 1 1"), Page("Drive", "", "picture 2 3, trackSpeed 1 2, gear 1 2, rpm 2 1 bar"), MapPage() } }),
        S("Minimal", () => new DashDesign { look = "black", pages = { Page("Drive", "", "speed 2 3, gear 1 2, payloadTonnes 1 2") } }),
        S("Big text", () => new DashDesign { size = "Big", pages = { Page("Drive", "", "speed 2 3, gear 2 3"), Page("Load", "load", "payloadTonnes 2 3 bar, bedAngle 2 2"), Page("Lean", "", "incline 2 3, roll 2 3") } }),
        S("Just the map", () => new DashDesign { pages = { Page("Map", "", "map 2 3") } }),
        S("Everything", () => new DashDesign { pages = Groups.Skip(1).Select(g => new DashPage { name = g[0] == "Arms, bed and blade" ? "Arms" : g[0] == "Grade sticks" ? "Grade" : g[0], p = g.Skip(1).Select(k => new DashTile { k = k, z = 1 }).ToList() }).Aggregate(new List<DashPage>(), (l, p) => { if (l.Count > 0 && l[l.Count - 1].p.Count + p.p.Count <= 11 && l.Count < 3) l[l.Count - 1].p.AddRange(p.p); else l.Add(p); return l; }) }) };
    static KeyValuePair<string, Func<DashDesign>> S(string n, Func<DashDesign> d) { return new KeyValuePair<string, Func<DashDesign>>(n, d); }

    // ---- whatever comes from a file or from somebody else: only what is known gets through, and nothing is too much
    static string Short(string s, int most) { s = Regex.Replace(s ?? "", @"[\p{C}\p{Zl}\p{Zp}]", " ").Trim(); return s.Length > most ? s.Substring(0, most).Trim() : s; }
    static string One(string s, string[] of, string normal) { return of.Contains(s) ? s : normal; }
    static double? Fine(double? v, double most) { return v == null || double.IsNaN(v.Value) || double.IsInfinity(v.Value) || v.Value <= 0 || v.Value > most ? null : (double?)Math.Round(v.Value, 2); }
    static List<DashTile> Clean(List<DashTile> l, int most = MostTiles) {
        var o = new List<DashTile>(); foreach (var t in l ?? new List<DashTile>()) {
            if (t == null || !Keys.Contains(t.k) || o.Any(x => x.k == t.k) || o.Count >= most) continue; bool number = IsNumber(t.k); var c = new DashTile { k = t.k, w = t.w >= 4 ? 4 : t.w == 2 ? 2 : 1, z = Math.Max(1, Math.Min(3, t.z)), s = Has(t.k, t.s) && Styles.Contains(t.s) ? t.s : "num", c = Regex.IsMatch(t.c ?? "", @"\A#[0-9a-fA-F]{6}\z") ? t.c.ToLowerInvariant() : "", lo = number ? Fine(t.lo, 1e6) : null, hi = number ? Fine(t.hi, 1e6) : null };
            if (c.lo != null && c.hi != null && c.lo > c.hi) { var x = c.lo; c.lo = c.hi; c.hi = x; } o.Add(c);
        } return o;
    }
    public static DashDesign Clean(DashDesign d) {
        if (d == null) return null; var o = new DashDesign { look = One(d.look, Looks, "normal"), night = One(d.night, new[] { "black", "red", "amber" }, "red"), auto = One(d.auto, Autos, "off"), size = One(d.size, DashLook.Sizes, "Normal"), grade = One(d.grade, Grades, "edge"), from = Math.Max(0, Math.Min(23, d.from)), to = Math.Max(0, Math.Min(23, d.to)), pad = Grids.Contains(d.pad) ? d.pad : 0, pc = Grids.Contains(d.pc) ? d.pc : 0, peaks = d.peaks, smart = d.smart, messages = d.messages };
        foreach (var p in (d.pages ?? new List<DashPage>()).Where(p => p != null).Take(MostPages)) { string n = Short(p.name, 12); o.pages.Add(new DashPage { name = n == "" ? "Page " + (o.pages.Count + 1) : n, when = One(p.when, Whens, ""), p = Clean(p.p), l = p.l == null ? null : Clean(p.l), t = p.t == null ? null : Clean(p.t, MostGrid), m = p.m == null ? null : Clean(p.m, MostGrid) }); }
        if (o.pages.Count == 0) o.pages.Add(new DashPage { name = "Page 1" }); return o;
    }
    public static DashDesign Copy(DashDesign d) { return Clean(d); }

    // ---- kept on this PC
    static readonly object gate = new object(); static DashStore store; static string FileName { get { return Path.Combine(Core.Home, "design.json"); } }
    static readonly List<string> back = new List<string>(), ahead = new List<string>(); static string lastKind = ""; static DateTime lastAt;
    static DashStore Read(DashStore s) {
        if (s == null || s.main == null) return null; s.main = Clean(s.main); var own = new Dictionary<string, DashOwn>(); foreach (var o in (s.own ?? new Dictionary<string, DashOwn>()).Where(o => o.Value != null && Regex.IsMatch(o.Key, @"\A[A-Za-z0-9_.\-]{1,120}\z")).Take(MostOwn)) { var v = o.Value; own[o.Key] = new DashOwn { name = Short(v.name, 60), design = Clean(v.design), says = Fine(v.says, 5000), really = Fine(v.really, 5000), full = Fine(v.full, 5000) }; } s.own = own;
        s.kept = (s.kept ?? new List<DashNamed>()).Where(k => k != null && k.design != null).Take(MostKept).Select(k => new DashNamed { name = Short(k.name, 24), design = Clean(k.design) }).ToList(); return s;
    }
    static DashDesign First() {                           // somebody who had picked readings in the app before keeps them
        if (DashLook.No == 0) return Clean(Starters[0].Value()); var l = Keys.Where(k => k != "place" && k != "cut" && DashLook.Shows(k)).Select(k => new DashTile { k = k, w = IsPart(k) ? 2 : 1, z = IsPart(k) ? 3 : 1 }).ToList();
        if (DashLook.Shows("bar")) l.Insert(0, new DashTile { k = "place", w = 2, z = 1 }); if (DashLook.First != "") l = l.OrderBy(t => t.k == DashLook.First ? 0 : 1).ToList(); var d = new DashDesign { size = DashLook.Size, messages = DashLook.Shows("messages") }; for (int i = 0; i < l.Count && d.pages.Count < MostPages; i += 12) d.pages.Add(new DashPage { name = "Page " + (d.pages.Count + 1), p = l.Skip(i).Take(12).ToList() }); return Clean(d);
    }
    static DashStore Mine { get { if (store == null) store = Read(Files.Get<DashStore>(FileName)) ?? new DashStore { main = First() }; return store; } }
    public static void Forget() { lock (gate) { store = null; back.Clear(); ahead.Clear(); lastKind = ""; } }      // for the checks
    static string Text(DashStore s) { return Files.Json().Serialize(new Dictionary<string, object> { { "v", 1 }, { "no", s.no }, { "on", s.on }, { "main", s.main }, { "own", s.own }, { "kept", s.kept } }); }
    static void Keep() { store.no = Math.Max(store.no + 1, (DateTime.UtcNow.Ticks - 621355968000000000) / 10000); try { Files.Put(FileName, Text(store)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    // every change goes through here, so that each can be taken back. The same kind of change within a second is one step, like a colour that is dragged
    public static void Change(string kind, Action<DashStore> change) {
        lock (gate) {
            var s = Mine; string was = Text(s); if (kind == "" || kind != lastKind || DateTime.UtcNow - lastAt > TimeSpan.FromSeconds(1)) { back.Add(was); if (back.Count > 80) back.RemoveAt(0); } lastKind = kind; lastAt = DateTime.UtcNow; ahead.Clear();
            try { change(s); s.on = true; store = Read(s); } catch { store = Read(Files.Json().Deserialize<DashStore>(was)); if (back.Count > 0) back.RemoveAt(back.Count - 1); throw; } Keep();
        }
    }
    static void Step(List<string> from, List<string> to) { lock (gate) { if (from.Count == 0) return; var s = Mine; to.Add(Text(s)); long no = s.no; store = Read(Files.Json().Deserialize<DashStore>(from[from.Count - 1])); from.RemoveAt(from.Count - 1); store.no = no; lastKind = ""; Keep(); } }
    public static void Undo() { Step(back, ahead); }
    public static void Redo() { Step(ahead, back); }
    public static bool CanUndo { get { return back.Count > 0; } }
    public static bool CanRedo { get { return ahead.Count > 0; } }
    public static long No { get { lock (gate) return Mine.no; } }
    public static bool On { get { lock (gate) return Mine.on; } }
    public static void Use(bool on) { lock (gate) { Mine.on = on; Keep(); } }
    public static T See<T>(Func<DashStore, T> look) { lock (gate) return look(Mine); }
    public static DashDesign Of(string id) { lock (gate) { DashOwn o; return id != "" && Mine.own.TryGetValue(id, out o) && o.design != null ? o.design : Mine.main; } }
    public static string Json() {                         // for the phone: the designs, and nothing about anybody
        lock (gate) { var s = Mine; return Files.Json().Serialize(new Dictionary<string, object> { { "no", s.no }, { "on", s.on }, { "main", s.main }, { "own", s.own.Where(o => o.Value.design != null).ToDictionary(o => o.Key, o => (object)o.Value.design) } }); }
    }
    // how the payload of this vehicle is put right, for the readings that go out: ,"fix":{"k":1.4,"full":28}
    public static string Fix(string id) {
        lock (gate) { DashOwn o; if (!Mine.own.TryGetValue(id, out o)) return ""; double k = o.says != null && o.really != null ? o.really.Value / o.says.Value : 1; if (k == 1 && o.full == null) return ""; Func<double, string> n = v => v.ToString("0.####", CultureInfo.InvariantCulture); return ",\"fix\":{\"k\":" + n(k) + (o.full == null ? "" : ",\"full\":" + n(o.full.Value)) + "}"; }
    }

    // ---- a design as one short code, to be sent to somebody: packed bytes with a check sum, no names of people or places in it
    const string Mark = "PG1-";
    static int Sum(byte[] b, int n) { int c = 0xFFFF; for (int i = 0; i < n; i++) { c ^= b[i] << 8; for (int k = 0; k < 8; k++) c = ((c & 0x8000) != 0 ? c << 1 ^ 0x1021 : c << 1) & 0xFFFF; } return c; }
    public static string ToCode(DashDesign d) {
        d = Clean(d); var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write((byte)1); w.Write((byte)(Array.IndexOf(Looks, d.look) | Array.IndexOf(DashLook.Sizes, d.size) << 3 | Array.IndexOf(Grades, d.grade) << 5)); w.Write((byte)((d.peaks ? 1 : 0) | (d.smart ? 2 : 0) | (d.messages ? 8 : 0) | Array.IndexOf(Autos, d.auto) << 4 | Array.IndexOf(new[] { "black", "red", "amber" }, d.night) << 6)); w.Write((byte)d.from); w.Write((byte)d.to); w.Write((byte)d.pages.Count);
        Action<List<DashTile>> tiles = l => { w.Write((byte)l.Count); foreach (var t in l) { bool warn = t.lo != null || t.hi != null; w.Write((byte)Array.IndexOf(Keys, t.k)); w.Write((byte)((t.w == 4 ? 3 : t.w) | t.z << 2 | Array.IndexOf(Styles, t.s) << 4 | (t.c != "" ? 64 : 0) | (warn ? 128 : 0))); if (t.c != "") { var c = ColorTranslator.FromHtml(t.c); w.Write(c.R); w.Write(c.G); w.Write(c.B); } if (warn) { w.Write((float)(t.lo ?? 0)); w.Write((float)(t.hi ?? 0)); } } };
        foreach (var p in d.pages) { var n = Encoding.UTF8.GetBytes(p.name); w.Write((byte)n.Length); w.Write(n); w.Write((byte)(Array.IndexOf(Whens, p.when) | (p.l != null ? 8 : 0))); tiles(p.p); if (p.l != null) tiles(p.l); }
        if (d.pad != 0 || d.pc != 0 || d.pages.Any(p => p.t != null || p.m != null)) { w.Write((byte)(d.pad | d.pc << 4)); foreach (var p in d.pages) { w.Write((byte)((p.t != null ? 1 : 0) | (p.m != null ? 2 : 0))); if (p.t != null) tiles(p.t); if (p.m != null) tiles(p.m); } }      // the iPad and the PC, at the end: an older app stops reading before it
        w.Flush(); int sum = Sum(m.ToArray(), (int)m.Length); w.Write((byte)(sum >> 8)); w.Write((byte)sum); w.Flush(); return Mark + Convert.ToBase64String(m.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
    public static DashDesign FromCode(string text) {      // null: it is not one, or a part of it is missing
        try {
            var found = Regex.Match(text ?? "", @"PG1-([A-Za-z0-9_\-\s]{10,6000})"); if (!found.Success) return null; string s = Regex.Replace(found.Groups[1].Value, @"\s", "").Replace('-', '+').Replace('_', '/'); while (s.Length % 4 != 0) s += "="; var b = Convert.FromBase64String(s); if (b.Length < 9 || Sum(b, b.Length - 2) != (b[b.Length - 2] << 8 | b[b.Length - 1])) return null;
            var r = new BinaryReader(new MemoryStream(b, 0, b.Length - 2)); if (r.ReadByte() != 1) return null; int a = r.ReadByte(), f = r.ReadByte(); var d = new DashDesign { look = Looks[a & 7], size = DashLook.Sizes[a >> 3 & 3], grade = Grades[a >> 5], peaks = (f & 1) != 0, smart = (f & 2) != 0, messages = (f & 8) != 0, auto = Autos[f >> 4 & 3], night = new[] { "black", "red", "amber" }[f >> 6], from = r.ReadByte(), to = r.ReadByte() }; int pages = r.ReadByte(); if (pages > MostPages) return null;
            Func<List<DashTile>> tiles = () => { var l = new List<DashTile>(); int n = r.ReadByte(); if (n > MostGrid) throw new InvalidDataException(); for (int i = 0; i < n; i++) { int k = r.ReadByte(), o = r.ReadByte(); var t = new DashTile { k = k < Keys.Length ? Keys[k] : "", w = (o & 3) == 3 ? 4 : o & 3, z = o >> 2 & 3, s = Styles[o >> 4 & 3] }; if ((o & 64) != 0) t.c = "#" + r.ReadByte().ToString("x2") + r.ReadByte().ToString("x2") + r.ReadByte().ToString("x2"); if ((o & 128) != 0) { float lo = r.ReadSingle(), hi = r.ReadSingle(); if (lo > 0) t.lo = lo; if (hi > 0) t.hi = hi; } l.Add(t); } return l; };
            for (int i = 0; i < pages; i++) { var n = r.ReadBytes(r.ReadByte()); int o = r.ReadByte(); var p = new DashPage { name = Encoding.UTF8.GetString(n), when = Whens[o & 3], p = tiles() }; if ((o & 8) != 0) p.l = tiles(); d.pages.Add(p); }
            if (r.BaseStream.Position < r.BaseStream.Length) { int b_ = r.ReadByte(); d.pad = b_ & 15; d.pc = b_ >> 4; foreach (var p in d.pages) { int o = r.ReadByte(); if ((o & 1) != 0) p.t = tiles(); if ((o & 2) != 0) p.m = tiles(); } }
            return Clean(d);
        } catch (Exception) { return null; }
    }
}
