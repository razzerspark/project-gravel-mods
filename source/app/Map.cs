// Project Gravel, zone map. Part 1. The grid works without a picture.
// Only Places.Save writes zones. Previews never change the live list.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

class GravelView {
    public double X, Z, Scale=1;      // never 0: everything on the map is divided by it
    public const double Min = 0.00000005, Max = 32;
    public static double Limit(double x) { return Math.Max(int.MinValue, Math.Min(int.MaxValue, x)); }
    public static int Metres(double x) { return (int)Math.Round(Limit(x)); }
    public static int Radius(double x) { return (int)Math.Round(Math.Max(5, Math.Min(300, x))); }
    // Runtime basis only. Stored views remain in metres.
    double cosine=1, sine, flip=1;
    public void Orient(MapFit fit) {
        cosine=fit==null?1:Math.Cos(fit.Turn);
        sine=fit==null?0:Math.Sin(fit.Turn);
        flip=fit!=null && fit.Mirrored?-1:1;
    }
    public double DX(double u,double v) { return (cosine*u-sine*flip*v)/Scale; }
    public double DZ(double u,double v) { return (sine*u+cosine*flip*v)/Scale; }
    public double WX(RectangleF r,PointF q) { return X+DX(q.X-r.Left-r.Width/2,q.Y-r.Top-r.Height/2); }
    public double WZ(RectangleF r,PointF q) { return Z+DZ(q.X-r.Left-r.Width/2,q.Y-r.Top-r.Height/2); }
    public PointF Screen(RectangleF r,double x,double z) {
        return new PointF((float)(r.Left+r.Width/2+((x-X)*cosine+(z-Z)*sine)*Scale),
            (float)(r.Top+r.Height/2+((z-Z)*cosine-(x-X)*sine)*flip*Scale));
    }
    // All these places inside so many pixels, measured the way the map lies on the screen.
    public void Fit(List<double[]> places,double width,double height) {
        double l=double.MaxValue,r=double.MinValue,t=double.MaxValue,b=double.MinValue;
        foreach (var p in places) {
            double u=p[0]*cosine+p[1]*sine, v=(p[1]*cosine-p[0]*sine)*flip;
            l=Math.Min(l,u); r=Math.Max(r,u); t=Math.Min(t,v); b=Math.Max(b,v);
        }
        double mu=(l+r)/2, mv=(t+b)/2;
        Scale=1; X=DX(mu,mv); Z=DZ(mu,mv);
        Scale=Math.Max(Min,Math.Min(width/Math.Max(150,r-l),height/Math.Max(150,b-t)));
    }
    public void Zoom(RectangleF r,PointF q,double by) {
        double x=WX(r,q),z=WZ(r,q);
        Scale=Math.Max(Min,Math.Min(Max,Scale*by));
        X=Limit(X+x-WX(r,q)); Z=Limit(Z+z-WZ(r,q));
    }
    public bool Valid() { return X >= int.MinValue && X <= int.MaxValue && Z >= int.MinValue && Z <= int.MaxValue && Scale >= Min && Scale <= Max; }
}

class GravelMaps {
    public bool Straight=true;
    public bool Follow, Locked, Coordinates, Used;
    public bool Zones = true, Players = true, Vehicles = true, Names = true, Drawings = true;
    public int Brightness = 100;
    public Dictionary<string,GravelPhoto> Photos=new Dictionary<string,GravelPhoto>();
    public List<string> ByHand = new List<string>();      // sites whose map does not line itself up, because somebody took that picture off
    public string Last = "";
    public Dictionary<string,GravelView> Views = new Dictionary<string,GravelView>();
    public static GravelMaps Read() {
        var a = Files.Get<GravelMaps>(Files.In("maps.json"));
        if (a == null || a.Views == null) return new GravelMaps();
        foreach (var key in a.Views.Keys.ToList()) if (a.Views[key] == null || !a.Views[key].Valid()) a.Views.Remove(key);
        if (a.Photos==null) a.Photos=new Dictionary<string,GravelPhoto>(); if (a.ByHand==null) a.ByHand=new List<string>();
        a.Brightness = Math.Max(20, Math.Min(100,a.Brightness));
        return a;
    }
}

// A list edit invalidates stale history. Undo never restores another site's data.
class GravelUndo {
    readonly List<Action> extras=new List<Action>();
    readonly List<string> history = new List<string>();
    string after, site;
    // .NET does not promise the order of the fields, and gives another one now and then: put in order here, else UNDO sees a change that is none and forgets its steps
    static readonly System.Reflection.FieldInfo[] parts = typeof(Place).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();
    public static string Snapshot(string name) { return Files.Json().Serialize(Places.View.Where(p => p.Site == name).Select(p => { var o = new Dictionary<string, object>(); foreach (var f in parts) o[f.Name] = f.GetValue(p); return o; }).ToList()); }
    public static void CheckCount(string name) {
        if (Places.View.Count(p => p.Site == name) >= 60) throw new Oops("There are 60 zones on this site already.");
    }
    public void Clear() { history.Clear(); extras.Clear(); site = null; }
    public bool Ready(string name) { return site == name && history.Count != 0; }
    public void Check(string name) { if (site != name || after != Snapshot(name)) { history.Clear(); extras.Clear(); } site = name; }
    public void Change(string name, Action edit, Action extra=null) {
        Check(name);
        string before = Snapshot(name);
        edit();
        string next = Snapshot(name);
        if (before == next && extra==null) return;
        Places.SaveView();
        extras.Add(extra); history.Add(before); after = next;
        if (history.Count > 32) { history.RemoveAt(0); extras.RemoveAt(0); }
    }
    public void Undo(string name) {
        Check(name);
        if (!Ready(name)) return;
        string saved = history[history.Count-1];
        var rows = Files.Json().Deserialize<List<Place>>(saved);
        int i = 0;
        var all = new List<Place>();
        foreach (var p in Places.View) {
            if (p.Site != name) all.Add(p);
            else if (i < rows.Count) all.Add(rows[i++]);
        }
        while (i < rows.Count) all.Add(rows[i++]);
        Places.View = all;
        Places.SaveView();
        history.RemoveAt(history.Count-1); after = saved;
        var extra=extras[extras.Count-1]; extras.RemoveAt(extras.Count-1); if (extra!=null) extra();
    }
}

partial class Window {
    GravelMaps gm;
    GravelView gv = new GravelView();
    readonly GravelUndo gmUndo = new GravelUndo();
    string gmSite = "", gmRun = "", gmWarning = "";
    bool gmOldTools, gmOpen, gmOptions, gmFold, gmAdding, gmDirty, gmLive, gmBlocked;
    Place gmPicked;
    PointF gmPoint = new PointF(-1,-1);
    DateTime gmSaveAt;
    bool GridActive { get { return page == "zones" && gmOpen; } }
    bool GridIntro { get { return Crew.Role!="guest" && !gm.Used && !gmDrawing && !gmGame && !handing && !gmOptions && gmPicked == null && !gmAdding; } }
    // GridSheet: where the map lies on the sheet. GridRect: the same in the window, where a metre is as long across as it is up
    RectangleF OnView(RectangleF r) { var a=sheet.At(r.X,r.Y-Up); var b=sheet.At(r.Right,r.Bottom-Up); return RectangleF.FromLTRB(a.X,a.Y+Up,b.X,b.Y+Up); }
    RectangleF GridRect { get { return OnView(GridSheet); } }
    RectangleF GridSheet { get { return new RectangleF(267,286,gmOptions || GridIntro || gmDrawing || gmAdding || gmGame || handing || (gmPicked != null && !gmFold) ? 874 : 1286,644); } }
    bool GridAllowed { get { return (Crew.Role!="guest" || Crew.Synced && Crew.MayEdit) && gmSite != "" && !gmBlocked && (!gm.Locked || Crew.Role=="guest") && !lining && !handing && !imageWaiting; } }
    static bool GridKnown(string s) { return !string.IsNullOrWhiteSpace(s) && s != "Unknown site"; }
    List<string> GridSites() {
        return Places.View.Select(p => p.Site).Concat(gm.Views.Keys).Concat(gm.Photos.Keys).Concat(Marks.All.Keys).Concat(new[] {gm.Last,gmSite})
            .Where(GridKnown).Distinct().OrderBy(s => s).ToList();
    }
    void GridDirty() { gmDirty = true; gmSaveAt = DateTime.UtcNow.AddMilliseconds(350); }
    void GridSave() {
        if (!gmDirty || gm == null) return; if (gmGuest) { gmDirty=false; return; }      // how a guest looks at the host's map is not kept
        try {
            Files.Put(Files.In("maps.json"), Files.Json().Serialize(gm));
            gmDirty = false; gmWarning = "";
        } catch { gmWarning = "Map preferences could not be saved."; gmSaveAt = DateTime.UtcNow.AddSeconds(10); }
    }
    void GridCancel() {
        gmDrag = null; gmAdding = gmOptions = gmFold = false; DrawStop(); gmDrawing=gmGame=false; if (catching=="map key") catching=keyNote="";
        gmPicked = null; gmPoint = new PointF(-1,-1); Invalidate();
    }
    void GridClose() { if (gmOpen) { EndHand(false); EndPreview(); GridCancel(); gmOpen = false; GridSave(); ClearPhoto(); } }
    void GridOpen() {
        if (gm == null) {
            Marks.Load(); gm = GravelMaps.Read();
            if (File.Exists(Files.In("maps.json")) && Files.Get<GravelMaps>(Files.In("maps.json")) == null)
                gmWarning = "Map settings were damaged. Your zones are safe.";
        }
        gmOpen = true; gmSite = ""; gmRun = ""; gmLive = false; gmBlocked = false;
        GridCancel(); GridRefresh(true);
    }
    void GridSetSite(string site) {
        EndHand(false); EndPreview(); GridCancel(); gmSite = site; gmUndo.Check(site);
        if (Crew.Role=="guest") {
            if (crewView!=null && crewAt==site) gv=crewView; else { gv=crewView=new GravelView(); crewAt=site; ReadPhoto(); GridFit(false); if (site=="" && Crew.Placed) { gv.X=Crew.MyX; gv.Z=Crew.MyZ; } return; }
            ReadPhoto(); return;
        }
        if (!gm.Views.TryGetValue(site,out gv)) {
            gv = new GravelView();
            GridFit(false);
            if (site != "") gm.Views[site] = gv;
        }
        if (site != "") { gm.Last = site; GridDirty(); }
        ReadPhoto();
    }
    void GridRefresh(bool opening) {
        if (!GridActive) return;
        gmOldTools = running && Older("1.6");
        bool guest = Crew.Role=="guest"; bool live = guest ? Crew.Synced : game != null && game.State != "guest";
        string site = !live ? "" : guest ? Crew.Site.Site : Core.SiteName(true);
        string run = !live ? "" : guest ? "host "+Crew.Turn : game.Run;
        bool block = running && (!live || !GridKnown(site));
        bool turned = guest != gmGuest; if (turned && guest) { GridSave(); gmOwn=GridPrefs(); } gmGuest = guest; if (turned && !guest && gmOwn!=null) { GridPrefs(gmOwn); gmOwn=null; } if (turned || guest && gmRun!=run) gmUndo.Clear(); bool changed = opening || turned || live != gmLive || gmRun != run || gmBlocked != block;
        gmLive = live; gmRun = run; gmBlocked = block;
        if (!GridKnown(site) && !guest) site = GridKnown(gmSite) && !turned ? gmSite : GridSites().Contains(gm.Last) ? gm.Last : GridSites().FirstOrDefault() ?? "";
        if (site != gmSite || opening || turned) GridSetSite(site); else if (guest && gmPictureNo != Crew.PictureNo) ReadPhoto();
        else if (changed) { EndPreview(); GridCancel(); pendingPin=null; pinDrag=-1; pinPan=false; }
        if (gmPicked != null && !Places.View.Contains(gmPicked)) GridCancel();
        if (gm.Follow && gmDrag == null && !gmAdding && !handing && drawKind=="" && markHeld==null) GridFollow();
        if (gmDirty && gmDrag==null && !handing && DateTime.UtcNow >= gmSaveAt) GridSave(); if (!guest) MapItself(gmSite,false);
        Invalidate();
    }
    // the own switches of the map, put aside while the map shows somebody else's site
    bool[] gmOwn; int gmOwnLight;
    bool[] GridPrefs() { gmOwnLight=gm.Brightness; return new[]{gm.Follow,gm.Locked,gm.Coordinates,gm.Used,gm.Zones,gm.Players,gm.Vehicles,gm.Names,gm.Drawings,gm.Straight}; }
    void GridPrefs(bool[] p) { gm.Follow=p[0]; gm.Locked=p[1]; gm.Coordinates=p[2]; gm.Used=p[3]; gm.Zones=p[4]; gm.Players=p[5]; gm.Vehicles=p[6]; gm.Names=p[7]; gm.Drawings=p[8]; gm.Straight=p[9]; gm.Brightness=gmOwnLight; gmDirty=false; }
    // as a guest: what the host shares, and never the own zones, picture or drawings of a site with the same name
    bool gmGuest; int gmPictureNo; GravelView crewView; string crewAt="";
    Core.LiveGame GridGame { get { return Crew.Role=="guest" ? Crew.Synced ? Crew.Dots : null : game!=null && game.State!="guest" ? game : null; } }
    int GridMe { get { return Crew.Role=="guest" ? Crew.MyPlace : 0; } }
    bool GridHasDots { get { return gmLive && !gmBlocked && GridGame != null; } }
    void GridFollow() {
        if (Crew.Role=="guest" && Crew.Placed) { gv.X=Crew.MyX; gv.Z=Crew.MyZ; return; }
        if (!GridHasDots) return;
        var car = GridGame.Machines.FirstOrDefault(m => m.Driver == GridMe);
        var host = GridGame.Players.FirstOrDefault(p => p.Place == GridMe);
        if (car != null) { gv.X = car.X; gv.Z = car.Z; }
        else if (host != null) { gv.X = host.X; gv.Z = host.Z; }
    }
    void GridFit(bool user) {
        if (user) { gm.Follow = false; gm.Used = true; GridDirty(); }
        double x0,x1,z0,z1; var see=new List<double[]>();
        bool any=GridAround(out x0,out x1,out z0,out z1), whole=siteImage!=null && FitOkay;
        if (!any) { x0=z0=-175; x1=z1=175; }
        if (any || !whole) foreach (var k in new[]{new[]{x0,z0},new[]{x1,z0},new[]{x0,z1},new[]{x1,z1}}) see.Add(k);
        if (whole) foreach (var k in new[]{new[]{0,0},new[]{1,0},new[]{0,1},new[]{1,1}}) {      // and the whole picture
            double x,z; alignment.ToGame(k[0]*siteImage.Width,k[1]*siteImage.Height,out x,out z); see.Add(new[]{x,z});
        }
        gv.Fit(see,GridRect.Width-100,GridRect.Height-112);
        Invalidate();
    }
    // Capture both the game session and the site before any delayed input.
    class GridStamp {
        public string Site, Run;
        public bool Live;
    }
    GridStamp GridStampNow() { return new GridStamp { Site=gmSite, Run=gmRun, Live=gmLive }; }
    void GridGuard(GridStamp stamp) {
        if (!GridActive || !GridAllowed || gmSite != stamp.Site || gmRun != stamp.Run || gmLive != stamp.Live)
            throw new Oops("The site changed. Please try again.");
        if (Crew.Role=="guest") return;                 // the host looks at it again
        if (stamp.Live) {
            var current = Fleet.Current(game);
            if (current.Run != stamp.Run || Core.SiteName(true) != stamp.Site) throw new Oops("The site changed. Please try again.");
        } else if (Core.Running) throw new Oops("The site changed. Please try again.");
    }
    void GridCommit(GridStamp stamp, Place target, Action change) {
        GridGuard(stamp);
        if (target != null && (target.Site != gmSite || !Places.View.Contains(target))) throw new Oops("The site changed. Please try again.");
        gmUndo.Change(gmSite,change);
        if (gmPicked != null && !Places.View.Contains(gmPicked)) gmPicked = null;
        Look(true); Invalidate();
    }
    void GridBack() {
        if (!GridAllowed || gmDrag != null) return;
        var stamp = GridStampNow();
        Safe(() => { GridGuard(stamp); gmUndo.Undo(stamp.Site); bool draw=gmDrawing; GridCancel(); gmDrawing=draw; Look(true); });
    }
    void GridName(Place p, int x, int z) {
        var stamp = GridStampNow();
        gmAdding = false;
        AskLine(p == null ? "Name this place" : "Rename this zone",
            "Whoever comes into it reads this name in the game, exactly as you type it.",
            p == null ? "" : p.Name, p == null ? "ADD" : "RENAME", s => {
                string label = Places.Tidy(s);
                if (label == "") throw new Oops("Give it a name, so that players know where they are.");
                GridCommit(stamp,p,() => {
                    if (p != null) p.Name = label;
                    else {
                        GravelUndo.CheckCount(stamp.Site);
                        gmPicked = new Place { Site=stamp.Site, Name=label, X=x, Z=z, Free=true, R=30 };
                        Places.View.Add(gmPicked);
                    }
                });
            },false,Places.NameMost);
    }


    class GridGesture {
        public GridStamp Stamp;
        public PointF Start;
        public RectangleF Bounds;
        public Place Target;
        public bool Move, Resize, Travel;
        public double X,Z;
        public int NewX,NewZ,NewR;
    }
    GridGesture gmDrag;
    static double GridDistance(PointF a, PointF b) {
        double x = a.X-b.X, y = a.Y-b.Y; return Math.Sqrt(x*x+y*y);
    }
    Place GridHit(PointF q) {
        if (!gm.Zones || !GridRect.Contains(q) || GridBar(q)) return null;
        Place best = null; double distance = double.MaxValue;
        foreach (var p in Places.View.Where(z => z.Site == gmSite)) {
            double d = GridDistance(q,gv.Screen(GridRect,p.X,p.Z));
            if (p.Shaped) { var l=p.Points.Select(MarkAt).ToArray(); if (!Marks.Holds(l,q) && !l.Where((c,i) => Marks.ToLine(q,l[(i+l.Length-1)%l.Length],c)<8).Any()) continue; } else if (d > Math.Max(13,GravelView.Radius(p.R)*gv.Scale+4)) continue;
            if (d < distance) { best=p; distance=d; }
        }
        return best;
    }
    bool GridBar(PointF q) { return GridRect.Contains(q) && (Crew.Role=="guest" && !Crew.Synced && OnView(CrewNoteAt).Contains(q) || OnView(new RectangleF(267,850,845,80)).Contains(q) || (gm.Coordinates && OnView(new RectangleF(GridSheet.Right-330,790,330,52)).Contains(q))); }
    bool GridDown(PointF q) {
        if (previewMap!=null) return false;
        if (GridActive && ask==null && lining) return PinDown(q);
        if (GridActive && ask==null && handing) return HandDown(q);
        if (GridActive && ask==null && MarkDown(q)) return true;
        if (!GridActive || ask != null || !GridRect.Contains(q) || GridBar(q)) return false;
        focus = down = hot = "";
        var p = gmAdding || gmDrawing ? null : GridHit(q);
        var a = new GridGesture { Start=q, Bounds=GridRect, Target=p, Stamp=GridStampNow(), X=gv.X, Z=gv.Z };
        if (p != null && p == gmPicked && !p.Shaped && GridAllowed && !gmOptions) {
            double d = GridDistance(q,gv.Screen(GridRect,p.X,p.Z));
            a.Resize = d > 7 && Math.Abs(d-p.R*gv.Scale) < 9;
            a.Move = !a.Resize; a.NewX=p.X; a.NewZ=p.Z; a.NewR=p.R;
        }
        gmDrag = a; Capture = true; return true;
    }
    void GridMotion(PointF q) {
        gmPoint = q;
        var a = gmDrag;
        if (a == null || (!a.Travel && GridDistance(a.Start,q)<4)) return;
        a.Travel=true;
        double u=q.X-a.Start.X,v=q.Y-a.Start.Y;
        double dx=gv.DX(u,v),dz=gv.DZ(u,v);
        if (a.Move) {
            a.NewX=GravelView.Metres(a.Target.X+dx); a.NewZ=GravelView.Metres(a.Target.Z+dz);
        } else if (a.Resize) {
            a.NewR=GravelView.Radius(GridDistance(q,gv.Screen(a.Bounds,a.Target.X,a.Target.Z))/gv.Scale);
        } else {
            gm.Follow=false; gm.Used=true;
            gv.X=GravelView.Limit(a.X-dx+gv.DX((GridRect.Width-a.Bounds.Width)/2,0));
            gv.Z=GravelView.Limit(a.Z-dz+gv.DZ((GridRect.Width-a.Bounds.Width)/2,0));
            GridDirty();
        }
    }
    bool GridMouse(MouseEventArgs e) {
        if (!GridActive || ask != null) return false;
        var q = OnPage(e.Location);
        if (previewMap!=null) return false;
        bool held=(e.Button & MouseButtons.Left)!=0;
        if (lining) { if (pinDrag<0 && !pinPan) { Cursor=pendingPin!=null && PinArea.Contains(q)?Cursors.Cross:Cursors.Default; return false; } if (!held) { pinDrag=-1; pinPan=false; } else PinMove(q); return true; }
        if (handing) { if (!handDown) { if (GridRect.Contains(q)) { Cursor=Cursors.SizeAll; hot=""; return true; } return false; } if (!held) handDown=false; else HandMove(q); return true; }
        if (markHeld!=null) { gmPoint=q; if (!held) MarkUp(); else MarkDrag(q); return true; }
        if (gmDrag == null && (!GridRect.Contains(q) || GridBar(q))) {
            if (GridRect.Contains(gmPoint)) { gmPoint=new PointF(-1,-1); Invalidate(); }
            return false;
        }
        if ((e.Button & MouseButtons.Left)==0 && gmDrag != null) gmDrag=null;
        GridMotion(q);
        Cursor = gmAdding || drawKind!="" ? Cursors.Cross : gmDrag != null ? Cursors.SizeAll : (gmDrawing ? MarkHit(q) != null : GridHit(q) != null || MarkHit(q) != null) ? Cursors.Hand : Cursors.Default;
        hot=""; Invalidate(); return true;
    }
    bool GridUp(PointF q) {
        if (lining) return PinUp(q);
        if (handing) { if (!handDown) return false; HandMove(q); handDown=false; Capture=false; LayNow(); return true; }
        if (markHeld!=null) { MarkDrag(q); MarkUp(); return true; }
        var a = gmDrag;
        if (a == null) return false;
        if (!GridActive || ask != null) { gmDrag=null; return true; }
        GridMotion(q); gmDrag=null;
        var p=a.Target;
        if (a.Travel) {
            if ((a.Move || a.Resize) && a.Bounds.Contains(q))
                Safe(() => GridCommit(a.Stamp,p,() => { p.X=a.NewX; p.Z=a.NewZ; p.R=a.NewR; }));
        } else if (a.Bounds.Contains(q)) {
            if (drawKind!="") { if (GridAllowed) DrawAdd(q); return true; }
            gm.Used=true; gmOptions=gmGame=false; gmFold=false; GridDirty();
            if (gmDrawing || p==null && !gmAdding && MarkHit(q)!=null) { markPicked=MarkHit(q); gmDrawing=true; gmPicked=null; Invalidate(); return true; }
            if (gmAdding) Safe(() => {
                GridGuard(a.Stamp);
                GridName(null,GravelView.Metres(gv.WX(a.Bounds,q)),GravelView.Metres(gv.WZ(a.Bounds,q)));
            });
            else gmPicked=p;
        }
        Invalidate(); return true;
    }
    bool GridWheel(MouseEventArgs e) {
        if (!GridActive || ask != null) return false;
        if (previewMap!=null) return true;
        var q=OnPage(e.Location);
        if (lining) { if (PinArea.Contains(q) && pinDrag<0 && !pinPan) PinZoom(q,Math.Pow(1.22,e.Delta/120.0)); return true; }
        if (handDown || markHeld!=null) return true;
        if (gmDrag == null && GridRect.Contains(q)) {
            var before=GridRect;
            gm.Used=true;
            gv.X=GravelView.Limit(gv.X+gv.DX((GridRect.Width-before.Width)/2,0));
            gv.Z=GravelView.Limit(gv.Z+gv.DZ((GridRect.Width-before.Width)/2,0));
            gv.Zoom(GridRect,q,Math.Pow(1.22,e.Delta/120.0));
            GridDirty(); Invalidate();
        }
        return true;
    }
    bool GridKey(Keys k) {
        if (!GridActive || ask != null || catching!="") return false;
        Keys key=k & Keys.KeyCode;
        if (previewMap!=null) { if (key==Keys.Escape) EndPreview(); return true; }
        if (lining) return PinKey(key);
        if (handing) return HandKey(k);
        if (gmDrawing && DrawKey(k)) return true;
        if (!gmDrawing && (markHeld!=null || drawKind==Marks.Zone && (sketch.Count>0 || key!=Keys.Escape)) && DrawKeyZone(k)) return true;
        if (key==Keys.Escape) { if (gmDrag==null && !gmAdding && gmPicked==null && !gmOptions && !GridIntro) return false; GridCancel(); gm.Used=true; GridDirty(); return true; }
        if (k==(Keys.Control|Keys.Z)) { GridBack(); return true; }
        if (gmPicked == null || gmOptions || gmDrag != null || !GridAllowed || (k & (Keys.Alt|Keys.Control))!=0) return false;
        int step=(k & Keys.Shift)!=0 ? 10 : 1;
        int dx=key==Keys.Left ? -step : key==Keys.Right ? step : 0;
        int dz=key==Keys.Up ? -step : key==Keys.Down ? step : 0;
        if (dx==0 && dz==0) return false;
        var p=gmPicked;
        Safe(() => GridCommit(GridStampNow(),p,() => {
            if (p.Shaped) { double mx=Math.Round(gv.DX(dx,dz)*gv.Scale),mz=Math.Round(gv.DZ(dx,dz)*gv.Scale); p.Shape(p.Points.Select(c => new[]{c[0]+mx,c[1]+mz}).ToList()); return; }
            p.X=GravelView.Metres((double)p.X+gv.DX(dx,dz)*gv.Scale); p.Z=GravelView.Metres((double)p.Z+gv.DZ(dx,dz)*gv.Scale);
        }));
        return true;
    }
    void GridTabs() {
        Tab("z list","LIST",853,175,126,46,!gmOpen,GridClose);
        Tab("z map","MAP",988,175,126,46,gmOpen,() => { if (!gmOpen) Safe(GridOpen); });
    }
    void GridPage() {
        if (previewMap!=null) { SharedPage(); return; }
        if (lining) { PinPage(); return; }
        if (handing) { HandPage(); return; }
        Title("ZONES",830); GridTabs();
        Hollow("zones back","BACK",1390,175,163,46,16,Back);
        var r=GridRect;
        N(Crew.Role=="guest" && gmSite=="" ? Lang.Of("Plain map") : gmSite=="" ? Lang.Of("No site yet") : gmSite,bold,21,White,267,253,238);
        if (!running && GridSites().Count>1)
            Hollow("gm site","NEXT SITE",511,230,139,46,15,() => { var l=GridSites(); if (l.Count>0) GridSetSite(l[(l.IndexOf(gmSite)+1)%l.Count]); });
        else T(Crew.Role=="guest" ? Crew.Synced ? "Host's map" : "Not synced" : gmBlocked ? "View only" : !gmLive ? "Offline" : game != null && game.Paused ? "Paused" : "Live",bold,16,gmBlocked ? Orange : Grey,511,253,0,138);
        Hollow("gm undo","UNDO",664,230,127,46,16,GridBack,GridAllowed && gmUndo.Ready(gmSite));
        Hollow("gm fit","FIT",801,230,88,46,16,() => GridFit(true));
        Step("gm minus",false,897,253,true,() => GridZoom(.8));
        Step("gm plus",true,946,253,true,() => GridZoom(1.25));
        Hollow("gm options",gmOptions ? "CLOSE" : "MAP OPTIONS",1002,230,190,46,15,() => { bool open=!gmOptions; GridCancel(); gmOptions=open; Invalidate(); });
        if (gmDrawing) Solid("gm draw","DRAW",1202,230,130,46,16,() => { GridCancel(); }); else Hollow("gm draw","DRAW",1202,230,130,46,16,() => { GridCancel(); gm.Used=true; gmDrawing=true; GridDirty(); },gmSite!="" && Crew.Role!="guest");
        Solid("gm add",gmAdding ? "CANCEL" : "NEW ZONE",1342,230,211,46,16,() => Safe(() => {
            bool begin=!gmAdding;
            GridCancel();
            if (begin) { GravelUndo.CheckCount(gmSite); gm.Zones=true; gm.Used=true; gmAdding=true; drawKind=Marks.Zone; GridDirty(); }
        }),GridAllowed);
        GridCanvas(r); var rs=GridSheet; if (Crew.Role=="guest" && !Crew.Synced) CrewNote(rs);
        if (gmGame) GamePanel(); else if (gmDrawing) DrawPanel(); else if (gmAdding) ZonePanel(); else if (gmOptions || GridIntro || (gmPicked != null && !gmFold)) GridPanel();
        if (Crew.Role!="guest" && photo!=null && photo.Ready && FitOkay && !(gmFold && gmPicked!=null && !gmOptions)) Hollow("gm share","SHARE",1258,175,122,46,15,SharePicture,!busy && !imageWaiting && photo.Checked);
        if (Crew.Role=="guest") Hollow("gm crew","CREW SYNC",1124,175,256,46,15,() => Go("crew")); else if (!(gmFold && gmPicked!=null && !gmOptions)) { if (gmGame) Solid("gm game","IN GAME",1124,175,124,46,15,GridCancel); else Hollow("gm game","IN GAME",1124,175,124,46,15,() => { GridCancel(); gm.Used=true; gmGame=true; GridDirty(); }); }
        if (gmFold && gmPicked!=null && !gmOptions && Crew.Role!="guest") Hollow("gm expand","EDIT ZONE",1130,175,240,46,15,() => gmFold=false);
        Box(268,850,844,79,6,Dark,Edge);
        GridLayer(267,"Zones",gm.Zones,() => { gm.Zones=!gm.Zones; GridCancel(); });
        GridLayer(425,"Players",gm.Players,() => gm.Players=!gm.Players);
        GridLayer(587,"Vehicles",gm.Vehicles,() => gm.Vehicles=!gm.Vehicles);
        GridLayer(760,"Names",gm.Names,() => gm.Names=!gm.Names);
        if (Crew.Role!="guest") GridLayer(918,"Drawings",gm.Drawings,() => { gm.Drawings=!gm.Drawings; DrawStop(); });
        if (gm.Coordinates && r.Contains(gmPoint)) {
            Box(rs.Right-326,792,316,48,6,Dark,Edge);
            T(GridPosition(GravelView.Metres(gv.WX(r,gmPoint)),GravelView.Metres(gv.WZ(r,gmPoint))),bold,16,White,rs.Right-20,816,2,296);
        }
        string help = busy || quiet ? status : imageWaiting ? "Loading picture" : gmWarning!="" ? gmWarning : Crew.Role=="guest" && !Crew.Synced ? "This is the plain map. The host has to allow Crew Sync before you see more." : Crew.Role=="guest" && !Crew.MayEdit ? "The host has locked the zones. You can look around and zoom." : selfBusy && photo==null ? "Placing your map from your save." : SelfTold ? selfSay : gmBlocked ? "Host a game or close Dirt Town to edit." :
            gmSite=="" ? "Load a site once to start." : PictureLoose ? "Your picture is not lined up yet. Do that first in Map Options, or zones end up in the wrong place." : gm.Locked ? "Unlock zones in Map Options to edit." :
            gmAdding && drawKind==Marks.Zone ? "Click around the place, corner by corner. Esc cancels." : gmAdding ? "Click the spot, then name your zone. Esc cancels." :
            gmPicked!=null && gmPicked.Shaped ? ShapeOld ? "Update Host Tools, so that zones with corners work in the game." : "Drag a white corner, or a small grey one to add one. Drag the zone to move it." :
            gmPicked!=null ? "Drag to move. Drag the edge to resize. Arrows move 1 m, Shift moves 10 m." :
            "Select a zone to edit it. Drag the ground to pan. Scroll to zoom.";
        T(help,text,17,gmAdding || gmWarning!="" || PictureLoose || SelfTold ? Yellow : Grey,280,907,0,820);
    }
    static string GridPosition(int x,int z) { return "X " + x + " m     Z " + z + " m"; }
    void GridLayer(float x,string label,bool on,Action change) {
        Tick("gm "+label,on,x+8,869,() => { change(); gm.Used=true; GridDirty(); });
        T(label,bold,16,on ? White : Grey,x+44,869,0,110);
    }
    void GridZoom(double by) {
        gm.Used=true; gv.Scale=Math.Max(GravelView.Min,Math.Min(GravelView.Max,gv.Scale*by)); GridDirty(); Invalidate();
    }
    void GridPanel() {
        Box(1157,286,396,644,16,Panel_,Edge);
        Hollow("gm fold",gmOptions ? "DONE" : "HIDE",1411,297,123,43,15,() => {
            if (gmOptions) gmOptions=false;
            else { gm.Used=true; gmFold=gmPicked!=null; GridDirty(); }
        });
        if (GridIntro) {
            UsePictureButtons(548);
            T("YOUR SITE MAP",head,21,White,1176,318,0,225);
            T("Select a zone to edit it.",bold,17,White,1176,400,0,358);
            T("Drag the grid to look around.",text,17,Grey,1176,441,0,358);
            T("Use New Zone to choose a spot.",text,17,Grey,1176,482,0,358);
            T("Sites with the same name share zones.",text,16,Grey,1176,785,0,358);
            return;
        }
        if (gmOptions) {
            if (Crew.Role!="guest") UsePictureButtons(722);
            GridSwitch("Keep my picture straight",676,gm.Straight,() => { gm.Straight=!gm.Straight; OrientMap(); });
            T("MAP OPTIONS",head,21,White,1176,318,0,225);
            GridSwitch("Follow Me",390,gm.Follow,() => { gm.Follow=!gm.Follow; if (gm.Follow) GridFollow(); });
            if (Crew.Role!="guest") GridSwitch("Lock Zones",454,gm.Locked,() => gm.Locked=!gm.Locked);
            GridSwitch("Show coordinates",518,gm.Coordinates,() => gm.Coordinates=!gm.Coordinates);
            T("Picture brightness",bold,17,White,1176,581,0,348);
            Step("gm dim",false,1176,620,gm.Brightness>20,() => { gm.Brightness-=10; GridDirty(); });
            T(gm.Brightness+"%",bold,18,White,1350,620,1);
            Step("gm bright",true,1490,620,gm.Brightness<100,() => { gm.Brightness+=10; GridDirty(); });
            T(photo!=null && photo.Auto ? "This map lines itself up, new after each save." : photo!=null && photo.Checked ? "The picture is locked in place." : "Sites with the same name share zones.",text,16,Grey,1176,898,0,358);
            return;
        }
        var p=gmPicked;
        T("EDIT ZONE",head,21,White,1176,318,0,225);
        N(p.Name,bold,20,White,1176,368,352);
        if (!GridAllowed) {
            T(Crew.Role=="guest" && !Crew.MayEdit ? "The host has locked the zones." : gm.Locked ? "Unlock zones in Map Options to edit." : "View only",text,17,Yellow,1176,425,0,356);
            return;
        }
        var stamp=GridStampNow();
        Action<Action> set=edit => Safe(() => GridCommit(stamp,p,edit));
        Hollow("gm rename","RENAME",1176,391,357,43,15,() => GridName(p,0,0));
        for (int i=0;i<Places.Colours.Length;i++) {
            string colour=Places.Colours[i][0]; float x=1178+78*i;
            Paint_("gm colour "+colour,colour,x,450,() => set(() => p.Colour=colour));
            if (Places.ColourOf(p)==colour) Box(x-4,446,42,42,6,null,White,2);
        }
        if (p.Shaped) { T("Size",bold,17,White,1176,526,0,130); T(Lang.Fill("{0} m² inside",Metres(p.Ground())),bold,17,White,1533,526,2,240); }
        else {
            T("Radius",bold,17,White,1176,526,0,130);
            Step("gm less",false,1310,526,p.R>5,() => set(() => p.R--));
            T(p.R+" m",bold,17,White,1419,526,1);
            Step("gm more",true,1490,526,p.R<300,() => set(() => p.R++));
        }
        T("Guests may spawn",bold,17,White,1176,578,0,350);
        Tab("gm none","NOTHING",1176,598,109,44,!p.Free && !p.Light,() => set(() => {p.Free=false; p.Light=false;}));
        Tab("gm light","LIGHT ONLY",1290,598,126,44,p.Light && !p.Free,() => { if (gmOldTools) Ask("Hold on","Update Host Tools to use Light Only.","OK",null); else set(() => {p.Light=true; p.Free=false;}); });
        Tab("gm any","ANYTHING",1421,598,112,44,p.Free,() => set(() => {p.Free=true; p.Light=false;}));
        GridSwitch("No cleanup",677,p.Keep,() => set(() => p.Keep=!p.Keep));
        GridSwitch("On",731,p.On,() => set(() => p.On=!p.On));
        int stay=p.Stay(),shorter=Place.Stays.LastOrDefault(v => v<stay),longer=Place.Stays.FirstOrDefault(v => v>stay); T("Name stays",bold,17,White,1176,785,0,130);
        Step("gm shorter",false,1310,785,shorter>0,() => set(() => p.Seconds=shorter==5?0:shorter)); T(Lang.Fill("{0} s",stay),bold,17,White,1419,785,1); Step("gm longer",true,1490,785,longer>0,() => set(() => p.Seconds=longer));
        Hollow("gm remove","REMOVE ZONE",1176,820,357,48,16,() => set(() => Places.View.Remove(p)));
        if (stay>5) { bool late=game!=null && game.State!="guest" && !game.Can.Contains(" times "); T(late?"Update Host Tools for longer names.":"It goes when they leave the zone.",text,15.5f,late?Orange:Grey,1176,896,0,357); }
    }
    void GridSwitch(string label,float y,bool value,Action change) {
        T(label,bold,17,White,1176,y,0,280);
        Toggle("gm "+label,value,1478,y-14,() => { change(); GridDirty(); });
    }

    bool ShapeOld { get { return game!=null && game.State!="guest" && !game.Can.Contains(" shapes "); } }      // this Host Tools passes over zones with corners
    bool DrawKeyZone(Keys k) {
        Keys key=k & Keys.KeyCode; if (key==Keys.Escape && markHeld==null) { sketch.Clear(); Invalidate(); return true; }
        return DrawKey(k);
    }
    void DrawZone(RectangleF r,Place p,bool hover,List<GridLabel> labels,List<RectangleF> reserved) {
        var at=zoneHeld==p && markHeld!=null?markHeld.Points:p.Points; var l=at.Select(MarkAt).ToArray(); if (l.Any(c => Math.Abs(c.X)>1e6 || Math.Abs(c.Y)>1e6)) return; var c1=p.On ? Shade(Places.ColourOf(p)) : Grey; bool picked=p==gmPicked;
        using (var brush=new SolidBrush(Color.FromArgb(p.On?50:16,c1))) g.FillPolygon(brush,l);
        using (var pen=new Pen(c1,picked?4:2) { LineJoin=System.Drawing.Drawing2D.LineJoin.Round }) { if (!p.On) pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash; g.DrawPolygon(pen,l); }
        var q=ZoneMiddle(p,at); if (r.Contains(q)) {
            GridDot(q.X,q.Y,13,picked?White:c1); T(!p.On?"–":p.Free?"+":p.Light?"L":"×",bold,18,Dark,q.X,q.Y,1); reserved.Add(new RectangleF(q.X-14,q.Y-14,28,28));
            if ((gm.Names && gv.Scale>=.32) || hover) labels.Add(new GridLabel {At=q,Name=p.Name+"  ·  "+Lang.Of(!p.On?"Off":p.Free?"ANYTHING":p.Light?"LIGHT ONLY":"NOTHING"),Hover=hover});
        }
        if (!picked || !GridAllowed || gmOptions) return;
        for (int i=0,j=l.Length-1;i<l.Length;j=i++) if (GridDistance(l[i],l[j])>44 && l.Length<Place.MostCorners) GridDot((l[i].X+l[j].X)/2,(l[i].Y+l[j].Y)/2,4.5f,Grey); foreach (var c in l) GridDot(c.X,c.Y,7,White);
    }

    class GridLabel { public PointF At; public string Name; public bool Hover; }
    void GridCanvas(RectangleF r) {
        var state=g.Save(); g.Plain();
        try {
            g.SetClip(r,System.Drawing.Drawing2D.CombineMode.Intersect);
            Box(r.X,r.Y,r.Width,r.Height,0,Dark,Edge);
            double step=Math.Pow(10,Math.Floor(Math.Log10(100/gv.Scale)));
            if (step*gv.Scale<20) step*=5;
            else if (step*gv.Scale<45) step*=2;
            double reach=Math.Sqrt(r.Width*r.Width+r.Height*r.Height)/2/gv.Scale;
            double firstX=Math.Ceiling((gv.X-reach)/step)*step;
            double firstZ=Math.Ceiling((gv.Z-reach)/step)*step;
            for (int i=0;i*step<=2*reach+step;i++) {
                double x=firstX+i*step,z=firstZ+i*step;
                var a=gv.Screen(r,x,gv.Z-reach); var b=gv.Screen(r,x,gv.Z+reach);
                Rule(a.X,a.Y,b.X,b.Y,Math.Abs(x)<step*.001?Grey:Edge,1);
                a=gv.Screen(r,gv.X-reach,z); b=gv.Screen(r,gv.X+reach,z);
                Rule(a.X,a.Y,b.X,b.Y,Math.Abs(z)<step*.001?Grey:Edge,1);
            }
            DrawGridPhoto(r);
            var labels=new List<GridLabel>();
            var vehicleLabels=new List<GridLabel>();
            var reserved=new List<RectangleF>();
            if (gm.Drawings && Crew.Role!="guest") DrawMarks(r,labels,reserved);
            var hover=gmDrawing || handing ? null : GridHit(gmPoint);
            if (gm.Zones) foreach (var p in Places.View.Where(z => z.Site==gmSite).OrderBy(z => z==gmPicked)) {
                var a=gmDrag; if (p.Shaped) { DrawZone(r,p,p==hover,labels,reserved); continue; }
                bool preview=a!=null && a.Travel && (a.Move || a.Resize) && a.Target==p;
                var q=gv.Screen(r,preview?a.NewX:p.X,preview?a.NewZ:p.Z);
                float radius=(float)(GravelView.Radius(preview?a.NewR:p.R)*gv.Scale);
                if (!r.IntersectsWith(new RectangleF(q.X-radius-15,q.Y-radius-15,2*radius+30,2*radius+30))) continue;
                var c=p.On ? Shade(Places.ColourOf(p)) : Grey;
                if (radius>2) {
                    using (var brush=new SolidBrush(Color.FromArgb(p.On?50:16,c))) g.FillEllipse(brush,q.X-radius,q.Y-radius,radius*2,radius*2);
                    using (var pen=new Pen(c,p==gmPicked?4:2)) {
                        if (!p.On) pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;
                        g.DrawEllipse(pen,q.X-radius,q.Y-radius,radius*2,radius*2);
                    }
                    if (p==gmPicked && radius>10) for (int k=0;k<4;k++)
                        GridDot(q.X+(k%2==0?radius*.707f:-radius*.707f),q.Y+(k<2?radius*.707f:-radius*.707f),5,White);
                }
                if (!r.Contains(q)) continue;
                GridDot(q.X,q.Y,13,p==gmPicked?White:c);
                T(!p.On?"–":p.Free?"+":p.Light?"L":"×",bold,18,Dark,q.X,q.Y,1);
                reserved.Add(new RectangleF(q.X-14,q.Y-14,28,28));
                if ((gm.Names && gv.Scale>=.32) || p==hover)
                    labels.Add(new GridLabel {At=q, Name=p.Name+"  ·  "+Lang.Of(!p.On?"Off":p.Free?"ANYTHING":p.Light?"LIGHT ONLY":"NOTHING"), Hover=p==hover});
            }
            if (GridHasDots) {
                if (gm.Vehicles) foreach (var m in GridGame.Machines) {
                    var q=gv.Screen(r,m.X,m.Z); if (!r.Contains(q)) continue;
                    if (gm.Players && m.Driver>=0 && GridGame.Players.Any(driver => driver.Place==m.Driver)) continue;
                    Box(q.X-10,q.Y-10,20,20,0,Dark,White,2);
                    reserved.Add(new RectangleF(q.X-11,q.Y-11,22,22));
                    bool nearVehicle=GridDistance(q,gmPoint)<=11;
                    if ((gm.Names && gv.Scale>=.32) || nearVehicle) vehicleLabels.Add(new GridLabel {At=q,Name=m.Name,Hover=nearVehicle});
                }
                if (gm.Players) foreach (var p in GridGame.Players) {
                    var car=GridGame.Machines.FirstOrDefault(m => m.Driver==p.Place);
                    var q=gv.Screen(r,car==null?p.X:car.X,car==null?p.Z:car.Z); if (!r.Contains(q)) continue;
                    GridDot(q.X,q.Y,8,p.Place==GridMe?Yellow:White);
                    reserved.Add(new RectangleF(q.X-9,q.Y-9,18,18));
                    bool nearPlayer=GridDistance(q,gmPoint)<=9;
                    if ((gm.Names && gv.Scale>=.32) || nearPlayer) labels.Add(new GridLabel {At=q,Name=p.Place==GridMe?Lang.Of("You"):p.Name,Hover=nearPlayer});
                }
            }
            if (Crew.Role=="guest" && Crew.Placed && !(GridHasDots && GridGame.Players.Any(p => p.Place==GridMe))) { var q=gv.Screen(r,Crew.MyX,Crew.MyZ); if (r.Contains(q)) { GridDot(q.X,q.Y,8,Yellow); reserved.Add(new RectangleF(q.X-9,q.Y-9,18,18)); labels.Add(new GridLabel {At=q,Name=Lang.Of("You")}); } }
            DrawSketch(r);
            labels.AddRange(vehicleLabels);
            if (!handing) reserved.Add(OnView(new RectangleF(267,849,852,81)));
            if (gm.Coordinates) reserved.Add(OnView(new RectangleF(GridSheet.Right-330,790,330,52)));
            float length=(float)(step*gv.Scale);
            float w=Math.Max(136,length+24);
            reserved.Add(new RectangleF(r.Left+8,r.Bottom-138,w,48));
            Box(r.Left+8,r.Bottom-138,w,48,6,Dark,Edge);
            float start=r.Left+8+(w-length)/2;
            Rule(start,r.Bottom-101,start+length,r.Bottom-101,White,2);
            Rule(start,r.Bottom-107,start,r.Bottom-101,White,2);
            Rule(start+length,r.Bottom-107,start+length,r.Bottom-101,White,2);
            T(step.ToString("0")+" m",bold,14,White,r.Left+8+w/2,r.Bottom-122,1);
            if (gmDrag!=null && gmDrag.Travel && (gmDrag.Move || gmDrag.Resize)) {
                reserved.Add(new RectangleF(r.Left+10,r.Top+10,410,38));
                Box(r.Left+10,r.Top+10,410,38,5,Dark,Yellow);
                T(gmDrag.Resize ? gmDrag.NewR+" m" : GridPosition(gmDrag.NewX,gmDrag.NewZ),bold,17,Yellow,r.Left+25,r.Top+29);
            }
            foreach (var label in labels.OrderByDescending(l => l.Hover)) {
                float width=Math.Min(370,Raw(label.Name,For(label.Name,bold),15)+20);
                for (int i=0;i<(label.Hover?30:8);i++) {
                    float x=i==0?label.At.X+18:i==1?label.At.X-width-18:label.At.X-width/2;
                    float y=label.At.Y-15+(i<2?0:(i%2==0?-1:1)*(i/2)*34);
                    var cell=new RectangleF(Math.Max(r.Left+3,Math.Min(r.Right-width-3,x)),y,width,30);
                    if (!r.Contains(cell) || reserved.Any(c => c.IntersectsWith(cell))) continue;
                    Box(cell.X,y,width,30,5,Dark,label.Hover?Yellow:Edge);
                    N(label.Name,bold,15,label.Hover?Yellow:White,cell.X+9,y+15,width-18);
                    reserved.Add(cell); break;
                }
            }
        } finally { g.Restore(state); }
    }
    void GridDot(float x,float y,float size,Color fill) {
        using (var b=new SolidBrush(fill)) g.FillEllipse(b,x-size,y-size,size*2,size*2);
        using (var pen=new Pen(Dark,2)) g.DrawEllipse(pen,x-size,y-size,size*2,size*2);
    }
}
