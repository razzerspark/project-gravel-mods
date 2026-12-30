// Project Gravel Mod Manager: how big everything is. The window can have any shape and fill any screen; here is also the small page where the
// size of everything, of the text and of the buttons is picked. Made by razzerspark.
using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Window {
    static float Buttons = .74f; static float Letters = 1;      // how much of its place a button takes, and how much bigger than normal the text is
    static readonly string[] SizeOf = { ".8", "1", "1.2", "1.5" }, SizeName = { "SMALL", "NORMAL", "LARGE", "FILL" };
    static readonly string[] TextOf = { "1", "1.07", "1.14" }, TextName = { "NORMAL", "LARGE", "LARGEST" };
    static readonly string[] ButtonOf = { ".74", ".87", "1" }, ButtonName = { "NORMAL", "LARGE", "LARGEST" };
    static float Sized(string what, float normal) { string s; float v; return Core.Set.TryGetValue(what, out s) && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v >= .5f && v <= 1.5f ? v : normal; }
    void Size_(string what, string to) { Core.Set[what] = to; if (draft != null) draft[what] = to; boxPx = inkPx = 0; try { Core.SaveSettings(); } catch { } Invalidate(); }
    void SizeStep(int by) { int i = Array.IndexOf(SizeOf, Core.Set["size"]); if (i < 0) i = 1; i = Math.Max(0, Math.Min(SizeOf.Length - 1, i + by)); Size_("size", SizeOf[i]); }

    // the small page behind the button with the letters
    void ScreenSizes() {
        if (finding) StopFind(); Question own = null; own = new Question { Title = "Size on your screen", Paint = q => {
            const float w = 820, h = 452; float x = W / 2 - w / 2, y = H / 2 - h / 2; Box(x, y, w, h, 20, Panel_, White, 2.4f); T(q.Title.ToUpperInvariant(), head, 28, White, x + 28, y + 31); Rule(x + 1, y + 60, x + w - 1, y + 60, Yellow, 2);
            T("Your changes show straight away.", text, 17.5f, Grey, x + 28, y + 88);
            Row("Everything", "size", SizeOf, SizeName, x + 28, y + 136, own); Row("Text", "text size", TextOf, TextName, x + 28, y + 206, own); Row("Buttons", "button size", ButtonOf, ButtonName, x + 28, y + 276, own);
            T("Or press Ctrl and + or - at any time.", text, 16.5f, Grey, x + 28, y + 340);
            Hollow("ask reset", "BACK TO NORMAL", x + 28, y + h - 74, 230, 54, 17, () => { Size_("size", "1"); Size_("text size", "1"); Size_("button size", ".74"); ask = own; });
            Hollow("ask full", WindowState == FormWindowState.Maximized ? "MAKE IT A WINDOW" : "FILL THE SCREEN", x + 272, y + h - 74, 250, 54, 17, () => { ask = own; Biggest(); });
            Solid("ask yes", "DONE", x + w - 198, y + h - 74, 170, 54, 18, () => { });
        } }; ask = own; Invalidate();
    }
    void Row(string t, string what, string[] of, string[] name, float x, float y, Question own) {
        T(t, bold, 20, White, x, y, 0, 180); float room = 570, w = (room - 8 * (of.Length - 1)) / of.Length; string now; Core.Set.TryGetValue(what, out now); if (Array.IndexOf(of, now) < 0) now = what == "size" ? "1" : of[0];
        for (int i = 0; i < of.Length; i++) { string to = of[i]; Tab("ask " + what + to, name[i], x + 194 + i * (w + 8), y - 25, w, 50, to == now, () => { Size_(what, to); ask = own; }); }
    }
    bool SizeKeys(Keys k) {
        var c = k & Keys.KeyCode; if (catching != "" || finding) return false;
        if ((k & Keys.Control) == 0 || (k & Keys.Alt) != 0) return false;
        if (c == Keys.Oemplus || c == Keys.Add) { SizeStep(1); return true; } if (c == Keys.OemMinus || c == Keys.Subtract) { SizeStep(-1); return true; } return false;
    }

    // ---- fills the screen it is on, and leaves the taskbar alone
    void Biggest() { WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; Invalidate(); }
    // A window that fills a second screen went out of sight up to 3.5.11: Windows was told the place of the first one. So the place is told
    // for the screen it is on, and looked at once more afterwards
    static void BiggestAt(IntPtr window, ref Message m) {
        var i = new Monitor_ { Size = Marshal.SizeOf(typeof(Monitor_)) }; if (!GetMonitorInfo(MonitorFromWindow(window, 2), ref i)) return;
        var b = (Largest)Marshal.PtrToStructure(m.LParam, typeof(Largest)); b.X = i.Work.L - i.All.L; b.Y = i.Work.T - i.All.T; b.W = i.Work.R - i.Work.L; b.H = i.Work.B - i.Work.T; Marshal.StructureToPtr(b, m.LParam, false);
    }
    void SeenToBe() {                                     // whatever happened: it is on a screen that exists
        if (IsDisposed || !IsHandleCreated || WindowState == FormWindowState.Minimized) return; var area = Screen.FromHandle(Handle).WorkingArea;
        if (WindowState == FormWindowState.Maximized) { if (Bounds != area) SetWindowPos(Handle, IntPtr.Zero, area.X, area.Y, area.Width, area.Height, 0x14); return; }
        var seen = Rectangle.Intersect(area, Bounds); if (seen.Width >= Math.Min(200, Width) && seen.Height >= Math.Min(120, Height) && Top >= area.Top - 4) return;
        int w = Math.Min(Width, area.Width), h = Math.Min(Height, area.Height); Bounds = new Rectangle(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
    }
    static void OwnPixels() {                             // sharp on every screen, also when two of them have a different scaling in Windows
        try { if (SetProcessDpiAwarenessContext((IntPtr)(-4))) return; } catch { } try { SetProcessDPIAware(); } catch { }
    }
    // 1 on an ordinary screen, 1.5 where Windows shows everything half as big again
    float Ordinary(Graphics on) { float dpi = 0; try { if (IsHandleCreated) dpi = GetDpiForWindow(Handle); } catch { } if (dpi < 48) dpi = on.DpiX; return Math.Max(.75f, Math.Min(4, dpi / 96)); }
    [DllImport("user32.dll")] static extern int GetDpiForWindow(IntPtr w);
    internal static void Sharp() { OwnPixels(); }
    [StructLayout(LayoutKind.Sequential)] struct Monitor_ { public int Size; public Box4 All, Work; public int Flags; }
    [StructLayout(LayoutKind.Sequential)] struct Largest { public int A, B, W, H, X, Y, C, D, E, F; }
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr w, int how);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref Monitor_ i);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, int how);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr c);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
}
