// Project Gravel Mod Manager, the window. Everything is drawn here on a 1585 x 992 sheet and scaled to the window.
// Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Project Gravel Mod Manager")]
[assembly: AssemblyProduct("Project Gravel Mod Manager")]
[assembly: AssemblyDescription("Installs and updates razzerspark's mods for Dirt Town")]
[assembly: AssemblyCompany("razzerspark")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.6.2")]

class Face {                                              // a font and where its capitals sit
    readonly PrivateFontCollection all = new PrivateFontCollection();      // one each, and kept: the font lives in it
    readonly FontFamily family; public FontFamily Family { get { return family; } } readonly float up, cap; readonly Dictionary<float, Font> sizes = new Dictionary<float, Font>();
    public Face(string file, string name, float capital, float ascent) {
        var b = Core.Resource(file); var p = Marshal.AllocCoTaskMem(b.Length); Marshal.Copy(b, 0, p, b.Length); all.AddMemoryFont(p, b.Length);
        uint n; try { AddFontMemResourceEx(p, (uint)b.Length, IntPtr.Zero, out n); } catch { }
        family = all.Families.FirstOrDefault(f => f.Name == name) ?? FontFamily.GenericSansSerif;
#if TEST
        family = new FontFamily(name);
#endif
        cap = capital; up = ascent;
    }
    public Face(FontFamily f) { family = f; cap = .7f; up = (float)f.GetCellAscent(FontStyle.Regular) / f.GetEmHeight(FontStyle.Regular); }
    public Font At(float px) { Font f; if (!sizes.TryGetValue(px, out f)) sizes[px] = f = new Font(family, px, FontStyle.Regular, GraphicsUnit.Pixel); return f; }
    public float Top(float px, float middle) { return middle + cap * px / 2 - up * px; }
    [DllImport("gdi32.dll")] static extern IntPtr AddFontMemResourceEx(IntPtr p, uint n, IntPtr r, out uint c);
}

class Window : Form {
    const float W = 1585, H = 992;
    static readonly Color Dark = Color.FromArgb(13, 14, 20), Panel_ = Color.FromArgb(20, 21, 27), Edge = Color.FromArgb(92, 94, 102), Yellow = Color.FromArgb(255, 203, 2), Bright = Color.FromArgb(255, 220, 70), White = Color.FromArgb(244, 244, 244), Grey = Color.FromArgb(165, 167, 174), Faint = Color.FromArgb(52, 54, 61);
    Face head, slant, text, semi, bold, sys;
    readonly Dictionary<string, Image> pics = new Dictionary<string, Image>();
    float scale = 1, ox, oy; Graphics g;

    class Spot { public RectangleF At; public string Id; public Action Do; public bool Drag; public string Bar; public float Knob; }
    readonly List<Spot> spots = new List<Spot>(); string hot = "", down = "";
    string page = "mods"; readonly Dictionary<string, float> scroll = new Dictionary<string, float>(), longest = new Dictionary<string, float>(), seen = new Dictionary<string, float>();

    // what is going on
    bool busy; string status = ""; int progress = 100; bool running; Core.Report now_ = new Core.Report(); string build = ""; bool quiet;
    class Question { public string Title, Text, Yes, No; public Action Do; }
    Question ask;
    string qNow = "";
    Dictionary<string, string> draft; string catching = "", keyNote = "";
    List<Core.Vehicle> white = new List<Core.Vehicle>();
    bool allTime; List<Core.Try> tries = new List<Core.Try>();
    readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 1000 };

    public Window() {
        Text = "Project Gravel Mod Manager"; FormBorderStyle = FormBorderStyle.None; DoubleBuffered = true; BackColor = Dark; KeyPreview = true; StartPosition = FormStartPosition.CenterScreen; MinimumSize = new Size(900, 563);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        using (var s = new MemoryStream(Core.Resource("app.ico"))) Icon = new Icon(s);
        head = new Face("head.ttf", "PG Head", 0.737f, 1.233f); slant = new Face("slant.ttf", "PG Slant", 0.737f, 1.233f); text = new Face("text.ttf", "PG Text", 0.660f, 1.024f); semi = new Face("semi.ttf", "PG Semi", 0.660f, 1.024f); bold = new Face("bold.ttf", "PG Bold", 0.660f, 1.024f);
        string ui = "Segoe UI";
#if TEST
        ui = "DejaVu Sans";
#endif
        FontFamily f; try { f = new FontFamily(ui); } catch { f = FontFamily.GenericSansSerif; } sys = new Face(f);      // names of players: any alphabet
        float dpi = 1; using (var x = CreateGraphics()) dpi = x.DpiX / 96f;
        var area = Screen.PrimaryScreen.WorkingArea; float w = Math.Min(1200 * dpi, Math.Min(area.Width * .94f, area.Height * .94f * W / H)); ClientSize = new Size((int)w, (int)(w * H / W));
        MakeBox();
        tick.Tick += (a, b) => Look(false); tick.Start();
        Shown += (a, b) => { ThreadPool.QueueUserWorkItem(o => { try { Core.ScanMods(); BeginInvoke((Action)(() => { qMark = ""; Look(true); })); } catch { } }); Look(true); if (Core.Game == "") Ask("Dirt Town was not found", "I looked where Steam keeps its games and could not find Dirt Town. I can search your drives, which takes a few minutes, or you can show me the folder in Settings.", "SEARCH", FindIt); else if (Core.On(Core.Set["check on startup"])) CheckOnly(); };
        Look(true);
    }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.Style |= 0x20000 | 0x80000; c.ClassStyle |= 8; return c; } }    // minimises from the taskbar

    // ---- once a second: is the game running, did a file change
    string mark = "", qMark = ""; List<Core.Vehicle> qList = new List<Core.Vehicle>();
    void Look(bool now) {
        try {
            now_ = Core.Now(); running = now_.Running; build = Core.Game == "" ? "" : Core.Build();
            string m = running + build + Core.Game;
            foreach (var x in Core.Book.Mods) { m += "|" + Core.Installed(x.Id); if (x.Switch != "") m += Core.GetIni(x.Id, x.Switch); }
            qNow = Core.GetIni("zz_q_vehicle", "q vehicle") ?? "truck"; m += qNow;
            if (m != qMark) { qMark = m; qList = Core.ForQ(); }
            m += now_.LoaderRan; foreach (var x in Core.Book.Mods) m += now_.Loaded(x) ? "1" : "0";
            if (page == "live") { tries = allTime ? Core.AllTime() : Core.ThisGame(); m += "|" + allTime + tries.Count; }
            if (!busy && !quiet) { status = Resting(); progress = 100; }
            m += status; if (m != mark || now) { mark = m; Invalidate(); }
        } catch { }
    }
    string Resting() {
        if (Core.Game == "") return "Dirt Town not found";
        if (build == "") return "Dirt Town has changed: check for updates";
        int n = Core.Old().Count + (Core.AppOld ? 1 : 0);
        var mine = Core.Book.Mods.Where(m => Core.Installed(m.Id) != "" && !Core.Outdated(m)).ToList();
        if (n == 0 && mine.Count > 0) {
            if (now_.Starting) return "Dirt Town is starting";
            if (running && !now_.LoaderRan) return "The mods did not start with the game";
            if (mine.Any(m => !now_.Loaded(m))) return running ? "Restart Dirt Town to use the new mods" : "Start Dirt Town to use the mods";
            if (running) return "Your mods are running";
        }
        return n == 0 ? "Everything is ready" : n == 1 ? "1 update ready" : n + " updates ready";
    }

    // ---- drawing
    Image Pic(string n) { Image i; if (!pics.TryGetValue(n, out i)) { var b = Core.Resource(n + ".png"); pics[n] = i = b == null ? null : Image.FromStream(new MemoryStream(b)); } return i; }
    void Pic(Image i, float cx, float cy, float k, Color c) {
        if (i == null) return;
        Image q; string key = "tint " + i.GetHashCode() + " " + c.ToArgb();
        if (!pics.TryGetValue(key, out q)) {              // the white picture in that color
            var n = new Bitmap(i.Width, i.Height, PixelFormat.Format32bppArgb); using (var s = new Bitmap(i)) for (int y = 0; y < s.Height; y++) for (int x = 0; x < s.Width; x++) n.SetPixel(x, y, Color.FromArgb(s.GetPixel(x, y).A, c.R, c.G, c.B)); pics[key] = q = n;
        }
        float w = i.Width * k, h = i.Height * k; g.DrawImage(q, new RectangleF(cx - w / 2, cy - h / 2, w, h));
    }
    static readonly StringFormat Tight = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip | StringFormatFlags.MeasureTrailingSpaces }, Wrapped = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = 0 };
    float Wide(string s, Face f, float px) { return g.MeasureString(s, f.At(px), new PointF(0, 0), Tight).Width; }
    float T(string s, Face f, float px, Color c, float x, float middle, int align = 0) {     // align: 0 from x, 1 around x, 2 up to x
        float w = Wide(s, f, px); if (align > 0) x -= align == 1 ? w / 2 : w;
        using (var b = new SolidBrush(c)) g.DrawString(s, f.At(px), b, x, f.Top(px, middle), Tight); return x + w;
    }
    string Cut(string s, Face f, float px, float most) { if (Wide(s, f, px) <= most) return s; while (s.Length > 1 && Wide(s + "...", f, px) > most) s = s.Substring(0, s.Length - 1); return s + "..."; }
    float Words(string s, Face f, float px, Color c, float x, float y, float w) {
        float h = g.MeasureString(s, f.At(px), new SizeF(w, 5000), Wrapped).Height; using (var b = new SolidBrush(c)) g.DrawString(s, f.At(px), b, new RectangleF(x, y, w + 2, h + 10), Wrapped); return y + h;
    }
    static GraphicsPath Round(RectangleF r, float d) {
        var p = new GraphicsPath(); d *= 2; p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
    }
    void Box(float x, float y, float w, float h, float d, Color? fill, Color? line, float thick = 1.4f) {
        using (var p = Round(new RectangleF(x, y, w, h), d)) { if (fill != null) using (var b = new SolidBrush(fill.Value)) g.FillPath(b, p); if (line != null) using (var e = new Pen(line.Value, thick)) g.DrawPath(e, p); }
    }
    void Rule(float x0, float y0, float x1, float y1, Color c, float thick = 1.2f) { using (var p = new Pen(c, thick)) g.DrawLine(p, x0, y0, x1, y1); }
    void Slashes(float x, float y, float h, float lean, float w, float step) { using (var b = new SolidBrush(Yellow)) for (int i = 0; i < 3; i++) g.FillPolygon(b, new[] { new PointF(x + lean + i * step, y), new PointF(x + lean + w + i * step, y), new PointF(x + w + i * step, y + h), new PointF(x + i * step, y + h) }); }
    bool Hot(string id) { return hot == id && ask == null; }
    void Spot_(string id, float x, float y, float w, float h, Action a) { spots.Add(new Spot { Id = id, At = new RectangleF(x, y, w, h), Do = a }); }
    void Solid(string id, string t, float x, float y, float w, float h, float px, Action a, bool on = true, bool cut = false) {
        var c = !on ? Color.FromArgb(120, 104, 40) : Hot(id) ? Bright : Yellow;
        if (cut) using (var b = new SolidBrush(c)) g.FillPolygon(b, new[] { new PointF(x + 12, y), new PointF(x + w, y), new PointF(x + w, y + h - 12), new PointF(x + w - 12, y + h), new PointF(x, y + h), new PointF(x, y + 12) }); else Box(x, y, w, h, 6, c, null);
        T(t, head, px, Color.FromArgb(14, 14, 16), x + w / 2, y + h / 2, 1); if (on) Spot_(id, x, y, w, h, a);
    }
    void Hollow(string id, string t, float x, float y, float w, float h, float px, Action a, bool on = true) {
        Box(x, y, w, h, 7, Hot(id) && on ? Faint : Panel_, on ? Hot(id) ? Yellow : Color.FromArgb(200, 200, 204) : Edge, 1.8f); T(t, bold, px, on ? White : Edge, x + w / 2, y + h / 2, 1); if (on) Spot_(id, x, y, w, h, a);
    }
    void Link(string id, string t, float px, float right, float middle, Action a) { float w = Wide(t, semi, px); T(t, semi, px, Hot(id) ? White : Grey, right - w, middle); if (Hot(id)) Rule(right - w, middle + px * .55f, right, middle + px * .55f, White); Spot_(id, right - w - 8, middle - 16, w + 16, 32, a); }
    void Toggle(string id, bool on, float x, float y, Action a) {
        const float w = 74, h = 38; Box(x, y, w, h, h / 2 - .1f, on ? Hot(id) ? Bright : Yellow : Hot(id) ? Grey : Color.FromArgb(116, 118, 126), null);
        using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, on ? x + w - h + 4 : x + 4, y + 4, h - 8, h - 8); Spot_(id, x, y, w, h, a);
    }
    float Chip(string t, float x, float middle, Color fill, Color line) { float w = Wide(t, semi, 20) + 24; Box(x, middle - 16, w, 32, 5, fill, line); T(t, semi, 20, Color.White, x + 12, middle); return x + w; }
    void Title(string t, float end = 1562) { Slashes(245, 205, 31, 21, 15, 23); float x = T(t, slant, 47, White, 342, 220); Rule(x + 22, 221, end, 221, Yellow, 2.4f); }
    void Bar(string id, float x, float y, float h, float total, float view) {      // a scroll bar, and how far one can go
        longest[id] = Math.Max(0, total - view); seen[id] = Math.Min(Off(id), longest[id]); scroll[id] = seen[id]; if (total <= view) return;
        float k = Math.Max(60, h * view / total); bool on = pulling == id || Hot("bar " + id); Box(x, y, 10, h, 5, Faint, null); Box(x, y + (h - k) * scroll[id] / longest[id], 10, k, 5, on ? Bright : Yellow, null);
        spots.Add(new Spot { Id = "bar " + id, At = new RectangleF(x - 4, y, 18, h), Bar = id, Knob = k });
    }
    string pulling = ""; float pullTop, pullRoom, pullAt;       // the bar in hand: its top, how far its knob can go, where the hand holds it
    void Pull(float y) { float most; if (!longest.TryGetValue(pulling, out most) || pullRoom <= 0) return; scroll[pulling] = Math.Max(0, Math.Min(most, (y - pullAt - pullTop) / pullRoom * most)); Invalidate(); }
    float Off(string id) { float v; return scroll.TryGetValue(id, out v) ? v : 0; }

    protected override void OnPaint(PaintEventArgs e) {
        g = e.Graphics; scale = Math.Min(ClientSize.Width / W, ClientSize.Height / H); if (scale <= 0) return; ox = (ClientSize.Width - W * scale) / 2; oy = (ClientSize.Height - H * scale) / 2;
        g.Clear(Dark); g.TranslateTransform(ox, oy); g.ScaleTransform(scale, scale); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        spots.Clear(); Frame();
        if (page == "mods") ModsPage(); else if (page == "live") LivePage(); else if (page == "settings") SettingsPage(); else if (page == "vehicles") VehiclesPage(); else if (page == "pick") PickPage(); else HelpPage();
        if (ask != null) Asking();
        if (IsHandleCreated) BeginInvoke((Action)PlaceBox);
        g.ResetTransform(); using (var p = new Pen(Faint)) g.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
    }
    void Go(string p) { page = p; find = ""; box.Text = ""; scroll[p] = 0; catching = keyNote = ""; draft = p == "settings" ? new Dictionary<string, string>(Core.Set) : null; if (p == "settings") draft["game"] = Core.Game; if (p == "vehicles") try { white = Core.Whitelist(); } catch { } if (p == "pick") { choice = Core.ForQ(); from = "ALL"; } if (p == "pick" || p == "vehicles") Scan(); Look(true); }
    void Frame() {
        var h = Pic("header"); if (h != null) g.DrawImage(h, 0, 0, W, 175);
        spots.Add(new Spot { Id = "drag", At = new RectangleF(0, 0, W, 175), Drag = true });
        // window buttons
        var c = Hot("min") ? Yellow : White; Rule(1430, 25, 1449, 25, c, 2); Spot_("min", 1416, 4, 48, 42, () => WindowState = FormWindowState.Minimized);
        c = Hot("max") ? Yellow : White; using (var p = new Pen(c, 2)) g.DrawRectangle(p, 1488, 17, 16, 16); Spot_("max", 1472, 4, 48, 42, Max);
        c = Hot("close") ? Yellow : White; Rule(1544, 17, 1560, 33, c, 2); Rule(1560, 17, 1544, 33, c, 2); Spot_("close", 1528, 4, 50, 42, Close);
        // is the game there
        Rule(1098, 77, 1098, 129, Yellow, 2); string s = Core.Game == "" ? "Not found" : running ? "Game running" : "Dirt Town found";
        using (var b = new SolidBrush(Core.Game == "" ? Color.FromArgb(225, 70, 50) : running ? Yellow : Color.FromArgb(38, 160, 38))) g.FillEllipse(b, 1121, 94, 18, 18); T(s, text, 23, White, 1151, 103);
        Solid("check", "CHECK FOR UPDATES", 1322, 78, 247, 51, 25, CheckAll, !busy);
        // the side
        Rule(0, 174.5f, W, 174.5f, Edge); Rule(219.5f, 175, 219.5f, 937, Edge); Rule(0, 937, W, 937, Edge);
        Nav("mods", "Mods", 248); Nav("live", "Live List", 317); Nav("settings", "Settings", 386); Nav("help", "Help", 455);
        Rule(24, 505, 208, 505, Faint);
        Out("github", "GitHub", 555, Core.GitHub); Out("discord", "Discord", 624, Core.Discord);
        Slashes(5, 886, 49, 36, 22, 34);
        Rule(24, 965.5f, 641, 965.5f, Edge); Rule(945, 965.5f, 1561, 965.5f, Edge); T("Made by razzerspark", semi, 23, White, W / 2, 964, 1); T("v" + Core.Version, text, 17, Grey, 1561, 951, 2);
    }
    void Nav(string id, string t, float y) {
        bool on = page == id || id == "mods" && (page == "vehicles" || page == "pick"); if (on) { Box(22, y - 28, 189, 57, 7, Yellow, null); Box(10, y - 41, 8, 82, 2, Yellow, null); } else if (Hot("nav " + id)) Box(22, y - 28, 189, 57, 7, Faint, null);
        var c = on ? Color.FromArgb(14, 14, 16) : White; Pic(Pic("nav_" + id), 53, y, 1, c); T(t, semi, 27, c, 91, y); Spot_("nav " + id, 22, y - 28, 189, 57, () => Go(id));
    }
    void Out(string id, string t, float y, string to) {
        bool h = Hot(id); if (h) Box(22, y - 28, 189, 57, 7, Faint, null); var c = h ? Yellow : White;
        using (var p = new Pen(c, 2.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round }) {
            if (id == "github") {                         // a branch
                g.DrawEllipse(p, 41, y - 16, 8, 8); g.DrawEllipse(p, 41, y + 8, 8, 8); g.DrawEllipse(p, 57, y - 10, 8, 8); g.DrawLine(p, 45, y - 7, 45, y + 7); g.DrawBezier(p, 61, y - 1, 61, y + 5, 45, y + 1, 45, y + 7);
            } else {                                      // people talking
                using (var q = Round(new RectangleF(37, y - 15, 32, 23), 6)) g.DrawPath(p, q); using (var b = new SolidBrush(h ? Faint : Dark)) g.FillRectangle(b, 46, y + 5, 8, 6); g.DrawLines(p, new[] { new PointF(45, y + 8), new PointF(45, y + 16), new PointF(54, y + 8) });
                using (var b = new SolidBrush(c)) for (int i = 0; i < 3; i++) g.FillEllipse(b, 44 + i * 7.5f, y - 6, 4, 4);
            }
            float a = T(t, semi, 27, c, 91, y) + 10; p.Width = 1.8f; g.DrawLines(p, new[] { new PointF(a + 3, y - 7), new PointF(a + 11, y - 7), new PointF(a + 11, y + 1) }); g.DrawLine(p, a + 11, y - 7, a + 1, y + 3);
        }
        Spot_(id, 22, y - 28, 189, 57, () => Safe(() => Core.Open(to)));
    }

    // ---- Mods
    void ModsPage() {
        Title("MODS"); var l = Core.Book.Mods; const float top = 266, view = 386, step = 195; float all = (l.Count + 1) / 2 * step - 8;
        var old = g.Clip; g.SetClip(new RectangleF(236, top - 1, 1334, view + 2)); int before = spots.Count;
        for (int i = 0; i < l.Count; i++) { float y = top + 2 + i / 2 * step - Off("mods"); if (y > top + view || y + step < top) continue; Card(l[i], i % 2 == 0 ? 239 : 904, y, i % 2 == 0 ? 650 : 660); }
        if (l.Count % 2 == 1) { float y = top + 2 + l.Count / 2 * step - Off("mods"); using (var q = Round(new RectangleF(904, y, 660, 186), 10)) using (var e = new Pen(Faint, 2) { DashStyle = DashStyle.Dash }) g.DrawPath(e, q); T("MORE MODS ON THE WAY", slant, 28, Color.FromArgb(120, 122, 130), 1234, y + 80, 1); T("They show up here by themselves.", text, 20, Color.FromArgb(120, 122, 130), 1234, y + 115, 1); }
        for (int i = spots.Count - 1; i >= before; i--) { var r = RectangleF.Intersect(spots[i].At, new RectangleF(236, top, 1334, view)); if (r.IsEmpty) spots.RemoveAt(i); else spots[i].At = r; }
        g.Clip = old; Bar("mods", 1567, top, view, all, view);
        // somebody else's mod
        Box(239, 658, 1326, 155, 10, Panel_, Yellow, 2.4f); using (var b = new SolidBrush(Yellow)) g.FillPolygon(b, new[] { new PointF(265, 667), new PointF(561, 667), new PointF(553, 700), new PointF(254, 700) }); T("COMMUNITY SPOTLIGHT", slant, 24, Color.FromArgb(14, 14, 16), 408, 684, 1);
        Pic(Pic("people"), 330, 756, 1, White); Rule(419, 713, 419, 799, Edge, 2); T("Dirt Town More Players", bold, 34, White, 450, 722); T("Lets the host allow up to 8 players.", text, 24, White, 451, 757); T("Created by PSYCHO. Separate mod, installed on its own.", text, 21, Grey, 452, 788);
        Hollow("psycho page", "VIEW ON GITHUB", 1079, 722, 241, 52, 23, () => Safe(() => Core.Open(Core.PsychoPage))); Solid("psycho get", "DOWNLOAD", 1347, 722, 200, 52, 27, () => Safe(() => Core.Open(Core.PsychoDownload)));
        // the bottom
        Rule(220, 835.5f, W, 835.5f, Edge); float x = T(status, bold, 26, White, 248, 885) + 26; Box(x, 877, 1168 - x, 18, 9, Faint, null); if (progress > 0) Box(x, 877, Math.Max(18, (1168 - x) * progress / 100), 18, 9, Yellow, null);
        Solid("launch", "LAUNCH DIRT TOWN", 1198, 853, 367, 66, 37, () => Safe(() => { if (running) throw new Oops("Dirt Town is already running."); Core.Open("steam://rungameid/5275590"); }), !busy && Core.Game != "", true);
    }
    void Card(Mod m, float x, float y, float w) {
        Box(x, y, w, 186, 10, Panel_, Edge); var v = Core.Installed(m.Id); bool have = v != "", old = Core.Outdated(m), fits = Core.Game == "" || Core.Fits(m), pick = m.Pick != "" && have;
        var i = Pic(pick ? "stock_" + qNow.ToLowerInvariant() : m.Icon) ?? Pic(m.Icon); if (i == null && m.IconPng != "") try { if (!pics.TryGetValue("mod " + m.Id, out i)) pics["mod " + m.Id] = i = Image.FromStream(new MemoryStream(Convert.FromBase64String(m.IconPng))); } catch { } i = i ?? Pic("nav_mods"); Pic(i, x + 82, y + 94, Math.Min(1, 126f / i.Width), White);
        Rule(x + 158, y + 26, x + 158, y + 160, Edge, 2); float a = x + 185, c1 = pick ? 36 : 45, c2 = pick ? 71 : 82, c3 = pick ? 107 : 129;
        T(Cut(m.Name, bold, 34, w - 290), bold, 34, White, a, y + c1); T(Cut(m.Line, text, 23, w - 200), text, 23, White, a, y + c2);
        string was = have ? "" : Core.Before(m); float e = Chip("v" + (have ? v : was != "" ? was : m.Version), a + 2, y + c3, Color.FromArgb(56, 58, 65), Edge) + 20;
        if (!fits) Chip(have ? "Waiting for an update" : "Not ready for this game version", e, y + c3, Color.FromArgb(120, 40, 30), Color.FromArgb(190, 80, 60));
        else if (old) Chip("Update available", e, y + c3, Color.FromArgb(172, 72, 8), Color.FromArgb(214, 110, 40)); else if (have && now_.Refused(m)) Chip("Not working with this game", e, y + c3, Color.FromArgb(120, 40, 30), Color.FromArgb(190, 80, 60)); else if (have && running && !now_.Starting && !now_.Loaded(m)) Chip("Restart the game", e, y + c3, Color.FromArgb(172, 72, 8), Color.FromArgb(214, 110, 40)); else if (have) Chip(running ? "Running" : "Installed", e, y + c3, Color.FromArgb(24, 110, 24), Color.FromArgb(52, 150, 52)); else Chip("Not installed", e, y + c3, Color.FromArgb(82, 84, 92), Color.FromArgb(128, 130, 138));
        if (have && m.Switch != "") { bool on = Core.On(Core.GetIni(m.Id, m.Switch) ?? "true"); Toggle("on " + m.Id, on, x + w - 98, y + c1 - 19, () => Safe(() => { Core.PutIni(m.Id, m.Switch, on ? "false" : "true"); Look(true); })); }
        float r = x + w - 24;
        if (!have) { if (fits) Solid("get " + m.Id, was != "" ? "UPDATE" : "INSTALL", r - 157, y + c3 - 20, 157, 40, 27, () => Do(new[] { m }), !busy); }
        else {
            if (old && fits) Solid("up " + m.Id, "UPDATE", r - 131, y + c3 - 20, 131, 40, 25, () => Do(new[] { m }), !busy);
            else if (m.Button == "vehicles") Hollow("open " + m.Id, "VEHICLES", r - 131, y + c3 - 20, 131, 40, 21, () => Go("vehicles"));
            else if (m.Button == "log") Hollow("open " + m.Id, "OPEN LOG", r - 131, y + c3 - 20, 131, 40, 21, OpenLog);
            Link("rm " + m.Id, "Remove", 19, r, pick || m.Button != "" || old ? y + 169 : y + c3, () => { if (busy) return; Ask("Remove " + m.Name + "?", "Your settings and lists are kept, in case you install it again.", "REMOVE", () => Run("Removing " + m.Name, say => Core.Remove(m), null)); });
        }
        if (pick) {
            var q = qList.FirstOrDefault(z => string.Equals(z.Id, qNow, StringComparison.OrdinalIgnoreCase) || string.Equals(z.Name, qNow, StringComparison.OrdinalIgnoreCase)); string id = "pick " + m.Id;
            Box(x + 191, y + 130, 360, 41, 6, Hot(id) ? Faint : Panel_, Hot(id) ? Yellow : Color.FromArgb(190, 190, 194), 1.6f); T(Cut(q == null ? qNow == "" || qNow == "none" ? "Choose a vehicle" : qNow : q.Name, text, 23, 296), text, 23, White, x + 207, y + 151); using (var p = new Pen(White, 2.4f)) g.DrawLines(p, new[] { new PointF(x + 519, y + 147), new PointF(x + 526, y + 155), new PointF(x + 533, y + 147) });
            Spot_(id, x + 191, y + 130, 360, 41, () => Go("pick"));
        }
    }

    // ---- Q Vehicle: every vehicle of this player's game and mods, to click
    List<Core.Vehicle> choice = new List<Core.Vehicle>(); string find = "", from = "ALL", typing = "";
    static bool Has(Core.Vehicle v, string s) { foreach (var w in s.Split(' ')) if (w != "" && (v.Name + " " + v.From + " " + v.Id).IndexOf(w, StringComparison.CurrentCultureIgnoreCase) < 0) return false; return true; }
    void SearchBox(float x, float y, float w) {
        Box(x, y, w, 42, 7, Dark, find != "" ? Yellow : Edge, 1.8f); using (var p = new Pen(Grey, 2.4f)) { g.DrawEllipse(p, x + 14, y + 12, 13, 13); g.DrawLine(p, x + 25, y + 24, x + 31, y + 30); }
        boxAt = new RectangleF(x + 42, y + 5, w - 86, 32);
        if (find != "") { var c = Hot("clear") ? White : Grey; Rule(x + w - 28, y + 15, x + w - 16, y + 27, c, 2.4f); Rule(x + w - 16, y + 15, x + w - 28, y + 27, c, 2.4f); Spot_("clear", x + w - 40, y, 40, 42, () => { box.Text = ""; box.Focus(); }); }
        Spot_("search", x, y, w - 40, 42, () => box.Focus());
    }
    // the place to type in: Windows' own text box, laid over the drawn one
    readonly TextBox box = new TextBox { BorderStyle = BorderStyle.None, Visible = false, MaxLength = 40, TabStop = false }; RectangleF boxAt;
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string l);
    void MakeBox() {
        box.BackColor = Dark; box.ForeColor = White; Controls.Add(box);
        box.TextChanged += (a, b) => { if (find == box.Text) return; find = box.Text; scroll[page] = 0; Invalidate(); };
        box.HandleCreated += (a, b) => { try { SendMessage(box.Handle, 0x1501, (IntPtr)1, "Type to search"); } catch { } };
        box.MouseWheel += (a, b) => { var h = b as HandledMouseEventArgs; if (h != null) h.Handled = true; OnMouseWheel(new MouseEventArgs(b.Button, b.Clicks, box.Left + b.X, box.Top + b.Y, b.Delta)); };
    }
    float boxPx;
    void PlaceBox() {
        bool show = (page == "pick" || page == "vehicles") && ask == null && boxAt.Width > 0;
        if (show) {
            float px = Math.Max(8, 20 * scale); if (Math.Abs(px - boxPx) > .3f) { boxPx = px; box.Font = new Font(sys.Family, px, FontStyle.Regular, GraphicsUnit.Pixel); }
            int w = (int)(boxAt.Width * scale), y = (int)(oy + (boxAt.Y + boxAt.Height / 2) * scale - box.Height / 2f); var at = new Rectangle((int)(ox + boxAt.X * scale), y, w, box.Height); if (box.Bounds != at) box.Bounds = at;
        }
        if (show != box.Visible) { box.Visible = show; if (show) box.Focus(); else { ActiveControl = null; Focus(); } }
    }
    protected override void OnKeyPress(KeyPressEventArgs e) {     // typed without clicking the box first
        if (!box.Visible || box.Focused || char.IsControl(e.KeyChar)) return;
        box.Focus(); box.AppendText(e.KeyChar.ToString()); e.Handled = true;
    }
    // photos: read and made small beside the window's own work
    readonly Dictionary<string, Bitmap> photos = new Dictionary<string, Bitmap>(); readonly Queue<string> photoAge = new Queue<string>();
    Bitmap Photo(string path) {
        Bitmap b; if (path == null) return null; if (photos.TryGetValue(path, out b)) return b; photos[path] = null;
        ThreadPool.QueueUserWorkItem(o => { Bitmap s = null; try { using (var i = Image.FromStream(new MemoryStream(File.ReadAllBytes(path)))) { s = new Bitmap(480, 270, PixelFormat.Format32bppPArgb); using (var q = Graphics.FromImage(s)) { q.InterpolationMode = InterpolationMode.HighQualityBilinear; float k = Math.Max(480f / i.Width, 270f / i.Height); q.DrawImage(i, 240 - i.Width * k / 2, 135 - i.Height * k / 2, i.Width * k, i.Height * k); } } } catch { }
            try { BeginInvoke((Action)(() => { photos[path] = s; photoAge.Enqueue(path); while (photoAge.Count > 150) { var x = photoAge.Dequeue(); if (photos[x] != null) photos[x].Dispose(); photos.Remove(x); } Invalidate(); })); } catch { } });
        return null;
    }
    void Scan() { typing = "Reading your mods..."; ThreadPool.QueueUserWorkItem(o => { try { Core.ScanMods(); } catch { } try { BeginInvoke((Action)(() => { typing = ""; if (page == "pick") choice = Core.ForQ(); if (page == "vehicles") Safe(() => white = Core.Whitelist()); Invalidate(); })); } catch { } }); }
    void PickPage() {
        Title("Q VEHICLE", 780); SearchBox(800, 201, 330); float tx = 1144; foreach (var t in new[] { "ALL", "MODS", "GAME" }) { string id = "from " + t; bool on = from == t; Box(tx, 201, 82, 42, 7, on ? Yellow : Hot(id) ? Faint : Panel_, on ? Yellow : Edge); T(t, bold, 20, on ? Color.FromArgb(14, 14, 16) : White, tx + 41, 222, 1); Spot_(id, tx, 201, 82, 42, () => { from = t; scroll["pick"] = 0; Invalidate(); }); tx += 88; } Hollow("pick back", "BACK", 1418, 201, 146, 42, 20, () => Go("mods"));
        var l = choice.Where(v => (from == "ALL" || v.Modded == (from == "MODS")) && Has(v, find)).OrderByDescending(v => v.Modded).ToList(); var now = choice.FirstOrDefault(v => string.Equals(v.Id, qNow, StringComparison.OrdinalIgnoreCase) || string.Equals(v.Name, qNow, StringComparison.OrdinalIgnoreCase));
        float e = T("Q brings: ", text, 23, White, 246, 272); T(now == null ? "nothing picked yet" : Cut(now.Name, sys, 21, 560), sys, 21, Yellow, e, 272); T(typing != "" ? typing : l.Count == 1 ? "1 vehicle" : l.Count + " vehicles", semi, 21, Grey, 1562, 272, 2);
        const float top = 298, view = 626, cw = 326, ch = 236; var old = g.Clip; var inside = new RectangleF(236, top, 1330, view); Bar("pick", 1567, top, view, (l.Count + 3) / 4 * ch + 4, view); g.SetClip(inside);
        if (l.Count == 0 && typing == "") T(find != "" ? "Nothing matches your search." : "No vehicle mods found. Get some from the Workshop, on the game's MODS page.", text, 23, Grey, 246, 330);
        for (int i = 0; i < l.Count; i++) {
            float x = 239 + i % 4 * 332, y = top + 3 + i / 4 * ch - Off("pick"); if (y + ch < top || y > top + view) continue; var v = l[i]; string id = "q " + v.Id; bool on = v == now;
            Box(x, y, cw, ch - 10, 9, Hot(id) ? Faint : Panel_, on || Hot(id) ? Yellow : Edge, on ? 3.4f : 1.4f); var pic = Photo(v.Picture);
            if (pic != null) g.DrawImage(pic, x + 10, y + 10, cw - 20, 154); else { using (var b = new SolidBrush(Color.FromArgb(30, 32, 39))) g.FillRectangle(b, x + 10, y + 10, cw - 20, 154); var own = v.Modded ? null : Pic("stock_" + v.Id); Pic(own ?? Pic("truck"), x + cw / 2, y + 87, own == null ? .9f : .82f, own == null ? Color.FromArgb(120, 122, 130) : Color.FromArgb(225, 226, 230)); }
            if (on) { Box(x + 18, y + 18, 78, 30, 5, Yellow, null); T("Q KEY", bold, 18, Color.FromArgb(14, 14, 16), x + 57, y + 33, 1); }
            T(Cut(v.Name, sys, 19, cw - 28), sys, 19, on ? Yellow : White, x + 14, y + 184); T(Cut(!v.Modded ? "Dirt Town" : v.From == "" ? "From a mod" : v.From, text, 17, cw - 28), text, 17, Grey, x + 14, y + 208);
            var r = RectangleF.Intersect(new RectangleF(x, y, cw, ch - 10), inside); Spot_(id, r.X, r.Y, r.Width, r.Height, () => Safe(() => { Core.PutIni("zz_q_vehicle", "q vehicle", v.Id); Look(true); }));
        }
        g.Clip = old;
    }
    void OpenLog() { Safe(() => { if (!File.Exists(Core.LogFile)) throw new Oops("There is no log yet. It begins the first time somebody is blocked."); Core.Open(Core.LogFile); }); }

    // ---- Vehicles (the whitelist)
    void VehiclesPage() {
        Title("VEHICLES", 760); SearchBox(780, 201, 306); Hollow("white all", "ALLOW ALL", 1100, 201, 140, 42, 20, () => White_(true)); Hollow("white none", "BLOCK ALL", 1252, 201, 140, 42, 20, () => White_(false)); Hollow("white back", "BACK", 1404, 201, 160, 42, 20, () => Go("mods"));
        T("Click a vehicle to allow or block it. It counts within two seconds, even while you host.", text, 23, White, 246, 272);
        T(white.Count(v => v.Allowed) + " allowed, " + white.Count(v => !v.Allowed) + " blocked" + (find != "" ? ". ALLOW ALL and BLOCK ALL change only what your search shows." : ""), semi, 21, Yellow, 246, 305);
        const float top = 330, view = 590; var old = g.Clip; var inside = new RectangleF(236, top, 1330, view); g.SetClip(inside);
        var l = white.Where(v => Has(v, find)).ToList(); for (int i = 0; i < l.Count; i++) {
            float x = 239 + i % 3 * 442, y = top + 3 + i / 3 * 62 - Off("vehicles"); if (y + 62 < top || y > top + view) continue; var v = l[i]; string id = "v " + v.Id;
            Box(x, y, 430, 52, 8, Hot(id) ? Faint : Panel_, v.Allowed ? Edge : Color.FromArgb(150, 60, 45)); var c = v.Allowed ? Yellow : Color.FromArgb(200, 70, 50);
            Box(x + 14, y + 13, 26, 26, 5, v.Allowed ? Yellow : (Color?)null, c, 2); using (var p = new Pen(v.Allowed ? Color.FromArgb(14, 14, 16) : c, 3)) if (v.Allowed) g.DrawLines(p, new[] { new PointF(x + 20, y + 26), new PointF(x + 25, y + 32), new PointF(x + 34, y + 20) }); else { g.DrawLine(p, x + 20, y + 19, x + 34, y + 33); g.DrawLine(p, x + 34, y + 19, x + 20, y + 33); }
            T(Cut(v.Name, sys, 20, 280), sys, 20, v.Allowed ? White : Grey, x + 54, y + 26); if (!v.Allowed) T("Blocked", semi, 18, c, x + 418, y + 26, 2);
            var r = RectangleF.Intersect(new RectangleF(x, y, 430, 52), inside); Spot_(id, r.X, r.Y, r.Width, r.Height, () => Safe(() => { v.Allowed = !v.Allowed; Core.SaveWhitelist(white); Look(true); }));
        }
        g.Clip = old; Bar("vehicles", 1567, top, view, (l.Count + 2) / 3 * 62 + 6, view);
    }
    void White_(bool on) { Safe(() => { foreach (var v in white.Where(z => Has(z, find))) v.Allowed = on; Core.SaveWhitelist(white); Look(true); }); }

    // ---- Live List
    void LivePage() {
        Title("LIVE LIST"); var able = Core.Book.Mods.Where(m => (m.Id == "zz_q_vehicle" || m.Id == "vehicle_whitelist" || m.Id == "force_despawn") && Core.Installed(m.Id) != "").ToList(); bool works = running && able.Any(m => now_.Loaded(m) && !now_.Refused(m));
        string say = able.Count == 0 ? "Install Q Vehicle or Vehicle Whitelist first." : works ? "Live. Shows what happens in the game you host." : now_.Starting ? "Dirt Town is starting." : running && !now_.LoaderRan ? "The mods did not start. Close Dirt Town and start it again." : running ? "Restart Dirt Town, so that it loads the mods." : tries.Count > 0 && !allTime ? "Dirt Town is closed. This is your last game." : "Start Dirt Town and host a game.";
        using (var b = new SolidBrush(works ? Color.FromArgb(38, 160, 38) : running ? Color.FromArgb(214, 110, 40) : Grey)) g.FillEllipse(b, 246, 270, 16, 16); T(say, text, 23, White, 274, 278);
        Tab("THIS GAME", 958, !allTime, () => { allTime = false; Look(true); }); Tab("ALL TIME", 1108, allTime, () => { allTime = true; Look(true); }); Hollow("log", "OPEN LOG FILE", 1378, 257, 186, 42, 20, OpenLog);
        var no = tries.Where(t => !t.Got).ToList();
        Box(239, 318, 460, 600, 10, Panel_, Edge); Box(715, 318, 850, 600, 10, Panel_, Edge); T("WHO WAS BLOCKED", slant, 33, White, 262, 348); T(no.Count == 1 ? "1 time" : no.Count + " times", semi, 21, Yellow, 676, 348, 2); T("LATEST", slant, 33, White, 738, 348);
        T("Player", semi, 19, Grey, 262, 386); T("Times", semi, 19, Grey, 676, 386, 2); T("When", semi, 19, Grey, 738, 386); T("Player", semi, 19, Grey, 920, 386); T("Vehicle", semi, 19, Grey, 1160, 386); Rule(255, 402, 684, 402, Edge); Rule(731, 402, 1550, 402, Edge);
        const float top = 404, view = 504, row = 42; var old = g.Clip;
        if (no.Count == 0) T("Nobody yet.", text, 22, Grey, 262, 430);
        if (tries.Count == 0) { T(allTime ? Core.Installed("blocked_attempts_log") == "" ? "Install Blocked Attempts Log to keep a history of every game." : "Nobody has been blocked yet." : "Blocked vehicles and Q vehicles show up here as they happen.", text, 22, Grey, 738, 430); return; }
        var who = no.GroupBy(t => t.Who).OrderByDescending(x => x.Count()).ToList(); g.SetClip(new RectangleF(240, top, 458, view));
        for (int i = 0; i < who.Count; i++) { float y = top + row / 2 + i * row - Off("who"); if (y < top - row || y > top + view + row) continue; T(Cut(who[i].Key, sys, 21, 330), sys, 21, White, 262, y); T(who[i].Count().ToString(), bold, 24, Yellow, 676, y, 2); }
        g.SetClip(new RectangleF(716, top, 848, view));
        for (int i = 0; i < tries.Count; i++) { float y = top + row / 2 + i * row - Off("latest"); if (y < top - row) continue; if (y > top + view + row) break; var t = tries[tries.Count - 1 - i]; T(t.When == "" ? "Earlier" : allTime ? t.When.Substring(0, Math.Min(16, t.When.Length)) : t.When.Substring(Math.Min(11, t.When.Length)), text, 20, Grey, 738, y); T(Cut(t.Who, sys, 20, 225), sys, 20, White, 920, y); T(Cut(t.What, sys, 20, 265), sys, 20, White, 1160, y); T(t.How, semi, 18, t.How == "Despawned" ? Yellow : t.Got ? Color.FromArgb(80, 190, 80) : Color.FromArgb(225, 90, 70), 1535, y, 2); }
        g.Clip = old; Bar("who", 685, top, view, who.Count * row, view); Bar("latest", 1551, top, view, tries.Count * row, view);
    }
    void Tab(string t, float x, bool on, Action a) { string id = "tab " + t; Box(x, 257, 142, 42, 7, on ? Yellow : Hot(id) ? Faint : Panel_, on ? Yellow : Edge); T(t, bold, 20, on ? Color.FromArgb(14, 14, 16) : White, x + 71, 278, 1); Spot_(id, x, 257, 142, 42, a); }

    // ---- Settings: a draft, until Save
    void SettingsPage() {
        Title("SETTINGS"); Box(241, 259, 1325, 267, 10, Panel_, Color.FromArgb(150, 152, 160)); T("FOLDERS", slant, 34, White, 263, 285);
        Folder("Dirt Town folder", draft["game"] == "" ? "Not found" : draft["game"], 334, () => Pick("Choose the Dirt Town folder (the one with dirttown.exe in it)", d => { var x = Core.Resolve(d); if (x == "") throw new Oops("Dirt Town is not in that folder. In Steam, right-click Dirt Town, then Manage, then Browse local files. That is the one."); draft["game"] = x; }), draft["game"]);
        Folder("Mods folder", draft["game"] == "" ? "Not found" : Path.Combine(draft["game"], "mods"), 382, null, draft["game"] == "" ? "" : Path.Combine(draft["game"], "mods")); Folder("Backup folder", draft["backup"], 430, () => Pick("Choose where backups are kept", d => draft["backup"] = d), draft["backup"]);
        Hollow("find", "FIND MY GAME", 269, 467, 248, 42, 24, FindIt, !busy); if (busy) T(Cut(status, text, 20, 980), text, 20, Grey, 540, 488);
        Box(241, 547, 672, 280, 10, Panel_, Color.FromArgb(150, 152, 160)); T("KEY BINDS", slant, 34, White, 261, 572); string[,] keys = { { "Q Vehicle on/off", "key q" }, { "Whitelist on/off", "key whitelist" }, { "Show blocked attempts", "key show" }, { "Reload settings", "key reload" }, { "Force despawn", "key despawn" } };
        for (int i = 0; i < 5; i++) { Key(keys[i, 0], keys[i, 1], 613 + i * 47); if (i < 4) Rule(264, 636.5f + i * 47, 892, 636.5f + i * 47, Faint); }
        Box(933, 547, 632, 280, 10, Panel_, Color.FromArgb(150, 152, 160)); T("OPTIONS", slant, 34, White, 954, 572); Option_("Check for updates on startup", "check on startup", 620); Option_("Back up saves before updating", "back up saves", 675); Option_("Show notes on screen when someone is blocked", "tell the host", 731); Option_("Let the host spawn anything", "host can spawn anything", 787);
        for (int i = 0; i < 3; i++) Rule(956, 648 + i * 56, 1539, 648 + i * 56, Faint);
        bool changed = draft.Any(p => (p.Key == "game" ? Core.Game : Core.Set[p.Key]) != p.Value); T(keyNote != "" ? keyNote : changed ? "You have changes to save." : quiet ? status : "The key binds are for the host. They work while you play.", text, 21, changed || keyNote != "" ? Yellow : Grey, 246, 883);
        Hollow("reset", "RESET TO DEFAULTS", 1074, 855, 297, 54, 26, () => { foreach (var d in Core.Defaults) if (d[0] != "game") draft[d[0]] = d[1]; catching = keyNote = ""; Invalidate(); });
        Solid("save", "SAVE", 1397, 852, 168, 61, 36, () => Safe(() => { catching = keyNote = ""; var g0 = Core.Game; foreach (var p in draft) Core.Set[p.Key] = p.Value; Core.Game = draft["game"]; if (g0 != Core.Game) Core.ReadBack(); foreach (var p in draft) Core.Set[p.Key] = p.Value; Core.SaveSettings(); Core.PushSettings(); Say("Saved."); }));
    }
    void Folder(string t, string path, float y, Action browse, string open) {
        T(t, semi, 26, White, 268, y - 1); Rule(506, y - 17, 506, y + 17, Edge, 2); Box(540, y - 18, 699, 36, 6, Dark, Edge, 1.6f); T(Cut(path, sys, 19, 665), sys, 19, White, 558, y);
        if (browse != null) Hollow("browse " + t, "BROWSE", 1261, y - 18, 139, 36, 22, browse); Hollow("open " + t, "OPEN", 1418, y - 18, 124, 36, 22, () => Safe(() => { if (open == "") throw new Oops("Dirt Town was not found yet."); if (!Directory.Exists(open)) throw new Oops("This folder is not there yet. It is made when it is needed."); Core.Open(open); }));
    }
    void Pick(string t, Action<string> take) { using (var f = new FolderBrowserDialog { Description = t }) if (f.ShowDialog(this) == DialogResult.OK) Safe(() => take(f.SelectedPath)); Invalidate(); }
    void Key(string t, string id, float y) {
        T(t, text, 25, White, 264, y); Rule(523, y - 18, 523, y + 18, Edge, 2); string k = draft[id]; float w = Math.Max(71, Wide(k, semi, 23) + 42);
        if (catching == id) { Box(552, y - 23, 209, 46, 8, Color.FromArgb(34, 32, 22), Color.FromArgb(90, 255, 203, 2), 7); Box(555, y - 20, 203, 40, 6, Color.FromArgb(34, 32, 22), Yellow, 2.6f); T("Press a key...", text, 21, White, 656, y, 1); } else { Box(555, y - 19, w, 38, 6, Color.FromArgb(44, 46, 53), Edge, 1.8f); T(k, semi, 23, White, 555 + w / 2, y, 1); }
        Hollow("key " + id, "CHANGE", 771, y - 19, 122, 38, 21, () => { catching = catching == id ? "" : id; keyNote = catching == "" ? "" : "Press the key you want, or Esc to cancel."; Invalidate(); });
    }
    void Option_(string t, string id, float y) { T(t, text, 25, White, 957, y - 1); bool on = Core.On(draft[id]); Toggle("opt " + id, on, 1466, y - 19, () => { draft[id] = on ? "false" : "true"; Invalidate(); }); }
    static string KeyName(Keys k) {                       // as the mod loader writes it; "" = one that it does not take
        var c = k & Keys.KeyCode; string n = "";
        if (c >= Keys.F1 && c <= Keys.F24 || c >= Keys.A && c <= Keys.Z) n = c.ToString(); else if (c >= Keys.D0 && c <= Keys.D9) n = ((char)('0' + (c - Keys.D0))).ToString(); else if (c >= Keys.NumPad0 && c <= Keys.NumPad9) n = "Num" + (c - Keys.NumPad0);
        else switch (c) { case Keys.PageUp: n = "PgUp"; break; case Keys.PageDown: n = "PgDn"; break; case Keys.Home: n = "Home"; break; case Keys.End: n = "End"; break; case Keys.Insert: n = "Insert"; break; case Keys.Delete: n = "Delete"; break; case Keys.Pause: n = "Pause"; break; }
        if (n == "") return ""; return ((k & Keys.Control) != 0 ? "Ctrl+" : "") + ((k & Keys.Alt) != 0 ? "Alt+" : "") + ((k & Keys.Shift) != 0 ? "Shift+" : "") + n;
    }
    protected override bool ProcessCmdKey(ref Message m, Keys k) {
        var c = k & Keys.KeyCode;
        if (ask != null) { if (c == Keys.Escape) { ask = null; Invalidate(); } else if (c == Keys.Enter) { var q = ask; ask = null; Invalidate(); if (q.Do != null) q.Do(); } return true; }
        if (c == Keys.Escape && (page == "pick" || page == "vehicles")) { if (find != "") box.Text = ""; else Go("mods"); return true; }
        if (c == Keys.PageDown || c == Keys.PageUp || c == Keys.Down || c == Keys.Up) { string id = page == "live" ? "latest" : page; float most; if (catching == "" && longest.TryGetValue(id, out most) && most > 0) { scroll[id] = Math.Max(0, Math.Min(most, Off(id) + (c == Keys.PageDown ? 500 : c == Keys.PageUp ? -500 : c == Keys.Down ? 80 : -80))); Invalidate(); return true; } }
        if (catching == "") return base.ProcessCmdKey(ref m, k);
        if (c == Keys.ControlKey || c == Keys.ShiftKey || c == Keys.Menu) return true;
        if (c == Keys.Escape) { catching = keyNote = ""; Invalidate(); return true; }
        var n = KeyName(k); string[] all = { "key q", "key whitelist", "key show", "key reload", "key despawn" };
        if (n == "") keyNote = "That key can't be used. Try an F key, a letter or a number."; else if (n == "Q") keyNote = "Q is the game's own key for the vehicle. Pick another."; else if (all.Any(a => a != catching && string.Equals(draft[a], n, StringComparison.OrdinalIgnoreCase))) keyNote = n + " is already used for something else here."; else { draft[catching] = n; catching = keyNote = ""; }
        Invalidate(); return true;
    }

    // ---- Help
    static readonly string[][] Faq = {
        new[] { "How do I start?", "Close Dirt Town, click INSTALL on the mods you want, then click LAUNCH DIRT TOWN and host a game." },
        new[] { "Do my friends need this?", "No. Only the host installs the mods. They do nothing when you join somebody else's game." },
        new[] { "Can I change things while playing?", "Yes. The switches, the Q vehicle and the vehicle list all count within two seconds. Only installing, updating and removing need the game closed." },
        new[] { "What does the Q key do?", "Nobody gets a dirt bike. Q puts everybody in the vehicle the host picked, on clear ground beside them. The map must have the dirt bike unlocked." },
        new[] { "Dirt Town updated and the mods stopped", "A game update can switch the mods off until razzerspark updates them. Your saves are fine. Click CHECK FOR UPDATES later." },
        new[] { "Where are my backups?", "In the Backup folder shown in Settings. Your saves are copied there before each install, update or removal. The last ten copies are kept." },
        new[] { "How do I force a vehicle away?", "With Force Despawn, stand beside it and press Delete twice: the first shows which one. Or use Send back in the game's own list. Not while somebody is in it." },
        new[] { "How do I remove everything?", "Click Remove on each mod. The mod loader stays, as other mods may use it. To take that out too, delete version.dll in the Dirt Town folder." } };
    void HelpPage() {
        Title("HELP"); for (int i = 0; i < Faq.Length; i++) { float x = i % 2 == 0 ? 239 : 906, y = 262 + i / 2 * 150; Box(x, y, 656, 138, 10, Panel_, Edge); T(Faq[i][0], bold, 26, Yellow, x + 22, y + 27); Words(Faq[i][1], text, 21, White, x + 22, y + 46, 612); }
        T("Still stuck? Ask on Discord.", text, 23, White, 246, 890); Hollow("ask", "OPEN DISCORD", 560, 868, 220, 46, 22, () => Safe(() => Core.Open(Core.Discord)));
        T("Mod loader: Dirt Town Community Loader by Fabinext, based on veilednet's Dirt Town Mod Loader.", text, 18, Grey, 1562, 890, 2);
    }

    // ---- questions and work
    void Ask(string title, string t, string yes, Action a, string no = "CANCEL") { ask = new Question { Title = title, Text = t, Yes = yes, No = a == null ? null : no, Do = a }; Invalidate(); }
    void Asking() {
        using (var b = new SolidBrush(Color.FromArgb(190, 5, 6, 9))) g.FillRectangle(b, -2000, -2000, W + 4000, H + 4000); spots.Clear();
        float h = g.MeasureString(ask.Text, text.At(24), new SizeF(620, 2000), Wrapped).Height + 190, x = W / 2 - 350, y = H / 2 - h / 2; Box(x, y, 700, h, 12, Panel_, Yellow, 2.4f); T(ask.Title.ToUpperInvariant(), slant, 32, White, x + 40, y + 46); Words(ask.Text, text, 24, White, x + 40, y + 78, 620);
        var q = ask; float r = x + 660, w = Wide(q.Yes, head, 26) + 60; ask = null; Solid("ask yes", q.Yes, r - w, y + h - 78, w, 50, 26, () => { if (q.Do != null) q.Do(); }); if (q.No != null) Hollow("ask no", q.No, r - w - 170, y + h - 78, 152, 50, 22, () => { }); ask = q;
    }
    void Safe(Action a) { try { a(); } catch (Oops e) { Ask("Hold on", e.Message, "OK", null); } catch (UnauthorizedAccessException) { Ask("Hold on", "Windows would not let me change that file. Is it open somewhere else?", "OK", null); } catch (IOException) { Ask("Hold on", "That file is in use, or the disk is full. Close Dirt Town and try again.", "OK", null); } catch (Exception e) { Ask("Something went wrong", e.Message, "OK", null); } Invalidate(); }
    void Say(string t) { status = t; quiet = true; var x = new System.Windows.Forms.Timer { Interval = 5000 }; x.Tick += (a, b) => { x.Dispose(); quiet = false; Look(true); }; x.Start(); Look(true); }
    void Run(string what, Action<Action<string, int>> work, Action after) {
        if (busy) return; busy = true; quiet = false; status = what; progress = 0; Invalidate();
        new Thread(() => {
            Exception bad = null;
            try { work((s, p) => BeginInvoke((Action)(() => { status = s; progress = Math.Max(0, Math.Min(100, p)); Invalidate(); }))); } catch (Exception e) { bad = e; }
            try { BeginInvoke((Action)(() => { busy = false; progress = 100; Look(true); if (bad != null) Safe(() => { throw bad; }); else if (after != null) after(); })); } catch { }
        }) { IsBackground = true }.Start();
    }
    void Do(IEnumerable<Mod> mods, Action after = null) {   // what has to be settled first, then the work
        var l = mods.ToList(); if (running && after != null && Core.AppOld) { after(); return; } if (running) { Ask("Close Dirt Town first", "Save your game and close Dirt Town, then try again. Nothing was changed.", "OK", null); return; }
        if (!Core.CanWrite()) { Ask("Windows needs your permission", "Your Dirt Town folder is protected. I can start again as administrator, and Windows will ask you to click Yes.", "RESTART", () => Safe(() => { try { Process.Start(new ProcessStartInfo(Application.ExecutablePath) { Verb = "runas", UseShellExecute = true }); } catch { throw new Oops("Permission was not given, so nothing was changed."); } Close(); })); return; }
        Action go = () => Run("Starting", say => Core.Install(l, say), after ?? (() => Say(l.Count == 1 ? l[0].Name + " is ready" : "Everything is ready")));
        if (Core.LoaderVersion() == "?") Ask("Another mod is in the way", "There is a version.dll in your Dirt Town folder that is not the loader these mods need. Another mod may have put it there. If you replace it, that mod may stop working. A copy goes in your Backup folder.", "REPLACE", go); else go();
    }
    void CheckOnly() { Run("Checking for updates", say => { say("Checking for updates", 40); try { Core.FetchBook(); } catch (Oops) { } }, null); }     // on startup: only looks, and never complains
    void CheckAll() {
        Run("Checking for updates", say => { say("Checking for updates", 40); Core.FetchBook(); }, () => {
            var l = Core.Game == "" ? new List<Mod>() : Core.Old().Where(Core.Fits).ToList(); Action app = () => { if (!Core.AppOld) { if (l.Count > 0) Ask("All up to date", "Updated: " + string.Join(", ", l.Select(m => m.Name).ToArray()) + ".", "OK", null); return; }
                Run("Updating this app", say => Core.UpdateApp(say), () => Ask("This app was updated", "Version " + Core.Book.AppVersion + " is ready. It starts after a restart.", "RESTART", () => { Process.Start(Application.ExecutablePath); Close(); }, "LATER")); };
            if (l.Count == 0 && !Core.AppOld) Say(build == "" && Core.Game != "" ? "No update yet for this game version" : "Everything is up to date"); else if (l.Count == 0) app(); else Do(l, app);
        });
    }
    void FindIt() {
        string found = ""; Run("Looking for Dirt Town", say => { found = Core.FindGame(); if (found == "") found = Core.SearchDrives(s => say(s, 50)); }, () => {
            if (found == "") { Ask("Still not found", "I could not find Dirt Town on your drives. In Steam, right-click Dirt Town, then Manage, then Browse local files, to see where it is. Then pick that folder in Settings.", "OK", null); return; }
            Core.Game = found; Core.Set["game"] = found; if (draft != null) draft["game"] = found; Safe(Core.SaveSettings); Core.ReadBack(); Say("Dirt Town found"); });
    }

    // ---- mouse and window
    PointF Sheet(Point p) { return new PointF((p.X - ox) / scale, (p.Y - oy) / scale); }
    Spot At(Point p) { var q = Sheet(p); for (int i = spots.Count - 1; i >= 0; i--) if (spots[i].At.Contains(q)) return spots[i]; return null; }
    protected override void OnMouseMove(MouseEventArgs e) { if (pulling != "") { if ((e.Button & MouseButtons.Left) != 0) { Pull(Sheet(e.Location).Y); return; } pulling = ""; } var s = At(e.Location); string n = s == null || s.Drag ? "" : s.Id; if (n != hot) { hot = n; Cursor = n == "" ? Cursors.Default : Cursors.Hand; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { if (hot != "") { hot = ""; Invalidate(); } }
    protected override void OnMouseDown(MouseEventArgs e) {
        if (e.Button != MouseButtons.Left) return; var s = At(e.Location); down = s == null ? "" : s.Id; if (s == null || s.Id != "search" && s.Id != "clear") if (box.Visible && box.Focused) { ActiveControl = null; Focus(); }
        if (s != null && s.Bar != null) { float y = Sheet(e.Location).Y, knob = s.At.Y + (s.At.Height - s.Knob) * Off(s.Bar) / Math.Max(1, longest[s.Bar]); pulling = s.Bar; pullTop = s.At.Y; pullRoom = s.At.Height - s.Knob; pullAt = y >= knob && y <= knob + s.Knob ? y - knob : s.Knob / 2; Pull(y); return; }
        if (s != null && s.Drag) { if (e.Clicks == 2) Max(); else try { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); } catch { } }
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        if (e.Button != MouseButtons.Left) return; if (pulling != "") { pulling = ""; Invalidate(); OnMouseMove(e); return; } var s = At(e.Location); if (s == null || s.Drag || s.Id != down || s.Do == null) return;
        if (ask != null) ask = null; else if (catching != "" && s.Id != "key " + catching) catching = keyNote = ""; Invalidate(); s.Do(); if (!IsDisposed) OnMouseMove(e);
    }
    protected override void OnMouseWheel(MouseEventArgs e) {
        var q = Sheet(e.Location); string id = page == "live" ? q.X < 705 ? "who" : "latest" : page; float most; if (ask != null || !longest.TryGetValue(id, out most)) return;
        scroll[id] = Math.Max(0, Math.Min(most, Off(id) - e.Delta / 120f * 80)); Invalidate();
    }
    void Max() { MaximizedBounds = Screen.FromHandle(Handle).WorkingArea; WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; }
    protected override void OnFormClosing(FormClosingEventArgs e) { if (busy && e.CloseReason == CloseReason.UserClosing && status.StartsWith("Installing")) { e.Cancel = true; return; } base.OnFormClosing(e); }
    protected override void WndProc(ref Message m) {
        if (m.Msg == 0x84 && WindowState == FormWindowState.Normal) {      // the edges: resize
            base.WndProc(ref m); long v = m.LParam.ToInt64(); var p = PointToClient(new Point((short)(v & 0xFFFF), (short)(v >> 16 & 0xFFFF))); int b = 4; bool l = p.X < b, r = p.X >= ClientSize.Width - b, t = p.Y < b, d = p.Y >= ClientSize.Height - b;
            int h = t ? l ? 13 : r ? 14 : 12 : d ? l ? 16 : r ? 17 : 15 : l ? 10 : r ? 11 : 0; if (h != 0) m.Result = (IntPtr)h; return;
        }
        if (m.Msg == 0x214) {                             // and keep the shape
            var r = (Box4)Marshal.PtrToStructure(m.LParam, typeof(Box4)); int e = m.WParam.ToInt32(), w = r.R - r.L, h = r.B - r.T;
            if (e == 3 || e == 6) r.R = r.L + (int)(h * W / H); else if (e == 4 || e == 5) r.T = r.B - (int)(w * H / W); else r.B = r.T + (int)(w * H / W); Marshal.StructureToPtr(r, m.LParam, false); m.Result = (IntPtr)1; return;
        }
        base.WndProc(ref m);
    }
    struct Box4 { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
}

static class Program {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread] static void Main() {
        try { SetProcessDPIAware(); } catch { }
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        try { Core.Start(); Application.Run(new Window()); } catch (Exception e) {
#if TEST
            Console.WriteLine(e);
#endif
            MessageBox.Show("The mod manager could not start.\n\n" + e.Message, "Project Gravel Mod Manager"); }
    }
}
