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
            int marker=b[pos++],len=Pair(b,pos);
            if (len<2 || len>b.Length-pos) return false;
            if (marker==192 || marker==193 || marker==194)
                return len>=8 && Allowed(Pair(b,pos+3),Pair(b,pos+5),local);
            if (marker==218) return false;
            pos+=len;
        }
        return false;
    }
    public static Bitmap Decode(byte[] bytes,bool local=false) {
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
            double ratio=Math.Min(1,4096.0/Math.Max(original.Width,original.Height));
            var copy=new Bitmap(Math.Max(1,(int)Math.Round(original.Width*ratio)),Math.Max(1,(int)Math.Round(original.Height*ratio)),PixelFormat.Format24bppRgb);
            try { using (var canvas=Graphics.FromImage(copy)) { canvas.InterpolationMode=InterpolationMode.HighQualityBicubic; canvas.DrawImage(original,0,0,copy.Width,copy.Height); } return copy; }
            catch { copy.Dispose(); throw; }
        }
    }
    public static byte[] Clean(Bitmap picture) {
        using (var stream=new MemoryStream()) {
            picture.Save(stream,ImageFormat.Png);
            if (stream.Length>MaxBytes) throw new InvalidDataException();
            return stream.ToArray();
        }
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
    Bitmap siteImage, gridCache, pinCache;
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
    static readonly RectangleF PinArea=new RectangleF(267,286,874,600);
    bool FitOkay { get { return alignment!=null && alignment.Scale>0 && alignment.Verdict!="wrong"; } }
    void OrientMap() {
        if (gv!=null) gv.Orient(gm!=null && gm.Straight && photo!=null && photo.Ready && FitOkay?alignment:null);
        ClearGridCache(); Invalidate();
    }
    void ClearPhoto() {
        photoEpoch++; photo=null; imageWaiting=lining=false; alignment=null; OrientMap();
        pendingPin=null; pinDrag=-1; zoneIndex=0;
        if (pinCache!=null) { pinCache.Dispose(); pinCache=null; }
        if (siteImage!=null) { siteImage.Dispose(); siteImage=null; }
        ClearGridCache();
    }
    void ClearGridCache() { if (gridCache!=null) { gridCache.Dispose(); gridCache=null; } }
    void ReadPhoto() {
        ClearPhoto();
        GravelPhoto value;
        if (gmSite!="" && gm.Photos.TryGetValue(gmSite,out value) && value!=null) PhotoWorker(value,null);
    }
    void ChoosePhoto() {
        if (gmSite=="" || imageWaiting || gmBlocked || gm.Locked) return;
        using (var dlg=new OpenFileDialog { Filter="PNG / JPG|*.png;*.jpg;*.jpeg",Multiselect=false }) {
            if (dlg.ShowDialog(this)==DialogResult.OK) PhotoWorker(new GravelPhoto(),dlg.FileName);
        }
    }
    void PhotoWorker(GravelPhoto value,string path) {
        int epoch=++photoEpoch;
        string site=gmSite;
        imageWaiting=true; gmWarning="";
        ThreadPool.QueueUserWorkItem(delegate {
            Bitmap loaded=null;
            try {
                loaded=GravelPhoto.Decode(GravelPhoto.Bytes(path ?? value.FileName()),path!=null);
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
                    FitPins(); FramePins();
                    lining=!value.Ready || !FitOkay;
                    if (path!=null) GridDirty();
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
    void FitPins() {
        alignment=MapFit.From(photo.Pins,out fitWhy);
        OrientMap();
    }
    void EditPins() { GridCancel(); lining=true; pendingPin=null; pinDrag=-1; FramePins(); }
    void StopPins() {
        pinDrag=-1; pendingPin=null; lining=false;
        GridDirty(); Invalidate();
    }
    void ApplyPins() {
        if (!FitOkay) return;
        StopPins(); photo.Ready=true; OrientMap();
        double x,z;
        alignment.ToGame(siteImage.Width/2.0,siteImage.Height/2.0,out x,out z);
        gv.X=x; gv.Z=z;
        double c=Math.Abs(Math.Cos(alignment.Turn)),s=Math.Abs(Math.Sin(alignment.Turn));
        if (gm.Straight) { c=1; s=0; }
        gv.Scale=Math.Max(GravelView.Min,Math.Min(GravelView.Max,Math.Min((GridRect.Width-16)/(alignment.Scale*(c*siteImage.Width+s*siteImage.Height)),(GridRect.Height-16)/(alignment.Scale*(s*siteImage.Width+c*siteImage.Height)))));
        gm.Follow=false; GridDirty();
    }
    void UsePictureButtons(float y) {
        Hollow("gm picture","USE YOUR OWN PICTURE",1176,y,357,46,15,ChoosePhoto,!gm.Locked && !imageWaiting && gmSite!="" && !gmBlocked);
        Hollow("gm open file","OPEN A MAP FILE",1176,photo==null ? y+48 : y+96,357,46,15,OpenShared,!gm.Locked && !imageWaiting && !gmBlocked && gmSite!="" && !busy);
        if (photo!=null) Hollow("gm adjust","ADJUST PINS",1176,y+48,357,46,15,EditPins,!gm.Locked && !imageWaiting);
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
    bool PinDown(PointF q) {
        if (!imageArea.Contains(q)) return false;
        down=focus=""; loosePin=q; pinDrag=-1;
        for (int i=photo.Pins.Count-1;i>=0;i--) {
            var p=photo.Pins[i];
            if (GridDistance(PinScreen(p.PX,p.PY),q)<16) { pinDrag=i; break; }
        }
        if (pinDrag<0 && pendingPin!=null && photo.Pins.Count<8) pinDrag=photo.Pins.Count;
        if (pinDrag>=0) Capture=true;
        return true;
    }
    bool PinUp(PointF q) {
        int i=pinDrag; pinDrag=-1;
        if (i<0) return false;
        if (!imageArea.Contains(q) || ask!=null) return true;
        bool fresh=i==photo.Pins.Count;
        var p=fresh?pendingPin:photo.Pins[i];
        if (p==null) return true;
        p.PX=(q.X-imageArea.Left)*siteImage.Width/imageArea.Width;
        p.PY=(q.Y-imageArea.Top)*siteImage.Height/imageArea.Height;
        if (fresh) { photo.Pins.Add(p); pendingPin=null; }
        photo.Ready=false; FitPins(); GridDirty(); return true;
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
        double px,py; alignment.ToPicture(x,z,out px,out py);
        var q=PinScreen(px,py);
        if (!imageArea.Contains(q)) return;
        if (!host) { GridDot(q.X,q.Y,5,Grey); return; }
        using (var pen=new Pen(Yellow,3)) g.DrawEllipse(pen,q.X-18,q.Y-18,36,36);
        float left=q.X+113<imageArea.Right?q.X+22:q.X-112;
        float top=Math.Max(PinArea.Top,Math.Min(PinArea.Bottom-30,q.Y-15));
        Box(left,top,90,30,5,Dark,Yellow);
        T("You",bold,16,Yellow,left+45,top+15,1,82);
    }

    void PinPage() {
        var list=photo.Pins;
        var zones=Places.All.Where(p => p.Site==gmSite).ToList();
        int worst=alignment==null ? -1 : list.IndexOf(list.OrderByDescending(alignment.Off).First());
        bool wrong=list.Count>=3 && !FitOkay;
        Title("ZONES",830); GridTabs();
        Hollow("pins leave","BACK",1390,175,163,46,16,StopPins);
        T("LINE UP YOUR PICTURE",head,20,White,267,252,0,375);
        T("Use a picture taken straight from above.",text,17,wrong?Orange:Grey,650,252,0,890);
        Box(267,286,874,600,0,Dark,Edge);
        if (pinCache==null) {
            pinCache=new Bitmap(Math.Max(1,(int)imageArea.Width),Math.Max(1,(int)imageArea.Height));
            using (var canvas=Graphics.FromImage(pinCache)) canvas.DrawImage(siteImage,0,0,pinCache.Width,pinCache.Height);
        }
        g.DrawImage(pinCache,imageArea);
        var state=g.Save();
        try {
            g.SetClip(PinArea);
            for (int i=0;i<list.Count;i++) {
                var pin=list[i]; var q=pinDrag==i?loosePin:PinScreen(pin.PX,pin.PY);
                GridDot(q.X,q.Y,15,wrong && worst==i?Red:Yellow);
                T((i+1).ToString(),bold,16,Dark,q.X,q.Y,1);
            }
            if (pinDrag==list.Count) GridDot(loosePin.X,loosePin.Y,9,White);
            if (list.Count>=3 && alignment!=null && alignment.Scale>0 && GridHasDots) {
                foreach (var m in game.Machines.Where(v => v.Driver<0)) PinDot(m.X,m.Z,false);
                foreach (var p in game.Players.OrderBy(person => person.Place==0)) {
                    var car=game.Machines.FirstOrDefault(m => m.Driver==p.Place);
                    PinDot(car==null?p.X:car.X,car==null?p.Z:car.Z,p.Place==0);
                }

            }
        } finally { g.Restore(state); }
        Box(1157,286,396,600,16,Panel_,Edge);
        string verdict=list.Count<3 ? list.Count+" of 3 pins" : alignment==null ? "Spread the pins out" :
            wrong ? "Check pin "+(worst+1)+" ("+Math.Ceiling(alignment.Worst)+" m)" :
            alignment.Verdict=="rough" ? "Rough fit within "+Math.Ceiling(alignment.Worst)+" m" : "Fits within "+Math.Ceiling(alignment.Worst)+" m";
        T(verdict,bold,20,wrong?Red:FitOkay && alignment.Verdict=="good"?Green:Yellow,1176,317,0,358);
        string tip=pendingPin!=null ? "Click that spot on the picture." : wrong ? (alignment==null ? "Move one pin away from the line." : "Drag the red pin or remove it and retry.") :
            FitOkay ? "Is your dot where you are?" : "Drive to a landmark, then press I am here.";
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
            N(alignment==null ? GridPosition((int)p.X,(int)p.Z) : Math.Round(alignment.Off(p),1)+" m",text,15,White,1206,y,199);
            Hollow("pin remove "+i,"REMOVE",1412,y-16,119,32,14,() => {
                pinDrag=-1; pendingPin=null; list.RemoveAt(k); photo.Ready=false; FitPins(); GridDirty();
            });
        }
        if (FitOkay) Solid("pin finish",alignment.Verdict=="rough"?"USE ROUGH FIT":"USE PICTURE",1176,780,357,44,16,ApplyPins);
        else T("Zone placement paused",bold,17,Orange,1176,803,0,355);
        T(wrong ? "Check the marked pin. Angled pictures will not line up." :
            FitOkay && alignment.Verdict=="rough" ? "Rough fit. Zones may be misplaced. Adjust the pins for a closer fit." :
            "Use 3 to 8 landmarks, far apart and not in a line. Drag a pin to correct it.",text,17,White,267,913,0,1286);
        if (gmWarning!="") T(gmWarning,text,16,Orange,267,911,0,1286);
    }
    // Cache the visible part plus a pan margin, never a full-resolution zoomed site.
    PointF PhotoCorner(RectangleF r,int u,int v) {
        double x,z; alignment.ToGame(u,v,out x,out z); return gv.Screen(r,x,z);
    }
    void DrawGridPhoto(RectangleF r) {
        if (siteImage==null || !photo.Ready || !FitOkay) return;
        PointF origin=PhotoCorner(r,0,0);
        float dx=origin.X-cachedOrigin.X,dy=origin.Y-cachedOrigin.Y;
        Size size=new Size((int)r.Width+360,(int)r.Height+360);
        if (gridCache==null || gv.Scale!=cachedScale || size!=cachedSize || Math.Abs(dx)>178 || Math.Abs(dy)>178 || cacheLight!=gm.Brightness) {
            ClearGridCache();
            var right=PhotoCorner(r,siteImage.Width,0); var bottom=PhotoCorner(r,0,siteImage.Height);
            var last=new PointF(right.X+bottom.X-origin.X,right.Y+bottom.Y-origin.Y);
            var corners=new[]{origin,right,bottom,last};
            if (corners.All(q => q.X<r.Left) || corners.All(q => q.Y<r.Top) || corners.All(q => q.X>r.Right) || corners.All(q => q.Y>r.Bottom)) return;
            cachedOrigin=origin; cachedScale=gv.Scale; cachedSize=size; cacheLight=gm.Brightness; dx=dy=0;
            gridCache=new Bitmap(size.Width,size.Height);
            using (var canvas=Graphics.FromImage(gridCache)) {
                canvas.InterpolationMode=InterpolationMode.Bilinear;
                Func<PointF,PointF> put=q => new PointF(q.X+180-r.Left,q.Y+180-r.Top);      // not with a shift of the canvas: Linux leaves it out for a slanted picture
                canvas.DrawImage(siteImage,new[]{put(origin),put(right),put(bottom)});
                if (gm.Brightness<100) using (var brush=new SolidBrush(Color.FromArgb((100-gm.Brightness)*255/100,Dark)))
                    canvas.FillPolygon(brush,new[]{put(origin),put(right),put(last),put(bottom)});
            }
        }
        g.DrawImage(gridCache,r.Left-180+dx,r.Top-180+dy,size.Width,size.Height);
    }
}
