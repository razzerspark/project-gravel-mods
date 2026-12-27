// An update may fail, but it must never leave a player with half of it, and it must never take a file that is not the right one.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

static class UpdateTests
{
    static bool Refused(Action what) { try { what(); return false; } catch (Oops) { return true; } }
    static readonly Action<string, int> Quiet_ = (a, b) => { };
    static string Toml(string version) { return "name = \"x\"\r\nversion = \"" + version + "\"\r\n"; }

    public static void Run(PretendGame g)
    {
        RunTests.Ok("3.5.10 must be newer than 3.5.9", Core.Compare("3.5.10", "3.5.9") > 0 && Core.Compare("3.5", "3.5.0") == 0);
        g.Settings("game = " + g.Game); g.Start(); var before = Core.Book;

        // ---- the list
        foreach (var bad in new[] { "", "<html>Sorry</html>", "{}", "{\"app\":{},\"mods\":[]}", File.ReadAllText(Path.Combine(g.Repo, "mods.json")).Substring(0, 900) })
        {
            g.Page["mods.json"] = Encoding.UTF8.GetBytes(bad);
            RunTests.Ok("a damaged update list must be refused: " + bad.Substring(0, Math.Min(20, bad.Length)), Refused(Core.FetchBook) && Core.Book == before);
        }
        g.Page.Remove("mods.json"); RunTests.Ok("no update list must be said in words", Refused(Core.FetchBook) && Core.Book == before);
        g.Offline(); RunTests.Ok("no internet must be said in words", Refused(Core.FetchBook) && Core.Book == before); g.Online();
        var list = g.List(); PretendGame.In(list, "host_tools")["file"] = "../../evil.zip"; g.Put(list);
        RunTests.Ok("a file outside the project must be refused", Refused(Core.FetchBook) && Core.Book == before);
        list = g.List(); list["number"] = 1; g.Put(list); Core.FetchBook();
        RunTests.Ok("an older list must not replace a newer one", Core.Book == before);

        // ---- a mod gets its update, and nothing of the host is lost
        Directory.CreateDirectory(Path.Combine(g.Game, "mods", "host_tools")); Directory.CreateDirectory(Path.Combine(g.Game, "mods", "whitelist"));
        File.WriteAllText(g.ModFile("host_tools", "mod.toml"), Toml("0.5")); File.WriteAllText(g.ModFile("host_tools", "host_tools.dll"), "old");
        File.WriteAllText(g.ModFile("whitelist", "whitelist.txt"), "truck\r\n");
        string ini = Path.Combine(g.Game, "mod_configs", "host_tools.ini"); File.WriteAllText(ini, "; mine\r\nmy own line = 7\r\n");
        list = g.List(); g.Offer(list, "host_tools", "90.1", "host_tools.dll", "new", "mod.toml", Toml("90.1")); g.Put(list); Core.FetchBook();
        var tools = Core.Find("host_tools");
        RunTests.Ok("an update was not seen", tools.Version == "90.1" && Core.Outdated(tools));

        string right = tools.File; var whole = g.Page[right];
        g.Page[right] = Encoding.UTF8.GetBytes("something else");
        RunTests.Ok("a download that is not the right file must be refused", Refused(() => Core.Install(new[] { tools }, Quiet_)) && Core.Installed("host_tools") == "0.5");
        g.Page[right] = whole; g.CutOff = right;
        RunTests.Ok("a download that breaks off must be refused", Refused(() => Core.Install(new[] { tools }, Quiet_)) && File.ReadAllText(g.ModFile("host_tools", "host_tools.dll")) == "old");
        g.CutOff = "";
        File.WriteAllText(Path.Combine(g.Home, "running"), "");
        RunTests.Ok("nothing may change while the game runs", Refused(() => Core.Install(new[] { tools }, Quiet_)) && Core.Installed("host_tools") == "0.5");
        File.Delete(Path.Combine(g.Home, "running"));

        Core.Install(new[] { tools }, Quiet_);
        RunTests.Ok("the update was not installed", Core.Installed("host_tools") == "90.1" && File.ReadAllText(g.ModFile("host_tools", "host_tools.dll")) == "new" && !Core.Outdated(tools));
        RunTests.Ok("a setting of the host was lost", File.ReadAllText(ini).Contains("; mine\r\nmy own line = 7"));
        RunTests.Ok("the vehicle list was lost", File.ReadAllText(g.ModFile("whitelist", "whitelist.txt")) == "truck\r\n");
        RunTests.Ok("the mod loader was not installed", Core.LoaderVersion() == Core.Book.LoaderVersion);
        RunTests.Ok("the saves were not backed up first", Directory.GetFiles(g.Backups, "site.save", SearchOption.AllDirectories).Any(f => File.ReadAllText(f) == "hours of digging"));
        RunTests.Ok("the saves were changed", File.ReadAllText(Path.Combine(g.Saves, "player1", "saves", "site.save")) == "hours of digging");

        // ---- two at once: the second cannot be had, so the first stays as it is
        list = g.List(); g.Offer(list, "host_tools", "90.2", "host_tools.dll", "newer", "mod.toml", Toml("90.2")); g.Offer(list, "force_despawn", "90.2", "force_despawn.dll", "x", "mod.toml", Toml("90.2")); g.Put(list); Core.FetchBook();
        g.Page.Remove("files/force_despawn-90.2.zip");
        RunTests.Ok("one of two downloads failed, and still something was changed", Refused(() => Core.Install(new[] { Core.Find("host_tools"), Core.Find("force_despawn") }, Quiet_)) && Core.Installed("host_tools") == "90.1" && Core.Installed("force_despawn") == "");

        foreach (var evil in new[] { "run me.bat", "../outside.txt", "sub/inside.txt" })
        {
            list = g.List(); g.Offer(list, "host_tools", "90.3", "mod.toml", Toml("90.3"), evil, "x"); g.Put(list); Core.FetchBook();
            RunTests.Ok("a mod with a file that does not belong there must be refused: " + evil, Refused(() => Core.Install(new[] { Core.Find("host_tools") }, Quiet_)) && Core.Installed("host_tools") == "90.1" && !File.Exists(Path.Combine(g.Game, "mods", "outside.txt")));
        }
        File.WriteAllText(Path.Combine(g.Game, "dirttown.exe"), "the game after an update");
        RunTests.Ok("a mod for another version of the game must not be installed", Refused(() => Core.Install(new[] { Core.Find("host_tools") }, Quiet_)));

        // ---- test versions
        g.Page.Remove("beta/mods.json");
        RunTests.Ok("test versions cannot be had: the switch must stay off", Refused(() => Core.SwitchBeta(true)) && !Core.Beta);
        list = g.List(); ((Dictionary<string, object>)list["app"])["version"] = "9000.0"; g.Put(list, "beta/"); Core.SwitchBeta(true);
        RunTests.Ok("test versions must come from the beta folder", Core.Beta && Core.Book.AppVersion == "9000.0");
        g.Put(g.List()); Core.SwitchBeta(false);
        RunTests.Ok("going back from test versions did not work", !Core.Beta && Core.Book.AppVersion != "9000.0");

        // ---- the app itself. This program stands in for it
        string me = Assembly.GetExecutingAssembly().Location; var own = File.ReadAllBytes(me);
        var next = new byte[5000]; next[0] = (byte)'M'; next[1] = (byte)'Z'; next[4999] = 7;
        list = g.List(); var app = (Dictionary<string, object>)list["app"]; app["version"] = "9000.1"; app["file"] = "files/app-9000.1.exe"; app["sha256"] = Core.Sha(next); g.Put(list); Core.FetchBook();
        RunTests.Ok("a new version of the app was not seen", Core.AppOld);
        g.Page["files/app-9000.1.exe"] = Encoding.UTF8.GetBytes(new string('x', 5000));
        RunTests.Ok("an app that is not the right file must be refused", Refused(() => Core.UpdateApp(Quiet_)) && File.ReadAllBytes(me).SequenceEqual(own));
        g.Page["files/app-9000.1.exe"] = next; g.CutOff = "files/app-9000.1.exe";
        RunTests.Ok("an app whose download breaks off must be refused", Refused(() => Core.UpdateApp(Quiet_)) && File.ReadAllBytes(me).SequenceEqual(own));
        g.CutOff = ""; Core.UpdateApp(Quiet_);
        RunTests.Ok("the app was not replaced", File.ReadAllBytes(me).SequenceEqual(next) && File.ReadAllBytes(me + ".old").SequenceEqual(own));
    }
}
