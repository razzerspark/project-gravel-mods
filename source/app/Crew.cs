// Project Gravel Mod Manager, Crew Sync: guests see the host's map, zones and rules, when the host allows it. Made by razzerspark.
// The host's app decides what is shared and writes it down; the crew_sync mod carries it (source/mods/crew_line.h says how). A guest's app
// takes nothing for granted that comes in: every number, name and list is checked before it is shown.
// While synced the map shows the host's zones instead of the guest's own. The own ones are not touched, and nothing of the host is kept.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

class CrewRules {
    public int Each, Site, Modded; public bool Locked; public string Q = ""; public int Allowed, Known;
    public List<string> Blocked = new List<string>(); public List<KeyValuePair<string, int>> Most = new List<KeyValuePair<string, int>>();
}
class CrewPicture { public int W, H; public double CX, CZ, Size, Turn; public bool Mirrored; }
class CrewSite { public string Site = ""; public CrewPicture Picture; public List<Place> Zones = new List<Place>(); public CrewRules Rules = new CrewRules(); }

// How it is written down: lists in lists, no names of fields. Whatever does not fit is refused as a whole
static class CrewPaper {
    public const int Most = 256 * 1024, MostZones = 60, MostCars = 512;
    static void Need(bool good) { if (!good) throw new InvalidDataException(); }
    static object[] Row(object o, int n) { var a = o as object[]; Need(a != null && (n < 0 || a.Length == n)); return a; }
    static int Whole(object o, int min, int max) { Need(o is int && (int)o >= min && (int)o <= max); return (int)o; }
    static double Real(object o, double most) { Need(o is int || o is decimal || o is double); double d = Convert.ToDouble(o, CultureInfo.InvariantCulture); Need(!double.IsNaN(d) && Math.Abs(d) <= most); return d; }
    static bool Yes(object o) { Need(o is bool); return (bool)o; }
    static string Name(object o, bool empty = false) { var s = o as string; Need(s != null && s == Places.Tidy(s) && (empty || s != "")); return s; }
    static object Parse(string t) { Need(t.Length <= Most); var j = Files.Json(); j.MaxJsonLength = Most; j.RecursionLimit = 8; try { return j.DeserializeObject(t); } catch (Exception) { throw new InvalidDataException(); } }
    public static object[] Zone(Place p) {
        return new object[] { Places.Tidy(p.Name), p.X, p.Z, p.R, p.On, p.Free, p.Light, p.Keep, Places.ColourOf(p), p.Stay() == 5 ? 0 : p.Stay(), p.Shaped ? p.Points.SelectMany(q => new object[] { (int)Math.Round(q[0] * 10), (int)Math.Round(q[1] * 10) }).ToArray() : null };
    }
    static Place Zone(object o, string site) {
        var a = Row(o, 11); var p = new Place { Site = site, Name = Name(a[0]), X = Whole(a[1], -9999999, 9999999), Z = Whole(a[2], -9999999, 9999999), R = Whole(a[3], 1, 9999999), On = Yes(a[4]), Free = Yes(a[5]), Light = Yes(a[6]), Keep = Yes(a[7]), Colour = a[8] as string, Seconds = Whole(a[9], 0, 30) };
        Need(!(p.Free && p.Light) && p.Colour == Places.ColourOf(p) && (p.Seconds == 0 || Place.Stays.Contains(p.Seconds)));
        if (a[10] != null) { var c = Row(a[10], -1); Need(c.Length % 2 == 0 && c.Length >= 6 && c.Length <= 2 * Place.MostCorners); var l = new List<double[]>(); for (int i = 0; i < c.Length; i += 2) l.Add(new[] { Whole(c[i], -99999999, 99999999) / 10.0, Whole(c[i + 1], -99999999, 99999999) / 10.0 }); p.Shape(l); } else Need(p.R <= 5000);
        return p;
    }
    public static string Key(Place p) { using (var s = SHA256.Create()) return string.Concat(s.ComputeHash(Encoding.UTF8.GetBytes(Files.Json().Serialize(Zone(p)))).Take(8).Select(b => b.ToString("x2")).ToArray()); }
    public static string Write(CrewSite s) {
        var q = s.Picture; var r = s.Rules;
        return Files.Json().Serialize(new object[] { 1, Places.Tidy(s.Site), q == null ? null : new object[] { q.W, q.H, q.CX, q.CZ, q.Size, q.Turn, q.Mirrored }, s.Zones.Take(MostZones).Select(p => (object)Zone(p)).ToArray(),
            new object[] { r.Each, r.Site, r.Modded, r.Locked, Places.Tidy(r.Q), r.Allowed, r.Known, r.Blocked.Take(60).Select(n => (object)Places.Tidy(n)).ToArray(), r.Most.Take(60).Select(m => (object)new object[] { Places.Tidy(m.Key), m.Value }).ToArray() } });
    }
    public static CrewSite Read(string text) {
        var a = Row(Parse(text), 5); Need(Whole(a[0], 1, 1) == 1); var s = new CrewSite { Site = Name(a[1]) };
        if (a[2] != null) { var q = Row(a[2], 7); s.Picture = new CrewPicture { W = Whole(q[0], 1, 4096), H = Whole(q[1], 1, 4096), CX = Real(q[2], 1e7), CZ = Real(q[3], 1e7), Size = Real(q[4], 1e5), Turn = Real(q[5], 100), Mirrored = Yes(q[6]) }; Need(s.Picture.Size > 1e-6); }
        var z = Row(a[3], -1); Need(z.Length <= MostZones); s.Zones = z.Select(o => Zone(o, s.Site)).ToList();
        var r = Row(a[4], 9); s.Rules = new CrewRules { Each = Whole(r[0], 0, 9999), Site = Whole(r[1], 0, 9999), Modded = Whole(r[2], 0, 9999), Locked = Yes(r[3]), Q = Name(r[4], true), Allowed = Whole(r[5], 0, 99999), Known = Whole(r[6], 0, 99999) };
        var b = Row(r[7], -1); var m = Row(r[8], -1); Need(b.Length <= 60 && m.Length <= 60); s.Rules.Blocked = b.Select(o => Name(o)).ToList(); s.Rules.Most = m.Select(o => { var w = Row(o, 2); return new KeyValuePair<string, int>(Name(w[0]), Whole(w[1], 0, 9999)); }).ToList(); return s;
    }
    public static string Dots(Core.LiveGame g) {          // no Steam accounts: names and places only
        return Files.Json().Serialize(new object[] { 1, g.Players.Take(8).Select(p => (object)new object[] { p.Place, Places.Tidy(p.Place == 0 && p.Name == "You" ? "" : p.Name), p.X, p.Z }).ToArray(), g.Machines.Take(MostCars).Select(m => (object)new object[] { Places.Tidy(m.Name), m.X, m.Z, m.Driver }).ToArray() });
    }
    public static Core.LiveGame Dots(string text) {
        var a = Row(Parse(text), 3); Need(Whole(a[0], 1, 1) == 1); var g = new Core.LiveGame { State = "synced" }; var p = Row(a[1], -1); var m = Row(a[2], -1); Need(p.Length <= 8 && m.Length <= MostCars);
        foreach (var o in p) { var w = Row(o, 4); g.Players.Add(new Core.Player { Place = Whole(w[0], 0, 7), Name = Name(w[1], true), Steam = "", X = Whole(w[2], -9999999, 9999999), Z = Whole(w[3], -9999999, 9999999) }); }
        foreach (var o in m) { var w = Row(o, 4); g.Machines.Add(new Core.Machine { Name = Name(w[0], true), Id = "", Serial = "", X = Whole(w[1], -9999999, 9999999), Z = Whole(w[2], -9999999, 9999999), Driver = Whole(w[3], -1, 7), Owner = -1 }); }
        return g;
    }
    // what a guest wants changed: ["add", zone], ["set", key, zone] or ["del", key], each behind the name of the site
    public static string Wish(string site, string what, string key, Place p) { return Files.Json().Serialize(new object[] { site, what, key, p == null ? null : (object)Zone(p) }); }
    public static void Wish(string text, out string site, out string what, out string key, out Place p) {
        var a = Row(Parse(text), 4); site = Name(a[0]); what = a[1] as string; key = a[2] as string; Need((what == "add" || what == "set" || what == "del") && key != null && key.Length <= 16); p = a[3] == null ? null : Zone(a[3], site); Need((p == null) == (what == "del"));
    }
}

static class Crew {
    public const string ModId = "crew_sync";
    public class Person { public string Steam = "", Name = ""; public bool Allow, Stop, Edit; }
    public class Kept { public string Mode = "ask", Zones = "nobody"; public bool Share, Picture = true, Dots = true; public List<Person> People = new List<Person>(); }
    public class Guest { public string Steam = "", Name = "", State = ""; public bool Edit, On; }
    // what the mod says
    public static string Role = "", Link = ""; public static bool Alive, MayEdit, Placed; public static int MyPlace, MyX, MyZ; static readonly List<string> on = new List<string>(); static List<string[]> asked = new List<string[]>(); static readonly Dictionary<string, string[]> heard = new Dictionary<string, string[]>();
    // what the host set
    static Kept kept; public static Kept Set { get { if (kept == null) { kept = Files.Get<Kept>(Files.In("crew.json")) ?? new Kept(); if (kept.People == null) kept.People = new List<Person>(); kept.People.RemoveAll(p => p == null || p.Steam == null || p.Steam.Length != 17); if (!new[] { "ask", "all" }.Contains(kept.Mode)) kept.Mode = "ask"; if (!new[] { "nobody", "pick", "all" }.Contains(kept.Zones)) kept.Zones = "nobody"; } return kept; } }
    public static void Save() { Files.Put(Files.In("crew.json"), Files.Json().Serialize(Set)); again = true; }
    public static void Fresh() { kept = null; before = null; looked = false; outSite = Now = siteText = dotsText = ""; sentPicture = null; }
    // what a guest has
    public static bool Join; public static CrewSite Site; public static Core.LiveGame Dots; public static byte[] Picture; public static int PictureNo; public static string Told = ""; public static bool Synced { get { return Role == "guest" && Link == "synced" && Site != null; } }
    public static bool Basic { get { return Role == "guest" && !Synced; } }      // a guest who sees nothing of the host: an empty map with only the own spot
    static List<Place> shown; static List<Place> base_ = new List<Place>(); static readonly Dictionary<uint, DateTime> open = new Dictionary<uint, DateTime>(); static readonly Dictionary<uint, string> wishes = new Dictionary<uint, string>(); static uint lastNo; static bool siteNew;
    public static List<Place> Shown { get { return Role == "guest" ? shown ?? (shown = new List<Place>()) : null; } set { shown = value; } }
    static string wrote = "", siteText = "", dotsText = ""; static DateTime wroteAt; static bool again; static readonly Dictionary<string, long> stamps = new Dictionary<string, long>(); static readonly List<string[]> answers = new List<string[]>(); static string lastRun = "";
    public static Action<string> Say = delegate { };

    static string At(string file) { return Path.Combine(Core.ModDir(ModId), file); }
    static readonly UTF8Encoding Plain = new UTF8Encoding(false);
    static void Put(string file, byte[] b) { string p = At(file), n = p + ".app"; File.WriteAllBytes(n, b); if (File.Exists(p)) File.Replace(n, p, null); else File.Move(n, p); }
    static bool Get(string file, long most, out byte[] b) {      // only what is new
        b = null; var f = new FileInfo(At(file)); if (!f.Exists) { stamps.Remove(file); return false; } long s = f.LastWriteTimeUtc.Ticks ^ f.Length << 40, was; if (f.Length > most || stamps.TryGetValue(file, out was) && was == s) return false;
        try { using (var r = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { b = new byte[f.Length]; int n = 0, k; while (n < b.Length && (k = r.Read(b, n, b.Length - n)) > 0) n += k; if (n != b.Length) return false; } } catch (IOException) { return false; }
        stamps[file] = s; return true;
    }
    static void ReadNow(bool running) {
        string text = ""; try { var f = new FileInfo(At("now.txt")); Alive = running && f.Exists && DateTime.UtcNow - f.LastWriteTimeUtc < TimeSpan.FromSeconds(8); if (Alive) text = Core.ReadShared(f.FullName); } catch { Alive = false; }
        var rows = text.Split('\n').Select(r => r.Split('\t')).ToList(); if (Alive && (!text.StartsWith("crew\t1\n") || !rows.Any(r => r[0] == "end"))) return;      // in the middle of a write: the next look is in a second
        Role = Link = ""; MayEdit = Placed = false; on.Clear(); asked = new List<string[]>(); Wages.Clear(); if (!Alive) return; int no, x, z;
        foreach (var r in rows) {
            if (r[0] == "state" && r.Length == 2) Role = r[1] == "alone" ? "" : r[1]; else if (r[0] == "link" && r.Length == 2) Link = r[1]; else if (r[0] == "edit" && r.Length == 2) MayEdit = r[1] == "1"; else if (r[0] == "guest" && r.Length == 2) on.Add(r[1]);
            else if (r[0] == "asked" && r.Length >= 4) asked.Add(new[] { r[1], r[2], string.Join("\t", r.Skip(3).ToArray()) }); else if (r[0] == "answer" && r.Length == 4) heard[r[1]] = r;
            else if (r[0] == "pays" || r[0] == "name" || r[0] == "purse" || r[0] == "wage" || r[0] == "pay" || r[0] == "canpay" || r[0] == "terms" || r[0] == "got") Wages.Row(r);
            else if (r[0] == "me" && r.Length == 4 && int.TryParse(r[1], out no) && int.TryParse(r[2], out x) && int.TryParse(r[3], out z)) { Placed = true; MyPlace = no; MyX = x; MyZ = z; }
        }
    }

    // ---- once a second
    public static void Look(Core.LiveGame game, bool running) {
        bool visits = game != null ? game.State == "guest" : running && Dash.Guest;      // without the mod, Host Tools or Live Dash may still know it
        if (Core.Game == "" || Core.Installed(ModId) == "") { Role = visits ? "guest" : ""; Link = ""; Alive = MayEdit = Placed = Join = false; Wages.Clear(); Wages.Leave(); Drop(); return; }
        ReadNow(running); if (!Alive && visits) Role = "guest"; if (Role == "guest" && Link == "moved" && Join) { Join = false; Say(Lang.Of("This is another game. Click SYNC again if you want to see this host's map.")); } string run = game == null ? "" : game.Run; if (run != lastRun && run != "") { lastRun = run; answers.Clear(); }
        var t = new StringBuilder("crew\t1\n"); bool host = game != null && (game.State == "hosting" || game.State == "alone");
        Wages.Look(game, DateTime.UtcNow); if (Role == "guest") Guest_(t); else { Join = false; Wages.Leave(); Drop(); if (Set.Share && host) Host(game, t); }
        t.Append("end\n"); string s = t.ToString(); if (s == wrote && !again && DateTime.UtcNow - wroteAt < TimeSpan.FromSeconds(5)) return;
        if (!running && s == wrote) return; try { Put("me.txt", Plain.GetBytes(s)); wrote = s; wroteAt = DateTime.UtcNow; again = false; } catch { }
    }
    public static void Stop() { try { if (wrote != "" && wrote != "crew\t1\nend\n") Put("me.txt", Plain.GetBytes("crew\t1\nend\n")); } catch { } }      // the app is closed

    // ---- the host
    public static string StateOf(Person p) { return p != null && p.Stop ? "no" : Set.Mode == "all" || p != null && p.Allow ? "yes" : "wait"; }
    public static bool EditOf(Person p) { return StateOf(p) == "yes" && (Set.Zones == "all" || Set.Zones == "pick" && p != null && p.Edit); }
    public static Person Of(string steam, bool make = false) { var p = Set.People.FirstOrDefault(x => x.Steam == steam); if (p == null && make) { p = new Person { Steam = steam }; Set.People.Add(p); while (Set.People.Count > 300) Set.People.RemoveAt(0); } return p; }
    public static List<Guest> Guests(Core.LiveGame g) {   // who is here, with the mod or without
        var l = new List<Guest>(); if (g != null) foreach (var p in g.Players.Where(p => p.Place != 0 && p.Steam.Length == 17)) l.Add(new Guest { Steam = p.Steam, Name = p.Name });
        foreach (var s in on) if (!l.Any(p => p.Steam == s)) l.Add(new Guest { Steam = s, Name = Of(s) != null && Of(s).Name != "" ? Of(s).Name : "A player" });
        foreach (var x in l) { var p = Of(x.Steam); x.On = on.Contains(x.Steam); x.State = StateOf(p); x.Edit = EditOf(p); } return l;
    }
    static readonly HashSet<string> told = new HashSet<string>();
    static void Host(Core.LiveGame g, StringBuilder t) {
        string site = Core.SiteName(true); if (site == "Unknown site") site = "";      // looked up now: a remembered name may be that of the last world
        foreach (var x in Guests(g)) { t.Append("guest\t" + x.Steam + "\t" + x.State + "\t" + (x.Edit ? "1" : "0") + "\n"); if (x.On && x.State == "wait" && told.Add(g.Run + x.Steam)) { Say(Lang.Fill("{0} wants to see your map. Open Crew Sync.", x.Name)); Note.Show("join", Lang.Fill("{0} wants to see your map", x.Name), "Open Players, Crew Sync to allow it."); } }
        foreach (var a in asked) if (!answers.Any(w => w[0] == a[0] && w[1] == a[1])) { bool ok; string say; try { say = Grant(a[0], a[2], site); ok = true; } catch (Oops e) { ok = false; say = e.Message; } catch { ok = false; say = "The host could not do that."; } answers.Add(new[] { a[0], a[1], ok ? "ok" : "no", say }); }
        Wages.Lines(g, t);
        while (answers.Count > 80) answers.RemoveAt(0); foreach (var w in answers) t.Append("answer\t" + string.Join("\t", w) + "\n");
        if (site == "") return; Now = site; Show(site); var s = new CrewSite { Site = site, Zones = Places.All.Where(p => p.Site == site).ToList(), Picture = Set.Picture && PictureSite == site ? Laid : null, Rules = RulesNow() };
        string a1 = CrewPaper.Write(s), a2 = Set.Dots ? CrewPaper.Dots(g) : "[1,[],[]]";
        try { if (a1 != siteText || !File.Exists(At("out_site.txt"))) { Put("out_site.txt", Plain.GetBytes(a1)); siteText = a1; } if (a2 != dotsText || !File.Exists(At("out_dots.txt"))) { Put("out_dots.txt", Plain.GetBytes(a2)); dotsText = a2; }
            var j = s.Picture == null ? new byte[0] : Jpeg; if (j != null && (j != sentPicture || !File.Exists(At("out_map.jpg")))) { Put("out_map.jpg", j); sentPicture = j; } outSite = site; } catch { }
        if (outSite == site) t.Append("share\ton\n");      // never before what lies there is about this world
    }
    static string outSite = ""; public static string Now = "";      // Now: the site that is shared
    static byte[] sentPicture; static CrewRules rules = new CrewRules(); static DateTime rulesAt;
    public static CrewRules RulesNow() {
        if (DateTime.UtcNow - rulesAt < TimeSpan.FromSeconds(3)) { rules.Locked = Core.Locked; return rules; } rulesAt = DateTime.UtcNow; var r = new CrewRules { Locked = Core.Locked }; Func<string, int> n = k => { int v; return int.TryParse(Core.GetIni("host_tools", k) ?? "0", out v) && v > 0 && v < 9999 ? v : 0; };
        bool tools = Core.Installed("host_tools") != ""; if (tools) { r.Each = n("vehicles per player"); r.Site = n("vehicles on the site"); r.Modded = n("modded vehicles"); } var all = Core.Whitelist(); Func<string, string> name = id => { if (id.StartsWith("=")) return id.Substring(1); var v = all.FirstOrDefault(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase)); return v == null ? id : v.Name; };
        if (Core.Installed("vehicle_whitelist") != "") { r.Known = Math.Min(99999, all.Count); r.Allowed = all.Count(v => v.Allowed); r.Blocked = all.Where(v => !v.Allowed).Select(v => Places.Tidy(v.Name)).Where(x => x != "").Take(60).ToList(); }
        if (tools) try { r.Most = Core.Limits().Where(p => p.Value < 9999 && Places.Tidy(name(p.Key)) != "").Select(p => new KeyValuePair<string, int>(name(p.Key), p.Value)).Take(60).ToList(); } catch { }
        if (Core.Installed("zz_q_vehicle") != "") r.Q = name(Core.GetIni("zz_q_vehicle", "q vehicle") ?? "truck"); return rules = r;
    }
    // a guest asks for a change of the zones. The mod has looked at the right already; so does this, as the host may just have changed it
    internal static string Grant(string steam, string text, string here) {
        var who = Of(steam); if (!EditOf(who)) throw new Oops("The host has locked the zones."); string site, what, key; Place p; try { CrewPaper.Wish(text, out site, out what, out key, out p); } catch (InvalidDataException) { throw new Oops("The host could not read that."); }
        if (site != here || here == "") throw new Oops("The host is on another site now."); var old = what == "add" ? null : Places.All.FirstOrDefault(z => z.Site == site && CrewPaper.Key(z) == key); if (what != "add" && old == null) throw new Oops("Somebody else changed that zone. Try again."); string name = who == null || who.Name == "" ? "A guest" : who.Name;
        if (what == "add" && Places.All.Any(z => z.Site == site && CrewPaper.Key(z) == CrewPaper.Key(p))) return "Done"; Keep(site);
        if (what == "add") { if (Places.All.Count(z => z.Site == site) >= CrewPaper.MostZones) throw new Oops("There are 60 zones on this site already."); Places.All.Add(p); }
        else if (what == "del") Places.All.Remove(old); else { old.Name = p.Name; old.X = p.X; old.Z = p.Z; old.R = p.R; old.On = p.On; old.Free = p.Free; old.Light = p.Light; old.Keep = p.Keep; old.Colour = p.Colour; old.Seconds = p.Seconds; old.Points = p.Points; }
        Places.Save(); Say(Lang.Fill(what == "add" ? "{0} added the zone {1}" : what == "del" ? "{0} removed the zone {1}" : "{0} changed the zone {1}", name, (p ?? old).Name)); return "Done";
    }

    // how the zones were before guests changed any: once for each game, so that the host can always go back
    public class Before { public string Site = "", Run = ""; public List<Place> Zones = new List<Place>(); }
    static Before before; static bool looked; public static Before Was { get { if (!looked) { looked = true; before = Files.Get<Before>(Files.In("crew-zones.json")); if (before != null && (before.Site == null || before.Zones == null)) before = null; } return before; } }
    static void Keep(string site) {
        if (Was != null && Was.Site == site && Was.Run == lastRun) return; var b = new Before { Site = site, Run = lastRun, Zones = Places.All.Where(z => z.Site == site).Select(Copy).ToList() };
        try { Files.Put(Files.In("crew-zones.json"), Files.Json().Serialize(b)); } catch { throw new Oops("The host could not do that."); } before = b;      // no way back: no change
    }
    public static void PutBack() {
        var b = Was; if (b == null) return; Places.All.RemoveAll(z => z.Site == b.Site); Places.All.AddRange(b.Zones.Where(z => z != null && z.Site == b.Site && !string.IsNullOrWhiteSpace(z.Name)).Select(z => { if (z.Points != null) { if (Place.Fine(z.Points)) z.Shape(z.Points); else z.Points = null; } return z; })); Places.Save(); before = null; again = true; try { File.Delete(Files.In("crew-zones.json")); } catch { }
    }

    // ---- the picture, small enough to send, for guests and for the dashboard
    public static byte[] Jpeg; public static CrewPicture Laid; public static string PictureSite = ""; public static int JpegNo; static string pictureKey = ""; static bool drawing; static DateTime mapsAt; static GravelMaps maps;
    public static Func<GravelMaps> Open = () => null;     // the window's own list, once the map was opened
    public static void Show(string site) {
        if (drawing) return; var m = Open(); if (m == null) { if (maps == null || DateTime.UtcNow - mapsAt > TimeSpan.FromSeconds(30)) { maps = GravelMaps.Read(); mapsAt = DateTime.UtcNow; } m = maps; }
        GravelPhoto ph; m.Photos.TryGetValue(site, out ph); if (ph == null || !ph.Ready || !ph.Checked || !(ph.Size > 0) || ph.Id == null) { if (pictureKey != "") { pictureKey = ""; Jpeg = null; Laid = null; PictureSite = ""; } return; }
        string key = site + "|" + ph.Id + "|" + ph.CX.ToString("R") + "|" + ph.CZ.ToString("R") + "|" + ph.Size.ToString("R") + "|" + ph.Turn.ToString("R") + ph.Mirrored; if (key == pictureKey) return; pictureKey = key; drawing = true; string file; try { file = ph.FileName(); } catch { drawing = false; return; } var q = new CrewPicture { CX = ph.CX, CZ = ph.CZ, Size = ph.Size, Turn = ph.Turn, Mirrored = ph.Mirrored };
        ThreadPool.QueueUserWorkItem(delegate {
            byte[] done = null; try { var b = GravelPhoto.Bytes(file); int wide; using (var s = new MemoryStream(b, false)) using (var i = Image.FromStream(s, false, false)) wide = i.Width; using (var small = GravelPhoto.Decode(b, true, 1600)) { q.W = small.Width; q.H = small.Height; q.Size *= wide / (double)small.Width; done = Pack(small); } } catch { }
            if (done != null) { Laid = q; Jpeg = done; PictureSite = site; JpegNo++; } else { PictureSite = ""; Laid = null; Jpeg = null; } drawing = false;
        });
    }
    static byte[] Pack(Bitmap b) {
        var jpg = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
        foreach (long quality in new long[] { 82, 65, 45, 25 }) using (var s = new MemoryStream()) using (var how = new EncoderParameters(1)) { how.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality); b.Save(s, jpg, how); if (s.Length < 1200 * 1024) return s.ToArray(); } return null;
    }

    // ---- a guest
    public static int Turn;                               // counts the lines to a host: what was undone or held on one is nothing on the next
    static void Drop() { if (Site != null) Turn++; Site = null; Dots = null; Picture = null; shown = null; base_ = new List<Place>(); open.Clear(); wishes.Clear(); heard.Clear(); foreach (var f in new[] { "in_site.txt", "in_dots.txt", "in_map.jpg" }) stamps.Remove(f); }
    static void Guest_(StringBuilder t) {
        if (Join) t.Append("join\t1\n"); else Wages.Leave(); if (!Join || Link != "synced") { Drop(); return; } Wages.Visit(t, DateTime.UtcNow); byte[] b;
        try { if (Get("in_site.txt", CrewPaper.Most, out b)) { Site = CrewPaper.Read(new UTF8Encoding(false, true).GetString(b)); siteNew = true; } } catch (Exception) { if (Site == null) Told = "The host's site could not be read."; }
        try { if (Get("in_dots.txt", 64 * 1024, out b)) { Dots = CrewPaper.Dots(new UTF8Encoding(false, true).GetString(b)); foreach (var p in Dots.Players) if (p.Name == "") p.Name = p.Place == 0 ? Lang.Of("Host") : Lang.Of("A player"); } } catch (Exception) { }
        try { if (Get("in_map.jpg", 2 * 1024 * 1024, out b)) { Picture = b.Length == 0 ? null : b; PictureNo++; } } catch (Exception) { }
        foreach (var a in heard.Values.ToList()) { uint no; if (!uint.TryParse(a[1], out no) || !open.Remove(no)) continue; wishes.Remove(no); siteNew = true; if (a[2] != "ok") Say(Lang.Fill("The host said no: {0}", Lang.Of(a[3]))); }
        foreach (var no in open.Where(o => DateTime.UtcNow - o.Value > TimeSpan.FromSeconds(10)).Select(o => o.Key).ToList()) { open.Remove(no); wishes.Remove(no); siteNew = true; Say(Lang.Of("The host did not answer. The zones are as the host has them.")); }
        if (siteNew && Site != null && open.Count == 0) { siteNew = false; Lay(); } foreach (var w in wishes.OrderBy(w => w.Key)) t.Append("ask\t" + w.Key + "\t" + w.Value + "\n");
    }
    static void Lay() {                                   // what did not change stays the same object, so that a zone in hand is not lost
        var had = (shown ?? new List<Place>()).GroupBy(CrewPaper.Key).ToDictionary(g => g.Key, g => new Queue<Place>(g)); var l = new List<Place>(); foreach (var z in Site.Zones) { Queue<Place> q; l.Add(had.TryGetValue(CrewPaper.Key(z), out q) && q.Count > 0 && q.Peek().Site == z.Site ? q.Dequeue() : Copy(z)); } shown = l; Remember();
    }
    static void Remember() { base_ = shown.Select(Copy).ToList(); }
    static Place Copy(Place p) { return Files.Json().Deserialize<Place>(Files.Json().Serialize(p)); }      // what is changed on the map never changes what the host said
    public static void AskHost() {                        // the map changed the host's list: that is a question, not a change
        if (!Synced || !MayEdit) { siteNew = true; if (Site != null) Lay(); throw new Oops("The host has locked the zones."); }
        var was = base_.Select(CrewPaper.Key).ToList(); var fresh = new List<Place>(); foreach (var p in shown) if (!was.Remove(CrewPaper.Key(p))) fresh.Add(p); int n = Math.Min(was.Count, fresh.Count);
        for (int i = 0; i < n; i++) Wish("set", was[i], fresh[i]); foreach (var k in was.Skip(n)) Wish("del", k, null); foreach (var p in fresh.Skip(n)) Wish("add", "", p); Remember(); again = true;
    }
    static void Wish(string what, string key, Place p) { uint no = Math.Max(lastNo + 1, (uint)((DateTime.UtcNow - new DateTime(2026, 1, 1)).TotalSeconds * 4)); lastNo = no; open[no] = DateTime.UtcNow; wishes[no] = CrewPaper.Wish(Site.Site, what, key, p); }

    public static string Mark() { return Role + Link + MayEdit + Alive + Join + on.Count + asked.Count + PictureNo; }

    // ---- for the dashboard's map
    public static string DashMap(Core.LiveGame game) {
        CrewSite s = null; Core.LiveGame dots = null; string state = "off", why = ""; int no = 0; CrewPicture pic = null; int me = -1;
        if (Synced) { state = "synced"; s = new CrewSite { Site = Site.Site, Zones = shown ?? Site.Zones }; dots = Dots; me = MyPlace; pic = Picture == null ? null : Site.Picture; no = PictureNo; }
        else if (Role == "guest" || game != null && game.State == "guest") { state = "basic"; why = Core.Installed(ModId) == "" ? "none" : !Join ? "ask" : Link; }
        else if (game != null) { string site = Core.SiteName(true); if (site != "Unknown site") { Show(site); state = "host"; s = new CrewSite { Site = site, Zones = Places.All.Where(p => p.Site == site).ToList() }; if (PictureSite == site) { pic = Laid; no = JpegNo; } } dots = game; me = 0; }
        var o = new Dictionary<string, object> { { "state", state }, { "why", why }, { "site", s == null ? "" : s.Site } }; if (Placed) o["me"] = new[] { MyX, MyZ };
        o["zones"] = s == null ? new object[0] : s.Zones.Where(p => p.On).Select(p => (object)new Dictionary<string, object> { { "n", p.Name }, { "c", Places.ColourOf(p) }, { "x", p.X }, { "z", p.Z }, { "r", p.R }, { "p", p.Points }, { "w", p.Free ? 2 : p.Light ? 1 : 0 } }).ToArray();
        o["people"] = dots == null ? new object[0] : dots.Players.Select(p => { var car = dots.Machines.FirstOrDefault(m => m.Driver == p.Place); return (object)new Dictionary<string, object> { { "n", p.Name }, { "x", car == null ? p.X : car.X }, { "z", car == null ? p.Z : car.Z }, { "me", p.Place == me }, { "car", car == null ? "" : car.Name } }; }).ToArray();
        o["cars"] = dots == null ? new object[0] : dots.Machines.Where(m => m.Driver < 0).Select(m => (object)new Dictionary<string, object> { { "n", m.Name }, { "x", m.X }, { "z", m.Z } }).ToArray();
        if (pic != null) o["pic"] = new Dictionary<string, object> { { "no", state[0] + no.ToString() }, { "w", pic.W }, { "h", pic.H }, { "cx", pic.CX }, { "cz", pic.CZ }, { "size", pic.Size }, { "turn", pic.Turn }, { "mir", pic.Mirrored } }; return Files.Json().Serialize(o);
    }
    public static byte[] DashPicture { get { return Role == "guest" ? Picture : Jpeg; } }
}
