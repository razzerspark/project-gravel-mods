// Project Gravel Mod Manager, the dashboard: the first page, everything at a glance.
// Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using ProjectGravel;

partial class Window {
    string homeKey = ""; int homeBlocked, homeLimits; DateTime homeLog = DateTime.MinValue; int homeNo; SessionInfo homeOf; SessionReport homeReport; List<ActivityEvent> homeEvents = new List<ActivityEvent>();

    void HomeRead(bool all) {                             // what the page shows, read only when it changed
        var t = Core.LogTime(); if (t != homeLog || all) { homeLog = t; homeNo = Core.ThisGame().Count(x => !x.Got); }
        var s = Journal.Now ?? Journal.Sessions.OrderByDescending(x => x.StartUtc).FirstOrDefault(); string key = (s == null ? "" : s.Id) + " " + Journal.Changes;
        if (key != homeKey || all) {
            homeKey = key; homeOf = s; homeReport = null; homeEvents = new List<ActivityEvent>();
            if (s != null) { try { if (Journal.Now == s && Journal.Store != null) Journal.Store.Flush(); } catch { } if (Journal.Now != s) homeReport = Journal.Report(s); homeEvents = Journal.Events(s.Id).OrderByDescending(e => e.Utc).Take(7).ToList(); }
        }
        if (!all) return; homeBlocked = homeLimits = 0;
        try { if (Core.Installed("vehicle_whitelist") != "") homeBlocked = Core.Whitelist().Count(v => !v.Allowed); } catch { }
        try { if (Core.Installed("host_tools") != "") homeLimits = Core.Limits().Count; } catch { }
    }
    void Launch() { Safe(() => { if (running) throw new Oops("Dirt Town is already running."); if (Core.More()) Scan(); Core.Open("steam://rungameid/5275590"); }); }

    // ---- the window opens where and as big as it was left
    void Placed() {
        try {
            var s = Core.Set["window"].Split(','); if (s.Length != 4) return; int x = int.Parse(s[0]), y = int.Parse(s[1]), w = int.Parse(s[2]); int h = (int)(w * H / W); var at = new Rectangle(x, y, w, h); var area = Screen.FromRectangle(at).WorkingArea;
            if (w < MinimumSize.Width || w > area.Width || h > area.Height) return; var seen = Rectangle.Intersect(area, at); if (seen.Width < w / 2 || seen.Height < h / 2 || y < area.Top) return;
            StartPosition = FormStartPosition.Manual; Bounds = at;      // the fourth number said "maximised" up to 3.5.11 and no longer counts
        } catch { }
    }
    void KeepPlace() { try { if (WindowState == FormWindowState.Minimized) return; var r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds; string s = r.X + "," + r.Y + "," + r.Width + ",0"; if (Core.Set["window"] == s) return; Core.Set["window"] = s; Core.SaveSettings(); } catch { } }
}
