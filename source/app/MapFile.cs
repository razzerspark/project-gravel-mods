// Project Gravel v1 map interchange. Never extract a path from an archive.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Windows.Forms;

class GravelPackage : IDisposable {
    public string Site;
    public GravelPhoto Photo;
    public List<Place> Zones;
    public Bitmap Picture;
    public MapFit Fit;
    public bool Include;
    public const int JsonLimit=128*1024, FileLimit=26*1024*1024;
    public void Dispose() { if (Picture!=null) { Picture.Dispose(); Picture=null; } }
    static void Need(bool good) { if (!good) throw new InvalidDataException(); }
    static string Label(object raw) {
        var s=raw as string; string clean=Places.Tidy(s);
        Need(clean!="" && !clean.Contains("{") && !clean.Contains("}") && clean==s && !clean.Contains("/") && !clean.Contains("\\") && !clean.Contains("://")
            && !System.Text.RegularExpressions.Regex.IsMatch(clean,@"\d{17}"));
        return clean;
    }
    // what somebody called a zone, so that every version of the app takes it: "Loading / Tipping" goes along as "Loading - Tipping"
    static string Named(string name,string none) {
        string s=Places.Tidy(System.Text.RegularExpressions.Regex.Replace((name??"").Replace('/','-').Replace('\\','-').Replace('{','(').Replace('}',')'),@"\d{17,}","-")); return s=="" ? none : s;
    }
    static int Whole(object o,int min,int max) {
        Need(o is int && (int)o>=min && (int)o<=max); return (int)o;
    }
    static double Pixel(object o) {
        Need(o is int || o is decimal || o is double);
        double d=Convert.ToDouble(o); Need(d>=0 && d<4096); return d;
    }
    static object[] Row(object o,int length) {
        var a=o as object[]; Need(a!=null && a.Length==length); return a;
    }
    static byte[] ReadEntry(ZipArchiveEntry entry,int limit) {
        Need(entry.Length>0 && entry.Length<=limit && entry.CompressedLength<=FileLimit);
        using (var stream=entry.Open()) {
            var bytes=new byte[(int)entry.Length]; int offset=0;
            while (offset<bytes.Length) {
                int n=stream.Read(bytes,offset,bytes.Length-offset); Need(n>0); offset+=n;
            }
            Need(stream.ReadByte()==-1); return bytes;
        }
    }
    public static GravelPackage Read(Stream input) {
        Need(input.CanSeek && input.Length<=FileLimit && input.Length>22);
        // Ordinary two-entry archives only. Reject ZIP64, spanned files and comments.
        input.Position=input.Length-22;
        using (var reader=new BinaryReader(input,Encoding.UTF8,true)) {
            Need(reader.ReadUInt32()==0x06054b50 && reader.ReadUInt32()==0 && reader.ReadUInt16()==2 && reader.ReadUInt16()==2);
            long size=reader.ReadUInt32(),at=reader.ReadUInt32();
            Need(size<=512 && at+size==input.Length-22 && reader.ReadUInt16()==0);
        }
        input.Position=0;
        byte[] meta,bytes;
        using (var archive=new ZipArchive(input,ZipArchiveMode.Read,true)) {
            Need(archive.Entries.Count==2);
            var a=archive.GetEntry("map.json");
            var b=archive.GetEntry("picture.png") ?? archive.GetEntry("picture.jpg");
            Need(a!=null && b!=null);
            meta=ReadEntry(a,JsonLimit); bytes=ReadEntry(b,GravelPhoto.MaxBytes);
            Need((b.FullName=="picture.png" && bytes[0]==137) || (b.FullName=="picture.jpg" && bytes[0]==255));
        }
        var parser=Files.Json(); parser.MaxJsonLength=JsonLimit; parser.RecursionLimit=8;
        string json=new UTF8Encoding(false,true).GetString(meta);
        // Schema uses arrays only. No object keys, type hints or nested user records.
        Need(json.IndexOf('{')<0 && json.IndexOf('}')<0);
        var root=Row(parser.DeserializeObject(json),4);
        int format=Whole(root[0],1,2);
        var map=new GravelPackage {Site=Label(root[1]), Photo=new GravelPhoto {Ready=true}, Zones=new List<Place>(), Include=root[3]!=null};
        var pins=root[2] as object[]; Need(pins!=null && pins.Length>=3 && pins.Length<=8);
        foreach (var pin in pins) {
            var p=Row(pin,4);
            map.Photo.Pins.Add(new MapPin { PX=Pixel(p[0]),PY=Pixel(p[1]),X=Whole(p[2],-9999999,9999999),Z=Whole(p[3],-9999999,9999999) });
        }
        var zones=map.Include ? root[3] as object[] : new object[0]; Need(zones!=null && zones.Length<=60);
        foreach (var zone in zones) {
            var a=zone as object[]; Need(a!=null && (a.Length==9 || format==2 && a.Length==10));
            Need(a[4] is bool && a[5] is bool && a[6] is bool && a[7] is bool && a[8] is string);
            var p=new Place { Site=map.Site,Name=Label(a[0]),X=Whole(a[1],-9999999,9999999),Z=Whole(a[2],-9999999,9999999),
                R=Whole(a[3],5,a.Length==10?9999999:300),On=(bool)a[4],Free=(bool)a[5],Light=(bool)a[6],Keep=(bool)a[7],Colour=(string)a[8] };
            Need(!(p.Free && p.Light) && p.Colour==Places.ColourOf(p));
            if (a.Length==10) { var c=a[9] as object[]; Need(c!=null && c.Length%2==0 && c.Length>=6 && c.Length<=2*Place.MostCorners); var l=new List<double[]>(); for (int i=0;i<c.Length;i+=2) l.Add(new[]{Whole(c[i],-99999999,99999999)/10.0,Whole(c[i+1],-99999999,99999999)/10.0}); p.Shape(l); }
            map.Zones.Add(p);
        }
        string why; map.Fit=MapFit.From(map.Photo.Pins,out why);
        Need(map.Fit!=null && map.Fit.Verdict!="wrong" && map.Fit.Scale>0);
        map.Picture=GravelPhoto.Decode(bytes);
        if (!map.Photo.Valid(map.Picture.Width,map.Picture.Height)) { map.Dispose(); throw new InvalidDataException(); }
        return map;
    }
    static void Put(ZipArchive zip,string name,byte[] bytes) {
        var entry=zip.CreateEntry(name,CompressionLevel.Fastest);
        using (var output=entry.Open()) output.Write(bytes,0,bytes.Length);
    }
    public static byte[] Manifest(string site,GravelPhoto photo,IEnumerable<Place> zones) {
        var pins=photo.Pins.Select(p => new object[]{p.PX,p.PY,(int)p.X,(int)p.Z}).ToArray();
        var list=zones==null ? null : zones.Select(p => new object[]{Named(p.Name,"Zone"),p.X,p.Z,p.R,p.On,p.Free,p.Light,p.Keep,Places.ColourOf(p)}.Concat(p.Shaped?new object[]{p.Points.SelectMany(q => new object[]{(int)Math.Round(q[0]*10),(int)Math.Round(q[1]*10)}).ToArray()}:new object[0]).ToArray()).ToArray();
        return Encoding.UTF8.GetBytes(Files.Json().Serialize(new object[]{zones!=null && zones.Any(p => p.Shaped)?2:1,Named(site,"Site"),pins,list}));
    }
    public static void Export(string path,byte[] json,string source) {
        using (var picture=GravelPhoto.Decode(GravelPhoto.Bytes(source),true,GravelPhoto.Shared))      // no bigger than older versions of the app can read
        using (var data=new MemoryStream()) {
            using (var zip=new ZipArchive(data,ZipArchiveMode.Create,true)) {
                Put(zip,"map.json",json); byte[] clean=GravelPhoto.Clean(picture); Put(zip,clean[0]==137?"picture.png":"picture.jpg",clean);
            }
            data.Position=0;
            using (var check=Read(data)) { }
            string part=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.WriteAllBytes(part,data.ToArray());
                if (File.Exists(path)) File.Replace(part,path,null); else File.Move(part,path);
            } finally { if (File.Exists(part)) File.Delete(part); }
        }
    }
}

partial class Window {
    GravelPackage previewMap;
    GridStamp previewStamp;
    void EndPreview() {
        if (previewMap!=null) previewMap.Dispose();
        previewMap=null; previewStamp=null; Invalidate();
    }
    // Older versions know a picture by its landmarks only, so one that was lined up by hand gets four: near its corners.
    GravelPhoto ForShare() {
        int w=siteImage.Width,h=siteImage.Height; double k=Math.Min(1,Math.Min(GravelPhoto.Shared/(double)Math.Max(w,h),Math.Sqrt(40000000.0/((double)w*h)))); var one=new GravelPhoto { Id=photo.Id,Ready=true };
        foreach (var c in new[]{new[]{.02,.02},new[]{.98,.02},new[]{.02,.98},new[]{.98,.98}}) {      // whole metres, and the exact pixel that lies there
            double x,z,px,py; alignment.ToGame(c[0]*w,c[1]*h,out x,out z); x=Math.Round(x); z=Math.Round(z); alignment.ToPicture(x,z,out px,out py);
            one.Pins.Add(new MapPin { PX=Math.Max(0,Math.Min(w-1,px))*k,PY=Math.Max(0,Math.Min(h-1,py))*k,X=x,Z=z });
        }
        return one;
    }
    void ReadShared(string file) {
        {
            var stamp=GridStampNow(); int epoch=photoEpoch;
            imageWaiting=true;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate {
                GravelPackage parsed=null;
                try { using (var stream=File.OpenRead(file)) parsed=GravelPackage.Read(stream); } catch { }
                try {
                    Invoke((Action)delegate {
                        if (!GridActive || epoch!=photoEpoch) return;
                        imageWaiting=false;
                        if (parsed==null) { Ask("Hold on","This map file is damaged or unsupported. Nothing was changed.","OK",null); return; }
                        if (stamp.Site!=gmSite || stamp.Run!=gmRun || stamp.Live!=gmLive) return;
                        GridCancel(); previewStamp=stamp; previewMap=parsed; parsed=null;
                        Invalidate();
                    });
                } catch (InvalidOperationException) { }
                finally { if (parsed!=null) parsed.Dispose(); }
            });
        }
    }
    void SharePicture() {
        Ask("Share this map?","Include the zones and their names? Check the picture and names for private details first.",
            "WITH ZONES",() => WriteShared(true));
        ask.Also="PICTURE ONLY"; ask.DoAlso=() => WriteShared(false);
    }
    void WriteShared(bool zones) {
        if (photo==null || !photo.Ready || !FitOkay || busy) return;
        using (var dlg=new SaveFileDialog {Filter="Project Gravel|*.gravelmap",DefaultExt="gravelmap",AddExtension=true,FileName="site.gravelmap"}) {
            if (dlg.ShowDialog(this)!=DialogResult.OK) return;
            string path=dlg.FileName, source=photo.FileName();
            Safe(() => {
                var meta=GravelPackage.Manifest(gmSite,ForShare(),zones?Places.All.Where(p => p.Site==gmSite):null);
                Run("Saving map",report => {
                    try { GravelPackage.Export(path,meta,source); }
                    catch { throw new Oops("Could not save the map. Check the names, picture and folder."); }
                },() => Say("Map saved"));
            });
        }
    }
    void SharedPage() {
        var data=previewMap;
        Title("OPEN A MAP FILE",1370); Hollow("preview cancel","CANCEL",1390,175,163,46,16,EndPreview);
        N(gmSite,bold,20,White,267,247,1200);
        Box(267,286,874,644,0,Dark,Edge);
        var room=OnView(new RectangleF(267,286,874,644)); var bmp=data.Picture; float scaleImage=Math.Min(room.Width/bmp.Width,room.Height/bmp.Height);
        var rect=new RectangleF(room.X+room.Width/2-bmp.Width*scaleImage/2,room.Y+room.Height/2-bmp.Height*scaleImage/2,bmp.Width*scaleImage,bmp.Height*scaleImage);
        var saved=g.Save(); g.Plain(); g.DrawImage(bmp,rect);
        try {
            g.SetClip(rect);
            foreach (var zone in data.Zones) {
                if (zone.Shaped) { using (var pen=new Pen(Shade(zone.Colour),2)) g.DrawPolygon(pen,zone.Points.Select(c => { double u,v; data.Fit.ToPicture(c[0],c[1],out u,out v); return new PointF(rect.X+(float)u*scaleImage,rect.Y+(float)v*scaleImage); }).ToArray()); continue; }
                double px,py; data.Fit.ToPicture(zone.X,zone.Z,out px,out py);
                float x=rect.X+(float)px*scaleImage, y=rect.Y+(float)py*scaleImage;
                float radius=(float)Math.Min(4000,zone.R*scaleImage/data.Fit.Scale);
                if (!rect.IntersectsWith(new RectangleF(x-radius,y-radius,radius*2,radius*2))) continue;
                using (var pen=new Pen(Shade(zone.Colour),2)) g.DrawEllipse(pen,x-radius,y-radius,radius*2,radius*2);
            }
        } finally { g.Restore(saved); }
        Box(1157,286,396,644,16,Panel_,Edge);
        T("SITE IN FILE",head,18,Grey,1176,322,0,350);
        N(data.Site,bold,21,White,1176,362,353);
        int count=Places.All.Count(p => p.Site==gmSite);
        T(data.Zones.Count+" zones in this file",bold,17,White,1176,423,0,353);
        T(count+" zones on this site",text,17,Grey,1176,457,0,353);
        T(data.Fit.Verdict=="rough"?"Rough fit within "+Math.Ceiling(data.Fit.Worst)+" m":"Fits within "+Math.Ceiling(data.Fit.Worst)+" m",bold,17,data.Fit.Verdict=="rough"?Orange:Green,1176,498,0,350);
        T("This replaces the site picture.",text,17,White,1176,551,0,350);
        T("Undo restores the previous map.",text,17,White,1176,585,0,350);
        bool match=gmSite==data.Site;
        if (!match) T("Open the matching site first.",bold,16,Orange,1176,632,0,353);
        else if (data.Zones.Count+count>60) T("Adding would exceed 60 zones.",bold,16,Orange,1176,632,0,353);
        Solid("preview add",data.Include?"ADD TO MINE":"USE PICTURE",1176,666,353,48,16,() => ImportShared(false),match && data.Zones.Count+count<=60 && !busy);
        if (data.Include && data.Zones.Count>0) Hollow("preview replace","REPLACE MINE",1176,730,353,48,16,() => ImportShared(true),match && !busy);
    }
    void ImportShared(bool replace) {
        var data=previewMap;
        if (busy || data==null || gmSite!=data.Site || imageWaiting || Crew.Role=="guest") return;
        var stamp=previewStamp;
        Safe(() => {
            GridGuard(stamp);
            if (!replace && Places.All.Count(p => p.Site==gmSite)+data.Zones.Count>60)
                throw new Oops("Adding would exceed 60 zones.");
            data.Photo.Lay(data.Fit,data.Picture.Width,data.Picture.Height); data.Photo.Checked=true;
            // The worker receives its own image. Leaving the preview may dispose the original.
            var copy=new Bitmap(data.Picture);
            Run("Saving map",progress => {
                using (copy) {
                    try { data.Photo.Store(copy); }
                    catch { throw new Oops("Could not save the map. Check the names, picture and folder."); }
                }
            },() => Safe(() => {
                if (previewMap!=data) return;
                GridGuard(stamp);
                string site=stamp.Site;
                if (!replace && Places.All.Count(p => p.Site==site)+data.Zones.Count>60)
                    throw new Oops("Adding would exceed 60 zones.");
                GravelPhoto previous;
                gm.Photos.TryGetValue(site,out previous);
                var oldView=new GravelView { X=gv.X,Z=gv.Z,Scale=gv.Scale };
                Action recover=() => {
                    if (previous==null) gm.Photos.Remove(site); else gm.Photos[site]=previous;
                    gv=oldView; gm.Views[site]=gv; GridDirty(); GridSave(); ReadPhoto();
                };
                gm.Photos[site]=data.Photo;
                try {
                    Files.Put(Files.In("maps.json"),Files.Json().Serialize(gm));
                    gmUndo.Change(site,() => {
                        if (replace) Places.All.RemoveAll(p => p.Site==site);
                        // A zone that is here already is not added a second time.
                        Places.All.AddRange(data.Zones.Where(n => !Places.All.Any(p => p.Site==site && p.Name==n.Name && p.X==n.X && p.Z==n.Z && p.R==n.R && (p.Shaped?Places.Line(p):"")==(n.Shaped?Places.Line(n):""))).ToList());
                    },recover);
                } catch { recover(); throw; }
                ClearPhoto();
                photo=data.Photo; siteImage=data.Picture; data.Picture=null; gm.Used=true;
                EndPreview(); GridCancel(); MakeSmaller(); FramePins(); FitPins(); ApplyPins(); GridSave(); Look(true);
            }));
        });
    }
}
