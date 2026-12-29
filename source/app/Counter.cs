// How many people use the app, and nothing about them. Once ever, and once a day, the app fetches an empty little file from the project's own
// GitHub page. GitHub counts how often each was fetched, and that number is all there is to see: no name, no account, no number for the PC,
// nothing about the game. It can be switched off in Settings, and it is off when the app does not look for updates. Made by razzerspark.
using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;

static class Counter {
    public const string Once = "app-first-opened.txt", Daily = "app-opened-today.txt"; static bool busy; static DateTime next = DateTime.MinValue;
    static string Page = "https://github.com/razzerspark/project-gravel-mods/releases/download/count/";
    static string Store { get { return Path.Combine(Core.Home, "counted.txt"); } }      // "once" when it was, and the last day
    public static bool On { get { return Core.On(Core.Set["count me"]) && Core.On(Core.Set["check on startup"]); } }
    // which of the two are still to be fetched
    public static string[] Due(string kept, DateTime day) {
        var l = (kept ?? "").Split('\n'); bool once = l[0].Trim() == "once", today = l.Length > 1 && l[1].Trim() == day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return once ? today ? new string[0] : new[] { Daily } : today ? new[] { Once } : new[] { Once, Daily };
    }
    public static string After(string kept, string file, DateTime day) {
        var l = (kept ?? "").Split('\n'); string once = l[0].Trim() == "once" || file == Once ? "once" : "", today = file == Daily ? day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : l.Length > 1 ? l[1].Trim() : ""; return once + "\n" + today + "\n";
    }
    public static void Look(DateTime now) {               // once a second; nearly always it has nothing to do
        if (busy || now < next || !On) return; next = now.AddMinutes(30); busy = true;
        System.Threading.ThreadPool.QueueUserWorkItem(o => { try { Run(now.Date, Fetch); } catch { } busy = false; });      // no internet, no page: it tries again later and says nothing
    }
    public static void Run(DateTime day, Action<string> fetch) {
        string kept = File.Exists(Store) ? File.ReadAllText(Store) : "";
        foreach (var file in Due(kept, day)) { fetch(file); kept = After(kept, file, day); Directory.CreateDirectory(Core.Home); File.WriteAllText(Store, kept, new UTF8Encoding(false)); }
    }
    static void Fetch(string file) {
        string at = Environment.GetEnvironmentVariable("PG_BASE"); var r = (HttpWebRequest)WebRequest.Create((at == null ? Page : at + "count/") + file); r.UserAgent = "ProjectGravelModManager"; r.Timeout = r.ReadWriteTimeout = 15000; r.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        using (var a = r.GetResponse()) using (var s = a.GetResponseStream()) { var b = new byte[256]; s.Read(b, 0, b.Length); }
    }
}
