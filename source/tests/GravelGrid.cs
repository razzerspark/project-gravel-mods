using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.IO;

static class GravelGridTests {
    public static void Run(PretendGame sandbox) {
        sandbox.Start();
        if (Core.Home != sandbox.Home) throw new Exception("Tests require the isolated home.");
        var r=new RectangleF(267,286,874,552);
        var first=new GravelView();
        RunTests.Ok("The first visit to the map shows nothing", !double.IsNaN(first.DX(1,0)) && !double.IsInfinity(first.DX(1,0)));
        var q=new PointF(455,519);
        var view=new GravelView { X=-180,Z=70,Scale=1.3 };
        view.Orient(new MapFit { Turn=.42, Mirrored=true });
        double x=view.WX(r,q),z=view.WZ(r,q);
        view.Zoom(r,q,1.22);
        RunTests.Ok("Cursor zoom",Math.Abs(x-view.WX(r,q))<.0001 && Math.Abs(z-view.WZ(r,q))<.0001);
        var tilt=new MapFit(); tilt.Turn=.6; tilt.Mirrored=true;
        var fits=new GravelView(); fits.Orient(tilt); var box=new RectangleF(0,0,800,500);
        var corners=new List<double[]>(); foreach (var k in new[]{new PointF(0,0),new PointF(800,0),new PointF(0,500),new PointF(800,500)}) corners.Add(new[]{fits.WX(box,k)+70,fits.WZ(box,k)-30});
        fits.Fit(corners,800,500);
        var c0=fits.Screen(box,corners[0][0],corners[0][1]); var c3=fits.Screen(box,corners[3][0],corners[3][1]);
        RunTests.Ok("FIT fills the map with a tilted picture",Math.Abs(c0.X)<1 && Math.Abs(c0.Y)<1 && Math.Abs(c3.X-800)<1 && Math.Abs(c3.Y-500)<1);
        RunTests.Ok("Radius limits",GravelView.Radius(1)==5 && GravelView.Radius(501)==300);
        RunTests.Ok("Signed position",GravelView.Metres(-19.7)==-20);
        var other=new Place {Name="Road",Site="Second"};
        Places.All=new List<Place> { other };
        var u=new GravelUndo();
        const string site="Flower Hill";
        var names=new List<string>();
        Action<Action> change=a => {
            names.Add(GravelUndo.Snapshot(site));
            u.Change(site,a);
            var expected=GravelUndo.Snapshot(site);
            Places.Load();
            RunTests.Ok("Saved the edit",expected==GravelUndo.Snapshot(site));
        };
        change(() => Places.All.Add(new Place {Name="Pit",Site=site,Free=true}));
        for (int i=0;i<12;i++) change(() => { Places.All.Last().X-=10; Places.All.Last().R++; });
        change(() => Places.All.RemoveAt(1));
        for (int i=names.Count-1;i>=0;i--) {
            u.Undo(site); Places.Load();
            RunTests.Ok("Saved undo "+i,names[i]==GravelUndo.Snapshot(site) && Places.All.First().Name=="Road");
        }
        // the same zones are the same text, whatever .NET did with its list of fields in between
        { string same=GravelUndo.Snapshot(site); bool steady=true; for (int n=0;n<30;n++) { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); foreach (var f in new[] { "Seconds","Colour","R" }) typeof(Place).GetField(f); Files.Json().Deserialize<List<Place>>(same); steady&=same==GravelUndo.Snapshot(site); } RunTests.Ok("Undo knows its own text",steady); }
        // the cleaner that runs when the app starts never takes a file that is being saved right then
        { var mine=Places.All; bool end=false; var sweep=new System.Threading.Thread(() => { while (!end) Core.Tidy(Path.Combine(sandbox.Home,"no such app.exe"),0); }) { IsBackground=true }; sweep.Start(); int lost=0; try { for (int n=0;n<2000;n++) { Places.All=new List<Place> { new Place {Name="N"+n,Site=site} }; try { Places.Save(); } catch (Exception) { lost++; } Places.Load(); if (Places.All.Count!=1 || Places.All[0].Name!="N"+n) lost++; } } finally { end=true; sweep.Join(); } Places.All=mine; Places.Save(); RunTests.Ok("Saving while the start-up cleaner runs, lost: "+lost,lost==0); }
        for (int i=0;i<60;i++) Places.All.Add(new Place {Name="A"+i,Site=site});
        bool stopped=false;
        try { GravelUndo.CheckCount(site); } catch (Oops) { stopped=true; }
        RunTests.Ok("Refuse zone 61",stopped);
        u.Change(site,() => Places.All.Last().On=false);
        Places.All.Last().Name="List edit";
        u.Undo(site);
        RunTests.Ok("Undo respects list edits",Places.All.Last().Name=="List edit");
        Files.Put(Files.In("maps.json"), Files.Json().Serialize(new GravelMaps { Used=true, Coordinates=true, Locked=true, Brightness=50 }));
        var prefs=GravelMaps.Read();
        RunTests.Ok("Preferences",prefs.Used && prefs.Locked && prefs.Coordinates && prefs.Brightness==50 && !prefs.Follow);
        File.WriteAllText(Files.In("maps.json"),"{");
        RunTests.Ok("Damaged map does not erase zones",GravelMaps.Read()!=null && Places.All.Count==61);
    }
}
