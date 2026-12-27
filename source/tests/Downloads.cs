// Looks at mods.json, beta/mods.json and the files they name, exactly as they lie in the project: what is wrong here goes wrong for every player.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

static class DownloadTests
{
    static byte[] Read(string root, string file, string sha, string what)
    {
        string path = Path.Combine(root, file);
        if (!File.Exists(path)) { RunTests.Ok(what + ": " + file + " is missing", false); return null; }
        var b = File.ReadAllBytes(path);
        RunTests.Ok(what + ": " + file + " is not the file that the list means", Core.Sha(b) == sha);
        return b;
    }

    static void Mod(string root, Mod m, string what)
    {
        var b = Read(root, m.File, m.Sha, what);
        if (b == null) return;
        using (var z = new ZipArchive(new MemoryStream(b)))
        {
            RunTests.Ok(what + ": " + m.File + " has a file that the app refuses",
                z.Entries.All(e => e.FullName == e.Name && Regex.IsMatch(e.Name, @"^[A-Za-z0-9_][A-Za-z0-9_ ]*\.(dll|toml|txt)$")));
            var toml = z.GetEntry("mod.toml");
            RunTests.Ok(what + ": " + m.File + " has no mod.toml", toml != null);
            if (toml == null) return;
            using (var r = new StreamReader(toml.Open()))
                RunTests.Ok(what + ": " + m.File + " does not say version " + m.Version, Regex.IsMatch(r.ReadToEnd(), "(?m)^\\s*version\\s*=\\s*\"" + Regex.Escape(m.Version) + "\""));
        }
    }

    static Book List(string root, string what, string exe)
    {
        var b = Book.Read(File.ReadAllText(Path.Combine(root, "mods.json")));
        var app = Read(root, b.AppFile, b.AppSha, what);
        RunTests.Ok(what + ": the app is not a Windows program", app != null && app.Length > 1000 && app[0] == 'M' && app[1] == 'Z');
        RunTests.Ok(what + ": " + exe + " is not the newest app", Core.Sha(File.ReadAllBytes(Path.Combine(root, exe))) == b.AppSha);
        Read(root, b.LoaderFile, b.LoaderSha, what);
        foreach (var m in b.Mods) Mod(root, m, what);
        RunTests.Ok(what + ": a mod is in the list twice", b.Mods.Select(m => m.Id).Distinct().Count() == b.Mods.Count);
        foreach (var r in b.Older)      // what one can go back to
        {
            RunTests.Ok(what + ": the older version " + r.Version + " is not older", Core.Compare(r.Version, b.AppVersion) < 0);
            Read(root, r.File, r.Sha, what + ", back to " + r.Version);
            foreach (var m in r.Mods.Values) Mod(root, m, what + ", back to " + r.Version);
        }
        RunTests.Ok(what + ": 3.5.13 does not start on Windows and may not be offered", b.AppVersion != "3.5.13" && b.Older.All(r => r.Version != "3.5.13"));
        return b;
    }

    public static void Run(string repo)
    {
        var all = List(repo, "public", "Project Gravel Mod Manager.exe");
        var test = List(Path.Combine(repo, "beta"), "beta", "Project Gravel BETA.exe");
        RunTests.Ok("the beta is older than the public version", Core.Compare(test.AppVersion, all.AppVersion) >= 0);
        RunTests.Ok("README.md does not show the SHA-256 of the newest app", File.ReadAllText(Path.Combine(repo, "README.md")).Contains(all.AppSha));
    }
}
