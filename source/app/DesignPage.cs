// Project Gravel Mod Manager: the page where a design for Live Dash is made. On the left the phone as it will look, to drag the tiles about on,
// on the right what can be changed. Every click goes to the phone straight away, and every click can be taken back. Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

partial class Window {
    string dTab = "design", dFor = "", dSel = "", dCar = "", dHeld = "", dOver = "", dBefore = ""; int dPage; string dBig = "";      // "pad" or "pc" while that is looked at
    bool dCard, dLying, dMoved, dSizing; PointF dFrom; List<DashTile> dTry; readonly List<KeyValuePair<string, RectangleF>> dRects = new List<KeyValuePair<string, RectangleF>>(); RectangleF dGrip; float dCell, dRow; DashTile dWas;
    static string Num(double? v) { return v == null ? "" : v.Value.ToString("0.##", CultureInfo.CurrentCulture); }
    DashDesign DNow { get { return DashDesigns.Of(dFor); } }
    void DEdit(string kind, Action<DashDesign> a) { DashDesigns.Change(kind, s => { DashOwn o; a(dFor != "" && s.own.TryGetValue(dFor, out o) && o.design != null ? o.design : s.main); }); Invalidate(); }
    List<DashTile> DTiles(DashDesign d, bool change = false) { if (dPage >= d.pages.Count) dPage = d.pages.Count - 1; var p = d.pages[Math.Max(0, dPage)]; if (DGrid(d) > 0) { bool pc = dBig == "pc"; var l = DashDesigns.ForGrid(p, pc); if (change) { if (pc) p.m = l; else p.t = l; } return l; } if (dLying && p.l == null && change) p.l = p.p.Select(t => t.Copy()).ToList(); return dLying && p.l != null ? p.l : p.p; }
    int DGrid(DashDesign d) { return dBig == "pad" ? d.pad : dBig == "pc" ? d.pc : 0; }      // 4 or 5 while such a grid is on the screen
    void DTile(string kind, Action<DashTile> a) { string k = dSel; DEdit(kind, d => { var t = DTiles(d, true).FirstOrDefault(x => x.k == k); if (t != null) a(t); }); }

    void LookPage() {
        if (dFor != "" && !DashDesigns.See(s => s.own.ContainsKey(dFor) && s.own[dFor].design != null)) dFor = ""; var d = DNow; if (dPage >= d.pages.Count) dPage = d.pages.Count - 1; if (dTry == null && !DTiles(d).Any(t => t.k == dSel)) dSel = "";
        Title("MY DASHBOARD", 1080); Hollow("design undo", "UNDO", 1096, 175, 130, 46, 16, () => { DashDesigns.Undo(); Invalidate(); }, DashDesigns.CanUndo); Hollow("design redo", "REDO", 1238, 175, 130, 46, 16, () => { DashDesigns.Redo(); Invalidate(); }, DashDesigns.CanRedo); Hollow("look back", "BACK", 1390, 175, 163, 46, 16, Back);
        float x = 267; foreach (var t in new[] { "design|READINGS", "look|LOOK", "cars|VEHICLES", "share|SHARE" }) { var a = t.Split('|'); Tab("design tab " + a[0], a[1], x, 232, 146, 48, dTab == a[0], () => { dTab = a[0]; dSel = ""; scroll["look"] = 0; Invalidate(); }); x += 152; }
        bool own = dFor != ""; if (own) { Tab("design all", "BACK TO ALL VEHICLES", 1130, 232, 244, 48, false, () => { dFor = ""; dPage = 0; dSel = ""; Invalidate(); }); N(Lang.Fill("Only for {0}", CarName(dFor)), bold, 17, Yellow, 890, 256, 228); } else N("One design for every vehicle.", text, 17, Grey, 890, 256, 480);
        T("Use it", text, 16, Grey, 1490, 256, 2, 110); bool on = DashDesigns.On; Toggle("design on", on, 1499, 242.5f, () => { DashDesigns.Use(!on); Invalidate(); });
        DPhone(d); if (dTab == "design") DPages(d); else if (dTab == "look") DLook(d); else if (dTab == "cars") DCars(); else DShare(d);
    }

    // ---- the phone on the left
    void DPhone(DashDesign d) {
        Tab("design up", "UPRIGHT", 267, 292, 111, 42, !dLying, () => { dLying = false; dBig = ""; Invalidate(); }); Tab("design lying", "LYING DOWN", 383, 292, 111, 42, dLying && dBig == "", () => { dLying = true; dBig = ""; Invalidate(); }); Tab("design pad", "IPAD", 499, 292, 111, 42, dBig == "pad", () => { dBig = "pad"; dLying = true; Invalidate(); }); Tab("design pc", "PC SCREEN", 615, 292, 112, 42, dBig == "pc", () => { dBig = "pc"; dLying = true; Invalidate(); });
        N(!on_(d) && DashDesigns.No > 0 ? "Switched off: the phone has its own layout." : Dash.Phones > 0 ? "Your phone changes while you click." : on_(d) ? "Your phone gets this as soon as it is connected." : "Change something and the phone shows it.", text, 15.5f, Dash.Phones > 0 ? Green : Grey, 267, 932, 460);
        dRects.Clear(); dGrip = RectangleF.Empty; var was = g.Fix(497, 626, true); if (dBig != "") Phone_(d, dPage, true, 267, dBig == "pc" ? 372 : 344, 460, dBig == "pc" ? 274 : 330, true, dBig); else if (dLying) Phone_(d, dPage, true, 267, 520, 460, 212, true); else Phone_(d, dPage, false, 360, 344, 274, 572, true); g.Transform = was;
        if (dBig != "") { DGridBar(d); return; }
        if (dLying) { N(d.pages[dPage].l == null ? "As upright until you change something here." : "This page has its own layout lying down.", text, 16, Grey, 267, 780, 460); if (d.pages[dPage].l != null) Hollow("design same", "SAME AS UPRIGHT", 267, 800, 220, 44, 15, () => DEdit("", x => x.pages[dPage].l = null)); }
    }
    // how many readings there is room for on an iPad and on the PC's screen: one click, and one more click fills what is empty
    void DGridBar(DashDesign d) {
        bool pc = dBig == "pc"; int grid = DGrid(d);
        T("HOW MANY FIT?", head, 19, White, 267, 706); float x = 267; foreach (int n in DashDesigns.Grids) { int to = n; Tab("design grid " + n, n == 0 ? "LIKE THE PHONE" : n + " × " + n, x, 724, n == 0 ? 176 : 132, 46, (pc ? d.pc : d.pad) == n, () => { DEdit("", y => { if (pc) y.pc = to; else y.pad = to; }); dSel = ""; Invalidate(); }); x += n == 0 ? 182 : 138; }
        if (grid == 0) N(pc ? "The same readings as on the phone, laid out for a monitor." : "The same readings as on the phone, laid out for an iPad.", text, 16, Grey, 267, 794, 460);
        Hollow("design show", pc ? "OPEN IT ON THIS PC" : "CONNECT YOUR IPAD", 267, 868, 450, 44, 15.5f, () => { if (pc) DashOpen(); else PhoneCode(); }); if (grid == 0) return;
        var have = DTiles(d); int room = DashDesigns.Room(have, grid); N(room > 0 ? Lang.Fill("Room for {0} more. Click them in the list, or fill it up.", room) : room == 0 ? "It is full." : "More than fits: they get smaller.", text, 16, Grey, 267, 794, 460);
        Hollow("design fill", "FILL IT UP", 267, 814, 176, 46, 15.5f, () => { DEdit("", y => DFill(DTiles(y, true), DGrid(y))); Invalidate(); }, room > 0); if ((pc ? d.pages[dPage].m : d.pages[dPage].t) != null) Hollow("design padsame", "START FROM THE PHONE", 449, 814, 268, 46, 15, () => { DEdit("", y => { if (pc) y.pages[dPage].m = null; else y.pages[dPage].t = null; }); dSel = ""; });
    }
    internal static void DFill(List<DashTile> l, int grid) { foreach (string k in DEasy) { if (DashDesigns.Room(l, grid) < 1) return; if (!DashDesigns.IsPart(k) && l.All(t => t.k != k)) l.Add(new DashTile { k = k, w = 1, z = 2 }); } }
    static bool on_(DashDesign d) { return DashDesigns.On; }
    string DSay(string k) {                               // what the game says right now, else a sample
        if (dCard) return DashDesigns.Sample(k); var s = Dash.Now; double v; string w; if (s.Driving && s.Values.TryGetValue(k, out v) && DashDesigns.IsNumber(k)) { if (k == "payloadTonnes") v *= DashDesigns.See(st => { DashOwn o; return st.own.TryGetValue(s.Id, out o) && o.says != null && o.really != null ? o.really.Value / o.says.Value : 1; }); return v.ToString(k == "trip" ? "0.000" : k == "rpm" ? "0" : "0.0", CultureInfo.InvariantCulture); }
        return s.Driving && s.Where.TryGetValue(k, out w) && w != "" ? w : DashDesigns.Sample(k);
    }
    static Color Hex(string c) { return ColorTranslator.FromHtml(c); }
    void Lay(string s, Face f, float px, Color c, float x, float mid, int align = 0) { g.Put(s, For(s, f), px, c, x, mid, align, Tight); }
    void Snug(string s, Face f, float px, Color c, float x, float mid, float most, int align = 0) { float w = g.Wide(s, For(s, f), px, Tight); if (w > most) px *= most / w; Lay(s, f, px, c, x, mid, align); }
    // touch: this is the one to drag on. Else it is only a picture of it
    void Phone_(DashDesign d, int page_, bool lying, float x, float y, float w, float h, bool touch, string big_ = "") { bool pad = big_ != "";
        var th = DashDesigns.Theme(d.look); Color back = Hex(th[0]), tile = Hex(th[1]), line = Hex(th[2]), ink = Hex(th[3]), quiet = Hex(th[4]); float s = big_ == "pc" ? w / 900 : pad ? w / 800 : lying ? w / 844 : w / 390, e = 8 * s; bool night = d.look == "red" || d.look == "amber"; Color accent = night ? ink : d.look == "day" ? Hex("#975900") : Hex("#ffcb02");
        Box(x - 7, y - 7, w + 14, h + 14, 14, Dark, White, 2); using (var b = new SolidBrush(back)) g.FillRectangle(b, x, y, w, h);
        var page = d.pages[Math.Min(page_, d.pages.Count - 1)]; float px = x + e, py, pw, ph; int tabs = d.pages.Count + 1;
        if (lying && !pad) { float side = 92 * s; py = y + e; pw = w - side - 2 * e; ph = h - 2 * e; float th_ = (h - (tabs + 1) * e) / tabs; for (int i = 0; i < tabs; i++) PTab(d, i, page_, x + w - side + e / 2, y + e + i * (th_ + e), side - e * 1.5f, th_, s, tile, line, ink, night, touch); }
        else { float foot = 64 * s; Lay("● LIVE", bold, 12 * s, d.look == "day" ? Hex("#006440") : night ? ink : Hex("#72e6af"), px, y + 16 * s); Snug(Dash.Now.Driving && !dCard ? Dash.Now.Name : "Hauler", bold, 15 * s, ink, px + 62 * s, y + 16 * s, w * .7f); py = y + 30 * s; pw = w - 2 * e; ph = h - foot - 30 * s; if (pad) ph -= e; float each = (w - (tabs + 1) * e) / tabs; for (int i = 0; i < tabs; i++) PTab(d, i, page_, x + e + i * (each + e), y + h - foot + e, each, foot - 2 * e, s, tile, line, ink, night, touch); }
        int grid = big_ == "pc" ? d.pc : pad ? d.pad : 0; var list = touch && dTry != null ? dTry : grid > 0 ? DashDesigns.ForGrid(page, big_ == "pc") : lying && page.l != null ? page.l : page.p; int cols = grid > 0 ? grid : lying ? 4 : 2; var cells = DashDesigns.Pack(list, cols, grid > 0); int rows = Math.Max(1, cells.Count == 0 ? 1 : cells.Max(c => c.Y + c.H)); float cw = (pw - (cols - 1) * e) / cols, rh = (ph - (rows - 1) * e) / rows; bool more = rh < 26 * s; if (more) rh = 33 * s;
        if (touch) { dCell = g.At(new RectangleF(0, 0, 200, 200)).Width / 200 * (cw + e); dRow = g.At(new RectangleF(0, 0, 200, 200)).Width / 200 * (rh + e); }
        if (list.Count == 0) { Lay("This page is empty.", bold, 20 * s, quiet, x + w / 2, y + h * .45f, 1); if (touch) Lay("Add readings on the right.", text, 17 * s, quiet, x + w / 2, y + h * .45f + 26 * s, 1); }
        for (int i = 0; i < list.Count; i++) {
            var c = cells[i]; var r = new RectangleF(px + c.X * (cw + e), py + c.Y * (rh + e), c.W * cw + (c.W - 1) * e, c.H * rh + (c.H - 1) * e); if (r.Y >= py + ph - 4 * s) continue; if (r.Bottom > py + ph) r.Height = py + ph - r.Y; string k = list[i].k; bool mine = touch && (k == dSel || Hot("design add " + k));
            Box(r.X, r.Y, r.Width, r.Height, 0, tile, mine ? Yellow : line, mine ? 2.4f : 1); PTile(list[i], r, s, d, ink, quiet, line, accent, th[1], night);
            if (touch) { dRects.Add(new KeyValuePair<string, RectangleF>(k, g.At(r))); if (k == dSel && dTab == "design") { float q = 15; Box(r.Right - q, r.Bottom - q, q, q, 0, Yellow, null); using (var p = new Pen(Dark, 1.6f)) { g.DrawLine(p, r.Right - 11, r.Bottom - 4, r.Right - 4, r.Bottom - 11); g.DrawLine(p, r.Right - 7, r.Bottom - 4, r.Right - 4, r.Bottom - 7); } dGrip = RectangleF.Inflate(g.At(new RectangleF(r.Right - q, r.Bottom - q, q, q)), 5, 5); } }
        }
        if (more && touch) Lay("There is more below: the phone scrolls.", bold, 14 * s, accent, x + w / 2, py + ph + 2 * s, 1);
        // grade sticks, as an example, where they are chosen and on a page that is about them
        if (dTab == "look" && touch || !touch && list.Any(t => t.k == "cut")) PSticks(d.grade, x, y, w, h, s, lying);
    }
    void PSticks(string how, float x, float y, float w, float h, float s, bool lying) {
        var c = Hex("#ad79ed"); if (how == "edge") { float q = 6 * s; using (var b = new SolidBrush(c)) { g.FillRectangle(b, x, y, w, q); g.FillRectangle(b, x, y + h - q, w, q); g.FillRectangle(b, x, y, q, h); g.FillRectangle(b, x + w - q, y, q, h); } Box(x + w / 2 - 38 * s, y, 76 * s, 22 * s, 0, c, null); Lay("Purple", bold, 13 * s, Dark, x + w / 2, y + 11 * s, 1); }
        else if (how == "corner") { Box(x + w - 86 * s, y, 86 * s, 34 * s, 0, c, null); Lay("Purple", bold, 16 * s, Dark, x + w - 43 * s, y + 17 * s, 1); }
        else if (how == "words") { if (lying) return; Lay("On Purple sticks", bold, 14 * s, c, x + w - 10 * s, y + 16 * s, 2); }
        else if (how == "strip") { Box(x, y, 58 * s, h, 0, c, null); Lay("P", bold, 30 * s, Dark, x + 29 * s, y + h / 2, 1); }
    }
    void PTab(DashDesign d, int i, int now, float x, float y, float w, float h, float s, Color tile, Color line, Color ink, bool night, bool touch) {
        bool here = i == now, last = i == d.pages.Count; Box(x, y, w, h, 0, here ? night ? line : Hex("#ffcb02") : tile, here && night ? ink : line, 1); Snug(last ? "More" : d.pages[i].name, bold, 15 * s, here && !night ? Dark : ink, x + w / 2, y + h / 2, w - 4 * s, 1); if (touch && !last) Spot_("design phone page " + i, x, y, w, h, () => { dPage = i; dSel = ""; Invalidate(); });
    }
    void PTile(DashTile t, RectangleF r, float s, DashDesign d, Color ink, Color quiet, Color line, Color accent, string back, bool night) {
        float pad = 11 * s, small = Math.Max(11 * s, Math.Min(18 * s, r.Height * .1f)); string k = t.k; var c = t.c != "" && !night ? DashDesigns.Readable(t.c, back) : ink; float mid = r.Y + r.Height / 2;
        if (k == "picture") { var i = Pic("stock_hauler"); if (i != null) Pic(i, r.X + r.Width / 2, mid, Math.Min(r.Width * .72f / i.Width, r.Height * .6f / i.Height), accent); return; }
        if (k == "map") {
            using (var p = new Pen(line, 1)) { for (int i = 1; i < 6; i++) { g.DrawLine(p, r.X + r.Width * i / 6, r.Y, r.X + r.Width * i / 6, r.Bottom); if (r.Y + r.Width * i / 6 < r.Bottom) g.DrawLine(p, r.X, r.Y + r.Width * i / 6, r.Right, r.Y + r.Width * i / 6); } }
            float q = Math.Min(r.Width, r.Height) * .2f; using (var p = new Pen(Green, 1.6f)) g.DrawEllipse(p, r.X + r.Width * .24f - q, mid - q, q * 2, q * 2); using (var p = new Pen(Red, 1.6f)) g.DrawEllipse(p, r.X + r.Width * .74f - q * .8f, mid - q * .3f, q * 1.6f, q * 1.6f); using (var b = new SolidBrush(accent)) g.FillEllipse(b, r.X + r.Width / 2 - 6 * s, mid - 6 * s, 12 * s, 12 * s); Lay("Live map", bold, 14 * s, ink, r.X + pad, r.Y + 18 * s); return;
        }
        if (k == "cut") {
            float gw = Math.Min(58 * s, r.Width * .16f); var cut = night ? ink : Hex(d.look == "day" ? "#b3261e" : "#ff6f5f"); Box(r.X + pad, r.Y + pad, gw, r.Height - 2 * pad, 0, Color.FromArgb(40, quiet), line, 1); using (var b = new SolidBrush(ink)) g.FillRectangle(b, r.X + pad - 4 * s, mid - 1, gw + 8 * s, 2); using (var b = new SolidBrush(cut)) g.FillRectangle(b, r.X + pad + 3 * s, r.Y + r.Height * .3f, gw - 6 * s, 9 * s);
            float tx = r.X + pad * 2 + gw; Snug("CUT 0.12 m", bold, Math.Min(r.Height * .34f, 70 * s), cut, tx, mid - 6 * s, r.Right - tx - pad); Snug("PURPLE STICKS", bold, small, d.grade == "words" ? DashDesigns.Readable("#ad79ed", back) : quiet, tx, mid + Math.Min(r.Height * .22f, 34 * s), r.Right - tx - pad); return;
        }
        string v = k == "place" ? DSay("site") + " · " + DSay("zone") : DSay(k), unit = DashDesigns.Unit(k), name = k == "place" ? "Where you are" : DashDesigns.Name(k); float much = d.size == "Small" ? .72f : d.size == "Big" ? 1 : .88f, left = r.X + pad, room = r.Width - 2 * pad; double n, full = DashDesigns.Full(k); double.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out n);
        double most = k == "payloadTonnes" && Dash.Now.Driving && !dCard ? DashDesigns.See(st => { DashOwn o; return st.own.TryGetValue(Dash.Now.Id, out o) && o.full != null ? o.full.Value : full; }) : full; float part = most > 0 ? (float)Math.Max(0, Math.Min(1, Math.Abs(n) / most)) : 0;
        if (t.s == "dial") { float q = Math.Min(r.Height * .74f, room * .42f); using (var p = new Pen(line, q * .1f)) g.DrawArc(p, left, mid - q / 2, q, q, 135, 270); if (part > 0) using (var p = new Pen(t.c == "" || night ? accent : c, q * .1f)) g.DrawArc(p, left, mid - q / 2, q, q, 135, 270 * part); left += q + pad; room -= q + pad; }
        if (t.s == "beer") { float q = Math.Min(r.Height * .82f, room * .4f / .74f); Glass(left, mid - q / 2, q, part, quiet, night ? quiet : Hex("#f0a81c"), night ? ink : Hex("#fff6db")); left += q * .74f + pad; room -= q * .74f + pad; }
        float cap = r.Height * (t.s == "bar" ? .4f : .48f) * much, w1 = g.Wide(v, For(v, bold), 100, Tight), w2 = unit == "" ? 0 : g.Wide(" " + unit, bold, 42, Tight), big = Math.Max(8 * s, Math.Min(cap, room / (w1 + w2) * 100)); float block = small * 1.25f + big * .95f + (t.s == "bar" ? r.Height * .13f : 0), top = mid - block / 2;
        Snug(name.ToUpperInvariant(), bold, small, quiet, left, top + small * .6f, room); float at = top + small * 1.25f + big * .48f; Lay(v, bold, big, c, left, at); if (unit != "") Lay(unit, bold, Math.Max(9 * s, big * .42f), quiet, left + g.Wide(v, For(v, bold), big, Tight) + big * .12f, at + big * .14f);
        if (t.s == "bar") { float bh = Math.Max(5 * s, r.Height * .07f), by = at + big * .5f + r.Height * .05f; if (by + bh > r.Bottom - 2) by = r.Bottom - 2 - bh; using (var b = new SolidBrush(line)) g.FillRectangle(b, left, by, room, bh); using (var b = new SolidBrush(t.c == "" || night ? accent : c)) g.FillRectangle(b, left, by, room * part, bh); }
    }
    void Glass(float x, float y, float h, float full, Color glass, Color beer, Color foam) {
        float k = h / 124; Func<float, float, PointF> p = (a, b) => new PointF(x + a * k, y + b * k); float top = 116 - full * 98, slant = (112 - top) / 98 * 5; if (top > 110) top = 110;
        using (var b = new SolidBrush(beer)) g.FillPolygon(b, new[] { p(19 - slant, top), p(61 + slant, top), p(61, 113), p(57, 118), p(23, 118), p(19, 113) });
        using (var n = new Pen(glass, 4 * k)) { g.DrawLines(n, new[] { p(66, 34), p(80, 36), p(86, 46), p(86, 72), p(80, 82), p(64, 84) }); g.DrawPolygon(n, new[] { p(14, 14), p(66, 14), p(61, 112), p(56, 118), p(24, 118), p(19, 112) }); }
        if (full > .02f) using (var b = new SolidBrush(foam)) foreach (var f in new[] { new[] { 20, 7 }, new[] { 31, 9 }, new[] { 43, 8 }, new[] { 54, 9 }, new[] { 62, 6 } }) g.FillEllipse(b, x + (f[0] - f[1]) * k, y + (top - f[1]) * k, f[1] * 2 * k, f[1] * 2 * k);
    }

    // ---- the hand on the phone: a click picks a tile, dragging it puts it somewhere else, its corner makes it bigger
    bool DDown(PointF q) {
        if (page != "look" || ask != null || dTab != "design") return false; if (dSel != "" && dGrip.Contains(q)) { dSizing = true; dBefore = ""; dHeld = dSel; dWas = DTiles(DNow).First(t => t.k == dSel).Copy(); dTry = DTiles(DNow).Select(t => t.Copy()).ToList(); dFrom = q; dMoved = false; return true; }
        foreach (var r in dRects) if (r.Value.Contains(q)) { dBefore = dSel; dHeld = dSel = r.Key; dTry = DTiles(DNow).Select(t => t.Copy()).ToList(); dFrom = q; dMoved = dSizing = false; dOver = ""; down = ""; focus = ""; Invalidate(); return true; } return false;
    }
    bool DMove(PointF q, bool pressed) {
        if (dHeld == "") { if (page == "look" && ask == null && dTab == "design" && (dGrip.Contains(q) && dSel != "" || dRects.Any(r => r.Value.Contains(q)))) { Cursor = dGrip.Contains(q) && dSel != "" ? Cursors.SizeNWSE : Cursors.SizeAll; if (hot != "") { hot = ""; Invalidate(); } return true; } return false; }
        if (!pressed) { DUp(); return true; } if (!dMoved && Math.Abs(q.X - dFrom.X) + Math.Abs(q.Y - dFrom.Y) < 6) return true; dMoved = true; int i = dTry.FindIndex(t => t.k == dHeld); if (i < 0) return true;
        if (dSizing && DGrid(DNow) > 0) { float w = Math.Min(DGrid(DNow), dWas.w) + (q.X - dFrom.X) / Math.Max(1, dCell), h = DashDesigns.GridRows[dWas.z] + (q.Y - dFrom.Y) / Math.Max(1, dRow); dTry[i].w = w < 1.5f ? 1 : w >= 3 ? 4 : 2; dTry[i].z = h < 1.5f ? 2 : 3; Invalidate(); return true; }
        if (dSizing) { int cols = Math.Min(dLying ? 4 : 2, dWas.w), rows = DashDesigns.Rows[dWas.z]; float w = cols + (q.X - dFrom.X) / Math.Max(1, dCell), h = rows + (q.Y - dFrom.Y) / Math.Max(1, dRow); dTry[i].w = w < 1.5f ? 1 : dLying && w >= 3 ? 4 : 2; dTry[i].z = h < 2.5f ? 1 : h < 4 ? 2 : 3; Invalidate(); return true; }
        string over = ""; foreach (var r in dRects) if (r.Value.Contains(q)) over = r.Key; if (over == dOver) return true; dOver = over; int to = dTry.FindIndex(t => t.k == over); if (over == "" || over == dHeld || to < 0) return true; var mine = dTry[i]; dTry.RemoveAt(i); dTry.Insert(to, mine); Invalidate(); return true;
    }
    bool DUp() { if (dHeld == "") return false; var l = dTry; bool moved = dMoved; if (!moved && !dSizing && dBefore == dSel) dSel = ""; dHeld = dOver = ""; dTry = null; dMoved = dSizing = false; if (moved && l != null) DEdit("", d => { var o = DTiles(d, true); o.Clear(); o.AddRange(l); }); Invalidate(); return true; }
    bool DKeys(Keys k) {
        if (page != "look" || ask != null) return false; if (k == (Keys.Control | Keys.Z)) { DashDesigns.Undo(); Invalidate(); return true; } if (k == (Keys.Control | Keys.Y)) { DashDesigns.Redo(); Invalidate(); return true; } if (dTab != "design" || dSel == "" || focus != "") return false;
        if (k == Keys.Delete) { DOut(); return true; } int by = k == Keys.Left || k == Keys.Up ? -1 : k == Keys.Right || k == Keys.Down ? 1 : 0; if (by == 0) return false; string s = dSel; DEdit("", d => { var l = DTiles(d, true); int i = l.FindIndex(t => t.k == s), to = i + by; if (i < 0 || to < 0 || to >= l.Count) return; var t_ = l[i]; l.RemoveAt(i); l.Insert(to, t_); }); return true;
    }
    void DOut() { string k = dSel; dSel = ""; DFlip(k); }

    // ---- the pages and what is on them
    // one long list: a click switches a reading on, one more switches it off. The most used ones come first
    static readonly string[] DEasy = { "speed", "gear", "payloadTonnes", "picture", "map", "cut", "rpm", "engineLoad", "incline", "roll", "place", "trip", "bedAngle", "trackSpeed", "material", "throttle", "brake", "grade", "gradeGroup", "gradeDiff", "nearGroup", "nearSticks", "gradeMode", "gradeTilt", "holdGrade", "holdHeight", "holdOffset", "tiltLock", "bladeLift", "bladePitch", "bladeTurn", "bladeTilt", "boomAngle", "stickAngle", "bucketTurn", "slewAngle", "armAngle", "bend", "gateAngle", "hookSwing", "hookSlide", "hookLocked", "vibration", "site", "zone", "zoneRule", "nearest", "position" };
    internal static string[] DList { get { return DEasy.Concat(DashDesigns.Keys.Where(k => !DEasy.Contains(k))).ToArray(); } }
    bool dMore;
    void DPages(DashDesign d) {
        const float L = 745, R = 1553; float low = dMore ? 114 : 62; Box(L, 292, R - L, low, 14, Panel_, Edge); float x = L + 10; for (int i = 0; i < d.pages.Count; i++) { int n = i; Tab("design page " + i, d.pages[i].name.ToUpperInvariant(), x, 300, 98, 46, i == dPage, () => { dPage = n; dSel = ""; Invalidate(); }); x += 102; }
        if (d.pages.Count < DashDesigns.MostPages) Hollow("design more", "+ PAGE", x, 300, 88, 46, 14, () => { DEdit("", y => y.pages.Add(new DashPage { name = "Page " + (y.pages.Count + 1) })); dPage = DNow.pages.Count - 1; dSel = ""; }); Tab("design pageset", "EDIT PAGE", R - 98, 300, 88, 46, dMore, () => { dMore = !dMore; Invalidate(); });
        if (dMore) {
            Hollow("design name", "RENAME", L + 12, 352, 104, 42, 14.5f, () => AskLine("Name of this page", "Up to 12 letters. It stands on the button at the bottom of the phone.", d.pages[dPage].name, "USE IT", t => { if (t.Trim() == "") throw new Oops("A page needs a name. Nothing was changed."); DEdit("", y => y.pages[dPage].name = t); }, false, 12));
            Action<int> move = by => { DEdit("", y => { var p = y.pages[dPage]; y.pages.RemoveAt(dPage); y.pages.Insert(dPage + by, p); }); dPage += by; }; Hollow("design left", "<", L + 121, 352, 50, 42, 18, () => move(-1), dPage > 0); Hollow("design right", ">", L + 175, 352, 50, 42, 18, () => move(1), dPage < d.pages.Count - 1); Hollow("design drop", "DELETE", L + 230, 352, 92, 42, 14.5f, () => { DEdit("", y => y.pages.RemoveAt(dPage)); dPage = Math.Max(0, dPage - 1); dSel = ""; }, d.pages.Count > 1);
            T("Comes by itself", text, 16, Grey, L + 478, 373, 2, 142); x = L + 488; foreach (var w in new[] { "|NEVER", "grade|GRADE", "load|LOADING", "tip|TIPPING" }) { var a = w.Split('|'); Tab("design when " + a[0], a[1], x, 352, 75, 42, d.pages[dPage].when == a[0], () => { DEdit("", y => { if (a[0] != "") { foreach (var p in y.pages) if (p.when == a[0]) p.when = ""; y.smart = true; } y.pages[dPage].when = a[0]; }); }); x += 78; }
        }
        float from_ = 292 + low + 8; var t_ = dSel == "" ? null : (dTry ?? DTiles(d)).FirstOrDefault(q => q.k == dSel); Box(L, from_, R - L, 950 - from_, 14, Panel_, t_ != null ? Yellow : Edge); if (t_ != null) { DOne(t_, d, from_); return; }

        T("WHAT DO YOU WANT TO SEE?", head, 21, White, L + 18, from_ + 25, 0, 400); T("Click to switch on. Click again to switch off.", text, 16, Grey, R - 18, from_ + 25, 2, 372); Rule(L + 18, from_ + 48, R - 18, from_ + 48, Edge);
        float top = from_ + 54, high = 944 - top, view = high * sheet.KY, room = (R - L - 44) * sheet.KX; const float row = 54; int cols = Math.Max(1, (int)(room / 370)); var have = DTiles(d); var keys = DList; var inside = new RectangleF(L + 6, top, R - L - 36, high); int before = spots.Count; var clip = g.Clip; g.SetClip(inside); var list = g.Transform; float vx = g.ViewX(L + 12, top);
        for (int i = 0; i < keys.Length; i++) {
            string k = keys[i], id = "design add " + k; float y = top + 2 + i / cols * row - Off("look"); if (y + row < top || y > top + view) continue; bool on = have.Any(q => q.k == k), lit = Hot(id); g.Transform = list; float w = room / cols - 8; g.Part(0, w, vx + i % cols * (room / cols), w, top);
            Box(0, y, w, row - 6, 8, lit ? Faint : Dark, on ? Yellow : Edge, on ? 2 : 1.3f); N(DashDesigns.Name(k), bold, 16.5f, on ? White : Grey, 14, y + 15, w - 86); string means = Lang.Of(DashDesigns.Means(k)); int dot = means.IndexOf(". ", StringComparison.Ordinal); N(dot > 0 ? means.Substring(0, dot + 1) : means, text, 13.5f, Grey, 14, y + 34, w - 86); DSwitch_(w - 62, y + 13, on);
            Spot_(id, 0, y, w, row - 6, () => DFlip(k));
        }
        g.Transform = list; Keep(before, inside); g.Clip = clip; Bar("look", R - 24, top + 2, high - 4, (keys.Length + cols - 1) / cols * row + 4, view);
    }
    void DSwitch_(float x, float y, bool on) { var was = g.Fix(x + 24, y + 11); Box(x, y, 48, 23, 6, on ? Yellow : Edge, null); using (var b = new SolidBrush(on ? Dark : Grey)) g.FillRectangle(b, on ? x + 28 : x + 4, y + 4, 16, 15); g.Transform = was; }
    // on when it was off, and off when it was on. Nothing else
    // what was switched off comes back where it stood, and as it looked
    readonly Dictionary<string, KeyValuePair<int, DashTile>> dGone = new Dictionary<string, KeyValuePair<int, DashTile>>();
    void DFlip(string k) {
        string mine = dFor + "|" + dPage + "|" + dLying + dBig + DGrid(DNow) + "|" + k; KeyValuePair<int, DashTile> last; int at = DTiles(DNow).FindIndex(q => q.k == k); if (at >= 0) dGone[mine] = new KeyValuePair<int, DashTile>(at, DTiles(DNow)[at].Copy());
        if (DTiles(DNow).Any(q => q.k == k)) { DEdit("", y => DTiles(y, true).RemoveAll(q => q.k == k)); return; }
        if (DTiles(DNow).Count >= (DGrid(DNow) > 0 ? DashDesigns.MostGrid : DashDesigns.MostTiles)) { Say("This page is full. Add another page."); return; } if (dGone.TryGetValue(mine, out last)) { DEdit("", y => { var l = DTiles(y, true); l.Insert(Math.Min(last.Key, l.Count), last.Value.Copy()); }); return; } bool big = DashDesigns.IsPart(k); DEdit("", y => DTiles(y, true).Add(new DashTile { k = k, w = big ? 2 : 1, z = k == "place" ? DGrid(y) > 0 ? 2 : 1 : big ? 3 : 2 }));
    }

    // the one that was clicked on the phone
    void DOne(DashTile t_, DashDesign d, float from_) {
        const float L = 745, R = 1553; float y0 = from_ + 26, x; T(DashDesigns.Name(t_.k).ToUpperInvariant(), head, 24, White, L + 20, y0 + 4, 0, 430); Hollow("design out", "SWITCH OFF", R - 312, y0 - 18, 146, 46, 15.5f, DOut); Solid("design done", "DONE", R - 156, y0 - 18, 142, 46, 16, () => { dSel = ""; Invalidate(); }); N(DashDesigns.Means(t_.k), text, 17, Grey, L + 20, y0 + 38, R - L - 40);
        float y = y0 + 88; Action<string> label = s => T(s, bold, 18, White, L + 20, y, 0, 116); label("Size"); x = L + 144; foreach (var w in DGrid(d) > 0 ? new[] { "12|SMALL", "22|WIDE", "13|TALL", "23|BIG" } : new[] { "11|SMALL", "12|MEDIUM", "22|WIDE", "23|BIG" }) { var a = w.Split('|'); int sw = a[0][0] - '0', sz = a[0][1] - '0'; Tab("design size" + a[0], a[1], x, y - 24, 128, 48, Math.Min(t_.w, 2) == sw && t_.z == sz, () => DTile("", q => { q.w = sw; q.z = sz; })); x += 134; }
        if (DashDesigns.IsPart(t_.k)) return; y += 72;
        if (DashDesigns.Has(t_.k, "bar") || DashDesigns.Has(t_.k, "beer")) { label("Shown as"); x = L + 144; foreach (var w in new[] { "num|NUMBER", "bar|BAR", "dial|DIAL", "beer|BEER GLASS" }) { var a = w.Split('|'); if (!DashDesigns.Has(t_.k, a[0])) continue; Tab("design s" + a[0], a[1], x, y - 24, 128, 48, t_.s == a[0], () => DTile("", q => q.s = a[0])); x += 134; } y += 72; }
        label("Colour"); x = L + 144; Swatch("design c", "", x, y, t_.c == "", d); x += 47; foreach (var c in DashDesigns.Colours) { Swatch("design c" + c, c, x, y, t_.c == c, d); x += 47; } Hollow("design own", "OTHER", x + 6, y - 20, 92, 40, 14.5f, () => { using (var q = new ColorDialog { FullOpen = true, Color = t_.c == "" ? Color.White : Hex(t_.c) }) if (q.ShowDialog(this) == DialogResult.OK) { string c = "#" + (q.Color.ToArgb() & 0xFFFFFF).ToString("x6"); DTile("", z => z.c = c); } }); y += 72;
        if (DashDesigns.IsNumber(t_.k)) { label("Warn me"); DLimit("lo", "AMBER FROM", t_.lo, L + 144, y, t_, Orange); DLimit("hi", "RED FROM", t_.hi, L + 414, y, t_, Red); y += 72; }
        Words("On the phone picture you can drag it somewhere else, or pull its yellow corner.", text, 16.5f, Grey, L + 20, y - 10, R - L - 40);
    }
    void Swatch(string id, string c, float x, float y, bool on, DashDesign d) { var th = DashDesigns.Theme(d.look); var was = g.Fix(x + 20, y); Box(x, y - 20, 40, 40, 6, on ? Yellow : Hot(id) ? White : Edge, null); Box(x + 3, y - 17, 34, 34, 4, Hex(th[1]), null); if (c == "") Lay("A", bold, 18, Hex(th[3]), x + 20, y, 1); else Box(x + 8, y - 12, 24, 24, 3, DashDesigns.Readable(c, th[1]), null); Spot_(id, x, y - 20, 40, 40, () => DTile("", q => q.c = c)); g.Transform = was; }
    static double Number(string t) { double v; if (!double.TryParse(t.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out v) || v <= 0 || v > 5000) throw new Oops("That is not a number above 0. Nothing was changed."); return v; }
    void DLimit(string which, string title, double? v, float x, float y, DashTile t, Color c) {
        string unit = DashDesigns.Unit(t.k), id = "design " + which; bool lo = which == "lo"; Dot(x + 8, y, c); Hollow(id, v == null ? title : Lang.Of(title) + " " + Num(v) + " " + unit, x + 22, y - 20, v == null ? 236 : 194, 40, 14.5f, () => AskLine(lo ? "Amber from which number?" : "Red from which number?", "The tile gets this colour and a word as soon as the reading is this high. Tip and slope count to both sides.", Num(v), "USE IT", s => { double n = Number(s); DTile("", q => { if (lo) q.lo = n; else q.hi = n; }); }, false, 8)); if (v != null) Hollow(id + " off", "X", x + 220, y - 20, 38, 40, 15, () => DTile("", q => { if (lo) q.lo = null; else q.hi = null; }));
    }

    // ---- how it looks
    void DLook(DashDesign d) {
        const float L = 745, R = 1553; float x = L + 16; Box(L, 292, R - L, 138, 14, Panel_, Edge); T("LOOK", head, 19, White, L + 18, 314); foreach (var k in DashDesigns.Looks) { DCard("design look " + k, LookName(k), k, x, 332, 150, 86, d.look == k, () => DEdit("", y => y.look = k)); x += 156; }
        Box(L, 440, R - L, 108, 14, Panel_, Edge); T("AT NIGHT", head, 19, White, L + 18, 463); x = L + 16; foreach (var w in new[] { "off|SAME LOOK", "phone|LIKE THE PHONE", "times|BY THE CLOCK" }) { var a = w.Split('|'); Tab("design auto " + a[0], a[1], x, 484, 158, 46, d.auto == a[0], () => DEdit("", y => y.auto = a[0])); x += 163; }
        if (d.auto != "off") { x = L + 520; foreach (var w in new[] { "black|BLACK", "red|RED", "amber|AMBER" }) { var a = w.Split('|'); Tab("design night " + a[0], a[1], x, 484, 88, 46, d.night == a[0], () => DEdit("", y => y.night = a[0])); x += 92; } if (d.auto == "times") { T("from", text, 16, Grey, L + 500, 463); Clock_("design from", d.from, L + 548, v => DEdit("", y => y.from = v)); T("to", text, 16, Grey, L + 668, 463); Clock_("design to", d.to, L + 692, v => DEdit("", y => y.to = v)); } else N("Dark mode on the phone switches it", text, 15.5f, Grey, L + 520, 463, 270); }
        Box(L, 558, R - L, 142, 14, Panel_, Edge); T("COLOURS FOR ALL READINGS AT ONCE", head, 19, White, L + 18, 581, 0, 760); int n = 0; foreach (var p in DashDesigns.Palettes) {
            var l = p.Value; string id = "design palette " + p.Key; float cx = L + 16 + n % 4 * 195, cy = 599 + n / 4 * 48; n++; Box(cx, cy, 190, 43, 7, Hot(id) ? Faint : Dark, Hot(id) ? Yellow : Edge); N(p.Key, bold, 14, White, cx + 10, cy + 13, 172); for (int i = 0; i < 6; i++) Box(cx + 10 + i * 28.5f, cy + 25, 26, 10, 0, Hex(l[i]), null); Spot_(id, cx, cy, 190, 43, () => DEdit("", y => DashDesigns.Paint(y, l))); }
        Box(L, 710, R - L, 104, 14, Panel_, Edge); T("WHICH GRADE STICKS YOU ARE ON", head, 19, White, L + 18, 733, 0, 760); x = L + 16; foreach (var w in new[] { "edge|EDGE LINE", "words|COLOURED WORDS", "corner|CORNER TAB", "strip|SIDE STRIP", "off|OFF" }) { var a = w.Split('|'); Tab("design grade " + a[0], a[1], x, 754, 151, 46, d.grade == a[0], () => DEdit("", y => y.grade = a[0])); x += 156; }
        Box(L, 824, R - L, 126, 14, Panel_, Edge); T("Text", text, 17, Grey, L + 18, 853, 0, 74); x = L + 96; foreach (var s in DashLook.Sizes) { string s_ = s; Tab("design size " + s, s.ToUpperInvariant(), x, 830, 98, 46, d.size == s, () => DEdit("", y => y.size = s_)); x += 102; }
        DSwitch("design peaks", "Top speed and heaviest load", d.peaks, L + 416, 853, y => y.peaks = !y.peaks); DSwitch("design messages", "Messages for zones and vehicles", d.messages, L + 416, 903, y => y.messages = !y.messages); DSwitch("design smart", "Pages that come by themselves", d.smart, L + 18, 903, y => y.smart = !y.smart);
        if (Hot("design smart")) Say_("The page picked for grading, loading or tipping opens by itself, and goes away again after.");
    }
    void Say_(string t) { Box(745, 906, 808, 44, 10, Dark, Yellow); N(t, text, 16, White, 762, 928, 776); }
    void DSwitch(string id, string t, bool on, float x, float y, Action<DashDesign> a) { N(t, bold, 16.5f, White, x, y, 306); Toggle(id, on, x + 318, y - 13.5f, () => DEdit("", a)); }
    static string LookName(string k) { return k == "day" ? "BRIGHT" : k == "black" ? "TRUE BLACK" : k == "red" ? "NIGHT RED" : k == "amber" ? "NIGHT AMBER" : "NORMAL"; }
    void DCard(string id, string name, string look, float x, float y, float w, float h, bool on, Action a) { var th = DashDesigns.Theme(look); Box(x, y, w, h, 8, on ? Yellow : Hot(id) ? White : Edge, null); Box(x + 3, y + 3, w - 6, h - 32, 5, Hex(th[0]), null); Box(x + 10, y + 10, w - 20, h - 46, 3, Hex(th[1]), Hex(th[2]), 1); Lay("31", bold, 24, Hex(th[3]), x + 20, y + 10 + (h - 46) / 2); Lay("km/h", bold, 13, Hex(th[4]), x + 54, y + 14 + (h - 46) / 2); T(name, head, 14, on ? Dark : Hot(id) ? Dark : White, x + w / 2, y + h - 14, 1, w - 10); Spot_(id, x, y, w, h, a); }
    void Clock_(string id, int h, float x, Action<int> a) { Hollow(id + " less", "–", x, 446, 30, 32, 15, () => a((h + 23) % 24)); T(h.ToString("00") + ":00", bold, 16, White, x + 56, 463, 1); Hollow(id + " more", "+", x + 82, 446, 30, 32, 15, () => a((h + 1) % 24)); }

    // ---- one vehicle: what its payload really is, how much goes in, and a design of its own for whoever wants that
    string CarName(string id) { string n; if (Dash.Now.Driving && Dash.Now.Id == id) return Dash.Now.Name; n = DashDesigns.See(s => s.own.ContainsKey(id) ? s.own[id].name : ""); return n != "" ? n : Dash.NameFor(id); }
    void DOwn(string id, Action<DashOwn> a) { string n = CarName(id); DashDesigns.Change("", s => { DashOwn o; if (!s.own.TryGetValue(id, out o)) { if (s.own.Count >= DashDesigns.MostOwn) throw new Oops("There are 200 vehicles saved already. Take one off first."); s.own[id] = o = new DashOwn(); } o.name = n; a(o); if (o.design == null && o.says == null && o.really == null && o.full == null) s.own.Remove(id); }); Invalidate(); }
    void DCars() {
        const float L = 745, M = 1062, R = 1553; var now = Dash.Now; string driving = now.Driving ? now.Id : ""; var saved = DashDesigns.See(s => s.own.Keys.ToList()); var all = new List<string>(); if (driving != "") all.Add(driving); all.AddRange(saved.Where(k => k != driving).OrderBy(CarName, StringComparer.CurrentCultureIgnoreCase)); all.AddRange(Dash.Cars().Where(k => !all.Contains(k, StringComparer.OrdinalIgnoreCase)).OrderBy(CarName, StringComparer.CurrentCultureIgnoreCase)); if (!all.Contains(dCar)) dCar = all.FirstOrDefault() ?? "";
        Box(L, 292, M - L - 10, 658, 14, Panel_, Edge); T("VEHICLES", head, 19, White, L + 18, 315); float view = 604, row = 46; var inside = new RectangleF(L + 4, 336, M - L - 40, view); int from = spots.Count; var clip = g.Clip; g.SetClip(inside, CombineMode.Intersect); float y = 338 - Off("look"); foreach (var id_ in all) {
            string id = id_; if (y > 290 && y < 950) { bool here = id == dCar, own = saved.Contains(id), hot_ = Hot("design car " + id); if (here || hot_) Box(L + 8, y, M - L - 48, row - 4, 8, here ? Dark : Faint, here ? (Color?)Yellow : null); Dot(L + 24, y + 21, id == driving ? Green : own ? Yellow : Edge); N(CarName(id), bold, 16.5f, here ? Yellow : White, L + 40, y + 21, M - L - 92); Spot_("design car " + id, L + 8, y, M - L - 48, row - 4, () => { dCar = id; Invalidate(); }); } y += row; }
        Keep(from, inside); g.Clip = clip; Bar("look", M - 34, 338, view - 4, all.Count * row, view);
        if (dCar == "") { Box(M, 292, R - M, 658, 14, Panel_, Edge); Words("Get into a vehicle with Live Dash on, and it shows up here.", text, 19, Grey, M + 24, 330, R - M - 48); return; }
        string car = dCar; var o = DashDesigns.See(s => s.own.ContainsKey(car) ? s.own[car] : new DashOwn()); double load; bool reads = driving == car && now.Values != null && now.Values.TryGetValue("payloadTonnes", out load); load = reads ? now.Values["payloadTonnes"] : 0;
        Box(M, 292, R - M, 66, 14, Panel_, Edge); N(CarName(car), bold, 23, White, M + 20, 325, 330); T(driving == car ? "You are driving it" : saved.Contains(car) ? "Saved" : "Nothing saved", text, 16, driving == car ? Green : Grey, R - 20, 325, 2, 130);

        Box(M, 368, R - M, 252, 14, Panel_, o.really != null && o.says != null ? Yellow : Edge); T("PAYLOAD IS WRONG?", head, 20, White, M + 20, 394); Words("Some modded vehicles say less than what is in the bed. Load it full, then tell me both numbers.", text, 16.5f, Grey, M + 20, 412, R - M - 40);
        T("It says", text, 18, Grey, M + 20, 494); Hollow("design says", o.says == null ? "SET" : Num(o.says) + " t", M + 118, 472, 130, 44, 17, () => AskLine("What does Live Dash say?", "The payload it shows for this vehicle, in tonnes.", reads ? Num(Math.Round(load, 1)) : Num(o.says), "USE IT", t => { double v = Number(t); DOwn(car, q => q.says = v); }, false, 8)); if (reads && load > .1) Hollow("design take", "TAKE " + load.ToString("0.0") + " t FROM THE GAME", M + 258, 472, 214, 44, 14, () => DOwn(car, q => q.says = Math.Round(load, 2)));
        T("It really is", text, 18, Grey, M + 20, 546); Hollow("design really", o.really == null ? "SET" : Num(o.really) + " t", M + 118, 524, 130, 44, 17, () => AskLine("What is really in there?", "The right payload in tonnes, for the number you gave above.", Num(o.really), "USE IT", t => { double v = Number(t); DOwn(car, q => q.really = v); }, false, 8)); if (o.says != null || o.really != null) Hollow("design plain", "BACK TO THE GAME'S NUMBER", M + 258, 524, 214, 44, 14, () => DOwn(car, q => q.says = q.really = null));
        N(o.says != null && o.really != null ? Lang.Fill("{0} t shows as {1} t, and everything between goes along.", Num(o.says), Num(o.really)) : "Only what you see changes, not your totals.", text, 16, o.says != null && o.really != null ? Yellow : Grey, M + 20, 594, R - M - 40);

        Box(M, 630, R - M, 124, 14, Panel_, o.full != null ? Yellow : Edge); T("HOW MUCH GOES IN", head, 20, White, M + 20, 656); Words("For the bar, the beer glass and the overload warning.", text, 16.5f, Grey, M + 20, 672, R - M - 40);
        Hollow("design full", o.full == null ? "SET THE MAXIMUM" : Num(o.full) + " t", M + 20, 700, 200, 44, 16, () => AskLine("How much goes in?", "The most this vehicle can carry, in tonnes.", Num(o.full), "USE IT", t => { double v = Number(t); DOwn(car, q => q.full = v); }, false, 8)); if (o.full != null) Hollow("design nofull", "FORGET IT", M + 230, 700, 130, 44, 15, () => DOwn(car, q => q.full = null));

        Box(M, 764, R - M, 186, 14, Panel_, o.design != null ? Yellow : Edge); T("ITS OWN DESIGN", head, 20, White, M + 20, 790); Words(o.design != null ? "The phone changes to it when you get into this vehicle." : "It uses the one design for every vehicle. Give it its own only if you want to.", text, 16.5f, Grey, M + 20, 808, R - M - 40);
        if (o.design == null) Solid("design give", "GIVE IT ITS OWN", M + 20, 886, 260, 48, 17, () => { DOwn(car, q => q.design = DashDesigns.Copy(DashDesigns.See(s => s.main))); dFor = car; dPage = 0; dTab = "design"; }); else { Solid("design give", "CHANGE IT", M + 20, 886, 190, 48, 17, () => { dFor = car; dPage = 0; dTab = "design"; Invalidate(); }); Hollow("design ungive", "BACK TO THE ONE FOR ALL", M + 220, 886, 252, 48, 15, () => { if (dFor == car) dFor = ""; DOwn(car, q => q.design = null); }); }
    }

    // ---- ready-made ones, the own ones, and what goes to somebody else
    string dCoded = ""; bool[,] dCode;
    void DShare(DashDesign d) {
        const float L = 745, R = 1553; Box(L, 292, R - L, 146, 14, Panel_, Edge); T("START FROM ONE OF THESE", head, 19, White, L + 18, 315, 0, 500); T("UNDO brings yours back", text, 16, Grey, R - 18, 315, 2, 260); int n = 0; foreach (var s in DashDesigns.Starters) { var make = s.Value; Hollow("design start " + s.Key, s.Key.ToUpperInvariant(), L + 16 + n % 4 * 195, 334 + n / 4 * 49, 190, 44, 14.5f, () => { DPut(make()); }); n++; }
        var kept = DashDesigns.See(s => s.kept.ToList()); Box(L, 448, 392, 502, 14, Panel_, Edge); T("MY DESIGNS", head, 19, White, L + 18, 474); Hollow("design keep", "KEEP THIS ONE", L + 230, 456, 150, 42, 14.5f, () => AskLine("Name of this design", "So that you find it again.", "", "KEEP IT", t => { if (t.Trim() == "") throw new Oops("It needs a name. Nothing was kept."); if (kept.Count >= DashDesigns.MostKept) throw new Oops("There are 40 designs already. Take one off first."); var c = DashDesigns.Copy(DNow); DashDesigns.Change("", s => { s.kept.RemoveAll(q => q.name.Equals(t.Trim(), StringComparison.CurrentCultureIgnoreCase)); s.kept.Add(new DashNamed { name = t, design = c }); }); }, false, 24));
        if (kept.Count == 0) Words("Nothing kept yet. Keep one here before you try something else.", text, 17, Grey, L + 20, 516, 350);
        float view = 436, row = 50; var inside = new RectangleF(L + 4, 508, 366, view); int from = spots.Count; var clip = g.Clip; g.SetClip(inside, CombineMode.Intersect); float y = 510 - Off("look"); foreach (var q_ in kept) { var q = q_; if (y > 455 && y < 950) { N(q.name, bold, 17, White, L + 20, y + 22, 168); Hollow("design use " + q.name, "USE", L + 196, y + 2, 74, 40, 14.5f, () => DPut(DashDesigns.Copy(q.design))); Hollow("design forget " + q.name, "DELETE", L + 276, y + 2, 86, 40, 14, () => DashDesigns.Change("", s => s.kept.RemoveAll(z => z.name == q.name))); } y += row; } Keep(from, inside); g.Clip = clip; Bar("look", L + 372, 510, view - 4, kept.Count * row, view);

        const float S = L + 402; Box(S, 448, R - S, 502, 14, Panel_, Edge); T("GIVE IT TO A FRIEND", head, 19, White, S + 18, 474, 0, 370); string code = DashDesigns.ToCode(d); if (code != dCoded) { dCoded = code; dCode = Qr.Long(code); }
        if (dCode != null) { var was = g.Fix(S + 112, 600, true); Squares(dCode, S + 18, 506, 188); g.Transform = was; } else Words("Too much in it for a scan code. Send the code or the file.", text, 16, Grey, S + 18, 520, 180);
        Solid("design copy", "COPY THE CODE", S + 220, 506, 170, 58, 15.5f, () => Safe(() => { Clipboard.SetText(code); Say("The code is copied. Paste it to your friend."); })); Hollow("design picture", "COPY PICTURE", S + 220, 572, 170, 54, 15, () => Safe(() => { using (var b = DCardOf(DNow)) Clipboard.SetImage(b); Say("The picture is copied. Paste it into Discord."); })); Hollow("design save picture", "SAVE PICTURE", S + 220, 634, 170, 54, 15, () => { using (var f = new SaveFileDialog { FileName = "Live Dash design.png", Filter = "PNG|*.png", OverwritePrompt = true }) if (f.ShowDialog(this) == DialogResult.OK) Safe(() => { using (var b = DCardOf(DNow)) b.Save(f.FileName, ImageFormat.Png); Say("Saved"); }); Invalidate(); });
        N("A phone that scans it shows the code as text.", text, 15.5f, Grey, S + 18, 716, 372); Hollow("design file", "SAVE AS FILE", S + 18, 736, 180, 48, 15, () => SaveAs("Live Dash design.txt", "Live Dash design|*.txt", code)); 
        Rule(S + 18, 804, R - 18, 804, Edge); T("GOT ONE?", head, 19, White, S + 18, 828); Solid("design paste", "PASTE A CODE", S + 18, 846, 180, 52, 16, () => { string t = ""; try { t = Clipboard.GetText(); } catch { } var got = DashDesigns.FromCode(t); if (got != null) DTake(got); else AskLine("Paste the code here", "It starts with PG1. Copy all of it, in one piece.", "", "USE IT", s => { var g_ = DashDesigns.FromCode(s); if (g_ == null) throw new Oops("That is not a whole design code. Ask your friend to copy it again."); DPut(g_); }, false, 6200); });
        Hollow("design open", "OPEN A FILE", S + 210, 846, 180, 52, 16, () => Safe(() => { string t = OpenA("Live Dash design|*.txt"); if (t == null) return; var got = DashDesigns.FromCode(t); if (got == null) throw new Oops("There is no design in that file."); DTake(got); })); N("Only a design is in it, nothing about you.", text, 15.5f, Grey, S + 18, 924, 372);
    }
    void DPut(DashDesign d) { DashDesigns.Change("", s => { DashOwn o; if (dFor != "" && s.own.TryGetValue(dFor, out o) && o.design != null) o.design = d; else s.main = d; }); dPage = 0; dSel = ""; Invalidate(); }
    void DTake(DashDesign d) { Ask("Use this design?", Lang.Fill("It has {0} pages with {1} tiles. UNDO brings yours back.", d.pages.Count, d.pages.Sum(p => p.p.Count)), "USE IT", () => DPut(d)); }
    void Squares(bool[,] q, float x, float y, float w) {
        using (var b = new SolidBrush(Color.White)) g.FillRectangle(b, x, y, w, w); var was = g.SmoothingMode; g.SmoothingMode = SmoothingMode.None; int n = q.GetLength(0); float s = w / (n + 8);
        using (var p = new GraphicsPath()) { for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) if (q[r, c]) { int more = 1; while (c + more < n && q[r, c + more]) more++; p.AddRectangle(new RectangleF(x + (c + 4) * s, y + (r + 4) * s, more * s, s)); c += more - 1; } p.FillMode = FillMode.Winding; g.FillPath(Brushes.Black, p); } g.SmoothingMode = was;
    }
    // the picture for Discord: up to three pages, and the code to scan or to type off
    Bitmap DCardOf(DashDesign d) {
        var pic = new Bitmap(1600, 919); var old = g; var oldSheet = sheet; string tab_ = dTab; try {
            using (var on = Graphics.FromImage(pic)) {
                on.SmoothingMode = SmoothingMode.AntiAlias; on.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; on.InterpolationMode = InterpolationMode.HighQualityBicubic; sheet = Spread.Of(pic.Size, 1); g = new Canvas(on, sheet); g.Plain(); dTab = ""; dCard = true;
                using (var b = new SolidBrush(Dark)) g.FillRectangle(b, 0, 0, 1586, 912); Box(24, 24, 1537, 862, 24, Panel_, Yellow, 3); int shown = Math.Min(3, d.pages.Count); float each = 350, x = 70 + (3 - shown) * each / 2; for (int i = 0; i < shown; i++) { Phone_(d, i, false, x, 128, 310, 672, false); x += each; }
                g.Put("PROJECT GRAVEL", head, 34, Yellow, 64, 78, 0, Tight); g.Put("LIVE DASH DESIGN", head, 34, White, 64 + g.Wide("PROJECT GRAVEL  ", head, 34, Tight) + 14, 78, 0, Tight); if (d.pages.Count > 3) g.Put("+ " + (d.pages.Count - 3), bold, 24, Grey, 1090, 850, 2, Tight);
                string code = DashDesigns.ToCode(d); var q = Qr.Long(code); if (q != null) Squares(q, 1150, 128, 376); g.Put("In the app: LIVE DASH, MY DASHBOARD,", text, 19, White, 1150, 536, 0, Tight); g.Put("SHARE, then PASTE A CODE", text, 19, White, 1150, 562, 0, Tight); float y = 602; for (int i = 0; i < code.Length && y < 860; i += 34) { g.Put(code.Substring(i, Math.Min(34, code.Length - i)), text, 17, Grey, 1150, y, 0, Tight); y += 24; }
            }
        } finally { g = old; sheet = oldSheet; dTab = tab_; dCard = false; } return pic;
    }

#if TEST
    // clicks every tile where its name was really drawn, at many sizes of the window, and pulls its corner
    internal static void ClickTiles(Action<string, bool> ok) {
        using (var w = new Window()) { w.intro = null; w.page = "look"; w.dTab = "design"; w.WindowState = FormWindowState.Normal; w.MinimumSize = Size.Empty;
            Action<float, float, int> hand = (x, y, how) => { var e = new MouseEventArgs(MouseButtons.Left, 1, (int)x, (int)y, 0); if (how == 0) w.OnMouseDown(e); else if (how == 1) w.OnMouseMove(e); else w.OnMouseUp(e); };
            foreach (var z in new[] { new Size(1585, 910), new Size(1000, 640), new Size(1366, 728), new Size(1920, 1032), new Size(2560, 1392), new Size(3440, 1392), new Size(1200, 1100) }) foreach (int view in new[] { 0, 1, 2, 3, 4, 5, 6 }) foreach (string size in new[] { "1", ".7" }) { bool lying = view > 0; w.dBig = view < 2 ? "" : view < 5 ? "pad" : "pc"; DashDesigns.Change("", s => { s.main.pad = view < 3 ? 0 : view + 1; s.main.pc = view < 6 ? 0 : 5; });
                Core.Set["size"] = size; w.ask = null; w.dLying = lying; w.dPage = 0; w.dSel = ""; w.ClientSize = z; string at = z.Width + "x" + z.Height + (new[] { "", " lying", " iPad", " iPad 4x4", " iPad 5x5", " PC", " PC 5x5" })[view] + " size " + size; var wrong = new List<string>(); int tried = 0;
                using (var b = new Bitmap(z.Width, z.Height)) using (var on = Graphics.FromImage(b)) {
                    Action draw = () => { Canvas.Seen = new List<KeyValuePair<string, RectangleF>>(); w.OnPaint(new PaintEventArgs(on, new Rectangle(Point.Empty, z))); }; draw(); float edge = w.sheet.X(740, false) * w.scale; var seen = Canvas.Seen.Where(q => q.Value.Right < edge).ToList();
                    foreach (var t in w.DTiles(w.DNow).Where(q => !DashDesigns.IsPart(q.k)).ToList()) { var label = seen.FirstOrDefault(q => q.Key == DashDesigns.Name(t.k).ToUpperInvariant()).Value; if (label.Width <= 0) { wrong.Add(t.k + " not drawn"); continue; } tried++; float x = label.X + label.Width / 2, y = label.Y + label.Height / 2; hand(x, y, 0); hand(x, y, 2); if (w.dSel != t.k) wrong.Add(t.k + " gave " + w.dSel); }
                    ok("click " + at + (wrong.Count > 0 ? ": " + string.Join(", ", wrong.ToArray()) : ""), wrong.Count == 0 && tried > 3);
                    w.dSel = ""; w.scroll["look"] = 0; draw(); Func<string> now = () => string.Join(" ", w.DTiles(w.DNow).Select(t => t.k + "," + t.w + "," + t.z + "," + t.s + "," + t.c + "," + t.lo + "," + t.hi).ToArray()); string was = now(); Action press = () => { var a = w.spots.First(q => q.Id == "design add payloadTonnes").At; hand((a.X + a.Width / 2) * w.scale, (a.Y + a.Height / 2) * w.scale, 0); hand((a.X + a.Width / 2) * w.scale, (a.Y + a.Height / 2) * w.scale, 2); draw(); };
                    press(); bool there = w.DTiles(w.DNow).Any(q => q.k == "payloadTonnes"); press(); ok("one click on, one click off " + at, there && now() == was && w.dSel == "");
                    string full_ = now(); w.DFlip("gear"); w.DFlip("gear"); ok("back in its place " + at, now() == full_);
                    w.dSel = "speed"; draw(); var r = w.dRects.First(q => q.Key == "speed").Value; float cx = (r.Right - 7) * w.scale, cy = (r.Bottom - 7) * w.scale, by = w.dCell * w.scale; hand(cx, cy, 0); hand(cx + by / 2, cy, 1); hand(cx + by, cy, 1); hand(cx + by, cy, 2); ok("corner " + at, w.dSel == "speed" && w.DTiles(w.DNow).First(q => q.k == "speed").w == 2); DashDesigns.Undo();
                }
            } Canvas.Seen = null;
        }
    }
#endif
}
