// Project Gravel Mod Manager, the problem report: one text file with what helps to find a fault. Names, accounts, addresses and folders are
// taken out first. The person reads it here and sends it on: this app never sends it anywhere.
// Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

static class Problem {
    static string Faults { get { return Files.In("errors.txt"); } }
    // what went wrong inside the app itself; the newest hundred are kept
    public static void Note(Exception e) {
        if (e == null || e is Oops) return;
        try {
            var l = File.Exists(Faults) ? File.ReadAllLines(Faults).ToList() : new List<string>();
            var at = (e.StackTrace ?? "").Split('\n').Select(s => s.Trim()).Where(s => s != "").Take(4).Select(s => Regex.Replace(s, @" in .*$", ""));
            l.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "  " + Core.Version + "  " + e.GetType().Name + ": " + Regex.Replace(e.Message, @"\s+", " ") + "  " + string.Join(" < ", at.ToArray()));
            Directory.CreateDirectory(Core.Home); File.WriteAllLines(Faults, l.Skip(Math.Max(0, l.Count - 100)).ToArray());
        } catch { }
    }
    // ---- taking out what is nobody's business
    static readonly Regex Named = new Regex(@"^(\w+: (?:Q: )?)(.+?) \(player (\d+)\)"), Owner = new Regex(@"^((?:host_tools|force_despawn): (?:sent back|kept|removed|left|stood up|put by the station:) .+) of (.+?)(: [^:]*)?$");
    public static string CleanLine(string s, ICollection<string> names) {
        s = Regex.Replace(s, @"\p{C}", " ").TrimEnd();
        s = Regex.Replace(s, @"^(\w+: said to (?:everybody|one player):).*$", "$1 (text left out)");
        s = Named.Replace(s, m => m.Groups[1].Value + "player " + m.Groups[3].Value);
        s = Owner.Replace(s, m => m.Groups[1].Value + " of " + (m.Groups[2].Value == "nobody" ? "nobody" : "somebody") + m.Groups[3].Value);
        s = Regex.Replace(s, @"https?://\S+", "(link)", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"[^\s@""']+@[^\s@""']+\.\w+", "(email)");
        s = Regex.Replace(s, @"(?<!\d)\d{15,20}(?!\d)", "(account)");
        s = Regex.Replace(s, @"\bSTEAM_\d:\d:\d+|\[U:\d:\d+\]", "(account)", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"(?<![\d.])(?:\d{1,3}\.){3}\d{1,3}(?![\d.])(?::\d+)?", "(address)");
        s = Regex.Replace(s, @"(?<![\w:])(?:[0-9a-f]{1,4}:){4,7}[0-9a-f]{1,4}(?![\w:])", "(address)", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"(?i)([a-z]:)?[\\/](users|home)[\\/][^\\/\r\n""']+", "(my folder)");
        s = Regex.Replace(s, @"\\\\[^\\\s]+\\", @"\\(computer)\");
        foreach (var n in names) s = Regex.Replace(s, @"(?<!\w)" + Regex.Escape(n) + @"(?!\w)", "(name)", RegexOptions.IgnoreCase);
        return s.Length > 400 ? s.Substring(0, 400) + "..." : s;
    }
    static List<string> Names() {
        var l = new HashSet<string>(StringComparer.OrdinalIgnoreCase); Action<string> add = n => { n = (n ?? "").Trim(); if (n.Length >= 2) l.Add(n); };
        try { add(Environment.UserName); add(Environment.MachineName); } catch { }
        try { var g = Core.Live(); if (g != null) foreach (var p in g.Players) add(p.Name); } catch { }
        var files = new List<string> { Files.In("players.json"), Files.In("sessions.json"), Files.In("fleet.json") }; try { files.AddRange(Directory.GetFiles(Files.In("history"))); } catch { }
        foreach (var f in files) try { if (File.Exists(f)) foreach (Match m in Regex.Matches(File.ReadAllText(f), "\"(?:[A-Za-z]*Name|Player|Who|Host|By)\"\\s*:\\s*(\"(?:[^\"\\\\]|\\\\.)*\")", RegexOptions.IgnoreCase)) add(Files.Json().Deserialize<string>(m.Groups[1].Value)); } catch { }
        try { foreach (Match m in Regex.Matches(File.Exists(Core.LoaderLogFile) ? Core.ReadShared(Core.LoaderLogFile) : "", @"(?m)^\w+: (?:Q: )?(.+?) \(player \d+\)")) add(m.Groups[1].Value); } catch { }
        var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "nobody", "host", "player", "guest", "error", "mod", "mods", "game", "windows", "loader", "dirt town", "flower hill" }; foreach (var s in Core.Stock) { keep.Add(s.Split('|')[0]); keep.Add(s.Split('|')[1]); } foreach (var m in Core.Book.Mods) { keep.Add(m.Id); keep.Add(m.Name); }
        return l.Where(n => !keep.Contains(n) && !Regex.IsMatch(n, @"^\d{1,4}$")).OrderByDescending(n => n.Length).ToList();
    }
    static readonly Regex Bad = new Regex(@"\b(error|fail(ed|ure)?|crash(ed)?|exception|could not|cannot|missing|invalid|not found|refused|abort(ed)?|fatal|panic|assert)\b", RegexOptions.IgnoreCase), Talk = new Regex(@"\b(chat|said|says|message from)\b", RegexOptions.IgnoreCase);
    // ---- what looks wrong at once, in plain words
    public static List<string> Findings(Core.Report now) {
        var l = new List<string>(); if (Core.Game == "") { l.Add("Dirt Town was not found."); return l; }
        string v = Core.LoaderVersion(), rival = Core.Rival(); if (v == "") l.Add("The mod loader is not installed (no version.dll), so no mod can start."); else if (rival != "") l.Add("The mod loader is " + rival + ", not the Dirt Town Community Loader."); else if (v != "?" && Core.Compare(v, Core.Book.LoaderVersion) < 0) l.Add("The mod loader is old: " + v + ", the newest is " + Core.Book.LoaderVersion + ".");
        if (Core.Build() == "") l.Add("This version of Dirt Town is not known. A game update can switch mods off.");
        if (now.Running && !now.LoaderRan && !now.Starting) l.Add("Dirt Town is running, but the mods did not start with it.");
        if (Core.AppOld) l.Add("The app is not the newest version.");
        foreach (var m in Core.Book.Mods.Where(m => Core.Installed(m.Id) != "")) { if (Core.Outdated(m)) l.Add(m.Name + " " + Core.Installed(m.Id) + " is old, the newest is " + m.Version + "."); if (now.Running && now.LoaderRan && !now.Loaded(m)) l.Add(m.Name + ": the version on the PC is not the one that is running. Restart Dirt Town."); if (now.Refused(m)) l.Add(m.Name + " switched itself off. The reason is in the log."); }
        foreach (var k in Core.Clashes()) l.Add("One key for two mods: " + k + ".");
        try { if (!Core.CanWrite()) l.Add("The app may not write in the Dirt Town folder."); } catch { }
        if (Dash.Wanted && Dash.Trouble != "") l.Add("Live Dash: " + Dash.Trouble); return l;
    }
    static readonly string[] Tell = { "key q", "key whitelist", "key show", "key reload", "key despawn", "key lockdown", "key stamp", "key paint", "check on startup", "host can spawn anything", "simple", "beta", "language", "dash on", "dash port", "cleanup on", "cleanup minutes" };
    public static string Make() {
        var b = new StringBuilder(); var names = Names(); Action<string> line = s => b.Append(s).Append("\r\n"); Action<string, Action> part = (t, a) => { line(""); line("== " + t + " =="); try { a(); } catch (Exception e) { line("(could not be read: " + e.GetType().Name + ")"); } };
        var now = new Core.Report(); try { now = Core.Now(); } catch { }
        line("PROJECT GRAVEL PROBLEM REPORT"); line(DateTime.Now.ToString("d MMMM yyyy HH:mm", CultureInfo.InvariantCulture)); line("Names of players, Steam accounts, internet addresses and folders with your name are taken out.");
        part("What looks wrong", () => { var l = Findings(now); if (l.Count == 0) line("Nothing that the app can see by itself."); foreach (var s in l) line("- " + CleanLine(s, names)); });
        part("Versions", () => {
            line("App " + Core.Version + (Core.Beta ? " (test versions)" : "") + ", list " + Core.Book.Number); line("Windows " + Environment.OSVersion.Version + (Environment.Is64BitOperatingSystem ? ", 64 bit" : ", 32 bit") + ", language " + CultureInfo.CurrentUICulture.Name);
            line("Dirt Town: " + (Core.Game == "" ? "not found" : (Core.Build() == "" ? "build not known" : "build " + Core.Build()) + (now.Running ? ", running" : ", closed"))); line("Loader: " + (Core.LoaderVersion() == "" ? "none" : Core.LoaderVersion()) + (Core.Rival() == "" ? "" : ", " + Core.Rival())); if (now.Running) line("Mods started with the game: " + (now.LoaderRan ? "yes" : "no"));
        });
        part("Mods in the mods folder", () => {
            var d = Path.Combine(Core.Game, "mods"); if (Core.Game == "" || !Directory.Exists(d)) { line("none"); return; }
            foreach (var x in Directory.GetDirectories(d).Select(Path.GetFileName).OrderBy(x => x).Take(80)) { var m = Core.Find(x); string v = Core.Installed(x); line(CleanLine(x + (v == "" ? "" : " " + v) + (m == null ? "" : now.Refused(m) ? ", switched itself off" : now.Loaded(m) ? ", loaded" : ", not loaded"), names)); }
            line("Workshop mods: " + Core.ShopOn + " of " + Core.ShopAll + " on");
        });
        part("The game you host", () => { var g = Core.Live(); if (g == null) { line("No game is being hosted."); return; } line((g.State == "hosting" ? "hosting" : g.State == "guest" ? "a guest in somebody's game" : "no site") + ", " + g.Seconds / 60 + " min, " + g.Players.Count + " players, " + g.Machines.Count + " vehicles"); line("Site name known: " + (Core.SiteName() == "" || Core.SiteName() == "Unknown site" ? "no" : "yes") + ", zones on this site: " + Places.All.Count(p => p.On && p.Site == Core.SiteName())); });
        part("Live Dash", () => { line((Dash.Wanted ? "on" : "off") + ", " + (Dash.Serving ? "running" : "not running") + ", " + Dash.Watching + " browser windows"); var s = Dash.Now; line("State: " + s.State + (s.Reason == "" ? "" : ", " + s.Reason)); if (s.Driving) { line(CleanLine("Vehicle: " + s.Id + ", layout " + s.Type, names)); line("Readings: " + string.Join(", ", s.Values.Select(v => v.Key + " " + v.Value.ToString("0.##", CultureInfo.InvariantCulture)).ToArray())); } });
        part("Settings", () => { foreach (var k in Tell) line(k + " = " + CleanLine(Core.Set[k], names)); });
        part("Faults in the app", () => { var l = File.Exists(Faults) ? File.ReadAllLines(Faults) : new string[0]; if (l.Length == 0) line("none"); foreach (var s in l.Skip(Math.Max(0, l.Length - 20))) line(CleanLine(s, names)); });
        part("Mod loader log (the last 250 lines of our mods, and faults of others)", () => {
            if (!File.Exists(Core.LoaderLogFile)) { line("There is none."); return; } var ours = Core.Book.Mods.Select(m => m.Id + ": ").ToArray();
            var l = Core.ReadShared(Core.LoaderLogFile).Split('\n').Select(s => s.TrimEnd('\r')).Where(s => s != "" && (ours.Any(o => s.StartsWith(o, StringComparison.Ordinal)) || Regex.IsMatch(s, @"^(mod |code mod |#|loader)", RegexOptions.IgnoreCase) || Bad.IsMatch(s) && !Talk.IsMatch(s))).ToList();
            foreach (var s in l.Skip(Math.Max(0, l.Count - 250))) line(CleanLine(s, names));
        });
        part("Game log (only faults and site loading, the last 60)", () => {
            var f = Path.Combine(Core.SavesFolder, "dirttown.log"); if (!File.Exists(f)) { line("There is none."); return; }
            var l = Core.ReadShared(f).Split('\n').Select(s => s.TrimEnd('\r')).Where(s => Regex.IsMatch(s, "^site '.*' loaded in") || Bad.IsMatch(s) && !Talk.IsMatch(s)).Select(s => Regex.Replace(s, "^site '.*' loaded in", "site loaded in")).ToList(); if (l.Count == 0) line("none");
            foreach (var s in l.Skip(Math.Max(0, l.Count - 60))) line(CleanLine(s, names));
        });
        line(""); line("End of the report."); return b.ToString();
    }
    public static string Save(string text) {
        string d = Files.In("reports"); Directory.CreateDirectory(d); string f = Path.Combine(d, "Project Gravel report " + DateTime.Now.ToString("yyyy-MM-dd HH-mm", CultureInfo.InvariantCulture) + ".txt"); File.WriteAllText(f, text, new UTF8Encoding(true));
        try { foreach (var o in Directory.GetFiles(d, "Project Gravel report *.txt").OrderByDescending(x => x).Skip(10)) File.Delete(o); } catch { } return f;
    }
}

partial class Window {
    string problem = ""; string[] reportLines = new string[0]; string reportFile = "";
    void OpenReport() { Safe(() => { bundle=null; problem = Problem.Make(); reportLines = problem.Replace("\r", "").Split('\n'); reportFile = ""; Go("report"); }); }
    string KeepReport() { if (reportFile == "" || !File.Exists(reportFile)) reportFile = Problem.Save(problem); return reportFile; }
    void ShowReport() { string f = KeepReport(); Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + f + "\"") { UseShellExecute = true }); }
    void ReportPage() {

        Title("PROBLEM REPORT", 1370); Hollow("report back", "BACK", 1390, 175, 163, 46, 16, () => { if (bundle!=null) EndSupport(); else Go("help"); });
        T(bundle!=null ? "These are all the lines in the ZIP. Only error types are included. Nothing is sent automatically." : "This is everything in the report. Read it first: if something should stay private, do not send it. Nothing is sent by itself.", text, 18, White, 267, 251);
        const float top = 290, view = 500, step = 21; Box(267, top - 14, 1286, view + 28, 16, Panel_, Edge); var old = g.Clip; g.SetClip(new RectangleF(270, top, 1256, view));
        for (int i = 0; i < reportLines.Length; i++) { float y = top + 11 + i * step - Off("report"); if (y < top - step || y > top + view + step) continue; string s = reportLines[i]; bool h = s.StartsWith("=="); if (s != "") { var f = For(s, h ? bold : text); using (var b = new SolidBrush(h ? Yellow : White)) g.DrawString(Cut(s, f, 15.5f, 1225), f.At(15.5f), b, 288, f.Top(15.5f, y), Tight); } }
        g.Clip = old; Bar("report", 1534, top, view, reportLines.Length * step, view);
        T("Send it with a few words on what you did and what happened. Drag the file into your message.", text, 17, Grey, 267, 836);
        if (bundle!=null) {
            Solid("support save","SAVE ZIP",267,864,320,50,17,() => Safe(bundle.Save));
            Hollow("support cancel","CANCEL",602,864,224,50,16,EndSupport);
            return;
        }
        Hollow("report zip","SAVE AS ONE FILE",1259,864,294,50,15,() => Safe(BeginSupport));
        Solid("report github", "SEND ON GITHUB", 267, 864, 250, 50, 17, () => Safe(() => { ShowReport(); Core.Open(Core.Feedback("bug")); }));
        Solid("report discord", "SEND ON DISCORD", 530, 864, 250, 50, 17, () => Safe(() => { ShowReport(); Core.Open(Core.Discord); }));
        Hollow("report file", "SHOW THE FILE", 793, 864, 220, 50, 16, () => Safe(ShowReport)); Hollow("report copy", "COPY THE TEXT", 1026, 864, 220, 50, 16, () => Safe(() => { Clipboard.SetText(problem); Say("Copied. Paste it into your message."); })); if (quiet) N(status, text, 16.5f, Yellow, 1262, 836, 290);
    }
}
