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
    string homeKey = "", homeRules = ""; DateTime homeLog = DateTime.MinValue; int homeNo; SessionInfo homeOf; SessionReport homeReport; List<ActivityEvent> homeEvents = new List<ActivityEvent>();

    void HomeRead(bool all) {                             // what the page shows, read only when it changed
        var t = Core.LogTime(); if (t != homeLog || all) { homeLog = t; homeNo = Core.ThisGame().Count(x => !x.Got); }
        var s = Journal.Now ?? Journal.Sessions.OrderByDescending(x => x.StartUtc).FirstOrDefault(); string key = (s == null ? "" : s.Id) + " " + Journal.Changes;
        if (key != homeKey || all) {
            homeKey = key; homeOf = s; homeReport = null; homeEvents = new List<ActivityEvent>();
            if (s != null) { try { if (Journal.Now == s && Journal.Store != null) Journal.Store.Flush(); } catch { } if (Journal.Now != s) homeReport = Journal.Report(s); homeEvents = Journal.Events(s.Id).OrderByDescending(e => e.Utc).Take(7).ToList(); }
        }
        if (!all) return; var l = new List<string>(); Func<string, int> n = k => { int v; return Core.Installed("host_tools") != "" && int.TryParse(Core.GetIni("host_tools", k) ?? "0", out v) ? v : 0; };
        int each = n("vehicles per player"), site = n("vehicles on the site"), mod = n("modded vehicles"), no = 0, kinds = 0; try { if (Core.Installed("vehicle_whitelist") != "") no = Core.Whitelist().Count(v => !v.Allowed); } catch { } try { if (Core.Installed("host_tools") != "") kinds = Core.Limits().Count; } catch { }
        if (each > 0) l.Add(each + " for each player"); if (site > 0) l.Add(site + " in all"); if (mod > 0) l.Add(mod + " modded"); if (kinds > 0) l.Add(kinds == 1 ? "1 vehicle limit" : kinds + " vehicle limits"); if (no > 0) l.Add(no == 1 ? "1 vehicle blocked" : no + " vehicles blocked"); if (Core.On(Core.Set["cleanup on"])) l.Add("cleanup on");
        homeRules = l.Count == 0 ? "No limits. Everybody can spawn anything." : string.Join(", ", l.ToArray());
    }
    void Launch() { Safe(() => { if (running) throw new Oops("Dirt Town is already running."); if (Core.More()) Scan(); Core.Open("steam://rungameid/5275590"); }); }

    void Tile(string id, int i, string icon, string value, string small, string label, string under, Color tone, Action a) {
        const float w = 309.5f, h = 118, y = 282; float x = 267 + i * (w + 16); bool h1 = Hot(id); Box(x, y, w, h, 16, h1 ? Faint : Panel_, h1 ? Yellow : Edge); Box(x + 18, y + 24, 70, 70, 10, Dark, Edge); Icon_(icon, x + 53, y + 59, icon == "truck" ? 58 : 38, tone);
        float e = T(value, bold, 34, White, x + 106, y + 38); if (small != "") T(small, text, 17, Grey, e + 8, y + 43); T(label, bold, 16.5f, White, x + 106, y + 70); N(under, text, 15.5f, tone == Orange || tone == Red ? tone : Grey, x + 106, y + 94, w - 120); Spot_(id, x, y, w, h, a);
    }

    void HomePage() {
        var l = game; bool have = Core.Installed("host_tools") != "", host = l != null && l.State == "hosting", alone = l != null && l.State == "alone", simple = Core.On(Core.Set["simple"]); Title("DASHBOARD", 1266); Solid("home dash", "OPEN LIVE DASHBOARD", 1290, 177, 263, 44, 17, () => { if (Core.Installed(Dash.ModId) == "") Go("dash"); else DashOpen(); });
        string say = busy || quiet ? status + (busy && progress > 0 ? ", " + progress + "%" : "") : Core.Game == "" ? "I could not find Dirt Town. Show me where it is in Settings." : host ? "Live. You are hosting " + Core.SiteName(true) + ", for " + For_(l.Seconds) + " so far." : alone ? "You are playing on your own." : l != null && l.State == "guest" ? "You are in somebody else's game. The rules count in a game you host." : status;
        bool wait = status.StartsWith("Restart") || status.StartsWith("The mods did not") || status.Contains("update") || status.Contains("changed"); Dot(275, 251, busy ? Orange : Core.Game == "" ? Red : host ? Green : wait ? Orange : running ? Yellow : Green); N(say, text, 18.5f, White, 291, 251, 1240);

        // four numbers
        int guests = host ? l.Players.Count(p => p.Place != 0) : 0, cars = l != null && l.State != "guest" ? l.Machines.Count : 0, used = cars == 0 ? 0 : l.Machines.Count(m => m.Driver >= 0), lying = cars == 0 ? 0 : l.Machines.Count(Lies), most = 20; int own; if (have && int.TryParse(Core.GetIni("host_tools", "vehicles on the site") ?? "", out own) && own > 0) most = Math.Min(20, own);
        var mine = Core.Book.Mods.Where(m => Core.Installed(m.Id) != "").ToList(); int old = Core.Old().Count + (Core.AppOld ? 1 : 0), ok = running ? mine.Count(m => now_.Loaded(m) && !now_.Refused(m)) : mine.Count; bool bad = running && !now_.Starting && ok < mine.Count; bool there = host || alone;
        Tile("t players", 0, "nav_people", there ? l.Players.Count.ToString() : "-", "", "Players here", !there ? "Nobody is hosting" : guests == 0 ? "Only you" : guests == 1 ? "You and 1 guest" : "You and " + guests + " guests", guests > 0 ? Green : Yellow, () => { fleet = false; Go(there ? "game" : "people"); });
        Tile("t cars", 1, "truck", there ? cars.ToString() : "-", there ? "of " + most : "", "Vehicles out", !there ? "No site is loaded" : lying > 0 ? lying == 1 ? "1 has rolled over" : lying + " have rolled over" : cars >= most ? "The site is full" : used + " being driven", there && (lying > 0 || cars >= most) ? Orange : Yellow, () => { fleet = there; Go("game"); });
        Tile("t blocked", 2, "lock", homeNo.ToString(), "", homeNo == 1 ? "Blocked attempt" : "Blocked attempts", running ? "In this game" : "In your last game", homeNo > 0 ? Red : Yellow, () => Go("live"));
        Tile("t mods", 3, "nav_mods", mine.Count == 0 ? "0" : ok.ToString(), mine.Count == 0 ? "" : "of " + mine.Count, running ? "Mods running" : "Mods installed", old > 0 ? old == 1 ? "1 update ready" : old + " updates ready" : mine.Count == 0 ? "Click to install them" : now_.Starting ? "Dirt Town is starting" : bad ? "Restart Dirt Town" : "Everything is fine", old > 0 || bad ? Orange : Yellow, () => Go("mods"));

        // who is here, or how the last session went
        const float top = 416, tall = 376; Box(267, top, 776, tall, 16, Panel_, Edge); Box(1059, top, 494, tall, 16, Panel_, Edge);
        if (!have) {
            T("SEE WHO IS IN YOUR GAME", head, 23, White, 288, top + 34); Words("Host Tools shows the players and vehicles of the game you host. It also has the lockdown, limits and spawn bans.", text, 17.5f, White, 288, top + 62, 700); var m = Core.Find("host_tools"); if (m != null) Solid("get host_tools", "INSTALL HOST TOOLS", 288, top + 128, 260, 46, 16, () => Do(new[] { m }), !busy);
        } else if (there) {
            T("WHO IS HERE", head, 23, White, 288, top + 34); Hollow("home game", "YOUR GAME", 877, top + 14, 145, 40, 15, () => { fleet = false; Go("game"); }); if (guests > 0 && !Older("1.5")) Hollow("home say", "MESSAGE", 742, top + 14, 125, 40, 15, () => Write(-1, "")); Rule(288, top + 66, 1022, top + 66, Edge); const float row = 51; int show = l.Players.Count <= 6 ? l.Players.Count : 5; var people = l.Players.OrderBy(z => z.Place).ToList();
            for (int i = 0; i < show; i++) {
                float y = top + 66 + row / 2 + i * row; var p = people[i]; var d = l.Machines.FirstOrDefault(z => z.Driver == p.Place); int his = l.Machines.Count(z => z.Owner == p.Place); if (i > 0) Rule(288, y - row / 2, 1022, y - row / 2, Edge);
                Dot(294, y, p.Place == 0 ? Yellow : Green); N(p.Name, bold, 18, White, 311, y, 215); N(d == null ? "On foot" : d.Name, text, 17, d == null ? Grey : White, 540, y, 195); T(his == 0 ? "None out" : his + " out", text, 17, his == 0 ? Grey : White, 750, y);
                if (p.Place == 0) T("Host", bold, 16, Yellow, 954, y, 1); else if (p.Steam != "") Mine("home person " + p.Steam, p.Steam, 886, y);
            }
            if (show < l.Players.Count) Link("home more", "and " + (l.Players.Count - show) + " more", 17, 311, top + 66 + row / 2 + show * row, () => { fleet = false; Go("game"); });
        } else if (homeOf == null || homeReport == null) {
            T("YOUR LAST SESSION", head, 23, White, 288, top + 34); Words("Nothing here yet. Host a game with this app open: this shows who is in it, and afterwards how it went.", text, 17.5f, Grey, 288, top + 64, 700);
        } else {
            var r = homeReport; T("YOUR LAST SESSION", head, 23, White, 288, top + 34); if (!simple) Hollow("home report", "FULL REPORT", 862, top + 14, 160, 40, 15, () => { picked = homeOf.Id; events = false; Go("history"); });
            N(homeOf.SiteName, bold, 20, White, 288, top + 78, 400); T(Day(homeOf.StartUtc), text, 17, Grey, 1022, top + 78, 2); var facts = new[] { new[] { Long(r.Length), "Length" }, new[] { r.UniquePlayers.ToString(), "Players" }, new[] { r.Spawned.ToString(), "Spawned" }, new[] { r.Blocked.ToString(), "Blocked" } };
            for (int i = 0; i < 4; i++) { float x = 288 + i * 186; Box(x, top + 102, 176, 84, 10, Dark, Edge); T(facts[i][0], bold, 24, i == 3 && r.Blocked > 0 ? Red : Yellow, x + 16, top + 134); T(facts[i][1], text, 16, Grey, x + 16, top + 164); }
            T("Most used", bold, 16, Grey, 288, top + 214); if (r.TopVehicles.Count == 0) T("Nothing", text, 17, Grey, 288, top + 248); for (int i = 0; i < r.TopVehicles.Count && i < 4; i++) { float y = top + 246 + i * 33; N(r.TopVehicles[i].Name, text, 17, White, 288, y, 600); T(r.TopVehicles[i].Count.ToString(), bold, 17, Yellow, 1022, y, 2); if (i < 3) Rule(288, y + 16.5f, 1022, y + 16.5f, Edge); }
        }

        // what happened last
        T("LATEST", head, 23, White, 1080, top + 34); if (!simple) Hollow("home all", "SHOW ALL", 1402, top + 14, 130, 40, 15, () => { events = true; shownFor = ""; Go("history"); }); Rule(1080, top + 66, 1532, top + 66, Edge);
        if (homeEvents.Count == 0) Words("Who joins, spawns or is blocked shows up here while you host.", text, 17, Grey, 1080, top + 80, 440);
        for (int i = 0; i < homeEvents.Count; i++) {
            const float row = 43.5f; float y = top + 66 + row / 2 + i * row; var e = homeEvents[i]; string w; if (!Words_.TryGetValue(e.Type, out w)) w = e.Type; bool failed = e.Type == "recovery" && e.Result == "failed"; if (failed) w = "Not helped"; if (i > 0) Rule(1080, y - row / 2, 1532, y - row / 2, Edge); T(e.Utc.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture), text, 16, Grey, 1080, y); T(w, bold, 16, failed ? Orange : Tone(e.Type), 1136, y);
            string what = e.Player == "" ? e.Vehicle != "" ? e.Vehicle : e.Reason : e.Vehicle == "" ? e.Player : e.Player + ", " + e.Vehicle; N(what, text, 16.5f, White, 1240, y, 290);
        }

        // Q and the rules, the lockdown, the game
        const float low = 808, deep = 112; Box(267, low, 560, deep, 16, Panel_, Edge); bool q = Core.Installed("zz_q_vehicle") != ""; var v = qList.FirstOrDefault(z => z.Id == qNow); Box(285, low + 21, 70, 70, 10, Dark, Edge); var pic = Pic("stock_" + qNow.ToLowerInvariant()) ?? Pic("truck"); Pic(pic, 320, low + 56, Math.Min(54f / pic.Width, 42f / pic.Height), q ? Yellow : Grey);
        T(q ? People.Groups.Any(z => People.OwnQ(z) != "") ? "Q gives, unless a group has its own" : "Q gives everybody" : "Q Vehicle is not installed", text, 16, Grey, 373, low + 29); N(!q ? "Q does what the game does" : v == null ? qNow : v.Name, bold, 20, White, 373, low + 56, 290); N(homeRules, text, 15.5f, Grey, 373, low + 84, 436); if (q) Hollow("home q", "CHANGE", 695, low + 16, 114, 40, 15, () => Go("pick"));
        bool hot = Hot("home lock"); Box(843, low, 330, deep, 16, !have ? Panel_ : locked ? hot ? Color.FromArgb(255, 118, 92) : Red : hot ? Faint : Panel_, !have ? Edge : locked ? White : Red, 2.4f); var c = !have ? Grey : locked ? Dark : White; Icon_("lock", 882, low + 41, 32, !have ? Grey : locked ? Dark : Red);
        T(locked ? "LOCKDOWN ON" : "LOCKDOWN", head, 24, c, 912, low + 41); N(!have ? "Needs Host Tools" : locked ? "Click to let everybody spawn again" : "Click to stop guests from spawning", text, 16, c, 866, low + 81, 290); if (have) Spot_("home lock", 843, low, 330, deep, () => Safe(() => { Core.Locked = !locked; Look(true); }));
        bool can = !busy && Core.Game != ""; string go = running ? "YOUR GAME" : "LAUNCH DIRT TOWN"; Box(1189, low, 364, deep, 18, !can ? Color.FromArgb(118, 92, 22) : Hot("home go") ? Bright : Yellow, White, 2); float gw = Wide(go, head, 24), gx = 1371 - gw / 2; using (var b = new SolidBrush(Dark)) g.FillPolygon(b, new[] { new PointF(gx - 16, low + 43), new PointF(gx + 1, low + 56), new PointF(gx - 16, low + 69) }); T(go, head, 24, Dark, gx + 13, low + 56);
        if (can) Spot_("home go", 1189, low, 364, deep, () => { if (running) Go("game"); else Launch(); });
    }

    // ---- the window opens where and as big as it was left
    void Placed() {
        try {
            var s = Core.Set["window"].Split(','); if (s.Length != 4) return; int x = int.Parse(s[0]), y = int.Parse(s[1]), w = int.Parse(s[2]); int h = (int)(w * H / W); var at = new Rectangle(x, y, w, h); var area = Screen.FromRectangle(at).WorkingArea;
            if (w < MinimumSize.Width || w > area.Width || h > area.Height) return; var seen = Rectangle.Intersect(area, at); if (seen.Width < w / 2 || seen.Height < h / 2 || y < area.Top) return;
            StartPosition = FormStartPosition.Manual; Bounds = at; if (s[3] == "1") Shown += (a, b) => Max();
        } catch { }
    }
    void KeepPlace() { try { if (WindowState == FormWindowState.Minimized) return; var r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds; string s = r.X + "," + r.Y + "," + r.Width + "," + (WindowState == FormWindowState.Maximized ? 1 : 0); if (Core.Set["window"] == s) return; Core.Set["window"] = s; Core.SaveSettings(); } catch { } }
}
