// Drawings on the map: roads, areas, lines and named markers. For planning only; what guests may spawn is up to the zones.
// Every point is kept in metres of the game, so zoom, pan and pictures never move it. map-drawings.json, for each site.
// Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

class MapMark {
    public string Kind="line",Name="",Colour=""; public int Width=2; public List<double[]> Points=new List<double[]>();
    public bool Area { get { return Marks.IsArea(Kind); } }
    public bool Good() {
        return Marks.Kinds.Any(k => k[0]==Kind) && Points!=null && Points.Count>=Marks.Least(Kind) && Points.Count<=Marks.MostPoints && Points.All(p => p!=null && p.Length==2 && Math.Abs(p[0])<1e7 && Math.Abs(p[1])<1e7);
    }
}
static class Marks {
    public const int Most=200, MostPoints=300; public const string Zone="zone";      // not a drawing: a zone whose corners are being clicked or dragged
    // what it is, how the button says it, its colour, what a new one is called
    public static readonly string[][] Kinds={ new[]{"road","HAUL ROAD","#D9B36C","Haul road"}, new[]{"line","LINE","#FFFFFF","Line"}, new[]{"loading","LOADING","#57C46A","Loading area"}, new[]{"dumping","DUMPING","#F08A3C","Dumping area"},
        new[]{"work","WORK AREA","#4DA3FF","Work area"}, new[]{"keepout","KEEP OUT","#E8553E","Keep out"}, new[]{"boundary","BOUNDARY","#C77DFF","Boundary"}, new[]{"marker","MARKER","#FFBA00","Marker"} };
    public static readonly string[] Colours={"#FFBA00","#57C46A","#4DA3FF","#F08A3C","#E8553E","#C77DFF","#FFFFFF"};
    public static Dictionary<string,List<MapMark>> All=new Dictionary<string,List<MapMark>>(); public static bool Damaged;
    static string Store { get { return Files.In("map-drawings.json"); } }
    public static bool IsArea(string k) { return k=="loading" || k=="dumping" || k=="work" || k=="keepout" || k=="boundary" || k==Zone; }
    public static int Least(string k) { return k=="marker"?1:IsArea(k)?3:2; }
    public static string[] Row(string k) { return Kinds.First(x => x[0]==k); }
    public static List<MapMark> Of(string site) { if (Crew.Role=="guest") return new List<MapMark>(); List<MapMark> l; return All.TryGetValue(site??"",out l) ? l : new List<MapMark>(); }
    public static void Load() {
        var read=Files.Get<Dictionary<string,List<MapMark>>>(Store); Damaged=read==null && File.Exists(Store); if (Damaged) try { File.Copy(Store,Store+".damaged",true); } catch { }
        All=new Dictionary<string,List<MapMark>>(); if (read!=null) foreach (var s in read) if (s.Value!=null) All[s.Key]=s.Value.Where(m => m!=null && m.Good()).Take(Most).ToList();
        foreach (var m in All.Values.SelectMany(l => l)) { m.Name=Places.Tidy(m.Name); if (!Colours.Contains(m.Colour)) m.Colour=""; m.Width=Math.Max(1,Math.Min(60,m.Width)); }
    }
    public static void Save() { Files.Put(Store,Files.Json().Serialize(All)); }
    public static string Copy(string site) { return Files.Json().Serialize(Of(site)); }
    public static void Put(string site,string json) { All[site]=Files.Json().Deserialize<List<MapMark>>(json); Save(); }
    public static double Long(MapMark m) { double sum=0; for (int i=1;i<m.Points.Count+(m.Area?1:0);i++) { var a=m.Points[i-1]; var b=m.Points[i%m.Points.Count]; sum+=Math.Sqrt((a[0]-b[0])*(a[0]-b[0])+(a[1]-b[1])*(a[1]-b[1])); } return sum; }
    public static double Ground(MapMark m) { double sum=0; for (int i=0;i<m.Points.Count;i++) { var a=m.Points[i]; var b=m.Points[(i+1)%m.Points.Count]; sum+=a[0]*b[1]-b[0]*a[1]; } return Math.Abs(sum)/2; }
    public static double ToLine(PointF q,PointF a,PointF b) { double x=b.X-(double)a.X,y=b.Y-(double)a.Y,n=x*x+y*y,t=n<1e-9?0:Math.Max(0,Math.Min(1,((q.X-a.X)*x+(q.Y-a.Y)*y)/n)); x=a.X+t*x-q.X; y=a.Y+t*y-q.Y; return Math.Sqrt(x*x+y*y); }
    public static bool Holds(PointF[] l,PointF q) { bool on=false; for (int i=0,j=l.Length-1;i<l.Length;j=i++) if (l[i].Y>q.Y!=l[j].Y>q.Y && q.X<((double)l[j].X-l[i].X)*(q.Y-l[i].Y)/((double)l[j].Y-l[i].Y)+l[i].X) on=!on; return on; }

    // One look for the app and for the map in the game. on: where a place in metres goes, scale: pixels for a metre.
    public static void Paint(Graphics c,MapMark m,Func<double,double,PointF> on,double scale,Color colour,bool picked) {
        var l=m.Points.Select(p => on(p[0],p[1])).ToArray(); if (l.Any(q => Math.Abs(q.X)>1e6 || Math.Abs(q.Y)>1e6)) return;
        if (m.Kind=="marker") return;
        if (l.Length==1) return;
        if (m.Area && l.Length>2) {
            if (m.Kind=="keepout") using (var b=new HatchBrush(HatchStyle.WideUpwardDiagonal,Color.FromArgb(150,colour),Color.FromArgb(35,colour))) c.FillPolygon(b,l);
            else if (m.Kind!="boundary") using (var b=new SolidBrush(Color.FromArgb(70,colour))) c.FillPolygon(b,l);
            using (var back=new Pen(Color.FromArgb(150,16,17,20),picked?8:6)) using (var p=new Pen(colour,picked?4.5f:3)) { back.LineJoin=p.LineJoin=LineJoin.Round; if (m.Kind=="boundary") p.DashPattern=new[]{4f,2f}; c.DrawPolygon(back,l); c.DrawPolygon(p,l); }
            return;
        }
        float wide=(float)Math.Max(m.Kind=="road"?4:2.5,Math.Min(3000,m.Width*scale)); bool see=m.Kind=="road";
        using (var back=new Pen(Color.FromArgb(see?200:150,16,17,20),wide+(picked?7:4))) using (var p=new Pen(Color.FromArgb(see?190:255,colour),wide)) { back.LineJoin=p.LineJoin=LineJoin.Round; back.StartCap=back.EndCap=p.StartCap=p.EndCap=LineCap.Round; c.DrawLines(back,l); c.DrawLines(p,l); }
        if (see && wide>9) using (var p=new Pen(Color.FromArgb(210,255,255,255),Math.Max(1,Math.Min(4,wide/12))) { DashPattern=new[]{6f,6f},LineJoin=LineJoin.Round }) c.DrawLines(p,l);
    }
}

partial class Window {
    Place zoneHeld; int MostHere { get { return drawKind==Marks.Zone || zoneHeld!=null?Place.MostCorners:Marks.MostPoints; } }
    bool gmDrawing; string drawKind=""; readonly List<double[]> sketch=new List<double[]>(); MapMark markPicked;
    // what the mouse holds: a point of the picked drawing, a new point in it, or all of it
    MapMark markHeld; int markPoint=-1; bool markNew; List<double[]> markBefore; PointF markFrom; bool markMoved,sketchDown;
    Color MarkInk(MapMark m) { return ColorTranslator.FromHtml(m.Colour!=""?m.Colour:Marks.Row(m.Kind)[2]); }
    void DrawStop() { drawKind=""; sketch.Clear(); markPicked=markHeld=null; zoneHeld=null; markPoint=-1; sketchDown=false; }
    void MarkCommit(string was) {      // was: all drawings of the site before this change, for undo
        string site=gmSite; if (was==Marks.Copy(site)) return;
        try { Marks.Save(); } catch { Marks.All[site]=Files.Json().Deserialize<List<MapMark>>(was); markPicked=null; throw; }
        gmUndo.Change(site,() => { },() => { Marks.Put(site,was); markPicked=markHeld=null; }); Invalidate();
    }
    void MarkEdit(Action change) { Safe(() => { GridGuard(GridStampNow()); string was=Marks.Copy(gmSite); change(); MarkCommit(was); }); }
    void DrawBegin(string kind) {
        if (!GridAllowed) return; if (Marks.Of(gmSite).Count>=Marks.Most) { Ask("Hold on","There are 200 drawings on this site already.","OK",null); return; }
        DrawStop(); drawKind=kind; gm.Drawings=true; gm.Used=true; Invalidate();
    }
    void DrawAdd(PointF q) {
        double x=Math.Round(gv.WX(GridRect,q),1),z=Math.Round(gv.WZ(GridRect,q),1); if (Math.Abs(x)>=1e7 || Math.Abs(z)>=1e7) return;
        if (drawKind=="marker") {
            var stamp=GridStampNow(); AskLine("Name this marker","For example: Fuel, Crusher, Gate 2.","","ADD",s => {
                string name=Places.Tidy(s); if (name=="") throw new Oops("Give it a name, so that you know what it is."); GridGuard(stamp); string was=Marks.Copy(gmSite); var m=new MapMark {Kind="marker",Name=name}; m.Points.Add(new[]{x,z}); MarkAdd(m); MarkCommit(was); drawKind=""; markPicked=m;
            },false,Places.NameMost); return;
        }
        if (sketch.Count>0) {
            var last=gv.Screen(GridRect,sketch[sketch.Count-1][0],sketch[sketch.Count-1][1]); var first=gv.Screen(GridRect,sketch[0][0],sketch[0][1]);
            if (GridDistance(last,q)<7 || Marks.IsArea(drawKind) && sketch.Count>2 && GridDistance(first,q)<12) { DrawFinish(); return; }
        }
        if (sketch.Count<MostHere) sketch.Add(new[]{x,z}); Invalidate();
    }
    void MarkAdd(MapMark m) { if (!Marks.All.ContainsKey(gmSite)) Marks.All[gmSite]=new List<MapMark>(); Marks.All[gmSite].Add(m); }
    void DrawFinish() {
        if (drawKind=="" || sketch.Count<Marks.Least(drawKind)) return; string kind=drawKind; if (kind==Marks.Zone) { ZoneNew(); return; }
        MarkEdit(() => {
            string name=Lang.Of(Marks.Row(kind)[3]); int n=1; while (Marks.Of(gmSite).Any(o => o.Name==name+" "+n)) n++;
            var m=new MapMark {Kind=kind,Name=name+" "+n,Width=kind=="road"?12:2,Points=sketch.Select(p => p.ToArray()).ToList()}; MarkAdd(m); DrawStop(); markPicked=m;
        });
    }
    // ---- zones with corners
    GridStamp zoneStamp;
    PointF ZoneMiddle(Place p,List<double[]> l) {      // where its name goes: in the middle, or in the widest part when the middle is outside
        if (l==null) return gv.Screen(GridRect,p.X,p.Z); var q=l.Select(MarkAt).ToArray(); var at=new PointF(q.Average(c => c.X),q.Average(c => c.Y)); if (Marks.Holds(q,at)) return at; float wide=0,y=(q.Min(c => c.Y)+q.Max(c => c.Y))/2;
        var cut=new List<float>(); for (int i=0,j=q.Length-1;i<q.Length;j=i++) if (q[i].Y>y!=q[j].Y>y) cut.Add((q[j].X-q[i].X)*(y-q[i].Y)/(q[j].Y-q[i].Y)+q[i].X); cut.Sort(); for (int i=0;i+1<cut.Count;i+=2) if (cut[i+1]-cut[i]>wide) { wide=cut[i+1]-cut[i]; at=new PointF((cut[i]+cut[i+1])/2,y); } return at;
    }
    void ZoneSketch(bool shape) { drawKind=shape?Marks.Zone:""; sketch.Clear(); Invalidate(); }
    void ZoneNew() {
        var stamp=GridStampNow(); var corners=sketch.Select(p => p.ToArray()).ToList();
        AskLine("Name this place","Whoever comes into it reads this name in the game, exactly as you type it.","","ADD",s => {
            string name=Places.Tidy(s); if (name=="") throw new Oops("Give it a name, so that players know where they are.");
            GridCommit(stamp,null,() => { GravelUndo.CheckCount(stamp.Site); var p=new Place { Site=stamp.Site,Name=name,Free=true }; p.Shape(corners); Places.View.Add(p); DrawStop(); gmAdding=false; gmPicked=p; });
        },false,Places.NameMost);
    }
    // A drawing stays a plan until somebody asks for this. Then the zone takes its place, and Undo brings the drawing back.
    static string ZoneInk(string ink) { return ink=="#57C46A"?"green":ink=="#4DA3FF"?"blue":ink=="#F08A3C"?"orange":ink=="#E8553E"?"red":"yellow"; }
    void ZoneFrom(MapMark m) {
        Safe(() => {
            GridGuard(GridStampNow()); GravelUndo.CheckCount(gmSite); if (m.Points.Count>Place.MostCorners) throw new Oops("A zone can have up to 60 corners. This drawing has more, so draw it anew with NEW ZONE."); string site=gmSite,was=Marks.Copy(site); var p=new Place { Site=site,Name=m.Name==""?Lang.Of(Marks.Row(m.Kind)[3]):m.Name,Free=true,Colour=ZoneInk(m.Colour!=""?m.Colour:Marks.Row(m.Kind)[2]) }; p.Shape(m.Points);
            gmUndo.Change(site,() => { Places.View.Add(p); Marks.All[site].Remove(m); Marks.Save(); },() => Marks.Put(site,was)); DrawStop(); gmDrawing=false; gmPicked=p; gm.Zones=true; GridDirty(); Look(true); Invalidate();
        });
    }
    void ZonePanel() {
        Box(1157,286,396,644,16,Panel_,Edge); T("NEW ZONE",head,21,White,1176,318,0,225); bool shape=drawKind==Marks.Zone;
        Tab("zone shape","ANY SHAPE",1176,350,175,46,shape,() => { if (!shape) ZoneSketch(true); }); Tab("zone circle","CIRCLE",1358,350,175,46,!shape,() => { if (shape) ZoneSketch(false); });
        if (!shape) { Words("Click the spot, then name your zone. Drag its edge later to change the size.",text,16.5f,White,1176,424,357); return; }
        T(sketch.Count==0?"Click where it starts.":Lang.Fill("{0} points",sketch.Count),bold,18,Yellow,1176,430,0,357);
        Words("Click for each corner. Click the last one again to finish, or press Enter. Backspace takes the last point away. You can still drag and scroll the map.",text,16.5f,White,1176,450,357);
        Solid("draw finish","FINISH",1176,570,175,46,16,DrawFinish,sketch.Count>=3); Hollow("draw back","LAST POINT AWAY",1358,570,175,46,13,() => { sketch.RemoveAt(sketch.Count-1); Invalidate(); },sketch.Count>0);
        Words("Whoever comes into it reads its name in the game. A zone never stops or slows down a driver.",text,16.5f,Grey,1176,640,357);
    }
    PointF MarkAt(double[] p) { return gv.Screen(GridRect,p[0],p[1]); }
    MapMark MarkHit(PointF q) {
        if (!gm.Drawings || !GridRect.Contains(q) || GridBar(q)) return null; var l=Marks.Of(gmSite);
        var dot=l.LastOrDefault(m => m.Kind=="marker" && GridDistance(MarkAt(m.Points[0]),q)<15); if (dot!=null) return dot;
        var line=l.LastOrDefault(m => { if (m.Kind=="marker") return false; var p=m.Points.Select(MarkAt).ToArray(); double near=Math.Max(8,m.Area?0:m.Width*gv.Scale/2); for (int i=1;i<p.Length+(m.Area?1:0);i++) if (Marks.ToLine(q,p[i-1],p[i%p.Length])<near) return true; return false; }); if (line!=null) return line;
        return l.Where(m => m.Area && Marks.Holds(m.Points.Select(MarkAt).ToArray(),q)).OrderBy(Marks.Ground).FirstOrDefault();      // the smallest around the mouse
    }
    bool MarkDown(PointF q) {
        bool zone=!gmDrawing && !gmAdding && !gmOptions && !gmGame && gm.Zones && gmPicked!=null && gmPicked.Shaped && GridAllowed && GridRect.Contains(q) && !GridBar(q); zoneHeld=null;
        if (!zone && (!gmDrawing || markPicked==null || !gm.Drawings) || drawKind!="" || !GridAllowed) return false; var m=zone?new MapMark {Kind=Marks.Zone,Points=gmPicked.Points.Select(p => p.ToArray()).ToList()}:markPicked; markPoint=-1; markNew=false; int most=zone?Place.MostCorners:Marks.MostPoints;
        for (int i=0;i<m.Points.Count;i++) if (GridDistance(MarkAt(m.Points[i]),q)<11) { markPoint=i; break; }
        if (markPoint<0 && m.Kind!="marker" && m.Points.Count<most) for (int i=1;i<m.Points.Count+(m.Area?1:0);i++) {
            var a=MarkAt(m.Points[i-1]); var b=MarkAt(m.Points[i%m.Points.Count]); if (GridDistance(a,b)>44 && GridDistance(new PointF((a.X+b.X)/2,(a.Y+b.Y)/2),q)<9) { markPoint=i; markNew=true; break; }
        }
        if (markPoint<0 && (zone?GridHit(q)!=gmPicked:MarkHit(q)!=m)) return false; if (zone) { zoneHeld=gmPicked; zoneStamp=GridStampNow(); }
        markHeld=m; markBefore=m.Points.Select(p => p.ToArray()).ToList(); markFrom=q; markMoved=false; down=focus=hot=""; Capture=true; return true;
    }
    void MarkDrag(PointF q) {
        if (!markMoved && GridDistance(q,markFrom)<4) return; markMoved=true; double x=gv.DX(q.X-markFrom.X,q.Y-markFrom.Y),z=gv.DZ(q.X-markFrom.X,q.Y-markFrom.Y);
        Func<double,double> tidy=v => Math.Round(Math.Max(-9999999,Math.Min(9999999,v)),1); var now=markBefore.Select(p => p.ToArray()).ToList();
        if (markPoint<0) foreach (var p in now) { p[0]=tidy(p[0]+x); p[1]=tidy(p[1]+z); }
        else if (markNew) now.Insert(markPoint,new[]{tidy(gv.WX(GridRect,q)),tidy(gv.WZ(GridRect,q))});
        else { now[markPoint][0]=tidy(now[markPoint][0]+x); now[markPoint][1]=tidy(now[markPoint][1]+z); }
        markHeld.Points=now; Invalidate();
    }
    void MarkUp() {
        var m=markHeld; markHeld=null; Capture=false; var place=zoneHeld; zoneHeld=null; if (m==null || !markMoved) { Invalidate(); return; }
        if (place!=null) { var corners=m.Points; Safe(() => GridCommit(zoneStamp,place,() => place.Shape(corners))); return; }
        var now=m.Points; m.Points=markBefore; MarkEdit(() => m.Points=now); if (!Marks.Of(gmSite).Contains(m)) markPicked=null; Invalidate();
    }
    void MarkRemove() { var m=markPicked; if (m==null || !GridAllowed) return; MarkEdit(() => { Marks.All[gmSite].Remove(m); markPicked=null; }); }
    bool DrawKey(Keys k) {
        Keys key=k & Keys.KeyCode;
        if (key==Keys.Escape) { if (markHeld!=null) { markHeld.Points=markBefore; markHeld=null; zoneHeld=null; } else if (drawKind!="") { drawKind=""; sketch.Clear(); } else if (markPicked!=null) markPicked=null; else gmDrawing=false; Invalidate(); return true; }
        if (drawKind!="" && (key==Keys.Back || k==(Keys.Control|Keys.Z))) { if (sketch.Count>0) sketch.RemoveAt(sketch.Count-1); Invalidate(); return true; }
        if (drawKind!="" && key==Keys.Enter) { DrawFinish(); return true; }
        if (key==Keys.Delete && markPicked!=null && markHeld==null) { MarkRemove(); return true; }
        return false;
    }
    void DrawMarks(RectangleF r,List<GridLabel> labels,List<RectangleF> reserved) {
        var over=gmDrag==null && markHeld==null && drawKind=="" ? MarkHit(gmPoint) : null; Func<double,double,PointF> on=(x,z) => gv.Screen(r,x,z);
        foreach (var m in Marks.Of(gmSite).OrderBy(m => m==markPicked).ThenBy(m => m.Kind=="marker"?2:m.Area?0:1)) {
            var ink=MarkInk(m); g.Own(own => Marks.Paint(own,m,on,gv.Scale,ink,m==markPicked || m==over)); PointF at;
            if (m.Kind=="marker") { at=MarkAt(m.Points[0]); if (!r.Contains(at)) continue; Flag(at,ink,m==markPicked || m==over); reserved.Add(new RectangleF(at.X-10,at.Y-26,22,30)); }
            else if (m.Area) at=new PointF(m.Points.Average(p => MarkAt(p).X),m.Points.Average(p => MarkAt(p).Y)); else { var a=MarkAt(m.Points[(m.Points.Count-1)/2]); var b=MarkAt(m.Points[(m.Points.Count-1)/2+1]); at=new PointF((a.X+b.X)/2,(a.Y+b.Y)/2); }
            if (r.Contains(at) && m.Name!="" && (gm.Names && gv.Scale>=.12 || m==over)) labels.Add(new GridLabel {At=at,Name=m.Name,Hover=m==over});
        }
        if (markPicked!=null && gmDrawing && drawKind=="" && GridAllowed) {
            var p=markPicked.Points.Select(MarkAt).ToArray();
            if (markPicked.Kind!="marker") for (int i=1;i<p.Length+(markPicked.Area?1:0);i++) { var a=p[i-1]; var b=p[i%p.Length]; if (GridDistance(a,b)>44) GridDot((a.X+b.X)/2,(a.Y+b.Y)/2,4.5f,Grey); }
            foreach (var q in p) GridDot(q.X,q.Y,7,White);
        }
    }
    void DrawSketch(RectangleF r) {
        if (drawKind!="" && sketch.Count>0) {
            var ink=drawKind==Marks.Zone?Yellow:ColorTranslator.FromHtml(Marks.Row(drawKind)[2]); var l=sketch.Select(MarkAt).ToList(); if (r.Contains(gmPoint) && !GridBar(gmPoint)) l.Add(gmPoint);
            if (l.Count>1) using (var p=new Pen(ink,3) { DashPattern=new[]{3f,2f} }) { g.DrawLines(p,l.ToArray()); if (Marks.IsArea(drawKind) && l.Count>2) using (var thin=new Pen(Color.FromArgb(120,ink),2)) g.DrawLine(thin,l[l.Count-1],l[0]); }
            foreach (var s in sketch) { var q=MarkAt(s); GridDot(q.X,q.Y,6,White); }
        }
        }
    void Flag(PointF at,Color ink,bool big) {
        using (var b=new SolidBrush(ink)) using (var p=new Pen(big?White:Dark,big?2.5f:1.5f)) { Rule(at.X,at.Y,at.X,at.Y-24,Dark,4); Rule(at.X,at.Y,at.X,at.Y-24,White,2); var f=new[]{new PointF(at.X,at.Y-26),new PointF(at.X+18,at.Y-20),new PointF(at.X,at.Y-13)}; g.FillPolygon(b,f); g.DrawPolygon(p,f); }
        GridDot(at.X,at.Y,4,ink);
    }
    static string Metres(double v) { return v.ToString("#,0",System.Globalization.CultureInfo.InvariantCulture); }
    void DrawPanel() {
        Box(1157,286,396,644,16,Panel_,Edge); T("DRAW",head,21,White,1176,318,0,225); Hollow("draw close","CLOSE",1411,297,123,43,15,() => { DrawStop(); gmDrawing=false; Invalidate(); });
        var m=markPicked;
        if (m!=null && drawKind=="") {
            N(m.Name,bold,20,White,1176,368,352); T(Marks.Row(m.Kind)[1],bold,15,Grey,1176,396,0,200);
            T(m.Kind=="marker"?GridPosition(GravelView.Metres(m.Points[0][0]),GravelView.Metres(m.Points[0][1])):m.Area?Lang.Fill("{0} m² inside",Metres(Marks.Ground(m))):Lang.Fill("{0} m long",Metres(Marks.Long(m))),bold,15,Yellow,1533,396,2,200);
            Hollow("draw rename","RENAME",1176,418,357,44,15,() => AskLine("Rename this drawing","Only you see it, on this map.",m.Name,"RENAME",s => { string name=Places.Tidy(s); if (name=="") throw new Oops("Give it a name, so that you know what it is."); GridGuard(GridStampNow()); string was=Marks.Copy(gmSite); m.Name=name; MarkCommit(was); },false,Places.NameMost),GridAllowed);
            for (int i=0;i<Marks.Colours.Length;i++) { string c=Marks.Colours[i]; float x=1178+52*i; string ink="draw ink "+i; Box(x,484,34,34,6,ColorTranslator.FromHtml(c),Hot(ink)?White:Edge,Hot(ink)?2.6f:1.5f); Spot_(ink,x,484,34,34,() => { if (GridAllowed) MarkEdit(() => m.Colour=c); }); if ((m.Colour!=""?m.Colour:Marks.Row(m.Kind)[2])==c) Box(x-4,480,42,42,6,null,White,2); }
            if (m.Kind=="road" || m.Kind=="line") { T("Width",bold,17,White,1176,560,0,130); Step("draw less",false,1310,560,m.Width>1 && GridAllowed,() => MarkEdit(() => m.Width--)); T(m.Width+" m",bold,17,White,1419,560,1); Step("draw more",true,1490,560,m.Width<60 && GridAllowed,() => MarkEdit(() => m.Width++)); }
            Words(m.Kind=="marker"?"Drag it to move it.":"Drag a white point to move it, or a small grey one to add a point there. Drag the drawing to move all of it.",text,16.5f,Grey,1176,596,357);
            Hollow("draw remove","REMOVE",1176,694,357,46,15,MarkRemove,GridAllowed); Hollow("draw another","DRAW ANOTHER",1176,752,357,46,15,() => { markPicked=null; Invalidate(); });
            if (m.Area) Solid("draw zone","MAKE THIS A ZONE",1176,820,357,48,16,() => ZoneFrom(m),GridAllowed); return;
        }
        for (int i=0;i<Marks.Kinds.Length;i++) {
            var k=Marks.Kinds[i]; float x=1176+182*(i%2),y=350+54*(i/2); Tab("draw "+k[0],k[1],x,y,175,46,drawKind==k[0],() => { if (drawKind==k[0]) { drawKind=""; sketch.Clear(); Invalidate(); } else DrawBegin(k[0]); }); using (var b=new SolidBrush(ColorTranslator.FromHtml(k[2]))) g.FillRectangle(b,x+4,y+8,5,30);
        }
        if (drawKind!="") {
            bool dot=drawKind=="marker"; T(dot?"Click the spot.":sketch.Count==0?"Click where it starts.":Lang.Fill("{0} points",sketch.Count),bold,18,Yellow,1176,592,0,357);
            Words(dot?"Then give it a name. Esc calls it off.":"Click for each corner. Click the last one again to finish, or press Enter. Backspace takes the last point away. You can still drag and scroll the map.",text,16.5f,White,1176,612,357);
            if (!dot) { Solid("draw finish","FINISH",1176,718,175,46,16,DrawFinish,sketch.Count>=Marks.Least(drawKind)); Hollow("draw back","LAST POINT AWAY",1358,718,175,46,13,() => { sketch.RemoveAt(sketch.Count-1); Invalidate(); },sketch.Count>0); }
            return;
        }
        Words(!GridAllowed?(gm.Locked?"Unlock zones in Map Options to edit.":"View only"):"Pick what to draw, or click a drawing on the map to change it.",text,17,GridAllowed?White:Yellow,1176,584,357);
        T(Lang.Fill("{0} drawings on this site",Marks.Of(gmSite).Count),text,16.5f,Grey,1176,664,0,357);
        Words("Drawings are your plan. They change nothing in the game. Only zones decide what guests may spawn.",text,16.5f,Grey,1176,690,357);
        if (Marks.Damaged) Words("The file with your drawings was damaged. A copy of it was kept.",text,16.5f,Orange,1176,800,357);
    }
}
