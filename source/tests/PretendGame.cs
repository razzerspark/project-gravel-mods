// A pretend game folder, pretend saves and a pretend update page on this PC, for the checks of settings and updates.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

class PretendGame : IDisposable
{
    public readonly string Repo, Root, Home, Game, Saves, Backups;
    public readonly Dictionary<string, byte[]> Page = new Dictionary<string, byte[]>();      // what the update page has
    public string CutOff = "";                                                             // a file whose download breaks off
    public readonly List<string> Asked = new List<string>();
    HttpListener web;
    readonly string at;

    public PretendGame(string repo, string temp)
    {
        Repo = repo; Root = Path.Combine(temp, "pretend");
        Home = Path.Combine(Root, "home"); Game = Path.Combine(Root, "Dirt Town"); Saves = Path.Combine(Root, "appdata"); Backups = Path.Combine(Root, "backups");
        foreach (var d in new[] { Home, Path.Combine(Game, "mods"), Path.Combine(Game, "mod_configs"), Path.Combine(Saves, "player1", "saves") }) Directory.CreateDirectory(d);
        File.WriteAllText(Path.Combine(Game, "dirttown.exe"), "not the real game");
        File.WriteAllText(Path.Combine(Saves, "player1", "saves", "site.save"), "hours of digging");
        var probe = new TcpListener(IPAddress.Loopback, 0); probe.Start(); int port = ((IPEndPoint)probe.LocalEndpoint).Port; probe.Stop();
        at = "http://localhost:" + port + "/";
        Environment.SetEnvironmentVariable("PG_BASE", at); Environment.SetEnvironmentVariable("PG_HOME", Home); Environment.SetEnvironmentVariable("PG_SAVES", Saves);
        Environment.SetEnvironmentVariable("PG_STEAM", Path.Combine(Root, "no steam")); Environment.SetEnvironmentVariable("PG_BACKUP", Backups);
        Settings("game = " + Game);
        Online();
    }

    public void Settings(params string[] lines) { File.WriteAllLines(Path.Combine(Home, "settings.ini"), lines); }

    public void Start() { Core.Set.Clear(); Core.Start(); }

    public void Online()
    {
        if (web != null) return;
        web = new HttpListener(); web.Prefixes.Add(at); web.Start();
        var w = web; new Thread(() => { while (true) try { Answer(w.GetContext()); } catch { if (!w.IsListening) return; } }) { IsBackground = true }.Start();
    }

    public void Offline() { if (web == null) return; web.Close(); web = null; }

    void Answer(HttpListenerContext c)
    {
        string file = Uri.UnescapeDataString(c.Request.Url.AbsolutePath.TrimStart('/')); byte[] b;
        lock (Asked) Asked.Add(file);
        if (!Page.TryGetValue(file, out b)) { c.Response.StatusCode = 404; c.Response.Close(); return; }
        c.Response.ContentLength64 = b.Length;
        if (file == CutOff) { c.Response.OutputStream.Write(b, 0, b.Length / 2); c.Response.OutputStream.Flush(); c.Response.Abort(); return; }
        c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close();
    }

    // The real list of the project, changed for a check. The pretend game counts as the version that the mods are made for.
    public Dictionary<string, object> List()
    {
        var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(Repo, "mods.json")));
        string build = ((Dictionary<string, object>)d["builds"]).Values.First().ToString();
        d["builds"] = new Dictionary<string, object> { { Core.Sha(File.ReadAllBytes(Path.Combine(Game, "dirttown.exe"))), build } };
        d["number"] = 100000;
        return d;
    }

    public static Dictionary<string, object> In(object list, string id) { return ((System.Collections.IEnumerable)((Dictionary<string, object>)list)["mods"]).Cast<Dictionary<string, object>>().First(m => (string)m["id"] == id); }

    public void Put(object list, string where = "") { Page[where + "mods.json"] = Encoding.UTF8.GetBytes(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(list)); }

    // a mod's download with these files in it, named in the list
    public void Offer(Dictionary<string, object> list, string id, string version, params string[] files)
    {
        var m = new MemoryStream();
        using (var z = new ZipArchive(m, ZipArchiveMode.Create, true)) for (int i = 0; i < files.Length; i += 2) using (var w = new StreamWriter(z.CreateEntry(files[i]).Open())) w.Write(files[i + 1]);
        var it = In(list, id); it["version"] = version; it["file"] = "files/" + id + "-" + version + ".zip"; it["sha256"] = Core.Sha(m.ToArray());
        Page["files/" + id + "-" + version + ".zip"] = m.ToArray();
    }

    public string ModFile(string id, string file) { return Path.Combine(Game, "mods", id, file); }
    public void Dispose() { Offline(); }
}
