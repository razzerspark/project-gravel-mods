// The map that lines itself up, with a made-up site: hills, a save in the game's format and the picture a camera above it would take.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

static class MapGroundTests {
    const int X0=-64,Z0=-160,Wide=128,Deep=192; const double Eye=205;
    static readonly double[][] Spots={ new[]{-40.0,-130},new[]{40,-20.0},new[]{10,10.0},new[]{-50,20.0},new[]{50,-140.0} };      // red dots, x and z
    static double High(double x,double z) { return 14*Math.Sin((x+20)/31)+11*Math.Cos((z-15)/37)+(x-X0)*.09-(z-Z0)*.05; }
    static byte[] Block(int bx,int bz,int kind,bool bad) {
        var plain=new byte[kind==1?32768:36864];
        for (int z=0;z<32;z++) for (int x=0;x<32;x++) {
            float h=(float)High(bx*8+(x+.5)/4,bz*8+(z+.5)/4); var l=new[]{h-83.5f,0,0,0,80f,2f,1f,.5f}; if (bad) l[0]=float.NaN; for (int i=0;i<8;i++) Buffer.BlockCopy(BitConverter.GetBytes(l[i]),0,plain,(z*32+x)*32+4*i,4);
        }
        var m=new MemoryStream(); m.WriteByte(0x78); m.WriteByte(1); using (var d=new DeflateStream(m,CompressionLevel.Fastest,true)) d.Write(plain,0,plain.Length);
        uint a=1,b=0; foreach (byte v in plain) { a=(a+v)%65521; b=(b+a)%65521; } uint s=b<<16|a; foreach (int r in new[]{24,16,8,0}) m.WriteByte((byte)(s>>r)); var zip=m.ToArray();
        var o=new MemoryStream(); var w=new BinaryWriter(o); w.Write(bx); w.Write(bz); w.Write((byte)kind); w.Write((short)0); w.Write(zip.Length); w.Write(plain.Length); w.Write(zip); return o.ToArray();
    }
    static byte[] Save(int version=41,int more=0,Func<int,int,bool> leave=null,bool bad=false) {
        var l=new List<byte[]>(); for (int z=Z0/8;z<(Z0+Deep)/8;z++) for (int x=X0/8;x<(X0+Wide)/8;x++) if (leave==null || !leave(x,z)) l.Add(Block(x,z,(x+z&3)==0?2:1,bad && x==0 && z==0));
        var o=new MemoryStream(); var w=new BinaryWriter(o); w.Write(Encoding.ASCII.GetBytes("DIGSAVEG")); w.Write(version); w.Write(new byte[40]); w.Write(Encoding.ASCII.GetBytes("sites/made_up/made_up.toml")); w.Write(l.Count+more);
        int n=0; foreach (var b in l) { w.Write(b); w.Write((byte)120); w.Write((byte)1); w.Write(new byte[n++%7*13]); }      // things of any length between them, one that looks like a block
        w.Write(new byte[50]); return o.ToArray();
    }
    static Bitmap Photo(bool turned=false,double wave=1) {
        const int w=960,h=540; double f=270/Math.Tan(27.5*Math.PI/180); var b=new Bitmap(w,h,PixelFormat.Format24bppRgb); var d=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,b.PixelFormat); var row=new byte[d.Stride];
        for (int y=0;y<h;y++) {
            for (int x=0;x<w;x++) {
                double u=(x+.5-480)/f,v=(270-y-.5)/f,t=0,px=0,pz=0; if (turned) { u=-u; v=-v; } for (int i=0;i<40;i++) { pz=Z0+Deep/2.0+u*(Eye-t); px=X0+Wide/2.0+v*(Eye-t); t=.5*t+.5*wave*High(Math.Max(X0,Math.Min(X0+Wide,px)),Math.Max(Z0,Math.Min(Z0+Deep,pz))); }
                bool land=px>=X0 && px<X0+Wide && pz>=Z0 && pz<Z0+Deep; int grey=165+y/30; var c=!land?Color.FromArgb(grey,grey,grey+4):Spots.Any(s => (s[0]-px)*(s[0]-px)+(s[1]-pz)*(s[1]-pz)<4)?Color.FromArgb(250,20,20):Color.FromArgb(60,120+((int)Math.Floor(px/8)+(int)Math.Floor(pz/8)&1)*30,50); row[3*x]=c.B; row[3*x+1]=c.G; row[3*x+2]=c.R;
            }
            System.Runtime.InteropServices.Marshal.Copy(row,0,new IntPtr(d.Scan0.ToInt64()+(long)y*d.Stride),row.Length);
        }
        b.UnlockBits(d); return b;
    }
    static string Refuses(Action a) { try { a(); return ""; } catch (NoGround e) { return e.Message; } }
    static string Reads(byte[] b) { return Refuses(() => SiteGround.Read(new MemoryStream(b),Wide,Deep)); }
    public static void Run(string temp) {
        var good=Save(); var ground=SiteGround.Read(new MemoryStream(good),Wide,Deep); double worst=0; for (int z=Z0+3;z<Z0+Deep-3;z+=5) for (int x=X0+3;x<X0+Wide-3;x+=5) worst=Math.Max(worst,Math.Abs(ground.Height(x,z)-High(x,z)));
        RunTests.Ok("The save says where the site is and how high",ground.X0==X0 && ground.Z0==Z0 && worst<.1 && ground.Known.All(k => k));
        using (var photo=Photo()) {
            var view=GroundView.Find(ground,photo); RunTests.Ok("Where the camera hung",Math.Abs(view.Eye-Eye)<2);
            MapFit fit; using (var flat=view.Flat(out fit)) {
                double off=0; foreach (var s in Spots) { double u,v,sx=0,sy=0,n=0; fit.ToPicture(s[0],s[1],out u,out v); for (int y=Math.Max(0,(int)v-14);y<Math.Min(flat.Height,v+14);y++) for (int x=Math.Max(0,(int)u-14);x<Math.Min(flat.Width,u+14);x++) { var c=flat.GetPixel(x,y); if (c.R>190 && c.G<80) { sx+=x+.5; sy+=y+.5; n++; } } double a,b; fit.ToGame(sx/n,sy/n,out a,out b); off=Math.Max(off,n<4?99:Math.Sqrt((a-s[0])*(a-s[0])+(b-s[1])*(b-s[1]))); }
                RunTests.Ok("Every spot lies where it is in the game (off "+off.ToString("0.0")+" m)",off<1.5);
                var kept=new GravelPhoto(); kept.Lay(fit,flat.Width,flat.Height); double px,py,qx,qy; fit.ToPicture(20,-50,out px,out py); kept.Fit(flat.Width,flat.Height).ToPicture(20,-50,out qx,out qy); RunTests.Ok("...also after it was kept",Math.Abs(px-qx)<.01 && Math.Abs(py-qy)<.01);
            }
            // half of the site was never touched, so it is not in the save
            var holes=SiteGround.Read(new MemoryStream(Save(41,0,(x,z) => (x*7+z*5&3)<2 && x>X0/8 && x<(X0+Wide)/8-1 && z>Z0/8 && z<(Z0+Deep)/8-1)),Wide,Deep); worst=0; for (int z=Z0+3;z<Z0+Deep-3;z+=5) for (int x=X0+3;x<X0+Wide-3;x+=5) worst=Math.Max(worst,Math.Abs(holes.Height(x,z)-High(x,z)));
            RunTests.Ok("Ground that is not in the save",holes.Known.Any(k => !k) && worst<4 && Math.Abs(GroundView.Find(holes,photo).Eye-Eye)<2);
        }
        using (var turned=Photo(true)) RunTests.Ok("A turned picture is refused",Refuses(() => GroundView.Find(ground,turned))==SiteGround.Poor);
        using (var other=Photo(false,-1.6)) RunTests.Ok("A picture of other ground is refused",Refuses(() => GroundView.Find(ground,other))==SiteGround.Poor);
        using (var plain=new Bitmap(960,540,PixelFormat.Format24bppRgb)) RunTests.Ok("A black picture is refused",Refuses(() => GroundView.Find(ground,plain))==SiteGround.Poor);
        RunTests.Ok("A save of a newer game",Reads(Save(42))==SiteGround.Changed); RunTests.Ok("Blocks are missing",Reads(Save(41,1))==SiteGround.Broken); RunTests.Ok("Half a save",Reads(good.Take(good.Length/2).ToArray())==SiteGround.Broken);
        RunTests.Ok("Not a save",Reads(new byte[500])==SiteGround.Broken); RunTests.Ok("Heights that are none",Reads(Save(41,0,null,true))==SiteGround.Changed); RunTests.Ok("An edge that nobody knows",Reads(Save(41,0,(x,z) => x==X0/8))==SiteGround.Poor);

        string folder=Path.Combine(temp,"ground-"+Guid.NewGuid().ToString("N")),saves=Path.Combine(Path.Combine(folder,"1"),"saves"); Directory.CreateDirectory(saves); string save=Path.Combine(saves,"made_up.save"),jpg=Path.Combine(saves,"made_up.jpg");
        string size="ground probe (init): the kernel's uniforms match: nx "+Wide*4+" editCount 0 cellSize 0.250 blockCells 32 blocksX 16\r\nground scan (init): 0 of "+Wide*Deep*16+" cells non-finite\r\n",
            log="site 'start' loaded in 5 ms: x\r\n"+size+"save: loaded at tick 7, 1 of 1 record(s), on foot, from C:\\Users\\somebody\\Dirt Town\\1/saves/made_up.save\r\nsite 'Made up' loaded in 9 ms: x\r\n";
        var from=GroundSource.Find(log,"Made up",folder); RunTests.Ok("The log says which save",from!=null && from.Save==save && from.Picture==jpg && from.Wide==Wide && from.Deep==Deep);
        RunTests.Ok("Saved under another name since",Path.GetFileName(GroundSource.Find(log+"save: wrote C:\\Dirt Town\\1/saves/made_up.2.save at tick 9, 1 machine(s)\r\n","Made up",folder).Save)=="made_up.2.save");
        RunTests.Ok("Another site, or no save",GroundSource.Find(log,"Other",folder)==null && GroundSource.Find("","Made up",folder)==null && GroundSource.Find(log.Replace("save: loaded","x"),"Made up",folder)==null);
        RunTests.Ok("Never out of the folder of saves",GroundSource.Find(log.Replace("1/saves/made_up.save","../made_up.save"),"Made up",folder)==null); RunTests.Ok("Other cells than we know",Refuses(() => GroundSource.Find(log.Replace("0.250","0.200"),"Made up",folder))==SiteGround.Changed);
        MapFit f2; double far; RunTests.Ok("No save there",Refuses(() => GroundView.Make(from,out f2,out far))==GroundSource.None);
        File.WriteAllBytes(save,good); RunTests.Ok("No picture there",Refuses(() => GroundView.Make(from,out f2,out far))==SiteGround.NoPicture);
        using (var photo=Photo()) photo.Save(jpg,ImageFormat.Jpeg); File.SetLastWriteTimeUtc(save,DateTime.UtcNow); File.SetLastWriteTimeUtc(jpg,DateTime.UtcNow); RunTests.Ok("Saved this second: wait",Refuses(() => GroundView.Make(from,out f2,out far))==SiteGround.Busy);
        var then=DateTime.UtcNow.AddMinutes(-3); File.SetLastWriteTimeUtc(save,then); File.SetLastWriteTimeUtc(jpg,then.AddMinutes(-9)); RunTests.Ok("A picture of an older save",Refuses(() => GroundView.Make(from,out f2,out far))==SiteGround.NoPicture);
        File.SetLastWriteTimeUtc(jpg,then); string stamp=from.Stamp(); var bytes=File.ReadAllBytes(jpg);
        using (new FileStream(save,FileMode.Open,FileAccess.ReadWrite,FileShare.ReadWrite)) using (var flat=GroundView.Make(from,out f2,out far)) RunTests.Ok("While the game has the save open",flat.Width==Deep*2 && flat.Height==Wide*2 && Math.Abs(f2.Scale-.5)<1e-9 && far<4);
        RunTests.Ok("The save and the picture are only read",from.Stamp()==stamp && File.ReadAllBytes(save).SequenceEqual(good) && File.ReadAllBytes(jpg).SequenceEqual(bytes));
        // what older versions of the app wrote: lined up by hand, so never touched by itself
        var old=Files.Json().Deserialize<GravelPhoto>("{\"Id\":\"a\",\"Ready\":true,\"CX\":5,\"Checked\":true,\"Hand\":true}"); RunTests.Ok("A map from before counts as lined up by hand",!old.Auto && old.Checked && old.CX==5);
        Directory.Delete(folder,true);
    }
}
