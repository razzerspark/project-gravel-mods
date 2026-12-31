// Project Gravel Mod Manager: the bar at the top, and the Dashboard, one page to scroll with everything at a glance.
// Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using ProjectGravel;

partial class Window {
    void Small(string id, string t, float x, float middle, float w, Action a, bool on = true, Color? line = null) { var was = g.Fix(x + w / 2, middle); Box(x, middle - 15, w, 30, 7, Hot(id) && on ? Faint : Dark, !on ? Edge : Hot(id) ? Yellow : line ?? Grey, 1.3f); T(t, head, 13.5f, on ? White : Grey, x + w / 2, middle, 1, w - 10); if (on) Spot_(id, x, middle - 15, w, 30, a); else Explain(id,x,middle-15,w,30); g.Transform = was; }
    void Part(string t, float x, float y, float w, float h) { Box(x, y, w, h, 12, Panel_, Edge, 1.3f); T(t, head, 17, White, x + 16, y + 22); Rule(x + 16, y + 42, x + w - 16, y + 42, Edge, 1.2f); }
    void Fact(string id, int i, float y, string icon, string value, string label, string under, Color tone, Action a) {
        const float w = 314, h = 62; float x = 256 + i * (w + 10); Box(x, y, w, h, 12, Hot(id) ? Faint : Panel_, Hot(id) ? Yellow : Edge, 1.3f); Icon_(icon, x + 34, y + 31, icon == "truck" ? 40 : 26, tone);
        float e = T(value, bold, 26, White, x + 66, y + 31); N(label, bold, 15.5f, White, e + 12, y + 21, x + w - e - 18); N(under, text, 14.5f, tone == Orange || tone == Red ? tone : Grey, e + 12, y + 42, x + w - e - 18); Spot_(id, x, y, w, h, a);
    }

    void Frame() {
        g.Bar_ = true;
        if (!Core.On(Core.Set["contrast"])) { var all = g.Clip; g.SetClip(new RectangleF(0, 0, W, 88)); g.DrawImage(Pic("header"), 700, -34, 290, 126); g.Clip = all; } if (intro == null) g.DrawImage(Pic("logo"), 18, 9, 216, 72);
        spots.Add(new Spot { Id = "drag", At = g.At(new RectangleF(0, 0, W, 88)), Drag = true });
        for (int i = 0; i < 3; i++) { string id = new[] { "min", "full", "close" }[i]; float x = 1453 + i * 44, cx = x + 22; Box(x, 0, 44, 34, 0, Hot(id) ? id == "close" ? Red : Faint : Dark, Edge, 1.3f); var c = Hot(id) ? White : Grey; if (i == 0) Rule(cx - 6, 17, cx + 6, 17, c, 1.8f); else if (i == 1) { if (WindowState == System.Windows.Forms.FormWindowState.Maximized) { Box(cx - 3, 11, 9, 9, 0, null, c, 1.5f); Box(cx - 6, 14, 9, 9, 0, Hot(id) ? Faint : Dark, c, 1.5f); } else Box(cx - 5, 12, 10, 10, 0, null, c, 1.5f); } else { Rule(cx - 5, 12, cx + 5, 22, c, 1.8f); Rule(cx + 5, 12, cx - 5, 22, c, 1.8f); } Spot_(id, x, 0, 44, 34, i == 0 ? (Action)(() => WindowState = System.Windows.Forms.FormWindowState.Minimized) : i == 1 ? (Action)Biggest : Close); }
        Dot(268, 45, Core.Game == "" ? Red : running ? Yellow : Green); T(Core.Game == "" ? "Dirt Town not found" : running ? "Dirt Town is running" : "Dirt Town found", bold, 16.5f, White, 284, 45); if (eightKnown) { Dot(490, 45, eight ? Green : Red); T(eight ? "8 player mod is open" : "8 player mod is closed", text, 16, White, 506, 45); }
        if (game != null && game.State == "hosting" || locked) { Box(1052, 27, 170, 36, 9, locked ? Red : Hot("lockdown") ? Faint : Panel_, Red, 1.5f); Icon_("lock", 1074, 45, 18, locked ? Dark : Red); T(locked ? "END LOCKDOWN" : "LOCKDOWN", head, 14.5f, locked ? Dark : White, 1092, 45, 0, 124); Spot_("lockdown", 1052, 27, 170, 36, () => Safe(() => { Core.Locked = !locked; Look(true); })); }
        Box(990,27,46,36,8,Hot("sizes")?Faint:Dark,Edge); { var whole=g.Fix(1013,45); float b_=T("A",bold,15,White,1001,47); T("A",bold,21,White,b_+1.5f,45); g.Transform=whole; } Spot_("sizes",990,27,46,36,ScreenSizes);
        Box(935,27,46,36,8,Hot("find global")?Faint:Dark,Edge);
        Icon_("search",958,45,19,White); Spot_("find global",935,27,46,36,StartFind);
        if (ready == "") Hollow("check", "CHECK FOR UPDATES", 1234, 22, 210, 46, 16, CheckAll, !busy); else { Solid("check", ready, 1234, 22, 210, 46, 16, CheckAll, !busy); Dot(1442, 29, Red); }
        g.Bar_ = false; using (var b = new SolidBrush(Panel_)) g.FillRectangle(b, 0, 89, 239, H - 129); Rule(0, 88, W, 88, Edge, 2); Rule(239, 89, 239, H - 40, Edge, 2);
        var was = g.Transform; g.TranslateTransform(0, -64); g.Side = true; SideMenu(true); g.Transform = was; g.TranslateTransform(0, -78); g.Side = true; SideMenu(false); g.Transform = was;
        if (game != null && game.State == "hosting" && Fleet.Pending.Count > 0) Solid("pending cleanup", "CLEANUP " + Math.Max(0, (int)Math.Ceiling((Fleet.Due - DateTime.UtcNow).TotalSeconds)) + " S", 745, 22, 180, 46, 16, () => Go("cleanup"));
        if (Core.Beta) { g.Bar_ = true; Box(792, 31, 62, 28, 7, Yellow, null); T("BETA", head, 13.5f, Dark, 823, 45, 1); } g.Bar_ = false;
    }

    void HomePage() {
        if (Side == "") { HomeFirst(); return; } if (Plays) { HomePlay(); return; } if (!FullHome) { HomeHost(); return; }
        var l = game; bool have = Core.Installed("host_tools") != "", host = l != null && l.State == "hosting", there = host || l != null && l.State == "alone"; int guests = host ? l.Players.Count(p => p.Place != 0) : 0;
        var s1 = g.Fix(256, 115); { var s2 = g.Transform; g.TranslateTransform(256, 104); g.ScaleTransform(.7f, .7f); Slashes(0, 0); g.Transform = s2; } float e = g.Page(T("HOME", head, 27, White, 300, 115), 115); g.Transform = s1;
        bool wait = status.StartsWith("Restart") || status.StartsWith("The mods did not") || status.Contains("update") || status.Contains("changed"), simple = Core.On(Core.Set["simple"]); string say = busy || quiet ? status + (busy && progress > 0 ? ", " + progress + "%" : "") : Core.Game == "" ? "I could not find Dirt Town. Show me where it is in Settings." : l != null && l.Paused ? "The game is paused. This is how it was a moment ago." : host ? Core.SiteName(true) + ".  " + Lang.Of("Hosting for " + For_(l.Seconds)) : there ? "You are playing on your own." : l != null && l.State == "guest" ? "You are in somebody else's game. The rules count in a game you host." : status; Dot(e + 26, 116, busy ? Orange : Core.Game == "" ? Red : host ? Green : wait ? Orange : running ? Yellow : Green); N(say, text, 17, White, e + 40, 116, 960 - e); if (e + 40 + Wide(Lang.Of(say), text, 17) < 800) PointlessButton(812, 116, 200); SideSwitch(1137, 92); Link("home easy", "Simple Home", 15.5f, 1030, 116, () => Set_("full home", "false"));
// the three things people come here for: big, at the same place, and each says how it stands
        LaunchButton("home go", 256, 140, 422, 48, 19, true);
        bool dash = Core.Installed(Dash.ModId) != ""; Big("home dash", "nav_dash", "LIVE DASH", dash ? "Phone, iPad or this PC" : "Not installed", 688, 140, Grey, Edge, () => { if (dash) DashWhere(); else Go("dash"); });
        string how; Color tone; bool join = CrewShort(out how, out tone); Big("home crew", "$", "PLAYERS", how, 1120, 140, tone, tone == Grey ? Edge : tone, () => CrewOpen(join));

        const float top = 196; float view = 666 * sheet.KY, room = 1286 * sheet.KX, left = sheet.X(256, false); var clip = g.Clip; int before = spots.Count; var inside = new RectangleF(250, top, 1306, 666); g.SetClip(inside); float y = top + 2 - Off("home");
        // a wide window has two columns: who and what is out on the left, everything else on the right. at_: what stood from x on, w wide, goes there
        bool two = room >= 2050; float main = two ? Math.Max(1286, room * .58f) : room, side = room - main - 10; var sheet_ = g.Transform; Action<float, float, float, float> at_ = (x, w, vx, vw) => { g.Transform = sheet_; g.Part(x, w, left + vx, vw, top); }; at_(256, 1286, 0, room);
        var mine = Core.Book.Mods.Where(m => Core.Installed(m.Id) != "").ToList(); int old = Core.Old().Count + (Core.AppOld ? 1 : 0), ok = running ? mine.Count(m => now_.Loaded(m) && !now_.Refused(m)) : mine.Count, cars = there ? l.Machines.Count : 0, lying = there ? l.Machines.Count(Lies) : 0, most = 20; int own; if (have && int.TryParse(Core.GetIni("host_tools", "vehicles on the site") ?? "", out own) && own > 0) most = Math.Min(20, own);
        Fact("t players", 0, y, "nav_people", there ? l.Players.Count.ToString() : "-", "Players here", !there ? "Nobody is hosting" : guests == 0 ? "Only you" : guests == 1 ? "You and 1 guest" : "You and " + guests + " guests", guests > 0 ? Green : Yellow, () => Go(there ? "here" : "people"));
        Fact("t cars", 1, y, "truck", there ? cars + "/" + most : "-", "Vehicles out", !there ? "No site is loaded" : lying > 0 ? lying == 1 ? "1 has rolled over" : lying + " have rolled over" : cars >= most ? "The site is full" : l.Machines.Count(m => m.Driver >= 0) + " being driven", lying > 0 || there && cars >= most ? Orange : Yellow, () => Go("fleet"));
        Fact("t blocked", 2, y, "lock", homeNo.ToString(), homeNo == 1 ? "Blocked attempt" : "Blocked attempts", running ? "In this game" : "In your last game", homeNo > 0 ? Red : Yellow, () => Go("live"));
        Fact("t mods", 3, y, "nav_mods", ok + "/" + mine.Count, running ? "Mods running" : "Mods installed", old > 0 ? old == 1 ? "1 update ready" : old + " updates ready" : ok < mine.Count ? "Restart Dirt Town" : "Everything is fine", old > 0 || ok < mine.Count ? Orange : Yellow, () => Go("mods"));

        // the buttons one needs most, in one row
        y += 70; Box(256, y, 1286, 48, 12, Panel_, Edge, 1.3f); float m1 = y + 24; T("Limit per player", bold, 15.5f, White, 274, m1, 0, 120); { int n; if (!int.TryParse(Core.GetIni("host_tools", Most[0][0]), out n) || n <= 0) n = -1; Small("home less", "-", 400, m1, 32, () => Rule_(Most[0][0], Math.Max(0, n <= 1 ? 0 : n - 1).ToString()), n > 0); T(n < 0 ? "No limit" : n.ToString(), bold, 16, n < 0 ? Grey : Yellow, 470, m1, 1); Small("home plus", "+", 508, m1, 32, () => Rule_(Most[0][0], (n < 0 ? 1 : n + 1).ToString())); }
        var q = qList.FirstOrDefault(z => z.Id == qNow); float e2 = T("Default Q", bold, 15.5f, White, 572, m1) + 12; N(q == null ? qNow : q.Name, bold, 16, Yellow, e2, m1, 800 - e2); Small("home q", "CHANGE", 812, m1, 84, () => Tool("pick"));
        Small("home say", "MESSAGE ALL", 928, m1, 126, () => Write(-1, ""), guests > 0 && !Older("1.5")); Small("home zone", "NEW ZONE HERE", 1064, m1, 144, NewZone, host && !Older("1.3")); Small("home presets", "PRESETS", 1218, m1, 92, () => Go("presets")); Small("home paint", "SITE PAINT", 1320, m1, 108, () => Go("paint")); Small("home clean", "CLEANUP", 1438, m1, 92, () => Go("cleanup"));

        // who is here, what happened last
        y += 58; const float row = 34; var people = there && have ? l.Players.OrderBy(z => z.Place).ToList() : new List<Core.Player>(); int lines = Math.Max(5, Math.Max(people.Count, Math.Min(7, homeEvents.Count))); float tall = 42 + lines * row + 8; float under = y; if (two) at_(256, 780, 0, main);
        if (!have) {
            Part("SEE WHO IS IN YOUR GAME", 256, y, 780, tall); Words("Host Tools shows the players and vehicles of the game you host. It also has the lockdown, limits and spawn bans.", text, 16, White, 272, y + 56, 740); var m = Core.Find("host_tools"); if (m != null) Solid("get host_tools", "INSTALL HOST TOOLS", 272, y + 112, 230, 44, 15, () => Do(new[] { m }), !busy);
        } else if (!there) {
            tall = 198; if (!two) lines = 4; Part("YOUR LAST SESSION", 256, y, 780, tall);
            if (homeOf == null || homeReport == null) Words("Nothing here yet. Host a game with this app open: this shows who is in it, and afterwards how it went.", text, 16, Grey, 272, y + 56, 740);
            else {
                var r = homeReport; if (!simple) Small("home report", "FULL REPORT", 906, y + 22, 114, () => { picked = homeOf.Id; Go("history"); }); N(homeOf.SiteName, bold, 17, White, 272, y + 62, 300); T(Day(homeOf.StartUtc), text, 15.5f, Grey, 1020, y + 62, 2);
                string[][] facts = { new[] { Long(r.Length), "Length" }, new[] { r.UniquePlayers.ToString(), "Players" }, new[] { r.Spawned.ToString(), "Spawned" }, new[] { r.Blocked.ToString(), "Blocked" } }; for (int i = 0; i < 4; i++) { float x = 272 + i * 188; Box(x, y + 80, 184, 58, 8, Dark, Edge, 1.2f); T(facts[i][0], bold, 20, i == 3 && r.Blocked > 0 ? Red : Yellow, x + 14, y + 100); T(facts[i][1], text, 14.5f, Grey, x + 14, y + 123); }
                T("Most used", bold, 15, Grey, 272, y + 158); if (r.TopVehicles.Count == 0) T("Nothing", text, 15.5f, Grey, 272, y + 184); for (int i = 0; i < r.TopVehicles.Count && i < 3; i++) { float x = 272 + i * 250; N(r.TopVehicles[i].Name, text, 15.5f, White, x, y + 184, 190); T(r.TopVehicles[i].Count.ToString(), bold, 15.5f, Yellow, x + 226, y + 184, 2); }
            }
        } else {
            Part("WHO IS HERE", 256, y, 780, tall); Small("home game", "ALL PLAYERS", 906, y + 22, 114, () => Go("people"));
            for (int i = 0; i < people.Count; i++) {
                float a = y + 42 + row / 2 + i * row; var p = people[i]; var d = l.Machines.FirstOrDefault(z => z.Driver == p.Place); int his = l.Machines.Count(z => z.Owner == p.Place); if (i > 0) Rule(272, a - row / 2, 1020, a - row / 2, Edge, 1); Dot(279, a, p.Place == 0 ? Yellow : Green); N(p.Name, bold, 16, White, 294, a, 210); N(d == null ? "On foot" : d.Name, text, 15.5f, d == null ? Grey : White, 516, a, 190); T(his == 0 ? "None out" : his + " out", text, 15.5f, his == 0 ? Grey : White, 716, a); T(For_(p.Here), text, 15.5f, Grey, 806, a);
                if (p.Place == 0) T("Host", bold, 15, Yellow, 975, a, 1); else if (p.Steam != "") { string k = p.Steam; bool no = People.Ban(k) != null; Small("home person " + k, no ? "STOPPED" : "MANAGE", 930, a, 90, () => { Go("person"); who = k; }, true, no ? Red : (Color?)null); }
            }
        }
        float who_ = tall, was_ = y; string site = there ? Core.SiteName() : ""; var zones = Places.All.OrderByDescending(p => p.Site == site).ThenBy(p => p.Name).ToList(); int most3 = Math.Max(7, Math.Min(10, Math.Max(zones.Count, mine.Count))); const float line = 28; float tall3 = 42 + most3 * line + 8;
        if (two) { at_(1046, 496, main + 10, side); lines = Math.Max(5, (int)((view - 4 - (under - top + Off("home")) - 2 * (tall3 + 10) - 50) / row)); tall = 42 + lines * row + 8; }
        Part("LATEST", 1046, y, 496, tall); if (!simple) Small("home all", "SHOW ALL", 1434, y + 22, 92, () => Go("events")); if (homeEvents.Count == 0) T("Who joins, spawns or is blocked shows up here.", text, 15.5f, Grey, 1062, y + 42 + row / 2);
        for (int i = 0; i < homeEvents.Count && i < lines; i++) { float a = y + 42 + row / 2 + i * row; var v = homeEvents[i]; string w; if (!Words_.TryGetValue(v.Type, out w)) w = v.Type; if (i > 0) Rule(1062, a - row / 2, 1526, a - row / 2, Edge, 1); T(v.Utc.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture), text, 14.5f, Grey, 1062, a); T(w, bold, 15, Tone(v.Type), 1112, a); N(v.Player == "" ? v.Vehicle != "" ? v.Vehicle : v.Reason : v.Vehicle == "" ? v.Player : v.Player + ", " + v.Vehicle, text, 15, White, 1216, a, 312); }

        // the vehicles
        float right = y + tall + 10; if (two) { at_(256, 1286, 0, main); y = was_; tall = who_; }
        if (there) {
        y += tall + 10; var all = l.Machines.OrderByDescending(Lies).ThenBy(z => z.Number).ToList(); int fits = Math.Max(5, (int)((view - 8 - (y - top + Off("home")) - 78 - (two ? 0 : tall3 + 16)) / row)), hidden_ = all.Count > fits + 1 ? all.Count - fits : 0; if (hidden_ > 0) all = all.Take(fits).ToList(); tall = 42 + 28 + Math.Max(1, all.Count) * row + 8; Part("VEHICLES OUT", 256, y, 1286, tall); Small("home fleet", hidden_ > 0 ? "SHOW ALL " + l.Machines.Count : "ALL ABOUT THEM", 1384, y + 22, 142, () => Go("fleet")); float hd = y + 57; { string[] h = { "No.", "Vehicle", "Owner", "Driver", "Status", "Out for" }; float[] at = { 272, 350, 580, 750, 920, 1050 }; for (int i = 0; i < h.Length; i++) T(h[i], bold, 14, Grey, at[i], hd); } if (all.Count == 0) T("No vehicles yet.", text, 15.5f, Grey, 272, y + 70 + row / 2);
        Func<int, string> name = p => { var z = p < 0 ? null : l.Players.FirstOrDefault(o => o.Place == p); return p < 0 ? "Nobody" : z == null ? "Player " + p : z.Name; }; var kept = Core.Kept(l); var kinds = Core.KeptKinds(); bool allMine = Core.On(Core.GetIni("host_tools", "protect my vehicles") ?? "false");
        for (int i = 0; i < all.Count; i++) {
            float a = y + 70 + row / 2 + i * row; var v = all[i]; bool lies = Lies(v), safe = kept.Contains(v.Serial) || allMine && v.Owner == 0 || Fleet.ByKind(v, kinds); string no = Fleet.No(v.Serial); Rule(272, a - row / 2, 1526, a - row / 2, Edge, 1); T(no == "" ? "-" : no, bold, 15, Yellow, 272, a); N(v.Name, bold, 15.5f, White, 350, a, 220); N(name(v.Owner), text, 15.5f, v.Owner < 0 ? Grey : White, 580, a, 160); N(v.Driver < 0 ? "-" : name(v.Driver), text, 15.5f, v.Driver < 0 ? Grey : White, 750, a, 160);
            T(lies ? v.Up < -50 ? "On its roof" : "On its side" : v.State == "used" ? "In use" : v.State == "moving" ? "Moving" : "Idle " + (v.Idle >= 3600 ? v.Idle / 3600 + " h" : For_(v.Idle)), bold, 15, lies ? Red : v.State == "used" ? Green : v.State == "moving" ? Orange : White, 920, a, 0, 124); T(For_(v.Out), text, 15.5f, Grey, 1050, a);
            if (safe) T("Protected", text, 15, Yellow, 1484, a, 1); else if (v.Stays == "" && !Older("1.3")) Small("back " + v.Serial, "SEND BACK", 1430, a, 96, () => Ask("Send it back?", Lang.Fill("{0} goes back to the yard. Its load may be lost.", (no == "" ? "" : no + ", ") + v.Name), "SEND BACK", () => Safe(() => { Fleet.SendBack(l, new[] { v.Serial }); Say(Lang.Fill("Sending back {0}", v.Name)); }))); if (v.State != "used" && (v.Stays == "" || safe) && !Older("1.5")) Small("help " + v.Serial, "HELP IT", 1336, a, 84, () => Help(v, no), true, lies ? Red : (Color?)null);
        }
        }

        // zones, rules and mods
        y += tall + 10; float end = y; tall = tall3; const float third = 422; if (two) { y = right; at_(256, 854, main + 10, side); }
        Part("ZONES", 256, y, third, tall); Small("home zones", "OPEN", 594, y + 22, 68, () => Go("zones")); if (zones.Count == 0) T("No zones yet.", text, 15.5f, Grey, 272, y + 42 + line / 2);
        for (int i = 0; i < zones.Count && i < most3; i++) { float a = y + 42 + line / 2 + i * line; var p = zones[i]; if (i > 0) Rule(272, a - line / 2, 662, a - line / 2, Edge, 1); N(p.Name, bold, 15.5f, p.On ? White : Grey, 272, a, 180); T(p.Free ? "Anything" : p.Light ? "Light only" : "Nothing", text, 15, p.Free ? Green : p.Light ? Orange : Red, 468, a); Toggle2("on zone " + i, p.On, 620, a, () => Safe(() => { p.On = !p.On; Places.Save(); Look(true); })); }
        float x2 = 256 + third + 10; Part("RULES", x2, y, third, tall); Small("home rules", "OPEN", x2 + 338, y + 22, 68, () => Go("rules")); { Func<string, string> n = k => { int v; return int.TryParse(Core.GetIni("host_tools", k) ?? "0", out v) && v > 0 ? v.ToString() : "No limit"; }; string[] a1 = { "For each player", "For the whole site", "Modded vehicles", "Vehicles with a limit", "Blocked vehicles", "Cleanup" }, b1 = { n("vehicles per player"), n("vehicles on the site"), n("modded vehicles"), homeLimits.ToString(), homeBlocked.ToString(), Core.On(Core.Set["cleanup on"]) ? "On" : "Off" }; for (int i = 0; i < 6; i++) { float a = y + 42 + line / 2 + i * line; if (i > 0) Rule(x2 + 16, a - line / 2, x2 + third - 16, a - line / 2, Edge, 1); T(a1[i], text, 15.5f, White, x2 + 16, a); T(b1[i], bold, 15.5f, b1[i] == "No limit" || b1[i] == "Off" || b1[i] == "0" ? Grey : Yellow, x2 + third - 16, a, 2); } }
        float x3 = x2 + third + 10; if (two) { y += tall + 10; at_(x3, third, main + 10, side); } Part("MODS", x3, y, third, tall); Small("home mods", "OPEN", x3 + 338, y + 22, 68, () => Go("mods")); for (int i = 0; i < mine.Count && i < most3; i++) { float a = y + 42 + line / 2 + i * line; var m = mine[i]; bool fine = !running || now_.Loaded(m) && !now_.Refused(m); if (i > 0) Rule(x3 + 16, a - line / 2, x3 + third - 16, a - line / 2, Edge, 1); Dot(x3 + 23, a, fine ? Green : Orange); N(m.Name, bold, 15.5f, White, x3 + 38, a, 230); T(Core.Outdated(m) ? "Update ready" : "v" + Core.Installed(m.Id), text, 15, Core.Outdated(m) ? Orange : Grey, x3 + third - 16, a, 2); }

        y = Math.Max(y + tall + 6, two ? end - 4 : 0); float full = y + Off("home") - top; g.Transform = sheet_; Keep(before, inside); g.Clip = clip; Bar("home", 1562, top, 666, full, view);
    }
    // one of the three big buttons: what it opens, and how that stands
    void Big(string id, string icon, string t, string how, float x, float y, Color tone, Color line, Action a) {
        const float w = 422, h = 48; bool hot = Hot(id); Box(x, y, w, h, 13, hot ? Faint : Panel_, hot ? Yellow : line, 2); Sign(icon, x + 30, y + 24, 25, hot ? Yellow : White);
        float e = T(t, head, 19, White, x + 54, y + 24, 0, 190); T(how, bold, 15.5f, tone, x + w - 20, y + 24, 2, x + w - 34 - e); Spot_(id, x, y, w, h, a);
    }
    // Crew Sync in two or three words. True: one click asks the host to let you in
    bool CrewShort(out string how, out Color tone) {
        tone = Grey; if (Core.Installed(Crew.ModId) == "") { how = "Not installed"; return false; }
        if (Crew.Role == "guest") {
            if (!Crew.Join) { how = "Get paid"; tone = Yellow; return false; }
            how = Crew.Synced ? Wages.Yes && Wages.Now() != null ? "Getting paid" : "Synced with the host" : Crew.Link == "waiting" ? "Waiting for the host" : "Not there yet"; tone = Crew.Synced ? Green : Orange; return false;
        }
        if (!Crew.Set.Share) { how = "Off"; return false; }
        if (running && !Crew.Alive) { how = "Restart Dirt Town"; tone = Orange; return false; }
        var l = Crew.Guests(game); int ask = l.Count(x => x.On && x.State == "wait"), see = l.Count(x => x.On && x.State == "yes");
        if (ask > 0) { how = Lang.Fill(ask == 1 ? "{0} guest wants in" : "{0} guests want in", ask); tone = Yellow; } else { int paid = !Wages.Set.On || !Wages.Ready ? 0 : l.Count(x => { var w = Wages.LineOf(x.Steam); return x.On && x.State == "yes" && w != null && w.Wish && Wages.MuchOf(x.Steam) > 0; }); how = Wages.Set.On && !Wages.Ready && Wages.Purse != null ? "One question for you" : paid > 0 ? Lang.Fill(paid == 1 ? "Paying {0} player" : "Paying {0} players", paid) : see == 0 ? "On" : Lang.Fill(see == 1 ? "{0} guest synced" : "{0} guests synced", see); tone = Wages.Set.On && !Wages.Ready && Wages.Purse != null ? Yellow : Green; }
        return false;
    }
    void Toggle2(string id, bool on, float x, float middle, Action a) { var was = g.Fix(x + 21, middle); Box(x, middle - 11, 42, 22, 6, on ? Hot(id) ? Bright : Yellow : Hot(id) ? Grey : Edge, null); using (var b = new SolidBrush(Dark)) g.FillRectangle(b, on ? x + 23 : x + 4, middle - 7, 15, 15); Spot_(id, x - 4, middle - 15, 50, 30, a); g.Transform = was; }
}
