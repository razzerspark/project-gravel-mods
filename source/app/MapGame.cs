// The map on the host's screen inside the game. The app draws picture, zones and drawings into one small sheet, map.bin in the folder of
// Host Tools, and the mod paints it with everybody on it. It belongs to one start of the game, so an old site can never show up.
// Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class GameMap {
    public const int Most=1024;
    static string File_ { get { return Path.Combine(Core.ModDir("host_tools"),"map.bin"); } }
    public class Sheet { public int W,H; public double X,Z,Step; }
    // a sheet around all of it, at least half a metre for each point, with some room at the edges
    public static Sheet Around(double x0,double x1,double z0,double z1) {
        double room=Math.Max(30,.04*Math.Max(x1-x0,z1-z0)); x0-=room; x1+=room; z0-=room; z1+=room; double step=Math.Max(.5,Math.Max(x1-x0,z1-z0)/(Most-1));
        return new Sheet { X=x0,Z=z0,Step=step,W=Math.Max(2,Math.Min(Most,(int)Math.Ceiling((x1-x0)/step)+1)),H=Math.Max(2,Math.Min(Most,(int)Math.Ceiling((z1-z0)/step)+1)) };
    }
    public static byte[] Pack(Bitmap b,Sheet s,ulong run) {
        var m=new MemoryStream(); var w=new BinaryWriter(m); w.Write(Encoding.ASCII.GetBytes("PGMAP01\n")); w.Write(run); w.Write(s.W); w.Write(s.H); w.Write(s.X); w.Write(s.Z); w.Write(s.Step);
        var d=b.LockBits(new Rectangle(0,0,s.W,s.H),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
        try {
            var row=new byte[Math.Abs(d.Stride)]; var to=new byte[s.W*2];
            for (int y=0;y<s.H;y++) { System.Runtime.InteropServices.Marshal.Copy(new IntPtr(d.Scan0.ToInt64()+(long)y*d.Stride),row,0,row.Length); for (int x=0;x<s.W;x++) { int c=(row[3*x+2]>>3)<<11 | (row[3*x+1]>>2)<<5 | row[3*x]>>3; to[2*x]=(byte)c; to[2*x+1]=(byte)(c>>8); } w.Write(to); }
        } finally { b.UnlockBits(d); }
        w.Write(Encoding.ASCII.GetBytes("PGEND\n\n\n")); return m.ToArray();
    }
    public static void Put(byte[] all) { string f=File_,part=f+".new"; File.WriteAllBytes(part,all); File.Copy(part,f,true); File.Delete(part); }
    public static void Clear() { try { File.Delete(File_); } catch { } }
    public static Color Ink(string zone) { return zone=="green"?Color.FromArgb(87,196,106):zone=="blue"?Color.FromArgb(77,163,255):zone=="orange"?Color.FromArgb(240,138,60):zone=="red"?Color.FromArgb(232,85,62):Color.FromArgb(255,186,0); }

    // everything it needs is handed in, because this runs beside the app
    public static Bitmap Draw(Sheet s,Bitmap picture,MapFit fit,int light,List<Place> zones,List<MapMark> marks) {
        var b=new Bitmap(s.W,s.H,PixelFormat.Format24bppRgb);
        try {
            using (var g=Graphics.FromImage(b)) {
                Func<double,double,PointF> on=(x,z) => new PointF((float)((x-s.X)/s.Step+.5),(float)((z-s.Z)/s.Step+.5)); g.Clear(Color.FromArgb(24,26,31));
                using (var p=new Pen(Color.FromArgb(46,49,57),1)) { for (double x=Math.Ceiling(s.X/50)*50;x<s.X+s.W*s.Step;x+=50) { float a=on(x,0).X; g.DrawLine(p,a,0,a,s.H); } for (double z=Math.Ceiling(s.Z/50)*50;z<s.Z+s.H*s.Step;z+=50) { float a=on(0,z).Y; g.DrawLine(p,0,a,s.W,a); } }
                g.SmoothingMode=SmoothingMode.AntiAlias;
                if (picture!=null && fit!=null) {
                    var smaller=Window.Halves(picture); double ax,az,bx,bz,cx,cz; fit.ToGame(0,0,out ax,out az); fit.ToGame(picture.Width,0,out bx,out bz); fit.ToGame(0,picture.Height,out cx,out cz); var o=on(ax,az); var right=on(bx,bz); var low=on(cx,cz);
                    try { Window.Piece(g,picture,smaller,o,right,low,new RectangleF(0,0,s.W,s.H)); } finally { foreach (var h in smaller) h.Dispose(); }
                    if (light<100) using (var dark=new SolidBrush(Color.FromArgb((100-light)*255/100,16,17,20))) g.FillPolygon(dark,new[]{o,right,new PointF(right.X+low.X-o.X,right.Y+low.Y-o.Y),low});
                }
                foreach (var m in marks.Where(m => m.Area)) Marks.Paint(g,m,on,1/s.Step,ColorTranslator.FromHtml(m.Colour!=""?m.Colour:Marks.Row(m.Kind)[2]),false);
                foreach (var m in marks.Where(m => !m.Area)) Marks.Paint(g,m,on,1/s.Step,ColorTranslator.FromHtml(m.Colour!=""?m.Colour:Marks.Row(m.Kind)[2]),false);
                foreach (var z in zones) { if (z.Shaped) { var l=z.Points.Select(p => on(p[0],p[1])).ToArray(); var k=Ink(Places.ColourOf(z)); using (var f=new SolidBrush(Color.FromArgb(55,k))) g.FillPolygon(f,l); using (var p=new Pen(k,2) { LineJoin=LineJoin.Round }) g.DrawPolygon(p,l); continue; } var q=on(z.X,z.Z); float r=(float)(z.R/s.Step); var c=Ink(Places.ColourOf(z)); using (var f=new SolidBrush(Color.FromArgb(55,c))) g.FillEllipse(f,q.X-r,q.Y-r,2*r,2*r); using (var p=new Pen(c,2)) g.DrawEllipse(p,q.X-r,q.Y-r,2*r,2*r); }
                foreach (var m in marks.Where(m => m.Kind=="marker")) { var q=on(m.Points[0][0],m.Points[0][1]); using (var p=new Pen(Color.FromArgb(16,17,20),2)) using (var f=new SolidBrush(ColorTranslator.FromHtml(m.Colour!=""?m.Colour:"#FFBA00"))) { var l=new[]{new PointF(q.X,q.Y-6),new PointF(q.X+6,q.Y),new PointF(q.X,q.Y+6),new PointF(q.X-6,q.Y)}; g.FillPolygon(f,l); g.DrawPolygon(p,l); } }
            }
            return b;
        } catch { b.Dispose(); throw; }
    }
}
partial class Window {
    bool gmGame,baking; string baked="",bakeWhy=""; DateTime bakeAt=DateTime.MinValue;
    static readonly string[][] Corners={new[]{"TOP LEFT","0 0"},new[]{"TOP RIGHT","100 0"},new[]{"LEFT","0 50"},new[]{"RIGHT","100 50"},new[]{"BOTTOM LEFT","0 100"},new[]{"BOTTOM RIGHT","100 100"}};
    static readonly int[] MapWide={100,150,200,300,400,600,800,1000,1500,2000,3000,5000}, MapBig={50,75,100,125,150,175,200,250}, MapClear={0,15,30,45,60,80};
    // Once a second or so while you host: only when something changed, and never while the last one is still being made.
    void BakeGameMap() {
        if (baking || DateTime.UtcNow<bakeAt || game==null || game.State=="guest" || Older("1.12") || !Core.On(Core.GetIni("host_tools","map") ?? "false")) return; bakeAt=DateTime.UtcNow.AddSeconds(1);
        string site=Core.SiteName(true); ulong run; if (!GridKnown(site) || !ulong.TryParse(game.Run,out run)) { if (baked!="") { GameMap.Clear(); baked=""; } return; }
        if (gm==null) { Marks.Load(); gm=GravelMaps.Read(); }
        if (!GridActive) MapItself(site,false);
        var zones=Places.All.Where(p => p.Site==site && p.On).ToList(); GravelPhoto one; gm.Photos.TryGetValue(site,out one); if (one!=null && (!one.Checked || !(one.Size>0))) one=null;      // not lined up: it would show the wrong place
        string now=string.Join("|",new[]{game.Run,site,one==null?"":one.Id+one.CX+","+one.CZ+","+one.Size+","+one.Turn+one.Mirrored,gm.Brightness+"",GravelUndo.Snapshot(site),Marks.Copy(site)}); if (now==baked) return;
        double x0=double.MaxValue,x1=double.MinValue,z0=x0,z1=x1; Action<double,double> add=(x,z) => { x0=Math.Min(x0,x); x1=Math.Max(x1,x); z0=Math.Min(z0,z); z1=Math.Max(z1,z); };
        foreach (var p in zones) { add(p.X-p.R,p.Z-p.R); add(p.X+p.R,p.Z+p.R); } foreach (var m in Marks.Of(site)) foreach (var q in m.Points) add(q[0],q[1]);
        if (x1<x0) foreach (var m in game.Machines) { add(m.X-200,m.Z-200); add(m.X+200,m.Z+200); }
        var marks=Files.Json().Deserialize<List<MapMark>>(Marks.Copy(site)); int light=gm.Brightness; baking=true;
        ThreadPool.QueueUserWorkItem(o => {
            string why="";
            try {
                Bitmap picture=null; MapFit fit=null;
                try {
                    if (one!=null) try { picture=GravelPhoto.Decode(GravelPhoto.Bytes(one.FileName()),true); fit=one.Fit(picture.Width,picture.Height); } catch { why="The picture could not be read, so the map in the game shows only zones and drawings."; }
                    if (fit!=null) foreach (var k in new[]{new[]{0,0},new[]{1,0},new[]{0,1},new[]{1,1}}) { double x,z; fit.ToGame(k[0]*picture.Width,k[1]*picture.Height,out x,out z); add(x,z); }
                    if (x1>=x0) { var s=GameMap.Around(x0,x1,z0,z1); using (var b=GameMap.Draw(s,picture,fit,light,zones,marks)) GameMap.Put(GameMap.Pack(b,s,run)); }
                } finally { if (picture!=null) picture.Dispose(); }
            } catch (Exception e) { why="The map for the game could not be made: "+e.Message; }
            try { BeginInvoke((Action)(() => { baking=false; baked=now; bakeWhy=why; if (GridActive) Invalidate(); })); } catch { baking=false; }
        });
    }
    void GamePanel() {
        Box(1157,286,396,644,16,Panel_,Edge); T("MAP IN THE GAME",head,21,White,1176,318,0,228); Hollow("game close","CLOSE",1411,297,123,43,15,() => { gmGame=false; Invalidate(); });
        if (Older("1.12")) { Words("This needs Host Tools 1.12. Install or update it on the Mods page, with Dirt Town closed.",text,17,Orange,1176,362,357); Solid("game mods","OPEN MODS",1176,440,357,46,16,() => Go("mods")); return; }
        bool on=Core.On(Core.GetIni(Tools,"map") ?? "false"); T("Show it while I host",bold,17,White,1176,378,0,280); Toggle("game on",on,1478,364,() => Rule_("map",on?"false":"true"));
        string place=Core.GetIni(Tools,"map place") ?? "0 50"; for (int i=0;i<6;i++) { var k=Corners[i]; Tab("game place "+i,k[0],1176+182*(i%2),404+50*(i/2),175,42,place==k[1],() => Rule_("map place",k[1])); }
        int wide=Ini_("map metres",300,50,5000),big=Ini_("map size",100,50,250),clear=Ini_("map see-through",0,0,80);
        GameStep("Shows","map metres",wide+" m",wide,MapWide,584); GameStep("Size","map size",big+"%",big,MapBig,632); GameStep("See-through","map see-through",clear+"%",clear,MapClear,680);
        string key=Core.GetIni(Tools,"map key") ?? "none"; bool wait=catching=="map key"; T("Key to show and hide it",text,17,White,1176,726,0,357); Box(1176,744,120,40,6,Dark,wait?Yellow:Edge,wait?2.4f:1.5f); T(wait?"Press a key":key=="none"?"None":key,bold,15,wait?Yellow:White,1236,764,1,112);
        Hollow("key map key","CHANGE",1306,744,118,40,14,() => { catching=wait?"":"map key"; keyNote=""; Invalidate(); }); Hollow("no map key","NONE",1434,744,99,40,14,() => Rule_("map key","none"),key!="none");
        if (keyNote!="") Words(keyNote,text,15.5f,Orange,1176,792,357);
        else Words(bakeWhy!=""?bakeWhy:photo!=null && !photo.Checked?"Line up your picture first. Until then the game shows only zones and drawings.":"Only you see it. It moves with you and does not turn. It follows your zones, drawings and picture within a few seconds, as long as this app is open.",text,16,bakeWhy!="" || photo!=null && !photo.Checked?Orange:Grey,1176,796,357);
    }
    void GameStep(string t,string set,string value,int now,int[] steps,float y) {
        int less=steps.LastOrDefault(z => z<now),more=steps.FirstOrDefault(z => z>now); T(t,bold,17,White,1176,y,0,150); Step("less "+set,false,1330,y,steps.Any(z => z<now),() => Rule_(set,less.ToString())); T(value,bold,17,White,1430,y,1,110); Step("more "+set,true,1490,y,more>0,() => Rule_(set,more.ToString()));
    }
}
