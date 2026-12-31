// Project Gravel Mod Manager, the part that does the work: finds the game, installs, updates and removes mods.
// Made by razzerspark.
using System; using System.Threading;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

class Oops : Exception { public Oops(string t) : base(t) { } }        // something to tell the user, in plain words

class Mod {
    public string Id, Name, Line, Version, File, Sha, Icon, IconPng, Switch, Pick, Button;
    public string[] Games = new string[0], Replaces = new string[0];    // Replaces: older mods that this one took over
    public Dictionary<string, string[]> Brings = new Dictionary<string, string[]>();
    public Mod As(string version, string file, string sha) { var m = (Mod)MemberwiseClone(); m.Version = version; m.File = file; m.Sha = sha; m.Brings = new Dictionary<string, string[]>(); return m; }      // the same mod in another version
}
class Release { public string Version = "", Day = "", News = "", File = "", Sha = ""; public Dictionary<string, Mod> Mods = new Dictionary<string, Mod>(); }      // a version to go back to, with the mods of its day
class Book {                                              // mods.json: what there is and which versions
    public int Number; public string News = "", AppVersion, AppFile, AppSha, LoaderVersion, LoaderFile, LoaderSha;
    public List<Mod> Mods = new List<Mod>(); public List<Release> Older = new List<Release>(); public Dictionary<string, string> Builds = new Dictionary<string, string>(); public string Text;

    static string S(IDictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null ? v.ToString() : ""; }
    static string[] L(object o) { var l = o as IEnumerable; return l == null || o is string ? new string[0] : l.Cast<object>().Select(x => x.ToString()).ToArray(); }
    static string Check(string v, string pattern, string what) { if (!Regex.IsMatch(v, "^(?:" + pattern + ")$")) throw new Oops(Lang.Fill("The update list is damaged ({0}).", what)); return v; }
    const string FilePattern = @"[A-Za-z0-9_][A-Za-z0-9_.\- ]*(/[A-Za-z0-9_][A-Za-z0-9_.\- ]*)*", ShaPattern = "[0-9a-f]{64}", VersionPattern = @"\d{1,5}(\.\d{1,5}){1,3}";
    static string Line(string s, int most) { s = Regex.Replace(s, @"[\s\p{C}]+", " ").Trim(); return s.Length > most ? s.Substring(0, most).Trim() + "..." : s; }
    public static Book Read(string text) {                // whatever is wrong with a list, it is said in words, and the one before stays
        try { return ReadList(text); } catch (Oops) { throw; } catch (Exception) { throw new Oops("The update list could not be read."); }
    }
    static Book ReadList(string text) {
        Dictionary<string, object> d;
        try { d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(text); } catch { d = null; }
        if (d == null || !d.ContainsKey("app") || !d.ContainsKey("mods")) throw new Oops("The update list could not be read.");
        var b = new Book { Text = text };
        int.TryParse(S(d, "number"), out b.Number);
        var a = d["app"] as IDictionary<string, object>; var l = d["loader"] as IDictionary<string, object>;
        b.News = Line(S(a, "news"), 400); b.AppVersion = Check(S(a, "version"), VersionPattern, "app version"); b.AppFile = Check(S(a, "file"), FilePattern, "app file"); b.AppSha = Check(S(a, "sha256"), ShaPattern, "app check");
        b.LoaderVersion = Check(S(l, "version"), VersionPattern, "loader version"); b.LoaderFile = Check(S(l, "file"), FilePattern, "loader file"); b.LoaderSha = Check(S(l, "sha256"), ShaPattern, "loader check");
        object g; if (d.TryGetValue("builds", out g)) foreach (var p in (IDictionary<string, object>)g) b.Builds[p.Key] = p.Value.ToString();
        foreach (IDictionary<string, object> m in (IEnumerable)d["mods"]) {
            var x = new Mod { Id = Check(S(m, "id"), "[a-z0-9][a-z0-9_]{0,40}", "mod id"), Name = S(m, "name"), Line = S(m, "line"), Icon = S(m, "icon"), IconPng = S(m, "icon_png"), Switch = S(m, "switch"), Pick = S(m, "pick"), Button = S(m, "button") };
            x.Version = Check(S(m, "version"), VersionPattern, x.Id); x.File = Check(S(m, "file"), FilePattern, x.Id); x.Sha = Check(S(m, "sha256"), ShaPattern, x.Id);
            object o; if (m.TryGetValue("games", out o)) x.Games = L(o);
            if (m.TryGetValue("replaces", out o)) x.Replaces = L(o).Where(r => Regex.IsMatch(r, "^[a-z0-9][a-z0-9_]{0,40}$")).ToArray();
            if (m.TryGetValue("brings", out o) && o is IDictionary<string, object>) foreach (var p in (IDictionary<string, object>)o) x.Brings[p.Key] = L(p.Value);
            b.Mods.Add(x);
        }
        if (d.TryGetValue("older", out g) && g is IEnumerable && !(g is string)) foreach (var p in ((IEnumerable)g).OfType<IDictionary<string, object>>().Take(30)) try {      // one that cannot be read is left out, and spoils nothing
            var r = new Release { Version = Check(S(p, "version"), VersionPattern, "older version"), Day = Line(S(p, "day"), 40), News = Line(S(p, "news"), 400), File = Check(S(p, "file"), FilePattern, "older file"), Sha = Check(S(p, "sha256"), ShaPattern, "older check") }; object q;
            if (p.TryGetValue("mods", out q) && q is IDictionary<string, object>) foreach (var m in (IDictionary<string, object>)q) { var x = b.Mods.FirstOrDefault(y => y.Id == m.Key); var v = m.Value as IDictionary<string, object>; if (x != null && v != null) r.Mods[x.Id] = x.As(Check(S(v, "version"), VersionPattern, x.Id), Check(S(v, "file"), FilePattern, x.Id), Check(S(v, "sha256"), ShaPattern, x.Id)); } b.Older.Add(r);
        } catch (Oops) { }
        return b;
    }
}

static partial class Core {
    public const string Version = "3.8.67";
    public const string Coffee = "https://ko-fi.com/razzerspark82677";      // the donation page. Empty: no button anywhere
    public const string GitHub = "https://github.com/razzerspark", Discord = "https://discord.gg/dirttownhub";
    public const string PsychoPage = "https://github.com/blakeorlwnad/DirtTownMorePlayers", PsychoDownload = PsychoPage + "/releases/latest";
    // test versions have a list of mods and updates of their own, in beta/. Anybody can switch over on the Versions page; the setting is
    // empty until then, and an app that was downloaded as the beta counts as switched on. Every public version goes in that list too.
#if BETA
    const bool BetaBuild = true;
#else
    const bool BetaBuild = false;
#endif
    public static bool Beta { get { string s; return Set.TryGetValue("beta", out s) && s != "" ? On(s) : BetaBuild; } }
    static string BookFile { get { return Beta ? "mods-beta.json" : "mods.json"; } }
    static string Root = "https://raw.githubusercontent.com/razzerspark/project-gravel-mods/main/"; static string Base { get { return Root + (Beta ? "beta/" : ""); } }
    public static string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Project Gravel");
    internal static string SavesRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dirt Town");
#pragma warning disable 649
    static string SteamTest;
#pragma warning restore 649
    public static Book Book;
    public static string Game = "";
    public static readonly Dictionary<string, string> Set = new Dictionary<string, string>();
    public static readonly string[][] Defaults = {
        new[] { "backup", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Dirt Town Backups") }, new[] { "game", "" }, new[] { "psycho", "" },
        new[] { "key q", "F6" }, new[] { "key whitelist", "F7" }, new[] { "key show", "F8" }, new[] { "key reload", "F9" }, new[] { "key despawn", "Delete" }, new[] { "key lockdown", "F11" }, new[] { "key stamp", "F3" }, new[] { "key paint", "F4" },
        new[] { "check on startup", "true" }, new[] { "count me", "true" }, new[] { "back up saves", "true" }, new[] { "tell the host", "true" }, new[] { "host can spawn anything", "false" },
        new[] { "notify", "false" }, new[] { "crew hint", "true" }, new[] { "simple", "false" }, new[] { "side", "" }, new[] { "full home", "false" }, new[] { "join by itself", "" }, new[] { "beta", "" }, new[] { "language", "" }, new[] { "window", "" }, new[] { "maximised", "false" }, new[] { "size", "1" }, new[] { "text size", "1" }, new[] { "button size", ".74" }, new[] { "dash on", "false" }, new[] { "dash port", "8527" }, new[] { "dash phone", "false" }, new[] { "cleanup on", "false" }, new[] { "cleanup minutes", "60" }, new[] { "cleanup keep", "3" }, new[] { "cleanup left", "true" }, new[] { "cleanup careful", "true" }, new[] { "cleanup warn", "true" },
        new[] { "quiet", "false" }, new[] { "tell joins", "false" }, new[] { "tell leaves", "false" }, new[] { "note gap", "8" }, new[] { "note join", "true" }, new[] { "note leave", "true" }, new[] { "note lunch", "true" }, new[] { "note blocked", "true" }, new[] { "note spawn", "false" }, new[] { "note return", "false" }, new[] { "note cleanup", "true" }, new[] { "note lockdown", "true" }, new[] { "note session", "true" }, new[] { "note preset", "true" }, new[] { "site done", "" }, new[] { "contrast", "false" }, new[] { "start animation", "true" }, new[] { "note update", "true" }, new[] { "note problem", "true" }, new[] { "told", "0" } };
    // which settings of which mods a line of the Settings page stands for: setting, mod, the mod's own name for it
    static readonly string[][] Links = {
        new[] { "key q", "zz_q_vehicle", "switch key" }, new[] { "key whitelist", "vehicle_whitelist", "switch key" },
        new[] { "key show", "blocked_attempts_log", "show key" }, new[] { "key reload", "vehicle_whitelist", "reload key" },
        new[] { "key despawn", "force_despawn", "despawn key" }, new[] { "key lockdown", "host_tools", "lockdown key" }, new[] { "key stamp", "site_paint", "next stamp" }, new[] { "key paint", "site_paint", "paint key" }, new[] { "tell the host", "host_tools", "tell the host" }, new[] { "tell the host", "vehicle_whitelist", "tell the host" }, new[] { "tell the host", "zz_q_vehicle", "tell the host" }, new[] { "tell joins", "host_tools", "tell joins" }, new[] { "tell leaves", "host_tools", "tell leaves" },
        new[] { "host can spawn anything", "vehicle_whitelist", "host can spawn anything" }, new[] { "host can spawn anything", "zz_q_vehicle", "host can spawn anything" } };
    public static readonly string[] Stock = { "truck|Pickup truck", "excavator|Excavator", "large_loader|Large wheel loader", "dozer|Crawler dozer", "compactor|Single drum roller", "hauler|Articulated hauler", "hooklift|Hooklift truck", "bandvagn|Tracked carrier", "dirtbike|Dirt bike", "snowmobile|Snowmobile", "feeder|Track feeder", "trailer|Tipping trailer", "bale_trailer|Bale trailer", "wheeled_crusher|Wheeled crusher", "screener|Screener" };
    static readonly Encoding Utf8 = new UTF8Encoding(false), Latin = Encoding.GetEncoding(28591);

    // ---- start
    public static void Start() {
#if TEST
        Root = Environment.GetEnvironmentVariable("PG_BASE") ?? Root; Home = Environment.GetEnvironmentVariable("PG_HOME") ?? Home;
        SavesRoot = Environment.GetEnvironmentVariable("PG_SAVES") ?? SavesRoot; SteamTest = Environment.GetEnvironmentVariable("PG_STEAM");
        if (Environment.GetEnvironmentVariable("PG_BACKUP") != null) Defaults[0][1] = Environment.GetEnvironmentVariable("PG_BACKUP");
#endif
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        foreach (var d in Defaults) Set[d[0]] = d[1];
        // Treat an unrecognised on/off choice as missing. Keep defaults or
        // the last valid line. Do not change parsing of any mod's own INI.
        var switches = new HashSet<string>(Defaults.Where(d => d[1]=="true" || d[1]=="false").Select(d => d[0]));
        // The copy beside it counts when the file itself is gone or has nothing in it, as after a power cut.
        foreach (var file in new[] { SettingsFile, SettingsFile + ".bak" }) try {
            bool any = false;
            foreach (var l in File.ReadAllLines(file)) {
                int i=l.IndexOf('=');
                if (i<=0) continue;
                string key=l.Substring(0,i).Trim(), value=l.Substring(i+1).Trim();
                if (!Set.ContainsKey(key)) continue;
                if (switches.Contains(key)) {
                    switch (value.ToLowerInvariant()) {
                        case "1": case "yes": case "true": case "on":
                        case "0": case "no": case "false": case "off": break;
                        default: continue;
                    }
                }
                Set[key]=value; any=true;
            }
            if (any) break;
        } catch { }
        Book = Book.Read(Encoding.UTF8.GetString(Resource("mods.json")));
        try { var kept = Book.Read(File.ReadAllText(Path.Combine(Home, BookFile))); if (kept.Number > Book.Number) Book = kept; } catch { }
        Game = IsGame(Set["game"]) ? Set["game"] : FindGame();
        ReadBack(); People.Load(); try { People.Push(); } catch { } Places.Load(); Speech.Load(); Journal.Load(); Hook.Load(); if (Hook.Settings.Enabled) Hook.Save();
        var me = Assembly.GetExecutingAssembly().Location; new Thread(() => Tidy(me, 15)) { IsBackground = true }.Start();
    }
    // What this app itself left behind and nobody needs any more: the app from before an update, halves of files that were being written,
    // and all but the newest five copies of its settings from going back a version. Nothing of the user, the game or another mod.
    public static void Tidy(string me, int tries) {
        for (int i = 0; File.Exists(me + ".old"); ) { try { File.Delete(me + ".old"); break; } catch { } if (++i >= tries) break; Thread.Sleep(1000); }      // Windows can hold it until the old one has really closed
        Action<string, TimeSpan> stale = (f, age) => { try { var at = File.GetLastWriteTimeUtc(f); if (at.Year > 1601 && DateTime.UtcNow - at > age) File.Delete(f); } catch { } };      // a file that has just gone says 1601: that is not old, it was saved under its name this moment
        var day = TimeSpan.FromDays(1); stale(me + ".new", TimeSpan.FromHours(1));
        try { foreach (var f in Directory.GetFiles(Home, "*.new")) stale(f, day); } catch { }
        try {
            var kept = Path.Combine(Home, "kept");
            if (Directory.Exists(kept)) foreach (var d in Directory.GetDirectories(kept).Where(d => Regex.IsMatch(Path.GetFileName(d), @" \d{4}-\d\d-\d\d \d\d-\d\d-\d\d$")).OrderByDescending(d => d.Substring(d.Length - 19), StringComparer.Ordinal).Skip(5)) try { Directory.Delete(d, true); } catch { }
        } catch { }
        if (Game == "" || Running) return;
        stale(Path.Combine(Game, "project_gravel_test.tmp"), day); stale(Path.Combine(Game, "version.dll.new"), day);
        foreach (var m in new[] { "whitelist", "host_tools" }) try { foreach (var f in Directory.GetFiles(ModDir(m), "*.new")) stale(f, day); } catch { }
    }
    static string SettingsFile { get { return Path.Combine(Home, "settings.ini"); } }
    public static void SaveSettings() {
        Directory.CreateDirectory(Home);
        string part = SettingsFile + ".new";              // whole or not at all, and the one before is kept beside it
        File.WriteAllLines(part, Set.Select(p => p.Key + " = " + p.Value).ToArray(), Utf8);
        if (File.Exists(SettingsFile)) File.Replace(part, SettingsFile, SettingsFile + ".bak"); else File.Move(part, SettingsFile);
    }
    // the mods' own files count: a key may have been changed there
    public static bool NotePart(string k) { return k == "notify" || k == "quiet" || k.StartsWith("note ") || k.StartsWith("tell "); }      // what the Notifications page looks after
    static bool Knows(string[] l) { return l[0] != "tell joins" && l[0] != "tell leaves" || Compare(Installed("host_tools"), "1.6") >= 0; }
    // in quiet mode the mods are told no, whatever the host has set
    public static void ReadBack() { bool quiet = Quiet.On; foreach (var l in Links) { if (quiet && l[0].StartsWith("tell ")) continue; var v = Installed(l[1]) == "" ? null : GetIni(l[1], l[2]); if (!string.IsNullOrEmpty(v)) Set[l[0]] = v; } }
    public static void PushSettings(string only = null) { foreach (var l in Links) if ((only == null || l[1] == only) && Installed(l[1]) != "" && Knows(l)) PutIni(l[1], l[2], Quiet.On && l[0].StartsWith("tell ") ? "false" : Set[l[0]]); if ((only == null || only == "host_tools") && Compare(Installed("host_tools"), "1.6") >= 0) PutIni("host_tools", "quiet", Quiet.On ? "true" : "false"); }
    public static void PushTells() { foreach (var l in Links.Where(x => x[0].StartsWith("tell "))) if (Installed(l[1]) != "" && Knows(l)) PutIni(l[1], l[2], Quiet.On ? "false" : Set[l[0]]); if (Compare(Installed("host_tools"), "1.6") >= 0) PutIni("host_tools", "quiet", Quiet.On ? "true" : "false"); }
    public static bool On(string v) { v = (v ?? "").Trim().ToLowerInvariant(); return v != "false" && v != "off" && v != "no" && v != "0"; }

    // ---- the game's folder
    public static bool IsGame(string d) { try { return !string.IsNullOrEmpty(d) && File.Exists(Path.Combine(d, "dirttown.exe")); } catch { return false; } }
    public static string Resolve(string d) {              // a folder somebody pointed at: itself, one it is inside of, or one just below
        try {
            for (var u = d; !string.IsNullOrEmpty(u); u = Path.GetDirectoryName(u)) if (IsGame(u)) return u;
            foreach (var s in new[] { "Dirt Town", "common/Dirt Town", "steamapps/common/Dirt Town" }) { var t = Path.GetFullPath(Path.Combine(d, s)); if (IsGame(t)) return t; }
        } catch { }
        return "";
    }
    static string InLibrary(string lib) {
        try {
            var apps = Path.Combine(lib, "steamapps"); var names = new List<string>(); var acf = Path.Combine(apps, "appmanifest_5275590.acf");
            if (File.Exists(acf)) { var m = Regex.Match(File.ReadAllText(acf), "\"installdir\"\\s+\"([^\"]+)\""); if (m.Success) names.Add(m.Groups[1].Value); }
            names.Add("Dirt Town");
            foreach (var n in names) { var d = Path.Combine(Path.Combine(apps, "common"), n); if (IsGame(d)) return Path.GetFullPath(d); }
        } catch { }
        return "";
    }
    static string Reg(string key, string name) { try { return Registry.GetValue(key, name, null) as string; } catch { return null; } }
    public static string FindGame() {
        foreach (var p in Process.GetProcessesByName("dirttown")) try { var d = Path.GetDirectoryName(p.MainModule.FileName); if (IsGame(d)) return d; } catch { }
        var roots = new List<string>();
        if (SteamTest != null) roots.Add(SteamTest);
        else foreach (var r in new[] { Reg(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath"), Reg(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"), Reg(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath") }) if (!string.IsNullOrEmpty(r)) roots.Add(r);
        var libs = new List<string>(roots);
        foreach (var r in roots) foreach (var s in new[] { "steamapps", "config" }) try {
            var f = Path.Combine(Path.Combine(r, s), "libraryfolders.vdf");
            if (File.Exists(f)) foreach (Match m in Regex.Matches(File.ReadAllText(f), "\"path\"\\s+\"([^\"]+)\"")) libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
        } catch { }
        foreach (var l in libs) { var d = InLibrary(l); if (d != "") return d; }
        foreach (var k in new[] { @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 5275590", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 5275590" }) { var d = Reg(k, "InstallLocation"); if (IsGame(d)) return d; }
        return "";
    }
    public static string SearchDrives(Action<string> say) {   // a few folders deep; for games that Steam does not list
        var q = new Queue<KeyValuePair<string, int>>();
        if (SteamTest != null) q.Enqueue(new KeyValuePair<string, int>(SteamTest, 0));
        else foreach (var d in DriveInfo.GetDrives()) try { if (d.IsReady && (d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable)) q.Enqueue(new KeyValuePair<string, int>(d.RootDirectory.FullName, 0)); } catch { }
        var skip = new HashSet<string>(new[] { "windows", "windows.old", "programdata", "appdata", "$recycle.bin", "system volume information", "recovery", "node_modules" });
        while (q.Count > 0) {
            var c = q.Dequeue();
            try {
                if (c.Value < 3) say("Searching " + c.Key);
                if (IsGame(c.Key)) return c.Key;
                var l = InLibrary(c.Key); if (l != "") return l;
                if (c.Value >= 5) continue;
                foreach (var s in Directory.GetDirectories(c.Key)) if (!skip.Contains(Path.GetFileName(s).ToLowerInvariant()) && (File.GetAttributes(s) & FileAttributes.ReparsePoint) == 0) q.Enqueue(new KeyValuePair<string, int>(s, c.Value + 1));
            } catch { }
        }
        return "";
    }
    public static bool Running {
        get {
#if TEST
            if (File.Exists(Path.Combine(Home, "running"))) return true;
#endif
            var p = Process.GetProcessesByName("dirttown"); foreach (var x in p) x.Dispose(); return p.Length > 0;
        }
    }
    // ---- PSYCHO's own app for 8 players, which stays open while somebody hosts: is it, and where is it
    const string PsychoName = "DirtTownMorePlayers";
    public static bool PsychoRuns() {                     // also learns the place, so that nobody has to look for it
#if TEST
        if (File.Exists(Path.Combine(Home, "psycho"))) return true;
#endif
        bool any = false;
        foreach (var p in Process.GetProcesses()) using (p) try {
            if (!p.ProcessName.StartsWith(PsychoName, StringComparison.OrdinalIgnoreCase)) continue; any = true;
            if (Set["psycho"] == "" || !File.Exists(Set["psycho"])) { var f = p.MainModule.FileName; if (IsPsycho(f)) { Set["psycho"] = f; SaveSettings(); } }
        } catch { }
        return any;
    }
    public static bool IsPsycho(string f) { try { return !string.IsNullOrEmpty(f) && File.Exists(f) && Path.GetFileName(f).StartsWith(PsychoName, StringComparison.OrdinalIgnoreCase) && f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase); } catch { return false; } }
    public static bool HasPsycho { get { return IsPsycho(Set["psycho"]); } }
    public static void OpenPsycho() {
        if (PsychoRuns()) throw new Oops("The 8 player app is open already.");
        if (!HasPsycho) throw new Oops("The 8 player app is not where it was. Show me DirtTownMorePlayers.exe again.");
        try { Process.Start(new ProcessStartInfo(Set["psycho"]) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(Set["psycho"]) }); } catch (System.ComponentModel.Win32Exception) { throw new Oops("The 8 player app was not opened."); }
    }
    static string hashOf, hashIs;
    public static string Build() {                        // the game's build by its exe; "" = one that the list does not know
        try {
            var f = new FileInfo(Path.Combine(Game, "dirttown.exe")); var k = f.FullName + f.Length + f.LastWriteTimeUtc.Ticks;
            if (k != hashOf) { hashIs = Sha(File.ReadAllBytes(f.FullName)); hashOf = k; }
            string b; return Book.Builds.TryGetValue(hashIs, out b) ? b : "";
        } catch { return ""; }
    }
    public static bool Fits(Mod m) { return m.Games.Length == 0 || Array.IndexOf(m.Games, Build()) >= 0; }
    public static bool CanWrite() {
        try { var t = Path.Combine(Game, "project_gravel_test.tmp"); File.WriteAllText(t, "x"); File.Delete(t); return true; } catch { return false; }
    }

    // ---- files
    public static string Mods { get { return Path.Combine(Game, "mods"); } }
    public static string ModDir(string id) { return Path.Combine(Mods, id); }
    public static string Sha(byte[] b) { using (var s = SHA256.Create()) return string.Concat(s.ComputeHash(b).Select(x => x.ToString("x2"))); }
    public static byte[] Resource(string name) {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) { if (s == null) return null; var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }
    }
    static byte[] Download(string file, Action<int> part) {
        try {
            var r = (HttpWebRequest)WebRequest.Create(Base + Uri.EscapeUriString(file)); r.UserAgent = "ProjectGravelModManager/" + Version; r.Timeout = r.ReadWriteTimeout = 20000;
            r.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using (var a = r.GetResponse()) using (var s = a.GetResponseStream()) {
                var m = new MemoryStream(); var buf = new byte[65536]; int n; long all = a.ContentLength;
                while ((n = s.Read(buf, 0, buf.Length)) > 0) { m.Write(buf, 0, n); if (m.Length > 200 << 20) throw new Oops("That download is far too big, so it was stopped."); if (part != null && all > 0) part((int)(m.Length * 100 / all)); }
                return m.ToArray();
            }
        } catch (WebException e) {
            var h = e.Response as HttpWebResponse;
            if (h != null && h.StatusCode == HttpStatusCode.NotFound) throw new Oops("There is nothing on the update page yet. Try again later.");
            throw new Oops("Could not reach the update page. Check your internet and try again.");
        } catch (IOException) { throw new Oops("The download was cut off. Try again."); }
    }
    static byte[] Get(string file, string sha, Action<int> part) {     // from inside this app when it is the same, else from GitHub; always checked
        var b = Resource(file.Substring(file.LastIndexOf('/') + 1));
        if (b != null && Sha(b) == sha) return b;
        b = Download(file, part);
        if (Sha(b) != sha) throw new Oops("A download did not match its check, so it was not used. Try again in a few minutes.");
        return b;
    }
    public static int Compare(string a, string b) {
        var x = a.Split('.'); var y = b.Split('.');
        for (int i = 0; i < Math.Max(x.Length, y.Length); i++) { int p = 0, q = 0; if (i < x.Length) int.TryParse(x[i], out p); if (i < y.Length) int.TryParse(y[i], out q); if (p != q) return p < q ? -1 : 1; }
        return 0;
    }
    public static string Installed(string id) {           // its version, "" = not there
        try {
            var f = Path.Combine(ModDir(id), "mod.toml"); if (Game == "" || !File.Exists(f)) return "";
            var m = Regex.Match(File.ReadAllText(f), "(?m)^\\s*version\\s*=\\s*\"([^\"]+)\""); return m.Success ? m.Groups[1].Value : "0.0";
        } catch { return ""; }
    }
    public static string Before(Mod m) { foreach (var r in m.Replaces) { var v = Installed(r); if (v != "") return v; } return ""; }      // the version of what it takes over
    public static bool Outdated(Mod m) { var v = Installed(m.Id); return v != "" && Compare(v, m.Version) < 0 || Before(m) != ""; }

    // ---- a mod's settings file, which the loader reads again while the game runs
    static string Ini(string id) { return Path.Combine(Path.Combine(Game, "mod_configs"), id + ".ini"); }
    static Match Line(string t, string name) { return Regex.Match(t, "(?mi)^[ \\t]*" + Regex.Escape(name) + "[ \\t]*=[ \\t]*([^\\r\\n]*?)[ \\t]*\\r?$"); }
    static readonly Regex AnyLine = new Regex(@"(?m)^[ \t]*([A-Za-z][A-Za-z0-9 _-]*?)[ \t]*=[ \t]*([^\r\n]*?)[ \t]*\r?$");
    public static Dictionary<string, string> AllIni(string id) { var d = new Dictionary<string, string>(); try { foreach (Match m in AnyLine.Matches(File.ReadAllText(Ini(id)))) d[m.Groups[1].Value] = m.Groups[2].Value; } catch { } return d; }
    // ---- which site is loaded, by the game's own log
    static string site = "", siteMark = ""; static DateTime siteAt;
    public static string SiteName(bool now = false) {
        if (!now && DateTime.UtcNow - siteAt < TimeSpan.FromSeconds(20)) return site == "" ? "Unknown site" : site; siteAt = DateTime.UtcNow;
        try { var f = new FileInfo(Path.Combine(SavesRoot, "dirttown.log")); string k = f.Length + "|" + f.LastWriteTimeUtc.Ticks; if (k == siteMark) return site == "" ? "Unknown site" : site; siteMark = k; var m = Regex.Matches(Shared(f.FullName), @"(?m)^site '([^\r\n]*)' loaded in").Cast<Match>().LastOrDefault(x => x.Groups[1].Value != "start"); site = m == null ? "" : Clean(m.Groups[1].Value); } catch (FileNotFoundException) { siteMark = site = ""; } catch (DirectoryNotFoundException) { siteMark = site = ""; } catch { siteMark = ""; /* busy for a moment: keep the name, or the zones would drop out of the game, and read again */ } return site == "" ? "Unknown site" : site;
    }
    public static DateTime LogTime() { try { return File.GetLastWriteTimeUtc(LoaderLog); } catch { return DateTime.MinValue; } }
    public static void PutTools(string file, string text) { var d = ModDir("host_tools"); if (Directory.Exists(d)) SwapIn(Path.Combine(d, file), text); }
    public static string GetIni(string id, string name) { try { var m = Line(File.ReadAllText(Ini(id)), name); return m.Success ? m.Groups[1].Value : null; } catch { return null; } }
    public static void PutIni(string id, string name, string value) {
        value = Regex.Replace(value, "[\\r\\n]", ""); string t = "";
        Directory.CreateDirectory(Path.GetDirectoryName(Ini(id)));
        try { t = File.ReadAllText(Ini(id)); } catch (FileNotFoundException) { }
        var m = Line(t, name);
        if (m.Success) { if (m.Groups[1].Value == value) return; t = t.Substring(0, m.Groups[1].Index) + value + t.Substring(m.Groups[1].Index + m.Groups[1].Length); }
        else { if (t != "" && !t.EndsWith("\n")) t += "\r\n"; t += name + " = " + value + "\r\n"; }
        File.WriteAllText(Ini(id), t, Utf8);
    }

    // ---- the loader
    public static string LoaderVersion() {                // "" = no version.dll, "?" = one that is something else
        var p = Path.Combine(Game, "version.dll"); if (!File.Exists(p)) return "";
        var m = Regex.Match(Latin.GetString(File.ReadAllBytes(p)), @"DT-MOD-LOADER-VERSION=(\d+\.\d+(\.\d+)?)"); return m.Success ? m.Groups[1].Value : "?";
    }
    static void PutLoader(Action<int> part) {
        var now = LoaderVersion();
        if (now != "" && now != "?" && Compare(now, Book.LoaderVersion) >= 0) return;
        var zip = Get(Book.LoaderFile, Book.LoaderSha, part); byte[] dll = null;
        using (var z = new ZipArchive(new MemoryStream(zip))) foreach (var e in z.Entries) if (e.Name == "version.dll") dll = Bytes(e);
        if (dll == null) throw new Oops("The mod loader's download is not complete.");
        var p = Path.Combine(Game, "version.dll");
        if (now != "") { var b = Path.Combine(Set["backup"], "replaced files"); Directory.CreateDirectory(b); File.Copy(p, Path.Combine(b, "version.dll " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss")), true); }
        Replace(p, dll);
    }
    static byte[] Bytes(ZipArchiveEntry e) { using (var s = e.Open()) { var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); } }
    internal static void Replace(string path, byte[] what) {
        string old = PutFile(path, what);
        if (old != null) try { File.Delete(old); } catch { }
    }
#if TEST
    internal static Action<string> Staged; // let the checks remove a staged file at the exact point of replacement
#endif
    static string PutFile(string path, byte[] what) {
        string t = path + ".new", old = path + "." + Guid.NewGuid().ToString("N") + ".old";
        try {
            File.WriteAllBytes(t, what);
#if TEST
            if (Staged != null) Staged(t);
#endif
            if (!File.Exists(path)) { File.Move(t, path); return null; }
            File.Replace(t, path, old);
            return old;
        } catch {
            if (!File.Exists(path) && File.Exists(old)) File.Move(old, path);
            throw;
        } finally { try { File.Delete(t); } catch { } }
    }
    static void PutMod(string dir, List<KeyValuePair<string, byte[]>> files) {
        var done = new Stack<KeyValuePair<string, string>>();
        try {
            foreach (var f in files.OrderBy(f => f.Key == "mod.toml")) {
                var path = Path.Combine(dir, f.Key);
                done.Push(new KeyValuePair<string, string>(path, PutFile(path, f.Value)));
            }
        } catch {
            bool restored = true;
            foreach (var f in done) try {
                if (f.Value == null) File.Delete(f.Key);
                else if (File.Exists(f.Key)) File.Replace(f.Value, f.Key, null);
                else File.Move(f.Value, f.Key);
            } catch { restored = false; } // keep any remaining originals for recovery
            if (!restored) throw new Oops("I couldn't restore every mod file. Check the .old files in the mod folder before starting the game.");
            throw;
        }
        foreach (var f in done) if (f.Value != null) try { File.Delete(f.Value); } catch { }
    }

    // ---- install, update, remove
    static void Closed() { if (Running) throw new Oops("Dirt Town is running. Save and close it first, then try again."); }
    public static void BackUp(string why = "Before changing mods") {                         // the game's saves, the last ten times
        if (!On(Set["back up saves"]) || !Directory.Exists(SavesRoot)) return;
        try { if (Vault.Make("Automatic", why, false).Done) return; } catch { }      // else as it was done before: a plain copy of the saves
        var to = Path.Combine(Path.Combine(Set["backup"], "saves"), DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss")); bool any = false;
        foreach (var who in Directory.GetDirectories(SavesRoot)) { var s = Path.Combine(who, "saves"); if (Directory.Exists(s)) { CopyAll(s, Path.Combine(to, Path.GetFileName(who))); any = true; } }
        if (!any) return;
        var old = Directory.GetDirectories(Path.GetDirectoryName(to)).Where(d => Regex.IsMatch(Path.GetFileName(d), @"^\d{4}-\d\d-\d\d \d\d-\d\d-\d\d$")).OrderByDescending(d => Path.GetFileName(d)).Skip(10);
        foreach (var d in old) try { Directory.Delete(d, true); } catch { }
    }
    static void CopyAll(string a, string b) {
        Directory.CreateDirectory(b);
        foreach (var f in Directory.GetFiles(a)) File.Copy(f, Path.Combine(b, Path.GetFileName(f)), true);
        foreach (var d in Directory.GetDirectories(a)) CopyAll(d, Path.Combine(b, Path.GetFileName(d)));
    }
    public static Mod Find(string id) { return Book.Mods.FirstOrDefault(m => m.Id == id); }
    // what comes along: a mod that was split in two brings its other half, so an update takes nothing away
    static List<Mod> With(IEnumerable<Mod> want) {
        var l = new List<Mod>();
        foreach (var m in want) { if (!l.Contains(m)) l.Add(m); string[] more; if (m.Brings.TryGetValue(Installed(m.Id), out more)) foreach (var id in more) { var x = Find(id); if (x != null && Installed(id) == "" && !l.Contains(x)) l.Add(x); } }
        return l;
    }
    public static void Install(IEnumerable<Mod> want, Action<string, int> say) {
        Closed();
        if (!IsGame(Game)) throw new Oops("Dirt Town was not found. Show me its folder in Settings.");
        var list = With(want); if (list.Count == 0) return;
        foreach (var m in list) if (!Fits(m)) throw new Oops(m.Name + " is not ready for this version of Dirt Town yet. Check for updates again later.");
        var got = new List<byte[]>(); int i = 0;
        foreach (var m in list) { var n = i++; say("Getting " + m.Name, n * 60 / list.Count); got.Add(Get(m.File, m.Sha, p => say("Getting " + m.Name, (n * 100 + p) * 60 / list.Count / 100))); }   // all of it first, then change things
        var ready = new List<List<KeyValuePair<string, byte[]>>>();
        for (i = 0; i < list.Count; i++) {
            var m = list[i]; var files = new List<KeyValuePair<string, byte[]>>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var z = new ZipArchive(new MemoryStream(got[i]))) foreach (var e in z.Entries) {
                if (e.FullName != e.Name || !names.Add(e.Name) || !Regex.IsMatch(e.Name, @"^[A-Za-z0-9_][A-Za-z0-9_ ]*\.(dll|toml|txt)\z")) throw new Oops(m.Name + "'s download has a file in it that does not belong there.");
                files.Add(new KeyValuePair<string, byte[]>(e.Name, Bytes(e)));
            }
            if (!files.Any(f => f.Key == "mod.toml")) throw new Oops(m.Name + "'s download is not complete.");
            ready.Add(files);
        }
        Closed();
        say("Backing up your saves", 65); BackUp();
        say("Setting up the mod loader", 75); PutLoader(null);
        for (i = 0; i < list.Count; i++) {
            var m = list[i]; say("Installing " + m.Name, 80 + i * 20 / list.Count);
            var dir = ModDir(m.Id);
            string was = Installed(m.Id); Directory.CreateDirectory(dir);
            PutMod(dir, ready[i]);
            if (m.Id == "zz_q_vehicle" && was == "") foreach (var k in new[] { "q vehicle", "one each" }) { var v = GetIni("no_dirt_bikes", k); if (v != null && GetIni(m.Id, k) == null) PutIni(m.Id, k, v); }   // its choice in No Dirt Bikes 2.0
            foreach (var r in m.Replaces) if (Directory.Exists(ModDir(r))) Directory.Delete(ModDir(r), true);
            PushSettings(m.Id); if (m.Id == "host_tools") People.Push();
        }
        say("Done", 100);
    }
    public static void Remove(Mod m) { Closed(); BackUp(); Directory.Delete(ModDir(m.Id), true); }

    // ---- updates
    public static void FetchBook() {
        var t = Encoding.UTF8.GetString(Download("mods.json", null)).TrimStart('\uFEFF'); var b = Book.Read(t);
        if (b.Number < Book.Number) return;
        Book = b;
        try { Directory.CreateDirectory(Home); File.WriteAllText(Path.Combine(Home, BookFile), t, Utf8); } catch { }
    }
    // over to the test versions, or back. All or nothing: without the other list nothing changes
    public static void SwitchBeta(bool on) {
        string was = Set["beta"]; if (on == Beta) return; Set["beta"] = on ? "true" : "false";
        try { var t = Encoding.UTF8.GetString(Download("mods.json", null)).TrimStart('\uFEFF'); var b = Book.Read(t); Directory.CreateDirectory(Home); File.WriteAllText(Path.Combine(Home, BookFile), t, Utf8); Set["told"] = ""; SaveSettings(); Book = b; }
        catch { Set["beta"] = was; throw; }
    }
    // the version that the list has as its newest, to go back to from a test version
    public static Release Newest { get { return new Release { Version = Book.AppVersion, News = Book.News, File = Book.AppFile, Sha = Book.AppSha, Mods = Book.Mods.ToDictionary(m => m.Id) }; } }
    public static bool AppOld { get { return Compare(Version, Book.AppVersion) < 0; } }
    public static List<Mod> Old() { return Book.Mods.Where(Outdated).ToList(); }
    public static byte[] GetApp(string file, string sha, Action<string, int> say) { var b = Get(file, sha, p => say("Getting that version of this app", p)); if (b.Length < 1000 || b[0] != 'M' || b[1] != 'Z') throw new Oops("That version of this app is damaged, so it was not used."); return b; }
    public static void UpdateApp(Action<string, int> say) { PutApp(GetApp(Book.AppFile, Book.AppSha, say)); }
    // the app's own files, as they are now: an older version may not know all of what is in them
    public static string KeepOwn(string why) { var to = Path.Combine(Home, "kept", why + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss")); Directory.CreateDirectory(to); foreach (var f in Directory.GetFiles(Home).Where(f => f.EndsWith(".json") || f.EndsWith(".ini"))) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true); return to; }
    public static void PutApp(byte[] b) {                 // the running exe steps aside for the other one
        var me = Assembly.GetExecutingAssembly().Location;
        try {
            File.WriteAllBytes(me + ".new", b);
            if (File.Exists(me + ".old")) File.Delete(me + ".old");
            File.Move(me, me + ".old");
            try { File.Move(me + ".new", me); } catch { File.Move(me + ".old", me); throw; }
        } catch (Oops) { throw; } catch (Exception) { throw new Oops("Windows would not let me replace this app. Move it to your Desktop and try again."); }
    }

    // ---- vehicles
    public class Vehicle { public string Id, Name, From = "", Picture; public bool Allowed = true, Modded; }
    static string Clean(string s) { s = Regex.Replace(s ?? "", @"\p{C}", " ").Trim(); return s.Length > 48 ? s.Substring(0, 47) + "." : s; }
    static List<Vehicle> StockList() { return Stock.Select(s => new Vehicle { Id = s.Split('|')[0], Name = s.Split('|')[1] }).ToList(); }
    public static List<Vehicle> ForQ() {
        var l = new List<Vehicle>();
        try { foreach (var s in File.ReadAllLines(Path.Combine(ModDir("zz_q_vehicle"), "vehicle names.txt"))) { var p = s.Split('\t'); if (p.Length == 2 && p[0] != "") l.Add(new Vehicle { Id = p[0].TrimStart('\uFEFF'), Name = Clean(p[1]) }); } } catch { }
        return AddMods(l.Count > 0 ? l : StockList()).Where(v => v.Id != "dirtbike").ToList();
    }
    // ---- Steam Workshop mods, all off or on at once. Nothing is moved: Steam and the game would put the files straight back. The game has
    // a list of its own of mods that are off, [[mod_off]] in settings.machine.toml, which it reads when it starts and writes when it closes.
    // "workshop off.txt" remembers which ones this app put on it ("account <tab> mod"), so those the player had off before stay off.
    static readonly Regex OffPart = new Regex(@"(?m)^[ \t]*\[\[[ \t]*mod_off[ \t]*\]\][^\n]*(?:\n(?![ \t]*\[)[^\n]*)*\n?"), ItemNumber = new Regex("^[0-9]{5,20}$");
    static string OffFile { get { return Path.Combine(Home, "workshop off.txt"); } }
    static string GameSet(string who) { return Path.Combine(who, "settings.machine.toml"); }
    public static List<string> Homes() { try { return Directory.GetDirectories(SavesRoot).ToList(); } catch { return new List<string>(); } }      // a folder for each Steam account that played here
    static List<string> Accounts() { try { return Directory.GetDirectories(SavesRoot).Where(d => File.Exists(GameSet(d))).ToList(); } catch { return new List<string>(); } }
    static List<string> OffList(string toml) { return OffPart.Matches(toml).Cast<Match>().Select(m => Value(m.Value, "id")).Where(s => s != "").Distinct().ToList(); }
    static readonly Dictionary<string, KeyValuePair<string, List<string>>> shop = new Dictionary<string, KeyValuePair<string, List<string>>>();
    static List<string> ShopIds(string who) {             // Workshop items by their folders' numbers, copies in "mods" too; read again when a folder comes or goes
        lock (shop) {
            var dirs = new[] { "mods", "workshop-mods" }.Select(d => new DirectoryInfo(Path.Combine(who, d))).Where(d => d.Exists).ToList(); string mark = string.Join("|", dirs.Select(d => d.LastWriteTimeUtc.Ticks.ToString()).ToArray()); KeyValuePair<string, List<string>> k;
            if (shop.TryGetValue(who, out k) && k.Key == mark) return k.Value; var l = new List<string>();
            foreach (var d in dirs) foreach (var x in d.GetDirectories()) if (ItemNumber.IsMatch(x.Name)) try { var id = Value(Top(File.ReadAllText(Path.Combine(x.FullName, "mod.toml"))), "id"); if (id != "" && !l.Contains(id) && !Regex.IsMatch(id, @"['\p{C}]")) l.Add(id); } catch { }
            shop[who] = new KeyValuePair<string, List<string>>(mark, l); return l;
        }
    }
    static List<string[]> Ours() { try { return File.ReadAllLines(OffFile).Select(s => s.Split('\t')).Where(s => s.Length == 2).ToList(); } catch { return new List<string[]>(); } }
    public static bool ShopOff { get { return File.Exists(OffFile); } }
    public static int ShopAll, ShopOn;                    // how many there are, and how many the game will load
    public static void CountShop() { int a = 0, n = 0; foreach (var who in Accounts()) try { var ids = ShopIds(who); var off = OffList(File.ReadAllText(GameSet(who))); if (ids.Count > a) { a = ids.Count; n = ids.Count(i => !off.Contains(i)); } } catch { } ShopAll = a; ShopOn = n; }
    static void PutOff(string who, List<string> off) {
        var f = GameSet(who); var t = File.ReadAllText(f); var b = new StringBuilder(OffPart.Replace(t, "").TrimEnd('\r', '\n', ' ', '\t') + "\n"); foreach (var id in off) b.Append("\n[[mod_off]]\nid = '" + id + "'\n");
        File.WriteAllText(f + ".pg", b.ToString(), Utf8); File.Replace(f + ".pg", f, null);      // the whole file or none of it
    }
    static bool shopSafe;                                 // saves and settings were copied since this app was opened
    static List<string> Safely() {                        // what is needed before the list is changed
        Closed(); var all = Accounts(); if (all.Count == 0) throw new Oops("I could not find the game's settings. Start Dirt Town once, close it and try again."); if (shopSafe) return all; BackUp("Before switching Workshop mods");
        var keep = Path.Combine(Set["backup"], "game settings"); Directory.CreateDirectory(keep); foreach (var who in all) File.Copy(GameSet(who), Path.Combine(keep, "settings.machine " + Path.GetFileName(who) + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".toml"), true);
        shopSafe = true; return all;
    }
    public static void SwitchShop(bool on) {
        var all = Safely(); var ours = Ours(); if (on && !ShopOff) { foreach (var who in all) { var ids = ShopIds(who); PutOff(who, OffList(File.ReadAllText(GameSet(who))).Where(i => !ids.Contains(i)).ToList()); } CountShop(); return; }
        if (on) { foreach (var who in all) { var mine = new HashSet<string>(ours.Where(o => o[0] == Path.GetFileName(who)).Select(o => o[1])); PutOff(who, OffList(File.ReadAllText(GameSet(who))).Where(i => !mine.Contains(i)).ToList()); } File.Delete(OffFile); }
        else More(true);
        CountShop();
    }
    // Off: also those that were subscribed to since, but not once the player has switched one of them on again.
    public static bool More(bool first = false) {
        if (!first && !ShopOff || Running) return false; var ours = Ours(); var add = new Dictionary<string, List<string>>();
        foreach (var who in Accounts()) { string a = Path.GetFileName(who); var off = OffList(File.ReadAllText(GameSet(who))); var l = ShopIds(who).Where(i => !off.Contains(i) && (first || !ours.Any(o => o[0] == a && o[1] == i))).ToList(); if (!first && ours.Any(o => o[0] == a && !off.Contains(o[1]))) continue; if (l.Count > 0) { add[who] = off.Concat(l).ToList(); ours.RemoveAll(o => o[0] == a && l.Contains(o[1])); ours.AddRange(l.Select(i => new[] { a, i })); } }
        if (add.Count == 0 && !first) return false;
        Directory.CreateDirectory(Home); File.WriteAllLines(OffFile + ".new", ours.Select(o => o[0] + "\t" + o[1]).ToArray(), Utf8); File.Copy(OffFile + ".new", OffFile, true); File.Delete(OffFile + ".new");      // first what to undo, then do it
        foreach (var x in add) PutOff(x.Key, x.Value); return true;
    }
    // the Workshop page: every mod in the game's two folders, by itself
    public class ShopMod { public string Who, Id, Name, Author, Version, Number, Folder, Picture; public int Vehicles; public long Size; public bool On, Own; }
    static readonly Dictionary<string, long> weighed = new Dictionary<string, long>();
    public static long Weigh(ShopMod m) {                 // slow the first time: a mod is dozens of files
        string k; try { k = m.Folder + Directory.GetLastWriteTimeUtc(m.Folder).Ticks; } catch { return 0; } long n; lock (weighed) if (weighed.TryGetValue(k, out n)) return n; try { n = new DirectoryInfo(m.Folder).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length); } catch { n = 0; } lock (weighed) weighed[k] = n; return n;
    }
    public static List<ShopMod> ReadShop() {
        var l = new List<ShopMod>(); foreach (var who in Accounts()) try {
            var off = OffList(File.ReadAllText(GameSet(who))); var pics = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase); try { foreach (var f in new DirectoryInfo(Path.Combine(who, "mod-pictures")).GetFiles("*-p1.jpg")) { var m = Regex.Match(f.Name, "^(.+)-[0-9a-f]{16}-p1\\.jpg$"); FileInfo o; if (m.Success && (!pics.TryGetValue(m.Groups[1].Value, out o) || o.LastWriteTimeUtc < f.LastWriteTimeUtc)) pics[m.Groups[1].Value] = f; } } catch { }
            foreach (var d in new[] { "mods", "workshop-mods" }) { string[] dirs; try { dirs = Directory.GetDirectories(Path.Combine(who, d)); } catch { continue; }
                foreach (var dir in dirs) try {
                    var t = File.ReadAllText(Path.Combine(dir, "mod.toml")); var top = Top(t); string id = Value(top, "id"), n = Clean(Value(top, "name")), no = Path.GetFileName(dir); if (id == "" || Regex.IsMatch(id, @"['\p{C}]") || l.Any(x => x.Who == who && x.Id == id)) continue; var v = Regex.Match(top, @"(?m)^[ \t]*version[ \t]*=[ \t]*([0-9.]+)");
                    var s = new ShopMod { Who = who, Id = id, Name = n == "" ? id : n, Author = Clean(Value(top, "author")), Version = v.Success ? v.Groups[1].Value : "", Folder = dir, Own = !ItemNumber.IsMatch(no), On = !off.Contains(id) }; if (!s.Own) s.Number = no;
                    foreach (var part in ItemHead.Split(t).Skip(1)) { var it = Value(Top(part), "id"); if (it == "") continue; s.Vehicles++; FileInfo p; if (s.Picture == null && pics.TryGetValue(it, out p)) s.Picture = p.FullName; } l.Add(s);
                } catch { } }
        } catch { }
        return l.OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    public static void SetShop(List<ShopMod> mods, bool on, bool remember) {
        Safely(); var ours = Ours(); foreach (var g in mods.GroupBy(m => m.Who)) { string a = Path.GetFileName(g.Key); var ids = new HashSet<string>(g.Select(m => m.Id)); var off = OffList(File.ReadAllText(GameSet(g.Key))); var now = on ? off.Where(i => !ids.Contains(i)).ToList() : off.Concat(ids.Where(i => !off.Contains(i))).ToList();
            bool whole = remember && !on && ShopIds(g.Key).All(now.Contains); var note = whole ? ids.Where(i => !off.Contains(i)).ToList() : on && ShopOff ? ids.ToList() : new List<string>();      // only "all off" is remembered as such; one that is on again is noted, so that More leaves it on
            if (note.Count > 0) { foreach (var i in note) { ours.RemoveAll(o => o[0] == a && o[1] == i); ours.Add(new[] { a, i }); } Directory.CreateDirectory(Home); File.WriteAllLines(OffFile, ours.Select(o => o[0] + "\t" + o[1]).ToArray(), Utf8); } PutOff(g.Key, now); }
        foreach (var m in mods) m.On = on; CountShop(); if (ShopOn == ShopAll) try { File.Delete(OffFile); } catch { }
    }
    // the player's own vehicle mods, read from the game's mods folders: a machine with a seat, or a trailer with a tow eye;
    // what has neither is a bucket or another attachment, which nobody can order on its own
    static List<Vehicle> modded = new List<Vehicle>();
    static readonly Regex Offered = new Regex(@"(?m)^[ \t]*\[\[?[ \t]*(seat|tow_eye)[ \t]*\]"), ItemHead = new Regex(@"(?m)^[ \t]*\[\[[ \t]*item[ \t]*\]\][^\n]*$"), Table = new Regex(@"(?m)^[ \t]*\[");
    static string Value(string t, string key) { var m = Regex.Match(t, "(?m)^[ \\t]*" + key + "[ \\t]*=[ \\t]*(?:\"((?:[^\"\\\\\\n]|\\\\.)*)\"|'([^'\\n]*)')"); return m.Success ? m.Groups[1].Success ? m.Groups[1].Value.Replace("\\\"", "\"").Replace("\\\\", "\\") : m.Groups[2].Value : ""; }
    static string Top(string t) { var m = Table.Match(t); return m.Success ? t.Substring(0, m.Index) : t; }
    public static void ScanMods() {
        var l = new List<Vehicle>(); var mods = new HashSet<string>(); var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase); string[] people = new string[0];
        try { people = Directory.GetDirectories(SavesRoot); } catch { }
        foreach (var who in people) {
            var asleep = new List<string>(); try { asleep = OffList(File.ReadAllText(GameSet(who))); } catch { }      // switched off: the game does not have these vehicles
            var pics = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);      // the game's own photos: "<vehicle>-<16 hex>-p1.jpg"
            try { foreach (var f in new DirectoryInfo(Path.Combine(who, "mod-pictures")).GetFiles("*-p1.jpg")) { var m = Regex.Match(f.Name, "^(.+)-[0-9a-f]{16}-p1\\.jpg$"); FileInfo o; if (m.Success && (!pics.TryGetValue(m.Groups[1].Value, out o) || o.LastWriteTimeUtc < f.LastWriteTimeUtc)) pics[m.Groups[1].Value] = f; } } catch { }
            foreach (var d in new[] { "mods", "workshop-mods" }) {     // a copy in "mods" is read in place of the Workshop's
                string[] all; try { all = Directory.GetDirectories(Path.Combine(who, d)); } catch { continue; }
                foreach (var dir in all) try {
                    var t = File.ReadAllText(Path.Combine(dir, "mod.toml")); var top = Top(t); if (asleep.Contains(Value(top, "id")) || !mods.Add(who + "|" + Value(top, "id"))) continue;
                    var parts = ItemHead.Split(t);
                    for (int i = 1; i < parts.Length; i++) try {
                        var item = Top(parts[i]); string id = Value(item, "id"), file = Value(item, "file"); if (!Regex.IsMatch(id, "^[A-Za-z0-9_.-]{1,120}$") || file == "" || file.IndexOf("..") >= 0) continue;
                        var f = new FileInfo(Path.Combine(dir, file)); if (!f.Exists || f.Length > 8 << 20) continue; var x = File.ReadAllText(f.FullName);
                        if (!Offered.IsMatch(x) || !ids.Add(id)) continue; var n = Clean(Value(Top(x), "name")); FileInfo p;
                        l.Add(new Vehicle { Id = id, Name = n == "" ? id : n, From = Clean(Value(top, "name")), Modded = true, Picture = pics.TryGetValue(id, out p) ? p.FullName : null });
                    } catch { }
                } catch { }
            }
        }
        modded = l.OrderBy(v => v.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    static List<Vehicle> AddMods(List<Vehicle> l) {
        var by = new Dictionary<string, Vehicle>(StringComparer.OrdinalIgnoreCase); foreach (var v in l) by[v.Id] = v; var stock = new HashSet<string>(Stock.Select(s => s.Split('|')[0])); foreach (var v in l) v.Modded = !stock.Contains(v.Id);
        foreach (var m in modded) { Vehicle v; if (by.TryGetValue(m.Id, out v)) { v.From = m.From; v.Picture = m.Picture; } else l.Add(new Vehicle { Id = m.Id, Name = m.Name, From = m.From, Picture = m.Picture, Modded = true }); }
        return l;
    }
    static string ListDir { get { return Path.Combine(Mods, "whitelist"); } }
    public static string LogFile { get { return Path.Combine(ListDir, "blocked attempts log.txt"); } }
    static string WhiteFile { get { return Path.Combine(ListDir, "whitelist.txt"); } }
    static string FirstFile { get { return Path.Combine(ListDir, "block at first.txt"); } }
    public static bool Hosted { get { return File.Exists(WhiteFile); } }
    // Only a missing file means the host has not made a list yet.
    internal static T ReadOptional<T>(string file, Func<string,T> read) where T : class {
        var timer = Stopwatch.StartNew();
        for (;;) {
            try { return read(file); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            catch (IOException e) {
                int code = e.HResult & 65535;
                if ((code != 32 && code != 33) || timer.ElapsedMilliseconds >= 1000) throw;
                Thread.Sleep(50);
            }
        }
    }
    static T ReadListFile<T>(string file, Func<string,T> read) where T : class {
        try { return ReadOptional<T>(file, read); }
        catch (Exception) { throw new Oops(Lang.Fill("I couldn't read {0}. Close anything using it and try again.", Path.GetFileName(file))); }
    }
    static string[] Lines(string file) { return ReadListFile<string[]>(file, File.ReadAllLines); }
    static IEnumerable<string[]> Ids(string[] all) {
        if (all == null) yield break;
        foreach (var raw in all) {
            var s = raw.Trim().TrimStart('\uFEFF'); bool off = s.StartsWith("#"); if (off) s = s.TrimStart('#').Trim();
            int i = s.IndexOf('#'); var id = (i < 0 ? s : s.Substring(0, i)).Trim(); var name = i < 0 ? "" : Clean(s.Substring(i + 1));
            if (id == "" || off && !Regex.IsMatch(id, "^[A-Za-z0-9_.-]+$") || off && i < 0 && id.StartsWith("-")) continue;
            yield return new[] { off ? "#" + id : id, name };
        }
    }
    public static List<Vehicle> Whitelist() {
        var l = new List<Vehicle>();
        foreach (var x in Ids(Lines(Path.Combine(ListDir, "all vehicles.txt")))) if (!x[0].StartsWith("#")) l.Add(new Vehicle { Id = x[0], Name = x[1] == "" ? x[0] : x[1] });
        l = AddMods(l.Count == 0 ? StockList() : l);
        var saved = Lines(WhiteFile);
        if (saved == null) { var no = new HashSet<string>(Ids(Lines(FirstFile)).Select(x => x[0]), StringComparer.OrdinalIgnoreCase); foreach (var v in l) v.Allowed = !no.Contains(v.Id); return l; }
        var yes = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var seen = new HashSet<string>(l.SelectMany(v => new[] { v.Id, v.Name }), StringComparer.OrdinalIgnoreCase);
        foreach (var x in Ids(saved)) { var id = x[0].TrimStart('#'); if (!x[0].StartsWith("#")) yes.Add(id); if (seen.Add(id)) l.Add(new Vehicle { Id = id, Name = x[1] == "" ? id : x[1] }); }
        foreach (var v in l) v.Allowed = yes.Contains(v.Id) || yes.Contains(v.Name);
        return l;
    }
    public static void SaveWhitelist(List<Vehicle> l) {
        Directory.CreateDirectory(ListDir);
        // before the first game the mod does not know the modded vehicles, so it is only told what to block when it makes the list
        if (Lines(WhiteFile) == null) { Lines(FirstFile); File.WriteAllLines(FirstFile, l.Where(v => !v.Allowed).Select(v => v.Id).ToArray(), Utf8); return; }
        var t = new StringBuilder("# VEHICLE WHITELIST for Dirt Town\r\n# Only the vehicles on this list can be spawned in a game you host.\r\n#\r\n# TO BLOCK A VEHICLE: put a # in front of its line, then save.\r\n# TO ALLOW IT AGAIN: take that # away, then save.\r\n#\r\n# It counts a second or two after you save, even while you are hosting.\r\n# A vehicle that is not in here at all is blocked too.\r\n\r\n");
        foreach (var v in l) t.Append(v.Allowed ? "" : "#").Append(v.Id.PadRight(28)).Append(" # ").Append(v.Name).Append("\r\n");
        var f = WhiteFile + ".new"; File.WriteAllText(f, t.ToString(), Utf8); File.Copy(f, WhiteFile, true); File.Delete(f);
    }

    // ---- who was blocked
    public class Try { public string Who, What, When; public bool Got; public string How = "Blocked"; }
    static string Shared(string p) { using (var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(f, Encoding.UTF8)) return r.ReadToEnd(); }
    static string Who(string s) { s = Clean(s); return s == "" ? "(no name)" : s; }
    public static List<Try> AllTime() {
        var l = new List<Try>();
        foreach (var f in new[] { Path.Combine(ListDir, "blocked attempts log (older).txt"), LogFile }) try { foreach (var s in Shared(f).Split('\n')) { var p = s.TrimEnd('\r').Split('\t'); if (p.Length == 4) l.Add(new Try { When = p[0], Who = Who(p[1]), What = Clean(p[3]) }); } } catch { }
        return l;
    }
    static readonly Regex Bike = new Regex(@"^(?:no_dirt_bikes|zz_q_vehicle): (.*) \(player -?\d+\) tried to spawn a dirt bike: refused$"), Listed = new Regex(@"^vehicle_whitelist: (.*) \(player -?\d+\) tried to spawn \[(.*)\]: refused$");
    static readonly Regex Shut = new Regex(@"^host_tools: (.*) \(player -?\d+\) (?:tried to spawn \[(.*)\] in the lockdown: refused|wanted \[(.*)\]: refused, the host .*)$");
    static readonly Regex Most = new Regex(@"^host_tools: (.*) \(player -?\d+\) wanted \[(.*)\]: at the limit$");
    static readonly Regex Gone = new Regex(@"^(?:force_despawn: removed|host_tools: sent back) (.*) of (.*)$");
    static readonly Regex Brought = new Regex(@"^zz_q_vehicle: Q: (.*) \(player -?\d+\) got (.*)$");
    static readonly List<string> seenAt = new List<string>(); static bool seenAny;       // when this window saw each line, for want of a time in the log
    static readonly Regex Helped = new Regex(@"^host_tools: (?:(stood up|put by the station:) (.*) of (.*)|left \[(.*)\] of (.*): (.*))$");
    public static List<string[]> Helps() {                // vehicles that were helped or not: what, whose, why not
        var l = new List<string[]>(); try { foreach (var s in Shared(LoaderLog).Split('\n')) { var m = Helped.Match(s.TrimEnd('\r')); if (m.Success) l.Add(m.Groups[1].Success ? new[] { Clean(m.Groups[2].Value), Clean(m.Groups[3].Value), "", m.Groups[1].Value } : new[] { Clean(m.Groups[4].Value), Clean(m.Groups[5].Value), Clean(m.Groups[6].Value), "" }); } } catch { } return l;
    }
    public static List<Try> ThisGame() {                  // the loader's log is begun afresh by each start of the game
        var l = new List<Try>();
        try {
            foreach (var s in Shared(LoaderLog).Split('\n')) {
                var t = s.TrimEnd('\r'); var m = Bike.Match(t); if (m.Success) { l.Add(new Try { Who = Who(m.Groups[1].Value), What = "Dirt bike" }); continue; }
                m = Most.Match(t); if (m.Success) { l.Add(new Try { Who = Who(m.Groups[1].Value), What = Clean(m.Groups[2].Value), Got = true, How = "At the limit" }); continue; }
                m = Shut.Match(t); if (m.Success) { l.Add(new Try { Who = Who(m.Groups[1].Value), What = Clean(m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value) }); continue; }
                m = Listed.Match(t); if (m.Success) { l.Add(new Try { Who = Who(m.Groups[1].Value), What = Clean(m.Groups[2].Value) }); continue; }
                m = Brought.Match(t); if (m.Success) l.Add(new Try { Who = Who(m.Groups[1].Value), What = Clean(m.Groups[2].Value), Got = true, How = "Got with Q" }); m = Gone.Match(t); if (m.Success) l.Add(new Try { Who = Who(m.Groups[2].Value), What = Clean(m.Groups[1].Value), Got = true, How = "Despawned" });
            }
        } catch { }
        if (l.Count < seenAt.Count) seenAt.Clear();
        while (seenAt.Count < l.Count) seenAt.Add(seenAny && Running ? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") : ""); seenAny = true;
        for (int i = 0; i < l.Count; i++) l[i].When = seenAt[i];
        var no = l.Where(x => !x.Got).ToList(); if (no.Count == 0) return l; var kept = AllTime();     // better: the kept log, whose last lines are the same tries
        for (int i = 1; i <= no.Count && i <= kept.Count; i++) { var a = no[no.Count - i]; var b = kept[kept.Count - i]; if (a.Who != b.Who || a.What != b.What) break; a.When = b.When; }
        return l;
    }
    // ---- the game that is being hosted: Host Tools writes it to live.txt every two seconds
    public class Player { public int Place; public string Steam, Name; public int Here, X, Z; }
    public class Machine { public int Number, Owner, Driver, Out, Idle, X, Z, Up = 100; public string Id, Name, State, Stays, Serial; public bool Modded; }
    public class LiveGame { public bool Paused; public string Can = "";      // Can: what this Host Tools knows besides
        public string State = "", Run = ""; public int Seconds; public List<Player> Players = new List<Player>(); public List<Machine> Machines = new List<Machine>(); }
    static string LiveFile { get { return Path.Combine(ModDir("host_tools"), "live.txt"); } }
    public static LiveGame Live() {                       // null = no game, no mod, or half a file
        try {
            var f = new FileInfo(LiveFile); if (!Running || !f.Exists) return null;
            var all = Shared(LiveFile).Split('\n').Select(s => s.TrimEnd('\r').Split('\t')).ToList(); if (all.Count < 2 || all[0].Length < 6 || all[0][0] != "live" || all[0][1] != "2" || !all.Any(a => a[0] == "end")) return null;
            var g = new LiveGame { State = all[0][2], Seconds = Num(all[0][4]), Run = all[0][5] }; if (g.State != "guest" && DateTime.UtcNow - f.LastWriteTimeUtc > TimeSpan.FromSeconds(8)) g.Paused = true;      // the game stands still, as it does when you play alone and click out of it: what was there is still there
            if (f.LastWriteTime < Started()) return null;     // from the last time the game ran
            foreach (var a in all) {
                if (a[0] == "can" && a.Length > 1) g.Can = " " + string.Join(" ", a.Skip(1).ToArray()) + " ";
                if (a[0] == "player" && a.Length >= 7) g.Players.Add(new Player { Place = Num(a[1]), Steam = Regex.IsMatch(a[2], "^[0-9]{17}$") ? a[2] : "", Name = Who(a[3]), Here = Num(a[4]), X = Num(a[5]), Z = Num(a[6]) });
                if (a[0] == "vehicle" && a.Length >= 15) g.Machines.Add(new Machine { Number = Num(a[1]), Id = a[2], Name = Clean(a[3]), Owner = Num(a[4]), Driver = Num(a[5]), State = a[6], Out = Num(a[7]), Idle = Num(a[8]), X = Num(a[9]), Z = Num(a[10]), Modded = a[11] == "mod", Stays = Clean(a[12]), Serial = a[13], Up = a.Length > 15 && a[15] != "" ? Num(a[15]) : 100 });
            }
            var numbers = new HashSet<int>();
            var serials = new HashSet<string>();
            if (g.Machines.Any(m => !numbers.Add(m.Number) || !serials.Add(m.Serial))) return null;
            if (g.State == "alone" && g.Machines.Count == 1 && g.Machines[0].Owner < 0 && g.Machines[0].X == 60 && g.Machines[0].Z == 70) return null;      // the show vehicle behind the main menu
            if (g.State == "hosting" && g.Players.All(x => x.Place != 0)) g.Players.Insert(0, new Player { Name = "You", Steam = "", Here = g.Seconds });
            return g;
        } catch { return null; }
    }
    static int Num(string s) { int n; return int.TryParse(s, out n) ? n : 0; }
    // the vehicles that guests may not send back, by the numbers that Host Tools gave them; they count until the game is closed
    static string KeptFile { get { return Path.Combine(ModDir("host_tools"), "protected.txt"); } }
    public static HashSet<string> Kept(LiveGame g) {
        var s = new HashSet<string>(); try { var l = File.ReadAllLines(KeptFile); if (l.Length > 0 && g != null && l[0] == "run\t" + g.Run) foreach (var x in l.Skip(1)) if (x != "") s.Add(x); } catch { } return s;
    }
    public static void Keep(LiveGame g, string serial, bool on) { Keep(g, new[] { serial }, on); }
    public static void Keep(LiveGame g, IEnumerable<string> serials, bool on) {
        var s = Kept(g); if (on) s.UnionWith(serials); else s.ExceptWith(serials); s.IntersectWith(g.Machines.Select(m => m.Serial)); SwapIn(KeptFile, "run\t" + g.Run + "\r\n" + string.Concat(s.Select(x => x + "\r\n").ToArray()));
    }
    // the most of each kind: "excavator <tab> 2"; one that is not in there has no limit
    static string LimitFile { get { return Path.Combine(ListDir, "limits.txt"); } }
    public static Dictionary<string, int> Limits() {
        var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); int n; foreach (var l in Lines(LimitFile) ?? new string[0]) { var p = l.Split('\t'); if (p.Length == 2 && !l.StartsWith("#") && int.TryParse(p[1], out n) && n >= 0) d[p[0]] = n; } return d;
    }
    // "=Excavators <tab> 3" is the most of a whole type; which vehicles are one is written behind it, as Host Tools knows only their ids
    public static string TypeOf(Vehicle v) { return ProjectGravel.VehicleCategories.Guess(v.Id, v.Name, !Stock.Any(s => s.StartsWith(v.Id + "|", StringComparison.OrdinalIgnoreCase)), false); }
    public static void SaveLimits(Dictionary<string, int> d) {
        var t = new StringBuilder("# The most of each vehicle that may be out in a game you host. The mod manager writes this.\r\n"); foreach (var p in d.OrderBy(p => p.Key)) t.Append(p.Key + "\t" + p.Value + "\r\n");
        if (d.Keys.Any(k => k.StartsWith("="))) foreach (var v in Whitelist()) { var k = TypeOf(v); if (d.ContainsKey("=" + k)) t.Append(v.Id + "\t@" + k + "\r\n"); }
        if (ReadListFile<string>(LimitFile, File.ReadAllText) == t.ToString()) return; Directory.CreateDirectory(ListDir); SwapIn(LimitFile, t.ToString());
    }
    // keep.txt: the kinds of vehicle that guests cannot send back. "=Excavators" for a whole type, and behind it the ids, as Host Tools knows only those
    static string KeepFile { get { return Path.Combine(ListDir, "keep.txt"); } }
    public static HashSet<string> KeptKinds() {
        var s = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var l in Lines(KeepFile) ?? new string[0])
            if (l != "" && l != "end" && !l.StartsWith("#") && !l.Contains("\t")) s.Add(l);
        return s;
    }
    public static void SaveKeptKinds(HashSet<string> d) {
        var t = new StringBuilder("# The vehicles that guests cannot send back in a game you host. The mod manager writes this.\r\n"); foreach (var k in d.OrderBy(k => k, StringComparer.OrdinalIgnoreCase)) t.Append(k + "\r\n");
        if (d.Any(k => k.StartsWith("="))) foreach (var v in Whitelist()) { var k = TypeOf(v); if (d.Contains("=" + k) && !d.Contains(v.Id)) t.Append(v.Id + "\t@" + k + "\r\n"); } t.Append("end\r\n");
        if (ReadListFile<string>(KeepFile, File.ReadAllText) == t.ToString()) return; Directory.CreateDirectory(ListDir); SwapIn(KeepFile, t.ToString());
    }
    public static void FreshTypes() { try { var k = KeptKinds(); if (k.Any(x => x.StartsWith("="))) SaveKeptKinds(k); } catch { } try { var d = Limits(); if (d.Keys.Any(k => k.StartsWith("="))) SaveLimits(d); } catch { } }      // a new mod may bring another excavator
    public static void PutPlayers(string t) { var f = Path.Combine(ListDir, "players.txt"); try { if (File.ReadAllText(f) == t) return; } catch { } Directory.CreateDirectory(ListDir); SwapIn(f, t); }
    static void SwapIn(string path, string t) { var f = path + ".new"; File.WriteAllText(f, t, Utf8); File.Copy(f, path, true); File.Delete(f); }
    public static bool Locked { get { return Installed("host_tools") != "" && On(GetIni("host_tools", "lockdown") ?? "false"); } set { PutIni("host_tools", "lockdown", value ? "true" : "false"); } }

    // ---- what the game did with the mods, by the loader's own log
    public static string LoaderLogFile { get { return LoaderLog; } }
    public static string ReadShared(string p) { return Shared(p); }
    public static string SavesFolder { get { return SavesRoot; } }
    static string LoaderLog { get { return Path.Combine(Mods, "modloader.log"); } }
    static DateTime Started() { try { foreach (var p in Process.GetProcessesByName("dirttown")) using (p) return p.StartTime; } catch { } return DateTime.MinValue; }
    public class Report { public bool Running, LoaderRan, Starting; readonly Dictionary<string, string> made = new Dictionary<string, string>(); public string Log = "";
        public void Fill() { foreach (Match m in Regex.Matches(Log, @"(?m)^mod (.+) (\d+(?:\.\d+)+): ")) made[m.Groups[1].Value] = m.Groups[2].Value; }
        public bool Loaded(Mod m) { string v; return LoaderRan && made.TryGetValue(m.Name, out v) && v == Installed(m.Id); }
        public bool Refused(Mod m) { return Loaded(m) && Regex.IsMatch(Log, "(?m)^" + Regex.Escape(m.Id) + ": OFF"); } }
    public static Report Now() {
        var r = new Report { Running = Running };
        try { var f = new FileInfo(LoaderLog); if (f.Exists) { r.LoaderRan = !r.Running || f.LastWriteTime >= Started(); r.Log = Shared(LoaderLog); r.Fill(); } } catch { }
        r.Starting = r.Running && !r.LoaderRan && DateTime.Now - Started() < TimeSpan.FromSeconds(40);
        return r;
    }
    public static void Open(string what) { try { Process.Start(new ProcessStartInfo(what) { UseShellExecute = true }); } catch { throw new Oops(Lang.Fill("Windows could not open {0}.", Environment.NewLine + what)); } }
}
