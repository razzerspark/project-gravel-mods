using System;
using System.Linq;
static class PatchTests {
    public static void Run() {
        var items=ReleaseNote.Parse(Core.Resource("history.json"));
        RunTests.Ok("Known releases",items.Count>=23 && items.Last().Id=="1.0" && items.Count(n => n.Id=="3.5.13" && n.Withdrawn)==1);
        RunTests.Ok("Damaged record",ReleaseNote.Parse(null).Count==0 && ReleaseNote.Parse(new byte[]{1}).Count==0);
        RunTests.Ok("Every 3.5.2 note",items.Single(n => n.Id=="3.5.2").Lines().Count()==13);
        RunTests.Ok("Calendar labels",items.First(n => n.Id=="3.5.14").DateLabel().Contains("2026"));
        var v=new ReleaseVisit();
        RunTests.Ok("Show once on upgrade",!v.Advance("1.0") && v.Advance("3.5.14") && !v.Advance("3.5.14") && !v.Advance("3.5.2"));
    }
}
