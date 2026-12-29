// Project Gravel Mod Manager: the bar at the top, and the Dashboard, one page to scroll with everything at a glance.
// Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using ProjectGravel;

partial class Window {
    void Small(string id, string t, float x, float middle, float w, Action a, bool on = true, Color? line = null) { Box(x, middle - 15, w, 30, 7, Hot(id) && on ? Faint : Dark, !on ? Edge : Hot(id) ? Yellow : line ?? Grey, 1.3f); T(t, head, 13.5f, on ? White : Grey, x + w / 2, middle, 1, w - 10); if (on) Spot_(id, x, middle - 15, w, 30, a); else Explain(id,x,middle-15,w,30); }
    void Part(string t, float x, float y, float w, float h) { Box(x, y, w, h, 12, Panel_, Edge, 1.3f); T(t, head, 17, White, x + 16, y + 22); Rule(x + 16, y + 42, x + w - 16, y + 42, Edge, 1.2f); }
    void Fact(string id, int i, float y, string icon, string value, string label, string under, Color tone, Action a) {
        const float w = 314, h = 62; float x = 256 + i * (w + 10); Box(x, y, w, h, 12, Hot(id) ? Faint : Panel_, Hot(id) ? Yellow : Edge, 1.3f); Icon_(icon, x + 34, y + 31, icon == "truck" ? 40 : 26, tone);
        float e = T(value, bold, 26, White, x + 66, y + 31); N(label, bold, 15.5f, White, e + 12, y + 21, x + w - e - 18); N(under, text, 14.5f, tone == Orange || tone == Red ? tone : Grey, e + 12, y + 42, x + w - e - 18); Spot_(id, x, y, w, h, a);
    }

    void Frame() {
        if (!Core.On(Core.Set["contrast"])) g.DrawImage(Pic("header"), 700, -34, 290, 126); if (intro == null) g.DrawImage(Pic("logo"), 18, 9, 216, 72);
        spots.Add(new Spot { Id = "drag", At = new RectangleF(0, 0, W, 88), Drag = true });
        for (int i = 0; i < 2; i++) { string id = new[] { "min", "close" }[i]; float x = 1497 + i * 44, cx = x + 22; Box(x, 0, 44, 34, 0, Hot(id) ? id == "close" ? Red : Faint : Dark, Edge, 1.3f); var c = Hot(id) ? White : Grey; if (i == 0) Rule(cx - 6, 17, cx + 6, 17, c, 1.8f); else { Rule(cx - 5, 12, cx + 5, 22, c, 1.8f); Rule(cx + 5, 12, cx - 5, 22, c, 1.8f); } Spot_(id, x, 0, 44, 34, i == 0 ? (Action)(() => WindowState = System.Windows.Forms.FormWindowState.Minimized) : Close); }
        Dot(268, 45, Core.Game == "" ? Red : running ? Yellow : Green); T(Core.Game == "" ? "Dirt Town not found" : running ? "Dirt Town is running" : "Dirt Town found", bold, 16.5f, White, 284, 45); if (eightKnown) { Dot(490, 45, eight ? Green : Red); T(eight ? "8 player mod is open" : "8 player mod is closed", text, 16, White, 506, 45); }
        if (game != null && game.State == "hosting" || locked) { Box(1052, 27, 170, 36, 9, locked ? Red : Hot("lockdown") ? Faint : Panel_, Red, 1.5f); Icon_("lock", 1074, 45, 18, locked ? Dark : Red); T(locked ? "END LOCKDOWN" : "LOCKDOWN", head, 14.5f, locked ? Dark : White, 1092, 45, 0, 124); Spot_("lockdown", 1052, 27, 170, 36, () => Safe(() => { Core.Locked = !locked; Look(true); })); }
        Box(990,27,46,36,8,Hot("find global")?Faint:Dark,Edge);
        Icon_("search",1013,45,19,White); Spot_("find global",990,27,46,36,StartFind);
        if (ready == "") Hollow("check", "CHECK FOR UPDATES", 1234, 22, 210, 46, 16, CheckAll, !busy); else { Solid("check", ready, 1234, 22, 210, 46, 16, CheckAll, !busy); Dot(1442, 29, Red); }
        using (var b = new SolidBrush(Panel_)) g.FillRectangle(b, 0, 89, 239, H - 129); Rule(0, 88, W, 88, Edge, 2); Rule(239, 89, 239, H - 40, Edge, 2);
        var was = g.Transform; int before = spots.Count; g.TranslateTransform(0, -64); SideMenu(true); g.Transform = was; for (int i = before; i < spots.Count; i++) { var r = spots[i].At; r.Y -= 64; spots[i].At = r; } before = spots.Count; g.TranslateTransform(0, -78); SideMenu(false); g.Transform = was; for (int i = before; i < spots.Count; i++) { var r = spots[i].At; r.Y -= 78; spots[i].At = r; }
        if (game != null && game.State == "hosting" && Fleet.Pending.Count > 0) Solid("pending cleanup", "CLEANUP " + Math.Max(0, (int)Math.Ceiling((Fleet.Due - DateTime.UtcNow).TotalSeconds)) + " S", 870, 22, 170, 46, 16, () => Go("cleanup"));
        if (Core.Beta) { Box(792, 31, 62, 28, 7, Yellow, null); T("BETA", head, 13.5f, Dark, 823, 45, 1); }
    }

    void HomePage() {
        var l = game; bool have = Core.Installed("host_tools") != "", host = l != null && l.State == "hosting", there = host || l != null && l.State == "alone"; int guests = host ? l.Players.Count(p => p.Place != 0) : 0;
        var s1 = g.Transform; g.TranslateTransform(256, 104); g.ScaleTransform(.7f, .7f); Slashes(0, 0); g.Transform = s1; float e = T("DASHBOARD", head, 27, White, 300, 115);
        bool wait = status.StartsWith("Restart") || status.StartsWith("The mods did not") || status.Contains("update") || status.Contains("changed"), simple = Core.On(Core.Set["simple"]); string say = busy || quiet ? status + (busy && progress > 0 ? ", " + progress + "%" : "") : Core.Game == "" ? "I could not find Dirt Town. Show me where it is in Settings." : l != null && l.Paused ? "The game is paused. This is how it was a moment ago." : host ? Core.SiteName(true) + ".  " + Lang.Of("Hosting for " + For_(l.Seconds)) : there ? "You are playing on your own." : l != null && l.State == "guest" ? "You are in somebody else's game. The rules count in a game you host." : status; Dot(e + 26, 116, busy ? Orange : Core.Game == "" ? Red : host ? Green : wait ? Orange : running ? Yellow : Green); N(say, text, 17, White, e + 40, 116, 1500 - e);
// the three things people come here for: big, at the same place, and each says how it stands
        LaunchButton("home go", 256, 140, 422, 48, 19, true);
        bool dash = Core.Installed(Dash.ModId) != ""; Big("home dash", "nav_dash", "LIVE DASH", dash ? "Opens in your browser" : "Not installed", 688, Grey, Edge, () => { if (dash) DashOpen(); else Go("dash"); });
        string how; Color tone; bool join = CrewShort(out how, out tone); Big("home crew", "nav_people", "CREW SYNC", how, 1120, tone, tone == Grey ? Edge : tone, () => CrewOpen(join));

        float top = 196, view = Core.Coffee == "" ? 666 : 618; var clip = g.Clip; int before = spots.Count; var inside = new RectangleF(250, top, 1306, view); g.SetClip(inside); float y = top + 2 - Off("home");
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
        y += 58; const float row = 34; var people = there && have ? l.Players.OrderBy(z => z.Place).ToList() : new List<Core.Player>(); int lines = Math.Max(5, Math.Max(people.Count, Math.Min(7, homeEvents.Count))); float tall = 42 + lines * row + 8;
        if (!have) {
            Part("SEE WHO IS IN YOUR GAME", 256, y, 780, tall); Words("Host Tools shows the players and vehicles of the game you host. It also has the lockdown, limits and spawn bans.", text, 16, White, 272, y + 56, 740); var m = Core.Find("host_tools"); if (m != null) Solid("get host_tools", "INSTALL HOST TOOLS", 272, y + 112, 230, 44, 15, () => Do(new[] { m }), !busy);
        } else if (!there) {
            tall = 198; lines = 4; Part("YOUR LAST SESSION", 256, y, 780, tall);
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
        Part("LATEST", 1046, y, 496, tall); if (!simple) Small("home all", "SHOW ALL", 1434, y + 22, 92, () => Go("events")); if (homeEvents.Count == 0) T("Who joins, spawns or is blocked shows up here.", text, 15.5f, Grey, 1062, y + 42 + row / 2);
        for (int i = 0; i < homeEvents.Count && i < lines; i++) { float a = y + 42 + row / 2 + i * row; var v = homeEvents[i]; string w; if (!Words_.TryGetValue(v.Type, out w)) w = v.Type; if (i > 0) Rule(1062, a - row / 2, 1526, a - row / 2, Edge, 1); T(v.Utc.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture), text, 14.5f, Grey, 1062, a); T(w, bold, 15, Tone(v.Type), 1112, a); N(v.Player == "" ? v.Vehicle != "" ? v.Vehicle : v.Reason : v.Vehicle == "" ? v.Player : v.Player + ", " + v.Vehicle, text, 15, White, 1216, a, 312); }

        // the vehicles
        if (there) {
        y += tall + 10; var all = l.Machines.OrderByDescending(Lies).ThenBy(z => z.Number).ToList(); int hidden_ = all.Count > 6 ? all.Count - 5 : 0; if (hidden_ > 0) all = all.Take(5).ToList(); tall = 42 + 28 + Math.Max(1, all.Count) * row + 8; Part("VEHICLES OUT", 256, y, 1286, tall); Small("home fleet", hidden_ > 0 ? "SHOW ALL " + l.Machines.Count : "ALL ABOUT THEM", 1384, y + 22, 142, () => Go("fleet")); float hd = y + 57; { string[] h = { "No.", "Vehicle", "Owner", "Driver", "Status", "Out for" }; float[] at = { 272, 350, 580, 750, 920, 1050 }; for (int i = 0; i < h.Length; i++) T(h[i], bold, 14, Grey, at[i], hd); } if (all.Count == 0) T("No vehicles yet.", text, 15.5f, Grey, 272, y + 70 + row / 2);
        Func<int, string> name = p => { var z = p < 0 ? null : l.Players.FirstOrDefault(o => o.Place == p); return p < 0 ? "Nobody" : z == null ? "Player " + p : z.Name; }; var kept = Core.Kept(l); var kinds = Core.KeptKinds(); bool allMine = Core.On(Core.GetIni("host_tools", "protect my vehicles") ?? "false");
        for (int i = 0; i < all.Count; i++) {
            float a = y + 70 + row / 2 + i * row; var v = all[i]; bool lies = Lies(v), safe = kept.Contains(v.Serial) || allMine && v.Owner == 0 || Fleet.ByKind(v, kinds); string no = Fleet.No(v.Serial); Rule(272, a - row / 2, 1526, a - row / 2, Edge, 1); T(no == "" ? "-" : no, bold, 15, Yellow, 272, a); N(v.Name, bold, 15.5f, White, 350, a, 220); N(name(v.Owner), text, 15.5f, v.Owner < 0 ? Grey : White, 580, a, 160); N(v.Driver < 0 ? "-" : name(v.Driver), text, 15.5f, v.Driver < 0 ? Grey : White, 750, a, 160);
            T(lies ? v.Up < -50 ? "On its roof" : "On its side" : v.State == "used" ? "In use" : v.State == "moving" ? "Moving" : "Idle " + (v.Idle >= 3600 ? v.Idle / 3600 + " h" : For_(v.Idle)), bold, 15, lies ? Red : v.State == "used" ? Green : v.State == "moving" ? Orange : White, 920, a, 0, 124); T(For_(v.Out), text, 15.5f, Grey, 1050, a);
            if (safe) T("Protected", text, 15, Yellow, 1484, a, 1); else if (v.Stays == "" && !Older("1.3")) Small("back " + v.Serial, "SEND BACK", 1430, a, 96, () => Ask("Send it back?", Lang.Fill("{0} goes back to the yard. Its load may be lost.", (no == "" ? "" : no + ", ") + v.Name), "SEND BACK", () => Safe(() => { Fleet.SendBack(l, new[] { v.Serial }); Say(Lang.Fill("Sending back {0}", v.Name)); }))); if (v.State != "used" && (v.Stays == "" || safe) && !Older("1.5")) Small("help " + v.Serial, "HELP IT", 1336, a, 84, () => Help(v, no), true, lies ? Red : (Color?)null);
        }
        }

        // zones, rules and mods
        y += tall + 10; string site = there ? Core.SiteName() : ""; var zones = Places.All.OrderByDescending(p => p.Site == site).ThenBy(p => p.Name).ToList(); int most3 = Math.Max(7, Math.Min(10, Math.Max(zones.Count, mine.Count))); const float line = 28; tall = 42 + most3 * line + 8; const float third = 422;
        Part("ZONES", 256, y, third, tall); Small("home zones", "OPEN", 594, y + 22, 68, () => Go("zones")); if (zones.Count == 0) T("No zones yet.", text, 15.5f, Grey, 272, y + 42 + line / 2);
        for (int i = 0; i < zones.Count && i < most3; i++) { float a = y + 42 + line / 2 + i * line; var p = zones[i]; if (i > 0) Rule(272, a - line / 2, 662, a - line / 2, Edge, 1); N(p.Name, bold, 15.5f, p.On ? White : Grey, 272, a, 180); T(p.Free ? "Anything" : p.Light ? "Light only" : "Nothing", text, 15, p.Free ? Green : p.Light ? Orange : Red, 468, a); Toggle2("on zone " + i, p.On, 620, a, () => Safe(() => { p.On = !p.On; Places.Save(); Look(true); })); }
        float x2 = 256 + third + 10; Part("RULES", x2, y, third, tall); Small("home rules", "OPEN", x2 + 338, y + 22, 68, () => Go("rules")); { Func<string, string> n = k => { int v; return int.TryParse(Core.GetIni("host_tools", k) ?? "0", out v) && v > 0 ? v.ToString() : "No limit"; }; string[] a1 = { "For each player", "For the whole site", "Modded vehicles", "Vehicles with a limit", "Blocked vehicles", "Cleanup" }, b1 = { n("vehicles per player"), n("vehicles on the site"), n("modded vehicles"), homeLimits.ToString(), homeBlocked.ToString(), Core.On(Core.Set["cleanup on"]) ? "On" : "Off" }; for (int i = 0; i < 6; i++) { float a = y + 42 + line / 2 + i * line; if (i > 0) Rule(x2 + 16, a - line / 2, x2 + third - 16, a - line / 2, Edge, 1); T(a1[i], text, 15.5f, White, x2 + 16, a); T(b1[i], bold, 15.5f, b1[i] == "No limit" || b1[i] == "Off" || b1[i] == "0" ? Grey : Yellow, x2 + third - 16, a, 2); } }
        float x3 = x2 + third + 10; Part("MODS", x3, y, third, tall); Small("home mods", "OPEN", x3 + 338, y + 22, 68, () => Go("mods")); for (int i = 0; i < mine.Count && i < most3; i++) { float a = y + 42 + line / 2 + i * line; var m = mine[i]; bool fine = !running || now_.Loaded(m) && !now_.Refused(m); if (i > 0) Rule(x3 + 16, a - line / 2, x3 + third - 16, a - line / 2, Edge, 1); Dot(x3 + 23, a, fine ? Green : Orange); N(m.Name, bold, 15.5f, White, x3 + 38, a, 230); T(Core.Outdated(m) ? "Update ready" : "v" + Core.Installed(m.Id), text, 15, Core.Outdated(m) ? Orange : Grey, x3 + third - 16, a, 2); }

        y += tall + 6; float full = y + Off("home") - top; Keep(before, inside); g.Clip = clip; Bar("home", 1562, top, view, full, view);
        if (Core.Coffee != "") ThanksStrip(256, 820, 1286, 44);
    }
    // one of the three big buttons: what it opens, and how that stands
    void Big(string id, string icon, string t, string how, float x, Color tone, Color line, Action a) {
        const float y = 140, w = 422, h = 48; bool hot = Hot(id); Box(x, y, w, h, 13, hot ? Faint : Panel_, hot ? Yellow : line, 2); Icon_(icon, x + 30, y + 24, 25, hot ? Yellow : White);
        float e = T(t, head, 19, White, x + 54, y + 24, 0, 190); T(how, bold, 15.5f, tone, x + w - 20, y + 24, 2, x + w - 34 - e); Spot_(id, x, y, w, h, a);
    }
    // Crew Sync in two or three words. True: one click asks the host to let you in
    bool CrewShort(out string how, out Color tone) {
        tone = Grey; if (Core.Installed(Crew.ModId) == "") { how = "Not installed"; return false; }
        if (Crew.Role == "guest") {
            if (!Crew.Join) { how = "Sync with the host"; tone = Yellow; return Crew.Alive; }
            how = Crew.Synced ? "Synced with the host" : Crew.Link == "waiting" ? "Waiting for the host" : "Not there yet"; tone = Crew.Synced ? Green : Orange; return false;
        }
        if (!Crew.Set.Share) { how = "Off"; return false; }
        if (running && !Crew.Alive) { how = "Restart Dirt Town"; tone = Orange; return false; }
        var l = Crew.Guests(game); int ask = l.Count(x => x.On && x.State == "wait"), see = l.Count(x => x.On && x.State == "yes");
        if (ask > 0) { how = Lang.Fill(ask == 1 ? "{0} guest wants in" : "{0} guests want in", ask); tone = Yellow; } else { how = see == 0 ? "On" : Lang.Fill(see == 1 ? "{0} guest synced" : "{0} guests synced", see); tone = Green; }
        return false;
    }
    // small, but always there: who likes the app can keep it going
    void ThanksStrip(float x, float y, float w, float h) {
        float m = y + h / 2, bx = x + w - 156; bool hot = Hot("home donate"); Box(x, y, w, h, 12, Panel_, Edge, 1.3f); g.DrawImage(Pic("logo"), x + 14, m - 17, 102, 34);
        T("Enjoying the app? It is free. If you like it, a small donation helps to keep it going.", text, 17, White, x + 134, m, 0, 960);
        Box(bx, m - 16, 146, 32, 9, hot ? Faint : Dark, Yellow, 1.5f); Heart(bx + 26, m, 17, Yellow); T("Donate", bold, 16.5f, Yellow, bx + 42, m, 0, 96); Spot_("home donate", bx, m - 16, 146, 32, Donate);
    }
    void Toggle2(string id, bool on, float x, float middle, Action a) { Box(x, middle - 11, 42, 22, 6, on ? Hot(id) ? Bright : Yellow : Hot(id) ? Grey : Edge, null); using (var b = new SolidBrush(Dark)) g.FillRectangle(b, on ? x + 23 : x + 4, middle - 7, 15, 15); Spot_(id, x - 4, middle - 15, 50, 30, a); }
}
