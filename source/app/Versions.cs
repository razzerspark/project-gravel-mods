// Project Gravel Mod Manager: going back to an earlier version, control by keyboard, and high contrast.
// Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Window {
    // the start of a long text, up to a whole word: there is room for four lines
    static string Short(string s, int most) { if (s.Length <= most) return s; int i = s.LastIndexOf(' ', most); return s.Substring(0, i < 1 ? most : i).TrimEnd(',', '.', ';', ':') + "..."; }
    // ---- Versions: this one, a newer one when there is one, and those from before
    void VersionsPage() {
        Title("VERSIONS", 760); Tab("patch versions","VERSIONS",780,175,240,46,!patchOpen,() => PatchTab(false)); Tab("patch notes","PATCH NOTES",1032,175,305,46,patchOpen,() => PatchTab(true)); Hollow("versions back", "BACK", 1390, 175, 163, 46, 16, Back); if (patchOpen) { PatchPage(); return; } T(busy ? status : quiet ? status : "Something wrong with the newest one? Go back to one that worked for you. Your saves are never touched.", text, 18, busy || quiet ? Yellow : White, 267, 251);
        Box(267, 281, 1286, 112, 16, Panel_, Green); T(Core.Version, head, 30, White, 288, 318); T("You have this one", bold, 16, Green, 288, 353); Words(Core.Book.AppVersion == Core.Version && Core.Book.News != "" ? Core.Book.News : "", text, 16.5f, White, 520, 300, 700);
        if (ready != "") Solid("versions update", ready, 1268, 312, 262, 50, 16.5f, CheckAll, !busy); else if (Core.Compare(Core.Version, Core.Book.AppVersion) > 0) Hollow("versions public", "GO BACK TO " + Core.Book.AppVersion, 1268, 312, 262, 50, 16, () => GoBackTo(Core.Newest, true), !busy); else T(Core.Beta ? "Newest test version" : "The newest", bold, 17, Grey, 1530, 337, 2);
        bool beta = Core.Beta; Box(267, 409, 1286, 76, 16, Panel_, beta ? Yellow : Edge); T("Get test versions", bold, 20, White, 288, 434); T(beta ? "You get new versions first, before everybody else. They are less tested. Switch it off whenever you like." : "New versions reach you first, before everybody else. They are less tested, so expect a fault now and then.", text, 16.5f, Grey, 288, 463); T(beta ? "On" : "Off", bold, 18, beta ? Yellow : Grey, 1462, 447, 2); Toggle("beta on", beta, 1478, 433, () => BetaOn(!beta));
        var l = Core.Book.Older.Where(r => Core.Compare(r.Version, Core.Version) < 0).OrderByDescending(r => r, Comparer<Release>.Create((a, b) => Core.Compare(a.Version, b.Version))).ToList(); Box(267, 501, 1286, 379, 16, Panel_, Edge); if (l.Count == 0) T("There is no earlier version to go back to yet.", text, 17, Grey, 288, 534);
        const float top = 508, view = 365, row = 130; var clip = g.Clip; var inside = new RectangleF(270, top, 1262, view); int before = spots.Count; g.SetClip(inside);
        for (int i = 0; i < l.Count; i++) {
            float y = top + i * row - Off("versions"); if (y + row < top || y > top + view) continue; var r = l[i]; T(r.Version, head, 26, White, 288, y + 34); T(r.Day, text, 15.5f, Grey, 288, y + 66); Words(Short(r.News, 330), text, 15.5f, White, 520, y + 14, 700); var mods = Differ(r); N(mods.Count == 0 ? "Your mods are the ones of this version" : "Its mods: " + string.Join(", ", mods.Select(m => m.Name + " " + m.Version).ToArray()), text, 15.5f, mods.Count == 0 ? Grey : Yellow, 288, y + 110, 900); Rule(288, y + row, 1531, y + row, Edge);
            Solid("go back " + r.Version, "GO BACK TO " + r.Version, 1268, y + 18, 262, 42, 16, () => GoBackTo(r, true), !busy); Hollow("only mods " + r.Version, "ONLY ITS MODS", 1268, y + 70, 262, 38, 15, () => GoBackTo(r, false), !busy && mods.Count > 0);
        }
        Keep(before, inside); g.Clip = clip; Bar("versions", 1534, top, view, l.Count * row, view);
        T("An earlier version does not know the newest settings. Yours are kept on this PC first, in the app's folder under \"kept\".", text, 16.5f, Grey, 267, 909); Hollow("versions folder", "OPEN FOLDER", 1370, 890, 183, 42, 15, () => Safe(() => { var d = Path.Combine(Core.Home, "kept"); Directory.CreateDirectory(d); Core.Open(d); }));
    }
    void BetaOn(bool on) {
        if (busy) return; Action go = () => Run(on ? "Looking for test versions" : "Looking for the public version", say => { say(on ? "Looking for test versions" : "Looking for the public version", 40); Core.SwitchBeta(on); }, () => {
            Look(true); if (on) { if (Core.AppOld || Core.Game != "" && Core.Old().Any(Core.Fits)) return;      // the usual question about a new version comes by itself
                Ask("You are in", "You have the newest test version already. When there is another one, this app tells you, just as it does now.", "OK", null); return; }
            if (Core.Compare(Core.Version, Core.Book.AppVersion) > 0) Ask("Back to public versions", "You have test version " + Core.Version + " and the public one is " + Core.Book.AppVersion + ". You can keep yours until the public one catches up, or go back now.", "GO BACK TO " + Core.Book.AppVersion, () => GoBackTo(Core.Newest, true), "KEEP IT"); else Ask("Back to public versions", "From now on you get the public versions only.", "OK", null);
        });
        if (on) Ask("Get test versions?", "You get new versions of this app and its mods before everybody else, in the same way as now: the app tells you, and you click UPDATE. They can have faults, so report what you find. You can switch it off here at any time. Your saves and settings stay.", "YES, COUNT ME IN", go); else go();
    }
    // the mods that are installed, but not in the version of that release
    static List<Mod> Differ(Release r) { return Core.Game == "" ? new List<Mod>() : r.Mods.Values.Where(m => { var v = Core.Installed(m.Id); return v != "" && v != m.Version; }).ToList(); }
    void GoBackTo(Release r, bool app) {
        var mods = Differ(r); if (mods.Count > 0 && running) { Ask("Close Dirt Town first", "Save your game and close Dirt Town, then try again. Nothing was changed.", "OK", null); return; } var no = mods.Where(m => !Core.Fits(m)).ToList(); if (no.Count > 0) { Ask("That does not fit your game", string.Join(", ", no.Select(m => m.Name + " " + m.Version).ToArray()) + " was made for another version of Dirt Town and would not start. Nothing was changed.", "OK", null); return; }
        string what = mods.Count == 0 ? "" : string.Join(", ", mods.Select(m => m.Name + " " + m.Version).ToArray()); Ask(app ? "Go back to " + r.Version + "?" : "Only the mods of " + r.Version + "?",
            (app ? "This app becomes " + r.Version + (mods.Count == 0 ? "." : ", and your mods " + what + ".") + " What came after it is gone until you update again." : "Your mods become " + what + ". This app stays as it is.") + " Your saves are backed up first, and so are the app's own settings.", "GO BACK", () => {
            byte[] exe = null; Run("Getting " + r.Version, say => { if (app) try { exe = Core.GetApp(r.File, r.Sha, say); } catch (Oops e) { throw new Oops(e.Message.StartsWith("There is nothing") ? r.Version + " cannot be downloaded at the moment. Nothing was changed." : e.Message + " Nothing was changed."); } Core.KeepOwn(app ? "before " + r.Version : "before the mods of " + r.Version); }, () => {      // everything is here before anything changes
                Action last = () => { Core.Set["told"] = Core.Book.Number.ToString(); Safe(Core.SaveSettings); if (!app) { Look(true); Say("Your mods are those of " + r.Version + " now"); return; }
                    Run("Changing this app", say => { say("Changing this app", 60); Core.PutApp(exe); }, () => Ask("You are back on " + r.Version, "It starts after a restart. To come back later, click CHECK FOR UPDATES.", "RESTART", () => { Process.Start(Application.ExecutablePath, "--after-update"); Close(); }, "LATER")); };
                if (mods.Count == 0) last(); else Do(mods, last);
            });
        });
    }

    // ---- everything by keyboard: Tab and Shift+Tab go from one thing to the next, Enter or Space presses it
    string focus = ""; int first; RectangleF focusAt;      // first: where the page begins, after the menu
    List<Spot> Reach() {
        var order = spots.Where(s => !s.Drag && s.Bar == null && s.Do != null && s.Id != "min").ToList();
        // Keep the selected section and its tools together in both Tab directions.
        if (ask == null && page != "help") {
            string current = "nav " + ActiveSection().Id;
            int at = order.FindIndex(s => s.Id == current);
            if (at >= 0) {
                var tools = order.FindAll(s => s.Id.StartsWith("tool "));
                order.RemoveAll(s => s.Id.StartsWith("tool "));
                order.InsertRange(at + 1, tools);
            }
        }
        return order;
    }
    void Next(bool back) {
        var l = Reach(); if (l.Count == 0) return; if (ActiveControl != null) { ActiveControl = null; Focus(); } int at = l.FindIndex(s => s.Id == focus);
        if (at < 0) { int start = l.FindIndex(s => spots.IndexOf(s) >= first); if (start < 0) start = 0; at = focus != "" && focusAt.Width > 0 ? l.IndexOf(l.OrderBy(s => Math.Abs(s.At.X - focusAt.X) + Math.Abs(s.At.Y - focusAt.Y)).First()) : back ? (start + l.Count - 1) % l.Count : start; }      // what was there has gone, as after scrolling: the nearest to it
        else at = (at + (back ? l.Count - 1 : 1)) % l.Count; focus = l[at].Id; focusAt = l[at].At; Invalidate();
    }
    void Press() { var s = Reach().FirstOrDefault(x => x.Id == focus); if (s == null) return; if (ask != null) { ask = null; focus = ""; } string was = page; Invalidate(); s.Do(); if (page != was || ask != null) focus = ""; }
    void Ring() {                                         // drawn last, over everything
        if (focus == "") return; var s = Reach().FirstOrDefault(x => x.Id == focus); if (s == null) return; focusAt = s.At; g.ResetTransform(); g.Plain(); using (var p = new Pen(Dark, 7)) g.DrawRectangle(p, s.At.X - 3, s.At.Y - 3, s.At.Width + 6, s.At.Height + 6); using (var p = new Pen(White, 3)) g.DrawRectangle(p, s.At.X - 3, s.At.Y - 3, s.At.Width + 6, s.At.Height + 6);
    }
    bool ByKeys(Keys k) {                                 // true: it was one of these
        var c = k & Keys.KeyCode; bool ctrl = (k & Keys.Control) != 0, typing = ActiveControl != null; if (catching != "" || (k & Keys.Alt) != 0) return false;
        if (c == Keys.Tab && !ctrl) { Next((k & Keys.Shift) != 0); return true; } if ((c == Keys.Enter || c == Keys.Space && !typing) && focus != "" && Reach().Any(s => s.Id == focus)) { Press(); return true; }
        if (page == "card" && focus == "card" && ask == null && (c == Keys.Left || c == Keys.Right || c == Keys.Up || c == Keys.Down)) { var p = Place_() ?? new float[] { 50, 100 }; Put_(Math.Max(0, Math.Min(100, p[0] + (c == Keys.Left ? -5 : c == Keys.Right ? 5 : 0))), Math.Max(0, Math.Min(100, p[1] + (c == Keys.Up ? -5 : c == Keys.Down ? 5 : 0)))); return true; }
        if (ask != null || !ctrl) return false;
        int n = c >= Keys.D0 && c <= Keys.D9 ? c - Keys.D0 : c >= Keys.NumPad0 && c <= Keys.NumPad9 ? c - Keys.NumPad0 : -1;
        if (n >= 0) {
            var item = n == 0 ? sections.Last() : VisibleSections().ElementAtOrDefault(n - 1);
            if (item != null) {
                Root(item.Id);
                focus = "nav " + item.Id;
                Invalidate();
            }
            return true;
        }
        if (c == Keys.H) { Go("help"); return true; } if (c == Keys.F && box.Visible) { focus = ""; box.Focus(); box.SelectAll(); Invalidate(); return true; } return false;
    }

    // ---- high contrast: black, white and a bright yellow, with lines that one can see
    static void Contrast(bool on) {
        Dark = on ? Color.Black : Color.FromArgb(11, 12, 15); Panel_ = on ? Color.FromArgb(10, 10, 10) : Color.FromArgb(38, 40, 45); Edge = on ? Color.FromArgb(150, 150, 150) : Color.FromArgb(67, 70, 77); Yellow = on ? Color.FromArgb(255, 221, 0) : Color.FromArgb(255, 186, 0); Bright = on ? Color.White : Color.FromArgb(255, 208, 77); White = on ? Color.White : Color.FromArgb(255, 248, 230);
        Grey = on ? Color.FromArgb(222, 222, 222) : Color.FromArgb(160, 164, 171); Faint = on ? Color.FromArgb(70, 70, 0) : Color.FromArgb(52, 55, 62); Green = on ? Color.FromArgb(90, 255, 120) : Color.FromArgb(77, 184, 92); Red = on ? Color.FromArgb(255, 125, 105) : Color.FromArgb(232, 85, 62); Orange = on ? Color.FromArgb(255, 180, 70) : Color.FromArgb(245, 154, 27);
    }
    void Colours() { Contrast(Core.On(Core.Set["contrast"])); BackColor = Dark; box.BackColor = ink.BackColor = Dark; box.ForeColor = ink.ForeColor = White; foreach (var p in pics.Values.ToList()) if (p != null) p.Dispose(); pics.Clear(); Invalidate(); }

    // ---- History by day, and of one vehicle
    int days; DateTime day = DateTime.MinValue; string carSession = "", carNo = "", carName = "";      // days: 0 for all time, -1 for one day
    void OfCar(string session, string no, string name) { events = true; carSession = session; carNo = no; carName = name; kindOf = "ALL"; days = 0; shownFor = ""; scroll["history"] = 0; }
    void Span(out DateTime? from, out DateTime? to) { var now = DateTime.Now.Date; from = days == 0 ? (DateTime?)null : days < 0 ? day.ToUniversalTime() : now.AddDays(1 - days).ToUniversalTime(); to = days < 0 ? day.AddDays(1).ToUniversalTime().AddTicks(-1) : (DateTime?)null; }
    string SpanMark() { return days + "|" + day.Ticks + "|" + DateTime.Now.Date.Ticks + "|" + carSession + "|" + carNo; }
    void SpanRow(float y) {
        float x = 470; foreach (int n in new[] { 0, 1, 7, 30 }) { int m = n; string t = n == 0 ? "ALL TIME" : n == 1 ? "TODAY" : n + " DAYS"; float w = n == 0 ? 112 : 96; Tab("days " + n, t, x, y, w, 46, days == n, () => { days = m; scroll["history"] = 0; Invalidate(); }); x += w + 8; }
        x += 16; bool one = days < 0; Arrow("day less", false, x, y + 23, true, () => OtherDay(-1)); Box(x + 48, y + 3, 176, 40, 0, Hot("day") ? Faint : Dark, one ? Yellow : Edge); T(one ? day.ToString("d MMM yyyy", En) : "One day", bold, 16.5f, one ? White : Grey, x + 136, y + 23, 1); Spot_("day", x + 48, y + 3, 176, 40, () => AskLine("Which day?", "Write it like 24 Dec, 24 Dec 2026, 24/12/2026 or yesterday.", one ? day.ToString("d MMM yyyy", En) : "", "SHOW", s => { var d = DayOf(s, DateTime.Now); if (d == null) throw new Oops("I could not read that. Write it like 24 Dec or 24/12/2026."); days = -1; day = d.Value; scroll["history"] = 0; }, false, 30)); Arrow("day more", true, x + 232, y + 23, one && day < DateTime.Now.Date, () => OtherDay(1));
    }
    static readonly System.Globalization.CultureInfo En = System.Globalization.CultureInfo.InvariantCulture;
    // the nearest day before or after this one on which something happened
    void OtherDay(int way) {
        var from = days < 0 ? day : DateTime.Now.Date.AddDays(1); var l = new List<DateTime>(); try { if (Journal.Store != null) { Journal.Store.Flush(); l = Journal.Store.Find(new ProjectGravel.ActivityQuery { Take = 100000 }).Events.Select(e => e.Utc.ToLocalTime().Date).Distinct().ToList(); } } catch { }
        var to = way < 0 ? l.Where(d => d < from).DefaultIfEmpty(DateTime.MinValue).Max() : l.Where(d => d > from).DefaultIfEmpty(DateTime.MinValue).Min(); if (to == DateTime.MinValue) { Say(way < 0 ? "Nothing happened before that" : "Nothing happened after that"); return; } days = -1; day = to; scroll["history"] = 0; Invalidate();
    }
    static DateTime? DayOf(string s, DateTime now) {
        s = System.Text.RegularExpressions.Regex.Replace((s ?? "").Trim().ToLowerInvariant(), @"\s+", " "); if (s == "today") return now.Date; if (s == "yesterday") return now.Date.AddDays(-1); DateTime d;
        if (DateTime.TryParseExact(s, new[] { "d MMM yyyy", "d MMMM yyyy", "d/M/yyyy", "d.M.yyyy", "d-M-yyyy", "yyyy-M-d", "d/M/yy", "MMM d yyyy" }, En, System.Globalization.DateTimeStyles.None, out d)) return d.Year < 2000 ? (DateTime?)null : d;
        foreach (var f in new[] { "d MMM yyyy", "d MMMM yyyy", "d/M/yyyy", "d.M.yyyy", "MMM d yyyy" }) { string sep = f.Contains("/") ? "/" : f.Contains(".") ? "." : " "; if (DateTime.TryParseExact(s + sep + now.Year, f, En, System.Globalization.DateTimeStyles.None, out d) || DateTime.TryParseExact(s + sep + (now.Year - 1), f, En, System.Globalization.DateTimeStyles.None, out d)) return d > now.Date ? d.AddYears(-1) : d; } return null;      // without a year: the last time it was that day
    }
}
