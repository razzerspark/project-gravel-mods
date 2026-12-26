// What the pages for backups, history, the fleet, presets and Discord stand on. Everything here stays on this PC, but for
// Discord messages, which go out only once the host has set them up. Made by razzerspark.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using ProjectGravel;

static class Files {
    static readonly UTF8Encoding Plain = new UTF8Encoding(false);
    public static string In(string name) { return Path.Combine(Core.Home, name); }
    public static void Put(string path, string text) {    // whole or not at all, and the one before is kept beside it
        Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path + ".new", text, Plain); if (File.Exists(path)) { File.Copy(path, path + ".bak", true); File.Delete(path); } File.Move(path + ".new", path);
    }
    public static T Get<T>(string path) where T : class { foreach (var f in new[] { path, path + ".bak" }) try { if (File.Exists(f)) { var x = Json().Deserialize<T>(File.ReadAllText(f)); if (x != null) return x; } } catch { } return null; }
    public static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }
}

// ---- backups of the saves, the player's own files, the mods' settings and lists
static class Vault {
    static string at = ""; static BackupStore store;
    public static BackupStore Store { get { var p = Path.Combine(Core.Set["backup"], "backups"); if (store == null || at != p) { store = new BackupStore(p, 20); at = p; } return store; } }
    static void Add(Dictionary<string, string> d, string key, string folder, bool make) { if (make && !Directory.Exists(folder)) Directory.CreateDirectory(folder); if (Directory.Exists(folder)) d[key] = folder; }
    // what is copied: a word for each folder. For a restore also those that are gone by now.
    static Dictionary<string, string> Sources(BackupInfo back = null) {
        var d = new Dictionary<string, string>(); var need = new HashSet<string>(back == null ? new string[0] : back.Files.Select(f => f.Path.Split('/')[0]));
        foreach (var who in Core.Homes()) { string n = Path.GetFileName(who); Add(d, "saves_" + n, Path.Combine(who, "saves"), need.Contains("saves_" + n)); Add(d, "player_" + n, Path.Combine(who, "player"), need.Contains("player_" + n)); }
        if (Core.Game != "") { Add(d, "settings", Path.Combine(Core.Game, "mod_configs"), need.Contains("settings")); Add(d, "lists", Path.Combine(Core.Mods, "whitelist"), need.Contains("lists")); }
        return d;
    }
    public static BackupResult Make(string name, string why, bool mine) { var s = Sources(); if (s.Count == 0) return new BackupResult { Problem = "There is nothing to back up yet." }; return Store.Create(name, why, mine, s, DateTime.UtcNow); }
    public static bool IsSave(string path) { return path.StartsWith("saves_") || path.StartsWith("player_"); }
    public static void Restore(BackupInfo b, bool savesOnly) {
        if (Core.Running) throw new Oops("Dirt Town is running. Save and close it first, then try again."); var s = Sources(b); var want = b.Files.Where(f => (!savesOnly || IsSave(f.Path)) && s.ContainsKey(f.Path.Split('/')[0])).Select(f => f.Path).ToList();
        if (want.Count == 0) throw new Oops(savesOnly ? "There are no saves in this backup." : "The folders of this backup are not on this PC."); var r = Store.Restore(b.Id, s, want, DateTime.UtcNow); if (!r.Done) throw new Oops(r.Problem + " Your other files were not changed.");
        if (!savesOnly) Core.ReadBack();
    }
}

// ---- where guests cannot spawn, for each site
class Place { public string Site = "", Name = ""; public int X, Z, R = 30; public bool On = true; }
static class Places {
    public static List<Place> All = new List<Place>(); static string sent = "";
    public static void Load() { All = Files.Get<List<Place>>(Files.In("zones.json")) ?? new List<Place>(); All.RemoveAll(p => p == null || p.Name == null || p.Site == null); }
    public static void Save() { Files.Put(Files.In("zones.json"), Files.Json().Serialize(All)); sent = ""; }
    public static void Push(string run, string site) {    // only those of the site that is loaded
        var t = new StringBuilder("run\t" + run + "\r\n"); foreach (var p in All.Where(p => p.On && p.Site == site)) t.Append("zone\t" + p.X + "\t" + p.Z + "\t" + p.R + "\t" + p.Name.Replace('\t', ' ') + "\r\n"); t.Append("end\r\n");
        if (t.ToString() == sent) return; Core.PutTools("zones.txt", t.ToString()); sent = t.ToString();
    }
}

// ---- the vehicles on the site: numbers as in a real fleet, sending back, clearing away
static class Fleet {
    class Kept { public string Run = "", Json = ""; }
    static FleetNumbers numbers = FleetNumbers.CreateDefault(); static string run = ""; static HashSet<string> known = new HashSet<string>();
    static string Store { get { return Files.In("fleet.json"); } }
    public static string Kind(Core.Machine m) { return VehicleCategories.Guess(m.Id, m.Name, m.Modded, false); }
    static void Save() { try { Files.Put(Store, Files.Json().Serialize(new Kept { Run = run, Json = numbers.ToJson() })); } catch { } }
    public static void Look(Core.LiveGame g) {
        if (g.Run != run) { run = g.Run; numbers = FleetNumbers.CreateDefault(); known.Clear(); Pending.Clear(); Spared.Clear(); var k = Files.Get<Kept>(Store); if (k != null && k.Run == run) try { numbers = FleetNumbers.FromJson(k.Json); } catch { } }
        bool changed = false; var now = new HashSet<string>(g.Machines.Select(m => m.Serial)); foreach (var m in g.Machines) if (known.Add(m.Serial)) { numbers.Assign(m.Serial, Kind(m)); changed = true; }
        foreach (var gone in known.Where(s => !now.Contains(s)).ToList()) { known.Remove(gone); numbers.Release(gone); changed = true; } if (changed) Save();
    }
    public static string No(string serial) { return numbers.Get(serial) ?? ""; }
    public static void Rename(string serial, string to) { string why; if (!Regex.IsMatch(to, "^[A-Za-z0-9-]{1,7}$")) throw new Oops("Use up to 7 letters and digits, like EX07 or BOSS1."); if (!numbers.Rename(serial, to.ToUpperInvariant(), out why)) throw new Oops(why); Save(); }
    // what Host Tools is asked to do. It looks at the file every two seconds and does all of it each time it changes, so what comes too soon waits here.
    static readonly List<string> waiting = new List<string>(); static DateTime putAt = DateTime.MinValue; static string forRun = "";
    static void Order(Core.LiveGame g, IEnumerable<string> lines) { if (forRun != g.Run) { waiting.Clear(); forRun = g.Run; } waiting.AddRange(lines); Push(g); }
    public static void Push(Core.LiveGame g) { if (waiting.Count == 0 || g.State == "guest" || DateTime.UtcNow - putAt < TimeSpan.FromSeconds(4)) return; if (forRun != g.Run) { waiting.Clear(); return; } Core.PutTools("orders.txt", "run\t" + g.Run + "\r\n" + string.Concat(waiting.Select(s => s + "\r\n").ToArray()) + "end\r\n"); waiting.Clear(); putAt = DateTime.UtcNow; }
    public static void SendBack(Core.LiveGame g, IEnumerable<string> serials) { Order(g, serials); }
    public static void Help(Core.LiveGame g, string serial, bool station) { Order(g, new[] { (station ? "station" : "right") + "\t" + serial }); }
    public static void Tell(Core.LiveGame g, int place, string text) { Order(g, new[] { "say\t" + place + "\t" + text }); }      // place -1: every guest

    // clearing away: off until the host wants it. What would go is shown for a minute first, and can be called off.
    public static List<string> Pending = new List<string>(); public static DateTime Due; static readonly HashSet<string> Spared = new HashSet<string>();
    public static bool On { get { return Core.On(Core.Set["cleanup on"]); } }
    public static int Number(string set, int normal) { int n; return int.TryParse(Core.Set[set], out n) && n >= 0 ? n : normal; }
    static readonly HashSet<string> Beds = new HashSet<string> { "Haul trucks", "Trailers", "Crushers", "Screeners", "Feeders", "Custom vehicles", "Uncategorised" };      // may carry something that the game does not tell us
    public static List<CleanupChoice> Choose(Core.LiveGame g, bool asIfOn) {
        var here = new HashSet<int>(g.Players.Select(p => p.Place)); var kept = Core.Kept(g); bool mine = Core.On(Core.GetIni("host_tools", "protect my vehicles") ?? "false"); var kinds = g.Machines.GroupBy(m => m.Id).ToDictionary(x => x.Key, x => Kind(x.First()));
        var s = new CleanupSettings { Enabled = asIfOn || On, OnlyOffline = Core.On(Core.Set["cleanup left"]), OnlyQVehicles = false, MinimumIdleMinutes = Number("cleanup minutes", 60), KeepAtLeast = Number("cleanup keep", 3) }; bool beds = Core.On(Core.Set["cleanup careful"]);
        var l = g.Machines.Select(m => new VehicleInfo { Number = m.Number, VehicleId = m.Id, Name = m.Name, OwnerKey = m.Serial, Occupied = m.State == "used", Moving = m.State == "moving", Attached = m.Stays != "", Loaded = beds && Beds.Contains(kinds[m.Id]), Protected = kept.Contains(m.Serial) || mine && m.Owner == 0 || Spared.Contains(m.Serial), OwnerOnline = m.Owner >= 0 && here.Contains(m.Owner), FromMod = m.Modded, LastUsedUtc = DateTime.UtcNow.AddSeconds(-m.Idle) }).ToList();
        var c = Cleanup.Choose(s, l, id => kinds[id], DateTime.UtcNow); foreach (var x in c) if (!x.Remove) { if (Spared.Contains(x.Vehicle.OwnerKey)) x.Reason = "Kept: you called it off."; else if (x.Reason.Contains("is attached")) x.Reason = "Kept: the game says it cannot go."; else if (x.Reason.Contains("is loaded")) x.Reason = "Kept: it may be carrying something."; } return c;
    }
    public static void CallOff() { foreach (var s in Pending) Spared.Add(s); Pending.Clear(); }
    public static void Clean(Core.LiveGame g) {           // every second while hosting
        if (!On || g.State != "hosting") { Pending.Clear(); return; } var go = new HashSet<string>(Choose(g, false).Where(c => c.Remove).Select(c => c.Vehicle.OwnerKey)); Pending.RemoveAll(s => !go.Contains(s));
        if (Pending.Count == 0) { if (go.Count == 0) return; Pending = go.ToList(); Due = DateTime.UtcNow.AddSeconds(60); Note.Show("Cleanup in a minute", (Pending.Count == 1 ? "1 unused vehicle goes" : Pending.Count + " unused vehicles go") + " back. You can call it off in the app."); return; }
        if (DateTime.UtcNow < Due) return; var l = Pending.ToList(); Pending.Clear(); foreach (var s in l) Spared.Add(s); SendBack(g, l);      // asked once: what the game keeps stays
        foreach (var m in g.Machines.Where(m => l.Contains(m.Serial))) Journal.Add("cleanup", g.Players.Where(p => p.Place == m.Owner).Select(p => p.Name).FirstOrDefault() ?? "", m.Name, No(m.Serial), "ok", "not used for " + m.Idle / 60 + " min", "Cleanup");
    }
}

// ---- what the host says: lines that are ready to send, and a welcome for whoever joins
static class Speech {
    public class Kept { public List<string> Ready = new List<string>(); public string Welcome = ""; public bool Greets; }
    public const int Most = 120; public static Kept Now = Fresh(); static string sent = "";
    static string Store { get { return Files.In("messages.json"); } }
    static Kept Fresh() { return new Kept { Ready = new List<string> { "Restart in 5 minutes", "Please send back vehicles you do not use", "Closing in 10 minutes, thanks for playing" }, Welcome = "Welcome! Have fun, and please leave other people's vehicles alone" }; }
    public static void Load() { var k = Files.Get<Kept>(Store); if (k == null) return; Now = k; Now.Ready = (k.Ready ?? new List<string>()).Select(Clean).Where(s => s != "").Take(50).ToList(); Now.Welcome = Clean(k.Welcome); }
    public static void Save() { Files.Put(Store, Files.Json().Serialize(Now)); }
    public static string Clean(string s) { s = Regex.Replace(s ?? "", @"[\s\p{C}]+", " ").Trim(); return s.Length <= Most ? s : s.Substring(0, char.IsHighSurrogate(s[Most - 1]) ? Most - 1 : Most).Trim(); }
    public static void Push(string run) { string t = (Now.Greets && Now.Welcome != "" ? "welcome\t" + Now.Welcome + "\r\n" : "") + "end\r\n"; if (sent == run + t) return; Core.PutTools("welcome.txt", t); sent = run + t; }
}

// ---- what happens in the games you host, and a report of each
static class Journal {
    static ActivityStore store; public static List<SessionInfo> Sessions = new List<SessionInfo>(); public static SessionInfo Now; public static int Changes;
    static Core.LiveGame last; static DateTime lastSeen, savedAt, logTime; static int tries; static bool firstTries; static string Book { get { return Files.In("sessions.json"); } }
    public static ActivityStore Store { get { return store; } }
    public static void Load() { try { store = new ActivityStore(Files.In("history"), 2 << 20, 180); store.RemoveOld(DateTime.UtcNow); } catch { store = null; } Sessions = Files.Get<List<SessionInfo>>(Book) ?? new List<SessionInfo>(); Sessions.RemoveAll(s => s == null || s.Id == null); }
    public static void Add(string type, string player, string vehicle = "", string number = "", string result = "ok", string reason = "", string admin = "") {
        if (store == null) return; try { store.Add(new ActivityEvent { Utc = DateTime.UtcNow, Session = Now == null ? "" : Now.Id, Type = type, Player = player ?? "", Vehicle = vehicle ?? "", FleetNumber = number ?? "", Result = result, Reason = reason ?? "", Admin = admin ?? "" }); Changes++; } catch { }
    }
    static void Save() { try { if (Sessions.Count > 500) Sessions = Sessions.OrderByDescending(s => s.StartUtc).Take(500).ToList(); Files.Put(Book, Files.Json().Serialize(Sessions)); savedAt = DateTime.UtcNow; } catch { } }
    static string Name(Core.LiveGame g, int place) { var p = g.Players.FirstOrDefault(q => q.Place == place); return p == null ? "" : p.Name; }

    public static void Look(Core.LiveGame g, bool running) {      // every second
        var t = DateTime.UtcNow; bool host = g != null && g.State == "hosting";
        if (Now != null && (!running || host && (g.Run != last.Run || g.Seconds < last.Seconds - 5) || g != null && !host || !host && t - lastSeen > TimeSpan.FromSeconds(30))) End();
        if (!host) return; bool begun = Now == null;
        if (begun) {
            Now = new SessionInfo { StartUtc = t.AddSeconds(-g.Seconds), EndUtc = t, HostName = Name(g, 0), SiteName = Core.SiteName(true), AppVersion = Core.Version, GameBuild = Core.Build(), Notes = "", Counts = new List<PlayerCount> { new PlayerCount { Utc = t, Players = g.Players.Count } } }; Now.Id = Now.StartUtc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var same = Sessions.FirstOrDefault(s => Math.Abs((s.StartUtc.ToUniversalTime() - Now.StartUtc).TotalSeconds) < 20); if (same != null) { same.EndUtc = t; Now = same; } else { Sessions.Add(Now); Hook.Send("session_start", Now.Id, "Session started", "Hosted by " + Now.HostName + " on " + Now.SiteName + "."); }
            firstTries = true; logTime = DateTime.MinValue; Save(); Changes++;
        } else {
            foreach (var p in g.Players.Where(p => p.Place != 0 && !last.Players.Any(q => q.Place == p.Place && q.Steam == p.Steam))) { Add("join", p.Name); Note.Show(p.Name + " joined", "There are " + g.Players.Count + " of you now."); }
            foreach (var p in last.Players.Where(p => p.Place != 0 && !g.Players.Any(q => q.Place == p.Place && q.Steam == p.Steam))) { Add("leave", p.Name); Note.Show(p.Name + " left", g.Players.Count == 1 ? "You are on your own now." : "There are " + g.Players.Count + " of you now."); }
            foreach (var m in g.Machines.Where(m => !last.Machines.Any(o => o.Serial == m.Serial))) Add("spawn", Name(g, m.Owner), m.Name, Fleet.No(m.Serial));
            foreach (var m in last.Machines.Where(m => !g.Machines.Any(o => o.Serial == m.Serial))) Add("return", Name(last, m.Owner), m.Name, Numbers(m.Serial));
            if (g.Players.Count != last.Players.Count) Now.Counts.Add(new PlayerCount { Utc = t, Players = g.Players.Count });
        }
        foreach (var m in g.Machines) names[m.Serial] = Fleet.No(m.Serial); last = g; lastSeen = Now.EndUtc = t; Tries(); if (t - savedAt > TimeSpan.FromMinutes(1)) Save();
    }
    static readonly Dictionary<string, string> names = new Dictionary<string, string>(); static string Numbers(string serial) { string n; return names.TryGetValue(serial, out n) ? n : ""; }
    static void Tries() {                                 // what the mods wrote down since: blocked, Q, sent back
        var w = Core.LogTime(); if (w == logTime) return; logTime = w; var l = Core.ThisGame(); if (firstTries || l.Count < tries) { firstTries = false; tries = l.Count; return; }
        for (; tries < l.Count; tries++) { var x = l[tries];
            if (!x.Got) { Add("blocked", x.Who, x.What, "", "blocked"); Note.Show(x.Who + " was blocked", "Wanted: " + x.What); } else if (x.How == "At the limit") Add("blocked", x.Who, x.What, "", "blocked", "at the limit"); else if (x.How == "Got with Q") Add("q_request", x.Who, x.What); }
    }
    public static void End() {
        var s = Now; if (s == null) return; try { if (store != null) store.Flush(); } catch { } Now = null; last = null; names.Clear(); Save(); Changes++; if ((s.EndUtc - s.StartUtc).TotalMinutes < 1) return;
        var r = Report(s); Hook.Send("session_end", s.Id, "Session ended", s.SiteName + ", hosted by " + s.HostName, r); if (r.Blocked > 0) Hook.Send("blocked_summary", s.Id, "Blocked attempts", r.Blocked + " in this session. Most wanted: " + string.Join(", ", r.TopBlocked.Take(5).Select(n => n.Name + " (" + n.Count + ")").ToArray()));
        if (r.TopVehicles.Count > 0) Hook.Send("fleet_summary", s.Id, "Vehicles used", string.Join(", ", r.TopVehicles.Take(8).Select(n => n.Name + " (" + n.Count + ")").ToArray())); Note.Show("Session ended", "The report is on the History page.");
    }
    public static List<ActivityEvent> Events(string session) { try { return store == null ? new List<ActivityEvent>() : store.Find(new ActivityQuery { Session = session, Take = 100000 }).Events; } catch { return new List<ActivityEvent>(); } }
    public static SessionReport Report(SessionInfo s) { var r = SessionReports.Build(s, Events(s.Id)); r.UniquePlayers = Math.Max(r.UniquePlayers, r.PeakPlayers ?? 0); return r; }      // also those who were there before this app was opened
    public static void Forget(SessionInfo s) { Sessions.Remove(s); Save(); Changes++; }
    public static void Clear() { if (store != null) store.Clear(); Sessions = Now == null ? new List<SessionInfo>() : new List<SessionInfo> { Now }; Save(); Changes++; }
    public static void Close() { try { if (Now != null) Save(); if (store != null) store.Dispose(); } catch { } store = null; }
}

// ---- a whole set of rules, to keep and to pass on
static class Sets {
    static PresetStore store; public static PresetStore Store { get { return store ?? (store = new PresetStore(Files.In("presets"))); } }
    static readonly string[] Cleaning = { "cleanup on", "cleanup minutes", "cleanup keep", "cleanup left", "cleanup careful" };
    static string Js(object o) { return Files.Json().Serialize(o); }
    public static SitePreset Capture(string name) {
        var p = new SitePreset { Id = "", Name = name, Notes = "", ChangedUtc = DateTime.UtcNow };
        foreach (var m in Core.Book.Mods) { var v = Core.Installed(m.Id); if (v == "") continue; p.ModVersions[m.Id] = v; var d = Core.AllIni(m.Id).Where(x => !x.Key.Contains("key") && x.Key != "lockdown").ToDictionary(x => x.Key, x => x.Value); if (d.Count > 0) p.ModSettings[m.Id] = d; }      // no key binds, and no lockdown that happens to be on
        p.Parts["limits"] = Js(Core.Limits()); try { p.Parts["blocked vehicles"] = Js(Core.Whitelist().Where(v => !v.Allowed).Select(v => v.Id).ToList()); } catch { }
        p.Parts["groups"] = Js(People.Groups.ToDictionary(g => g, g => new Dictionary<string, object> { { "may", People.Rights.Where(r => People.May(g, r[0])).Select(r => r[0]).ToList() }, { "most", People.Group(g).Rules.MaxVehicles ?? 0 }, { "q", People.OwnQ(g) }, { "not", People.Group(g).Rules.DenyVehicles } })); p.Parts["cleanup"] = Js(Cleaning.ToDictionary(c => c, c => Core.Set[c])); return p;
    }
    static object Part(SitePreset p, string key) { string j; try { return p.Parts.TryGetValue(key, out j) ? Files.Json().DeserializeObject(j) : null; } catch { return null; } }
    public static List<string> Apply(SitePreset p) {      // what it could not do
        var r = Vault.Make("Before the preset " + p.Name, "Before loading a preset", false); if (!r.Done) throw new Oops("I could not back up your settings first, so nothing was changed. " + r.Problem); var no = new List<string>();
        foreach (var m in p.ModSettings) { var mod = Core.Find(m.Key); if (mod == null) continue; if (Core.Installed(m.Key) == "") { no.Add(mod.Name + " is not installed"); continue; } var now = Core.AllIni(m.Key); foreach (var x in m.Value) if ((now.ContainsKey(x.Key) || now.Count == 0) && !x.Key.Contains("key") && x.Key != "lockdown" && x.Value.Length < 200 && x.Value.IndexOfAny(new[] { '\r', '\n' }) < 0) Core.PutIni(m.Key, x.Key, x.Value); }
        var limits = Part(p, "limits") as Dictionary<string, object>; if (limits != null) Core.SaveLimits(limits.Where(x => x.Value is int && (int)x.Value >= 0 && x.Key.IndexOfAny(new[] { '\t', '\r', '\n' }) < 0).ToDictionary(x => x.Key, x => (int)x.Value));
        var blocked = Part(p, "blocked vehicles") as object[]; if (blocked != null && Core.Installed("vehicle_whitelist") != "") try { var off = new HashSet<string>(blocked.OfType<string>(), StringComparer.OrdinalIgnoreCase); var l = Core.Whitelist(); foreach (var v in l) v.Allowed = !off.Contains(v.Id); if (l.Count > 0) Core.SaveWhitelist(l); } catch { no.Add("the vehicle list could not be changed"); }
        var groups = Part(p, "groups") as Dictionary<string, object>; if (groups != null) foreach (var id in People.Groups) { object o; var d = groups.TryGetValue(id, out o) ? o as Dictionary<string, object> : null; if (d == null || !d.ContainsKey("may")) continue; var may = (d["may"] as object[] ?? new object[0]).OfType<string>().ToList(); foreach (var x in People.Rights) People.Group(id).Rules.Actions[x[0]] = may.Contains(x[0]) ? Effect.Allow : Effect.Deny; int n = d.ContainsKey("most") && d["most"] is int ? (int)d["most"] : 0; People.Group(id).Rules.MaxVehicles = n > 0 && n < 100 ? (int?)n : null; var fine = new Regex(@"^[A-Za-z0-9_.-]{1,120}$"); if (d.ContainsKey("q")) { var s = d["q"] as string ?? ""; People.Group(id).Rules.QVehicle = fine.IsMatch(s) ? s : ""; } if (d.ContainsKey("not")) People.Group(id).Rules.DenyVehicles = (d["not"] as object[] ?? new object[0]).OfType<string>().Where(s => fine.IsMatch(s)).Take(2000).ToList(); } if (groups != null) People.Save();
        var clean = Part(p, "cleanup") as Dictionary<string, object>; if (clean != null) { foreach (var c in Cleaning) { object o; if (clean.TryGetValue(c, out o) && o is string && Regex.IsMatch((string)o, "^(true|false|[0-9]{1,4})$")) Core.Set[c] = (string)o; } Core.SaveSettings(); }
        Core.ReadBack(); Journal.Add("config_change", "", "", "", "ok", "preset " + p.Name, "Host"); return no;
    }
    public static Handover Over(string notes, Core.LiveGame g) {
        var h = new Handover { SiteName = g == null ? "" : Core.SiteName(), HostName = g == null ? "" : g.Players.Where(p => p.Place == 0).Select(p => p.Name).FirstOrDefault() ?? "", AppVersion = Core.Version, GameBuild = Core.Build(), OperationalNotes = DiscordSecrets.Hide(notes), OutstandingIssues = "", WorkAreas = string.Join(", ", Places.All.Where(p => g != null && p.On && p.Site == Core.SiteName()).Select(p => p.Name).ToArray()), NextShift = "", MadeUtc = DateTime.UtcNow, StartedUtc = Journal.Now == null ? DateTime.UtcNow : Journal.Now.StartUtc, Settings = Capture("Handover " + DateTime.Now.ToString("d MMM yyyy HH:mm", CultureInfo.InvariantCulture)) };
        if (g != null) { var kept = Core.Kept(g); foreach (var m in g.Machines) { var o = g.Players.FirstOrDefault(p => p.Place == m.Owner); h.FleetLines.Add(Fleet.No(m.Serial) + " " + m.Name + (o == null ? "" : ", " + o.Name)); if (kept.Contains(m.Serial)) h.ProtectedLines.Add(Fleet.No(m.Serial) + " " + m.Name); } }
        if (Journal.Now != null) { try { Journal.Store.Flush(); } catch { } var r = Journal.Report(Journal.Now); h.Statistics["Players"] = r.UniquePlayers; h.Statistics["Spawned"] = r.Spawned; h.Statistics["Blocked"] = r.Blocked; h.Statistics["Minutes"] = (int)r.Length.TotalMinutes; } return h;
    }
}

// ---- Discord: off until the host has put in an address of their own server and switched it on
static class Hook {
    public static DiscordSettings Settings = DiscordSender.Defaults(); public static string Problem = ""; static readonly ConcurrentQueue<DiscordMessage> waiting = new ConcurrentQueue<DiscordMessage>(); static Thread worker; static volatile bool stop;
    static string Store { get { return Files.In("discord.json"); } }
    public static readonly string[][] Kinds = { new[] { "session_start", "A session starts" }, new[] { "session_end", "A session ends, with its report" }, new[] { "blocked_summary", "Blocked attempts of a session" }, new[] { "fleet_summary", "Vehicles used in a session" }, new[] { "lockdown", "Lockdown on or off" }, new[] { "handover", "A shift handover" } };
    public static void Load() { var s = Files.Get<DiscordSettings>(Store); if (s != null) { Settings.Enabled = s.Enabled; Settings.ProtectedWebhook = s.ProtectedWebhook ?? ""; if (s.Categories != null) foreach (var c in s.Categories) if (Settings.Categories.ContainsKey(c.Key)) Settings.Categories[c.Key] = c.Value; } }
    public static void Save() { Files.Put(Store, Files.Json().Serialize(Settings)); if (Settings.Enabled) Start(); }
    public static bool Ready { get { return Settings.ProtectedWebhook != ""; } }
    public static void SetAddress(string a) { string why; a = a.Trim(); if (!DiscordSecrets.LooksRight(a, out why)) throw new Oops("That is not a Discord webhook address. In Discord: Server Settings, Integrations, Webhooks, New Webhook, Copy Webhook URL."); Settings.ProtectedWebhook = DiscordSecrets.Protect(a); if (Settings.ProtectedWebhook == "") throw new Oops("Windows could not store the address safely, so it was not kept."); Save(); }
    public static void Send(string kind, string key, string title, string body, SessionReport r = null) {
        bool on; if (!Settings.Enabled || !Ready || !Settings.Categories.TryGetValue(kind, out on) || !on) return; var f = new List<DiscordField>();
        if (r != null) foreach (var x in new[] { new[] { "Length", (int)r.Length.TotalHours + " h " + r.Length.Minutes + " min" }, new[] { "Players", r.UniquePlayers.ToString() }, new[] { "Most at once", (r.PeakPlayers ?? 0).ToString() }, new[] { "Spawned", r.Spawned.ToString() }, new[] { "With Q", r.QRequests.ToString() }, new[] { "Blocked", r.Blocked.ToString() } }) f.Add(new DiscordField { Name = x[0], Value = x[1], Inline = true });
        waiting.Enqueue(new DiscordMessage { Key = kind + " " + key, Category = kind, Title = title, Body = body, Fields = f, Utc = DateTime.UtcNow }); Start();
    }
    static void Start() {
        if (worker != null && worker.IsAlive) return; stop = false; worker = new Thread(() => {      // apart from the window, which never waits for Discord
            string made = null; DiscordSender s = null; while (!stop) { try { if (s == null || made != Settings.ProtectedWebhook) { if (s != null) s.Dispose(); made = Settings.ProtectedWebhook; s = new DiscordSender(Settings, null, null); } DiscordMessage m; string why; while (waiting.TryDequeue(out m)) s.Queue(m, out why); s.Work(); Problem = s.LastProblem ?? ""; } catch { Problem = "Discord messages could not be sent"; } Thread.Sleep(1000); } if (s != null) s.Dispose();
        }) { IsBackground = true }; worker.Start();
    }
    public static string Test() {                         // only when the host clicks it
        var m = new DiscordMessage { Key = "test", Category = "announcement", Title = "Project Gravel is connected", Body = "This is a test from the mod manager.", Fields = new List<DiscordField>(), Utc = DateTime.UtcNow }; var a = DiscordSender.RealPost(DiscordSecrets.Unprotect(Settings.ProtectedWebhook), DiscordSender.BuildJson(m));
        return a.Status >= 200 && a.Status < 300 ? "" : a.Status == 0 ? "Discord could not be reached. Check your internet and try again." : a.Status == 401 || a.Status == 403 || a.Status == 404 ? "Discord does not know this webhook. Was it deleted? Copy its address again." : "Discord answered with error " + a.Status + ". Try again later.";
    }
    public static void Close() { stop = true; }
}

// ---- notes from Windows, for a host who is in the game or elsewhere; off until wanted
static class Note {
    public static Action<string, string> Out; static DateTime last; static int held;
    public static void Show(string title, string text) { if (Out == null || !Core.On(Core.Set["notify"])) return; if (DateTime.UtcNow - last < TimeSpan.FromSeconds(8)) { held++; return; } last = DateTime.UtcNow; if (held > 0) text += " (" + held + " more since the last note)"; held = 0; try { Out(title, text); } catch { } }
}
