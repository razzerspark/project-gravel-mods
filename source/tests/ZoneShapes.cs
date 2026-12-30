// Zones with corners: who is inside, what Host Tools gets, what is kept, and that circles are as they were.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

static class ZoneShapeTests {
    static List<double[]> L(params double[] v) { var l=new List<double[]>(); for (int i=0;i<v.Length;i+=2) l.Add(new[]{v[i],v[i+1]}); return l; }
    public static void Run(PretendGame game) {
        var was=Places.All; string tools=Path.Combine(Core.ModDir("host_tools"),"zones.txt");
        try {
            var hook=new Place { Site="Test",Name="Hook",Keep=true,Free=true }; hook.Shape(L(0,0,100,0,100,20,20,20,20,100,0,100));      // like an L
            RunTests.Ok("Inside a shape",hook.Off(10,90)<0 && hook.Off(90,10)<0 && hook.Off(60,60)>0 && Math.Abs(hook.Off(60,60)-40)<.01 && Math.Abs(hook.Off(-3,50)-3)<.01); RunTests.Ok("Its size",Math.Abs(hook.Ground()-3600)<.01 && hook.X==50 && hook.Z==50 && hook.R>=71);
            var round=new Place { Site="Test",Name="Pit",X=-10,Z=-20,R=5 }; RunTests.Ok("A circle as before",!round.Shaped && Math.Abs(round.Off(-7,-16))<1e-9 && round.Off(-6,-16)>0);
            RunTests.Ok("Corners that are none",!Place.Fine(L(0,0,1,1)) && !Place.Fine(L(0,0,1,1,double.NaN,2)) && !Place.Fine(L(0,0,1,1,1e9,2)) && !Place.Fine(L(Enumerable.Repeat(1.0,122).ToArray())));
            Places.All=new List<Place>{round,hook}; Places.Save(); Places.Load(); RunTests.Ok("Kept and read again",Places.All.Count==2 && !Places.All[0].Shaped && Places.All[1].Shaped && Places.All[1].Points.Count==6 && Places.All[1].R==hook.R);
            Places.Push("1","Test"); RunTests.Ok("No cleanup inside the shape only",Places.Spares(10,90)=="Hook" && Places.Spares(60,60)=="");
            RunTests.Ok("What Host Tools gets",Places.Line(hook)=="shape\t2\t0,0 1000,0 1000,200 200,200 200,1000 0,1000\tHook\r\n"); hook.Free=false; hook.Light=true; RunTests.Ok("...with its rule",Places.Line(hook).StartsWith("shape\t1\t")); hook.Light=false; RunTests.Ok("...and closed",Places.Line(hook).StartsWith("shape\t0\t"));
            if (Directory.Exists(Path.GetDirectoryName(tools))) { Places.All=new List<Place>{round}; Places.Save(); Places.Push("7","Test"); string t=File.ReadAllText(tools); RunTests.Ok("The file for circles is the same as before",t=="run\t7\r\nzone\t-10\t-20\t5\tPit\r\narea\t-10\t-20\t5\tPit\r\nend\r\n"); }
            RunTests.Ok("The usual time is not even said",new Place().Stay()==5 && new Place { Seconds=5 }.Stay()==5 && new Place { Seconds=-4 }.Stay()==5 && new Place { Seconds=17 }.Stay()==15 && new Place { Seconds=9999 }.Stay()==30);
            if (Directory.Exists(Path.GetDirectoryName(tools))) { round.Seconds=20; hook.Seconds=10; Places.All=new List<Place>{round,hook}; Places.Save(); Places.Load(); Places.Push("8","Test"); string t=File.ReadAllText(tools); RunTests.Ok("Longer names",t.Contains("\r\nstay\t20\r\narea\t-10\t") && t.Contains("\r\nstay\t10\r\nshape\t0\t") && t.EndsWith("end\r\n")); round.Seconds=hook.Seconds=0; }
            // what the version before this one wrote
            File.WriteAllText(Files.In("zones.json"),"[{\"Site\":\"Test\",\"Name\":\"Old\",\"X\":3,\"Z\":4,\"R\":30,\"On\":true,\"Free\":true,\"Light\":false,\"Keep\":false,\"Colour\":\"red\"}]"); Places.Load(); RunTests.Ok("Zones from before stay circles",Places.All.Count==1 && !Places.All[0].Shaped && Places.All[0].R==30 && Places.All[0].Colour=="red");
            File.WriteAllText(Files.In("zones.json"),"[{\"Site\":\"Test\",\"Name\":\"Odd\",\"X\":3,\"Z\":4,\"R\":30,\"Points\":[[1,2],[3]]}]"); Places.Load(); RunTests.Ok("Broken corners make it a circle again, not lost",Places.All.Count==1 && !Places.All[0].Shaped && Places.All[0].R==30);
            var photo=new GravelPhoto { Ready=true,Pins=new List<MapPin>{ new MapPin{PX=1,PY=1,X=0,Z=0},new MapPin{PX=60,PY=1,X=59,Z=0},new MapPin{PX=1,PY=60,X=0,Z=59} } };
            string file=Path.Combine(game.Root,"shapes.gravelmap"),png=Path.Combine(game.Root,"shapes.png"); using (var b=new System.Drawing.Bitmap(64,64)) b.Save(png,System.Drawing.Imaging.ImageFormat.Png);
            foreach (bool shaped in new[]{false,true}) { GravelPackage.Export(file,GravelPackage.Manifest("Test",photo,shaped?new[]{round,hook}:new[]{round}),png); using (var s=File.OpenRead(file)) using (var back=GravelPackage.Read(s)) RunTests.Ok("Shared map "+(shaped?"with a shape":"with circles"),shaped?back.Zones.Count==2 && Places.Line(back.Zones[1])==Places.Line(hook):back.Zones.Count==1 && back.Zones[0].R==5); }
            foreach (var named in new[]{"Loading / Tipping","A\\B","{Yard} 1","12345678901234567","","https://x"}) {      // a zone may be called anything, and the map with it can still be shared (report 3)
                bool shared=false; try { GravelPackage.Export(file,GravelPackage.Manifest("Test",photo,new[]{new Place{Site="Test",Name=named,X=1,Z=2,R=30,On=true}}),png); using (var s=File.OpenRead(file)) using (var back=GravelPackage.Read(s)) shared=back.Zones.Count==1 && back.Zones[0].Name.Length>0; } catch (InvalidDataException) { }
                RunTests.Ok("Shared map with a zone called \""+named+"\"",shared);
            }
            RunTests.Ok("Circles are shared as before",System.Text.Encoding.UTF8.GetString(GravelPackage.Manifest("Test",photo,new[]{round})).StartsWith("[1,"));
        } finally { Places.All=was; Places.Save(); }
    }
}
