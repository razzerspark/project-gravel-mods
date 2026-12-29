// Gets a release ready on this PC: "build.bat release" for everybody, "build.bat release beta" for test versions only. It publishes NOTHING. What
// it changes are the lists (mods.json), the downloads and two lines of README.md, and Git shows all of it before anybody pushes it.
// docs/RELEASE.md says what comes before and after.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

static class Release
{
    class Stop : Exception { public Stop(string why) : base(why) { } }
    static readonly UTF8Encoding Plain = new UTF8Encoding(false);
    static string repo;

    static string Sha(byte[] b) { using (var s = SHA256.Create()) return string.Concat(s.ComputeHash(b).Select(x => x.ToString("x2")).ToArray()); }
    static Dictionary<string, object> Read(string file) { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(File.ReadAllText(file)); }
    static string S(IDictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null ? v.ToString() : ""; }
    static IEnumerable<Dictionary<string, object>> All(object l) { return ((IEnumerable)l).Cast<Dictionary<string, object>>(); }
    static int Compare(string a, string b) { var x = a.Split('.').Select(int.Parse).ToList(); var y = b.Split('.').Select(int.Parse).ToList(); while (x.Count < 4) x.Add(0); while (y.Count < 4) y.Add(0); for (int i = 0; i < 4; i++) if (x[i] != y[i]) return x[i] < y[i] ? -1 : 1; return 0; }

    // the lists are read by people too, so: one thing to a line
    static void Write(StringBuilder t, object o, int deep)
    {
        string gap = new string(' ', 2 * deep + 2), end = new string(' ', 2 * deep); var d = o as IDictionary<string, object>; var l = o as IEnumerable;
        if (d != null) { if (d.Count == 0) { t.Append("{}"); return; } t.Append("{\n"); int i = 0; foreach (var p in d) { t.Append(gap); Text(t, p.Key); t.Append(": "); Write(t, p.Value, deep + 1); t.Append(++i < d.Count ? ",\n" : "\n"); } t.Append(end + "}"); }
        else if (o is string) Text(t, (string)o);
        else if (l != null) { var a = l.Cast<object>().ToList(); if (a.Count == 0) { t.Append("[]"); return; } t.Append("[\n"); for (int i = 0; i < a.Count; i++) { t.Append(gap); Write(t, a[i], deep + 1); t.Append(i + 1 < a.Count ? ",\n" : "\n"); } t.Append(end + "]"); }
        else t.Append(o == null ? "null" : o is bool ? (bool)o ? "true" : "false" : Convert.ToString(o, CultureInfo.InvariantCulture));
    }
    static void Text(StringBuilder t, string s) { t.Append('"'); foreach (char c in s) if (c == '"' || c == '\\') t.Append('\\').Append(c); else if (c < 32 || c > 126) t.Append("\\u" + ((int)c).ToString("x4")); else t.Append(c); t.Append('"'); }
    static void Save(string file, object list) { var t = new StringBuilder(); Write(t, list, 0); File.WriteAllText(file, t + "\n", Plain); }

    // versions that nobody may go back to, because they do not work
    static readonly string[] Withdrawn = { "3.5.13" };

    static string Side(string side) { return side == "beta" ? Path.Combine(repo, "beta") : repo; }
    static string Exe(string side) { return side == "beta" ? "Project Gravel BETA.exe" : "Project Gravel Mod Manager.exe"; }
    static string Version() { return Regex.Match(File.ReadAllText(Path.Combine(repo, "source", "app", "Core.cs")), "Version = \"([\\d.]+)\"").Groups[1].Value; }

    static byte[] Zip(string folder)
    {
        var m = new MemoryStream();
        using (var z = new ZipArchive(m, ZipArchiveMode.Create, true))
            foreach (var f in Directory.GetFiles(folder).OrderBy(f => f, StringComparer.Ordinal))
            {
                var e = z.CreateEntry(Path.GetFileName(f), CompressionLevel.Optimal); e.LastWriteTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
                using (var s = e.Open()) { var b = File.ReadAllBytes(f); s.Write(b, 0, b.Length); }
            }
        return m.ToArray();
    }

    // the new lists, still without the fingerprint of the app: that is known when it is built, and the app holds its own list
    static void Prepare(string work, string[] sides)
    {
        string version = Version(), source = Path.Combine(repo, "source"), said = Path.Combine(source, "NEWS.txt"), news = File.Exists(said) ? Regex.Replace(File.ReadAllText(said), @"\s+", " ").Trim() : "";
        if (news == "") throw new Stop("source/NEWS.txt is empty. Write what is new, for players, in one to three sentences.");
        if (news.Length > 400) throw new Stop("source/NEWS.txt has " + news.Length + " letters. The app shows 400 at most.");
        if (sides.Contains("public") && !File.ReadAllText(Path.Combine(repo, "README.md")).Contains("## New in " + version + "\n")) throw new Stop("README.md has no part \"## New in " + version + "\" yet.");
        var lists = new[] { "public", "beta" }.ToDictionary(s => s, s => Read(Path.Combine(Side(s), "mods.json")));
        int number = lists.Values.Max(l => Convert.ToInt32(l["number"])) + 1; var made = new Dictionary<string, byte[]>();
        foreach (var side in sides)
        {
            var list = lists[side]; var app = (Dictionary<string, object>)list["app"];
            if (Compare(version, S(app, "version")) <= 0) throw new Stop("Version " + version + " is not newer than " + S(app, "version") + ", which is out already (" + side + "). Raise it in source/app/Core.cs.");
            if (news == S(app, "news")) throw new Stop("source/NEWS.txt still holds the news of " + S(app, "version") + ".");
            // the one that is out now becomes the first to go back to
            var before = new Dictionary<string, object> { { "version", S(app, "version") }, { "day", S(app, "day") }, { "news", S(app, "news") }, { "file", S(app, "file") }, { "sha256", S(app, "sha256") } };
            before["mods"] = All(list["mods"]).Where(m => S(m, "version") != "0.0").ToDictionary(m => S(m, "id"), m => (object)new Dictionary<string, object> { { "version", S(m, "version") }, { "file", S(m, "file") }, { "sha256", S(m, "sha256") } });
            list["older"] = new object[] { before }.Concat(All(list["older"]).Where(o => S(o, "version") != version).Cast<object>()).Where(o => !Withdrawn.Contains(S((Dictionary<string, object>)o, "version"))).Take(30).ToList();
            list["number"] = number;
            list["app"] = new Dictionary<string, object> { { "version", version }, { "day", DateTime.Now.ToString("d MMMM yyyy", CultureInfo.InvariantCulture) }, { "news", news }, { "file", "files/app-" + version + ".exe" }, { "sha256", new string('0', 64) } };

            var known = All(list["mods"]).ToList(); Directory.CreateDirectory(Path.Combine(work, side, "files"));
            foreach (var toml in Directory.GetFiles(Path.Combine(source, "mods"), "*.mod.toml"))
            {
                string id = Path.GetFileName(toml).Replace(".mod.toml", ""), v = Regex.Match(File.ReadAllText(toml), "(?m)^version\\s*=\\s*\"([\\d.]+)\"").Groups[1].Value; var m = known.FirstOrDefault(x => S(x, "id") == id);
                if (m == null) throw new Stop(id + " is new. Add it to the \"mods\" of " + (side == "beta" ? "beta/" : "") + "mods.json by hand first, like the others, with version 0.0.");
                int c = Compare(v, S(m, "version")); if (c == 0) continue; if (c < 0) throw new Stop(id + ": its .mod.toml says " + v + ", but " + S(m, "version") + " is out already.");
                string file = "files/" + id + "-" + v + ".zip"; byte[] b;
                // a mod that is out on one side is the same file on the other: the same version never means two different things
                string there = new[] { "beta", "public" }.Select(s => Path.Combine(Side(s), file)).FirstOrDefault(File.Exists);
                if (there != null) b = File.ReadAllBytes(there);
                else if (!made.TryGetValue(file, out b))
                {
                    string built = Path.Combine(source, "out", "mods", id); if (!File.Exists(Path.Combine(built, id + ".dll"))) throw new Stop(id + " " + v + " is not built.");
                    if (File.ReadAllText(Path.Combine(built, "mod.toml")) != File.ReadAllText(toml)) throw new Stop(id + " was built from another .mod.toml."); made[file] = b = Zip(built);
                }
                File.WriteAllBytes(Path.Combine(work, side, file), b); m["version"] = v; m["file"] = file; m["sha256"] = Sha(b);
                Console.WriteLine("  " + side + ": " + id + " " + v + (there != null ? ", the file that is out already" : ""));
            }
            Save(Path.Combine(work, side + ".json"), list); Console.WriteLine("  " + side + ": app " + version + ", list " + number);
        }
    }

    // both apps are built: everything goes to its place at once
    static void Finish(string work, string[] sides)
    {
        string version = Version();
        foreach (var side in sides) if (!File.Exists(Path.Combine(work, side + ".exe"))) throw new Stop("The app for " + side + " is not built.");
        foreach (var side in sides)
        {
            var b = File.ReadAllBytes(Path.Combine(work, side + ".exe")); var list = Read(Path.Combine(work, side + ".json")); ((Dictionary<string, object>)list["app"])["sha256"] = Sha(b); string to = Side(side);
            foreach (var f in Directory.GetFiles(Path.Combine(work, side, "files"))) File.Copy(f, Path.Combine(to, "files", Path.GetFileName(f)), true);
            File.WriteAllBytes(Path.Combine(to, "files", "app-" + version + ".exe"), b); File.WriteAllBytes(Path.Combine(to, Exe(side)), b); Save(Path.Combine(to, "mods.json"), list);
            if (side != "public") continue;
            string readme = Path.Combine(repo, "README.md"), t = File.ReadAllText(readme), n = Regex.Replace(t, "<sub>Version [\\d.]+, SHA-256 <code>[0-9a-f]{64}</code></sub>", "<sub>Version " + version + ", SHA-256 <code>" + Sha(b) + "</code></sub>");
            if (n == t) throw new Stop("README.md has no line with the version and its SHA-256."); File.WriteAllText(readme, n, Plain);
        }
    }

    // what players get right now, against what lies here
    static int Live(string branch)
    {
        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; int bad = 0, n = 0; string at = "https://raw.githubusercontent.com/razzerspark/project-gravel-mods/" + branch + "/";
        Func<string, byte[]> get = f => { using (var w = new WebClient()) return w.DownloadData(at + Uri.EscapeUriString(f)); };
        foreach (var side in new[] { "public", "beta" })
        {
            string pre = side == "beta" ? "beta/" : ""; var list = Read(Path.Combine(Side(side), "mods.json")); var app = (Dictionary<string, object>)list["app"];
            var files = new Dictionary<string, string> { { pre + "mods.json", Sha(File.ReadAllBytes(Path.Combine(Side(side), "mods.json"))) }, { pre + Exe(side), S(app, "sha256") }, { pre + S(app, "file"), S(app, "sha256") } };
            foreach (var m in All(list["mods"])) files[pre + S(m, "file")] = S(m, "sha256"); var l = (Dictionary<string, object>)list["loader"]; files[pre + S(l, "file")] = S(l, "sha256");
            foreach (var f in files) { n++; string has; try { has = Sha(get(f.Key)); } catch (WebException e) { has = e.Message; } if (has == f.Value) continue; bad++; Console.WriteLine("  NOT THE SAME: " + f.Key + (has.Length == 64 ? "" : " (" + has + ")")); }
            Console.WriteLine("  " + side + ": " + S(app, "version") + ", list " + list["number"]);
        }
        Console.WriteLine(bad == 0 ? "All " + n + " files on GitHub are the ones that lie here." : bad + " of " + n + " are not. GitHub can need five minutes after a push. Then try again.");
        return bad == 0 ? 0 : 1;
    }

    static int Main(string[] a)
    {
        repo = a[1];
        try
        {
            var sides = a.Length > 3 && a[3] == "beta" ? new[] { "beta" } : new[] { "public", "beta" };
            if (a[0] == "live") return Live(a.Length > 2 ? a[2] : "main"); if (a[0] == "prepare") Prepare(a[2], sides); else if (a[0] == "finish") Finish(a[2], sides); else throw new Stop("What?"); return 0;
        }
        catch (Stop e) { Console.WriteLine("  " + e.Message); return 1; }
    }
}
