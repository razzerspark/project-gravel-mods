// Project Gravel Mod Manager: the sheet that every page is drawn on. A page says where things stand on a sheet of 1585 x 910; this spreads
// them over whatever window there is. Places and boxes stretch, so that a wide screen is used to its edges. Text, icons, switches and the
// cut corners never stretch, they only grow, so nothing gets out of shape. Everything lands on whole pixels, which keeps it sharp.
// On a big screen the text keeps its normal size, and lists show more rows in the room there is: see Rows and Part.
// Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;

// How the sheet lies in the window. "Sheet" is what the pages count in, "view" is the window in units of the same size everywhere
class Spread {
    public const float W = 1585, H = 910, Side = 240, Top = 89, Foot = 40, Left = 690, Rigid = 930;      // the menu, the bar at the top and the one at the bottom keep their size; what is left of "Left" and right of "Rigid" stays together
    public float Scale = 1, VW = W, VH = H, KX = 1, KY = 1;
    // normal: how big a text is when nothing makes it smaller, 1 on an ordinary screen, more where Windows shows everything bigger. 0: as big as it fits
    public const float Fill = 1.5f;
    public static Spread Of(Size window, float size, float normal = 0) {
        var s = new Spread(); float fit = Math.Min(window.Width / W, window.Height / H); if (fit <= 0) fit = .01f; s.Scale = normal <= 0 ? fit * size : size >= Fill ? fit : Math.Min(fit, Math.Max(normal, fit * .6f) * size);
        s.VW = window.Width / s.Scale; s.VH = window.Height / s.Scale; s.KX = (s.VW - Side) / (W - Side); s.KY = (s.VH - Top - Foot) / (H - Top - Foot); return s;
    }
    public float X(float x, bool bar) {
        if (x <= Side) return x; if (!bar) return Side + (x - Side) * KX;
        return x <= Left ? x : x >= Rigid ? x + VW - W : Left + (x - Left) * (Rigid + VW - W - Left) / (Rigid - Left);
    }
    public float Y(float y) { return y <= Top ? y : y >= H - Foot ? y + VH - H : Top + (y - Top) * KY; }
    public PointF At(float x, float y) { return new PointF(X(x, y < Top), Y(y)); }
    public float BackX(float x) { return x <= Side ? x : Side + (x - Side) / KX; }
}

class Canvas {
    const float Tiny = 66;                                // up to here a thing keeps its shape
    public readonly Graphics G; public readonly Spread S; readonly float ox, oy;
    float tx, ty, m = 1; bool plain; bool fixed_; bool part; float px_, pk = 1, pv, py_, pw_; PointF anchor, middle; float grown = 1; public bool Side, Bar_;      // drawing the menu, or the bar at the top
    public Canvas(Graphics g, Spread s) { G = g; S = s; ox = oy = 0; }

    // ---- where things go
    public class Where { internal float X, Y, M, Grown; internal bool Plain, Fixed, Side, Part; internal float P0, P1, P2, P3, P4; internal PointF Anchor, Middle; internal Region Clip; }
    public Where Transform {
        get { return new Where { X = tx, Y = ty, M = m, Plain = plain, Fixed = fixed_, Side = Side, Anchor = anchor, Middle = middle, Grown = grown, Part = part, P0 = px_, P1 = pk, P2 = pv, P3 = py_, P4 = pw_ }; }
        set { tx = value.X; ty = value.Y; m = value.M; plain = value.Plain; fixed_ = value.Fixed; Side = value.Side; anchor = value.Anchor; middle = value.Middle; grown = value.Grown; part = value.Part; px_ = value.P0; pk = value.P1; pv = value.P2; py_ = value.P3; pw_ = value.P4; }
    }
    public Where Save() { var w = Transform; w.Clip = G.Clip; return w; }
    public void Restore(Where w) { Transform = w; G.Clip = w.Clip; }
    public void TranslateTransform(float x, float y) { tx += x * m; ty += y * m; }
    public void ScaleTransform(float x, float y) { m *= x; }
    public void ResetTransform() { tx = ty = 0; m = 1; plain = fixed_ = Side = part = false; grown = 1; }
    // a list from here down: as wide as the page, but its rows keep their height, so that a high window shows more of them
    public Where Rows(float top) { return Part(267, 1286, S.X(267, false), 1286 * S.KX, top); }
    // a piece of the page somewhere else: what is drawn from x on, w wide, lands in the view at vx, vw wide. Up and down nothing stretches
    public Where Part(float x, float w, float vx, float vw, float top) { var was = Transform; if (plain || fixed_) return was; var p = Low(x, top); px_ = p.X; pk = vw / (w * m); pv = vx; py_ = p.Y; pw_ = part ? pw_ + (p.Y - was.P3) : S.Y(p.Y); part = true; return was; }
    // from here on everything keeps its shape, around this place, until the old Transform is put back. fill: as big as the room allows
    public Where Fix(float x, float y, bool fill = false) {
        var was = Transform; if (plain || fixed_) return was; var p = Low(x, y); anchor = p; middle = Loose(p); fixed_ = true; grown = fill && !part ? Math.Min(S.KX, S.KY) : 1; return was;
    }
    public Where Plain() { var was = Transform; plain = true; return was; }      // the places are those of the view already, as on the map
    public float Page(float x, float y) { return part ? px_ + (View(x, y).X - pv) / pk : S.BackX(View(x, y).X); }      // where on the sheet something in the view stands
    public float ViewX(float x, float y) { return View(x, y).X; }
    PointF Low(float x, float y) { return new PointF(x * m + tx, y * m + ty); }
    PointF View(float x, float y) { var p = Low(x, y); if (plain) return p; if (fixed_) return new PointF(middle.X + (p.X - anchor.X) * grown, middle.Y + (p.Y - anchor.Y) * grown); return Loose(p); }
    PointF Loose(PointF p) { return part ? new PointF(pv + (p.X - px_) * pk, pw_ + p.Y - py_) : S.At(p.X, p.Y); }
    float Grow { get { return m * (fixed_ ? grown : 1); } }
    public float Narrow { get { return plain || fixed_ || Side || ty == 0 && Bar_ ? 1 : part ? pk : S.KX; } }      // so much wider than a text is the place it stands in
    public float Low_ { get { return plain || fixed_ || Side || part ? 1 : S.KY; } }
    // a box of the page in the view
    public RectangleF At(RectangleF r) {
        if (r.Width <= Tiny && r.Height <= Tiny && r.Width >= 0) { var c = View(r.X + r.Width / 2, r.Y + r.Height / 2); float w = r.Width * Grow, h = r.Height * Grow; return new RectangleF(c.X - w / 2, c.Y - h / 2, w, h); }
        return Stretch(r);
    }
    public RectangleF Stretch(RectangleF r) { var a = View(r.X, r.Y); var b = View(r.Right, r.Bottom); return RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y); }
    float Px(float v) { return v * S.Scale; }
    static float Snap(float v) { return (float)Math.Round(v); }
    Pen Thick(Pen p) { var q = (Pen)p.Clone(); q.Width = Math.Max(1, p.Width * Grow * S.Scale); return q; }
    PointF[] All(IList<PointF> l) {                       // a small shape as it is, a big one stretched
        float x0 = l.Min(p => p.X), x1 = l.Max(p => p.X), y0 = l.Min(p => p.Y), y1 = l.Max(p => p.Y); var r = new PointF[l.Count];
        if (!plain && !fixed_ && x1 - x0 <= Tiny && y1 - y0 <= Tiny) { float cx = (x0 + x1) / 2, cy = (y0 + y1) / 2; var c = View(cx, cy); for (int i = 0; i < r.Length; i++) r[i] = new PointF(Px(c.X + (l[i].X - cx) * Grow), Px(c.Y + (l[i].Y - cy) * Grow)); return r; }
        for (int i = 0; i < r.Length; i++) { var v = View(l[i].X, l[i].Y); r[i] = new PointF(Px(v.X), Px(v.Y)); } return r;
    }

    // ---- text
    static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
    Font At(Face f, float px) {
        float size = (float)Math.Round(Math.Max(1, px * Grow * S.Scale) * 4) / 4; string key = f.GetHashCode() + " " + size; Font one; if (fonts.TryGetValue(key, out one)) return one;
        if (fonts.Count > 600) fonts.Clear(); return fonts[key] = new Font(f.Family, size, FontStyle.Regular, GraphicsUnit.Pixel);
    }
    public float Wide(string s, Face f, float px, StringFormat how) { return G.MeasureString(s, At(f, px), new PointF(0, 0), how).Width / S.Scale / m / (plain || !fixed_ ? 1 : grown) / Narrow; }
    public float Tall(string s, Face f, float px, float w, StringFormat how) { return G.MeasureString(s, At(f, px), new SizeF(w * Narrow * Grow * S.Scale, 9000), how).Height / S.Scale / Grow / Low_; }
    public void Put(string s, Face f, float px, Color c, float x, float middle_, int align, StringFormat how) {
        var font = At(f, px); var v = View(x, middle_); float left = Px(v.X); if (align > 0) { float w = G.MeasureString(s, font, new PointF(0, 0), how).Width; left -= align == 1 ? w / 2 : w; }
        using (var b = new SolidBrush(c)) G.DrawString(s, font, b, Snap(left), Snap(f.Top(font.Size, Px(v.Y))), how);
#if TEST
        if (Seen != null && !plain) { float w = G.MeasureString(s, font, new PointF(0, 0), how).Width; Seen.Add(new KeyValuePair<string, RectangleF>(s, RectangleF.Intersect(G.ClipBounds, new RectangleF(left, Px(v.Y) - font.Size * .36f, w, font.Size * .72f)))); }
#endif
    }
#if TEST
    public static List<KeyValuePair<string, RectangleF>> Seen;
#endif
    public void Words(string s, Face f, float px, Color c, float x, float y, float w, float h, StringFormat how) {
        var v = View(x, y); using (var b = new SolidBrush(c)) G.DrawString(s, At(f, px), b, new RectangleF(Snap(Px(v.X)), Snap(Px(v.Y)), (w * Narrow * Grow + 2) * S.Scale, (h * Low_ * Grow + 40) * S.Scale), how);
#if TEST
        if (Seen != null) { var z = G.MeasureString(s, At(f, px), new SizeF(w * Narrow * Grow * S.Scale, 9000), how); Seen.Add(new KeyValuePair<string, RectangleF>(s, RectangleF.Intersect(G.ClipBounds, new RectangleF(Px(v.X), Px(v.Y) + 3, z.Width, z.Height - 6)))); }
#endif
    }

    // ---- shapes
    public void Box(float x, float y, float w, float h, float c, Color? fill, Color? line, float thick) {      // two corners cut off, always at the same angle
        var r = At(new RectangleF(x, y, w, h)); float l = Snap(Px(r.X)), t = Snap(Px(r.Y)), e = Math.Max(l + 1, Snap(Px(r.Right))), d = Math.Max(t + 1, Snap(Px(r.Bottom))); c = c * Grow * S.Scale;
        if (fill != null) using (var p = Cut(l, t, e, d, c)) using (var b = new SolidBrush(fill.Value)) G.FillPath(b, p);
        if (line == null) return; float q = Math.Max(1, Snap(thick * Grow * S.Scale)), o = q % 2 / 2; using (var p = Cut(l + o, t + o, e - o, d - o, c)) using (var n = new Pen(line.Value, q) { LineJoin = LineJoin.Miter }) G.DrawPath(n, p);
    }
    static GraphicsPath Cut(float l, float t, float r, float b, float c) {
        var p = new GraphicsPath(); c = Math.Min(c, Math.Min(r - l, b - t) / 2); if (c <= 0) p.AddRectangle(RectangleF.FromLTRB(l, t, r, b)); else p.AddPolygon(new[] { new PointF(l, t), new PointF(r - c, t), new PointF(r, t + c), new PointF(r, b), new PointF(l + c, b), new PointF(l, b - c) }); return p;
    }
    public void Rule(float x0, float y0, float x1, float y1, Color c, float thick) {
        var a = View(x0, y0); var z = View(x1, y1); var l = new[] { new PointF(Px(a.X), Px(a.Y)), new PointF(Px(z.X), Px(z.Y)) }; if (y0 != y1 && x0 != x1) l = All(new[] { new PointF(x0, y0), new PointF(x1, y1) }); float q = Math.Max(1, Snap(thick * Grow * S.Scale)), o = q % 2 / 2; if (y0 == y1) l[0].Y = l[1].Y = Snap(l[0].Y) + o; else if (x0 == x1) l[0].X = l[1].X = Snap(l[0].X) + o;
        using (var p = new Pen(c, q)) G.DrawLine(p, l[0], l[1]);
    }
    public void DrawLine(Pen p, float x0, float y0, float x1, float y1) { var l = All(new[] { new PointF(x0, y0), new PointF(x1, y1) }); using (var q = Thick(p)) G.DrawLine(q, l[0], l[1]); }
    public void DrawLine(Pen p, PointF a, PointF b) { DrawLine(p, a.X, a.Y, b.X, b.Y); }
    public void DrawLines(Pen p, PointF[] l) { using (var q = Thick(p)) G.DrawLines(q, All(l)); }
    public void DrawPolygon(Pen p, PointF[] l) { using (var q = Thick(p)) G.DrawPolygon(q, All(l)); }
    public void FillPolygon(Brush b, PointF[] l) { G.FillPolygon(b, All(l)); }
    GraphicsPath Moved(GraphicsPath p) { var l = p.PathPoints; return new GraphicsPath(l.Select(q => { var v = View(q.X, q.Y); return new PointF(Px(v.X), Px(v.Y)); }).ToArray(), p.PathTypes, p.FillMode); }
    public void FillPath(Brush b, GraphicsPath p) { using (var q = Moved(p)) G.FillPath(b, q); }
    public void DrawPath(Pen n, GraphicsPath p) { using (var q = Moved(p)) using (var t = Thick(n)) G.DrawPath(t, q); }
    RectangleF Dev(RectangleF v) { float l = Snap(Px(v.X)), t = Snap(Px(v.Y)); return RectangleF.FromLTRB(l, t, Math.Max(l + 1, Snap(Px(v.Right))), Math.Max(t + 1, Snap(Px(v.Bottom)))); }
    public void FillRectangle(Brush b, float x, float y, float w, float h) { if (w > 0 && h > 0) G.FillRectangle(b, Dev(At(new RectangleF(x, y, w, h)))); }
    public void FillRectangle(Brush b, RectangleF r) { FillRectangle(b, r.X, r.Y, r.Width, r.Height); }
    public void DrawRectangle(Pen p, float x, float y, float w, float h) { var r = Dev(At(new RectangleF(x, y, w, h))); using (var q = Thick(p)) G.DrawRectangle(q, r.X, r.Y, r.Width, r.Height); }
    RectangleF Round(float x, float y, float w, float h) { var c = View(x + w / 2, y + h / 2); w *= Grow; h *= Grow; return new RectangleF(Px(c.X - w / 2), Px(c.Y - h / 2), Px(w), Px(h)); }      // a circle stays one
    public void FillEllipse(Brush b, float x, float y, float w, float h) { G.FillEllipse(b, Round(x, y, w, h)); }
    public void DrawArc(Pen p, float x, float y, float w, float h, float from, float by) { if (w > 0 && h > 0) { var r = At(new RectangleF(x, y, w, h)); using (var q = Thick(p)) G.DrawArc(q, Px(r.X), Px(r.Y), Px(r.Width), Px(r.Height), from, by); } }
    public void DrawEllipse(Pen p, float x, float y, float w, float h) { using (var q = Thick(p)) G.DrawEllipse(q, Round(x, y, w, h)); }
    // the window as a whole, for shades and what lies behind a question
    public void Shade(Color c) { using (var b = new SolidBrush(c)) G.FillRectangle(b, 0, 0, Px(S.VW) + 1, Px(S.VH) + 1); }

    // ---- pictures: never out of shape
    public void Icon(Image i, float cx, float cy, float w, float h) { var c = View(cx, cy); w = Snap(Px(w * Grow)); h = Snap(Px(h * Grow)); G.DrawImage(i, new RectangleF(Snap(Px(c.X) - w / 2), Snap(Px(c.Y) - h / 2), w, h)); }
    public void DrawImage(Image i, float x, float y, float w, float h) {      // as big as fits into the place
        var r = Stretch(new RectangleF(x, y, w, h)); float k = Math.Min(r.Width / w, r.Height / h), a = w * k, b = h * k; G.DrawImage(i, Dev(new RectangleF(r.X + (r.Width - a) / 2, r.Y + (r.Height - b) / 2, a, b)));
    }
    public void DrawImage(Image i, RectangleF r) { DrawImage(i, r.X, r.Y, r.Width, r.Height); }
    public void DrawImage(Image i, RectangleF to, RectangleF from, GraphicsUnit u) {      // fills the place; what is too much is cut off at the sides
        var r = Dev(Stretch(to)); float want = r.Width / r.Height, have = from.Width / from.Height; if (want > have) { float h = from.Width / want; from.Y += (from.Height - h) / 2; from.Height = h; } else { float w = from.Height * want; from.X += (from.Width - w) / 2; from.Width = w; } G.DrawImage(i, r, from, u);
    }
    // for what draws on a plain Graphics, where the places are those of the view
    public void Own(Action<Graphics> draw) { var was = G.Transform; G.ScaleTransform(S.Scale, S.Scale); G.TranslateTransform(tx, ty); try { draw(G); } finally { G.Transform = was; } }
    public void Behind(Image i) { G.DrawImageUnscaled(i, 0, 0); }

    // ---- the rest, as a Graphics has it
    public Region Clip { get { return G.Clip; } set { G.Clip = value; } }
    public void SetClip(RectangleF r) { G.SetClip(Dev(Stretch(r))); }
    public void SetClip(RectangleF r, CombineMode how) { G.SetClip(Dev(Stretch(r)), how); }
    public void ResetClip() { G.ResetClip(); }
    public void Clear(Color c) { G.Clear(c); }
    public SmoothingMode SmoothingMode { get { return G.SmoothingMode; } set { G.SmoothingMode = value; } }
}
