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
            using (var small=GravelPhoto.Decode(bytes,true)) RunTests.Ok("Downscale local",small.Width==4096 && small.Height==64);
            bool rejected=false;
            try { using (GravelPhoto.Decode(bytes)) { } } catch (InvalidDataException) { rejected=true; }
            RunTests.Ok("Keep exchange cap",rejected);
        }
        bool bad=false;
        try { using (GravelPhoto.Decode(new byte[128])) { } } catch (InvalidDataException) { bad=true; }
        RunTests.Ok("Reject other formats",bad);
        RunTests.Ok("Fit thresholds",new MapFit { Worst=5 }.Verdict=="good" && new MapFit { Worst=15 }.Verdict=="rough" && new MapFit { Worst=16 }.Verdict=="wrong");
    }
}
