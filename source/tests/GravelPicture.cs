using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

static class GravelPictureTests {
    static void Check(double[] p) {
        var pins=new List<MapPin> {
            new MapPin {PX=p[0],PY=p[1],X=60,Z=60},
            new MapPin {PX=p[2],PY=p[3],X=470,Z=90},
            new MapPin {PX=p[4],PY=p[5],X=120,Z=300}
        };
        string why; var f=MapFit.From(pins,out why);
        RunTests.Ok("Fourth landmark within 2 m", f!=null && f.Off(new MapPin {PX=p[6],PY=p[7],X=420,Z=330})<2);
        pins.RemoveAt(2);
        RunTests.Ok("Removed third pin",MapFit.From(pins,out why)==null);
    }
    public static void Run() {
        Check(new double[]{250,200,1275,275,400,800,1150,875});
        Check(new[]{283.8,419.3,1052.3,127.2,595.4,803.7,1164.6,604.5});
        Check(new[]{499.1,832.5,1362.0,532.3,489.9,282.8,1116.6,45.9});
        using (var pic=new Bitmap(64,32))
        using (var copy=GravelPhoto.Decode(GravelPhoto.Clean(pic)))
            RunTests.Ok("Picture size",copy.Width==64 && copy.Height==32);
        using (var wide=new Bitmap(5120,80)) {
            var bytes=GravelPhoto.Clean(wide);
            using (var small=GravelPhoto.Decode(bytes,true)) RunTests.Ok("A big picture keeps its pixels",small.Width==5120 && small.Height==80);
            using (var small=GravelPhoto.Decode(bytes,true,GravelPhoto.Shared)) RunTests.Ok("Smaller for sharing",small.Width==4096 && small.Height==64);
            bool rejected=false;
            try { using (GravelPhoto.Decode(bytes)) { } } catch (InvalidDataException) { rejected=true; }
            RunTests.Ok("Keep exchange cap",rejected);
        }
        // where a picture lies is kept, and is the same place again
        var laid=new GravelPhoto(); var from=new MapFit {Scale=.37,Turn=1.1,Mirrored=true,X0=-820,Z0=455}; laid.Lay(from,3000,2000);
        var back=new GravelPhoto {CX=laid.CX,CZ=laid.CZ,Size=laid.Size,Turn=laid.Turn,Mirrored=laid.Mirrored}.Fit(3000,2000); double ax,az,bx,bz; from.ToGame(2800,150,out ax,out az); back.ToGame(2800,150,out bx,out bz);
        RunTests.Ok("A picture lies where it lay",Math.Abs(ax-bx)<.001 && Math.Abs(az-bz)<.001); double qx,qy; back.ToPicture(bx,bz,out qx,out qy); RunTests.Ok("...and back again",Math.Abs(qx-2800)<.01 && Math.Abs(qy-150)<.01);
        RunTests.Ok("No place yet",new GravelPhoto().Fit(100,100)==null && new GravelPhoto {Size=double.NaN}.Fit(9,9)==null);
        // a photo that is too big as PNG is kept as JPG, not refused
        using (var noise=new Bitmap(3600,3600,System.Drawing.Imaging.PixelFormat.Format24bppRgb)) {
            var d=noise.LockBits(new Rectangle(0,0,3600,3600),System.Drawing.Imaging.ImageLockMode.WriteOnly,noise.PixelFormat); var rows=new byte[d.Stride*3600]; new Random(5).NextBytes(rows); System.Runtime.InteropServices.Marshal.Copy(rows,0,d.Scan0,rows.Length); noise.UnlockBits(d);
            var kept=GravelPhoto.Clean(noise); RunTests.Ok("A heavy photo is kept as JPG",kept.Length<=GravelPhoto.MaxBytes && kept[0]==255); using (var again=GravelPhoto.Decode(kept,true)) RunTests.Ok("...and opens",again.Width==3600);
        }
        string dir=Path.Combine(Path.GetTempPath(),"pg-kinds-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        Func<string,byte[],string> kind=(n,b) => { string p=Path.Combine(dir,n); File.WriteAllBytes(p,b); return Window.MapKind(p); };
        RunTests.Ok("What a file is, whatever it is called",kind("a.gravelmap",new byte[]{137,80,78,71})=="picture" && kind("b.txt",new byte[]{255,216,255,224})=="picture" && kind("c.png",new byte[]{80,75,3,4})=="map" && kind("d.save",new byte[]{1,2,3,4,5})=="" && kind("e.jpg",new byte[]{1})=="");
        Directory.Delete(dir,true);
        bool bad=false;
        try { using (GravelPhoto.Decode(new byte[128])) { } } catch (InvalidDataException) { bad=true; }
        RunTests.Ok("Reject other formats",bad);
        RunTests.Ok("Fit thresholds",new MapFit { Worst=5 }.Verdict=="good" && new MapFit { Worst=15 }.Verdict=="rough" && new MapFit { Worst=16 }.Verdict=="wrong");
    }
}
