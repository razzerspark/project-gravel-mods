// Project Gravel Mod Manager, the window. Everything is drawn here on a 1585 x 910 sheet and scaled to the window.
// The pages count from 82 above it: their first line is at 165, right below the bar at the top (see OnPage).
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
[assembly: AssemblyVersion(Core.Version + ".0")]
[assembly: AssemblyFileVersion(Core.Version + ".0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.6.2")]

class Face {                                              // a font and where its capitals sit
    readonly PrivateFontCollection all = new PrivateFontCollection();      // one each, and kept: the font lives in it
    readonly FontFamily family; public FontFamily Family { get { return family; } } readonly float up, cap; readonly Dictionary<float, Font> sizes = new Dictionary<float, Font>();
    public Face(string file, string name, float capital, float ascent) {
        var b = Core.Resource(file); var p = Marshal.AllocCoTaskMem(b.Length); Marshal.Copy(b, 0, p, b.Length); all.AddMemoryFont(p, b.Length);
        uint n; try { AddFontMemResourceEx(p, (uint)b.Length, IntPtr.Zero, out n); } catch { }
        family = all.Families.FirstOrDefault(f => f.Name == name) ?? FontFamily.GenericSansSerif;
#if TEST
        try { family = new FontFamily(name); } catch { }
#endif
        cap = capital; up = ascent;
    }
    public Face(FontFamily f) { family = f; cap = .7f; up = (float)f.GetCellAscent(FontStyle.Regular) / f.GetEmHeight(FontStyle.Regular); }
    public Font At(float px) { Font f; if (!sizes.TryGetValue(px, out f)) sizes[px] = f = new Font(family, px, FontStyle.Regular, GraphicsUnit.Pixel); return f; }
    public float Top(float px, float middle) { return middle + cap * px / 2 - up * px; }
    [DllImport("gdi32.dll")] static extern IntPtr AddFontMemResourceEx(IntPtr p, uint n, IntPtr r, out uint c);
}

partial class Window : Form {
    const float W = 1585, H = 910, Up = 82;
    static Color Dark = Color.FromArgb(11, 12, 15), Panel_ = Color.FromArgb(38, 40, 45), Edge = Color.FromArgb(67, 70, 77), Yellow = Color.FromArgb(255, 186, 0), Bright = Color.FromArgb(255, 208, 77), White = Color.FromArgb(255, 248, 230), Grey = Color.FromArgb(160, 164, 171), Faint = Color.FromArgb(52, 55, 62), Green = Color.FromArgb(77, 184, 92), Red = Color.FromArgb(232, 85, 62), Orange = Color.FromArgb(245, 154, 27), GreenLine = Color.FromArgb(47, 122, 58), RedLine = Color.FromArgb(148, 54, 38), OrangeLine = Color.FromArgb(154, 92, 8);
    Face head, text, bold, sys;
    readonly Dictionary<string, Image> pics = new Dictionary<string, Image>();
    float scale = 1; const float ox = 0, oy = 0; Canvas g; Spread sheet = new Spread();      // see Canvas.cs: the sheet fills the window

    class Spot { public RectangleF At; public string Id; public Action Do; public bool Drag; public string Bar; public float Knob; }
    readonly List<Spot> spots = new List<Spot>(); string hot = "", down = "";
    string page = "mods"; readonly Dictionary<string, float> scroll = new Dictionary<string, float>(), longest = new Dictionary<string, float>();

    // what is going on
    bool busy; string status = ""; int progress = 100; bool running; Core.Report now_ = new Core.Report(); string build = ""; bool quiet;
    class Question { public Action<Question> Paint; public string Title, Text, Yes, No, Also; public Action Do, DoAlso; public Action<string> Take; }
    Question ask;
    string qNow = "";
    Dictionary<string, string> draft; string catching = "", keyNote = "";
    List<Core.Vehicle> white = new List<Core.Vehicle>();
    bool locked, fleet, eight, eightKnown; Core.LiveGame game; bool allTime; List<Core.Try> tries = new List<Core.Try>();
    readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 1000 };

    public Window() {
        Text = "Project Gravel Mod Manager"; FormBorderStyle = FormBorderStyle.None; DoubleBuffered = true; BackColor = Dark; KeyPreview = true; StartPosition = FormStartPosition.CenterScreen; MinimumSize = new Size(900, 517);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        using (var s = new MemoryStream(Core.Resource("app.ico"))) Icon = new Icon(s);
        head = new Face("head.ttf", "PG Slant2", .7f, .968f); text = new Face("text.ttf", "PG Text2", .7275f, .96875f); bold = new Face("bold.ttf", "PG Bold2", .7275f, .96875f);
        string ui = "Segoe UI";
#if TEST
        ui = "DejaVu Sans";
#endif
        FontFamily f; try { f = new FontFamily(ui); } catch { f = FontFamily.GenericSansSerif; } sys = new Face(f);      // names of players: any alphabet
        float dpi = 1; using (var x = CreateGraphics()) dpi = x.DpiX / 96f;
        var area = Screen.PrimaryScreen.WorkingArea; float w = Math.Min(1320 * dpi, Math.Min(area.Width * .94f, area.Height * .94f * W / H)); ClientSize = new Size((int)w, (int)(w * H / W));
        Contrast(Core.On(Core.Set["contrast"])); BackColor = Dark; Placed(); if (Core.On(Core.Set["maximised"])) WindowState = FormWindowState.Maximized; MakeBox(); MakeInk(); MakeNotes(); if (Core.Game != "" && Core.Book.Mods.Any(m => Core.Installed(m.Id) != "")) page = "home";      // with nothing installed yet, the mods come first
        Lang.Use(Core.Set["language"]); PatchStart(); StartIntro();
#if TEST
        Shown += (a, b) => Tour();
#endif
        Crew.Open = () => gm; Crew.Say = Say; DashStart(); tick.Tick += (a, b) => Look(false); tick.Start();
        Shown += (a, b) => { ThreadPool.QueueUserWorkItem(o => { try { Core.More(); } catch { } try { Core.ScanMods(); Core.FreshTypes(); Core.CountShop(); BeginInvoke((Action)(() => { qMark = ""; Look(true); })); } catch { } }); Look(true); ResumePage(); if (Places.Damaged || Places.Unreadable) MessageBox.Show(this, Lang.Of(Places.Warning), "Project Gravel Mod Manager"); if (People.Damaged) Ask("Your player list was damaged", "I could not read either player list. Check your backups before editing players or loading a preset. Saving new rules will replace the old ones.", "OK", null); if (Core.Game == "") Ask("Dirt Town was not found", "I looked where Steam keeps its games and could not find Dirt Town. I can search your drives, which takes a few minutes, or you can show me the folder in Settings.", "SEARCH", FindIt); lookAt = DateTime.UtcNow; };
        Look(true);
    }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.Style |= 0x20000 | 0x80000 | 0x10000; c.ClassStyle |= 8; return c; } }    // minimises from the taskbar

    // ---- once a second: is the game running, did a file change
    string mark = "", qMark = ""; List<Core.Vehicle> qList = new List<Core.Vehicle>();
    void Look(bool now) {
        try {
            try { if (Dash.Wanted) { bool crew = Crew.Synced; Dash.Know(crew ? Crew.Site.Site : Core.SiteName(), crew ? Crew.Shown : Places.All, crew); } } catch { }      // first, so that nothing below can keep the zones off the dashboard
            now_ = Core.Now(); running = now_.Running; build = Core.Game == "" ? "" : Core.Build();
            string m = running + build + Core.Game; { string go = launch.Now(running, DateTime.UtcNow); m += go; if (go == LaunchState.Starting) m += DateTime.UtcNow.Second; if (go == LaunchState.Late) { launch.Clear(); Say("Dirt Town has not started yet. Look at Steam, or try again."); } }
            foreach (var x in Core.Book.Mods) { m += "|" + Core.Installed(x.Id); if (x.Switch != "") m += Core.GetIni(x.Id, x.Switch); }
            qNow = Core.GetIni("zz_q_vehicle", "q vehicle") ?? "truck"; m += qNow;
            if (m != qMark) { qMark = m; qList = Core.ForQ(); Dash.Know(qList); if (Dash.Wanted) Dash.Tell(true); }
            m += now_.LoaderRan; foreach (var x in Core.Book.Mods) m += now_.Loaded(x) ? "1" : "0";
            { bool was = locked; locked = Core.Locked; if (was != locked && Journal.Now != null) { Journal.Add("lockdown", "", "", "", "ok", locked ? "on" : "off", "Host"); Hook.Send("lockdown", DateTime.UtcNow.Ticks.ToString(), locked ? "Lockdown on" : "Lockdown off", locked ? "Guests cannot spawn vehicles for now." : "Everybody can spawn vehicles again."); Note.Show("lockdown", locked ? "Lockdown on" : "Lockdown off", locked ? "Guests cannot spawn vehicles for now." : "Everybody can spawn again."); } } if (now || DateTime.Now.Second % 3 == 0) { eight = Core.PsychoRuns(); eightKnown = eight || Core.HasPsycho; } m += locked + "" + eight + eightKnown; game = running && Core.Installed("host_tools") != "" ? Core.Live() : null; People.Look(game, running); Hours.Look(game, DateTime.UtcNow); { var mine = game == null || game.State == "guest" ? null : game.Machines.FirstOrDefault(x => x.Driver == 0); if (mine == null) Dash.Mine = ""; } if (game != null && game.State != "guest") { Fleet.Look(game); { var mine = game.Machines.FirstOrDefault(x => x.Driver == 0); if (mine != null) Dash.Mine = mine.Id + "\t" + Fleet.No(mine.Serial); } try { Places.Push(game.Run, Core.SiteName()); } catch (Oops) { } if (game.State == "hosting" && !game.Paused) { try { Fleet.Clean(game); } catch (Oops) { } Speech.Push(game.Run); } }      // zones and names are for whoever plays alone as well
            m += "|" + (game == null ? "" : game.State + game.Paused);
            if (Fleet.Pending.Count > 0) m += "|cleanup" + DateTime.Now.Second;
            if (game != null || !running) Fleet.Push(game); BakeGameMap(); Helping(); Journal.Look(game, running); Watch(); if (page == "notes") m += "|" + Quiet.On + Quiet.Minutes; if (page == "card") m += "|" + Core.Locked; if (page == "history" || page == "backups" || page == "discordset") m += "|" + Journal.Changes + Hook.Problem; if (page == "cleanup" || page == "zones" || page == "say" || page == "game" || page == "people" || page == "strengths" || page == "person") m += "|" + DateTime.Now.Second / 2;
            Crew.Look(game, running); m += HintLook(); if (page == "jobs" || page == "mypay") m += "|" + DateTime.UtcNow.Second; if (page == "crew") m += "|" + Crew.Mark() + DateTime.UtcNow.Second / 2; m += Crew.Role + Crew.Link; if (Dash.Wanted) Dash.Map(Crew.DashMap(game));
            if (GridActive) GridRefresh(false); else if (gmDirty && DateTime.UtcNow >= gmSaveAt) GridSave();
            if (page == "paint") m += "|" + DateTime.UtcNow.Second; if (page == "live") { tries = allTime ? Core.AllTime() : Core.ThisGame(); m += "|" + allTime + tries.Count; }
            if (page == "home") { HomeRead(now); m += "|" + homeKey + homeNo + progress + (game == null ? 0 : DateTime.Now.Second / 2 + 1); }
            DashAgain(); if (page == "dash" || page == "home" || page == "look") m += "|" + DashMark(); if (page == "phone" || page == "dash" || page == "look") m += "|" + PhoneMark();
            if (!busy && !quiet) { status = Resting(); progress = 100; }
            PatchWelcome(); m += status; if (m != mark || now) { mark = m; Invalidate(); }
        } catch { }
    }
    int troubles; DateTime troubledAt;                     // looked up every ten seconds, not at each drawing
    int Troubled() { if (DateTime.UtcNow - troubledAt > TimeSpan.FromSeconds(10)) { troubledAt = DateTime.UtcNow; try { troubles = Core.Clashes().Count + (Core.Rival() != "" ? 1 : 0); } catch { troubles = 0; } } return troubles; }
    string Resting() {
        if (Core.Game == "") return "Dirt Town not found";
        if (build == "") return "Dirt Town has changed: check for updates";
        int n = Core.Old().Count + (Core.AppOld ? 1 : 0);
        var mine = Core.Book.Mods.Where(m => Core.Installed(m.Id) != "" && !Core.Outdated(m)).ToList();
        if (n == 0 && mine.Count > 0) {
            if (now_.Starting) return "Dirt Town is starting";
            if (running && !now_.LoaderRan) return "The mods did not start with the game";
            if (mine.Any(m => !now_.Loaded(m))) return running ? "Restart Dirt Town to use the new mods" : "Start Dirt Town to use the mods";
            if (running && Crew.Role == "guest") return Crew.Synced ? "Synced with the host" : "You are a guest. Crew Sync shows you the host's map";
            if (running) return "Your mods are running";
        }
        if (n == 0 && !Core.Book.Mods.Any(m => Core.Installed(m.Id) != "")) return "Click INSTALL on a mod to begin";
        return n == 0 ? "Everything is ready" : n == 1 ? "1 update ready" : n + " updates ready";
    }

    // ---- drawing: flat shapes with the top right and the bottom left corner cut off, as in the logos
    Image Pic(string n) { Image i; if (!pics.TryGetValue(n, out i)) { var b = Core.Resource(n + ".png"); pics[n] = i = b == null ? null : Image.FromStream(new MemoryStream(b)); } return i; }
    void Pic(Image i, float cx, float cy, float k, Color c) {
        if (i == null) return;
        Image q; string key = "tint " + i.GetHashCode() + " " + c.ToArgb();
        if (!pics.TryGetValue(key, out q)) {              // the white picture in that color
            var n = new Bitmap(i.Width, i.Height, PixelFormat.Format32bppArgb); using (var s = Graphics.FromImage(n)) using (var how = new ImageAttributes()) { var m = new ColorMatrix(new[] { new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 1, 0 }, new[] { c.R / 255f, c.G / 255f, c.B / 255f, 0, 1 } }); how.SetColorMatrix(m); s.DrawImage(i, new Rectangle(0, 0, n.Width, n.Height), 0, 0, i.Width, i.Height, GraphicsUnit.Pixel, how); } pics[key] = q = n;
        }
        float w = i.Width * k, h = i.Height * k; g.Icon(q, cx, cy, w, h);
    }
    void Icon_(string n, float cx, float cy, float size, Color c) { var i = Pic(n); if (i != null) Pic(i, cx, cy, size / Math.Max(i.Width, i.Height), c); }
    static readonly StringFormat Tight = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip | StringFormatFlags.MeasureTrailingSpaces }, Wrapped = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = 0 };
    float Raw(string s, Face f, float px) { return g.Wide(s, f, px, Tight); }
    float Wide(string s, Face f, float px) { s = Fit(s, f, ref px, 0); return Raw(s, f, px); }
    float T(string s, Face f, float px, Color c, float x, float middle, int align = 0, float room = 0) {     // align: 0 from x, 1 around x, 2 up to x; room: how wide it may get in another language
        s = Fit(s, f, ref px, room); float w = Raw(s, f, px); if (align == 0 && room == 0 && w > 300) { float most = sheet.VW - 24, end = g.ViewX(x + w, middle); if (end > most) { px *= Math.Max(.7f, 1 - (end - most) / (w * g.Narrow)); w = Raw(s, f, px); } } g.Put(s, f, px, c, x, middle, align, Tight); return align == 0 ? x + w : align == 1 ? x + w / 2 : x;
    }
    Face For(string s, Face f) { foreach (char c in s) if (c >= 0x250 && c != '\u2026') return sys; return f; }      // a name in another alphabet
    string Cut(string s, Face f, float px, float most) { if (Raw(s, f, px) <= most) return s; while (s.Length > 1 && Raw(s + "...", f, px) > most) s = s.Substring(0, s.Length - 1); return s + "..."; }
    void N(string s, Face f, float px, Color c, float x, float middle, float most) { f = For(s, f); s = Fit(s, f, ref px, most); s = Cut(s, f, px, most); g.Put(s, f, px, c, x, middle, 0, Tight); }
    float Tall(string s, Face f, float px, float w) { s = FitTall(s, f, ref px, w); return RawTall(s, f, px, w); }
    float RawTall(string s, Face f, float px, float w) { return g.Tall(s, f, px, w, Wrapped); }
    float Words(string s, Face f, float px, Color c, float x, float y, float w) { s = FitTall(s, f, ref px, w); float h = RawTall(s, f, px, w); g.Words(s, f, px, c, x, y, w, h, Wrapped); return y + h; }
    static GraphicsPath Shape(float x, float y, float w, float h, float c) {
        var p = new GraphicsPath(); if (c <= 0) p.AddRectangle(new RectangleF(x, y, w, h)); else p.AddPolygon(new[] { new PointF(x, y), new PointF(x + w - c, y), new PointF(x + w, y + c), new PointF(x + w, y + h), new PointF(x + c, y + h), new PointF(x, y + h - c) }); return p;
    }
    void Box(float x, float y, float w, float h, float c, Color? fill, Color? line, float thick = 1.5f) {
        g.Box(x, y, w, h, c, fill, line, thick);
    }
    void Rule(float x0, float y0, float x1, float y1, Color c, float thick = 1.5f) { g.Rule(x0, y0, x1, y1, c, thick); }
    void Dot(float x, float y, Color c) { using (var b = new SolidBrush(c)) g.FillEllipse(b, x - 6, y - 6, 12, 12); }
    void Slashes(float x, float y) { var was = g.Fix(x, y + 15); using (var b = new SolidBrush(Yellow)) for (int i = 0; i < 3; i++) g.FillPolygon(b, new[] { new PointF(x + 13 + i * 15, y), new PointF(x + 23.5f + i * 15, y), new PointF(x + 10.5f + i * 15, y + 30), new PointF(x + i * 15, y + 30) }); g.Transform = was; }
    bool Hot(string id) { return (hot == id || focus == id) && ask == null; }
    void Spot_(string id, float x, float y, float w, float h, Action a) { spots.Add(new Spot { Id = id, At = g.At(new RectangleF(x, y, w, h)), Do = a }); }
    static void Less(ref float y, ref float h, ref float px) { if (h < 34) return; float n = (float)Math.Round(h * Buttons); y += (h - n) / 2; h = n; px = Math.Max(13, px * (.88f + (Buttons - .74f) * .46f)); }      // buttons are a quarter lower than the place kept for them
    void Solid(string id, string t, float x, float y, float w, float h, float px, Action a, bool on = true) { Less(ref y, ref h, ref px); Box(x, y, w, h, 9, !on ? Color.FromArgb(118, 92, 22) : Hot(id) ? Bright : Yellow, null); T(t, head, px, Dark, x + w / 2, y + h / 2, 1, w - 18); if (on) Spot_(id, x, y, w, h, a); else Explain(id,x,y,w,h); }
    void Hollow(string id, string t, float x, float y, float w, float h, float px, Action a, bool on = true) { Less(ref y, ref h, ref px); Box(x, y, w, h, 9, Hot(id) && on ? Faint : Dark, !on ? Edge : Hot(id) ? Yellow : White, 1.5f); T(t, head, px, on ? White : Grey, x + w / 2, y + h / 2, 1, w - 18); if (on) Spot_(id, x, y, w, h, a); else Explain(id,x,y,w,h); }
    void Link(string id, string t, float px, float x, float middle, Action a) { float w = Wide(t, text, px); var c = Hot(id) ? White : Grey; T(t, text, px, c, x, middle); Rule(x, middle + px * .62f, x + w, middle + px * .62f, c, 1); Spot_(id, x - 8, middle - 16, w + 16, 32, a); }
    void Toggle(string id, bool on, float x, float y, Action a) { var was = g.Fix(x + 26, y + 13.5f); Box(x, y, 52, 27, 8, on ? Hot(id) ? Bright : Yellow : Hot(id) ? Grey : Edge, null); using (var b = new SolidBrush(Dark)) g.FillRectangle(b, on ? x + 28 : x + 5, y + 4, 19, 19); Spot_(id, x - 6, y - 6, 64, 39, a); g.Transform = was; }
    float Chip(string t, float x, float middle, Color c, Color line) { float w = Wide(t, bold, 14) + 30; Box(x, middle - 14, w, 28, 0, Dark, line, 1.3f); T(t, bold, 14, c, x + 15, middle); return x + w; }
    void State(string t, float x, float middle, float w, Color c) { Box(x, middle - 14, w, 28, 0, Dark, Color.FromArgb(170, c), 1.3f); T(t, bold, 14, c, x + w / 2, middle, 1); }
    void Title(string t, float end = 1553, bool sprayed = false) { var page_ = g.Fix(267, 199); var was = g.Transform; g.TranslateTransform(266, 188); g.ScaleTransform(.7f, .7f); Slashes(0, 0); g.Transform = was; float x = g.Page(sprayed ? Sprayed(t, head, 29, 311, 199) : T(t, head, 29, White, 311, 199), 199); g.Transform = page_; if (end > x + 40) Rule(x + 28, 199, end, 199, Edge, 1.5f); }
    void Tab(string id, string t, float x, float y, float w, float h, bool on, Action a) { float px = 15; Less(ref y, ref h, ref px); Box(x, y, w, h, 8, on ? Yellow : Hot(id) ? Faint : Panel_, on ? (Color?)null : Edge); T(t, head, px, on ? Dark : White, x + w / 2, y + h / 2, 1, w - 14); Spot_(id, x, y, w, h, a); }
    void Bar(string id, float x, float y, float h, float total, float view) {      // a scroll bar, and how far one can go
        if ((id=="workshop" && !shopRead) || (id=="backups" && copiesLoading)) return;
        longest[id] = Math.Max(0, total - view); if (Off(id)>longest[id]) { scroll[id]=longest[id]; Invalidate(); } if (total <= view) return;
        float k = Math.Max(60, h * view / total); bool on = pulling == id || Hot("bar " + id); float bw = 15 / g.Narrow, bx = x + (15 - bw) / 2; Box(bx, y, bw, h, 0, Panel_, Edge, 1); Box(bx, y + (h - k) * Off(id) / longest[id], bw, k, 0, on ? Bright : Yellow, null);
        spots.Add(new Spot { Id = "bar " + id, At = g.At(new RectangleF(x - 4, y, 23, h)), Bar = id, Knob = k * g.At(new RectangleF(x - 4, y, 23, h)).Height / h });
    }
    string pulling = ""; float pullTop, pullRoom, pullAt;       // the bar in hand: its top, how far its knob can go, where the hand holds it
    void Pull(float y) { float most; if (!longest.TryGetValue(pulling, out most) || pullRoom <= 0) return; scroll[pulling] = Math.Max(0, Math.Min(most, (y - pullAt - pullTop) / pullRoom * most)); Invalidate(); }
    float Off(string id) { float v; return scroll.TryGetValue(id, out v) ? v : 0; }
    void Keep(int from, RectangleF inside) { inside = g.Stretch(inside); for (int i = spots.Count - 1; i >= from; i--) { var r = RectangleF.Intersect(spots[i].At, inside); if (r.IsEmpty) spots.RemoveAt(i); else spots[i].At = r; } }     // nothing to click outside of a list

    protected override void OnPaint(PaintEventArgs e) {
        if (!PaintIntro(e.Graphics)) PaintPage(e.Graphics);
    }
    void PaintPage(Graphics surface) {
        if (ClientSize.Width < 1 || ClientSize.Height < 1) return; sheet = Spread.Of(ClientSize, Sized("size", 1), Ordinary(surface)); scale = sheet.Scale; Buttons = Sized("button size", .74f); Letters = Sized("text size", 1); g = new Canvas(surface, sheet);
        g.Clear(Dark); surface.SmoothingMode = SmoothingMode.AntiAlias; surface.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; surface.InterpolationMode = InterpolationMode.HighQualityBicubic; surface.PixelOffsetMode = PixelOffsetMode.HighQuality;
        if (finding) { PaintFind(); return; }
        reasonLine = ""; spots.Clear(); Frame(); first = spots.Count; var flat = g.Transform; if (page != "home" || !FullHome) g.TranslateTransform(0, -Up);
        try {
        if (page == "home") HomePage(); else if (page == "dash") DashPage(); else if (page == "phone") PhonePage(); else if (page == "look") LookPage(); else if (page == "health") HealthPage(); else if (page == "report") ReportPage(); else if (page == "credits") CreditsPage(); else if (page == "mods") ModsPage(); else if (page == "live") LivePage(); else if (page == "game") GamePage(); else if (page == "rules") RulesPage(); else if (page == "limits") LimitsPage(); else if (page == "people") PeoplePage(); else if (page == "strengths") StrengthsPage(); else if (page == "person") PersonPage(); else if (page == "groups") GroupsPage(); else if (page == "history") HistoryPage(); else if (page == "workshop") WorkshopPage(); else if (page == "backups") BackupsPage(); else if (page == "presets") PresetsPage(); else if (page == "cleanup") CleanupPage(); else if (page == "zones") ZonesPage(); else if (page == "crew") CrewPage(); else if (page == "jobs") JobsPage(); else if (page == "mypay") MyPayPage(); else if (page == "whypay") WhyPayPage(); else if (page == "paint") SitePaintPage(); else if (page == "say") SayPage(); else if (page == "discordset") DiscordPage(); else if (page == "notes") NotesPage(); else if (page == "card") CardPage(); else if (page == "compare") ComparePage(); else if (page == "sites") SitesPage(); else if (page == "versions") VersionsPage(); else if (page == "settings") SettingsPage(); else if (page == "vehicles") VehiclesPage(); else if (page == "pick") PickPage(); else if (page == "options") OptionsPage(); else HelpPage();
        } catch (Oops error) {
            // A protection list can also be read while drawing the fleet or cleanup.
            spots.Clear(); g.ResetClip(); g.ResetTransform();
            OpenPage("mods"); Ask("Hold on", error.Message, "OK", null); return;
        }
        g.Transform = flat;
        HintPaint(); Foot(); ReasonFoot(); if (ask != null) { Asking(); first = 0; } Ring();
        if (IsHandleCreated) BeginInvoke((Action)PlaceBox);
        g.ResetTransform(); surface.PixelOffsetMode = PixelOffsetMode.Default; if (WindowState != FormWindowState.Maximized) using (var p = new Pen(Edge)) surface.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
    }
    string qFor = "", listFor = ""; readonly HashSet<string> never = new HashSet<string>(StringComparer.OrdinalIgnoreCase); string fromPage = "groups";
    void OpenPage(string p) { GridClose(); patchOpen=false; if (page=="backups" || p=="backups") { spaceTurn++; copiesRead=false; } page = p; if (p=="backups") ReadCopies(); focus = jobFor = ""; if (p=="health") ReadHealth(); if (p=="report") { if (problem=="") problem=Problem.Make(); EndSupport(); } carSession = carNo = ""; shownFor = ""; chosen.Clear(); part = "ALL"; if (p != "options") qFor = ""; listFor = ""; if (p == "workshop") ReadMods(); find = ""; box.Text = ""; scroll[p] = 0; catching = keyNote = ""; draft = p == "settings" ? new Dictionary<string, string>(Core.Set) : null; if (p == "settings") draft["game"] = Core.Game; if (p == "vehicles" || p == "rules" || p == "limits") { Safe(LoadList); if (page != p) return; } if (p == "pick") { choice = Core.ForQ(); from = "ALL"; } if (p == "pick" || p == "vehicles" || p == "rules" || p == "limits") Scan(); Look(true); }
    void Foot() { using (var b = new SolidBrush(Dark)) g.FillRectangle(b, 0, H - 40, W, 40); Rule(0, H - 40, W, H - 40, Edge); T("Made by razzerspark", text, 16, Grey, sheet.BackX(sheet.VW / 2), H - 19, 1); { string v = "v" + Core.Version + (Core.Beta ? " BETA" : ""); float w = Wide(v, bold, 15); T(v, bold, 15, Hot("version") ? White : Core.Beta ? Yellow : Grey, 1553, H - 19, 2); Rule(1553 - w, H - 9, 1553, H - 9, Hot("version") ? White : Edge, 1); Spot_("version", 1553 - w - 10, H - 38, w + 20, 36, () => Go("versions")); } }

    // ---- Mods
    void ModsPage() {
        bool shop = Core.ShopAll > 0 || Core.ShopOff; Title("MODS", shop ? 1130 : 1553); var l = Core.Book.Mods.Where(m => !Plays || m.Id == Crew.ModId || m.Id == "live_dash" || Core.Installed(m.Id) != "").OrderBy(m => m.Id == "zz_q_vehicle" ? 0 : m.Id == Crew.ModId ? 1 : 2).ToList();
        if (shop) { bool off = Core.ShopOn == 0; T("Workshop mods", bold, 19, White, 1478, 188, 2); T(off ? "Off. Nothing was deleted" : Core.ShopOn == Core.ShopAll ? "All " + Core.ShopAll + " are on" : Core.ShopOn + " of " + Core.ShopAll + " are on", text, 16, off ? Orange : Grey, 1478, 212, 2); Toggle("shop", !off, 1498, 184, () => { if (!busy) Shop(off); }); } T("Made by us", head, 19, Yellow, 268, 244); T("Project Gravel, by razzerspark", text, 16, Grey, 268 + Wide("Made by us", head, 19) + 14, 244); const float top = 260, step = 108; float view = 432 * sheet.KY, room = 1286 * sheet.KX; int cols = Math.Max(2, (int)(room / 600)); float all = (l.Count + cols - 1) / cols * step - 8;
        var old = g.Clip; var inside = new RectangleF(262, top, 1296, 432); g.SetClip(inside); int before = spots.Count; var list = g.Transform; Action<int> place = i => { g.Transform = list; g.Part(267, 633, sheet.X(267, false) + i % cols * ((room + 20) / cols), (room + 20) / cols - 20, top); };
        for (int i = 0; i < l.Count; i++) { float y = top + 1 + i / cols * step - Off("mods"); if (y > top + view || y + step < top) continue; place(i); Card(l[i], 267, y); }
        if (l.Count % cols > 0) { place(l.Count); float y = top + 1 + l.Count / cols * step - Off("mods"); using (var q = Shape(267, y, 633, 100, 14)) using (var e = new Pen(Edge, 2) { DashStyle = DashStyle.Dash }) g.DrawPath(e, q); T("MORE MODS ON THE WAY", head, 19, Grey, 583, y + 39, 1); T("They show up here by themselves.", text, 16, Grey, 583, y + 65, 1); }
        g.Transform = list; Keep(before, inside); g.Clip = old; Bar("mods", 1562, top, 432, all, view);
        // somebody else's mod
        Box(267, 706, 1286, 98, 14, Panel_, Yellow, 1.6f); using (var b = new SolidBrush(Yellow)) g.FillPolygon(b, new[] { new PointF(267, 706), new PointF(497, 706), new PointF(480, 730), new PointF(267, 730) }); T("NOT MADE BY US", head, 13, Dark, 284, 718.5f, 0, 190);
        T("Dirt Town More Players", bold, 21, White, 288, 750); { float to = T("Lets the host allow up to 8 players.", text, 16, White, 288, 778); T("Created by PSYCHO. Separate mod, installed on its own.", text, 15, Grey, to + 12, 778); }
        if (eightKnown) {                                 // it is on this PC: open it from here
            State(eight ? "Open" : "Closed", 288 + Wide("Dirt Town More Players", bold, 21) + 18, 750, 92, eight ? Green : Red);
            Link("psycho page", "His page", 15.5f, 902, 755, () => Safe(() => Core.Open(Core.PsychoPage))); Hollow("psycho find", "CHANGE", 1010, 732, 138, 46, 16, FindPsycho); Solid("psycho open", eight ? "IT IS OPEN" : "OPEN 8 PLAYER MOD", 1160, 732, 372, 46, 16, () => Safe(() => { Core.OpenPsycho(); Say("Opening the 8 player mod"); }), !eight);
        } else { Hollow("psycho find", "I HAVE IT", 975, 732, 160, 46, 16, FindPsycho); Hollow("psycho page", "VIEW ON GITHUB", 1148, 732, 223, 46, 16, () => Safe(() => Core.Open(Core.PsychoPage))); Solid("psycho get", "DOWNLOAD", 1384, 732, 148, 46, 16, () => Safe(() => Core.Open(Core.PsychoDownload))); }
        // the bottom
        Rule(267, 820, 1553, 820, Edge); bool wait = status.StartsWith("Restart") || status.StartsWith("The mods did not") || status.Contains("update") || status.Contains("changed"); Dot(294, 854, Core.Game == "" ? Red : busy || wait ? Orange : Green); { int two = Troubled(); N(status, bold, 18, White, 310, 854, two > 0 ? 540 : 740); if (two > 0) Hollow("troubles", "SEE WHAT CLASHES", 868, 835, 206, 36, 14.5f, Troubles); }
        Box(287, 875, 887, 13, 0, Panel_, Edge, 1.3f); if (progress > 0) { float w = Math.Max(12, 881 * progress / 100f); using (var b = new SolidBrush(Yellow)) g.FillPolygon(b, new[] { new PointF(290, 878), new PointF(290 + w, 878), new PointF(290 + w - 5, 885), new PointF(290, 885) }); }
        LaunchButton("launch", 1203, 843, 350, 52, 20, true);
    }
    void FindPsycho() {                                   // where PSYCHO's app is on this PC
        using (var f = new OpenFileDialog { Title = "Show me DirtTownMorePlayers.exe", Filter = "Dirt Town More Players|DirtTownMorePlayers*.exe", CheckFileExists = true }) {
            try { if (Core.HasPsycho) f.InitialDirectory = Path.GetDirectoryName(Core.Set["psycho"]); } catch { }
            if (f.ShowDialog(this) != DialogResult.OK) return; string got = f.FileName; Safe(() => { if (!Core.IsPsycho(got)) throw new Oops("That is not the 8 player app. Unzip his download first, then pick DirtTownMorePlayers.exe."); Core.Set["psycho"] = got; Core.SaveSettings(); if (draft != null) draft["psycho"] = got; Look(true); });
        }
    }
    // ---- the player's Workshop mods, all at once
    void Shop(bool on) {
        if (running) { Ask("Close Dirt Town first", "The game reads which mods are off when it starts. Save your game and close Dirt Town, then try again. Nothing was changed.", "OK", null); return; }
        Action go = () => Run(on ? "Switching your Workshop mods on" : "Switching your Workshop mods off", say => { say("Backing up your saves", 30); Core.SwitchShop(on); }, () => { Scan(); Say(on ? "Your Workshop mods are on again" : "Your Workshop mods are off"); });
        if (on) { go(); return; }
        var q = Core.ForQ().FirstOrDefault(v => v.Id == qNow); Ask("Switch off your Workshop mods?", Lang.Of("Dirt Town then starts with its own vehicles only. Nothing is deleted, and your saves are backed up first. Vehicles from these mods are missing from your sites until you switch the mods on again.") + (q != null && q.Modded && Core.Installed("zz_q_vehicle") != "" ? " " + Lang.Fill("Q uses {0}. Choose another vehicle for Q.", q.Name) : " " + Lang.Of("Your Project Gravel mods keep working.")), "SWITCH OFF", go);
    }
    void Card(Mod m, float x, float y) {
        const float w = 633, h = 100; var v = Core.Installed(m.Id); bool have = v != "", old = Core.Outdated(m), fits = Core.Game == "" || Core.Fits(m), pick = m.Pick != "" && have; Box(x, y, w, h, 14, Panel_, m.Id == Crew.ModId ? Yellow : Edge, m.Id == Crew.ModId ? 2 : 1.5f);
        Box(x + 14, y + 14, 54, 54, 8, Dark, Edge); var i = Pic(pick ? "stock_" + qNow.ToLowerInvariant() : m.Icon) ?? Pic(m.Icon); if (i == null && m.IconPng != "") try { if (!pics.TryGetValue("mod " + m.Id, out i)) pics["mod " + m.Id] = i = Image.FromStream(new MemoryStream(Convert.FromBase64String(m.IconPng))); } catch { }
        i = i ?? Pic("nav_mods"); Pic(i, x + 41, y + 41, Math.Min(44f / i.Width, 36f / i.Height), have ? Yellow : Grey); string was = have ? "" : Core.Before(m); bool any = m.Id == "live_dash" || m.Id == Crew.ModId;      // who has something from it: only the host, or whoever wants it
        float to; if (m.Id == "site_paint") to = Sprayed(m.Name, bold, 20, x + 82, y + 22, 250); else to = T(m.Name, bold, 20, White, x + 82, y + 22, 0, 250); T("v" + (have ? v : was != "" ? was : m.Version), text, 15, Grey, to + 12, y + 22.5f);
        N(m.Line, text, 15.5f, White, x + 82, y + 46, 470); bool toggle = have && m.Switch != ""; T(any ? "Everyone" : "Host", bold, 14.5f, any ? Green : Grey, toggle ? x + 551 : x + w - 18, y + 22, 2, 100);
        if (toggle) { bool on = Core.On(Core.GetIni(m.Id, m.Switch) ?? "true"); Toggle("on " + m.Id, on, x + 563, y + 9, () => Safe(() => { Core.PutIni(m.Id, m.Switch, on ? "false" : "true"); Look(true); })); }
        string says = !fits ? have ? "Waiting for an update" : "Not ready for this game version" : old ? "Update available" : have && now_.Refused(m) ? "Not working with this game" : have && running && !now_.Starting && !now_.Loaded(m) ? "Restart the game" : have ? running ? "Running" : "Installed" : "Not installed";
        var c = !fits || have && !old && now_.Refused(m) ? Red : old || says == "Restart the game" ? Orange : have ? Green : Grey; float b = y + 60, r = x + w - 14, m_ = b + 17; const float bw = 122; Dot(x + 88, m_, c); float e = T(says, bold, 15, c, x + 101, m_, 0, 230);
        if (!have) { if (fits) Solid("get " + m.Id, was != "" ? "UPDATE" : "INSTALL", r - bw, b - 3, bw, 40, 15.5f, () => Do(new[] { m }), !busy); return; }
        Link("rm " + m.Id, "Remove", 15, e + 18, m_, () => { if (busy) return; Ask(Lang.Fill("Remove {0}?", m.Name), "Your settings and lists are kept, in case you install it again.", "REMOVE", () => Run(Lang.Fill("Removing {0}", m.Name), say => Core.Remove(m), null)); }); e += 18 + Wide("Remove", text, 15);
        if (old && fits) { Solid("up " + m.Id, "UPDATE", r - bw, b - 3, bw, 40, 15.5f, () => Do(new[] { m }), !busy); r -= bw + 8; }
        string go = m.Id == Crew.ModId ? "crew" : m.Button == "log" ? "live" : m.Button == "game" ? "here" : m.Button == "vehicles" || m.Button == "paint" || m.Button == "dash" ? m.Button : ""; if (go != "") Hollow("open " + m.Id, "OPEN", r - bw, b - 3, bw, 40, 15.5f, () => Go(go));
        if (pick) {
            var q = qList.FirstOrDefault(z => string.Equals(z.Id, qNow, StringComparison.OrdinalIgnoreCase) || string.Equals(z.Name, qNow, StringComparison.OrdinalIgnoreCase)); string id = "pick " + m.Id; float px = Math.Max(e + 20, r - 260), pw = r - px;
            Box(px, b + 2, pw, 29, 0, Hot(id) ? Faint : Dark, Hot(id) ? Yellow : Edge); N(q == null ? qNow == "" || qNow == "none" ? "Choose a vehicle" : qNow : q.Name, bold, 15.5f, White, px + 12, m_, pw - 44); using (var p = new Pen(White, 2)) g.DrawLines(p, new[] { new PointF(r - 23, m_ - 2), new PointF(r - 18, m_ + 3), new PointF(r - 13, m_ - 2) });
            Spot_(id, px, b, pw, 34, () => Go("pick"));
        }
    }

    // ---- Q Vehicle: every vehicle of this player's game and mods, to click
    List<Core.Vehicle> choice = new List<Core.Vehicle>(); string find = "", from = "ALL", typing = "";
    static bool Has(Core.Vehicle v, string s) { foreach (var w in s.Split(' ')) if (w != "" && (v.Name + " " + v.From + " " + v.Id).IndexOf(w, StringComparison.CurrentCultureIgnoreCase) < 0) return false; return true; }
    void SearchBox(float x, float y, float w) {
        y += 6; Spot_("search", x, y, w - 40, 34, () => box.Focus()); Box(x, y, w, 34, 0, Dark, find != "" ? Yellow : Edge, 2); Icon_("search", x + 22, y + 17, 17, Grey); boxAt = g.Stretch(new RectangleF(x + 40, y + 1, w - 85, 32));
        if (find != "") { var c = Hot("clear") ? White : Grey; Rule(x + w - 28, y + 11, x + w - 16, y + 23, c, 2.2f); Rule(x + w - 16, y + 11, x + w - 28, y + 23, c, 2.2f); Spot_("clear", x + w - 40, y, 40, 34, () => { box.Text = ""; box.Focus(); }); }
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
        bool show = !finding && (page == "versions" && patchOpen || page == "help" && helpTab > 0 || page == "pick" || page == "vehicles" || page == "limits" || page == "people" || page == "workshop" || page == "history" && events || page == "game" && fleetFind) && ask == null && boxAt.Width > 0;
        if (show) {
            float px = Math.Max(8, 17.5f * Letters * scale); if (Math.Abs(px - boxPx) > .3f) { boxPx = px; box.Font = new Font(sys.Family, px, FontStyle.Regular, GraphicsUnit.Pixel); }
            int w = (int)(boxAt.Width * scale), y = (int)(oy + (boxAt.Y + boxAt.Height / 2) * scale - box.Height / 2f); var at = new Rectangle((int)(ox + boxAt.X * scale), y, w, box.Height); if (box.Bounds != at) box.Bounds = at;
        }
        PlaceInk();
        if (show != box.Visible) { box.Visible = show; if (show && !focus.StartsWith("nav ")) box.Focus(); else if (!ink.Visible) { ActiveControl = null; Focus(); } }
    }
    protected override void OnKeyPress(KeyPressEventArgs e) {     // typed without clicking the box first
        if (ink.Visible || !box.Visible || box.Focused || char.IsControl(e.KeyChar)) return;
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
    void Scan() { typing = "Reading your mods..."; ThreadPool.QueueUserWorkItem(o => { try { Core.ScanMods(); Core.CountShop(); } catch { } try { BeginInvoke((Action)(() => { typing = ""; qMark = ""; if (page == "pick") choice = Core.ForQ(); Core.FreshTypes(); if (page == "vehicles" || page == "rules" || page == "limits") Safe(LoadList); Invalidate(); })); } catch { } }); }
    void PickPage() {
        Title("Q VEHICLE", 0); SearchBox(622, 175, 290); float tx = 922; foreach (var t in new[] { "ALL", "MODS", "GAME" }) { string t1 = t; float w = t == "ALL" ? 80 : 92; Tab("from " + t, t, tx, 175, w, 46, from == t, () => { from = t1; scroll["pick"] = 0; Invalidate(); }); tx += w + 8; }
        string his = qFor == "" ? "" : People.OwnQ(qFor), eff = qFor == "" ? qNow : People.Q(qFor); if (qFor == "") Hollow("q options", "OPTIONS", 1214, 175, 164, 46, 16, () => Go("options")); else Hollow("q usual", "AS USUAL", 1214, 175, 164, 46, 16, () => Safe(() => { People.SetQ(qFor, ""); Look(true); }), his != ""); Hollow("pick back", "BACK", 1390, 175, 163, 46, 16, Back);
        var l = choice.Where(v => (from == "ALL" || v.Modded == (from == "MODS")) && Has(v, find)).OrderByDescending(v => v.Modded).ToList(); var now = choice.FirstOrDefault(v => string.Equals(v.Id, eff, StringComparison.OrdinalIgnoreCase) || string.Equals(v.Name, eff, StringComparison.OrdinalIgnoreCase));
        float e = T(qFor == "" ? "Q brings:" : "Q for " + Cut(People.Name(qFor), bold, 19, 300) + ":", For(qFor == "" ? "" : People.Name(qFor), bold), 19, White, 267, 248) + 16; N(now == null ? qFor == "" ? "nothing chosen yet" : eff == "" ? "the usual one" : eff : now.Name + (qFor != "" && his == "" ? ", as their group" : "") + (qFor != "" && People.Blocked(qFor).Contains(now.Id) ? ". Their vehicle list blocks it!" : ""), bold, 19, Yellow, e, 248, 700); T(typing != "" ? typing : l.Count == 1 ? "1 vehicle" : l.Count + " vehicles", text, 17, Grey, 1519, 249, 2);
        const float top = 275, cw = 303; float view = 669 * sheet.KY, room = 1262 * sheet.KX; int cols = Math.Max(5, (int)(room / 250)); float cell = room / cols, k5 = .795f * cell / 253, ch = 226 * cell / 253; var inside = new RectangleF(262, top, 1262, 669); Bar("pick", 1538, 278, 649, (l.Count + cols - 1) / cols * ch + 6, view); var old = g.Clip; int before = spots.Count; g.SetClip(inside);
        if (l.Count == 0 && typing == "") T(find != "" ? "Nothing matches your search." : "No vehicle mods found. Get some from the Workshop, on the game's MODS page.", text, 18, Grey, 267, 300); var list = g.Part(267, room, sheet.X(267, false), room, top);
        for (int i = 0; i < l.Count; i++) {
            float x = 267 + i % cols * cell, y = top + 3 + i / cols * ch - Off("pick"); if (y + ch < top || y > top + view) continue; var v = l[i]; string id = "q " + v.Id; bool on = v == now; var plain = g.Transform; g.TranslateTransform(x, y); g.ScaleTransform(k5, k5); g.TranslateTransform(-x, -y);      // drawn as before, a fifth smaller
            Box(x, y, cw, 265, 16, Hot(id) ? Faint : Panel_, on || Hot(id) ? Yellow : Edge, on ? 4 : 1.5f); var pic = Photo(v.Picture);
            using (var q = Shape(x + 11, y + 11, cw - 22, 183, 10)) {
                using (var b = new SolidBrush(Dark)) g.FillPath(b, q);
                if (pic != null) { g.DrawImage(pic, new RectangleF(x + 11, y + 11, cw - 22, 183), new RectangleF(32, 0, 415, 270), GraphicsUnit.Pixel); float r1 = x + cw - 10, b1 = y + 195; using (var b = new SolidBrush(Hot(id) ? Faint : Panel_)) { g.FillPolygon(b, new[] { new PointF(r1 - 12, y + 10), new PointF(r1, y + 10), new PointF(r1, y + 22) }); g.FillPolygon(b, new[] { new PointF(x + 10, b1 - 12), new PointF(x + 22, b1), new PointF(x + 10, b1) }); } }
                else { var own = v.Modded ? null : Pic("stock_" + v.Id); Pic(own ?? Pic("truck"), x + cw / 2, y + 102, (own == null ? .9f : .82f) * 250 / Math.Max(250, (own ?? Pic("truck")).Width), own == null ? Grey : White); }
                using (var p = new Pen(Edge, 1.5f)) g.DrawPath(p, q);
            }
            if (on) { using (var b = new SolidBrush(Yellow)) g.FillPolygon(b, new[] { new PointF(x + 194, y), new PointF(x + cw - 16, y), new PointF(x + cw, y + 16), new PointF(x + cw, y + 37), new PointF(x + 183, y + 37) }); T("Q KEY", head, 15, Dark, x + 244, y + 20, 1); }
            N(v.Name, bold, 21, White, x + 18, y + 217, cw - 34); N(!v.Modded ? "Dirt Town" : v.From == "" ? "From a mod" : v.From, text, 18, Grey, x + 18, y + 244, cw - 34); g.Transform = plain;
            Spot_(id, x, y, cw * k5, 265 * k5, () => Safe(() => { if (qFor != "") People.SetQ(qFor, v.Id); else Core.PutIni("zz_q_vehicle", "q vehicle", v.Id); Look(true); }));
        }
        g.Transform = list; Keep(before, inside); g.Clip = old;
    }

    // ---- how Q works: written at once, the mod reads it while the game runs
    static readonly string[][] QHow = {                   // setting, title, what it does, normal, unit, the steps ("" = a switch)
        new[] { "automatic entry", "Get in automatically", "Q puts the player in the driver's seat. Off: the vehicle is only put beside them.", "true", "", "" },
        new[] { "one each", "One vehicle per player", "A new one sends their last one back. One with somebody in it is never taken.", "true", "", "" },
        new[] { "match player direction", "Face the way the player does", "Off: it may also stand crosswise, where there is only room for that.", "true", "", "" },
        new[] { "q cooldown seconds", "Wait between presses", "How long each player waits before Q brings another one.", "5", "seconds", "0 3 5 10 15 30 60 120" },
        new[] { "longer waits", "Longer waits for many presses", "From the fourth in a row, a guest waits longer each time, up to two minutes. Not you.", "true", "", "" },
        new[] { "q distance", "Nearest distance", "How close it may be put. A bigger vehicle is put as far away as its size needs.", "3", "metres", "1 2 3 4 5 8 12 20 30" },
        new[] { "q search radius", "How far to look", "How much further out to look for clear, flat, dry ground.", "12", "metres", "4 8 12 16 20 30 45 60" } };
    void OptionsPage() {
        const string id = "zz_q_vehicle"; Title("Q OPTIONS", 1370); Hollow("options back", "BACK", 1390, 175, 163, 46, 16, Back); string v = Core.Installed(id); bool old = v != "" && Core.Compare(v, "3.5") < 0;
        T(old ? "Some of these need Q Vehicle 3.5. Click CHECK FOR UPDATES first." : "For everybody in the game you host. A change counts within two seconds.", text, 18, old ? Orange : White, 267, 251);
        Box(267, 279, 1286, 540, 16, Panel_, Edge);
        for (int i = 0; i < QHow.Length; i++) {
            var o = QHow[i]; float y = 319 + i * 77; string s = Core.GetIni(id, o[0]) ?? o[3]; T(o[1], bold, 20, White, 290, y - 12); T(o[2], text, 17, Grey, 290, y + 17); if (i > 0) Rule(290, y - 38.5f, 1530, y - 38.5f, Edge);
            if (o[5] == "") { bool on = Core.On(s); Toggle("how " + i, on, 1478, y - 13, () => Put_(o[0], on ? "false" : "true")); continue; }
            int n; if (!int.TryParse(s, out n)) n = int.Parse(o[3]); var steps = o[5].Split(' ').Select(int.Parse).ToArray(); int less = steps.LastOrDefault(z => z < n), more = steps.FirstOrDefault(z => z > n); bool any = steps.Any(z => z < n);
            Step("less " + i, false, 1270, y, any, () => Put_(o[0], less.ToString())); Box(1318, y - 16, 164, 32, 0, Dark, Edge); T(n + " " + (n == 1 ? o[4].TrimEnd('s') : o[4]), bold, 17, White, 1400, y, 1); Step("more " + i, true, 1490, y, more != 0, () => Put_(o[0], more.ToString()));
        }
        Hollow("how reset", "RESET TO DEFAULTS", 1310, 845, 243, 46, 16, () => Safe(() => { foreach (var o in QHow) Core.PutIni(id, o[0], o[3]); Look(true); }));
        T("Always on: it only goes on clear, flat, dry ground. With no room, the player is told so and nothing is spawned.", text, 17, Grey, 267, 868);
    }
    void Put_(string name, string value) { Safe(() => { Core.PutIni("zz_q_vehicle", name, value); Look(true); }); }
    void Step(string id, bool plus, float x, float y, bool on, Action a) { var was = g.Fix(x + 20, y); Box(x + 4, y - 16, 32, 32, 7, Hot(id) && on ? Faint : Dark, !on ? Edge : Hot(id) ? Yellow : White); var c = on ? White : Edge; Rule(x + 13, y, x + 27, y, c, 2.4f); if (plus) Rule(x + 20, y - 7, x + 20, y + 7, c, 2.4f); if (on) Spot_(id, x, y - 20, 40, 40, a); else Explain(id,x,y-20,40,40); g.Transform = was; }
    void OpenLog() { Safe(() => { if (!File.Exists(Core.LogFile)) throw new Oops("There is no log yet. It begins the first time somebody is blocked."); Core.Open(Core.LogFile); }); }

    // ---- Vehicles (the whitelist)
    void VehiclesPage() {
        bool mine = listFor != ""; Title("ALLOWED VEHICLES", 0); if (mine) Hollow("list drop", People.Find(listFor) != null ? "AS THEIR GROUP" : "CLEAR THIS LIST", 1240, 281 - 53, 313, 44, 15, () => Safe(() => { People.DropList(listFor); LoadList(); Look(true); }), People.OwnList(listFor)); SearchBox(640, 175, 332); Hollow("white all", "ALLOW ALL", 986, 175, 175, 46, 16, () => White_(true)); Hollow("white none", "BLOCK ALL", 1174, 175, 175, 46, 16, () => White_(false)); Hollow("white back", "BACK", 1362, 175, 191, 46, 16, Back);
        if (mine) { string n0 = People.Name(listFor); N("For " + n0 + ": " + white.Count(v => v.Allowed) + " allowed, " + white.Count(v => !v.Allowed) + " blocked. " + (People.OwnList(listFor) ? "" : People.Find(listFor) != null ? "The same as their group." : ""), bold, 18, Yellow, 267, 252, 940); } else T(find != "" ? "ALLOW ALL and BLOCK ALL change only what your search shows." : "Click a vehicle to allow or block it. It counts within two seconds, even while you host.", text, 18, White, 267, 252);
        if (!mine) T(white.Count(v => v.Allowed) + " allowed, " + white.Count(v => !v.Allowed) + " blocked", bold, 18, Yellow, 1553, 252, 2);
        const float top = 281, step = 62; float view = 663 * sheet.KY, room = 1262 * sheet.KX; int cols = Math.Max(3, (int)(room / 380)); var old = g.Clip; var inside = new RectangleF(262, top, 1262, 663);
        var l = white.Where(v => Has(v, find)).ToList(); Bar("vehicles", 1538, 285, 642, (l.Count + cols - 1) / cols * step + 6, view); int before = spots.Count; g.SetClip(inside);
        if (l.Count == 0) T("Nothing matches your search.", text, 18, Grey, 267, 306); var list = g.Transform;
        for (int i = 0; i < l.Count; i++) {
            const float x = 267; float y = top + 4 + i / cols * step - Off("vehicles"); if (y + step < top || y > top + view) continue; g.Transform = list; g.Part(x, 408, sheet.X(267, false) + i % cols * (room / cols), room / cols - 12, top); var v = l[i]; string id = "v " + v.Id; const float w = 408, h = 52;
            Box(x, y, w, h, 12, Hot(id) ? Faint : Panel_, Hot(id) ? Yellow : Edge); Box(x + 14, y + 11, 30, 30, 5, v.Allowed ? Yellow : Red, null);
            using (var p = new Pen(Dark, 2.6f)) if (v.Allowed) g.DrawLines(p, new[] { new PointF(x + 22, y + 26), new PointF(x + 27, y + 32), new PointF(x + 37, y + 21) }); else { g.DrawLine(p, x + 23, y + 20, x + 35, y + 32); g.DrawLine(p, x + 35, y + 20, x + 23, y + 32); }
            N(v.Name, bold, 17, v.Allowed ? White : Grey, x + 58, y + 26, v.Allowed ? 316 : 230); if (!v.Allowed) T(mine && never.Contains(v.Id) ? "For all" : "Blocked", bold, 15.5f, Red, x + w - 20, y + 26, 2); if (mine && never.Contains(v.Id)) continue;
            Spot_(id, x, y, w, h, () => Safe(() => { v.Allowed = !v.Allowed; KeepList(); Look(true); }));
        }
        g.Transform = list; Keep(before, inside); g.Clip = old;
    }
    void White_(bool on) { Safe(() => { foreach (var v in white.Where(z => Has(z, find) && (listFor == "" || !never.Contains(z.Id)))) v.Allowed = on; KeepList(); Look(true); }); }
    void KeepList() { if (listFor == "") Core.SaveWhitelist(white); else People.SetBlocked(listFor, white.Where(v => !v.Allowed && !never.Contains(v.Id)).Select(v => v.Id)); }
    void LoadList() {
        if (page != "vehicles" && page != "rules" && page != "limits") return;
        try {
            white = Core.Whitelist();
            if (page == "limits") limits = Core.Limits();
        } catch {
            spots.Clear(); OpenPage("mods"); throw;
        }
        if (listFor == "") return;
        var no = People.Blocked(listFor); never.Clear(); bool rule = Core.Installed("vehicle_whitelist") != "" && Core.On(Core.GetIni("vehicle_whitelist", "whitelist on") ?? "true"); foreach (var v in white) { if (rule && !v.Allowed) never.Add(v.Id); v.Allowed = !never.Contains(v.Id) && !no.Contains(v.Id); } }
    void QFor(string who) { fromPage = page; Go("pick"); qFor = who; Look(true); }
    void ListFor(string who) { fromPage = page; Go("vehicles"); if (page != "vehicles") return; listFor = who; Safe(LoadList); Look(true); }
    string QName(string id) { var v = qList.FirstOrDefault(z => string.Equals(z.Id, id, StringComparison.OrdinalIgnoreCase)); return v != null ? v.Name : id; }
    // the two buttons for a group or a player
    void Own(string who, float x, float y, float w, bool side) {
        string q = People.Q(who); int no = People.Blocked(who).Count; float w1 = side ? (w - 12) / 2 : w; bool ok = !Older("1.4"); Hollow("q for " + who, Cut("Q: " + (q == "" ? "AS USUAL" : QName(q).ToUpperInvariant()), head, 15, w1 - 24), x, y, w1, 46, 15, () => QFor(who), ok && Core.Installed("zz_q_vehicle") != ""); Hollow("list for " + who, no == 0 ? "ALL VEHICLES ALLOWED" : no + (no == 1 ? " VEHICLE BLOCKED" : " VEHICLES BLOCKED"), side ? x + w1 + 12 : x, side ? y : y + 54, w1, 46, 15, () => ListFor(who), ok);
    }

    // ---- Players and Vehicles in the game you host
    static string For_(int s) { return s < 60 ? s + " s" : s < 3600 ? s / 60 + " min" : s / 3600 + " h " + s / 60 % 60 + " min"; }
    void GamePage() {
        fleetFind = false;
        var m = Core.Find("host_tools"); bool have = Core.Installed("host_tools") != "", works = have && m != null && now_.Loaded(m) && !now_.Refused(m); var l = game;
        Title(fleet ? "VEHICLES" : "PLAYERS HERE");
        string say = !have ? "Install Host Tools to see who and what is in the game you host." : !running ? "Start Dirt Town and host a game." : !works ? now_.Starting ? "Dirt Town is starting." : now_.Refused(m) ? "Host Tools does not work with this version of Dirt Town yet." : "Restart Dirt Town, so that it loads Host Tools." : l == null ? "Waiting for a site. Load a map or host a game." : l.State == "guest" ? "You are in somebody else's game. This only works in a game you host." : l.Paused ? "The game is paused. This is how it was a moment ago." : l.State == "alone" ? "You are playing on your own." : "Live. You have hosted for " + For_(l.Seconds) + ".";
        bool live = works && l != null && l.State != "guest"; Dot(275, 253, live ? Green : running && have ? Orange : Grey); T(say, text, 18, White, 291, 253);
        if (!have) { if (m != null) Solid("get host_tools", "INSTALL HOST TOOLS", 267, 285, 260, 46, 16, () => Do(new[] { m }), !busy); return; }
        Hollow("rules", "SITE RULES", 1300, 297, 253, 46, 16, () => Go("rules")); if (!SimpleMenu || Fleet.Pending.Count > 0) { Hollow("cleanup", Fleet.Pending.Count > 0 ? "CLEANUP " + Math.Max(0, (int)(Fleet.Due - DateTime.UtcNow).TotalSeconds) + " S" : "CLEANUP", 1133, 297, 155, 46, 16, () => Go("cleanup")); Hollow("zones", "ZONES", 1008, 297, 113, 46, 16, () => Go("zones")); }
        if (!live) return;
        if (l.State == "hosting") Hollow("say", "MESSAGES", SimpleMenu && Fleet.Pending.Count == 0 ? 1129 : 837, 297, 159, 46, 16, () => Go("say")); int np = l.Players.Count, nv = l.Machines.Count; Tab("tab players", np == 1 ? "1 PLAYER" : np + " PLAYERS", 267, 297, 190, 46, !fleet, () => { fleet = false; chosen.Clear(); find = ""; box.Text = ""; scroll["game"] = 0; Look(true); }); Tab("tab fleet", nv == 1 ? "1 VEHICLE" : nv + " VEHICLES", 465, 297, 190, 46, fleet, () => { fleet = true; scroll["game"] = 0; Look(true); });
        Func<int, string> name = p => { if (p < 0) return "Nobody"; var q = l.Players.FirstOrDefault(z => z.Place == p); return q != null ? q.Name : p == 0 ? "You" : "Player " + p; };
        Box(267, 355, 1286, 565, 16, Panel_, Edge); var keep = Core.Kept(l); var kinds_ = Core.KeptKinds(); bool allMine = Core.On(Core.GetIni("host_tools", "protect my vehicles") ?? "false"); Func<Core.Machine, bool> safe_ = z => keep.Contains(z.Serial) || allMine && z.Owner == 0 || Fleet.ByKind(z, kinds_);
        chosen.IntersectWith(l.Machines.Select(z => z.Serial)); if (!fleet) chosen.Clear(); var cars = l.Machines; fleetFind = fleet && nv > 0; if (fleetFind) cars = Parts(l, safe_, name);
        float head_ = fleetFind ? 437 : 385, top = fleetFind ? 462 : 410, high = (fleetFind ? 446 : 498) - (chosen.Count > 0 ? 62 : 0), view = high * sheet.KY; const float row = 44; int n = fleet ? cars.Count : np;
        string[] heads = fleet ? new[] { "", "No.", "Vehicle", "Owner", "Driver", "Status", "Out for", "Send it back", "" } : new[] { "Player", "In your game", "Driving", "Vehicles owned", "Steam account", "" }; float[] at = fleet ? new[] { 288f, 332, 404, 602, 744, 885, 990, 1085, 1395 } : new[] { 288f, 590, 740, 1020, 1175, 1385 };
        for (int i = 0; i < heads.Length; i++) T(heads[i], bold, 16, Grey, at[i], head_); Rule(288, head_ + 23, 1531, head_ + 23, Edge);
        if (fleetFind && n > 0) { bool all = cars.All(z => chosen.Contains(z.Serial)); Tick("pick all", all, at[0], head_, () => { if (all) chosen.ExceptWith(cars.Select(z => z.Serial)); else chosen.UnionWith(cars.Select(z => z.Serial)); Look(true); }); }
        if (n == 0) T(fleetFind ? "No vehicle fits." : fleet ? "No vehicles yet." : "Nobody yet. You are playing on your own.", text, 17, Grey, 288, top + 26);
        var old = g.Clip; var inside = new RectangleF(270, top, 1262, high); int before = spots.Count; g.SetClip(inside); var list = g.Rows(top);
        for (int i = 0; i < n; i++) {
            float y = top + row / 2 + i * row - Off("game"); if (y < top - row || y > top + view + row) continue; Rule(288, y + row / 2, 1531, y + row / 2, Edge);
            if (fleet) {
                var v = cars[i]; bool sel = chosen.Contains(v.Serial); if (sel) using (var b = new SolidBrush(Color.FromArgb(28, Yellow))) g.FillRectangle(b, 270, y - row / 2, 1262, row); Tick("pick " + v.Serial, sel, at[0], y, () => { if (!chosen.Remove(v.Serial)) chosen.Add(v.Serial); Look(true); }); string no = Fleet.No(v.Serial), nid = "no " + v.Serial; T(no == "" ? "-" : no, bold, 16, Hot(nid) ? White : Yellow, at[1], y); if (no != "") Spot_(nid, at[1] - 8, y - 18, 72, 36, () => AskLine("Change its number", v.Name + ". Up to 7 letters and digits. No two vehicles can have the same one. It counts until this vehicle is gone.", no, "SAVE", s => Fleet.Rename(v.Serial, s.Trim())));
                { string note = Fleet.NoteOf(v.Serial), vid = "note " + v.Serial; bool over = Hot(vid), two = note != "" || over; N(v.Name, bold, 17.5f, over ? Yellow : White, at[2], two ? y - 10 : y, 188); if (two) N(note != "" ? note : "Write a note", text, 15, Grey, at[2], y + 13, 188); Spot_(vid, at[2] - 6, y - 24, 198, 48, () => AskLine("A note about this vehicle", (no == "" ? "" : no + ", ") + v.Name + ". For example \"leave this at the crusher\". Up to 120 letters, empty removes it. It is also in the handover you make, and it goes when the vehicle does.", note, "SAVE", s => Fleet.SetNote(v.Serial, s), false, 120)); } { string oid = "owner " + v.Serial, on = name(v.Owner); N(on, text, 17, Hot(oid) ? Yellow : v.Owner < 0 ? Grey : White, at[3], y, 134); Spot_(oid, at[3] - 4, y - 18, 138, 36, () => { box.Text = find == on ? "" : on; Look(true); }); } N(v.Driver < 0 ? "-" : name(v.Driver), text, 17, v.Driver < 0 ? Grey : White, at[4], y, 134);
                bool lies = Lies(v); T(lies ? v.Up < -50 ? "On its roof" : "On its side" : v.State == "used" ? "In use" : v.State == "moving" ? "Moving" : "Idle " + (v.Idle >= 3600 ? v.Idle / 3600 + " h" : For_(v.Idle)), bold, 16, lies ? Red : v.State == "used" ? Green : v.State == "moving" ? Orange : White, at[5], y, 0, 100); { string hid = "past " + v.Serial; bool over = Hot(hid); T(over ? "History" : For_(v.Out), text, 17, over ? Yellow : White, at[6], y, 0, 90); if (no != "" && Journal.Now != null) Spot_(hid, at[6] - 6, y - 18, 96, 36, () => { string name_ = v.Name, ses = Journal.Now.Id; Go("events"); OfCar(ses, no, name_); }); }
                bool kind = Fleet.ByKind(v, kinds_), mine = kind || v.Owner == 0 && allMine, kept = mine || keep.Contains(v.Serial); string id = "keep " + v.Serial;
                if (v.Stays != "" || kept) N(kept ? Lang.Of("No, you protected it") : v.Stays=="someone is in it" ? Lang.Of("No, someone is in it") : Lang.Fill("No, {0}",v.Stays), text, 16.5f, Grey, at[7], y, 300); else if (Older("1.3")) T("Yes, in the game", text, 16.5f, White, at[7], y); else { string bid = "back " + v.Serial; Box(at[7], y - 14, 130, 28, 7, Hot(bid) ? Faint : Dark, Hot(bid) ? Yellow : Edge); T("SEND BACK", head, 14, White, at[7] + 65, y, 1); Spot_(bid, at[7], y - 18, 130, 36, () => Ask("Send it back?", Lang.Fill("{0} goes back to the yard. Its load may be lost.", (no == "" ? "" : no + ", ") + v.Name), "SEND BACK", () => Safe(() => { Fleet.SendBack(l, new[] { v.Serial }); Say(Lang.Fill("Sending back {0}", v.Name)); }))); }
                if (v.State != "used" && (v.Stays == "" || kept) && !Older("1.5")) { string hid = "help " + v.Serial; Box(1250, y - 14, 130, 28, 7, Hot(hid) ? Faint : Dark, Hot(hid) ? Yellow : lies ? Red : Edge); T("HELP IT", head, 14, White, 1315, y, 1); Spot_(hid, 1250, y - 18, 130, 36, () => Help(v, no)); }
                Box(at[8], y - 14, 126, 28, 7, kept ? Yellow : Hot(id) ? Faint : Dark, kept ? (Color?)null : Hot(id) ? Yellow : Edge); T(kind ? "ALL OF THESE" : kept ? "PROTECTED" : "PROTECT", head, 14, kept ? Dark : White, at[8] + 63, y, 1); if (kind) Spot_(id, at[8], y - 18, 126, 36, () => { Go("limits"); rulesTab = "keep"; box.Text = v.Name; });
                if (!mine) Spot_(id, at[8], y - 18, 126, 36, () => Safe(() => { Core.Keep(l, v.Serial, !kept); Journal.Add("protection", name(v.Owner), v.Name, no, "ok", kept ? "off" : "on", "Host"); Look(true); }));
            } else {
                var p = l.Players[i]; var d = l.Machines.FirstOrDefault(z => z.Driver == p.Place); { string note = p.Steam == "" ? "" : People.Note(p.Steam); N(p.Name, bold, 18, White, at[0], note != "" ? y - 10 : y, 280); if (note != "") N(note, text, 15, Grey, at[0], y + 13, 285); } T(p.Place == 0 ? "Host" : For_(p.Here), text, 17, p.Place == 0 ? Yellow : White, at[1], y); { bool still = p.Steam != "" && StillNote(p.Steam, at[2], y + 13, 265, 15); N(d == null ? "On foot" : d.Name, text, 17, d == null ? Grey : White, at[2], still ? y - 10 : y, 265); } T(l.Machines.Count(z => z.Owner == p.Place).ToString(), text, 17, White, at[3], y);
                if (p.Place == 0) T("You", text, 17, Grey, at[4], y); else if (p.Steam == "") T("Not known", text, 17, Grey, at[4], y); else { string s = p.Steam; Link("steam " + s, "Open Steam profile", 16.5f, at[4], y, () => Safe(() => Core.Open("https://steamcommunity.com/profiles/" + s))); Mine("person " + s, s, at[5], y); }
            }
        }
        g.Transform = list; Keep(before, inside); g.Clip = old; Bar("game", 1534, top, high, n * row, view); if (chosen.Count > 0) Chosen(l, safe_, name);
    }

    // ---- several vehicles at once
    readonly HashSet<string> chosen = new HashSet<string>(); string part = "ALL"; bool fleetFind;
    void Tick(string id, bool on, float x, float y, Action a) { var was = g.Fix(x + 12, y); Box(x, y - 12, 24, 24, 4, on ? Yellow : Hot(id) ? Faint : Dark, on || Hot(id) ? Yellow : Grey, 1.6f); if (on) using (var p = new Pen(Dark, 2.6f)) g.DrawLines(p, new[] { new PointF(x + 6, y), new PointF(x + 10.5f, y + 5), new PointF(x + 18, y - 5) }); Spot_(id, x - 8, y - 20, 42, 40, a); g.Transform = was; }
    List<Core.Machine> Parts(Core.LiveGame l, Func<Core.Machine, bool> kept, Func<int, string> name) {      // the row above the list: which ones, and a search
        var here = new HashSet<int>(l.Players.Select(p => p.Place)); var sets = new Dictionary<string, List<Core.Machine>> { { "ALL", l.Machines }, { "UNUSED", l.Machines.Where(m => m.State != "used" && m.State != "moving" && m.Idle >= 600).ToList() }, { "ROLLED", l.Machines.Where(Lies).ToList() }, { "OWNER LEFT", l.Machines.Where(m => !here.Contains(m.Owner)).ToList() }, { "PROTECTED", l.Machines.Where(kept).ToList() } };
        float x = 288; foreach (var s in sets) { string k = s.Key, t = k + " " + s.Value.Count; float w = Wide(t, head, 15) + 40; Tab("part " + k, t, x, 368, w, 42, part == k, () => { part = k; scroll["game"] = 0; Look(true); }); x += w + 8; }
        SearchBox(1211, 366, 320); return sets[part].Where(m => { string all = m.Name + " " + m.Id + " " + Fleet.No(m.Serial) + " " + name(m.Owner) + " " + Fleet.Kind(m) + " " + Fleet.NoteOf(m.Serial); return find.Split(' ').All(w => all.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0); }).ToList();
    }
    void Chosen(Core.LiveGame l, Func<Core.Machine, bool> kept, Func<int, string> name) {
        var all = l.Machines.Where(m => chosen.Contains(m.Serial)).ToList(); int go = all.Count(m => m.Stays == "" && !kept(m)); bool own = Core.On(Core.GetIni("host_tools", "protect my vehicles") ?? "false"), every = all.All(kept); float y = 858; Box(267, y, 1286, 62, 0, Dark, Yellow, 2);
        T(all.Count == 1 ? "1 vehicle picked" : all.Count + " vehicles picked", bold, 19, White, 288, y + 31); if (go < all.Count) T(go == 0 ? "None of them can go back now" : all.Count - go == 1 ? "1 of them cannot go back now" : all.Count - go + " of them cannot go back now", text, 16.5f, Orange, 510, y + 31);
        Hollow("picked none", "CLEAR", 1024, y + 9, 110, 44, 15, () => { chosen.Clear(); Look(true); }); Hollow("picked keep", every ? "UNPROTECT" : "PROTECT", 1146, y + 9, 160, 44, 15, () => Safe(() => {
            var protectedKinds = Core.KeptKinds(); var some_ = all.Where(m => kept(m) == every && !(own && m.Owner == 0) && !Fleet.ByKind(m, protectedKinds)).ToList(); if (some_.Count == 0) throw new Oops("These are protected by what you set under VEHICLE LIMITS, PROTECTED: all of your own, or all of their type. Change it there."); Core.Keep(l, some_.Select(m => m.Serial), !every); foreach (var m in some_) Journal.Add("protection", name(m.Owner), m.Name, Fleet.No(m.Serial), "ok", every ? "off" : "on", "Host"); Say((every ? "Not protected any more: " : "Protected: ") + (some_.Count == 1 ? some_[0].Name : some_.Count + " vehicles")); }));
        Solid("picked back", go == 0 ? "SEND BACK" : "SEND BACK " + go, 1318, y + 9, 213, 44, 17, () => {
            var names = all.Where(m => m.Stays == "" && !kept(m)).Select(m => (Fleet.No(m.Serial) + " " + m.Name).Trim()).ToList(); string which = string.Join(", ", names.Take(6).ToArray()) + (names.Count > 6 ? " and " + (names.Count - 6) + " more" : "");
            Ask(go == 1 ? "Send 1 vehicle back?" : "Send " + go + " vehicles back?", which + (go == 1 ? " goes" : " go") + " back to the yard. Anything they carry may be lost." + (go < all.Count ? " The others stay, as they are in use or protected, or the game will not let them go." : ""), "SEND BACK", () => Safe(() => SendPicked(l, all.Where(m => m.Stays == "" && !kept(m)).Select(m => m.Serial).ToList())));
        }, go > 0 && !Older("1.3"));
    }
    void SendPicked(Core.LiveGame original, List<string> meant) {                 // looked at once more: somebody may have got in while the question was open
        var l = Fleet.Current(original); var keep = Core.Kept(l); bool own = Core.On(Core.GetIni("host_tools", "protect my vehicles") ?? "false"); var by = Core.KeptKinds(); var go = l.Machines.Where(m => meant.Contains(m.Serial) && m.Stays == "" && !Fleet.ByKind(m, by) && !keep.Contains(m.Serial) && !(own && m.Owner == 0)).ToList();
        if (go.Count == 0) throw new Oops("Something changed in the meantime, so nothing was sent back."); Fleet.SendBack(original, go.Select(m => m.Serial)); foreach (var m in go) chosen.Remove(m.Serial); Say(go.Count == 1 ? Lang.Fill("Sending back {0}", go[0].Name) : "Sending back " + go.Count + " vehicles");
    }

    static bool Lies(Core.Machine v) { return v.State != "used" && v.Up < 50; }
    // ---- Players: everybody who was here, by Steam account, and what they may do
    string who = "", some = "ALL";
    void Mine(string id, string key, float x, float y) {   // the button to a player's own page; red while they are stopped
        bool no = People.Ban(key) != null; Box(x, y - 14, 136, 28, 7, no ? Red : Hot(id) ? Faint : Dark, no ? (Color?)null : Hot(id) ? Yellow : Edge); T(no ? "STOPPED" : "MANAGE", head, 14, no ? Dark : White, x + 68, y, 1);
        Spot_(id, x, y - 18, 136, 36, () => { Go("person"); who = key; });
    }
    bool OldTools() { return Older("1.4") || Core.Installed("zz_q_vehicle") != "" && Core.Compare(Core.Installed("zz_q_vehicle"), "3.5") < 0; }
    string Ago(DateTime? d) { if (d == null) return "-"; var s = DateTime.UtcNow - d.Value.ToUniversalTime(); return s.TotalMinutes < 2 ? "Just now" : s.TotalHours < 1 ? (int)s.TotalMinutes + " min ago" : s.TotalHours < 24 ? (int)s.TotalHours + " h ago" : d.Value.ToLocalTime().ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture); }
    void Spawning(string key, string group, float x, float y, float most) {
        var b = People.Ban(key); if (b != null) N("Stopped " + People.Left(b), bold, 16.5f, Red, x, y, most); else if (!People.May(group, "spawn")) T("Not allowed", bold, 16.5f, Orange, x, y); else T("Allowed", text, 17, White, x, y);
    }
    void PeoplePage() {
        Title("EVERYBODY SO FAR", 1140); { var away = People.Book.Players.Where(p => !Hours.IsHidden(p.Key) && (game == null || game.State != "hosting" || game.Players.All(q => q.Steam != p.Key))).Select(p => p.Key).ToList(); Hollow("clear people", "CLEAR THE LIST", 1160, 175, 198, 46, 16, () => Ask("Clear the list?", "Everybody who is not here now goes off this page. Nobody is forgotten: groups, bans, notes and hours stay, and whoever joins again is back on the list. The search still finds them.", "CLEAR", () => Safe(() => { Hours.Hide(away); scroll["people"] = 0; Look(true); })), away.Count > 0); } Hollow("groups", "GROUPS", 1370, 175, 183, 46, 16, () => Go("groups"));
        if (Wages.Set.On && PayLine()) { } else T(OldTools() ? "These rules need Host Tools 1.4 and Q Vehicle 3.5. Click CHECK FOR UPDATES first." : "Everybody who joined a game you hosted. Rules follow the Steam account, so a new name changes nothing.", text, 18, OldTools() ? Orange : White, 267, 251);
        var here = new HashSet<string>(game == null || game.State != "hosting" ? new string[0] : game.Players.Where(p => p.Steam != "").Select(p => p.Steam)); var all = People.Book.Players;
        var sets = new Dictionary<string, List<ProjectGravel.PlayerRecord>> { { "ALL", find != "" ? all : all.Where(p => !Hours.IsHidden(p.Key)).ToList() }, { "HERE NOW", all.Where(p => here.Contains(p.Key)).ToList() }, { "TRUSTED", all.Where(p => p.GroupId == People.Groups[0]).ToList() }, { "STOPPED", all.Where(p => People.Ban(p.Key) != null).ToList() } };
        float tx = 267; foreach (var s in sets) { string k = s.Key; Tab("some " + k, k + " " + s.Value.Count, tx, 279, 160, 46, some == k, () => { some = k; scroll["people"] = 0; Invalidate(); }); tx += 168; } SearchBox(1246, 279, 307); { int off = all.Count(p => Hours.IsHidden(p.Key)); if (off > 0) Link("show people", Lang.Fill("Show {0} more", off), 16.5f, tx + 14, 302, () => { Hours.ShowAll(); Look(true); }); }
        var l = sets[some].Where(p => find.Split(' ').All(w => (p.Name + " " + p.Key + " " + People.Title(p.GroupId) + " " + p.Note).IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0)).OrderByDescending(p => here.Contains(p.Key)).ThenByDescending(p => here.Contains(p.Key) ? DateTime.MaxValue : p.Seen ?? DateTime.MinValue).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(p => p.Key, StringComparer.Ordinal).ToList();      // those who are here keep their places, or one would click on somebody else
        if (Wages.Set.On) { string rests = LunchFor(); if (rests != "") LunchBar(rests); PayRows(l, here, rests != "" ? 72 : 0); return; }
        Box(267, 337, 1286, 583, 16, Panel_, Edge); const float top = 392, row = 44; float view = 516 * sheet.KY; float[] at = { 311, 660, 860, 1200, 1385 }; string[] heads = { "Player", "Group", "Spawning", "Last here" }; for (int i = 0; i < heads.Length; i++) T(heads[i], bold, 16, Grey, at[i], 367); Rule(288, 390, 1531, 390, Edge);
        if (l.Count == 0) T(some == "ALL" && find == "" && all.Count > 0 ? "The list is clear. Whoever joins shows up here again." : all.Count == 0 ? "Nobody yet. Players show up here once they join a game you host, while this app is open." : find != "" ? "Nobody matches your search." : some == "HERE NOW" ? "Nobody is in your game right now." : some == "TRUSTED" ? "You have not trusted anybody yet. Click MANAGE on a player." : "Nobody is stopped.", text, 17, Grey, 288, 420);
        var old = g.Clip; var inside = new RectangleF(270, top, 1262, 516); int before = spots.Count; g.SetClip(inside); var list = g.Rows(top);
        for (int i = 0; i < l.Count; i++) {
            float y = top + row / 2 + i * row - Off("people"); if (y < top - row || y > top + view + row) continue; var p = l[i]; Rule(288, y + row / 2, 1531, y + row / 2, Edge); if (here.Contains(p.Key)) Dot(294, y, Green);
            bool noted = !string.IsNullOrEmpty(p.Note); N(p.Name, bold, 18, White, at[0], noted ? y - 10 : y, 330); if (noted) N(p.Note, text, 15, Grey, at[0], y + 13, 330); Swatch(p.GroupId, at[1], y); N(People.Title(p.GroupId), text, 17, White, at[1] + 20, y, 170); Spawning(p.Key, p.GroupId, at[2], y, 325); T(here.Contains(p.Key) ? "In your game" : Ago(p.Seen), text, 17, here.Contains(p.Key) ? Green : White, at[3], y); Mine("person " + p.Key, p.Key, at[4], y);
        }
        g.Transform = list; Keep(before, inside); g.Clip = old; Bar("people", 1534, top, 516, l.Count * row, view);
    }
    void PersonPage() {
        var p = People.Find(who); if (p == null) { page = "people"; PeoplePage(); return; } var b = People.Ban(who); var live = game != null && game.State == "hosting" ? game.Players.FirstOrDefault(z => z.Steam == who) : null; string key = who;
        Title("PLAYER", 1370); Hollow("person back", "BACK", 1390, 175, 163, 46, 16, Back);
        Dot(275, 260, live != null ? Green : Grey); N(p.Name, bold, 27, White, 295, 260, 700); T(live != null ? "In your game for " + For_(live.Here) : "Last here: " + Ago(p.Seen), text, 17.5f, live != null ? Green : Grey, 1553, 260, 2);
        T("Steam account " + p.Key, text, 16.5f, Grey, 295, 294); Link("person steam", "Open Steam profile", 16.5f, 620, 294, () => Safe(() => Core.Open("https://steamcommunity.com/profiles/" + key))); if (live != null && !Older("1.5")) { int place = live.Place; Link("person say", "Send a message", 16.5f, 800, 294, () => Write(place, p.Name)); }
        if (live != null && Fleet.CanKick(game)) { var l0 = game; int seat = live.Place; Link("person kick", "Kick from the game", 16.5f, 960, 294, () => AskKick(l0, seat)); }
        // the group
        Box(267, 325, 633, 480, 16, Panel_, Edge); T("GROUP", head, 24, White, 288, 356); Link("person groups", "Edit groups", 16, 790, 356, () => Go("groups"));
        { var ids = People.Every; const float gt = 382, gv = 340, gs = 72; var clip = g.Clip; var inside = new RectangleF(284, gt, 582, gv); int before = spots.Count; g.SetClip(inside);
          for (int i = 0; i < ids.Count; i++) {
            string gid = ids[i], id = "group " + gid; bool on = p.GroupId == gid; float y = gt + 4 + i * gs - Off("persongroups"); if (y + gs < gt || y > gt + gv) continue; Box(288, y, 570, 64, 12, Hot(id) ? Faint : Dark, on ? Yellow : Edge, on ? 2.4f : 1.5f);
            using (var q = new Pen(on ? Yellow : Grey, 2)) g.DrawEllipse(q, 305, y + 22, 20, 20); if (on) using (var q = new SolidBrush(Yellow)) g.FillEllipse(q, 310, y + 27, 10, 10); Swatch(gid, 341, y + 21); N(People.Title(gid), bold, 18.5f, White, 361, y + 21, 480); N(People.Says(gid), text, 15.5f, Grey, 341, y + 45, 500); if (!on) Spot_(id, 288, y, 570, 64, () => Safe(() => { People.Put(key, gid); Look(true); }));
          }
          Keep(before, inside); g.Clip = clip; Bar("persongroups", 870, gt + 4, gv - 8, ids.Count * gs, gv); }
        Own(who, 288, 737, 591, true);
        // the ban
        Box(920, 325, 633, 480, 16, Panel_, b != null ? Red : Edge, b != null ? 2.4f : 1.5f); T("STOP THEM SPAWNING", head, 24, White, 942, 356);
        if (b != null) { Box(942, 388, 589, 70, 12, Red, null); T("Stopped " + People.Left(b), bold, 19, Dark, 962, 423); }
        else Words("They stay in your game and can drive what is already out, but cannot spawn anything, by Q or from the menu.", text, 17.5f, White, 942, 388, 580);
        T(b != null ? "Change it to:" : "For how long?", bold, 17.5f, White, 942, 493); string run = live != null || running && game != null && game.State == "hosting" ? game.Run : "";
        var times = new[] { new { T = "10 MIN", M = 10 }, new { T = "1 HOUR", M = 60 }, new { T = "1 DAY", M = 1440 }, new { T = "1 WEEK", M = 10080 } };
        for (int i = 0; i < 4; i++) { int m = times[i].M; Hollow("stop " + m, times[i].T, 942 + i * 120f, 517, 109, 50, 15, () => Safe(() => { People.Stop(key, TimeSpan.FromMinutes(m), ""); Look(true); })); }
        Hollow("stop other", "OTHER", 1422, 517, 109, 50, 15, () => AskLine("For how long?", "Write it like 45 min, 3 hours, 1h 30m, 2 days or 1 week. A number on its own means minutes. One year at most.", "", "STOP THEM", s => { int m = People.Minutes(s); if (m == 0) throw new Oops("I could not read that. Write it like 45 min, 3 hours or 2 days, up to one year. Nothing was changed."); People.Stop(key, TimeSpan.FromMinutes(m), ""); }, false, 40));
        Hollow("stop run", "UNTIL THE GAME IS CLOSED", 942, 581, 289.5f, 50, 15, () => Safe(() => { People.Stop(key, null, run); Look(true); }), run != ""); Hollow("stop good", "UNTIL I LET THEM", 1241, 581, 289.5f, 50, 15, () => Safe(() => { People.Stop(key, null, ""); Look(true); }));
        if (b != null) Solid("lift", "LET THEM SPAWN AGAIN", 942, 645, 588.5f, 52, 17, () => Safe(() => { People.Lift(key); Look(true); }));
        Words("They are told why and for how long. It counts within a few seconds and runs out by itself, also while this app is closed.", text, 16, Grey, 942, 724, 580);
        { string note = People.Note(key); Box(267, 821, 1286, 58, 12, Panel_, Edge); T("Your note", bold, 17, note == "" ? Grey : Yellow, 288, 850); N(note == "" ? "Nothing yet. Only you see it, and it stays on this PC." : note, text, 17, note == "" ? Grey : White, 390, 850, 960); Hollow("person note", note == "" ? "WRITE" : "CHANGE", 1411, 829, 120, 42, 14, () => AskLine(Lang.Fill("A note about {0}", p.Name), "For example \"warned twice\". Up to 120 letters. Leave it empty to remove it.", note, "SAVE", s => People.SetNote(key, s), false, 120)); }
        Link("forget", "Forget this player", 16.5f, 275, 911, () => Ask("Forget this player", Lang.Fill("Forget {0} and their group assignment? They reappear when they rejoin.", p.Name) + (People.Note(key)!="" ? " "+Lang.Of("Your note will be deleted.") : "") + (b!=null ? " "+Lang.Of("Their ban ends and they can spawn again.") : ""), "FORGET", () => Safe(() => { People.Forget(key); Back(); })));
        T("This list stays on your PC. Nothing of it is sent anywhere.", text, 16, Grey, 1553, 911, 2);
    }
    string groupAt = "guest";
    static Color Paint_(string hex) { return Color.FromArgb(255, Color.FromArgb(Convert.ToInt32(hex.Substring(1), 16))); }
    void Swatch(string gid, float x, float y) { using (var b = new SolidBrush(Paint_(People.Colour(gid)))) g.FillPolygon(b, new[] { new PointF(x, y - 7), new PointF(x + 9, y - 7), new PointF(x + 13, y - 3), new PointF(x + 13, y + 7), new PointF(x, y + 7) }); }
    void GroupsPage() {
        Title("GROUPS", 1370); Hollow("groups back", "BACK", 1390, 175, 163, 46, 16, Back); T(OldTools() ? "These rules need Host Tools 1.4 and Q Vehicle 3.5. Click CHECK FOR UPDATES first." : "What each group may do in the game you host. A change counts within a few seconds.", text, 18, OldTools() ? Orange : White, 267, 251);
        if (!People.There(groupAt)) groupAt = "guest"; var ids = People.Every; string id = groupAt; bool own = !People.Groups.Contains(id); const float top = 281, tall = 562;
        Box(267, top, 420, tall, 16, Panel_, Edge); const float gt = 292, gv = 470, gs = 66; var clip = g.Clip; var inside = new RectangleF(280, gt, 380, gv); int before = spots.Count; g.SetClip(inside);
        for (int i = 0; i < ids.Count; i++) {
            string gid = ids[i], gi = "gr " + gid; bool on = gid == id; float y = gt + 4 + i * gs - Off("grouplist"); if (y + gs < gt || y > gt + gv) continue; int n = People.Book.Players.Count(p => p.GroupId == gid); Box(284, y, 366, 58, 12, on ? Yellow : Hot(gi) ? Faint : Dark, on ? Yellow : Edge);
            if (on) Box(296, y + 17, 23, 24, 4, Dark, null); Swatch(gid, 301, y + 29); N(People.Title(gid), bold, 18.5f, on ? Dark : White, 330, y + 21, 305); T(gid == "guest" ? "And anybody new" : n == 0 ? "Nobody" : n == 1 ? "1 player" : n + " players", text, 15.5f, on ? Dark : Grey, 330, y + 43); Spot_(gi, 284, y, 366, 58, () => { groupAt = gid; Look(true); });
        }
        Keep(before, inside); g.Clip = clip; Bar("grouplist", 662, gt + 4, gv - 8, ids.Count * gs, gv); Solid("group new", "NEW GROUP", 284, 780, 386, 48, 17, () => AskLine("Name the new group", Lang.Fill("Start with the rules of {0}. You can edit them later. Players cannot see them.", People.Title(id)), "", "ADD", s => { groupAt = People.AddGroup(s, id); scroll["grouplist"] = 9999; }, false, 24), People.Mine.Count < People.MostGroups);
        // the one that is picked
        const float x = 707; Box(x, top, 846, tall, 16, Panel_, Edge); Swatch(id, x + 21, 317); N(People.Title(id), bold, 25, White, x + 44, 317, 400);
        if (own) { Hollow("group name", "RENAME", x + 494, 295, 110, 42, 14, () => AskLine("Rename the group", "Up to 24 letters.", People.Title(id), "SAVE", s => People.Rename(id, s), false, 24)); Hollow("group copy", "COPY", x + 616, 295, 90, 42, 14, () => AskLine("Name the copy", Lang.Fill("Start with the rules of {0}.", People.Title(id)), "", "ADD", s => { groupAt = People.AddGroup(s, id); scroll["grouplist"] = 9999; }, false, 24)); Hollow("group del", "DELETE", x + 718, 295, 107, 42, 14, () => { int n = People.Book.Players.Count(p => p.GroupId == id); Ask("Delete this group?", Lang.Fill("Delete {0} and its rules?", People.Title(id)) + " " + Lang.Of(n==0?"This group is empty.":n==1?"1 player moves to Everyone else.":n+" players move to Everyone else."), "DELETE", () => Safe(() => { People.Delete(id); groupAt = "guest"; Look(true); })); }); }
        else Hollow("group reset", "RESET TO DEFAULTS", x + 611, 295, 214, 42, 14, () => Ask("Reset this group", People.Title(id) + " goes back to how it was at first, with no Q vehicle or list of its own. Its players stay in it, and bans stay too.", "RESET", () => Safe(() => { People.Reset(id); Look(true); })));
        Rule(x + 21, 349, x + 825, 349, Edge);
        for (int k = 0; k < People.Rights.Length; k++) { string right = People.Rights[k][0]; bool on = People.May(id, right); bool cannot = right == People.Zones && Older("1.6"); float y = 372 + k * 46; T(People.Rights[k][1] + (cannot ? " (needs Host Tools 1.6)" : ""), text, 18, cannot || k > 0 && !People.May(id, "spawn") ? Grey : White, x + 21, y); Toggle("right " + id + " " + right, on, x + 773, y - 14, () => Safe(() => { People.Set(id, right, !on); Look(true); })); Rule(x + 21, y + 23, x + 825, y + 23, Edge); }
        T("Vehicles at a time", text, 18, White, x + 21, 652); Steps("group most " + id, People.Group(id).Rules.MaxVehicles ?? -1, 1, x + 655, 652, z => Safe(() => { People.SetMost(id, z); Look(true); })); Rule(x + 21, 681, x + 825, 681, Edge);
        if (own) { T("Colour", text, 18, White, x + 21, 709); for (int k = 0; k < People.Paints.Length; k++) { string c = People.Paints[k], cid = "paint " + c; bool now = People.Colour(id) == c; float cx = x + 825 - (People.Paints.Length - k) * 46 + 10; Box(cx, 691, 36, 36, 6, Paint_(c), now ? White : Hot(cid) ? Yellow : Edge, now || Hot(cid) ? 3f : 1.5f); Spot_(cid, cx - 4, 687, 44, 44, () => Safe(() => { People.Paint(id, c); Look(true); })); } }
        else N(People.Says(id), text, 16.5f, Grey, x + 21, 709, 800);
        Own(id, x + 21, 746, 804, true); T("Put players in a group with MANAGE beside their name.", text, 16, Grey, x + 21, 817);
        T("Without a number of its own, a group follows \"For each player\" in Site rules.", text, 16.5f, Grey, 267, 872); T("To let only certain people spawn, switch off \"Spawn vehicles\" for Everyone else and put those people in another group.", text, 16.5f, Grey, 267, 902);
    }

    // ---- the rules of the game you host: how many vehicles, and whose may be sent back
    Dictionary<string, int> limits = new Dictionary<string, int>(), types = new Dictionary<string, int>(); List<Core.Vehicle> typeFor;
    static readonly string[][] Most = { new[] { "vehicles per player", "For each player" }, new[] { "modded vehicles", "Modded, for the whole site" }, new[] { "vehicles on the site", "All, for the whole site" } };
    static readonly int[] Few = { 1, 2, 3, 4, 5, 6, 8, 10, 12, 15 };
    // [-] value [+]: past the last step there is no limit (-1); least 0 also offers "None"
    void Steps(string id, int now, int least, float x, float y, Action<int> put) {
        var all = least == 0 ? new[] { 0 }.Concat(Few).ToArray() : Few; int less = now < 0 ? 5 : all.Where(z => z < now).DefaultIfEmpty(-1).Last(), more = all.Where(z => z > now).DefaultIfEmpty(-1).First();
        Step("less " + id, false, x, y, now < 0 || less >= 0, () => put(less)); T(now < 0 ? "No limit" : now == 0 ? "None" : now.ToString(), bold, 16.5f, now < 0 ? Grey : Yellow, x + 85, y, 1, 82); Step("more " + id, true, x + 130, y, now >= 0, () => put(more));
    }
    void PlayerLimit(string id, float x, float y) {
        int n;
        string key = Most[0][0];
        if (!int.TryParse(Core.GetIni("host_tools", key), out n) || n <= 0) n = -1;
        Steps(id, n, 1, x, y, z => Rule_(key, Math.Max(0, z).ToString()));
    }
    // the page that opens first: the three numbers and the switches, and a door to everything else, each saying how it stands
    void RulesPage() {
        const string h = "host_tools"; Title("RULES"); string v = Core.Installed(h); bool old = v == "" || Core.Compare(v, "1.1") < 0;
        T(old ? "These need Host Tools 1.1. Install or update it on the Mods page first." : "For the game you host. A change counts within a few seconds. Nothing that is out already is taken away.", text, 18, old ? Orange : White, 267, 251);
        Box(267, 279, 1286, 246, 16, Panel_, Edge); T("THE MOST THAT MAY BE OUT", head, 19, White, 290, 308); T("SWITCHES", head, 19, White, 930, 308); Rule(905, 298, 905, 506, Edge);
        for (int i = 0; i < 3; i++) { var o = Most[i]; int n; if (!int.TryParse(Core.GetIni(h, o[0]) ?? "0", out n) || n <= 0) n = -1; float y = 350 + i * 52; T(o[1], text, 18.5f, White, 290, y); if (i == 0) PlayerLimit("most 0", 700, y); else Steps("most " + i, n, 1, 700, y, z => Rule_(o[0], Math.Max(0, z).ToString())); }
        T("Limits for one kind of vehicle are below, under VEHICLE LIMITS.", text, 16, Grey, 290, 500, 0, 590);
        { bool shut = Core.Locked; T("Lockdown: guests cannot spawn", text, 18.5f, shut ? Red : White, 930, 350); if (old) Explain("rule lock", 930, 332, 600, 38); else Toggle("rule lock", shut, 1478, 336, () => Rule_("lockdown", shut ? "false" : "true")); }
        for (int i = 0; i < 2; i++) { string s = i == 0 ? "protect my vehicles" : "limits for the host too"; bool on = Core.On(Core.GetIni(h, s) ?? "false"); float y = 396 + i * 46; T(i == 0 ? "Guests cannot send my vehicles back" : "The limits count for me too", text, 18.5f, White, 930, y); Toggle("rule " + i, on, 1478, y - 14, () => Rule_(s, on ? "false" : "true")); }
        { bool card = Core.On(Core.GetIni(h, "host display") ?? "false"); T("Show a small card while I host", text, 18.5f, Older("1.3") ? Grey : White, 930, 488); if (!Older("1.6")) Link("card look", "Place and look", 16, 1462 - Wide("Place and look", text, 16), 488, () => { Go("card"); }); if (Older("1.3")) Explain("display",930,469,600,38); else Toggle("display", card, 1478, 474, () => Rule_("host display", card ? "false" : "true")); }
        if (sets == null) try { ReadSets(); } catch { } int allowed = white.Count(z => z.Allowed), limited = 0; try { limited = Core.Limits().Count; } catch { } var q = qList.FirstOrDefault(z => z.Id == qNow); int zones = Places.All.Count(z => z.On), saved = sets == null ? 0 : sets.Count, groups = People.Every.Count;
        Door(0, "limits", "VEHICLE LIMITS", "For each vehicle or type, and what is protected", limited == 0 ? "No limits yet" : limited == 1 ? "1 vehicle with a limit" : limited + " vehicles with a limit");
        Door(1, "vehicles", "ALLOWED VEHICLES", "Click a vehicle to allow or block it", white.Count == 0 ? "Not read yet" : Lang.Fill("{0} allowed, {1} blocked", allowed, white.Count - allowed));
        Door(2, "pick", "DEFAULT Q", "What everybody gets with Q", q == null ? qNow : q.Name);
        Door(3, "jobs", "JOBS", "Pay your crew, for role play", !Wages.Set.On ? "Off" : Rate(Wages.Set.Much, Wages.Set.Minutes));
        Door(4, "groups", "GROUPS", "What trusted and restricted players may do", groups + " groups");
        Door(5, "zones", "ZONES", "Places where nothing or only light vehicles spawn", zones == 1 ? "1 zone is on" : zones + " zones are on");
        Door(6, "say", "MESSAGES", "Write to everybody, and welcome new players", Speech.Now.Greets ? "Welcome is on" : "Welcome is off");
        Door(7, "cleanup", "CLEANUP", "Sends back what nobody uses", Fleet.On ? Lang.Fill("After {0} minutes", Fleet.Number("cleanup minutes", 60)) : "Off");
        Door(8, "presets", "PRESETS", "Save all rules, load them, or hand them over", saved == 1 ? "1 saved" : saved + " saved");
    }
    void Door(int n, string to, string title, string says, string now) {
        float x = 267 + n % 3 * 432, y = 537 + n / 3 * 119; const float w = 422, h = 109; string id = "door " + to; bool on = Hot(id); Box(x, y, w, h, 14, on ? Faint : Panel_, on ? Yellow : Edge, on ? 2 : 1.5f); T(title, head, 19, White, x + 20, y + 25, 0, w - 40); T(says, text, 15.6f, Grey, x + 20, y + 50, 0, w - 40); Rule(x + 20, y + 69, x + w - 20, y + 69, Edge, 1); N(now, bold, 16, Yellow, x + 20, y + h - 20, w - 60);
        using (var p = new Pen(on ? Yellow : Grey, 2.4f)) g.DrawLines(p, new[] { new PointF(x + w - 30, y + h - 27), new PointF(x + w - 23, y + h - 20), new PointF(x + w - 30, y + h - 13) }); Spot_(id, x, y, w, h, () => Go(to));
    }
    void LimitsPage() {
        Title("VEHICLE LIMITS", 1370); Hollow("rules back", "BACK", 1390, 175, 163, 46, 16, Back); T("How many of each may be out in the game you host. A vehicle without a number has no limit.", text, 18, White, 267, 251);
        bool byType = rulesTab == "type", keepTab = rulesTab == "keep"; Action<string> tab = z => { rulesTab = z; scroll["limits"] = 0; Invalidate(); }; Tab("each kind", "EACH VEHICLE", 267, 279, 170, 46, rulesTab == "each", () => tab("each")); Tab("each type", "BY TYPE", 445, 279, 116, 46, byType, () => tab("type")); Tab("each keep", "PROTECTED", 569, 279, 140, 46, keepTab, () => tab("keep")); if (keepTab) T(Older("1.6") ? "This needs Host Tools 1.6." : "Guests cannot send these back. The cleanup leaves them too.", text, 17, Older("1.6") ? Orange : Grey, 727, 302); if (byType) T(Older("1.4") ? "This needs Host Tools 1.4." : "For example 3 excavators in all, whichever they are.", text, 17, Older("1.4") ? Orange : Grey, 727, 302); SearchBox(1316, 279, 237);
        const float top = 337, view = 580, step = 60; if ((byType || keepTab) && typeFor != white) { typeFor = white; types = white.GroupBy(z => Core.TypeOf(z)).ToDictionary(z => z.Key, z => z.Count()); } var l = byType || keepTab ? ProjectGravel.VehicleCategories.All.Where(z => types.ContainsKey(z)).Select(z => new Core.Vehicle { Id = "=" + z, Name = z }).Where(z => Has(z, find) || keepTab && find != "" && white.Any(q => Core.TypeOf(q) == z.Name && Has(q, find))).ToList() : white.Where(z => Has(z, find)).ToList(); var held_ = keepTab ? Core.KeptKinds() : null; if (keepTab) l.AddRange(white.Where(z => Has(z, find))); var clip = g.Clip; var inside = new RectangleF(262, top, 1262, view); Bar("limits", 1538, 549, 380, (l.Count + 2) / 3 * step + 6, view); int before = spots.Count; g.SetClip(inside);
        if (l.Count == 0) T("Nothing matches your search.", text, 18, Grey, 267, 362);
        for (int i = 0; i < l.Count; i++) {
            float x = 267 + i % 3 * 422, y = top + 4 + i / 3 * step - Off("limits"); if (y + step < top || y > top + view) continue; var c = l[i]; if (keepTab) { KeepTile(c, held_, x, y); continue; } int n; if (!limits.TryGetValue(c.Id, out n)) n = -1;
            Box(x, y, 408, 50, 10, Panel_, n < 0 ? Edge : Yellow); N(c.Id == "=Rollers and compactors" ? "Rollers" : c.Name, bold, 17.5f, White, x + 18, y + (byType ? 16 : 25), 195); if (byType) T(types[c.Name] == 1 ? "1 vehicle" : types[c.Name] + " vehicles", text, 14.5f, Grey, x + 18, y + 36); Steps("kind " + c.Id, n, 0, x + 222, y + 25, z => Safe(() => { var next = Core.Limits(); if (z < 0) next.Remove(c.Id); else next[c.Id] = z; Core.SaveLimits(next); limits = next; Look(true); }));
        }
        Keep(before, inside); g.Clip = clip;
    }
    string rulesTab = "each";
    void KeepTile(Core.Vehicle c, HashSet<string> held, float x, float y) {      // a whole type, or one kind of vehicle
        bool type = c.Id.StartsWith("="), by = !type && held.Contains("=" + Core.TypeOf(c)), on = by || held.Contains(c.Id); Box(x, y, 408, 50, 10, Panel_, on ? Yellow : Edge); N(c.Name, bold, 17.5f, White, x + 18, y + 16, 300);
        T(type ? types[c.Name] == 1 ? "The type, 1 vehicle" : "The whole type, " + types[c.Name] + " vehicles" : by ? "With its whole type" : c.Modded ? "Modded" : "One of the game's own", text, 14.5f, by ? Yellow : Grey, x + 18, y + 36); if (Older("1.6")) return;
        Toggle("hold " + c.Id, on, x + 338, y + 12, () => Safe(() => { if (by) throw new Oops(c.Name + " is protected with its whole type. Switch off " + Core.TypeOf(c) + " instead."); var current = Core.KeptKinds(); if (on) current.Remove(c.Id); else current.Add(c.Id); Core.SaveKeptKinds(current); Journal.Add("protection", "", c.Name, "", "ok", (type ? "whole type " : "all of these ") + (on ? "off" : "on"), "Host"); Look(true); }));
    }
    void Rule_(string name, string value) { Safe(() => { Core.PutIni("host_tools", name, value); Look(true); }); }

    // ---- Spawn log
    string When(string t) { DateTime d; return t == "" ? "Earlier" : !DateTime.TryParse(t, out d) ? t : d.ToString(allTime ? "d MMM HH:mm" : "HH:mm", System.Globalization.CultureInfo.InvariantCulture); }
    void LivePage() {
        Title("SPAWN LOG"); var able = Core.Book.Mods.Where(m => (m.Id == "zz_q_vehicle" || m.Id == "vehicle_whitelist" || m.Id == "force_despawn" || m.Id == "host_tools") && Core.Installed(m.Id) != "").ToList(); bool works = running && able.Any(m => now_.Loaded(m) && !now_.Refused(m));
        string say = able.Count == 0 ? "Install Q Vehicle or Vehicle Whitelist first." : works ? "Live. Shows what happens in the game you host." : now_.Starting ? "Dirt Town is starting." : running && !now_.LoaderRan ? "The mods did not start. Close Dirt Town and start it again." : running ? "Restart Dirt Town, so that it loads the mods." : tries.Count > 0 && !allTime ? "Dirt Town is closed. This is your last game." : "Start Dirt Town and host a game.";
        Dot(275, 253, works ? Green : running ? Orange : Grey); T(say, text, 18, White, 291, 253);
        Tab("tab this", "THIS GAME", 1018, 233, 132, 46, !allTime, () => { allTime = false; Look(true); }); Tab("tab all", "ALL TIME", 1158, 233, 116, 46, allTime, () => { allTime = true; Look(true); }); Hollow("log", "OPEN LOG FILE", 1287, 233, 266, 46, 15.5f, OpenLog);
        var no = tries.Where(t => !t.Got).ToList();
        Box(267, 297, 407, 612, 16, Panel_, Edge); Box(691, 297, 862, 612, 16, Panel_, Edge); T("WHO WAS BLOCKED", head, 23, White, 288, 333); T(no.Count == 1 ? "1 time" : no.Count + " times", bold, 18, Yellow, 652, 334, 2); T("LATEST", head, 23, White, 713, 333);
        T("Player", bold, 16, Grey, 288, 385); T("Times", bold, 16, Grey, 652, 385, 2); T("When", bold, 16, Grey, 713, 385); T("Player", bold, 16, Grey, 830, 385); T("Vehicle", bold, 16, Grey, 1062, 385); Rule(288, 405, 652, 405, Edge); Rule(712, 405, 1531, 405, Edge);
        const float top = 406, view = 488, row = 40; var old = g.Clip;
        if (no.Count == 0) T("Nobody yet.", text, 17, Grey, 288, 428);
        if (tries.Count == 0) { T(allTime ? Core.Installed("blocked_attempts_log") == "" ? "Install Blocked Attempts Log to keep a history of every game." : "Nobody has been blocked yet." : "Blocked vehicles and Q vehicles show up here as they happen.", text, 17, Grey, 713, 434); longest["who"] = longest["latest"] = 0; return; }
        var who = no.GroupBy(t => t.Who).OrderByDescending(x => x.Count()).ToList(); g.SetClip(new RectangleF(270, top, 385, view));
        for (int i = 0; i < who.Count; i++) { float y = top + row / 2 + i * row - Off("who"); if (y < top - row || y > top + view + row) continue; N(who[i].Key, bold, 18, White, 288, y, 290); T(who[i].Count().ToString(), bold, 19, Yellow, 652, y, 2); Rule(288, y + row / 2, 652, y + row / 2, Edge); }
        g.SetClip(new RectangleF(694, top, 839, view));
        for (int i = 0; i < tries.Count; i++) {
            float y = top + row / 2 + i * row - Off("latest"); if (y < top - row) continue; if (y > top + view + row) break; var t = tries[tries.Count - 1 - i];
            T(When(t.When), text, 17, White, 713, y); N(t.Who, bold, 17.5f, White, 830, y, 215); N(t.What, text, 17.5f, White, 1062, y, 300); State(t.How, 1380, y, 151, t.How == "Despawned" || t.How == "At the limit" ? Orange : t.Got ? Green : Red); Rule(712, y + row / 2, 1531, y + row / 2, Edge);
        }
        g.Clip = old; Bar("who", 656, top, view, who.Count * row, view); Bar("latest", 1536, top, view, tries.Count * row, view);
    }

    // ---- Settings: a draft, until Save
    void SettingsPage() {
        Title("SETTINGS", 690); Hollow("language", Lang.All.First(a => a[0] == Lang.Now)[1], 700, 175, 142, 46, 16, NextLanguage); Hollow("card set", "CARD IN THE GAME", 854, 175, 196, 46, 16, () => { Go("card"); }); Hollow("notes set", "NOTIFICATIONS", 1062, 175, 186, 46, 16, () => Go("notes")); Hollow("discord set", "DISCORD MESSAGES", 1260, 175, 293, 46, 16, () => Go("discordset")); Box(267, 239, 1286, 300, 16, Panel_, Edge); T("FOLDERS", head, 24, White, 288, 268);
        Folder("Dirt Town folder", draft["game"] == "" ? "Not found" : draft["game"], 312, () => Pick("Choose the Dirt Town folder (the one with dirttown.exe in it)", d => { var x = Core.Resolve(d); if (x == "") throw new Oops("Dirt Town is not in that folder. In Steam, right-click Dirt Town, then Manage, then Browse local files. That is the one."); draft["game"] = x; }), draft["game"]);
        Folder("Mods folder", draft["game"] == "" ? "Not found" : Path.Combine(draft["game"], "mods"), 371, null, draft["game"] == "" ? "" : Path.Combine(draft["game"], "mods")); Folder("Backup folder", draft["backup"], 430, () => Pick("Choose where backups are kept", d => draft["backup"] = d), draft["backup"]);
        Hollow("find", "FIND MY GAME", 288, 478, 229, 43, 16, FindIt, !busy); if (busy) N(status, text, 17, Grey, 540, 500, 980);
        Box(267, 554, 633, 318, 16, Panel_, Edge); T("KEY BINDS", head, 24, White, 288, 582); string[,] keys = { { "Q Vehicle on/off", "key q" }, { "Whitelist on/off", "key whitelist" }, { "Show blocked attempts", "key show" }, { "Reload settings", "key reload" }, { "Force despawn", "key despawn" }, { "Lockdown", "key lockdown" }, { "Next stamp", "key stamp" }, { "Paint the stamp", "key paint" } };
        for (int i = 0; i < 8; i++) { Key(keys[i, 0], keys[i, 1], 615 + i * 33.5f); }
        Box(920, 554, 633, 318, 16, Panel_, Edge); T("OPTIONS", head, 24, White, 942, 582); string[][] opts = { new[] { "Look for updates by itself", "check on startup" }, new[] { "Count me: one more user, nothing else", "count me" }, new[] { "Back up saves before updating", "back up saves" }, new[] { "Let the host spawn anything", "host can spawn anything" }, new[] { "Simple mode: show only the basics", "simple" }, new[] { "High contrast", "contrast" }, new[] { "Start animation", "start animation" } };
        for (int i = 0; i < opts.Length; i++) { Option_(opts[i][0], opts[i][1], 613 + i * 33); if (i < opts.Length - 1) Rule(942, 629.5f + i * 33, 1530, 629.5f + i * 33, Edge); } T("Without a mouse: Tab, Enter and Esc. Ctrl+number for the menu, Ctrl+F to search.", text, 14.5f, Grey, 942, 843);
        bool changed = draft.Any(p => (p.Key == "game" ? Core.Game : Core.Set[p.Key]) != p.Value); T(keyNote != "" ? keyNote : changed ? "You have changes to save." : quiet ? status : "The key binds are for the host. They work while you play.", text, 17, changed || keyNote != "" ? Yellow : Grey, 267, 909);
        Hollow("versions", "VERSIONS AND BETA", 960, 887, 218, 44, 15.5f, () => { Go("versions"); }); Hollow("reset", "RESET TO DEFAULTS", 1190, 887, 239, 44, 15.5f, () => { foreach (var d in Core.Defaults) if (d[0] != "game" && d[0] != "psycho" && d[0] != "window" && d[0] != "maximised" && d[0] != "told" && d[0] != "beta" && d[0] != "language" && d[0] != "site done" && !Core.NotePart(d[0])) draft[d[0]] = d[1]; catching = keyNote = ""; Invalidate(); });
        Solid("save", "SAVE", 1440, 887, 113, 44, 16, () => Safe(() => { catching = keyNote = ""; var g0 = Core.Game; foreach (var p in draft) if (!Core.NotePart(p.Key) && p.Key != "told" && p.Key != "beta" && p.Key != "site done") Core.Set[p.Key] = p.Value; Core.Game = draft["game"]; if (g0 != Core.Game) Core.ReadBack(); foreach (var p in draft) if (!Core.NotePart(p.Key) && p.Key != "told" && p.Key != "beta" && p.Key != "site done") Core.Set[p.Key] = p.Value; Core.SaveSettings(); Core.PushSettings(); Colours(); Say("Saved."); }));
    }
    void Folder(string t, string path, float y, Action browse, string open) {
        T(t, bold, 17.5f, White, 288, y); Box(493, y - 21, 748, 43, 0, Dark, Edge); N(path, text, 16.5f, White, 508, y, 715);
        if (browse != null) Hollow("browse " + t, "BROWSE", 1253, y - 21, 140, 43, 15, browse); Hollow("open " + t, "OPEN", 1405, y - 21, 127, 43, 15, () => Safe(() => { if (open == "") throw new Oops("Dirt Town was not found yet."); if (!Directory.Exists(open)) throw new Oops("This folder is not there yet. It is made when it is needed."); Core.Open(open); }));
    }
    void Pick(string t, Action<string> take) { using (var f = new FolderBrowserDialog { Description = t }) if (f.ShowDialog(this) == DialogResult.OK) Safe(() => take(f.SelectedPath)); Invalidate(); }
    void Key(string t, string id, float y) {
        bool on = catching == id; T(t, text, 17, White, 288, y); Box(545, y - 15, 180, 30, 6, Dark, on ? Yellow : Edge, on ? 2.4f : 1.5f); T(on ? "Press a key..." : draft[id], bold, 16.5f, on ? Yellow : White, 635, y, 1);
        Hollow("key " + id, "CHANGE", 738, y - 15, 139, 30, 14.5f, () => { catching = catching == id ? "" : id; keyNote = catching == "" ? "" : "Press the key you want, or Esc to cancel."; Invalidate(); });
    }
    void Option_(string t, string id, float y) { T(t, text, 17, White, 942, y); bool on = Core.On(draft[id]); Toggle("opt " + id, on, 1478, y - 14, () => { draft[id] = on ? "false" : "true"; Invalidate(); }); }
    static string KeyName(Keys k) {                       // as the mod loader writes it; "" = one that it does not take
        var c = k & Keys.KeyCode; string n = "";
        if (c >= Keys.F1 && c <= Keys.F24 || c >= Keys.A && c <= Keys.Z) n = c.ToString(); else if (c >= Keys.D0 && c <= Keys.D9) n = ((char)('0' + (c - Keys.D0))).ToString(); else if (c >= Keys.NumPad0 && c <= Keys.NumPad9) n = "Num" + (c - Keys.NumPad0);
        else switch (c) { case Keys.PageUp: n = "PgUp"; break; case Keys.PageDown: n = "PgDn"; break; case Keys.Home: n = "Home"; break; case Keys.End: n = "End"; break; case Keys.Insert: n = "Insert"; break; case Keys.Delete: n = "Delete"; break; case Keys.Pause: n = "Pause"; break; }
        if (n == "") return ""; return ((k & Keys.Control) != 0 ? "Ctrl+" : "") + ((k & Keys.Alt) != 0 ? "Alt+" : "") + ((k & Keys.Shift) != 0 ? "Shift+" : "") + n;
    }
    protected override bool ProcessCmdKey(ref Message m, Keys k) {
        if (SizeKeys(k) || FindKeys(k)) return true; if (finding) return base.ProcessCmdKey(ref m,k);
        var c = k & Keys.KeyCode; if (RoadKeys(k) || ByKeys(k)) return true;
        if (ask != null) { if (c == Keys.Escape) { ask = null; Invalidate(); } else if (c == Keys.Enter) { var q = ask; ask = null; Invalidate(); Answer(q); } else if (ask.Take != null) return base.ProcessCmdKey(ref m, k); return true; }
        if (GridKey(k) || DKeys(k)) return true; if (jobFor != "" && c == Keys.Escape) { jobFor = ""; Invalidate(); return true; }
        if (c == Keys.Escape && page == "game" && fleet && (chosen.Count > 0 || find != "")) { if (chosen.Count > 0) chosen.Clear(); else box.Text = ""; Look(true); return true; }
        if (c == Keys.Escape && catching == "") {
            if (find != "") box.Text = "";
            else Back();
            return true;
        }
        if (c == Keys.PageDown || c == Keys.PageUp || c == Keys.Down || c == Keys.Up) { string id = page == "live" ? "latest" : page == "help" ? "guide" : page == "person" ? "persongroups" : page == "groups" ? "grouplist" : page; float most; if (catching == "" && longest.TryGetValue(id, out most) && most > 0) { scroll[id] = Math.Max(0, Math.Min(most, Off(id) + (c == Keys.PageDown ? 500 : c == Keys.PageUp ? -500 : c == Keys.Down ? 80 : -80))); Invalidate(); return true; } }
        if (catching == "") return base.ProcessCmdKey(ref m, k);
        if (c == Keys.ControlKey || c == Keys.ShiftKey || c == Keys.Menu) return true;
        if (c == Keys.Escape) { catching = keyNote = ""; Invalidate(); return true; }
        var n = KeyName(k); if (catching == "display key" || catching == "map key") { Took(n); Invalidate(); return true; } string[] all = { "key q", "key whitelist", "key show", "key reload", "key despawn", "key lockdown", "key stamp", "key paint" };
        if (n == "") keyNote = "That key can't be used. Try an F key, a letter or a number."; else if (n == "F10") keyNote = "F10 opens the mod loader's own menu. Pick another."; else if (string.Equals(Core.GetIni("host_tools", "display key") ?? "", n, StringComparison.OrdinalIgnoreCase)) keyNote = n + " already shows and hides your card in the game."; else if (string.Equals(Core.GetIni("host_tools", "map key") ?? "", n, StringComparison.OrdinalIgnoreCase)) keyNote = n + " already shows and hides your map in the game."; else if (n == "Q") keyNote = "Q is the game's own key for the vehicle. Pick another."; else if (all.Any(a => a != catching && string.Equals(draft[a], n, StringComparison.OrdinalIgnoreCase))) keyNote = n + " is already used for something else here."; else { draft[catching] = n; catching = keyNote = ""; }
        Invalidate(); return true;
    }

    // ---- Help
    static readonly string[][] Faq = {
        new[] { "How do I start?", "On Home, pick I'M PLAYING or I'M HOSTING, then click SET IT UP FOR ME. That is all. Dirt Town has to be closed for that." },
        new[] { "Where are the host tools?", "On Home, pick I'M HOSTING. What you need most is right there. The menu has the rest, and More... shows what is used less. Press Ctrl and a number to jump to a part of the menu. Esc goes back." },
        new[] { "Do my friends need this?", "No. Only the host installs the mods, and friends play with you as always. A friend needs the app only to see your map on their own screen, to be paid, or for Live Dash." },
        new[] { "Is this app really free?", "Yes, all of it. There is nothing to buy and nothing to unlock. The money on the pay pages is in-game money in Dirt Town, never real money. The Donate button is there if you want to say thanks." },
        new[] { "How do I pay my crew, and how do they get it?", "On Home, switch on PAY MY PLAYERS. A friend needs this app too: they join your game and click YES, PAY ME. The Tool guide has every step." },
        new[] { "Can I change things while playing?", "Yes. The switches, the Q vehicle, its options and the vehicle list all count within two seconds. Only installing, updating and removing need the game closed." },
        new[] { "What does the Q key do?", "Nobody gets a dirt bike. Q puts everybody in the vehicle the host picked, on clear ground beside them. The map must have the dirt bike unlocked." },
        new[] { "Can players have different Q vehicles?", "Yes. Under Players, More..., Groups has a Q vehicle and a vehicle list for each group, and you can add groups of your own there. MANAGE beside a player has the same for them alone." },
        new[] { "What does the lockdown do?", "Click LOCKDOWN at the top of any page while hosting to stop guests spawning vehicles. Click END LOCKDOWN to allow them again, or use F11 in the game. You and the players you trust can still spawn." },
        new[] { "How do I get a dashboard on my second screen?", "Open Live Dash in the menu, click INSTALL, start the game, then OPEN LIVE DASHBOARD and drag the browser across. It shows speed, RPM, gear, payload and arm angles of what you drive. The game has no fuel or temperature, so those stay blank. Guests can install it too." },
        new[] { "How do I stop one player from spawning?", "Click MANAGE beside their name on Home or under Players, then pick for how long. It follows their Steam account and runs out by itself." },
        new[] { "How do I open the 8 player mod from here?", "Unzip PSYCHO's download, then click I HAVE IT on the Mods page and pick DirtTownMorePlayers.exe. A green dot means that it is open. Keep it open while you host." },
        new[] { "Dirt Town updated and the mods stopped", "A game update can switch the mods off until razzerspark updates them. Your saves are fine. Click CHECK FOR UPDATES later." },
        new[] { "How do I play without my Workshop mods?", "Close Dirt Town and use the switch at the top of the Mods page, or the Workshop page to pick them one by one. It uses the game's own list of mods that are off, so nothing is deleted. Switch it on again to have them all back." },
        new[] { "Where are my backups?", "Open Settings, then Backups. One is made before each install, update or removal, and you can make your own. Older ones are in the Backup folder shown in Settings." },
        new[] { "How do I remove everything?", "Click Remove on each mod. The mod loader stays, as other mods may use it. To take that out too, delete version.dll in the Dirt Town folder." } };
    int opened = 0;                                       // the question whose answer shows, -1 = none
    void HelpPage() {
        HelpHead(); if (helpTab == 1) { GuidePage(); return; } if (helpTab == 2) { ChangesPage(); return; }
        float y = 238; const float w = 711; g.DrawImage(Pic("badge"), 1080, 284, 400, 266.8f);
        for (int i = 0; i < Faq.Length; i++) {
            int n = i; bool on = opened == i; string id = "faq " + i; float h = 34 + (on ? Tall(Faq[i][1], text, 17.5f, 660) + 12 : 0); Box(267, y, w, h, 12, Hot(id) ? Faint : Panel_, on || Hot(id) ? Yellow : Edge); T(Faq[i][0], bold, 19, Yellow, 289, y + 18.5f);
            using (var p = new Pen(Yellow, 2.2f)) { float d = on ? -3 : 3; g.DrawLines(p, new[] { new PointF(939, y + 17 - d), new PointF(946, y + 17 + d), new PointF(953, y + 17 - d) }); } if (on) Words(Faq[i][1], text, 17.5f, White, 289, y + 35, 660);
            Spot_(id, 267, y, w, h, () => { opened = opened == n ? -1 : n; Invalidate(); }); y += h + 4;
        }
        Box(1008, 562, 545, 166, 16, Panel_, Edge); T("SOMETHING BROKE?", head, 22, White, 1030, 591); Words("A problem report shows what went wrong. Names and accounts are taken out, and you see all of it before you send it.", text, 16.5f, White, 1030, 611, 500); Solid("report", "MAKE A REPORT", 1030, 670, 230, 44, 16, OpenReport); Hollow("guide help", "TOOL GUIDE", 1274, 670, 200, 44, 16, () => HelpTab(1));
        FeedbackBox(738);
        T("Still stuck? Ask on Discord.", bold, 18, White, 1009, 254); Solid("ask", "OPEN DISCORD", 1310, 231, 243, 46, 16, () => Safe(() => Core.Open(Core.Discord)));
    }

    // ---- questions and work
    void Ask(string title, string t, string yes, Action a, string no = "CANCEL") { if (finding) StopFind(); ask = new Question { Title = title, Text = t, Yes = yes, No = a == null ? null : no, Do = a }; Invalidate(); }
    void Asking() {
        g.Shade(Color.FromArgb(178, 11, 12, 15)); g.Fix(W / 2, H / 2); spots.Clear(); if (ask.Paint != null) { var own = ask; ask = null; own.Paint(own); ask = own; return; }
        float line = ask.Take != null ? 62 : 0, h = Tall(ask.Text, text, 19, 660) + 176 + line, x = W / 2 - 361, y = H / 2 - h / 2; Box(x, y, 722, h, 20, Panel_, White, 2.4f); T(ask.Title.ToUpperInvariant(), head, 28, White, x + 28, y + 29); Rule(x + 1, y + 54, x + 721, y + 54, Yellow, 2); { float end = Words(ask.Text, text, 19, White, x + 28, y + 78, 660); if (ask.Take != null) { Box(x + 28, end + 12, 666, 46, 0, Dark, Yellow, 2); inkAt = g.At(new RectangleF(x + 42, end + 19, 638, 32)); } }
        var q = ask; float r = x + 694, w = Math.Max(150, Wide(q.Yes, head, 17) + (q.Also == null ? 90 : 44)), a = q.Also == null ? 0 : Wide(q.Also, head, 17) + 44; ask = null; if (a > 0) Hollow("ask also", q.Also, r - w - a - 12, y + h - 78, a, 50, 17, () => q.DoAlso()); Solid("ask yes", q.Yes, r - w, y + h - 78, w, 50, 17, () => Answer(q)); if (q.No != null) Hollow("ask no", q.No, a > 0 ? x + 28 : r - w - 174, y + h - 78, a > 0 ? 130 : 159, 50, 17, () => { }); ask = q;
    }
    void Safe(Action a) { try { a(); } catch (Oops e) { Ask("Hold on", e.Message, "OK", null); } catch (UnauthorizedAccessException e) { Problem.Note(e); Ask("Hold on", "Windows would not let me change that file. Is it open somewhere else?", "OK", null); } catch (IOException e) { Problem.Note(e); Ask("Hold on", "That file is in use, or the disk is full. Close Dirt Town and try again.", "OK", null); } catch (Exception e) { Problem.Note(e); Ask("Something went wrong", e.Message + "\n\nA report helps to find out why.", "MAKE A REPORT", OpenReport); } Invalidate(); }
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
        if (!Core.CanWrite()) { Ask("Windows needs your permission", "Your Dirt Town folder is protected. I can start again as administrator, and Windows will ask you to click Yes.", "RESTART", () => Safe(() => { try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--after-update") { Verb = "runas", UseShellExecute = true }); } catch { throw new Oops("Permission was not given, so nothing was changed."); } Close(); })); return; }
        Action go = () => Run("Starting", say => Core.Install(l, say), after ?? (() => Say(l.Count == 1 ? l[0].Name + " is ready" : "Everything is ready")));
        if (Core.LoaderVersion() == "?") Ask("Another mod is in the way", "There is a version.dll in your Dirt Town folder that is not the loader these mods need. Another mod may have put it there. If you replace it, that mod may stop working. A copy goes in your Backup folder.", "REPLACE", go); else go();
    }
    void CheckAll() {
        Run("Checking for updates", say => { say("Checking for updates", 40); Core.FetchBook(); }, () => {
            var l = Core.Game == "" ? new List<Mod>() : Core.Old().Where(Core.Fits).ToList(); Action app = () => { if (!Core.AppOld) { if (l.Count > 0) Ask("All up to date", "Updated: " + string.Join(", ", l.Select(m => m.Name).ToArray()) + ".", "OK", null); return; }
                Run("Updating this app", say => Core.UpdateApp(say), () => Ask("This app was updated", "Version " + Core.Book.AppVersion + " is ready. It starts after a restart." + (running && l.Count > 0 ? " One more step: Dirt Town is running, so " + string.Join(", ", l.Select(m => m.Name).ToArray()) + " could not be updated. Close the game when you have finished, and I will ask you again." : ""), "RESTART", () => { Process.Start(Application.ExecutablePath, "--after-update"); Close(); }, "LATER")); };
            if (l.Count == 0 && !Core.AppOld) Say(build == "" && Core.Game != "" ? "No update yet for this game version" : "Everything is up to date"); else if (l.Count == 0) app(); else Do(l, app);
        });
    }
    void FindIt() {
        string found = ""; Run("Looking for Dirt Town", say => { found = Core.FindGame(); if (found == "") found = Core.SearchDrives(s => say(s, 50)); }, () => {
            if (found == "") { Ask("Still not found", "I could not find Dirt Town on your drives. In Steam, right-click Dirt Town, then Manage, then Browse local files, to see where it is. Then pick that folder in Settings.", "OK", null); return; }
            Core.Game = found; Core.Set["game"] = found; if (draft != null) draft["game"] = found; Safe(Core.SaveSettings); Core.ReadBack(); Say("Dirt Town found"); });
    }

    // ---- mouse and window
    PointF OnPage(Point p) { var q = Sheet(p); return new PointF(q.X, q.Y + Up); }
    PointF Sheet(Point p) { return new PointF((p.X - ox) / scale, (p.Y - oy) / scale); }
    Spot At(Point p) { var q = Sheet(p); for (int i = spots.Count - 1; i >= 0; i--) if (spots[i].At.Contains(q)) return spots[i]; return null; }
    protected override void OnMouseMove(MouseEventArgs e) { if (!finding && GridMouse(e)) return; if (!finding && DMove(Sheet(e.Location), (e.Button & MouseButtons.Left) != 0)) return; if (holding) { if ((e.Button & MouseButtons.Left) != 0) { Carry(OnPage(e.Location)); return; } Drop_(); } if (pulling != "") { if ((e.Button & MouseButtons.Left) != 0) { Pull(Sheet(e.Location).Y); return; } pulling = ""; } var s = At(e.Location); string n = s == null || s.Drag ? "" : s.Id; if (n != hot) { hot = n; Cursor = n == "" ? Cursors.Default : Cursors.Hand; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { if (GridActive) { gmPoint = new PointF(-1,-1); Invalidate(); } if (hot != "") { hot = ""; Invalidate(); } }
    protected override void OnMouseDown(MouseEventArgs e) {
        if (e.Button != MouseButtons.Left) return; if (!finding && GridDown(OnPage(e.Location))) return; if (!finding && DDown(Sheet(e.Location))) return; if (!finding && ask == null && Take(OnPage(e.Location))) return; var s = At(e.Location); down = s == null ? "" : s.Id;
        // Removing a row puts the next Remove button under the same pointer.
        if (e.Clicks > 1 && (down.StartsWith("say del ") || down.StartsWith("del z"))) { down = ""; return; }
        if (focus != "") { focus = ""; Invalidate(); } if (s == null || s.Id != "search" && s.Id != "clear") if (box.Visible && box.Focused) { ActiveControl = null; Focus(); }
        if (s != null && s.Bar != null) { float y = Sheet(e.Location).Y, knob = s.At.Y + (s.At.Height - s.Knob) * Off(s.Bar) / Math.Max(1, longest[s.Bar]); pulling = s.Bar; pullTop = s.At.Y; pullRoom = s.At.Height - s.Knob; pullAt = y >= knob && y <= knob + s.Knob ? y - knob : s.Knob / 2; Pull(y); return; }
        if (s != null && s.Drag && e.Clicks > 1) { Biggest(); return; } if (s != null && s.Drag) { try { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); } catch { } }
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        if (e.Button != MouseButtons.Left) return; if (!finding && GridUp(OnPage(e.Location))) return; if (DUp()) return; if (holding) { Drop_(); return; } if (pulling != "") { pulling = ""; Invalidate(); OnMouseMove(e); return; } var s = At(e.Location); if (s == null || s.Drag || s.Id != down || s.Do == null) return;
        if (ask != null) ask = null; else if (catching != "" && s.Id != "key " + catching) catching = keyNote = ""; Invalidate(); s.Do(); if (!IsDisposed) OnMouseMove(e);
    }
    protected override void OnMouseWheel(MouseEventArgs e) {
        if (finding || GridWheel(e)) return; if (jobFor != "") { jobFor = ""; Invalidate(); }
        var q = Sheet(e.Location); string id = page == "live" ? q.X < sheet.X(683, false) ? "who" : "latest" : page == "help" ? q.X < sheet.X(688, false) ? "guidelist" : "guide" : page == "person" ? "persongroups" : page == "groups" ? "grouplist" : page; float most; if (ask != null || !longest.TryGetValue(id, out most)) return;
        scroll[id] = Math.Max(0, Math.Min(most, Off(id) - e.Delta / 120f * 80)); Invalidate();
    }
    protected override void OnFormClosing(FormClosingEventArgs e) { if (busy && e.CloseReason == CloseReason.UserClosing && status.StartsWith("Installing")) { e.Cancel = true; return; } if (finding) StopFind(); RememberPage(); GridSave(); EndPreview(); ClearPhoto(); KeepPlace(); People.Flush(); Hours.Flush(); Wages.Flush(); Journal.Close(); Hook.Close(); Dash.Stop(); Crew.Stop(); if (Dash.Wanted) Dash.Tell(false); if (tray != null) tray.Dispose(); base.OnFormClosing(e); }
    protected override void WndProc(ref Message m) {
        if (m.Msg == 0x84 && WindowState == FormWindowState.Normal) {      // the edges: resize
            base.WndProc(ref m); long v = m.LParam.ToInt64(); var p = PointToClient(new Point((short)(v & 0xFFFF), (short)(v >> 16 & 0xFFFF))); int b = 4; bool l = p.X < b, r = p.X >= ClientSize.Width - b, t = p.Y < b, d = p.Y >= ClientSize.Height - b;
            int h = t ? l ? 13 : r ? 14 : 12 : d ? l ? 16 : r ? 17 : 15 : l ? 10 : r ? 11 : 0; if (h != 0) m.Result = (IntPtr)h; return;
        }
        base.WndProc(ref m);
        if (m.Msg == 0x24) BiggestAt(Handle, ref m);      // asked by Windows: how big may you get, and where
        if (m.Msg == 0x2E0) { var r = (Box4)Marshal.PtrToStructure(m.LParam, typeof(Box4)); if (WindowState == FormWindowState.Normal) Bounds = Rectangle.FromLTRB(r.L, r.T, r.R, r.B); Invalidate(); }      // moved to a screen with another scaling
        if ((m.Msg == 0x5 && m.WParam.ToInt64() != 1 || m.Msg == 0x7E) && IsHandleCreated) BeginInvoke((Action)SeenToBe);      // another size, or a screen has come or gone
    }
    struct Box4 { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
}

static class Program {
    [STAThread] static void Main() {
        int code; if (Firewall.Errand(Environment.GetCommandLineArgs(), out code)) { Environment.Exit(code); return; }      // only the one rule in the Windows firewall, see Phone.cs
        Window.Sharp();
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        FileStream held;
        if (!OneCopy.Take(out held, OneCopy.Patience(Environment.GetCommandLineArgs()))) {
            Lang.Use("");
            MessageBox.Show(Lang.Of("Project Gravel is already open."), "Project Gravel Mod Manager");
            return;
        }
        using (held)
        try { Core.Start(); Application.Run(new Window()); } catch (Exception e) { Problem.Note(e);
#if TEST
            Console.WriteLine(e);
#endif
            MessageBox.Show("The mod manager could not start.\n\n" + e.Message, "Project Gravel Mod Manager"); }
    }
}
