// The host's settings must survive a crash, a damaged file and an update from an older version.
using System.IO;
using System.Linq;

static class SettingsTests
{
    public static void Run(PretendGame g)
    {
        string file = Path.Combine(g.Home, "settings.ini");

        g.Settings("game = " + g.Game, "key q = F2", "simple = true", "window = 10,20,900,1", "from the future = 5", "cleanup on = perhaps", "no equals sign");
        g.Start();
        RunTests.Ok("a setting was not read", Core.Set["key q"] == "F2" && Core.On(Core.Set["simple"]));
        RunTests.Ok("a switch that says neither on nor off must keep its default", Core.Set["cleanup on"] == "false");
        RunTests.Ok("a setting that was not there must have its default", Core.Set["key show"] == "F8");
        RunTests.Ok("a setting that nobody knows must be left out", !Core.Set.ContainsKey("from the future"));

        Core.Set["key q"] = "F5"; Core.SaveSettings(); g.Start();
        RunTests.Ok("a saved setting was lost", Core.Set["key q"] == "F5" && Core.On(Core.Set["simple"]) && Core.Set["game"] == g.Game);
        RunTests.Ok("a half-written file was left behind", !File.Exists(file + ".new"));

        // the power goes out while it is saved
        Core.Set["key q"] = "F6"; Core.SaveSettings();
        foreach (var broken in new[] { "", "\0\0\0\0\0\0\0\0" })
        {
            File.WriteAllText(file, broken); g.Start();
            RunTests.Ok("an empty settings file must not throw the settings away", Core.On(Core.Set["simple"]) && Core.Set["game"] == g.Game);
        }
        File.Delete(file); g.Start();
        RunTests.Ok("a missing settings file must not throw the settings away", Core.On(Core.Set["simple"]));
        Core.SaveSettings();
        RunTests.Ok("the settings file did not come back", File.ReadAllLines(file).Any(l => l.StartsWith("simple = true")));

        // a mod's own settings: one line changes, everything else stays as somebody wrote it
        string ini = Path.Combine(g.Game, "mod_configs", "zz_q_vehicle.ini");
        File.WriteAllText(ini, "; my own note\r\nq vehicle = truck\r\nother = 1\r\n");
        Core.PutIni("zz_q_vehicle", "q vehicle", "excavator"); Core.PutIni("zz_q_vehicle", "new one", "yes");
        RunTests.Ok("changing one setting of a mod changed the rest", File.ReadAllText(ini) == "; my own note\r\nq vehicle = excavator\r\nother = 1\r\nnew one = yes\r\n");
        Core.PutIni("zz_q_vehicle", "other", "2\r\nq vehicle = bike");
        RunTests.Ok("a value must not bring in a second line", Core.GetIni("zz_q_vehicle", "q vehicle") == "excavator");
        File.Delete(ini);

        // bans and groups
        string players = Path.Combine(g.Home, "players.json");
        File.WriteAllText(players, "{ half a fi"); File.Delete(players + ".bak"); g.Start();
        RunTests.Ok("a damaged player list must be kept, not thrown away", People.Damaged && Directory.GetFiles(g.Home, "players damaged *").Length > 0);
        People.Flush();
        RunTests.Ok("a damaged player list must not be written over", File.ReadAllText(players) == "{ half a fi");
        foreach (var f in Directory.GetFiles(g.Home, "players*")) File.Delete(f);
        g.Start();
    }
}
