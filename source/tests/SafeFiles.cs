// A separate pretend game keeps these failures out of the other checks.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

static class SafeFiles {
    static bool Refused(Action a) { try { a(); return false; } catch (Oops) { return true; } }

    public static void Run(string repo, string temp) {
        using (var g = new PretendGame(repo, Path.Combine(temp, "safe"))) {
            g.Start();
            FileStream first, second;
            RunTests.Ok("first copy takes the lock", OneCopy.Take(out first, 0) && first != null);
            using (first) {
                RunTests.Ok("another copy is stopped", !OneCopy.Take(out second, 0));
                if (second != null) second.Dispose();
            }
            RunTests.Ok("closing frees the lock", OneCopy.Take(out second, 0) && second != null);
            if (second != null) second.Dispose();

            RunTests.Ok("only a restart waits long for the copy before it", OneCopy.Patience(new[] { "app.exe" }) <= 2000 && OneCopy.Patience(new[] { "app.exe", "--after-update" }) == 10000);

            Directory.CreateDirectory(Core.ModDir("whitelist"));
            ListCheck(g.ModFile("whitelist", "whitelist.txt"), "truck\r\ndozer\r\n#excavator\r\n",
                () => Core.Whitelist().Count(v => v.Allowed && (v.Id == "truck" || v.Id == "dozer")) == 2
                    && Core.Whitelist().Any(v => v.Id == "excavator" && !v.Allowed));
            ListCheck(g.ModFile("whitelist", "limits.txt"), "truck\t2\r\ndozer\t1\r\nexcavator\t4\r\n",
                () => Core.Limits().Count == 3 && Core.Limits()["truck"] == 2);
            ListCheck(g.ModFile("whitelist", "keep.txt"), "truck\r\ndozer\r\nend\r\n",
                () => Core.KeptKinds().SetEquals(new[] { "truck", "dozer" }));
            Directory.CreateDirectory(Core.ModDir("host_tools"));
            Zones(g);
            ReplaceCheck(g);
            Installs(g);
        }
    }

    static void Briefly(string file, Action read) {
        var held = File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var release = new Thread(() => { Thread.Sleep(300); held.Dispose(); });
        release.Start();
        try { read(); } finally { release.Join(); }
    }
    static void ListCheck(string file, string text, Func<bool> read) {
        File.WriteAllText(file, text);
        RunTests.Ok("initial read of " + Path.GetFileName(file), read()); // warm any cache
        var before = File.ReadAllBytes(file);
        using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            RunTests.Ok("busy list must throw: " + Path.GetFileName(file), Refused(() => read()));
        RunTests.Ok("busy list is unchanged", before.SequenceEqual(File.ReadAllBytes(file)));
        Briefly(file, () => RunTests.Ok("read after 300 ms: " + Path.GetFileName(file), read()));
    }
    static void Zones(PretendGame g) {
        string file = Files.In("zones.json"), sent = g.ModFile("host_tools", "zones.txt");
        string latest = Files.Json().Serialize(new[] { new Place { Name = "new", Site = "test" } });
        File.WriteAllText(file + ".bak", Files.Json().Serialize(new[] { new Place { Name = "old", Site = "test" } }));
        File.WriteAllText(file, latest);
        Briefly(file, Places.Load);
        RunTests.Ok("brief lock must not load yesterday's zones", Places.All.Count == 1 && Places.All[0].Name == "new");
        File.WriteAllText(sent, "unchanged");
        using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) Places.Load();
        RunTests.Ok("a busy zone file is noticed", Places.Unreadable);
        Places.Push("one", "test");
        RunTests.Ok("zones that were only busy come back by themselves, the newest ones", !Places.Unreadable && File.ReadAllText(sent).Contains("new") && !File.ReadAllText(sent).Contains("old"));
        File.WriteAllText(sent, "unchanged");
        using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { Places.Load(); Places.Push("one", "test"); }
        RunTests.Ok("a stale backup cannot be sent or saved after unlock", File.ReadAllText(sent) == "unchanged"
            && Refused(Places.Save) && File.ReadAllText(file) == latest);
        File.WriteAllText(file, "{broken");
        Places.Load();
        RunTests.Ok("a good zone backup still works", !Places.Damaged && Places.All.Count == 1 && Places.All[0].Name == "old");
        File.WriteAllText(file + ".bak", "{broken too");
        Places.Load();
        Places.Push("two", "test");
        RunTests.Ok("damaged zones kept", Places.Damaged && Directory.GetFiles(g.Home, "zones damaged *.json").Any(f => File.ReadAllText(f) == "{broken"));
        RunTests.Ok("damaged zones never clear the game", File.ReadAllText(sent) == "unchanged");
        Places.Load(); Places.Load();
        RunTests.Ok("the same damage is copied once, not at each start", Directory.GetFiles(g.Home, "zones damaged *.json").Length == 1);
        RunTests.Ok("looking at damaged zones does not change the file", File.ReadAllText(file) == "{broken");
        // the copy is safe, so the host can go on
        Places.All.Add(new Place { Name = "fresh", Site = "test" }); Places.Save();
        RunTests.Ok("after the damage new zones can be saved", !Places.Damaged && Files.Get<System.Collections.Generic.List<Place>>(file).Single().Name == "fresh");
        Places.Push("three", "test");
        RunTests.Ok("and they reach the game", File.ReadAllText(sent).Contains("fresh"));
        Places.Load(); RunTests.Ok("and are there at the next start", !Places.Damaged && Places.All.Single().Name == "fresh");
    }

    static void ReplaceCheck(PretendGame g) {
        string path = Path.Combine(g.Game, "version.dll");
        File.WriteAllText(path, "old");
        int removed = 0;
        try {
            Core.Staged = file => {
                var worker = new Thread(() => {
                    try { File.Delete(file); removed++; } catch (IOException) { } catch (UnauthorizedAccessException) { }
                });
                worker.Start(); worker.Join();
            };
            for (int i = 0; i < 12; i++) {
                bool failed = false;
                try { Core.Replace(path, Encoding.UTF8.GetBytes("new")); } catch (IOException) { failed = true; }
                RunTests.Ok("losing .new must leave the old loader in place", failed && File.Exists(path) && File.ReadAllText(path) == "old");
            }
            RunTests.Ok("the staged file was removed every time", removed == 12);
        } finally { Core.Staged = null; }
    }

    static void Installs(PretendGame g) {
        const string id = "host_tools", other = "force_despawn";
        string loader = Path.Combine(g.Game, "version.dll"), dll = g.ModFile(id, "host_tools.dll"), toml = g.ModFile(id, "mod.toml");
        File.WriteAllText(loader, "old loader");
        File.WriteAllText(dll, "old dll");
        File.WriteAllText(toml, "version = \"0.5\"");
        var list = g.List();
        g.Offer(list, id, "90.4", "mod.toml", "version = \"90.4\"", "host_tools.dll", "new dll");
        g.Offer(list, other, "90.4", "force_despawn.dll", "new", "mod.toml", "version = \"90.4\"", "bad.bat", "bad");
        g.Put(list); Core.FetchBook();
        Action<string, int> quiet = (a, b) => { };
        bool rejected = Refused(() => Core.Install(new[] { Core.Find(id), Core.Find(other) }, quiet));
        RunTests.Ok("bad second mod changes neither loader nor first mod", rejected && File.ReadAllText(loader) == "old loader"
            && File.ReadAllText(dll) == "old dll" && Core.Installed(id) == "0.5");

        // Fail the second replacement only after seeing the new first file in place.
        bool changed = false, failed = false;
        try {
            Core.Staged = file => {
                if (file != toml + ".new") return;
                changed = File.ReadAllText(dll) == "new dll";
                File.Delete(file);
            };
            Core.Install(new[] { Core.Find(id) }, quiet);
        } catch (IOException) { failed = true; }
        finally { Core.Staged = null; }
        RunTests.Ok("mod.toml last and earlier changes rolled back", changed && failed
            && File.ReadAllText(dll) == "old dll" && Core.Installed(id) == "0.5");
    }
}
