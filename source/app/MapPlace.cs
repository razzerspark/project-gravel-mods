// Lining up a picture by hand: move, size and turn it over the zones and vehicles. By landmarks is in MapPicture.cs.
// Nothing else ever moves the picture, so it stays where it was put. Made by razzerspark.
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Window {
    bool handing, handPicture=true, handDown; PointF handFrom; double handX,handZ; double[] handWas; bool handMirror,handChecked,handHand;
    // Everything that is known of the site: zones, drawings, and who is there
    bool GridAround(out double x0,out double x1,out double z0,out double z1) {
        double a=double.MaxValue,b=double.MinValue,c=a,d=b;
        Action<double,double,double> add=(x,z,r) => { a=Math.Min(a,x-r); b=Math.Max(b,x+r); c=Math.Min(c,z-r); d=Math.Max(d,z+r); };
        foreach (var p in Places.View.Where(p => p.Site==gmSite)) add(p.X,p.Z,p.Shaped?p.R:GravelView.Radius(p.R));
        foreach (var m in Marks.Of(gmSite)) foreach (var q in m.Points) add(q[0],q[1],0);
        if (GridHasDots) { foreach (var p in GridGame.Players) add(p.X,p.Z,0); foreach (var m in GridGame.Machines) add(m.X,m.Z,0); }
        x0=a; x1=b; z0=c; z1=d; return b>=a;
    }
    void StartHand() {
        if (photo==null || !FitOkay) return; GridCancel(); lining=false; pendingPin=null; handing=true; handPicture=true; handDown=false;
        handWas=new[]{photo.CX,photo.CZ,photo.Size,photo.Turn}; handMirror=photo.Mirrored; handChecked=photo.Checked; handHand=photo.Hand; OrientMap(); Invalidate();
    }
    void EndHand(bool keep) {
        if (!handing) return; handing=handDown=false;
        if (keep) { photo.Checked=true; photo.Hand=true; photo.Auto=false; }
        else { photo.CX=handWas[0]; photo.CZ=handWas[1]; photo.Size=handWas[2]; photo.Turn=handWas[3]; photo.Mirrored=handMirror; photo.Checked=handChecked; photo.Hand=handHand; }
        LayNow(); if (keep) ShowPicture(); GridDirty(); GridSave(); Invalidate();
    }
    // Bigger, smaller and turned around the middle of the view: put one landmark there first, then the rest falls into place.
    void HandChange(double by,double turn) {
        double size=photo.Size*by; if (!(size>.0005 && size<500)) return; double c=Math.Cos(turn),s=Math.Sin(turn),x=(photo.CX-gv.X)*by,z=(photo.CZ-gv.Z)*by;
        photo.CX=gv.X+c*x-s*z; photo.CZ=gv.Z+s*x+c*z; photo.Size=size; photo.Turn=Math.IEEERemainder(photo.Turn+turn,2*Math.PI); LayNow();
    }
    bool HandDown(PointF q) { if (!GridRect.Contains(q)) return false; down=focus=hot=""; handDown=true; handFrom=q; handX=handPicture?photo.CX:gv.X; handZ=handPicture?photo.CZ:gv.Z; Capture=true; return true; }
    void HandMove(PointF q) {
        double x=gv.DX(q.X-handFrom.X,q.Y-handFrom.Y),z=gv.DZ(q.X-handFrom.X,q.Y-handFrom.Y);
        if (handPicture) { photo.CX=Math.Max(-9e6,Math.Min(9e6,handX+x)); photo.CZ=Math.Max(-9e6,Math.Min(9e6,handZ+z)); alignment=photo.Fit(siteImage.Width,siteImage.Height); }
        else { gv.X=GravelView.Limit(handX-x); gv.Z=GravelView.Limit(handZ-z); }
        Invalidate();
    }
    bool HandKey(Keys k) {
        Keys key=k & Keys.KeyCode; if (key==Keys.Escape) { EndHand(false); return true; }
        double step=(k & Keys.Shift)!=0?10:1,x=key==Keys.Left?-step:key==Keys.Right?step:0,z=key==Keys.Up?-step:key==Keys.Down?step:0; if (x==0 && z==0) return false;
        photo.CX+=x; photo.CZ+=z; LayNow(); return true;
    }
    void LineUpTabs(bool hand) {
        T("LINE UP YOUR PICTURE",head,20,White,267,253,0,330);
        Tab("line pins","BY LANDMARKS",612,230,190,46,!hand,() => { if (hand) { EndHand(false); GridCancel(); lining=true; FramePins(); Invalidate(); } });
        Tab("line hand","BY HAND",810,230,150,46,hand,() => { if (!hand) { StopPins(); StartHand(); } });
    }
    void PinButtons() {
        Hollow("pins fit","FIT",1002,230,88,46,16,() => { FramePins(); Invalidate(); });
        var middle=new PointF(PinArea.X+PinArea.Width/2,PinArea.Y+PinArea.Height/2);
        Step("pins minus",false,1098,253,true,() => PinZoom(middle,.8)); Step("pins plus",true,1147,253,true,() => PinZoom(middle,1.25));
        T("Scroll to zoom, drag to move.",text,16,Grey,1206,253,0,345);
    }
    void HandPage() {
        Title("ZONES",830); GridTabs(); Hollow("hand leave","CANCEL",1390,175,163,46,16,() => EndHand(false));
        LineUpTabs(true); Hollow("hand fit","FIT",1002,230,88,46,16,() => { GridFit(true); });
        Step("gm minus",false,1098,253,true,() => GridZoom(.8)); Step("gm plus",true,1147,253,true,() => GridZoom(1.25));
        GridCanvas(GridRect); var r=GridRect; var flat=g.Plain(); float mx=r.X+r.Width/2,my=r.Y+r.Height/2; Rule(mx-14,my,mx+14,my,Yellow,2); Rule(mx,my-14,mx,my+14,Yellow,2); g.Transform=flat;
        Box(1157,286,396,644,16,Panel_,Edge); T("MOUSE DRAGS",head,18,White,1176,316);
        Tab("hand picture","THE PICTURE",1176,334,175,44,handPicture,() => { handPicture=true; Invalidate(); }); Tab("hand map","THE MAP",1358,334,175,44,!handPicture,() => { handPicture=false; Invalidate(); });
        double wide=photo.Size*siteImage.Width;
        T("Size",head,18,White,1176,412); T(Lang.Fill("{0} m wide",wide.ToString(wide<100?"0.0":"0",System.Globalization.CultureInfo.InvariantCulture)),bold,17,Yellow,1533,412,2,240);
        HandRow("size",430,new[]{"-5%","-0.5%","+0.5%","+5%"},n => HandChange(new[]{1/1.05,1/1.005,1.005,1.05}[n],0));
        T("Turn",head,18,White,1176,508); T((photo.Turn*180/Math.PI).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+"°",bold,17,Yellow,1533,508,2,240);
        HandRow("turn",526,new[]{"-5°","-0.5°","+0.5°","+5°"},n => HandChange(1,new[]{-5,-.5,.5,5}[n]*Math.PI/180));
        Hollow("hand quarter","TURN 90°",1176,582,175,44,14,() => HandChange(1,Math.PI/2)); Hollow("hand mirror","MIRROR",1358,582,175,44,14,() => { photo.Mirrored=!photo.Mirrored; LayNow(); });
        Words("Drag a landmark on the picture to the yellow cross. Size and turn work around the cross, so that landmark stays put. The arrow keys move it 1 m, with Shift 10 m.",text,16.5f,Grey,1176,646,357);
        Words("Your zones and vehicles are drawn on top. When they lie where they belong, you are done.",text,16.5f,White,1176,768,357);
        Solid("hand done","DONE, LOCK IT",1176,862,357,48,17,() => EndHand(true));
    }
    void HandRow(string id,float y,string[] names,Action<int> go) { for (int i=0;i<4;i++) { int n=i; Hollow("hand "+id+" "+i,names[i],1176+91*i,y,84,44,15,() => go(n)); } }
}
