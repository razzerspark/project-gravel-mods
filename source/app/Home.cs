// Project Gravel Mod Manager, the dashboard: the first page, everything at a glance.
// Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using ProjectGravel;

// What the launch button says: click it, it is on its way, or the game is open
class LaunchState {
    public const string Ready = "ready", Starting = "starting", Late = "late", Open = "open"; public const int Patience = 60;      // seconds: Steam may have to wake up first
    DateTime pressed; bool waiting;
    public void Press(DateTime now) { pressed = now; waiting = true; }
    public void Clear() { waiting = false; }
    public string Now(bool running, DateTime now) {
        if (running) { waiting = false; return Open; } if (!waiting) return Ready;
        return now >= pressed && now - pressed < TimeSpan.FromSeconds(Patience) ? Starting : Late;
    }
}
partial class Window {
    string homeKey = ""; int homeBlocked, homeLimits; DateTime homeLog = DateTime.MinValue; int homeNo; SessionInfo homeOf; SessionReport homeReport; List<ActivityEvent> homeEvents = new List<ActivityEvent>();

    void HomeRead(bool all) {                             // what the page shows, read only when it changed
        var t = Core.LogTime(); if (t != homeLog || all) { homeLog = t; homeNo = Core.ThisGame().Count(x => !x.Got); }
        var s = Journal.Now ?? Journal.Sessions.OrderByDescending(x => x.StartUtc).FirstOrDefault(); string key = (s == null ? "" : s.Id) + " " + Journal.Changes;
        if (key != homeKey || all) {
            homeKey = key; homeOf = s; homeReport = null; homeEvents = new List<ActivityEvent>();
            if (s != null) { try { if (Journal.Now == s && Journal.Store != null) Journal.Store.Flush(); } catch { } if (Journal.Now != s) homeReport = Journal.Report(s); homeEvents = Journal.Events(s.Id).OrderByDescending(e => e.Utc).Take(40).ToList(); }
        }
        if (!all) return; homeBlocked = homeLimits = 0;
        try { if (Core.Installed("vehicle_whitelist") != "") homeBlocked = Core.Whitelist().Count(v => !v.Allowed); } catch { }
        try { if (Core.Installed("host_tools") != "") homeLimits = Core.Limits().Count; } catch { }
    }
    readonly LaunchState launch = new LaunchState();
    void Launch() { Safe(() => { if (running) throw new Oops("Dirt Town is already running."); if (launch.Now(false, DateTime.UtcNow) == LaunchState.Starting) return; if (Core.More()) Scan(); Core.Open("steam://rungameid/5275590"); launch.Press(DateTime.UtcNow); Look(true); }); }
    // yellow: click it. A green line that breathes: it was clicked, Steam is at work. Green: the game is open
    void LaunchButton(string id, float x, float y, float w, float h, float px, bool arrow) {
        if (!arrow) Less(ref y, ref h, ref px); string now = launch.Now(running, DateTime.UtcNow); bool can = !busy && Core.Game != ""; float middle = arrow ? x + w / 2 + 12 : x + w / 2;
        if (now == LaunchState.Ready || now == LaunchState.Late) {
            Box(x, y, w, h, arrow ? 13 : 9, !can ? Color.FromArgb(118, 92, 22) : Hot(id) ? Bright : Yellow, arrow ? White : (Color?)null, 2);
            if (arrow) using (var b = new SolidBrush(Dark)) g.FillPolygon(b, new[] { new PointF(x + 27, y + h / 2 - 10), new PointF(x + 40, y + h / 2), new PointF(x + 27, y + h / 2 + 10) });
            T("LAUNCH DIRT TOWN", head, px, Dark, middle, y + h / 2, 1, w - 40); if (can) Spot_(id, x, y, w, h, Launch); else Explain(id, x, y, w, h); return;
        }
        bool open = now == LaunchState.Open, bright = open || DateTime.UtcNow.Second % 2 == 0;
        Box(x, y, w, h, arrow ? 13 : 9, Color.FromArgb(20, 46, 26), bright ? Green : Color.FromArgb(120, Green), open ? 2 : bright ? 4 : 2.5f); Dot(x + (arrow ? 33 : 18), y + h / 2, Green);
        T(open ? "GAME RUNNING" : "STARTING...", head, px, White, middle, y + h / 2, 1, w - 40);
    }

    // ---- the window opens where and as big as it was left
    void Placed() {
        try {
            var s = Core.Set["window"].Split(','); if (s.Length != 4) return; int x = int.Parse(s[0]), y = int.Parse(s[1]), w = int.Parse(s[2]), h = int.Parse(s[3]); if (h < MinimumSize.Height) h = (int)(w * H / W); var at = new Rectangle(x, y, w, h); var area = Screen.FromRectangle(at).WorkingArea;
            if (w < MinimumSize.Width || w > area.Width || h > area.Height) return; var seen = Rectangle.Intersect(area, at); if (seen.Width < w / 2 || seen.Height < h / 2 || y < area.Top) return;
            StartPosition = FormStartPosition.Manual; Bounds = at;      // the fourth number is the height. Up to 3.6 the window had one shape, and 0 or 1 stood there
        } catch { }
    }
    void KeepPlace() { try { if (WindowState == FormWindowState.Minimized) return; var r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds; string s = r.X + "," + r.Y + "," + r.Width + "," + r.Height, full = WindowState == FormWindowState.Maximized ? "true" : "false"; if (Core.Set["window"] == s && Core.Set["maximised"] == full) return; Core.Set["window"] = s; Core.Set["maximised"] = full; Core.SaveSettings(); } catch { } }
}
