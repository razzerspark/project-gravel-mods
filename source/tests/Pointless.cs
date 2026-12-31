// The pointless button: it counts, opens the page on click 5 and on every 50th, and never stops counting.
using System;
using System.Collections.Generic;

static class PointlessTests {
    public static void Run() {
        var was = Pointless.Show; int had = Pointless.Clicks; var opened = new List<string>(); var at = new List<int>(); try {
            Pointless.Clicks = 0; Pointless.Show = p => { opened.Add(p); at.Add(Pointless.Clicks); };
            for (int i = 0; i < 4; i++) Pointless.Click(); RunTests.Ok("Pointless: four clicks only count", Pointless.Clicks == 4 && opened.Count == 0);
            Pointless.Click(); RunTests.Ok("Pointless: the fifth opens the page, once", opened.Count == 1 && opened[0] == Pointless.Page && Pointless.Page.StartsWith("https://", StringComparison.Ordinal));
            for (int i = 5; i < 160; i++) Pointless.Click(); RunTests.Ok("Pointless: then every fiftieth, and it goes on counting", Pointless.Clicks == 160 && string.Join(",", at) == "5,50,100,150");
            Pointless.Clicks = 4; Pointless.Show = p => { throw new Oops("no browser"); }; bool said = false; try { Pointless.Click(); } catch (Oops) { said = true; } RunTests.Ok("Pointless: a PC with no browser hears why, and it counted", said && Pointless.Clicks == 5);
        } finally { Pointless.Show = was; Pointless.Clicks = had; }
    }
}
