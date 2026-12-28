using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
static class MapDrawTests {
    static MapMark New(string kind,params double[] at) { var m=new MapMark {Kind=kind,Name=kind}; for (int i=0;i<at.Length;i+=2) m.Points.Add(new[]{at[i],at[i+1]}); return m; }
    public static void Run() {
        foreach (var k in Marks.Kinds) RunTests.Ok("Drawing "+k[0]+": enough points",New(k[0],Enumerable.Repeat(1.0,2*Marks.Least(k[0])).ToArray()).Good() && (Marks.Least(k[0])==1 || !New(k[0],1,1).Good()));
        RunTests.Ok("Drawing: nonsense is left out",!New("castle",1,1,2,2,3,3).Good() && !New("line",1,1,double.NaN,2).Good() && !New("line",1,1,9e9,2).Good());
        var box=New("work",0,0,100,0,100,50,0,50); RunTests.Ok("Area and way around it",Math.Abs(Marks.Ground(box)-5000)<.01 && Math.Abs(Marks.Long(box)-300)<.01);
        RunTests.Ok("Length of a road",Math.Abs(Marks.Long(New("road",0,0,30,40,30,140))-150)<.01);
        var l=new[]{new PointF(0,0),new PointF(10,0),new PointF(10,10),new PointF(0,10)}; RunTests.Ok("Inside an area",Marks.Holds(l,new PointF(5,5)) && !Marks.Holds(l,new PointF(15,5)));
        RunTests.Ok("How near to a line",Math.Abs(Marks.ToLine(new PointF(5,3),l[0],l[1])-3)<.001 && Math.Abs(Marks.ToLine(new PointF(13,4),l[0],l[1])-5)<.001);
        string file=Files.In("map-drawings.json"); var was=Marks.All; byte[] kept=File.Exists(file)?File.ReadAllBytes(file):null;
        try {
            Marks.All=new Dictionary<string,List<MapMark>>(); Marks.All["Test Site"]=new List<MapMark> {box,New("road",1.5,-2.5,30,40)}; Marks.Save(); string before=Marks.Copy("Test Site"); Marks.Load();
            RunTests.Ok("Drawings come back exactly",Marks.Copy("Test Site")==before && Marks.Of("Another").Count==0 && !Marks.Damaged);
            File.WriteAllText(file,"{oh no"); Marks.Load(); RunTests.Ok("Damaged drawings: a copy is kept",Marks.Damaged && File.Exists(file+".damaged") && Marks.All.Count==0);
            // the same picture at any zoom: a point in metres always goes through the view, never a stored pixel
            var view=new GravelView {X=5,Z=5,Scale=2}; var r=new RectangleF(0,0,800,600); var a=view.Screen(r,100,50); view.Zoom(r,new PointF(300,200),3); var q=view.Screen(r,100,50); RunTests.Ok("Zoom keeps a place where it is",Math.Abs(view.WX(r,q)-100)<.01 && Math.Abs(view.WZ(r,q)-50)<.01 && a!=q);
        } finally { Marks.All=was; try { File.Delete(file+".damaged"); if (kept==null) File.Delete(file); else File.WriteAllBytes(file,kept); } catch { } }
    }
}
