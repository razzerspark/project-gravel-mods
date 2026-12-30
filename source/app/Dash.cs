// Project Gravel Mod Manager, Live Dash: the dashboard for a second screen, served to the browser on this PC (and to a phone, see Phone.cs).
// The page itself lies in dash/ just as it was designed; here is what feeds it, by its own INTEGRATION.md: server-sent events with
// a whole snapshot each time, left out what is not known. Nothing can be sent to it, and this door is open to 127.0.0.1 only.
// Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

static partial class Dash {
    public const string ModId = "live_dash"; const int OldAfter = 2500, Seats = 8;      // milliseconds a reading counts, browser windows at once
    // the game's own vehicles and the design made for each; all others get the general one
    static readonly Dictionary<string, string> Design = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "excavator", "excavator" }, { "large_loader", "wheel-loader" }, { "hauler", "articulated-dump-truck" }, { "dozer", "bulldozer" }, { "compactor", "road-roller" }, { "truck", "pickup-truck" }, { "hooklift", "hooklift-truck" } };
    // a modded one the game has no kind of its own for: by the words in its name and id, as on the Vehicles page
    static readonly Dictionary<string, string> ByWords = new Dictionary<string, string> { { "Excavators", "excavator" }, { "Wheel loaders", "wheel-loader" }, { "Haul trucks", "articulated-dump-truck" }, { "Bulldozers", "bulldozer" }, { "Rollers and compactors", "road-roller" }, { "Light vehicles", "pickup-truck" } };
    // what the mod may say, and the page's own name for it (js/vehicles.js has its unit). A name that is not here is never passed on.
    static readonly string[] Numbers = { "speed", "trip", "rpm", "trackSpeed", "engineLoad", "throttle", "gear", "brake", "incline", "roll", "grade" };
    // from the third block: load, joints, blade and grade hold. Yes or no is said as On and Off.
    static readonly string[] More = { "payloadTonnes", "bedAngle", "gateAngle", "boomAngle", "stickAngle", "bucketTurn", "slewAngle", "bladeLift", "bladePitch", "bladeTurn", "bladeTilt", "armAngle", "bend", "hookSwing", "hookSlide", "holdHeight", "holdOffset", "gradeDiff", "gradeTilt", "gradeGroup", "gradeMode", "nearGroup", "nearSticks" }, YesNo = { "vibration", "holdGrade", "tiltLock", "hookLocked" };
    static readonly string[] Groups = { "Red", "Blue", "Yellow", "Green", "Black", "Purple", "Pink", "Cyan" }, Modes = { "free", "sticks", "level" };      // the game's own names and order
    static string Said(string key, double v) { if (key == "gradeGroup" || key == "nearGroup" || key == "gradeMode") { var l = key == "gradeMode" ? Modes : Groups; int i = (int)v; return "\"" + l[i >= 0 && i < l.Length ? i : 0] + "\""; } return YesNo.Contains(key) ? v == 0 ? "\"Off\"" : "\"On\"" : key == "gear" ? v < 1 ? "\"R\"" : "\"" + v.ToString("0", CultureInfo.InvariantCulture) + "\"" : key == "brake" ? v == 0 ? "\"Released\"" : "\"Set\"" : v.ToString("0.###", CultureInfo.InvariantCulture); }
    static readonly Dictionary<string, string> Kinds = new Dictionary<string, string> { { "html", "text/html; charset=utf-8" }, { "css", "text/css; charset=utf-8" }, { "js", "text/javascript; charset=utf-8" }, { "svg", "image/svg+xml" }, { "png", "image/png" } };
    static readonly string[] Files = { "index.html", "preview.html", "css/dash.css", "js/old.js", "js/vehicles.js", "js/adapter.js", "js/dash.js", "js/map.js", "js/phone.js", "js/custom.js", "js/grade.js", "js/explain.js", "js/design.js", "css/design.css", "css/custom.css", "assets/icon.svg", "assets/icon.png" };

    public static volatile string Mine = "";                // "id <tab> number" of what the host drives, by the Vehicles page
    public class Shot { public string No; public bool Still; public object Pose; public string State = "waiting", Reason = "", Id = "", Name = "", Type = "", Json = ""; public long At; public Dictionary<string, double> Values = new Dictionary<string, double>(); public Dictionary<string, string> Where = new Dictionary<string, string>(); public bool Driving { get { return State == "active" || State == "unsupported"; } } }
    static readonly object gate = new object(); static readonly List<TcpClient> open = new List<TcpClient>();
    static TcpListener ear; static int turn, watching; static volatile Shot last = new Shot(); static long number; static volatile Dictionary<string, string> names = new Dictionary<string, string>();
    public static string Trouble = "";
    public static bool Serving { get { return ear != null; } }
    public static Shot Now { get { return last; } }
    public static int Watching { get { return Thread.VolatileRead(ref watching); } }
    public static bool Wanted { get { return Core.On(Core.Set["dash on"]); } }
    public static int Port { get { int p; return int.TryParse(Core.Set["dash port"], out p) && p >= 1024 && p <= 65535 ? p : 8527; } }
    public static string Url(string page = "index.html") { return "http://127.0.0.1:" + Port + "/live-dash/" + page; }
    static volatile string map = "{\"state\":\"off\"}"; public static void Map(string json) { map = json; }      // the live map, once a second (Crew.DashMap)
    static string ReadingsFile { get { return Path.Combine(Core.ModDir(ModId), "now.txt"); } }

    // ---- on and off
    public static void Start() {
        if (ear != null) return; int port = Port;
        try { var l = new TcpListener(IPAddress.Loopback, port); l.Start(16); ear = l; Trouble = ""; }
        catch (SocketException) { Trouble = "Another program is using port " + port + ". Pick another one."; throw new Oops("Live Dash could not start: another program is using port " + port + ". Click CHANGE beside the port and pick another one, for example " + (port == 65535 ? port - 1 : port + 1) + "."); }
        int mine; lock (gate) { mine = ++turn; last = new Shot(); last.Json = Write(last); number++; } var me = ear;
        new Thread(() => Listen(me)) { IsBackground = true, Name = "dash door" }.Start(); new Thread(() => Watch(mine)) { IsBackground = true, Name = "dash readings" }.Start();
    }
    public static void Stop() {
        PhoneStop(); var l = ear; ear = null; if (l != null) try { l.Stop(); } catch { }
        lock (gate) { turn++; foreach (var c in open.ToArray()) try { c.Close(); } catch { } open.Clear(); last = new Shot(); Monitor.PulseAll(gate); }
    }
    public static void Tell(bool on) { try { if (Core.Game != "" && Core.Installed(ModId) != "") Core.PutIni(ModId, "send readings", on ? "true" : "false"); } catch { } }      // the mod is silent while nobody wants it
    public static void Know(IEnumerable<Core.Vehicle> all) { var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (var v in all) d[v.Id] = v.Name; foreach (var s in Core.Stock) if (!d.ContainsKey(s.Split('|')[0])) d[s.Split('|')[0]] = s.Split('|')[1]; names = d;
        var p = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (var v in all) if (!string.IsNullOrEmpty(v.Picture)) p[v.Id] = v.Picture; photos = p; }
    // ---- a vehicle there is no moving drawing for is shown as well: with the photo of its mod, or with the outline from the Vehicles page. With neither, the page writes its name big
    static volatile Dictionary<string, string> photos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, string> Outlines = new Dictionary<string, string> { { "Trailers", "trailer" }, { "Crushers", "wheeled_crusher" }, { "Screeners", "screener" }, { "Feeders", "feeder" } };
    static bool IsStock(string id) { return Core.Stock.Any(s => s.StartsWith(id + "|", StringComparison.OrdinalIgnoreCase)); }
    static string soughtId = "", soughtFile = ""; static long soughtAt; static readonly object seekGate = new object();
    public static string PhotoOf(string id) {             // the game makes a photo of every modded vehicle itself. One that came after the mods were read is looked for every ten seconds
        string f; if (photos.TryGetValue(id, out f)) return f; if (IsStock(id) || !Regex.IsMatch(id, @"\A[A-Za-z0-9_.-]{1,120}\z")) return "";
        lock (seekGate) {
            if (soughtId == id && (soughtFile != "" || Clock - soughtAt < 10000)) return soughtFile; soughtId = id; soughtAt = Clock; soughtFile = "";
            try { var own = new Regex(@"\A" + Regex.Escape(id) + @"-[0-9a-f]{16}-p1\.jpg\z", RegexOptions.IgnoreCase); var n = Directory.GetDirectories(Core.SavesRoot).Select(w => new DirectoryInfo(Path.Combine(w, "mod-pictures"))).Where(w => w.Exists).SelectMany(w => w.GetFiles(id + "-*-p1.jpg")).Where(x => own.IsMatch(x.Name)).OrderByDescending(x => x.LastWriteTimeUtc).FirstOrDefault(); if (n != null) soughtFile = n.FullName; } catch { }
            return soughtFile;
        }
    }
    public static string OutlineOf(string id) {           // the game's own by its id, a modded one by the words in its name
        bool stock = IsStock(id); string n = id.ToLowerInvariant(); if (!stock && !Outlines.TryGetValue(ProjectGravel.VehicleCategories.Guess(id, NameOf(id) + " " + id, true, false), out n)) return "";
        return Core.Resource("stock_" + n + ".png") == null ? "" : n;
    }
    static string StillOf(Shot s) { string f = PhotoOf(s.Id), o = f != "" ? "" : OutlineOf(s.Id); return f + o == "" ? "" : ",\"picture\":{\"kind\":\"" + (f != "" ? "photo" : "outline") + "\",\"no\":\"" + ((uint)(s.Id + f).ToLowerInvariant().GetHashCode()).ToString("x8") + "\"}"; }
    static readonly object photoGate = new object(); static string photoAt = ""; static byte[] photoBytes;
    public static byte[] Photo(string file) {             // made small once, for a phone too, and kept until another vehicle comes
        lock (photoGate) {
            if (file == photoAt) return photoBytes; photoAt = file; photoBytes = null; if (new FileInfo(file).Length > 16 << 20) return null;
            using (var i = Image.FromStream(new MemoryStream(File.ReadAllBytes(file)))) { double k = Math.Min(1, 960.0 / Math.Max(i.Width, i.Height)); using (var b = new Bitmap(Math.Max(1, (int)(i.Width * k)), Math.Max(1, (int)(i.Height * k)))) { using (var g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(i, 0, 0, b.Width, b.Height); } var m = new MemoryStream(); b.Save(m, System.Drawing.Imaging.ImageFormat.Jpeg); return photoBytes = m.ToArray(); } }
        }
    }

    // ---- what the mod says: one block of 512 bytes, its first and its last line carry the same number
    class Block { public object Pose; public long At; public string Kind = "", State = "", Vehicle = "", Who = ""; public double? X, Z; public Dictionary<string, double> Values = new Dictionary<string, double>(); }
    static Block Read(string file) {
        byte[] b = new byte[6144]; int n = 0; using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) while (n < b.Length) { int k = f.Read(b, n, b.Length - n); if (k <= 0) break; n += k; }
        var l = Encoding.UTF8.GetString(b, 0, Math.Min(n,512)).TrimEnd(' ').Split('\n').Where(s => s != "").Select(s => s.Split('\t')).ToList();
        if (l.Count < 2 || l[0].Length < 6 || l[0][0] != "dash" || l[0][1] != "1" || l[l.Count - 1].Length < 2 || l[l.Count - 1][0] != "end" || l[l.Count - 1][1] != l[0][2]) return null;
        var r = new Block { State = l[0][4], Who = l[0][5] }; if (!long.TryParse(l[0][3], NumberStyles.None, CultureInfo.InvariantCulture, out r.At)) return null;
        foreach (var a in l.Skip(1)) { double v; if (a.Length < 2) continue; if (a[0] == "vehicle") r.Vehicle = Regex.Replace(a[1], @"\p{C}", "").Trim(); else if ((a[0] == "x" || a[0] == "z") && double.TryParse(a[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v) && Math.Abs(v) < 1e6) { if (a[0] == "x") r.X = v; else r.Z = v; } else if (Numbers.Contains(a[0]) && double.TryParse(a[1], NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v) && !double.IsNaN(v) && !double.IsInfinity(v)) r.Values[a[0]] = v; }
        // Reject the extension independently of the base block.
        if (n >= 4608 && r.State == "active" && r.Vehicle.Length > 0) {
            var lines = Encoding.ASCII.GetString(b, 512, 4096).TrimEnd(' ').Split('\n');
            string tag = l[0][2] + "\t" + l[0][3];
            string prefix = "parts1\t" + tag + "\t";
            if (lines.Length == 3 && lines[0].StartsWith(prefix, StringComparison.Ordinal) && lines[2] == "end\t" + tag) {
                uint group; long tick;
                var fields = lines[1].Split('\t');
                if (uint.TryParse(lines[0].Substring(prefix.Length), out group) && fields.Length >= 3 && fields.Length <= 26 &&
                    fields[0] == "t" && long.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out tick) &&
                    fields.Skip(2).Select((f,i) => Regex.IsMatch(f, i == 0 ? @"\A-?\d{1,4}( -?\d{1,4}){2}\z" : @"\A-?\d{1,6}( -?\d{1,6}){11}\z")).All(ok => ok))
                    r.Pose = new { name = r.Vehicle, group = group, line = lines[1] };
            }
        }
        if (n == b.Length && r.State == "active" && r.Vehicle != "") {
            var more = Encoding.ASCII.GetString(b, 4608, 1536).TrimEnd(' ').Split('\n').Where(t => t != "").Select(t => t.Split('\t')).ToList();
            if (more.Count > 2 && more.All(a => a.Length == 2) && more[0][0] == "more1" && more[0][1] == l[0][2] && more[more.Count - 1][0] == "end" && more[more.Count - 1][1] == l[0][2])
                foreach (var a in more.Skip(1).Take(more.Count - 2)) { double v; if (a[0] == "kind") r.Kind = Regex.IsMatch(a[1], @"\A[a-z_]{1,24}\z") ? a[1] : ""; else if ((More.Contains(a[0]) || YesNo.Contains(a[0])) && double.TryParse(a[1], NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out v) && Math.Abs(v) < 1e6) r.Values[a[0]] = v; }
        }
        return r;
    }
    static long Clock { get { return (DateTime.UtcNow.Ticks - 621355968000000000) / 10000; } }
    // "delivered_large_loader_2" is a large_loader; a mod's own id may end in a number, so the whole name is tried first
    static string IdOf(string machine) { var d = names; string s = Regex.Replace(machine, "^delivered_", ""); if (d.ContainsKey(s)) return s; string t = Regex.Replace(s, @"_\d+$", ""); return t == "" ? s : t; }
    // "hauler_l30d" is a hauler too. Not so for truck: that can be any lorry somebody made.
    static bool DesignOf(string id, string kind, out string type) {
        if (kind != "" && Design.TryGetValue(kind, out type)) return true;      // the game itself says what it is, whatever it is called
        if (Design.TryGetValue(id, out type)) return true; foreach (var d in Design) if (d.Key != "truck" && id.StartsWith(d.Key + "_", StringComparison.OrdinalIgnoreCase)) { type = d.Value; return true; }
        return !Core.Stock.Any(s => s.StartsWith(id + "|", StringComparison.OrdinalIgnoreCase)) && ByWords.TryGetValue(ProjectGravel.VehicleCategories.Guess(id, NameOf(id) + " " + id, true, false), out type);
    }
    public static string NameFor(string id) { return NameOf(id); }
    public static IEnumerable<string> Cars() { return names.Keys.ToArray(); }
    static string NameOf(string id) { string n; return names.TryGetValue(id, out n) && n != "" && !n.Equals(id, StringComparison.OrdinalIgnoreCase) ? n : Tidy(id); }
    static string Tidy(string id) { string t = Regex.Replace(id.Replace('_', ' ').Trim(), @"\S*\d\S*", m => m.Value.ToUpperInvariant()); return t == "" ? id : char.ToUpperInvariant(t[0]) + t.Substring(1); }      // a name nobody gave us: "hauler_l30d" is Hauler L30D
    public static volatile bool Guest;                    // somebody else hosts, as far as the Live Dash mod can say
    static Shot Look(bool game, bool mod, long gameSince, ref long inSince) {
        var s = new Shot { At = Clock }; if (!game || !mod) Guest = false; if (!game) { inSince = 0; return s; }
        if (!mod) { s.State = "unavailable"; s.Reason = "The Live Dash mod is not installed"; return s; }
        Block b = null; try { b = Read(ReadingsFile); } catch { } long now = Clock; Guest = b != null && now - b.At <= OldAfter && b.Who == "guest";
        if (b == null || now - b.At > OldAfter || b.At > now + 1000) {
            if (last.Driving && b == null && now - last.At < 1000) return last;      // caught in the middle of a write: the next look is in a tenth of a second
            inSince = 0; if (now - gameSince < 90000) { s.Reason = "Dirt Town is starting"; return s; } s.State = "unavailable"; s.Reason = "The Live Dash mod is not answering. Restart Dirt Town."; return s;
        }
        s.At = b.At; if (b.State == "paused") { s.State = "unavailable"; s.Reason = "The game is paused"; return s; }
        if (b.State != "active" || b.Vehicle == "") { s.State = "idle"; inSince = 0; return s; }
        if (inSince == 0) inSince = now; if (b.Values.Count == 0 && now - inSince < 1000) { s.State = "idle"; return s; }      // just got in: the speed takes a quarter of a second
        s.Id = IdOf(b.Vehicle); s.Name = NameOf(s.Id); string type; bool known = DesignOf(s.Id, b.Kind, out type); s.State = known ? "active" : "unsupported"; s.Type = known ? type : s.Id; s.Still = !known || b.Kind == "" && !IsStock(s.Id) && PhotoOf(s.Id) != ""; s.Pose = b.Pose; s.Values = b.Values; s.Where = WhereIs(b); if (b.Who != "guest") { var mine = Mine.Split('\t'); s.No = mine.Length == 2 && mine[0].Equals(s.Id, StringComparison.OrdinalIgnoreCase) ? mine[1] : ""; } return s;
    }
    // ---- where that is: the site, the spot and the zone, by the zones of the Zones page
    class Chart { public string Site = ""; public Place[] Zones = new Place[0]; public bool Crew; } static volatile Chart chart = new Chart();
    public static void Know(string site, IEnumerable<Place> all, bool crew = false) { site = site == "Unknown site" ? "" : site ?? ""; chart = new Chart { Crew = crew, Site = site, Zones = site == "" ? new Place[0] : all.Where(p => p.On && p.Site == site).Select(p => new Place { Name = p.Name, X = p.X, Z = p.Z, R = p.R, Free = p.Free, Light = p.Light, Colour = Places.ColourOf(p), Points = p.Points }).ToArray() }; }
    static string Cut(string t) { t = Regex.Replace(t, @"\p{C}", " ").Trim(); return t.Length > 60 ? t.Substring(0, 60) : t; }
    static Dictionary<string, string> WhereIs(Block b) {
        var w = new Dictionary<string, string>(); if (b.X == null || b.Z == null) { if (b.Values.ContainsKey("speed")) w["hint"] = "Old Live Dash mod still running. Update it on the Mods page, then restart Dirt Town"; return w; }      // 1.0 sends no spot, all later ones do
        var c = chart; double x = b.X.Value, z = b.Z.Value; if (c.Site != "") w["site"] = Cut(c.Site); w["position"] = x.ToString("0", CultureInfo.InvariantCulture) + ", " + z.ToString("0", CultureInfo.InvariantCulture);
        if (b.Who == "guest" && !c.Crew) { w.Remove("site"); w["zone"] = ""; w["zoneRule"] = "Sync with the host to see the zones"; return w; }       // a guest's own zones say nothing about the host's site
        if (c.Site == "" || c.Zones.Length == 0) { w["zone"] = ""; w["zoneRule"] = c.Site == "" ? "Waiting for the site name" : "No zones set on this site"; return w; }
        Func<Place, double> off = p => p.Off(x, z); Func<Place, int> strict = p => p.Free ? 2 : p.Light ? 1 : 0;
        var here = c.Zones.Where(p => off(p) <= 0).OrderBy(strict).ThenBy(p => p.Ground()).FirstOrDefault();      // where two meet, the closed one counts, as in the game
        if (here != null) { w["zone"] = Cut(here.Name); w["zoneColour"] = here.Colour; w["zoneRule"] = here.Free ? "" : here.Light ? "Light vehicles only" : "No guest spawning"; return w; }
        var near = c.Zones.OrderBy(off).FirstOrDefault(); if (near != null) w["nearest"] = Cut(near.Name) + ", " + Math.Max(1, Math.Round(off(near))).ToString("0", CultureInfo.InvariantCulture) + " m"; w["zone"] = ""; return w;
    }
    static string Write(Shot s) {
        var j = new JavaScriptSerializer(); var b = new StringBuilder("{\"state\":" + j.Serialize(s.State) + ",\"now\":" + Clock.ToString(CultureInfo.InvariantCulture) + (DashLook.No > 0 ? ",\"look\":" + DashLook.No.ToString(CultureInfo.InvariantCulture) : "") + (DashDesigns.No > 0 ? ",\"design\":" + DashDesigns.No.ToString(CultureInfo.InvariantCulture) : "")); if (s.Reason != "") b.Append(",\"reason\":" + j.Serialize(s.Reason)); b.Append(",\"timestamp\":" + s.At.ToString(CultureInfo.InvariantCulture));
        if (s.Driving) b.Append(",\"vehicle\":{\"type\":" + j.Serialize(s.Type) + ",\"id\":" + j.Serialize(s.Id) + DashDesigns.Fix(s.Id) + ",\"name\":" + j.Serialize(s.Name) + (s.No == null ? "" : ",\"number\":" + j.Serialize(s.No)) + (s.Still ? StillOf(s) : "") + "},\"values\":{" + (s.Pose == null ? "" : "\"pose\":" + j.Serialize(s.Pose) + (s.Values.Count + s.Where.Count > 0 ? "," : "")) + string.Join(",", s.Values.Select(v => j.Serialize(v.Key) + ":" + Said(v.Key, v.Value)).Concat(s.Where.Select(v => j.Serialize(v.Key) + ":" + j.Serialize(v.Value))).ToArray()) + "}");
        return b.Append("}").ToString();                  // no "warnings": the game's warnings are not known, and the page says so
    }
    static void Watch(int mine) {                         // ten looks a second while somebody drives and watches, else one or two
        bool game = false, mod = false; long since = 0, looked = 0, sent = 0, inSince = 0;
        while (true) {
            try {
                long now = Clock; if (now - looked >= 1000) { looked = now; bool g = Core.Running; if (g && !game) since = now; game = g; mod = Core.Game != "" && Core.Installed(ModId) != ""; }
                var s = Look(game, mod, since, ref inSince); bool fresh = s.State != last.State || s.Reason != last.Reason || s.Type != last.Type || s.Driving && s.At != last.At;
                if (fresh || now - sent >= 1000) { sent = now; s.Json = Write(s); lock (gate) { if (mine != turn) return; last = s; number++; Monitor.PulseAll(gate); } }
            } catch { }
            lock (gate) if (mine != turn) return; Thread.Sleep(Watching == 0 ? 500 : game ? 100 : 500);
        }
    }

    // ---- the door: this PC's own browser, by GET, for the page's files and the one stream
    static void Listen(TcpListener l) {
        while (true) {
            TcpClient c; try { c = l.AcceptTcpClient(); } catch { if (ear != l) return; Thread.Sleep(50); continue; }
            lock (gate) { if (ear != l || open.Count >= Seats * 4) { try { c.Close(); } catch { } if (ear != l) return; continue; } open.Add(c); }
            new Thread(() => { try { Serve(c, ((IPEndPoint)l.LocalEndpoint).Port); } catch { } finally { lock (gate) open.Remove(c); try { c.Close(); } catch { } } }) { IsBackground = true, Name = "dash guest" }.Start();
        }
    }
    static void Reply(Stream s, int code, string what, string kind, byte[] body, bool head, string more = "") {
        var h = Encoding.ASCII.GetBytes("HTTP/1.1 " + code + " " + what + "\r\nContent-Type: " + kind + "\r\n" + (body == null ? "" : "Content-Length: " + body.Length + "\r\n") + "Cache-Control: " + (body == null ? "no-cache" : "no-store") + "\r\nConnection: close\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nReferrer-Policy: no-referrer\r\nCross-Origin-Resource-Policy: same-origin\r\nContent-Security-Policy: default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; connect-src 'self'; media-src data:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'\r\n" + more + "\r\n");
        s.Write(h, 0, h.Length); if (body != null && !head) s.Write(body, 0, body.Length); s.Flush();
    }
    static void Serve(TcpClient c, int port, bool phone = false) {
        c.NoDelay = true; c.ReceiveTimeout = 5000; c.SendTimeout = 5000; var from = ((IPEndPoint)c.Client.RemoteEndPoint).Address; if (!IPAddress.IsLoopback(from) && !(phone && HomeAddress(from))) return; var s = c.GetStream();
        var b = new byte[8192]; int n = 0; string all = ""; while (true) { if (n == b.Length) return; int k = s.Read(b, n, b.Length - n); if (k <= 0) return; n += k; all = Encoding.ASCII.GetString(b, 0, n); if (all.Contains("\r\n\r\n")) break; }
        var l = all.Substring(0, all.IndexOf("\r\n\r\n", StringComparison.Ordinal)).Split(new[] { "\r\n" }, StringSplitOptions.None); var first = l[0].Split(' '); if (first.Length != 3 || !first[2].StartsWith("HTTP/1.")) return;
        var h = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (var x in l.Skip(1)) { int i = x.IndexOf(':'); if (i > 0) h[x.Substring(0, i).Trim()] = x.Substring(i + 1).Trim(); }
        Action<int, string, string> no = (code, what, more) => Reply(s, code, what, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(what), first[0] == "HEAD", more); string host, v, front = ""; IPAddress own;
        // a web site that points its own name at this PC, or asks from the outside, is not let in
        if (!h.TryGetValue("Host", out host) || (phone ? !host.EndsWith(":" + port, StringComparison.Ordinal) || !IPAddress.TryParse(host.Substring(0, host.Length - port.ToString().Length - 1), out own) : host != "127.0.0.1:" + port && !host.Equals("localhost:" + port, StringComparison.OrdinalIgnoreCase))) { no(403, "Forbidden", ""); return; }
        if (h.TryGetValue("Origin", out v) && !v.Equals("http://" + host, StringComparison.OrdinalIgnoreCase)) { no(403, "Forbidden", ""); return; }
        if (first[0] != "GET" && first[0] != "HEAD") { no(405, "Method Not Allowed", "Allow: GET, HEAD\r\n"); return; }
        string path = first[1].Split('?')[0]; if (phone) { path = Inside(path); if (path == null) { Reply(s, 403, "Forbidden", Kinds["html"], Encoding.UTF8.GetBytes(OldCode), first[0] == "HEAD"); return; } front = "/" + key; }
        if (path == "/" || path == "/live-dash" || path == "/live-dash/") { no(302, "Found", "Location: " + front + "/live-dash/index.html\r\n"); return; }
        if (path == "/api/live-dash/events") { if (h.TryGetValue("Sec-Fetch-Site", out v) && v != "same-origin" && v != "none") { no(403, "Forbidden", ""); return; } if (first[0] == "HEAD") { Reply(s, 200, "OK", "text/event-stream", null, true); return; } Stream_(s, phone); return; }
        if (path == "/api/live-dash/map") { Reply(s, 200, "OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(map), first[0] == "HEAD"); return; }
        if (path == "/api/live-dash/look") { Reply(s, 200, "OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(DashLook.Json()), first[0] == "HEAD"); return; }
        if (path == "/api/live-dash/design") { Reply(s, 200, "OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(DashDesigns.Json()), first[0] == "HEAD"); return; }
        if (path == "/api/live-dash/map.jpg") { var pic = Crew.DashPicture; if (pic == null || pic.Length == 0) no(404, "Not Found", ""); else Reply(s, 200, "OK", "image/jpeg", pic, first[0] == "HEAD"); return; }
        if (path == "/api/live-dash/vehicle") {           // only of what is driven right now: nobody can ask for a file by its name
            string id = last.Still ? last.Id : "", of = id == "" ? "" : PhotoOf(id); byte[] pic = null; try { pic = of != "" ? Photo(of) : id != "" && OutlineOf(id) != "" ? Core.Resource("stock_" + OutlineOf(id) + ".png") : null; } catch { }
            if (pic == null) no(404, "Not Found", ""); else Reply(s, 200, "OK", of != "" ? "image/jpeg" : "image/png", pic, first[0] == "HEAD"); return;
        }
        string name = path.StartsWith("/live-dash/") ? path.Substring(11) : ""; var body = Files.Contains(name) ? Core.Resource("dash/" + name) : null; if (body == null) { no(404, "Not Found", ""); return; }
        Reply(s, 200, "OK", Kinds[name.Substring(name.LastIndexOf('.') + 1)], body, first[0] == "HEAD");
    }
    static void Stream_(Stream s, bool phone) {
        int mine; lock (gate) { if (phone ? phones >= PhoneSeats : watching - phones >= Seats) mine = -1; else { mine = turn; watching++; if (phone) phones++; } } if (mine < 0) { Reply(s, 503, "Service Unavailable", "text/plain", new byte[0], false); return; }
        try {
            Reply(s, 200, "OK", "text/event-stream", null, false); long had = -1;
            while (true) {
                string json; lock (gate) { while (mine == turn && had == number) Monitor.Wait(gate, 3000); if (mine != turn) return; had = number; json = last.Json; }
                var b = Encoding.UTF8.GetBytes("data: " + json + "\n\n"); s.Write(b, 0, b.Length); s.Flush();
            }
        } finally { lock (gate) { watching--; if (phone) phones--; } }
    }
}

partial class Window {
    void DashStart() { if (!Dash.Wanted) { Dash.Tell(false); return; } Dash.Know(Core.ForQ()); Dash.Tell(true); try { Dash.Start(); PhoneAgain(); } catch (Oops) { } }      // on from last time; trouble shows on its page
    DateTime dashTry;
    void DashAgain() { if (Dash.Wanted && !Dash.Serving && DateTime.UtcNow - dashTry > TimeSpan.FromSeconds(5)) { dashTry = DateTime.UtcNow; try { Dash.Start(); PhoneAgain(); } catch (Oops) { } } }      // the other program may be gone by now
    void DashOn(bool on) {
        if (on) { Dash.Know(Core.ForQ()); Dash.Start(); } else Dash.Stop();
        Core.Set["dash on"] = on ? "true" : "false"; Core.SaveSettings(); Dash.Tell(on); if (on) PhoneAgain(); Look(true);
    }
    void DashOpen(string file = "index.html") { Safe(() => { if (!Dash.Serving) DashOn(true); Core.Open(Dash.Url(file)); Say(file == "index.html" ? "Live Dashboard opened in your browser" : "Dashboard preview opened in your browser"); }); }
    void DashPort() {
        AskLine("Which port?", "The dashboard's address on this PC ends in this number. Any number from 1024 to 65535 that no other program uses.", Dash.Port.ToString(), "USE IT", t => {
            int p; if (!int.TryParse(t.Trim(), out p) || p < 1024 || p > 65535) throw new Oops("That is not a number from 1024 to 65535. Nothing was changed."); if (p == Dash.Port && Dash.Serving) return; bool on = Dash.Wanted; string old = Core.Set["dash port"];
            Dash.Stop(); Core.Set["dash port"] = p.ToString(); if (on) try { Dash.Start(); } catch (Oops) { Core.Set["dash port"] = old; try { Dash.Start(); } catch (Oops) { } throw new Oops("Another program is using port " + p + ". The old one, " + old + ", is kept."); } Dash.Trouble = ""; Core.SaveSettings(); PhoneAgain();
        }, false, 5);
    }
    string DashMark() { var s = Dash.Now; return Dash.Serving + "|" + s.State + s.Reason + s.Id + "|" + Dash.Watching + ((page == "dash" || page == "look") && s.Driving ? "|" + s.At : ""); }

    void DashPage() {
        bool on = Dash.Wanted, serving = Dash.Serving, have = Core.Installed(Dash.ModId) != ""; var s = Dash.Now; var mod = Core.Find(Dash.ModId); bool old = have && mod != null && Core.Outdated(mod); Title("LIVE DASH", 1290); 
        T(on ? "On" : "Off", bold, 19, on ? White : Grey, 1478, 199, 2); Toggle("dash on", on, 1498, 185, () => Safe(() => DashOn(!on))); Dot(275, 251, Orange); N("Engine, gear, speed, payload and arm positions are live. Fuel and temperature stay blank: the game has none.", text, 18.5f, White, 291, 251, 1250);

        // the way to it
        Box(267, 284, 1286, 150, 18, Panel_, serving ? Yellow : Edge, 2); bool bad = on && !serving; Dot(296, 322, serving ? Green : bad ? Red : Grey); T(serving ? "Ready to open" : bad ? "It could not start" : "Switched off", bold, 22, White, 314, 322);
        N(bad ? Dash.Trouble : serving ? Dash.Watching == 0 ? "Not open in a browser yet" : Dash.Watching == 1 ? "Open in 1 browser window" : "Open in " + Dash.Watching + " browser windows" : "Opening it switches it on", text, 17, bad ? Orange : Grey, 314, 354, 415);
        T("Address", text, 16.5f, Grey, 290, 398); T(Dash.Url("").TrimEnd('/'), bold, 17, White, 362, 398); T("Port " + Dash.Port, text, 16.5f, Grey, 730, 398); Hollow("dash port", "CHANGE", 822, 380, 112, 36, 14, DashPort);
        Solid("dash open", "OPEN LIVE DASHBOARD", 740, 304, 236, 66, 18, () => DashOpen()); Solid("dash phone", "USE MY PHONE", 986, 304, 176, 66, 18, () => DashFor("")); Solid("dash pad", "USE MY IPAD", 1172, 304, 172, 66, 18, () => DashFor("pad")); Solid("dash design", "CUSTOMISE IT", 1354, 304, 176, 66, 18, () => DashFor("pc")); Hollow("dash preview", "PREVIEW", 1398, 380, 132, 36, 14, () => DashOpen("preview.html"));

        // what it says now
        const float top = 452, tall = 226; Box(267, top, 635, tall, 16, Panel_, Edge); T("RIGHT NOW", head, 23, White, 288, top + 34); Rule(288, top + 62, 881, top + 62, Edge); float y = top + 88;
        Action<string, string, Color> row = (a, b, c) => { T(a, text, 17.5f, Grey, 288, y); Dot(430, y, c); N(b, bold, 17.5f, White, 448, y, 430); y += 28; };
        row("Game", Core.Game == "" ? "Dirt Town not found" : running ? "Running" : "Not running", running ? Green : Grey); bool answers = serving && have && (s.State == "idle" || s.Driving || s.Reason == "The game is paused"); row("Live Dash mod", !have ? "Not installed" : old ? "Update available" : !running ? "Installed" : answers ? "Sending" : !serving ? "Installed" : s.State == "waiting" ? "Starting" : "Not answering. Restart Dirt Town", !have || old ? Orange : answers ? Green : running && serving && s.State != "waiting" ? Orange : Grey);
        row("Vehicle", !serving ? "Switch Live Dash on to see it" : s.Driving ? s.Name : s.Reason == "The game is paused" ? "The game is paused" : answers ? "On foot" : "None", s.Driving ? Green : Grey); double v; string fast = s.Driving && s.Values.TryGetValue("speed", out v) ? v.ToString("0.0") + " km/h" : "", turns = s.Driving && s.Values.TryGetValue("rpm", out v) ? v.ToString("#,0") + " rpm" : ""; row("Reading", fast + turns == "" ? "None" : fast + (fast == "" || turns == "" ? "" : ", ") + turns, fast + turns == "" ? Grey : Green); string spot, zone; row("Place", !s.Driving || !s.Where.TryGetValue("position", out spot) ? "None" : s.Where.TryGetValue("zone", out zone) && zone != "" ? zone : (s.Where.ContainsKey("site") ? s.Where["site"] + ", " : "") + spot, s.Driving && s.Where.ContainsKey("position") ? Green : Grey);

        // what it can and cannot
        Box(918, top, 635, tall, 16, Panel_, Edge); T("WHAT IT SHOWS", head, 23, White, 939, top + 34); Rule(939, top + 62, 1532, top + 62, Edge); y = top + 88; string[] can = { "The vehicle you drive, with its own layout", "RPM, engine load, gear, pedal, brake, speed and trip", "Slope and lean, your position and the zone you are in" }; foreach (var t in can) { Dot(945, y, Green); T(t, text, 17.5f, White, 963, y); y += 28; }
        foreach (var t in new[] { "Payload, tip, boom, blade and bucket angles, hold grade", "The game has no fuel, temperature or oil pressure" }) { bool has = t[0] == 'P'; Dot(945, y, has ? Green : Orange); T(t, text, 17.5f, has ? White : Grey, 963, y); y += 28; }

        // the mod it needs
        Box(267, 696, 1286, 104, 16, Panel_, !have || old ? Yellow : Edge); Box(287, 713, 70, 70, 10, Dark, Edge); Icon_("nav_dash", 322, 748, 38, have ? Yellow : Grey); T("Live Dash mod", bold, 21, White, 377, 734);
        N(!have ? "Needed for live readings. Whoever wants the dashboard installs it, host or guest." : old ? "There is a newer one." : "Installed. It only reads what you drive, and changes nothing in the game.", text, 17, Grey, 377, 765, 850); if (mod != null && (!have || old)) Solid("dash get", have ? "UPDATE" : "INSTALL", 1342, 725, 190, 46, 17, () => Do(new[] { mod }), !busy);
        Words("Drag the browser to your second screen, then use its fullscreen button. The preview shows every design with sample numbers and says so on the screen.", text, 17, Grey, 267, 826, 1280);
    }
}
