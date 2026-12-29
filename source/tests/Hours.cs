// Time driven, standing still, and a tidied player list that forgets nobody.
using System;
using System.IO;
using System.Linq;

static class HoursTests {
    public static void Run() {
        string home = Core.Home, dir = Path.Combine(Path.GetTempPath(), "gravel hours " + Guid.NewGuid().ToString("N")); const string dan = "76561190000000123", eve = "76561190000000124";
        try {
            Directory.CreateDirectory(dir); Core.Home = dir; Hours.Fresh(); var t = new DateTime(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc);
            var g = new Core.LiveGame { State = "hosting", Run = "1" }; var d = new Core.Player { Place = 2, Steam = dan, Name = "Dan", X = 100, Z = 100 }; g.Players.Add(new Core.Player { Place = 0, Name = "You" }); g.Players.Add(d);
            var car = new Core.Machine { Id = "excavator", Name = "Excavator", Driver = 2, Serial = "1" }; g.Machines.Add(car);
            Action<int> go = s => { for (int i = 0; i < s; i += 2) { t = t.AddSeconds(2); Hours.Look(g, t); } };
            Hours.Look(g, t); go(600); var p = Hours.Book.People[dan]; RunTests.Ok("Ten minutes in the excavator are ten minutes", Math.Abs(p.By["excavator"].Seconds - 600) < .1 && Math.Abs(p.Here - 600) < .1);
            RunTests.Ok("A host whose place is not known is not counted as standing still", !Hours.Book.People.ContainsKey(Hours.Host));
            RunTests.Ok("Still for ten minutes", Hours.StillFor(dan, t) == 600 && p.Still == 0); d.X += 9; go(2); RunTests.Ok("Nine metres is still the same spot", Hours.StillFor(dan, t) > 600); d.X += 9; go(2); RunTests.Ok("Further away starts again", Hours.StillFor(dan, t) == 0);
            t = t.AddHours(5); Hours.Look(g, t); RunTests.Ok("A PC that slept adds nothing", p.Here < 620); g.Paused = true; go(60); double was = p.Here; g.Paused = false; Hours.Look(g, t.AddSeconds(1)); RunTests.Ok("A pause adds next to nothing", p.Here - was <= 1.01 && Hours.StillFor(dan, t.AddSeconds(1)) == 0);
            go(3598); double driven = p.By["excavator"].Seconds; RunTests.Ok("Not AFK before the hour", p.Still == 0); go(600); RunTests.Ok("AFK after an hour: all of it counts, and driving stops", p.Still >= 3600 && p.Still <= 4210 && Math.Abs(p.Longest - p.Still) < .1 && p.By["excavator"].Seconds - driven < 6);
            RunTests.Ok("Rank by hours", Hours.Rank(dan).Contains("Excavator") && Hours.Rank("nobody") == "Trainee"); Hours.Book.People[eve] = new Hours.Person { Name = "Eve" }; Hours.Book.People[eve].By["excavator"] = new Hours.Driven { Name = "Excavator", Seconds = 9000 }; RunTests.Ok("The one with the most hours leads", Hours.Rank(eve).StartsWith("Lead") && !Hours.Rank(dan).StartsWith("Lead"));
            Hours.Hide(new[] { dan, eve }); Hours.Flush(); Hours.Fresh(); RunTests.Ok("Kept on the PC", Hours.IsHidden(eve) && Hours.Book.People[eve].By["excavator"].Seconds == 9000); Hours.Look(g, t.AddSeconds(2)); RunTests.Ok("Whoever comes back is on the list again, with all hours", !Hours.IsHidden(dan) && Hours.IsHidden(eve) && Hours.Book.People[dan].By["excavator"].Seconds > 600);
            g.Can = " shapes times kick "; RunTests.Ok("Kick only while hosting, not paused, and with a Host Tools that can", Fleet.CanKick(g)); g.Paused = true; RunTests.Ok("No kick in a pause", !Fleet.CanKick(g)); g.Paused = false; g.Can = " shapes times "; RunTests.Ok("No kick with an older Host Tools", !Fleet.CanKick(g) && !Fleet.CanKick(null)); bool no = false; try { Fleet.Kick(g, 0); } catch (Oops) { no = true; } RunTests.Ok("The host cannot kick himself", no);
            g.State = "guest"; was = Hours.Book.People[dan].Here; go(60); RunTests.Ok("Nothing counts in somebody else's game", Hours.Book.People[dan].Here == was);
            Hours.Forget(dan); Hours.Fresh(); RunTests.Ok("Forgotten is forgotten", !Hours.Book.People.ContainsKey(dan)); File.WriteAllText(Path.Combine(dir, "hours.json"), "{\"People\":{\"a\":null,\"b\":{\"By\":{\"x\":null,\"y\":{\"Seconds\":-5}}}}}"); Hours.Fresh(); RunTests.Ok("A damaged file does no harm", Hours.Book.People.Count == 1 && Hours.Book.People["b"].By.Count == 0);
        } finally { Core.Home = home; Hours.Fresh(); try { Directory.Delete(dir, true); } catch { } }
    }
}
