// Project Gravel. Raw pixels while aligning, game metres while editing.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

class GravelPhoto {
    public string Id;
    public List<MapPin> Pins = new List<MapPin>();
    public bool Ready;
    // Where the picture lies: its middle, metres for one pixel, how far it is turned. Kept for each site. Nothing but LINE UP PICTURE changes it.
    public double CX,CZ,Size,Turn; public bool Mirrored,Checked,Hand;
    public bool Auto; public string Stamp="";                 // it lined itself up (MapGround.cs), with these two files
    public MapFit Fit(int w,int h) {
        if (!(Size>0) || double.IsInfinity(Size) || Math.Abs(CX)>1e7 || Math.Abs(CZ)>1e7 || double.IsNaN(CX+CZ+Turn) || double.IsInfinity(Turn)) return null;
        var f=new MapFit {Scale=Size,Turn=Turn,Mirrored=Mirrored}; double x,z; f.ToGame(w/2.0,h/2.0,out x,out z); f.X0=CX-x; f.Z0=CZ-z; return f;
    }
    public void Lay(MapFit f,int w,int h) { double x,z; f.ToGame(w/2.0,h/2.0,out x,out z); CX=x; CZ=z; Size=f.Scale; Turn=f.Turn; Mirrored=f.Mirrored; }
    public static string Folder { get { return Files.In("maps"); } }
    public string FileName() {
        Guid key;
        if (!Guid.TryParseExact(Id,"N",out key)) throw new InvalidDataException();
        return Path.Combine(Folder,key.ToString("N")+".png");
    }
    public const int MaxBytes=25*1024*1024;
    public static bool Inside(double x,double y,int w,int h) { return x>=0 && y>=0 && x<w && y<h; }
    public bool Valid(int w,int h) {
        return Pins!=null && Pins.Count<=8 && Pins.All(p => p!=null && Inside(p.PX,p.PY,w,h)
            && Math.Abs(p.X)<1e7 && Math.Abs(p.Z)<1e7 && p.X==Math.Round(p.X) && p.Z==Math.Round(p.Z));
    }
    public static byte[] Bytes(string path) {
        using (var s=File.OpenRead(path)) {
            if (s.Length<24 || s.Length>MaxBytes) throw new InvalidDataException();
            using (var b=new BinaryReader(s)) return b.ReadBytes((int)s.Length);
        }
    }
    static int Pair(byte[] b,int i) { return 256*b[i]+b[i+1]; }
    // Reject oversized dimensions before invoking the decoder.
    static bool Allowed(int w,int h,bool local) {
        return w>0 && h>0 && (local ? w<=16384 && h<=16384 && (long)w*h<=50000000 : w<=4096 && h<=4096);
    }
    static bool Header(byte[] b,bool local) {
        if (b.Length<24 || b.Length>MaxBytes) return false;
        if (b.Take(8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}))
            return Pair(b,16)==0 && Pair(b,20)==0 && Allowed(Pair(b,18),Pair(b,22),local);
        if (Pair(b,0)!=65496) return false;
        for (int pos=2;pos+9<b.Length;) {
            if (b[pos++]!=255) return false;
            while (pos<b.Length && b[pos]==255) pos++;
            if (pos+8>=b.Length) return false;
            int marker=b[pos++]; if (marker==1 || marker>=208 && marker<=215) continue;
            int len=Pair(b,pos);
            if (len<2 || len>b.Length-pos) return false;
            if (marker==192 || marker==193 || marker==194)
                return len>=8 && Allowed(Pair(b,pos+3),Pair(b,pos+5),local);
            if (marker==218) return false;
            pos+=len;
        }
        return false;
    }
    public const int Longest=8192, Shared=4096;
    public static Bitmap Decode(byte[] bytes,bool local=false,int longest=Longest) {
        if (!Header(bytes,local)) throw new InvalidDataException();
        using (var stream=new MemoryStream(bytes,false))
        using (var original=Image.FromStream(stream,false,true)) {
            if ((original.RawFormat.Guid!=ImageFormat.Png.Guid && original.RawFormat.Guid!=ImageFormat.Jpeg.Guid)
                || !Allowed(original.Width,original.Height,local)) throw new InvalidDataException();
            if (local && original.PropertyIdList.Contains(274)) {
                byte[] tag=original.GetPropertyItem(274).Value;
                int code=tag.Length<2?1:tag[0]==0?tag[1]:tag[0];
                var turns=new[]{RotateFlipType.RotateNoneFlipNone,RotateFlipType.RotateNoneFlipX,
                    RotateFlipType.Rotate180FlipNone,RotateFlipType.Rotate180FlipX,
                    RotateFlipType.Rotate90FlipX,RotateFlipType.Rotate90FlipNone,
                    RotateFlipType.Rotate270FlipX,RotateFlipType.Rotate270FlipNone};
                if (code>=2 && code<=8) original.RotateFlip(turns[code-1]);
            }
            double ratio=Math.Min(1,Math.Min(longest/(double)Math.Max(original.Width,original.Height),Math.Sqrt(40000000.0/((double)original.Width*original.Height))));
            var copy=new Bitmap(Math.Max(1,(int)Math.Round(original.Width*ratio)),Math.Max(1,(int)Math.Round(original.Height*ratio)),PixelFormat.Format24bppRgb);
            try { using (var canvas=Graphics.FromImage(copy)) { canvas.Clear(Color.White); canvas.InterpolationMode=InterpolationMode.HighQualityBicubic; canvas.PixelOffsetMode=PixelOffsetMode.HighQuality; canvas.DrawImage(original,0,0,copy.Width,copy.Height); } return copy; }
            catch { copy.Dispose(); throw; }
        }
    }
    // A photo can be too big as PNG. Then it is kept as a very good JPG instead of being refused.
    public static byte[] Clean(Bitmap picture) {
        using (var stream=new MemoryStream()) { picture.Save(stream,ImageFormat.Png); if (stream.Length<=MaxBytes) return stream.ToArray(); }
        var jpg=ImageCodecInfo.GetImageEncoders().First(c => c.FormatID==ImageFormat.Jpeg.Guid);
        foreach (long quality in new long[]{95,88,75}) using (var stream=new MemoryStream()) using (var how=new EncoderParameters(1)) {
            how.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,quality); picture.Save(stream,jpg,how); if (stream.Length<=MaxBytes) return stream.ToArray();
        }
        throw new InvalidDataException();
    }
    public void Store(Bitmap picture) {
        byte[] clean=Clean(picture);
        Directory.CreateDirectory(Folder);
        Id=Guid.NewGuid().ToString("N");
        using (var f=new FileStream(FileName(),FileMode.CreateNew,FileAccess.Write)) f.Write(clean,0,clean.Length);
    }
}

partial class Window {
    GravelPhoto photo;
    Bitmap siteImage, gridCache, pinCache; RectangleF pinSeen; float pinSharp;
    readonly List<Bitmap> smaller=new List<Bitmap>();         // the picture at a half, a quarter and so on: sharp and quick when it is seen from far
    MapFit pinFit;                                            // what the landmarks say. The picture itself lies where "alignment" says
    PointF pinFrom; bool pinPan, pinMoved; RectangleF pinStart;
    int photoEpoch, zoneIndex, pinDrag=-1, cacheLight;
    bool imageWaiting, lining;
    MapFit alignment;
    string fitWhy="";
    MapPin pendingPin;
    PointF loosePin;
    RectangleF imageArea;
    PointF cachedOrigin;
    double cachedScale;
    Size cachedSize;
    RectangleF PinArea { get { return OnView(new RectangleF(267,286,874,600)); } }
    bool FitOkay { get { return alignment!=null && alignment.Scale>0; } }
    bool PinsOkay { get { return pinFit!=null && pinFit.Scale>0 && pinFit.Verdict!="wrong"; } }
    bool PictureLoose { get { return photo!=null && FitOkay && !photo.Checked; } }
    void OrientMap() {
        if (gv!=null) gv.Orient(gm!=null && gm.Straight && !handing && photo!=null && photo.Ready && FitOkay?alignment:null);
        ClearGridCache(); Invalidate();
    }
    void ClearPhoto() {
        photoEpoch++; photo=null; imageWaiting=lining=handing=false; alignment=pinFit=null; OrientMap();
        pendingPin=null; pinDrag=-1; zoneIndex=0;
        if (pinCache!=null) { pinCache.Dispose(); pinCache=null; }
        foreach (var b in smaller) b.Dispose(); smaller.Clear();
        if (siteImage!=null) { siteImage.Dispose(); siteImage=null; }
        ClearGridCache();
    }
    void ClearGridCache() { if (gridCache!=null) { gridCache.Dispose(); gridCache=null; } }
    void ReadPhoto() {
        ClearPhoto();
        if (Crew.Role=="guest") {
            gmPictureNo=Crew.PictureNo; var c=Crew.Synced ? Crew.Site.Picture : null; if (c==null || Crew.Picture==null) return; Bitmap b=null;
            try { b=GravelPhoto.Decode(Crew.Picture,false,4096); if (b.Width!=c.W || b.Height!=c.H) throw new InvalidDataException(); } catch { if (b!=null) b.Dispose(); return; }
            siteImage=b; photo=new GravelPhoto { Ready=true,Checked=true,CX=c.CX,CZ=c.CZ,Size=c.Size,Turn=c.Turn,Mirrored=c.Mirrored }; MakeSmaller(); LayNow(); GridFit(false); return;
        }
        GravelPhoto value;
        if (gmSite!="" && gm.Photos.TryGetValue(gmSite,out value) && value!=null) PhotoWorker(value,null);
    }
    static string mapFolder="";
    // One window for all of it: a picture, or a map that somebody shared. What the file really is decides, not its name.
    void ChoosePhoto() { OpenMapFile("Choose a picture of your site, taken from above","Pictures (PNG, JPG)|*.png;*.jpg;*.jpeg|Pictures and shared maps|*.png;*.jpg;*.jpeg;*.gravelmap"); }
    void OpenShared() { OpenMapFile("Open a picture of your site or a shared map","Pictures and shared maps (PNG, JPG, gravelmap)|*.png;*.jpg;*.jpeg;*.gravelmap|Pictures (PNG, JPG)|*.png;*.jpg;*.jpeg|Shared maps (gravelmap)|*.gravelmap"); }
    void OpenMapFile(string title,string filter) {
        if (busy || gmSite=="" || imageWaiting || gmBlocked || gm.Locked || Crew.Role=="guest") return;
        if (mapFolder=="" || !Directory.Exists(mapFolder)) mapFolder=Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        using (var dlg=new OpenFileDialog { Title=Lang.Of(title),Filter=filter,Multiselect=false,InitialDirectory=mapFolder,RestoreDirectory=true }) {
            if (dlg.ShowDialog(this)!=DialogResult.OK) return;
            try { mapFolder=Path.GetDirectoryName(dlg.FileName); } catch { }
            TakeMapFile(dlg.FileName);
        }
    }
    internal static string MapKind(string path) {
        var b=new byte[4]; using (var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)) if (s.Read(b,0,4)<4) return "";
        return b[0]==137 && b[1]==80 && b[2]==78 && b[3]==71 || b[0]==255 && b[1]==216 ? "picture" : b[0]==80 && b[1]==75 ? "map" : "";
    }
    void TakeMapFile(string path) {
        string kind=""; try { kind=MapKind(path); } catch { }
        if (kind=="map") { ReadShared(path); return; }
        if (kind=="picture") { PhotoWorker(new GravelPhoto(),path); return; }
        if (path.EndsWith(".save",StringComparison.OrdinalIgnoreCase)) Ask("This is a Dirt Town save","A save holds the ground itself, not a picture, and the app cannot draw a map from it yet. Take a picture of your site from straight above and open that as PNG or JPG.","OK",null);
        else Ask("Hold on","This is not a PNG, a JPG or a shared map. Save your picture as PNG or JPG and try again.","OK",null);
    }
    void PhotoWorker(GravelPhoto value,string path) {
        int epoch=++photoEpoch;
        string site=gmSite;
        imageWaiting=true; gmWarning="";
        ThreadPool.QueueUserWorkItem(delegate {
            Bitmap loaded=null;
            try {
                loaded=GravelPhoto.Decode(GravelPhoto.Bytes(path ?? value.FileName()),true);
                if (!value.Valid(loaded.Width,loaded.Height)) throw new InvalidDataException();
                if (path!=null) value.Store(loaded);
            } catch { if (loaded!=null) loaded.Dispose(); loaded=null; }
            try {
                Invoke((Action)delegate {
                    if (epoch!=photoEpoch || !GridActive || site!=gmSite) return;
                    imageWaiting=false;
                    if (loaded==null) {
                        gmWarning=path==null ? "Picture missing or damaged. Your zones are safe." : "Use a smaller PNG or JPG (25 MB, 50 MP, 16384 pixels per side max).";
                        Invalidate(); return;
                    }
                    ClearPhoto(); GridCancel();
                    siteImage=loaded; loaded=null; photo=value;
                    gm.Photos[site]=value; gm.Used=true;
                    MakeSmaller(); FitPins(); FramePins(); LayFirst();
                    if (path!=null) { GridCancel(); if (GridHasDots) lining=true; else StartHand(); GridFit(false); GridDirty(); }
                    Invalidate();
                });
            } catch (InvalidOperationException) { }
            finally { if (loaded!=null) loaded.Dispose(); }
        });
    }
    void FramePins() {
        float k=Math.Min(PinArea.Width/siteImage.Width,PinArea.Height/siteImage.Height);
        imageArea=new RectangleF(PinArea.X+(PinArea.Width-siteImage.Width*k)/2,PinArea.Y+(PinArea.Height-siteImage.Height*k)/2,siteImage.Width*k,siteImage.Height*k);
    }
    void FitPins() { pinFit=MapFit.From(photo.Pins,out fitWhy); }
    void MakeSmaller() {
        if (pinCache!=null) { pinCache.Dispose(); pinCache=null; }
        foreach (var b in smaller) b.Dispose(); smaller.Clear(); smaller.AddRange(Halves(siteImage));
    }
    internal static List<Bitmap> Halves(Bitmap last) {
        var all=new List<Bitmap>();
        while (Math.Max(last.Width,last.Height)>1000) {
            var half=new Bitmap(Math.Max(1,last.Width/2),Math.Max(1,last.Height/2),PixelFormat.Format24bppRgb);
            using (var c=Graphics.FromImage(half)) { c.InterpolationMode=InterpolationMode.HighQualityBilinear; c.PixelOffsetMode=PixelOffsetMode.Half; c.DrawImage(last,new Rectangle(0,0,half.Width,half.Height),0,0,last.Width,last.Height,GraphicsUnit.Pixel); }
            all.Add(half); last=half;
        }
        return all;
    }
    // A picture is on the map from the first moment, even before it is lined up: over your zones and vehicles, or over the middle.
    void LayFirst() {
        if (!(photo.Size>0)) {
            if (photo.Ready && PinsOkay) { photo.Lay(pinFit,siteImage.Width,siteImage.Height); photo.Checked=true; }
            else {
                double x0,x1,z0,z1; bool any=GridAround(out x0,out x1,out z0,out z1); double wide=any?Math.Max(400,1.3*Math.Max(x1-x0,z1-z0)):1000;
                photo.CX=any?(x0+x1)/2:0; photo.CZ=any?(z0+z1)/2:0; photo.Size=wide/Math.Max(siteImage.Width,siteImage.Height); photo.Turn=0; photo.Mirrored=false; photo.Checked=false; photo.Hand=true;
            }
            GridDirty();
        }
        photo.Ready=true; LayNow();
    }
    void LayNow() { alignment=photo==null || siteImage==null ? null : photo.Fit(siteImage.Width,siteImage.Height); OrientMap(); }
    void EditPins() { GridCancel(); if (GridHasDots || photo.Pins.Count>0) { lining=true; pendingPin=null; pinDrag=-1; FramePins(); } else StartHand(); }
    void StopPins() {
        pinDrag=-1; pinPan=false; pendingPin=null; lining=false;
        GridDirty(); Invalidate();
    }
    void ApplyPins() {
        if (!PinsOkay) return;
        StopPins(); photo.Ready=true; photo.Lay(pinFit,siteImage.Width,siteImage.Height); photo.Hand=photo.Auto=false; photo.Checked=true; LayNow();
        ShowPicture(); GridDirty();
    }
    // The whole picture, as big as it fits.
    void ShowPicture() {
        if (!FitOkay) return;
        gv.X=photo.CX; gv.Z=photo.CZ;
        double c=Math.Abs(Math.Cos(alignment.Turn)),s=Math.Abs(Math.Sin(alignment.Turn));
        if (gm.Straight && !handing) { c=1; s=0; }
        gv.Scale=Math.Max(GravelView.Min,Math.Min(GravelView.Max,Math.Min((GridRect.Width-16)/(alignment.Scale*(c*siteImage.Width+s*siteImage.Height)),(GridRect.Height-16)/(alignment.Scale*(s*siteImage.Width+c*siteImage.Height)))));
        gm.Follow=false; Invalidate();
    }
    void DropPicture() {
        var stamp=GridStampNow(); var was=photo; string site=gmSite;
        Ask("Take this picture off the map?","Your zones and drawings stay. Undo brings it back.","TAKE IT OFF",() => Safe(() => {
            GridGuard(stamp); gmUndo.Change(site,() => { },() => { gm.Photos[site]=was; if (was.Auto) gm.ByHand.Remove(site); GridDirty(); GridSave(); ReadPhoto(); });
            gm.Photos.Remove(site); if (was.Auto && !gm.ByHand.Contains(site)) gm.ByHand.Add(site); GridDirty(); GridSave(); GridCancel(); ClearPhoto();
        }));
    }
    void UsePictureButtons(float y) {
        Hollow("gm picture","USE YOUR OWN PICTURE",1176,y,357,46,15,ChoosePhoto,!gm.Locked && !imageWaiting && gmSite!="" && !gmBlocked);
        Hollow("gm open file","OPEN A MAP FILE",1176,y+48,photo==null?357:174,46,photo==null?15:13,OpenShared,!gm.Locked && !imageWaiting && !gmBlocked && gmSite!="" && !busy);
        if (photo!=null) Hollow("gm drop","REMOVE PICTURE",1359,y+48,174,46,13,DropPicture,GridAllowed && !busy);
        bool can=!gm.Locked && !imageWaiting && !gmBlocked;
        if (photo!=null) { if (photo.Checked) Hollow("gm adjust","LINE UP PICTURE",1176,y+96,174,46,13,EditPins,can); else Solid("gm adjust","LINE UP PICTURE",1176,y+96,174,46,13,EditPins,can); }
        Hollow("gm itself","LINE UP BY ITSELF",photo==null?1176:1359,y+96,photo==null?357:174,46,photo==null?15:13,SelfAsk,can && gmSite!="" && !selfBusy);
    }
    PointF PinScreen(double px,double py) {
        return new PointF(imageArea.Left+(float)(px/siteImage.Width)*imageArea.Width,imageArea.Top+(float)(py/siteImage.Height)*imageArea.Height);
    }
    void PinHere() {
        Safe(() => {
            var current=Fleet.Current(game);
            if (Core.SiteName(true)!=gmSite) throw new Oops("The site changed. Please try again.");
            var m=current.Machines.FirstOrDefault(v => v.Driver==0);
            var p=current.Players.FirstOrDefault(v => v.Place==0);
            if (m==null && p==null) throw new Oops("Wait for your site and position, then try again.");
            pendingPin=new MapPin { X=m==null?p.X:m.X,Z=m==null?p.Z:m.Z };
        });
    }
    // The wheel makes the picture bigger where the mouse is, so that a crossing can be hit to the metre.
    void PinZoom(PointF q,double by) {
        float fit=Math.Min(PinArea.Width/siteImage.Width,PinArea.Height/siteImage.Height),now=imageArea.Width/siteImage.Width,next=(float)Math.Max(fit,Math.Min(Math.Max(12,fit*12),now*by)); by=next/now;
        imageArea=new RectangleF((float)(q.X-(q.X-imageArea.X)*by),(float)(q.Y-(q.Y-imageArea.Y)*by),siteImage.Width*next,siteImage.Height*next); PinKeep(); Invalidate();
    }
    // It cannot be lost: what is smaller than the frame stays in its middle, what is bigger always fills it.
    void PinKeep() {
        var a=PinArea; float x=imageArea.X,y=imageArea.Y,w=imageArea.Width,h=imageArea.Height;
        x=w<=a.Width?a.X+(a.Width-w)/2:Math.Min(a.X,Math.Max(a.Right-w,x)); y=h<=a.Height?a.Y+(a.Height-h)/2:Math.Min(a.Y,Math.Max(a.Bottom-h,y)); imageArea=new RectangleF(x,y,w,h);
    }
    bool PinDown(PointF q) {
        if (!PinArea.Contains(q)) return false;
        down=focus=""; loosePin=pinFrom=q; pinDrag=-1; pinMoved=false; pinStart=imageArea;
        for (int i=photo.Pins.Count-1;i>=0;i--) {
            var p=photo.Pins[i];
            if (GridDistance(PinScreen(p.PX,p.PY),q)<16) { pinDrag=i; break; }
        }
        pinPan=pinDrag<0; Capture=true;
        return true;
    }
    void PinMove(PointF q) {
        if (!pinMoved && GridDistance(q,pinFrom)<4) return; pinMoved=true;
        if (pinPan) { imageArea.X=pinStart.X+q.X-pinFrom.X; imageArea.Y=pinStart.Y+q.Y-pinFrom.Y; PinKeep(); }
        loosePin=q; Invalidate();
    }
    bool PinUp(PointF q) {
        int i=pinDrag; bool pan=pinPan,moved=pinMoved; pinDrag=-1; pinPan=false; Capture=false;
        if (i<0 && !pan) return false;
        Invalidate();
        if (ask!=null || !imageArea.Contains(q) || !PinArea.Contains(q)) return true;
        bool fresh=i<0;
        if (fresh && (moved || pendingPin==null || photo.Pins.Count>=8) || !fresh && !moved) return true;
        var p=fresh?pendingPin:photo.Pins[i];
        p.PX=Math.Min(siteImage.Width-.01,(q.X-imageArea.Left)*siteImage.Width/imageArea.Width);
        p.PY=Math.Min(siteImage.Height-.01,(q.Y-imageArea.Top)*siteImage.Height/imageArea.Height);
        if (fresh) { photo.Pins.Add(p); pendingPin=null; }
        FitPins(); GridDirty(); return true;
    }
    bool PinKey(Keys key) {
        if (key==Keys.Escape) {
            if (pinDrag>=0 || pendingPin!=null) { pinDrag=-1; pendingPin=null; Invalidate(); }
            else StopPins();
            return true;
        }
        return false;
    }
    void PinDot(double x,double z,bool host) {
        double px,py; pinFit.ToPicture(x,z,out px,out py);
        var q=PinScreen(px,py);
        if (!PinArea.Contains(q)) return;
        if (!host) { GridDot(q.X,q.Y,5,Grey); return; }
        using (var pen=new Pen(Yellow,3)) g.DrawEllipse(pen,q.X-18,q.Y-18,36,36);
        float left=q.X+113<PinArea.Right?q.X+22:q.X-112;
        float top=Math.Max(PinArea.Top,Math.Min(PinArea.Bottom-30,q.Y-15));
        Box(left,top,90,30,5,Dark,Yellow);
        T("You",bold,16,Yellow,left+45,top+15,1,82);
    }

    void PinPage() {
        var list=photo.Pins;
        var zones=Places.View.Where(p => p.Site==gmSite).ToList();
        int worst=pinFit==null ? -1 : list.IndexOf(list.OrderByDescending(pinFit.Off).First());
        bool wrong=list.Count>=3 && !PinsOkay;
        Title("ZONES",830); GridTabs();
        Hollow("pins leave","BACK",1390,175,163,46,16,StopPins);
        LineUpTabs(false);
        Box(267,286,874,600,0,Dark,Edge);
        // drawn on a sheet of its own first, as sharp as the screen: a clip or a shift of the canvas is not the same everywhere
        float sharp=Math.Max(.5f,Math.Min(3,scale));
        if (pinCache==null || pinSeen!=imageArea || pinSharp!=sharp) {
            if (pinCache!=null) pinCache.Dispose(); pinSeen=imageArea; pinSharp=sharp; pinCache=new Bitmap((int)Math.Ceiling(PinArea.Width*sharp),(int)Math.Ceiling(PinArea.Height*sharp),PixelFormat.Format32bppPArgb);
            Func<float,float,PointF> put=(x,y) => new PointF((x-PinArea.X)*sharp,(y-PinArea.Y)*sharp);
            using (var canvas=Graphics.FromImage(pinCache)) DrawPiece(canvas,put(imageArea.X,imageArea.Y),put(imageArea.Right,imageArea.Y),put(imageArea.X,imageArea.Bottom),new RectangleF(0,0,pinCache.Width,pinCache.Height));
        }
        var flat=g.Plain(); g.DrawImage(pinCache,new RectangleF(PinArea.X,PinArea.Y,pinCache.Width/sharp,pinCache.Height/sharp));
        g.Transform=flat; PinButtons();
        var state=g.Save(); g.Plain();
        try {
            g.SetClip(PinArea,CombineMode.Intersect);
            for (int i=0;i<list.Count;i++) {
                var pin=list[i]; var q=pinDrag==i && pinMoved?loosePin:PinScreen(pin.PX,pin.PY);
                GridDot(q.X,q.Y,15,wrong && worst==i?Red:Yellow);
                T((i+1).ToString(),bold,16,Dark,q.X,q.Y,1);
            }
            if (list.Count>=3 && pinFit!=null && pinFit.Scale>0 && GridHasDots) {
                foreach (var m in game.Machines.Where(v => v.Driver<0)) PinDot(m.X,m.Z,false);
                foreach (var p in game.Players.OrderBy(person => person.Place==0)) {
                    var car=game.Machines.FirstOrDefault(m => m.Driver==p.Place);
                    PinDot(car==null?p.X:car.X,car==null?p.Z:car.Z,p.Place==0);
                }

            }
        } finally { g.Restore(state); }
        Box(1157,286,396,600,16,Panel_,Edge);
        string verdict=list.Count<3 ? list.Count+" of 3 pins" : pinFit==null ? "Spread the pins out" :
            wrong ? "Check pin "+(worst+1)+" ("+Math.Ceiling(pinFit.Worst)+" m)" :
            pinFit.Verdict=="rough" ? "Rough fit within "+Math.Ceiling(pinFit.Worst)+" m" : "Fits within "+Math.Ceiling(pinFit.Worst)+" m";
        T(verdict,bold,20,wrong?Red:PinsOkay && pinFit.Verdict=="good"?Green:Yellow,1176,317,0,358);
        string tip=pendingPin!=null ? "Click that spot on the picture." : wrong ? (pinFit==null ? "Move one pin away from the line." : "Drag the red pin or remove it and retry.") :
            PinsOkay ? "Is your dot where you are?" : "Drive to a landmark, then press I am here.";
        T(tip,text,16,White,1176,350,0,355);
        if (list.Count<8) {
            Solid("pin here","I AM HERE",1176,371,357,44,16,PinHere,GridHasDots);
            if (zones.Count>0) {
                int idx=zoneIndex%zones.Count;
                var chosenZone=zones[idx];
                Step("pin previous",false,1174,444,zones.Count>1,() => zoneIndex=(idx+zones.Count-1)%zones.Count);
                Step("pin next",true,1494,444,zones.Count>1,() => zoneIndex=(idx+1)%zones.Count);
                N(chosenZone.Name,bold,16,White,1220,444,265);
                Hollow("pin zone","USE THIS ZONE",1176,464,357,40,14,() => pendingPin=new MapPin {X=chosenZone.X,Z=chosenZone.Z});
            }
        }
        for (int i=0;i<list.Count;i++) {
            int k=i; var p=list[i]; float y=524+32*i;
            T((i+1).ToString(),bold,16,wrong && i==worst?Red:Yellow,1180,y);
            N(pinFit==null ? GridPosition((int)p.X,(int)p.Z) : Math.Round(pinFit.Off(p),1)+" m",text,15,White,1206,y,199);
            Hollow("pin remove "+i,"REMOVE",1412,y-13,119,26,13,() => {
                pinDrag=-1; pendingPin=null; list.RemoveAt(k); FitPins(); GridDirty();
            });
        }
        if (PinsOkay) Solid("pin finish",pinFit.Verdict=="rough"?"USE ROUGH FIT":"USE PICTURE",1176,780,357,44,16,ApplyPins);
        else T("Three landmarks are needed.",text,17,Grey,1176,803,0,355);
        T(pendingPin!=null ? "Scroll to zoom in, drag to move around, then click the exact spot." : wrong ? "Check the marked pin. Angled pictures will not line up." :
            PinsOkay && pinFit.Verdict=="rough" ? "Rough fit. Zones may be misplaced. Adjust the pins for a closer fit." :
            "Use 3 to 8 landmarks, far apart and not in a line. Drag a pin to correct it.",text,17,White,267,913,0,1286);
        if (gmWarning!="") T(gmWarning,text,16,Orange,267,911,0,1286);
    }
    // The part of the picture that can be seen, drawn from the copy that has the right size. o, right and bottom: where three of its corners go.
    void DrawPiece(Graphics c,PointF o,PointF right,PointF bottom,RectangleF seen) { Piece(c,siteImage,smaller,o,right,bottom,seen); }
    internal static void Piece(Graphics c,Bitmap whole,List<Bitmap> smaller,PointF o,PointF right,PointF bottom,RectangleF seen) {
        int w=whole.Width,h=whole.Height; double ax=(right.X-(double)o.X)/w,ay=(right.Y-(double)o.Y)/w,bx=(bottom.X-(double)o.X)/h,by=(bottom.Y-(double)o.Y)/h,d=ax*by-ay*bx; if (Math.Abs(d)<1e-12) return;
        double x0=double.MaxValue,y0=x0,x1=double.MinValue,y1=x1;
        foreach (var q in new[]{seen.Location,new PointF(seen.Right,seen.Y),new PointF(seen.X,seen.Bottom),new PointF(seen.Right,seen.Bottom)}) {
            double u=q.X-(double)o.X,v=q.Y-(double)o.Y,px=(u*by-v*bx)/d,py=(v*ax-u*ay)/d; x0=Math.Min(x0,px); x1=Math.Max(x1,px); y0=Math.Min(y0,py); y1=Math.Max(y1,py);
        }
        double size=Math.Sqrt(Math.Abs(d))*Math.Max(1,Math.Sqrt(Math.Abs(c.Transform.Elements[0]*c.Transform.Elements[3]))); int level=0; while (level<smaller.Count && size*(2<<level)<=1.01) level++;
        var from=level==0?whole:smaller[level-1]; double kx=from.Width/(double)w,ky=from.Height/(double)h;
        int l=Math.Max(0,(int)Math.Floor(x0*kx)-2),t=Math.Max(0,(int)Math.Floor(y0*ky)-2),r=Math.Min(from.Width,(int)Math.Ceiling(Math.Min(x1*kx,1e8))+2),b=Math.Min(from.Height,(int)Math.Ceiling(Math.Min(y1*ky,1e8))+2); if (r<=l || b<=t) return;
        Func<double,double,PointF> at=(px,py) => new PointF((float)(o.X+ax*px/kx+bx*py/ky),(float)(o.Y+ay*px/kx+by*py/ky));
        c.InterpolationMode=size*(1<<level)>1.5?InterpolationMode.HighQualityBicubic:InterpolationMode.HighQualityBilinear; c.PixelOffsetMode=PixelOffsetMode.Half;
        c.DrawImage(from,new[]{at(l,t),at(r,t),at(l,b)},new RectangleF(l,t,r-l,b-t),GraphicsUnit.Pixel);
    }
    PointF PhotoCorner(RectangleF r,int u,int v) {
        double x,z; alignment.ToGame(u,v,out x,out z); return gv.Screen(r,x,z);
    }
    float cachedSharp;
    // What is in view and a margin around it are kept for moving about, as sharp as the screen can show it.
    void DrawGridPhoto(RectangleF r) {
        if (siteImage==null || photo==null || !photo.Ready || !FitOkay) return;
        PointF origin=PhotoCorner(r,0,0);
        float dx=origin.X-cachedOrigin.X,dy=origin.Y-cachedOrigin.Y,sharp=Math.Max(.5f,Math.Min(3,scale)); int light=gm.Brightness+(handing?1000:0);
        Size size=new Size((int)r.Width+360,(int)r.Height+360);
        if (gridCache==null || gv.Scale!=cachedScale || size!=cachedSize || Math.Abs(dx)>178 || Math.Abs(dy)>178 || cacheLight!=light || sharp!=cachedSharp) {
            ClearGridCache();
            var right=PhotoCorner(r,siteImage.Width,0); var bottom=PhotoCorner(r,0,siteImage.Height);
            var last=new PointF(right.X+bottom.X-origin.X,right.Y+bottom.Y-origin.Y);
            var corners=new[]{origin,right,bottom,last};
            if (corners.All(q => q.X<r.Left) || corners.All(q => q.Y<r.Top) || corners.All(q => q.X>r.Right) || corners.All(q => q.Y>r.Bottom)) return;
            cachedOrigin=origin; cachedScale=gv.Scale; cachedSize=size; cacheLight=light; cachedSharp=sharp; dx=dy=0;
            gridCache=new Bitmap((int)Math.Ceiling(size.Width*sharp),(int)Math.Ceiling(size.Height*sharp),PixelFormat.Format32bppPArgb);
            using (var canvas=Graphics.FromImage(gridCache)) {
                Func<PointF,PointF> put=q => new PointF((q.X+180-r.Left)*sharp,(q.Y+180-r.Top)*sharp);      // not with a shift of the canvas: Linux leaves it out for a slanted picture
                DrawPiece(canvas,put(origin),put(right),put(bottom),new RectangleF(0,0,gridCache.Width,gridCache.Height));
                if (gm.Brightness<100) using (var brush=new SolidBrush(Color.FromArgb((100-gm.Brightness)*255/100,Dark)))
                    canvas.FillPolygon(brush,new[]{put(origin),put(right),put(last),put(bottom)});
            }
        }
        g.DrawImage(gridCache,new RectangleF(r.Left-180+dx,r.Top-180+dy,gridCache.Width/cachedSharp,gridCache.Height/cachedSharp));
    }
}
