// Project Gravel Mod Manager, the window's other half: History, Backups, Presets, cleanup, no-spawn zones, Discord.
// Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ProjectGravel;

partial class Window {
    static bool Older(string v) { string h = Core.Installed("host_tools"); return h == "" || Core.Compare(h, v) < 0; }
    static string Day(DateTime utc) { return utc.ToLocalTime().ToString("d MMM yyyy HH:mm", CultureInfo.InvariantCulture); }
    static string Long(TimeSpan t) { return t.TotalMinutes < 60 ? Math.Max(1, (int)t.TotalMinutes) + " min" : (int)t.TotalHours + " h " + t.Minutes + " min"; }
    static string Big(long b) { return b < 1 << 20 ? Math.Max(1, b >> 10) + " KB" : (b / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB"; }

    // ---- a question with a line to type in
    readonly TextBox ink = new TextBox { BorderStyle = BorderStyle.None, Visible = false, MaxLength = 400, TabStop = false }; RectangleF inkAt; float inkPx;
    void MakeInk() { ink.TextChanged+=(a,b) => FilterFind(); ink.BackColor = Dark; ink.ForeColor = White; Controls.Add(ink); }
    void PlaceInk() {
        bool show = (finding || ask != null && ask.Take != null) && inkAt.Width > 0;
        if (show) { float px = Math.Max(8, 18 * scale); if (Math.Abs(px - inkPx) > .3f) { inkPx = px; ink.Font = new Font(sys.Family, px, FontStyle.Regular, GraphicsUnit.Pixel); } var at = new Rectangle((int)(ox + inkAt.X * scale), (int)(oy + (inkAt.Y + inkAt.Height / 2) * scale - ink.Height / 2f), (int)(inkAt.Width * scale), ink.Height); if (ink.Bounds != at) ink.Bounds = at; }
        if (show != ink.Visible) { ink.Visible = show; if (show) { ink.Focus(); ink.SelectAll(); } else { ink.Text = ""; ActiveControl = null; Focus(); } }
    }
    void AskLine(string title, string t, string first, string yes, Action<string> take, bool hidden = false, int most = 400) { ink.MaxLength = most; ink.UseSystemPasswordChar = hidden; ink.Text = first; Ask(title, t, yes, () => { }); ask.Take = take; }
    void Answer(Question q) { if (q.Take != null) { string s = ink.Text; Safe(() => { q.Take(s); Look(true); }); } else if (q.Do != null) q.Do(); }

    // ---- notes from Windows
    NotifyIcon tray;
    void MakeNotes() {
        Note.Out = (title, t) => {
            if (tray == null) { tray = new NotifyIcon { Icon = Icon, Text = "Project Gravel", Visible = true }; EventHandler show = (a, b) => { if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal; Activate(); }; tray.BalloonTipClicked += show; tray.Click += show; }
            tray.ShowBalloonTip(5000, title, t == "" ? " " : t, ToolTipIcon.None);
        };
    }
    void SaveAs(string name, string kind, string text) { using (var f = new SaveFileDialog { FileName = name, Filter = kind, OverwritePrompt = true }) if (f.ShowDialog(this) == DialogResult.OK) Safe(() => { File.WriteAllText(f.FileName, text, new System.Text.UTF8Encoding(true)); Say(Lang.Fill("Saved {0}", Path.GetFileName(f.FileName))); }); Invalidate(); }
    string OpenA(string kind) { using (var f = new OpenFileDialog { Filter = kind }) { bool ok = f.ShowDialog(this) == DialogResult.OK; Invalidate(); if (!ok) return null; if (new FileInfo(f.FileName).Length > 4 << 20) throw new Oops("That file is too big to be one of these."); return File.ReadAllText(f.FileName); } }

    // ---- Workshop: every mod in the game, to switch on and off by itself or all at once
    List<Core.ShopMod> shopMods = new List<Core.ShopMod>(); string shopShow = "ALL"; bool shopBig, shopRead; int shopTurn;
    void ReadMods() {
        int turn = ++shopTurn; System.Threading.ThreadPool.QueueUserWorkItem(o => { try { var l = Core.ReadShop(); BeginInvoke((Action)(() => { if (turn != shopTurn) return; shopMods = l; shopRead = true; Invalidate(); })); foreach (var m in l) m.Size = Core.Weigh(m); BeginInvoke((Action)Invalidate); } catch { } });
    }
    void Turn(List<Core.ShopMod> l, bool on, bool all) {
        if (running) { Ask("Close Dirt Town first", "The game reads which mods are off when it starts. Save your game and close Dirt Town, then change as many as you like at once. Nothing was changed.", "OK", null); return; }
        var q = on ? null : Core.ForQ().FirstOrDefault(v => v.Id == qNow && v.Modded); bool hit = q != null && Core.Installed("zz_q_vehicle") != "" && l.Any(m => m.Name == q.From); string note = hit ? " " + Lang.Fill("Q uses {0}. Choose another vehicle for Q.", q.Name) : "";
        if (!all) { Safe(() => { Core.SetShop(l, on, false); Scan(); Say(Lang.Fill(on?"{0} is on.":"{0} is off.", l[0].Name) + note); }); return; }
        Action go = () => Run(on ? "Switching them on" : "Switching them off", say => { say(on ? "Switching them on" : "Switching them off", 40); Core.SetShop(l, on, true); }, () => { Scan(); Say(Lang.Of(l.Count+(on?(l.Count==1?" mod is on now.":" mods are on now."):(l.Count==1?" mod is off now.":" mods are off now."))) + note); });
        if (on) go(); else Ask("Switch off " + (l.Count == 1 ? "1 mod?" : l.Count + " mods?"), Lang.Of("Nothing is deleted, and your saves are backed up first. Vehicles from these mods are missing from your sites until you switch them on again.") + note, "SWITCH OFF", go);
    }
    void WorkshopPage() {
        var l = shopMods.Where(m => find.Split(' ').All(w => (m.Name + " " + m.Author + " " + m.Id).IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0)).ToList(); int on = shopMods.Count(m => m.On); var shown = l.Where(m => shopShow == "ALL" || m.On == (shopShow == "ON")).ToList(); if (shopBig) shown = shown.OrderByDescending(m => m.Size).ToList(); bool part = find != "";
        Title("WORKSHOP MODS", 1130); var offs = l.Where(m => !m.On).ToList(); var ons = l.Where(m => m.On).ToList(); Solid("shop all on", part ? "ENABLE THESE" : "ENABLE ALL", 1150, 175, 196, 46, 16, () => Turn(offs, true, true), !busy && offs.Count > 0); Hollow("shop all off", part ? "DISABLE THESE" : "DISABLE ALL", 1357, 175, 196, 46, 16, () => Turn(ons, false, true), !busy && ons.Count > 0);
        float tx = 267; foreach (var k in new[] { "ALL", "ON", "OFF" }) { string k1 = k; int n = k == "ALL" ? shopMods.Count : k == "ON" ? on : shopMods.Count - on; Tab("shop " + k, k + " " + n, tx, 239, 118, 46, shopShow == k, () => { shopShow = k1; scroll["workshop"] = 0; Invalidate(); }); tx += 126; }
        Tab("shop sort", shopBig ? "BIGGEST FIRST" : "BY NAME", 661, 239, 170, 46, false, () => { shopBig = !shopBig; scroll["workshop"] = 0; Invalidate(); }); SearchBox(1130, 239, 423);
        long size = shopMods.Where(m => m.On).Sum(m => m.Size); T(busy || quiet ? Cut(status, text, 17, 1280) : running ? "Dirt Town is running. Close it to change your mods." : "Click a mod to switch it on or off. It counts the next time you start Dirt Town." + (size > 0 ? " Switched on: " + Big(size) + "." : ""), text, 17, busy || quiet || running ? Yellow : White, 267, 312);
        const float top = 334, view = 610, step = 122; var clip = g.Clip; var inside = new RectangleF(262, top, 1262, view); Bar("workshop", 1538, 338, 590, (shown.Count + 2) / 3 * step + 6, view); int before = spots.Count; g.SetClip(inside);
        if (shown.Count == 0) T(!shopRead ? "Reading your mods..." : shopMods.Count == 0 ? "No mods found. Subscribe to some in the Steam Workshop, start Dirt Town once and come back." : part ? "Nothing matches your search." : shopShow == "ON" ? "All of them are off." : "None of them is off.", text, 18, Grey, 267, 366);
        for (int i = 0; i < shown.Count; i++) {
            float x = 267 + i % 3 * 422, y = top + 4 + i / 3 * step - Off("workshop"); if (y + step < top || y > top + view) continue; var m = shown[i]; string id = "mod " + m.Who.Length + m.Id, link = "page " + m.Id; const float w = 408, h = 110; bool hot = Hot(id); Box(x, y, w, h, 12, hot ? Faint : Panel_, hot ? Yellow : Edge); var pic = Photo(m.Picture);
            using (var q = Shape(x + 11, y + 11, 132, 88, 8)) { using (var b = new SolidBrush(Dark)) g.FillPath(b, q); if (pic != null) { g.DrawImage(pic, new RectangleF(x + 11, y + 11, 132, 88), new RectangleF(37, 0, 405, 270), GraphicsUnit.Pixel); if (!m.On) using (var b = new SolidBrush(Color.FromArgb(170, 11, 12, 15))) g.FillRectangle(b, x + 11, y + 11, 132, 88); using (var b = new SolidBrush(hot ? Faint : Panel_)) { g.FillPolygon(b, new[] { new PointF(x + 134, y + 10), new PointF(x + 144, y + 10), new PointF(x + 144, y + 20) }); g.FillPolygon(b, new[] { new PointF(x + 10, y + 90), new PointF(x + 20, y + 100), new PointF(x + 10, y + 100) }); } } else Icon_("nav_workshop", x + 77, y + 55, 40, m.On ? Grey : Edge); using (var p = new Pen(Edge, 1.5f)) g.DrawPath(p, q); }
            N(m.Name, bold, 17, m.On ? White : Grey, x + 157, y + 26, 236); N(m.Own ? "Not from the Workshop" : m.Author == "" ? "Steam Workshop" : "by " + m.Author, text, 15, Grey, x + 157, y + 50, 236); T((m.Vehicles == 1 ? "1 item" : m.Vehicles + " items") + (m.Size > 0 ? ", " + Big(m.Size) : ""), text, 15, Grey, x + 157, y + 83);
            var one = new List<Core.ShopMod> { m }; Spot_(id, x, y, w, h, () => { if (!busy) Turn(one, !m.On, false); }); Toggle("sw " + id, m.On, x + w - 66, y + 70, () => { if (!busy) Turn(one, !m.On, false); }); if (m.Number != null) { Icon_("out", x + w - 88, y + 83, 17, Hot(link) ? Yellow : Grey); Spot_(link, x + w - 104, y + 66, 32, 34, () => Safe(() => Core.Open("https://steamcommunity.com/sharedfiles/filedetails/?id=" + m.Number))); }
        }
        Keep(before, inside); g.Clip = clip;
    }

    // ---- History: the sessions with their reports, and everything that happened
    bool events; string picked = "", kindOf = "ALL", shownFor = ""; SessionReport report; List<ActivityEvent> happened = new List<ActivityEvent>(); int happenedAll;
    static readonly Dictionary<string, string[]> KindsOf = new Dictionary<string, string[]> { { "ALL", null }, { "PLAYERS", new[] { "join", "leave" } }, { "VEHICLES", new[] { "spawn", "q_request", "return", "cleanup" } }, { "BLOCKED", new[] { "blocked" } }, { "HOST", new[] { "restriction", "permission_change", "protection", "lockdown", "config_change", "cleanup", "recovery", "message" } } };
    static readonly Dictionary<string, string> Words_ = new Dictionary<string, string> { { "spawn", "Spawned" }, { "blocked", "Blocked" }, { "q_request", "Got with Q" }, { "return", "Went back" }, { "join", "Joined" }, { "leave", "Left" }, { "permission_change", "Rules" }, { "restriction", "Spawn ban" }, { "cleanup", "Cleaned up" }, { "protection", "Protection" }, { "lockdown", "Lockdown" }, { "config_change", "Settings" }, { "recovery", "Helped" }, { "message", "You said" } };
    Color Tone(string type) { return type == "blocked" || type == "restriction" || type == "lockdown" ? Red : type == "join" || type == "q_request" || type == "spawn" || type == "recovery" ? Green : type == "leave" || type == "return" || type == "cleanup" ? Orange : Yellow; }
    void HistoryPage() {
        Title("HISTORY", events ? 1553 : 1350); if (!events) Hollow("clear history", "CLEAR HISTORY", 1370, 175, 183, 46, 15, () => Ask("Clear the history?", "This removes every session and everything that happened from this PC. It cannot be undone.", "CLEAR", () => Safe(() => { Journal.Clear(); picked = ""; shownFor = ""; Look(true); })));
        Tab("tab sessions", "SESSIONS", 267, 239, 170, 46, !events, () => { events = false; carSession = ""; shownFor = ""; Invalidate(); }); Tab("tab events", "EVENTS", 445, 239, 200, 46, events, () => { events = true; carSession = ""; scroll["history"] = 0; shownFor = ""; Invalidate(); });
        if (events) Happened(); else Sessions_();
    }
    void Sessions_() {
        T("Written while you host and this app is open. It stays on this PC.", text, 17, Grey, 1553, 262, 2); var l = Journal.Sessions.Where(s => s.StartUtc != DateTime.MinValue && s.EndUtc >= s.StartUtc)
            .OrderByDescending(s => s.StartUtc).ToList(); if (l.Count > 0 && !l.Any(s => s.Id == picked)) picked = l[0].Id;
        const float top = 300, view = 620, step = 76; Box(267, top, 420, view, 16, Panel_, Edge); if (l.Count == 0) { Words("No sessions yet. Host a game with this app open, and a report is made here by itself.", text, 17.5f, Grey, 288, 322, 380); return; }
        var clip = g.Clip; var inside = new RectangleF(270, top + 8, 412, view - 16); int before = spots.Count; g.SetClip(inside);
        for (int i = 0; i < l.Count; i++) { float y = top + 10 + i * step - Off("history"); if (y + step < top || y > top + view) continue; var s = l[i]; string id = "session " + s.Id; bool on = s.Id == picked, now = Journal.Now == s; if (on || Hot(id)) Box(279, y, 382, 68, 10, on ? Yellow : Faint, null); var c = on ? Dark : White; N(s.SiteName, bold, 18, c, 295, y + 23, 230); T(now ? "LIVE" : Long(s.EndUtc - s.StartUtc), bold, 15.5f, on ? Dark : now ? Green : White, 645, y + 23, 2); T(Day(s.StartUtc), text, 16, on ? Dark : Grey, 295, y + 48); Spot_(id, 279, y, 382, 68, () => { picked = s.Id; Invalidate(); }); }
        Keep(before, inside); g.Clip = clip; Bar("history", 666, top + 12, view - 24, l.Count * step + 12, view - 16);
        var q = l.First(s => s.Id == picked); string key = q.Id + " " + (Journal.Now == q ? Journal.Changes / 1 + " " + DateTime.UtcNow.Minute : "done"); if (shownFor != key || report == null) { try { if (Journal.Now == q) Journal.Store.Flush(); } catch { } report = Journal.Report(q); shownFor = key; } var r = report;
        Box(707, top, 846, view, 16, Panel_, Edge); N(q.SiteName, bold, 27, White, 731, 336, 560); T(Day(q.StartUtc) + "  to  " + (Journal.Now == q ? "now" : Day(q.EndUtc)), text, 17, Grey, 731, 368); T("Hosted by", text, 16, Grey, 1530, 330, 2); N(q.HostName == "" ? "-" : q.HostName, bold, 18, White, 1530 - Math.Min(250, Wide(q.HostName == "" ? "-" : q.HostName, For(q.HostName, bold), 18)), 356, 250);
        var facts = new[] { new[] { Long(r.Length), "Length" }, new[] { r.UniquePlayers.ToString(), "Players" }, new[] { r.PeakPlayers.HasValue ? r.PeakPlayers.Value.ToString() : "-", "Most at once" }, new[] { r.Spawned.ToString(), "Spawned" }, new[] { r.QRequests.ToString(), "With Q" }, new[] { r.Blocked.ToString(), "Blocked" }, new[] { r.Returned.ToString(), "Went back" }, new[] { r.CleanedUp.ToString(), "Cleaned up" } };
        for (int i = 0; i < 8; i++) { float x = 731 + i % 4 * 203, y = 396 + i / 4 * 96; Box(x, y, 190, 84, 10, Dark, Edge); T(facts[i][0], bold, 25, i == 5 && r.Blocked > 0 ? Red : Yellow, x + 16, y + 32); T(facts[i][1], text, 16, Grey, x + 16, y + 62); }
        for (int k = 0; k < 2; k++) { var t = k == 0 ? r.TopVehicles : r.TopBlocked; float x = 731 + k * 406; T(k == 0 ? "MOST USED" : "MOST BLOCKED", head, 19, White, x, 616); if (t.Count == 0) T("Nothing", text, 17, Grey, x, 648); for (int i = 0; i < t.Count && i < 5; i++) { float y = 648 + i * 33; N(t[i].Name, text, 17, White, x, y, 300); T(t[i].Count.ToString(), bold, 17, Yellow, x + 384, y, 2); Rule(x, y + 16.5f, x + 384, y + 16.5f, Edge); } }
        Hollow("report copy", "COPY", 731, 852, 130, 46, 15.5f, () => Safe(() => { Clipboard.SetText(SessionReports.ToText(r)); Say("The report was copied"); })); Hollow("report page", "SAVE AS WEB PAGE", 873, 852, 226, 46, 15.5f, () => SaveAs("Session " + q.Id + ".html", "Web page|*.html", SessionReports.ToHtml(r))); Hollow("report table", "SAVE AS TABLE", 1111, 852, 196, 46, 15.5f, () => SaveAs("Session " + q.Id + ".csv", "Table|*.csv", SessionReports.ToCsv(r)));
        if (Journal.Now != q) Hollow("report gone", "REMOVE", 1400, 852, 130, 46, 15.5f, () => Ask("Remove this session?", "Its report is taken off this list.", "REMOVE", () => Safe(() => { Journal.Forget(q); picked = ""; Look(true); })));
    }
    void Happened() {
        bool car = carSession != ""; if (car) { Box(660, 239, 578, 46, 10, Dark, Yellow, 2); float cx = T(carNo, bold, 18, Yellow, 678, 262); var ses = Journal.Sessions.FirstOrDefault(s => s.Id == carSession); N(carName + (ses == null ? "" : ", " + (Journal.Now == ses ? "this session" : Day(ses.StartUtc))), text, 17, White, cx + 12, 262, 1120 - cx - 24); Tab("car none", "SHOW ALL", 1124, 245, 108, 34, false, () => { carSession = ""; Invalidate(); }); }
        float tx = 660; if (!car) foreach (var k in KindsOf.Keys) { string k1 = k; float w = k == "ALL" ? 70 : 118; Tab("kind " + k, k, tx, 239, w, 46, kindOf == k, () => { kindOf = k1; scroll["history"] = 0; Invalidate(); }); tx += w + 8; } SearchBox(1246, 239, 307);
        string key = kindOf + "|" + find + "|" + Journal.Changes + "|" + SpanMark(); DateTime? from, to; Span(out from, out to); if (shownFor != key) { shownFor = key; var kinds = KindsOf[kindOf]; try { if (Journal.Store != null) Journal.Store.Flush(); var all = Journal.Store == null ? new List<ActivityEvent>() : Journal.Store.Find(new ActivityQuery { Text = find.Trim() == "" ? null : find.Trim(), FromUtc = from, ToUtc = to, Session = car ? carSession : null, Take = 20000 }).Events.Where(e => (kinds == null || kinds.Contains(e.Type)) && (!car || e.FleetNumber == carNo)).OrderByDescending(e => e.Utc).ToList(); happenedAll = all.Count; happened = all; } catch { happened = new List<ActivityEvent>(); } }
        const float top = 354, view = 512, row = 46; Box(267, 300, 1286, 574, 16, Panel_, Edge); string[] heads = { "When", "What", "Player", "Vehicle", "No.", "More" }; float[] at = { 288, 480, 640, 900, 1165, 1240 }; for (int i = 0; i < 6; i++) T(heads[i], bold, 16, Grey, at[i], 329); Rule(288, 352, 1531, 352, Edge);
        if (happened.Count == 0) T(find != "" ? "Nothing matches your search." : car ? "Nothing was written down about this vehicle yet." : days < 0 ? "Nothing on " + day.ToString("d MMM yyyy", En) + "." : days > 0 ? "Nothing in this time." : "Nothing yet. This fills up while you host with this app open.", text, 17, Grey, 288, 382);
        var clip = g.Clip; var inside = new RectangleF(270, top, 1262, view); int before_ = spots.Count; g.SetClip(inside); int first_ = Math.Max(0, (int)(Off("history") / row) - 1);
        for (int i = first_; i < happened.Count; i++) { float y = top + row / 2 + i * row - Off("history"); if (y > top + view + row) break; var e = happened[i]; string w; if (!Words_.TryGetValue(e.Type, out w)) w = e.Type; bool failed = e.Type == "recovery" && e.Result == "failed"; if (failed) w = "Not helped"; T(e.Utc.ToLocalTime().ToString("d MMM HH:mm:ss", CultureInfo.InvariantCulture), text, 16.5f, White, at[0], y); T(w, bold, 16.5f, failed ? Orange : Tone(e.Type), at[1], y); string pi = "ev p " + i, vi = "ev v " + i, ni = "ev n " + i; N(e.Player == "" ? "-" : e.Player, bold, 16.5f, Hot(pi) ? Yellow : White, at[2], y, 245); if (e.Player != "") Spot_(pi, at[2] - 6, y - 20, 250, 40, () => { box.Text = find == e.Player ? "" : e.Player; }); N(e.Vehicle == "" ? "-" : e.Vehicle, text, 16.5f, Hot(vi) ? Yellow : White, at[3], y, 250); if (e.Vehicle != "") Spot_(vi, at[3] - 6, y - 20, 256, 40, () => { box.Text = find == e.Vehicle ? "" : e.Vehicle; }); T(e.FleetNumber == "" ? "-" : e.FleetNumber, text, 16.5f, Hot(ni) ? White : Yellow, at[4], y); if (e.FleetNumber != "" && e.Session != "" && !car) Spot_(ni, at[4] - 6, y - 20, 72, 40, () => { string s0 = e.Session, n0 = e.FleetNumber, v0 = e.Vehicle; box.Text = ""; OfCar(s0, n0, v0); Invalidate(); }); N(e.Reason, text, 16, Grey, at[5], y, 285); Rule(288, y + row / 2, 1531, y + row / 2, Edge); }
        Keep(before_, inside); g.Clip = clip; Bar("history", 1534, top, view, happened.Count * row, view); SpanRow(885); T(happenedAll == 1 ? "1 entry" : happenedAll + " entries", text, 17, Grey, 267, 908); Hollow("save events", "SAVE AS TABLE", 1357, 885, 196, 46, 15.5f, () => { var l = happened; SaveAs("What happened.csv", "Table|*.csv", ActivityStore.ToCsv(l)); }, happened.Count > 0);
    }

    // ---- Backups
    List<BackupInfo> copies = new List<BackupInfo>(); bool copiesRead, copiesLoading;
    void ReadCopies() { copiesLoading=true; MeasureSpace(); copiesRead = true; System.Threading.ThreadPool.QueueUserWorkItem(o => { try { var l = Vault.Store.All().OrderByDescending(b => b.Utc).ToList(); BeginInvoke((Action)(() => { copiesLoading=false; copies = l; Invalidate(); })); } catch { try { BeginInvoke((Action)(() => { copiesLoading=false; Invalidate(); })); } catch (InvalidOperationException) { } } }); }
    void Now_(string what, Action a, string done) { Run(what, say => { say(what, 40); a(); }, () => { ReadCopies(); Say(done); }); }
    void BackupsPage() {
        Title("BACKUPS", 1280); SpaceRow();
        Solid("backup now", "BACK UP NOW", 1296, 175, 257, 46, 17, () => AskLine("Back up now", "This copies your saves, your player files, the mods' settings and your lists. Give it a name, so that you know it again.", Lang.Fill("My backup {0}", DateTime.Now.ToString("d MMM", CultureInfo.GetCultureInfo(Lang.Now))), "BACK UP", s => { string n = s.Trim() == "" ? "My backup" : s.Trim(); Now_("Backing up", () => { var r = Vault.Make(n, "Made by you", true); if (!r.Done) throw new Oops(r.Problem); }, "Backed up: " + n); }), !busy);
        T(busy ? status : quiet ? status : "One is made before every install and update. The last 20 of those are kept, and all of your own.", text, 18, busy || quiet ? Yellow : White, 267, 251);
        Box(267, 281, 1286, 511, 16, Panel_, Edge); float[] at = { 288, 660, 860, 990 }; string[] heads = { "Name", "Made", "Size", "" }; for (int i = 0; i < 4; i++) T(heads[i], bold, 16, Grey, at[i], 311); Rule(288, 334, 1531, 334, Edge); if (copies.Count == 0) T("No backups here yet. Click BACK UP NOW to make the first one.", text, 17, Grey, 288, 364);
        const float top = 336, view = 448, row = 64; var clip = g.Clip; var inside = new RectangleF(270, top, 1262, view); int before = spots.Count; g.SetClip(inside);
        for (int i = 0; i < copies.Count; i++) {
            float y = top + row / 2 + i * row - Off("backups"); if (y < top - row || y > top + view + row) continue; var b = copies[i]; N(b.Name, bold, 18, b.Manual ? Yellow : White, at[0], y - 11, 350); N(b.Reason, text, 15.5f, Grey, at[0], y + 13, 350); T(Day(b.Utc), text, 17, White, at[1], y); T(Big(b.Size), text, 17, White, at[2], y); Rule(288, y + row / 2, 1531, y + row / 2, Edge);
            Hollow("restore saves " + b.Id, "RESTORE SAVES", at[3], y - 19, 178, 38, 14.5f, () => Restore(b, true), !busy); Hollow("restore all " + b.Id, "RESTORE ALL", at[3] + 188, y - 19, 150, 38, 14.5f, () => Restore(b, false), !busy); Hollow("check " + b.Id, "CHECK", at[3] + 348, y - 19, 90, 38, 14.5f, () => Now_("Checking the backup", () => { var c = Vault.Store.Verify(b.Id); if (!c.Good) throw new Oops("This backup is damaged: " + (c.Missing.Count + c.Changed.Count) + " of its files are missing or changed. Do not use it."); }, Lang.Fill("{0} is complete.", b.Name)), !busy);
            Hollow("del " + b.Id, "X", at[3] + 448, y - 19, 44, 38, 14.5f, () => Ask("Delete this backup?", Lang.Fill("{0} from {1} will be deleted permanently.", b.Name, Day(b.Utc)), "DELETE", () => Now_("Deleting", () => { if (!Vault.Store.Delete(b.Id)) throw new Oops("Windows would not let me delete all of it. Is something in it open?"); }, "Deleted")), !busy);
        }
        Keep(before, inside); g.Clip = clip; Bar("backups", 1534, top, view, copies.Count * row, view);
    }
    void Restore(BackupInfo b, bool saves) {
        if (running) { Ask("Close Dirt Town first", "Save your game and close Dirt Town, then try again. Nothing was changed.", "OK", null); return; }
        Ask(saves ? "Put these saves back?" : "Put all of this back?", "Your " + (saves ? "saves and player files" : "saves, player files, mod settings and lists") + " become as they were on " + Day(b.Utc) + ". What you have now is backed up first, so you can go back. Saves made since then stay, unless they have the same name.", "RESTORE", () => Now_("Restoring", () => Vault.Restore(b, saves), "Restored from " + b.Name));
    }

    // ---- Presets and the shift handover
    List<SitePreset> sets; void ReadSets() { try { sets = Sets.Store.All(); } catch { sets = new List<SitePreset>(); } }
    void PresetsPage() {
        if (sets == null) ReadSets(); Title("PRESETS", 974); Hollow("preset sites", "BY SITE", 992, 175, 106, 46, 16, () => Go("sites")); Hollow("preset in", "FROM A FILE", 1110, 175, 183, 46, 16, () => Safe(() => { var t = OpenA("Presets and handovers|*.json"); if (t == null) return; string why; var h = t.Contains("\"MadeUtc\"") ? Handovers.Import(t, out why) : null; if (h != null) { Took(h); return; } var p = PresetStore.Import(t, out why); if (p == null) throw new Oops(Lang.Fill("Invalid preset. {0}", Lang.Of(why))); p.Name = (p.Name ?? "").Trim() == "" ? "Preset from a file" : p.Name; Sets.Store.Save(p); ReadSets(); Say(Lang.Fill("Added {0}. Click LOAD to use it.", p.Name)); }));
        Solid("preset new", "SAVE CURRENT", 1306, 175, 247, 46, 17, () => AskLine("Save as a preset", "This keeps your mod settings, limits, vehicle list, groups and cleanup rules under a name. Players and spawn bans are not in it.", "My preset", "SAVE", s => { if (s.Trim() == "") throw new Oops("A preset needs a name."); Sets.Store.Save(Sets.Capture(s.Trim())); ReadSets(); Say(Lang.Fill("Saved {0}", s.Trim())); }));
        T(quiet ? status : "Keep a set of rules for each kind of session, and switch between them with one click.", text, 18, quiet ? Yellow : White, 267, 251); if (Sets.HasBefore && !busy) Link("preset back", "Go back to before the last preset", 16.5f, 1290, 251, () => Ask("Go back?", "Your rules become what they were before the last preset was loaded.", "GO BACK", () => Run("Going back", say => { say("Going back", 40); Sets.GoBack(); }, () => { Look(true); Say("Your rules are as before"); }))); Box(267, 281, 1286, 430, 16, Panel_, Edge);
        if (sets.Count == 0) Words("No presets yet. Set up your mods the way you like them, for example for a public session, then click SAVE CURRENT. Do the same for a private one.", text, 17.5f, Grey, 288, 304, 900);
        const float top = 288, view = 416, row = 66; var clip = g.Clip; var inside = new RectangleF(270, top, 1262, view); int before = spots.Count; g.SetClip(inside);
        for (int i = 0; i < sets.Count; i++) {
            float y = top + row / 2 + i * row - Off("presets"); if (y < top - row || y > top + view + row) continue; var p = sets[i]; N(p.Name, bold, 19, White, 288, y - 11, 560); Hollow("cmp " + p.Id, "COMPARE", 868, y - 20, 122, 40, 15, () => { leftOf = ""; rightOf = p.Id; Go("compare"); }); T("Changed " + Day(p.ChangedUtc) + ", " + p.ModVersions.Count + " mods", text, 15.5f, Grey, 288, y + 14); Rule(288, y + row / 2, 1531, y + row / 2, Edge);
            Solid("load " + p.Id, "LOAD", 1000, y - 20, 110, 40, 15, () => Ask("Load this preset?", Lang.Of(Differs(p)) + " " + Lang.Of("Your settings are backed up first. Changes take effect in seconds, even while hosting."), "LOAD", () => LoadSet(p)), !busy); Hollow("update " + p.Id, "UPDATE", 1120, y - 20, 110, 40, 15, () => Ask("Update this preset?", Lang.Fill("Replace {0} with your current settings?", p.Name), "UPDATE", () => Safe(() => { var n = Sets.Capture(p.Name); n.Id = p.Id; Sets.Store.Save(n); ReadSets(); Say(Lang.Fill("Updated {0}", p.Name)); }))); Hollow("out " + p.Id, "TO A FILE", 1240, y - 20, 130, 40, 15, () => Safe(() => SaveAs(Name_(p.Name) + ".json", "Preset|*.json", PresetStore.Export(p)))); Hollow("delp " + p.Id, "DELETE", 1380, y - 20, 110, 40, 15, () => Ask("Delete this preset?", Lang.Fill("Remove {0}? Your current settings stay.", p.Name), "DELETE", () => Safe(() => { Sets.Store.Delete(p.Id); ReadSets(); Look(true); })));
        }
        Keep(before, inside); g.Clip = clip; Bar("presets", 1534, top, view, sets.Count * row, view);
        Box(267, 731, 1286, 189, 16, Panel_, Edge); T("SHIFT HANDOVER", head, 24, White, 288, 763); Words("For when somebody else hosts next. It makes a file with your rules, the vehicles on site and a note, and copies a summary for your chat. It does not hold the save itself: the next host needs that too.", text, 17.5f, White, 288, 790, 830);
        Solid("handover", "MAKE HANDOVER", 1230, 768, 300, 50, 17, () => AskLine("Shift handover", "A note for the next host: what is going on, and what should be done?", "", "MAKE", s => { var h = Sets.Over(s, game != null && game.State == "hosting" ? game : null); string sum = Handovers.Summary(h), file = Handovers.Export(h); try { Clipboard.SetText(sum); } catch { } Hook.Send("handover", h.MadeUtc.Ticks.ToString(), "Shift handover", h.SiteName + ", from " + h.HostName + (h.OperationalNotes == "" ? "" : ": " + h.OperationalNotes)); BeginInvoke((Action)(() => SaveAs("Handover " + DateTime.Now.ToString("yyyy-MM-dd HH-mm") + ".json", "Handover|*.json", file))); }));
        T("Got one? Use FROM A FILE at the top.", text, 16, Grey, 1530, 850, 2);
    }
    static string Name_(string s) { foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, ' '); return s.Trim() == "" ? "Preset" : s.Trim(); }
    string Differs(SitePreset p) { try { int n = Diffs.Of(Sets.Capture("now"), p).Count(d => d.Counts); return n == 0 ? "It is the same as what you have now." : n == 1 ? "1 thing changes." : n + " things change."; } catch { return Lang.Fill("Use the rules of {0}.", p.Name); } }
    void LoadSet(SitePreset p) { List<string> no = null; Run("Loading " + p.Name, say => { say("Loading " + p.Name, 40); no = Sets.Apply(p); }, () => { Look(true); if (no.Count > 0) Ask("Loaded, but not all of it", string.Join(". ", no.ToArray()) + ".", "OK", null); else Say(Lang.Fill("Loaded {0}", p.Name)); }); }
    void Took(Handover h) {
        var c = Handovers.Check(h, Core.Book.Mods.Where(m => Core.Installed(m.Id) != "").ToDictionary(m => m.Id, m => Core.Installed(m.Id)), Core.Build()); var t = "From " + (h.HostName == "" ? "a host" : h.HostName) + (h.SiteName == "" ? "" : ", " + h.SiteName) + ", " + Day(h.MadeUtc) + "." + (h.OperationalNotes == "" ? "" : " Note: " + h.OperationalNotes + "."); Func<string, string> name = id => { var m = Core.Find(id); return m == null ? id : m.Name; };
        if (c.MissingMods.Count > 0) t += " You do not have: " + string.Join(", ", c.MissingMods.Select(name).ToArray()) + "."; if (c.DifferentVersions.Count > 0) t += " Another version: " + string.Join(", ", c.DifferentVersions.Select(name).ToArray()) + "."; if (!c.SameGameBuild) t += " It was made with another version of Dirt Town."; if (t.Length > 700) t = t.Substring(0, 700) + "...";
        if (h.Settings == null) { Ask("Shift handover", t, "OK", null); return; } Ask("Shift handover", t + " Load the rules of that host? Yours are backed up first.", "LOAD", () => { LoadSet(h.Settings); });
    }

    // ---- clearing away what nobody uses
    static readonly int[] Waits = { 10, 15, 20, 30, 45, 60, 90, 120, 180, 240 }, Leaves = { 0, 1, 2, 3, 4, 5, 6, 8, 10, 15 };
    void Set_(string k, string v) {
        Safe(() => {
            string previous = Core.Set[k];
            Core.Set[k] = v;
            try { Core.SaveSettings(); }
            catch { Core.Set[k] = previous; throw; }
            Look(true);
        });
    }
    void Pick_(string id, string set, int now, int[] steps, string shown, float x, float y) { int less = steps.LastOrDefault(z => z < now), more = steps.FirstOrDefault(z => z > now); Step("less " + id, false, x, y, steps.Any(z => z < now), () => Set_(set, less.ToString())); Box(x + 48, y - 16, 164, 32, 0, Dark, Edge); T(shown, bold, 17, White, x + 130, y, 1); Step("more " + id, true, x + 220, y, more != 0, () => Set_(set, more.ToString())); }
    void CleanupPage() {
        Title("CLEANUP", 1370); Hollow("cleanup back", "BACK", 1390, 175, 163, 46, 16, Back); bool old = Older("1.3"), on = Fleet.On, live = game != null && game.State == "hosting"; T(old ? "This needs Host Tools 1.3. Install or update it on the Mods page first." : "Sends back vehicles that nobody uses, the way the game does it itself. Works while this app is open.", text, 18, old ? Orange : White, 267, 251);
        Box(267, 279, 640, 454, 16, Panel_, Edge); T("Clean up by itself", bold, 20, White, 288, 318); T(on ? "On. You get a minute to call it off." : "Off.", text, 16.5f, on ? Green : Grey, 288, 343); if (old) Explain("clean on",288,292,596,60); else Toggle("clean on", on, 832, 317, () => { if (on) { Set_("cleanup on", "false"); if (!Fleet.On) Fleet.Pending.Clear(); } else Ask("Clean up by itself?", "Unused vehicles are sent back a minute after they show up as pending. Anything they carry may be lost, so check the list on the right first.", "SWITCH ON", () => Set_("cleanup on", "true")); }); Rule(288, 367, 886, 367, Edge);
        int wait = Fleet.Number("cleanup minutes", 60), keep = Fleet.Number("cleanup keep", 3); T("Not used for", text, 18, White, 288, 403); Pick_("wait", "cleanup minutes", wait, Waits, wait + " minutes", 626, 403); T("Always leave on site", text, 18, White, 288, 459); Pick_("keep", "cleanup keep", keep, Leaves, keep == 1 ? "1 vehicle" : keep + " vehicles", 626, 459); Rule(288, 490, 886, 490, Edge);
        bool left = Core.On(Core.Set["cleanup left"]), careful = Core.On(Core.Set["cleanup careful"]); T("Only from players who have left", text, 18, White, 288, 522); T("and vehicles that belong to nobody", text, 16, Grey, 288, 546); Toggle("clean left", left, 832, 520, () => Set_("cleanup left", left ? "false" : "true")); T("Leave what may be loaded", text, 18, White, 288, 596); T("haul trucks, trailers, crushers, modded ones", text, 16, Grey, 288, 620); Toggle("clean careful", careful, 832, 594, () => Set_("cleanup careful", careful ? "false" : "true")); bool warn = Core.On(Core.Set["cleanup warn"]), can = !Older("1.5"); T("Tell the guests a minute before", text, 18, can ? White : Grey, 288, 670); T(can ? "with the vehicles' names, so that they can get in" : "needs Host Tools 1.5", text, 16, Grey, 288, 694); if (!can) Explain("clean warn",288,650,596,60); else Toggle("clean warn", warn, 832, 668, () => Set_("cleanup warn", warn ? "false" : "true"));
        Words("Never touched: vehicles with somebody in them, moving ones, protected ones, those in a zone marked No cleanup, and those the game itself will not let go.", text, 16.5f, Grey, 267, 758, 630); Box(927, 279, 626, 641, 16, Panel_, Fleet.Pending.Count > 0 ? Yellow : Edge, Fleet.Pending.Count > 0 ? 2.4f : 1.5f); T("WHAT WOULD GO NOW", head, 22, White, 948, 312);
        if (!live) { T("Shows up here while you host.", text, 17, Grey, 948, 352); return; } var original = game; var c = Fleet.Choose(original, true).OrderByDescending(x => x.Remove).ToList(); int n = c.Count(x => x.Remove); T(n == 0 ? "Nothing" : n == 1 ? "1 vehicle" : n + " vehicles", bold, 18, n > 0 ? Yellow : Grey, 1530, 312, 2); Rule(948, 338, 1530, 338, Edge);
        for (int i = 0; i < c.Count && i < 11; i++) { float y = 361 + i * 44; var v = c[i].Vehicle; T(Fleet.No(v.OwnerKey), bold, 16, Yellow, 948, y); N(v.Name, bold, 16.5f, c[i].Remove ? White : Grey, 1020, y, 190); string why = c[i].Remove ? "Goes: not used for " + For_((int)(DateTime.UtcNow - v.LastUsedUtc.Value).TotalSeconds) : c[i].Reason.Replace("Kept: ", "Stays: "); N(why, text, 15.5f, c[i].Remove ? Orange : Grey, 1218, y, 312); Rule(948, y + 22, 1530, y + 22, Edge); }
        if (Fleet.Pending.Count > 0) Solid("call off", "CALL IT OFF (" + Math.Max(0, (int)(Fleet.Due - DateTime.UtcNow).TotalSeconds) + " S)", 948, 856, 582, 48, 17, () => { Fleet.CallOff(game); Look(true); }); else Hollow("clean now", "SEND THESE BACK NOW", 948, 856, 582, 48, 17, () => Ask("Send them back now?", (n == 1 ? "1 vehicle goes" : n + " vehicles go") + " back to the yard. Anything they carry may be lost.", "SEND BACK", () => Safe(() => { var meant = new HashSet<string>(c.Where(x => x.Remove).Select(x => x.Vehicle.OwnerKey)); var go = Fleet.Choose(Fleet.Current(original), true).Where(x => x.Remove && meant.Contains(x.Vehicle.OwnerKey)).Select(x => x.Vehicle.OwnerKey).ToList(); if (go.Count == 0) throw new Oops("Something changed in the meantime, so nothing was sent back."); Fleet.SendBack(original, go); Say("Sending back " + go.Count); })), n > 0 && !old);
    }

    // ---- zones: what guests may spawn there, and whether the cleanup leaves it alone
    static readonly int[] Rounds = { 5, 10, 15, 20, 30, 40, 50, 75, 100, 150, 200, 300 };
    void NewZone() {
        Safe(() => {
            var live = Fleet.Current(game);
            string site = Core.SiteName(true);
            var me = live.Players.FirstOrDefault(p => p.Place == 0);
            var car = live.Machines.FirstOrDefault(m => m.Driver == 0);
            if (live.State == "guest" || site == "" || site == "Unknown site" || (car == null && me == null))
                throw new Oops("Wait for your site and position, then try again.");
            int x = car == null ? me.X : car.X, z = car == null ? me.Z : car.Z;
            AskLine("Name this place", "Whoever comes into it reads this name in the game, exactly as you type it. Anything can be spawned there until you change that in the list.", "PAD 1 NORTH", "ADD", s => {
                string name = Places.Tidy(s);
                if (name == "") throw new Oops("Give it a name, so that players know where they are.");
                if (Fleet.Current(live).State == "guest" || Core.SiteName(true) != site)
                    throw new Oops("The site changed. Please try again.");
                if (Places.All.Count(p => p.Site == site) >= 60) throw new Oops("There are 60 zones on this site already.");
                Places.All.Add(new Place { Site = site, Name = name, X = x, Z = z, R = 30, Free = true });
                Places.Save();
            }, false, Places.NameMost);
        });
    }
    // the colour of a zone: a click takes the next one
    static Color Shade(string c) { return c == "green" ? Green : c == "orange" ? Orange : c == "red" ? Red : c == "blue" ? Color.FromArgb(74, 144, 226) : Yellow; }
    void Paint_(string id, string colour, float x, float y, Action next) { Box(x, y, 34, 34, 6, Shade(colour), Hot(id) ? White : Edge, Hot(id) ? 2.6f : 1.5f); Spot_(id, x, y, 34, 34, next); }
    void ZonesPage() {
        if (gmOpen) { GridPage(); return; }
        Title("ZONES", 830); GridTabs(); Hollow("zones back", "BACK", 1390, 175, 163, 46, 16, Back); bool old = Older("1.3"), can = !Older("1.6"), live = game != null && game.State != "guest"; string site = live ? Core.SiteName() : ""; T(old ? "This needs Host Tools 1.6. Install or update it on the Mods page first." : !can ? "Zones for light vehicles only need Host Tools 1.6. Update it on the Mods page." : Older("1.7") ? "Update Host Tools on the Mods page, so that the game tells players the name of a zone." : "Whoever comes into a zone reads its name in the game, guests too. Click a name to change it, and its colour for the next one.", text, 18, !can ? Orange : White, 267, 251);
        bool known = live && site != "" && site != "Unknown site";
        var me = live ? game.Players.FirstOrDefault(p => p.Place == 0) : null; var car = live ? game.Machines.FirstOrDefault(m => m.Driver == 0) : null; int x0 = car != null ? car.X : me != null ? me.X : 0, z0 = car != null ? car.Z : me != null ? me.Z : 0;
        Box(267, 279, 1286, 96, 16, Panel_, Edge); N(live && !known ? "Waiting for the site name before you can add a zone." : live ? "You are on " + site + (car != null ? ", in the " + car.Name : ", on foot") : "Load a site and go to the place you want a zone for.", bold, 19, White, 288, 313, 900); T("A zone is a circle around where you are at that moment.", text, 16.5f, Grey, 288, 343); Solid("zone add", "NEW ZONE HERE", 1230, 302, 300, 50, 17, NewZone, known && !old);
        Box(267, 395, 1286, 463, 16, Panel_, Edge); T("Zone", bold, 16, Grey, 288, 419); T("Size", bold, 16, Grey, 694, 419, 1); T("Guests may spawn", bold, 16, Grey, 828, 419); T("No cleanup", bold, 16, Grey, 1226, 419, 1); T("On", bold, 16, Grey, 1332, 419, 1); Rule(288, 440, 1531, 440, Edge);
        var l = Places.All.OrderByDescending(p => p.Site == site).ThenBy(p => p.Site).ThenBy(p => p.Name).ToList(); if (l.Count == 0) T("No zones yet.", text, 17, Grey, 288, 470); const float top = 442, view = 408, row = 54; var clip = g.Clip; var inside = new RectangleF(270, top, 1262, view); int before = spots.Count; g.SetClip(inside);
        for (int i = 0; i < l.Count; i++) {
            float y = top + row / 2 + i * row - Off("zones"); if (y < top - row || y > top + view + row) continue; var p = l[i]; string id = i + " " + p.Name; { var its = p; string rid = "name z" + id; Paint_("colour z" + id, Places.ColourOf(p), 288, y - 17, () => Safe(() => { int at = Array.FindIndex(Places.Colours, c => c[0] == Places.ColourOf(its)); its.Colour = Places.Colours[(at + 1) % Places.Colours.Length][0]; Places.Save(); Look(true); })); N(p.Name, bold, Math.Max(12.5f, Math.Min(18, 18 * 234 / Math.Max(1, Wide(p.Name, bold, 18)))), Hot(rid) ? Yellow : p.On ? White : Grey, 334, y - 11, 236); Spot_(rid, 330, y - 28, 240, 34, () => AskLine("Rename this zone", "Whoever comes into it reads this name in the game, exactly as you type it.", its.Name, "RENAME", v => { var n = Places.Tidy(v); if (n == "") throw new Oops("Give it a name, so that players know where they are."); its.Name = n; Places.Save(); Look(true); }, false, Places.NameMost)); } string far = live && p.Site == site ? ", " + (int)Math.Sqrt((double)(p.X - x0) * (p.X - x0) + (double)(p.Z - z0) * (p.Z - z0)) + " m from you" : ""; N(p.Site + far, text, 15.5f, live && p.Site == site ? Green : Grey, 334, y + 14, 236); Rule(288, y + row / 2, 1531, y + row / 2, Edge);
            Action<Action> set = a => Safe(() => { a(); Places.Save(); Look(true); }); int less = Rounds.LastOrDefault(z => z < p.R), more = Rounds.FirstOrDefault(z => z > p.R); Step("less z" + id, false, 582, y, less != 0, () => set(() => p.R = less)); Box(629, y - 16, 130, 32, 0, Dark, Edge); T(p.R + " m around", bold, 16, p.On ? White : Grey, 694, y, 1); Step("more z" + id, true, 766, y, more != 0, () => set(() => p.R = more));
            Tab("none z" + id, "NOTHING", 828, y - 20, 100, 40, !p.Free && !p.Light, () => set(() => { p.Free = p.Light = false; })); if (can) Tab("light z" + id, "LIGHT ONLY", 934, y - 20, 120, 40, p.Light && !p.Free, () => set(() => { p.Free = false; p.Light = true; })); else { Explain("light z "+id,934,y-20,120,40); Box(934, y - 20, 120, 40, 10, Panel_, Edge); T("LIGHT ONLY", head, 15, p.Light ? Orange : Grey, 994, y, 1); } Tab("free z" + id, "ANYTHING", 1060, y - 20, 106, 40, p.Free, () => set(() => { p.Free = true; p.Light = false; }));
            Toggle("keep z" + id, p.Keep, 1200, y - 14, () => set(() => p.Keep = !p.Keep)); Toggle("on z" + id, p.On, 1306, y - 14, () => set(() => p.On = !p.On)); Hollow("del z" + id, "REMOVE", 1405, y - 20, 126, 40, 15, () => set(() => Places.All.Remove(p)));
        }
        Keep(before, inside); g.Clip = clip; Bar("zones", 1534, top, view, l.Count * row, view);
        var few = Places.Small; int some = few.Count(v => v.Modded); string names = string.Join(", ", few.Where(v => !v.Modded).Select(v => v.Name).ToArray()); N("Light vehicles: " + (names == "" ? "none" : names) + (some == 0 ? "" : some == 1 ? ", and 1 modded one" : ", and " + some + " modded ones") + ".", text, 16.5f, Grey, 267, 882, 1286);
        T("The colour shows here and on Live Dash: yellow information, green safe, blue services, orange caution, red danger. A zone never stops anybody from driving in.", text, 16.5f, Grey, 267, 910);
    }

    // ---- helping a vehicle that lies on its side or is stuck
    int helps = -1; DateTime helpAt;                      // how many the log had when one was asked for, -1: none asked for
    void Help(Core.Machine v, string no) {
        var l = game; if (l == null) return; Ask("Help this vehicle?", Lang.Fill("{0} must be empty. Stand it upright on nearby clear, level ground or move it beside the forward station.", (no == "" ? "" : no + ", ") + v.Name), "STAND IT UP HERE", () => Aid(l, v, no, false)); ask.Also = "TO THE STATION"; ask.DoAlso = () => Aid(l, v, no, true);
    }
    void Aid(Core.LiveGame l, Core.Machine v, string no, bool station) { Safe(() => { if (helps < 0) helps = Core.Helps().Count; helpAt = DateTime.UtcNow; Fleet.Help(l, v.Serial, station); Say(Lang.Fill("Helping {0}", v.Name)); }); }
    void Helping() {                                      // every second: did the game do it?
        if (helps < 0) return; var l = Core.Helps(); if (l.Count < helps) helps = l.Count; while (helps >= 0 && helps < l.Count) { var h = l[helps++]; helpAt = DateTime.UtcNow; Say(h[2] == "" ? h[3] == "stood up" ? h[0] + " is back on its wheels" : h[0] + " is beside the station" : h[0] + " was not moved: " + h[2]); Journal.Add("recovery", h[1] == "nobody" ? "" : h[1], h[0], "", h[2] == "" ? "ok" : "failed", h[2] != "" ? h[2] : h[3] == "stood up" ? "back on its wheels" : "to the station", "Host"); }
        if (DateTime.UtcNow - helpAt > TimeSpan.FromSeconds(20)) helps = -1;
    }

    // ---- saying something to the guests
    void Tell(int place, string name, string words, Core.LiveGame original = null) {     // place -1: everybody
        string s = Speech.Clean(words); if (s == "") throw new Oops("Write something first."); var l = original ?? game; if (l == null || l.State != "hosting" || place >= 0 && !l.Players.Any(p => p.Place == place)) throw new Oops(place < 0 ? "You are not hosting a game right now." : name + " is not in your game any more."); if (!l.Players.Any(p => p.Place != 0)) throw new Oops("There is nobody in your game to read it yet.");
        if (DateTime.UtcNow - toldAt < TimeSpan.FromSeconds(5)) throw new Oops("Wait a few seconds, so that they can read the one before."); Fleet.Tell(l, place, s); toldAt = DateTime.UtcNow; Journal.Add("message", place < 0 ? "" : name, "", "", "ok", s, "Host"); Say(place < 0 ? "Sent to everybody: " + s : "Sent to " + name + ": " + s);
    }
    DateTime toldAt = DateTime.MinValue;
    void Write(int place, string name) { var original = game; AskLine(place < 0 ? "A message to everybody" : "A message to " + name, "It shows on " + (place < 0 ? "every guest's" : "their") + " screen for about 13 seconds and begins with \"Host:\". They need no mods for it.", "", "SEND", s => Tell(place, name, s, original), false, Speech.Most); }
    void SayPage() {
        Title("MESSAGES", 1370); Hollow("say back", "BACK", 1390, 175, 163, 46, 16, Back); bool old = Older("1.5"), live = !old && game != null && game.State == "hosting"; int n = live ? game.Players.Count(p => p.Place != 0) : 0; T(old ? "This needs Host Tools 1.5. Click CHECK FOR UPDATES first." : quiet ? status : "Shows on the screens of your guests for about 13 seconds. They need no mods for it.", text, 18, old ? Orange : quiet ? Yellow : White, 267, 251);
        Box(267, 279, 1286, 96, 16, Panel_, Edge); Dot(294, 327, n > 0 ? Green : Grey); T(!live ? "You are not hosting a game right now." : n == 0 ? "Nobody has joined your game yet." : n == 1 ? "1 guest will see it." : n + " guests will see it.", bold, 19, White, 311, 327); Solid("say new", "WRITE A MESSAGE", 1230, 302, 300, 50, 17, () => Write(-1, ""), n > 0);
        Box(267, 395, 1286, 365, 16, Panel_, Edge); T("READY TO SEND", head, 23, White, 288, 429); var l = Speech.Now.Ready; Hollow("say add", "ADD ONE", 1400, 409, 130, 40, 15, () => AskLine("A message to keep", "It stays on this list, so that you can send it with one click.", "", "ADD", s => { s = Speech.Clean(s); if (s == "") throw new Oops("Write something first."); Speech.Now.Ready.Insert(0, s); Speech.Save(); }, false, Speech.Most), l.Count < 50); Rule(288, 460, 1531, 460, Edge);
        if (l.Count == 0) T("Nothing here yet.", text, 17, Grey, 288, 490); const float top = 462, view = 290, row = 58; var clip = g.Clip; var inside = new RectangleF(270, top, 1262, view); int before = spots.Count; g.SetClip(inside);
        for (int i = 0; i < l.Count; i++) {
            float y = top + row / 2 + i * row - Off("say"); if (y < top - row || y > top + view + row) continue; int k = i; string s = l[i]; N(s, text, 18, White, 288, y, 830); Rule(288, y + row / 2, 1531, y + row / 2, Edge);
            Solid("say send " + i, "SEND", 1140, y - 20, 110, 40, 15, () => Safe(() => Tell(-1, "", s)), n > 0); Hollow("say edit " + i, "CHANGE", 1262, y - 20, 116, 40, 15, () => AskLine("Change this message", "Up to " + Speech.Most + " letters.", s, "SAVE", z => { z = Speech.Clean(z); if (z == "") throw new Oops("Write something first."); if (k < Speech.Now.Ready.Count) Speech.Now.Ready[k] = z; Speech.Save(); }, false, Speech.Most)); Hollow("say del " + i, "REMOVE", 1390, y - 20, 126, 40, 15, () => Safe(() => { if (k < Speech.Now.Ready.Count) Speech.Now.Ready.RemoveAt(k); Speech.Save(); Look(true); }));
        }
        Keep(before, inside); g.Clip = clip; Bar("say", 1534, top, view, l.Count * row, view);
        bool on = Speech.Now.Greets; Box(267, 780, 1286, 140, 16, Panel_, on && !old ? Green : Edge); T("WELCOME", head, 23, White, 288, 814); T("Whoever joins sees this after about 20 seconds.", text, 17, Grey, 424, 815); Toggle("say greet", on, 1478, 800, () => Safe(() => { Speech.Now.Greets = !on; Speech.Save(); Look(true); })); Rule(288, 844, 1531, 844, Edge);
        N(Speech.Now.Welcome == "" ? "Nothing written yet." : Speech.Now.Welcome, text, 18, on ? White : Grey, 288, 882, 1080); Hollow("say welcome", "CHANGE", 1400, 862, 130, 40, 15, () => AskLine("The welcome message", "For example a rule of yours, or what Q gives them.", Speech.Now.Welcome, "SAVE", s => { Speech.Now.Welcome = Speech.Clean(s); Speech.Save(); }, false, Speech.Most));
    }

    // ---- Discord
    void DiscordPage() {
        Title("DISCORD MESSAGES", 1370); Hollow("discord back", "BACK", 1390, 175, 163, 46, 16, Back); var s = Hook.Settings; T("Posts to a channel of your own Discord server. Off until you set it up.", text, 18, White, 267, 251);
        Box(267, 279, 1286, 190, 16, Panel_, s.Enabled && Hook.Ready ? Green : Edge); T("Send messages", bold, 20, White, 288, 316); T(!Hook.Ready ? "First add a webhook address below." : !s.Enabled ? "Off. Nothing is sent." : Hook.Problem != "" ? Hook.Problem : "On.", text, 17, !s.Enabled || !Hook.Ready ? Grey : Hook.Problem != "" ? Orange : Green, 288, 343); if (!Hook.Ready) Explain("discord on",288,292,1242,62); else Toggle("discord on", s.Enabled, 1478, 316, () => Safe(() => { s.Enabled = !s.Enabled; Hook.Save(); Look(true); })); Rule(288, 370, 1530, 370, Edge);
        T("Webhook address", bold, 18, White, 288, 402); T(Hook.Ready ? "Kept on this PC, locked to your Windows account. It is never shown again." : "Anyone who has it can post in that channel, so treat it like a password.", text, 16, Grey, 288, 430);
        Hollow("hook set", Hook.Ready ? "CHANGE" : "ADD ADDRESS", 1000, 392, 176, 46, 15.5f, () => AskLine("Webhook address", "In Discord: Server Settings, Integrations, Webhooks, New Webhook, Copy Webhook URL. Then paste it here with Ctrl+V.", "", "SAVE", a => { Hook.SetAddress(a); Say("The address was saved"); }, true)); Hollow("hook test", "SEND A TEST", 1188, 392, 176, 46, 15.5f, () => { string bad = ""; Run("Asking Discord", say => { say("Asking Discord", 50); bad = Hook.Test(); }, () => Ask(bad == "" ? "It works" : "That did not work", bad == "" ? "A test message is in your channel now." : bad, "OK", null)); }, Hook.Ready && !busy); Hollow("hook gone", "REMOVE", 1376, 392, 154, 46, 15.5f, () => Safe(() => { s.ProtectedWebhook = ""; s.Enabled = false; Hook.Save(); Look(true); }), Hook.Ready);
        Box(267, 489, 1286, 340, 16, Panel_, Edge); T("WHAT TO SEND", head, 22, White, 288, 521); for (int i = 0; i < Hook.Kinds.Length; i++) { string k = Hook.Kinds[i][0]; float y = 565 + i * 44; bool on; s.Categories.TryGetValue(k, out on); T(Hook.Kinds[i][1], text, 18, White, 288, y); Toggle("send " + k, on, 1478, y - 14, () => Safe(() => { s.Categories[k] = !on; Hook.Save(); Look(true); })); if (i < Hook.Kinds.Length - 1) Rule(288, y + 22, 1530, y + 22, Edge); }
        T("Messages hold the host's name, the site and numbers. The names of your guests and Steam accounts are never sent, unless you write them in a handover note.", text, 16.5f, Grey, 267, 860);
    }
}
