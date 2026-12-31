// Runs every check and says what failed. Start it with "build.bat test". It works in a folder of its own and never touches your game or settings.
using System;
using System.Collections.Generic;
using System.IO;

static class RunTests
{
    static int bad, good;

    public static void Ok(string what, bool passed)
    {
        if (passed) { good++; return; }
        bad++;
        Console.WriteLine("  FAILED: " + what);
    }

    static void Part(string name, Func<List<string>> run)
    {
        if (only != "") return;
        List<string> failed;
        try { failed = run(); }
        catch (Exception e) { failed = new List<string> { "stopped: " + e }; }
        bad += failed.Count;
        if (failed.Count == 0) good++;
        Console.WriteLine((failed.Count == 0 ? "ok      " : "FAILED  ") + name);
        foreach (var f in failed) Console.WriteLine("  FAILED: " + f);
    }

    static string only = "";                              // a second word runs just the part of that name, while you work on it
    static void Own(string name, Action run)
    {
        if (only != "" && name != only) return;
        int before = bad;
        try { run(); }
        catch (Exception e) { bad++; Console.WriteLine("  FAILED: stopped: " + e); }
        Console.WriteLine((bad == before ? "ok      " : "FAILED  ") + name);
    }

    static int Main(string[] args)
    {
        string repo = args[0]; if (args.Length > 1) only = args[1];
        string temp = Path.Combine(Path.GetTempPath(), "project-gravel-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            Part("Backups", () => ProjectGravel.BackupsTests.Run(temp));
            Part("Presets", () => ProjectGravel.PresetsTests.Run(temp));
            Part("Groups and bans", () => ProjectGravel.PermissionsTests.Run(temp));
            Part("Limits, cleanup and vehicle numbers", () => ProjectGravel.VehicleRulesTests.Run(temp));
            Part("Activity", () => ProjectGravel.ActivityTests.Run(temp));
            Part("Reports", () => ProjectGravel.ReportsTests.Run(temp));
            Part("Discord messages", () => ProjectGravel.DiscordTests.Run(temp));
            Own("Patch notes",PatchTests.Run);
            Own("Support",SupportTests.Run);
            Own("Reasons",ReasonTests.Run);
            Own("Launch button",LaunchTests.Run);
            Own("Crew Sync",CrewTests.Run); Own("Time driven",HoursTests.Run); Own("Count",CounterTests.Run); Own("Live Dash on a phone",PhoneTests.Run); Own("Still pictures",StillTests.Run); Own("Customise my dashboard",LookTests.Run); Own("My dashboard",DesignTests.Run);
            Own("Pointless button",PointlessTests.Run);
            Own("Find",FinderTests.Run);
            Own("Space used",()=>SpaceUsedTests.Run(temp));
            Own("What players download", () => DownloadTests.Run(repo));
            Own("Safe files", () => SafeFiles.Run(repo, temp));
            using (var game = new PretendGame(repo, temp))
            {
                Own("Last page",LastPageTests.Run);
                Own("Settings", () => SettingsTests.Run(game));
                Own("Updates", () => UpdateTests.Run(game));
                Own("Pay", () => WagesTests.Run(game));
                Own("Map archive", GravelArchiveTests.Run);
                Own("Map fit", MapFitTests.Run);
                Own("Practice landmarks", GravelPictureTests.Run);
                Own("Map lines itself up", () => MapGroundTests.Run(temp));
                Own("Drawings on the map", MapDrawTests.Run);
                Own("Zone map", () => GravelGridTests.Run(game));
                Own("Zones with corners", () => ZoneShapeTests.Run(game));
                Own("Health",() => HealthTests.Run(game));
                Own("Tool guide",() => GuideTests.Run(repo));
            }
            Own("More checks",()=>MoreChecks.Run(repo,temp));
        }
        finally { try { Directory.Delete(temp, true); } catch { } }
        Console.WriteLine();
        Console.WriteLine(bad == 0 ? "All good: " + good + " checks." : bad + " FAILED, " + good + " good.");
        return bad == 0 ? 0 : 1;
    }
}
