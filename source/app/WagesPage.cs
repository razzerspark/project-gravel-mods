// The pages about pay: Jobs under Site rules, the job drop-down on All players, the wish to be paid on Crew Sync, My pay, and why not everybody can
// be paid. What stands behind them is in Wages.cs. Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

partial class Window {
    const string RepoLink = "https://github.com/razzerspark/project-gravel-mods";
    void PaySet(Action change) { Safe(() => { change(); Wages.Save(); Look(true); }); }
    static string Mins(int m) { return m == 1 ? "1 minute" : m == 60 ? "1 hour" : m + " minutes"; }
    static string Rate(int much, int minutes) { return Lang.Fill("{0} / {1} min", Wages.Dollars(much), minutes); }
    void Chooser(string id, string shown, int now, int[] steps, float x, float y, float w, Action<int> put, Action type) {      // less, what it is, more. A click on what it is lets you type it, where that makes sense
        int less = steps.LastOrDefault(z => z < now), more = steps.FirstOrDefault(z => z > now); Step("less " + id, false, x, y, less > 0, () => put(less));
        string own = "own " + id; bool hot = type != null && Hot(own); Box(x + 48, y - 16, w, 32, 0, Dark, hot ? Yellow : Edge); T(shown, bold, 17, Yellow, x + 48 + w / 2, y, 1, w - 12); if (type != null) Spot_(own, x + 48, y - 18, w, 36, type); Step("more " + id, true, x + 48 + w + 10, y, more > 0, () => put(more));
    }
    void AskMuch() {
        AskLine("How much each payday?", "Whole dollars, for example 100 or 2500.", Wages.Set.Much.ToString(CultureInfo.InvariantCulture), "SAVE", s => { int n = Wages.Read(s); if (n < 1) throw new Oops("I could not read that. Write a whole number, like 100 or 2500. Nothing was changed."); Wages.Set.Much = n; Wages.Save(); Look(true); }, false, 12);
    }
    void AskMuchFor(string key, string name) {
        int m = Wages.Of(key).Much; AskLine(Lang.Fill("Pay for {0}", name), "Whole dollars each payday. 0 means not paid. Leave it empty for the same as everybody.", m < 0 ? "" : m.ToString(CultureInfo.InvariantCulture), "SAVE", s => { int n = s.Trim() == "" ? -1 : Wages.Read(s); if (n < 0 && s.Trim() != "") throw new Oops("I could not read that. Write a whole number, like 100 or 2500. Nothing was changed."); var w = Wages.Of(key, true); w.Name = name; w.Much = n; Wages.Save(); Look(true); }, false, 12);
    }
    // why nobody can be paid right now: what to say, the button, and where it leads. null: all is well
    string[] PayTrouble() {
        if (Core.Installed(Crew.ModId) == "") return new[] { "Pay goes through Crew Sync. Install it first.", "GET CREW SYNC", "mods" };
        if (CrewOld) return new[] { "Your Crew Sync is too old for pay. Update it on the Mods page.", "OPEN MODS", "mods" };
        if (!Crew.Set.Share) return new[] { "Sharing is off in Crew Sync, so nobody can say yes.", "OPEN CREW SYNC", "crew" };
        if (game == null || game.State == "guest" || !Crew.Alive) return new[] { "Host a game with Crew Sync running, and pay starts by itself.", "", "" };
        if (!Wages.ModPays) return new[] { "Your Crew Sync is too old for pay. Update it on the Mods page.", "OPEN MODS", "mods" };
        if (Wages.Purse == null) return new[] { "Your money in the game was not found, so nobody can be paid.", "", "" };
        return null;
    }

    // ---- Site rules, Jobs
    void JobsPage() {
        var s = Wages.Set; Title("JOBS", 1370); Hollow("jobs back", "BACK", 1390, 175, 163, 46, 16, Back); T("Pay the players in your game, for role play. Everybody chooses for themselves whether they want it.", text, 18, White, 267, 251);
        // on or off, how much, how often
        Box(267, 279, 1286, 142, 16, Panel_, s.On ? Yellow : Edge, s.On ? 2 : 1.5f); T("ENABLE PAYING PLAYERS", head, 20, White, 290, 309); T(s.On ? "On. A job and a salary are in Players, All players." : "Off. Nobody is paid.", text, 16.5f, s.On ? Green : Grey, 290, 336);
        Toggle("pay on", s.On, 1478, 304, () => { if (s.On) PaySet(() => s.On = false); else Ask("This is for role play", "It is a wage for doing a job, not a money glitch. Your own money stays as it is. Please do not use it to boost numbers: that ruins the experience. Some players like to earn it all themselves, so it is always their choice.", "SWITCH IT ON", () => PaySet(() => s.On = true)); }); Rule(290, 358, 1530, 358, Edge);
        { float x = T("Each player gets", text, 18.5f, White, 290, 390) + 22; Chooser("pay much", Wages.Dollars(s.Much), s.Much, Wages.Sums, x, 390, 130, n => PaySet(() => s.Much = n), AskMuch); x = T("every", text, 18.5f, White, x + 246, 390) + 22; Chooser("pay every", Mins(s.Minutes), s.Minutes, Wages.Every, x, 390, 130, n => PaySet(() => s.Minutes = n), null); T("Click the amount to type your own.", text, 16, Grey, 1530, 390, 2, 330); }
        // away from the keyboard
        Box(267, 431, 1286, 142, 16, Panel_, Edge); T("PAY PLAYERS WHEN AFK", head, 20, White, 290, 461); T(s.WhenAfk ? "Yes. You get a lunch break alert, and only you can pause their pay." : "No. Their pay pauses by itself, and goes on when they move.", text, 16.5f, Grey, 290, 488); Toggle("pay afk", s.WhenAfk, 1478, 456, () => PaySet(() => s.WhenAfk = !s.WhenAfk)); Rule(290, 510, 1530, 510, Edge);
        { float x = T("AFK means not moved for", text, 18.5f, White, 290, 542) + 22; Chooser("pay away", Mins(s.Afk), s.Afk, Wages.Aways, x, 542, 130, n => PaySet(() => s.Afk = n), null); T("Digging on one spot can look the same.", text, 16, Grey, 1530, 542, 2, 420); }
        // the money itself
        var bad = PayTrouble(); bool sure = s.Checked != "" && s.Checked == Wages.Version(); Box(267, 583, 1286, 84, 16, Panel_, bad == null && !sure ? Yellow : Edge, bad == null && !sure ? 2 : 1.5f); T("YOUR MONEY IN THE GAME", head, 18, White, 290, 606);
        if (bad != null) { T(bad[0], text, 17.5f, Orange, 290, 640, 0, 960); if (bad[1] != "") Solid("pay fix", bad[1], 1290, 602, 240, 46, 15.5f, () => Go(bad[2])); }
        else {
            T(Wages.Dollars(Wages.Purse.Value), bold, 26, Yellow, 290, 641); float x = 322 + Wide(Wages.Dollars(Wages.Purse.Value), bold, 26);
            if (sure) { T(s.Real ? "Checked. Wages come out of this." : "Checked. Wages do not touch it.", text, 17, s.Real ? Orange : Green, x, 641); Hollow("pay recheck", "CHECK AGAIN", 1370, 602, 160, 46, 15, () => PaySet(() => s.Checked = "")); }
            else { T("Is this what you have in the game? Nobody is paid until you say yes.", text, 16.5f, White, x, 641, 0, 1035 - x); Solid("pay right", "YES, IT MATCHES", 1050, 602, 230, 46, 15.5f, () => PaySet(() => s.Checked = Wages.Version())); Hollow("pay wrong", "NO, IT IS WRONG", 1300, 602, 230, 46, 15.5f, () => PaySet(() => { s.On = false; s.Checked = ""; Ask("Then pay stays off", "Your money was not touched. Please make a report, so that this can be fixed.", "MAKE A REPORT", OpenReport); })); }
        }
        // the host's own wage, and the red one: their money really goes down
        Box(267, 677, 638, 84, 16, Panel_, s.Own ? Yellow : Edge, s.Own ? 2 : 1.5f); T("PAY ME TOO", head, 18, White, 290, 702); T(s.Own ? "On. The same wage, while somebody plays with you." : "Off. You work for free.", text, 16, s.Own ? Green : Grey, 290, 734, 0, 500); Toggle("pay own", s.Own, 830, 705, () => PaySet(() => s.Own = !s.Own));
        Box(915, 677, 638, 84, 16, Panel_, Red, s.Real ? 2.6f : 1.5f); T("EXTREME ROLE PLAY", head, 18, Red, 938, 702); T(s.Real ? "On. Your own money goes down with every wage." : "Off. Your own money stays as it is.", text, 16, s.Real ? Orange : Grey, 938, 734, 0, 400);
        if (s.Real) Hollow("pay real", "SWITCH IT OFF", 1348, 696, 182, 46, 15, () => PaySet(() => s.Real = false)); else { bool hot = Hot("pay real"); Box(1348, 702, 182, 34, 9, hot ? Color.FromArgb(255, 120, 110) : Red, null); T("MY MONEY GOES DOWN", head, 13.5f, Dark, 1439, 719, 1, 168); Spot_("pay real", 1348, 696, 182, 46, () => Ask("Are you sure?", "Every wage then comes out of your own money in the game, for real. You also need money for vehicles. When it runs out, nobody is paid any more, and you may not be able to get vehicles. This is only for extreme role play.", "YES, TAKE MY MONEY", () => PaySet(() => s.Real = true), "NO THANKS")); }
        // the name on the payslip, and the books
        Box(267, 771, 638, 72, 16, Panel_, Edge); T("YOUR NAME ON THE PAYSLIP", head, 16.5f, White, 290, 793); N(Wages.Payer == "" ? Lang.Of("The host") : Wages.Payer, bold, 18, Yellow, 290, 821, 400); Hollow("pay name", "CHANGE", 760, 784, 122, 46, 15, () => AskLine("Your name on the payslip", "Players see it beside the money you pay them. Leave it empty for your Steam name.", s.Name, "SAVE", n => { s.Name = Places.Tidy(n); Wages.Save(); Look(true); }, false, 30));
        Box(915, 771, 638, 72, 16, Panel_, Edge); T("PAID OUT SO FAR", head, 16.5f, White, 938, 793); T(Wages.Dollars(Wages.Total(true)), bold, 18, Yellow, 938, 821); Hollow("pay history", "HISTORY", 1408, 784, 122, 46, 15, () => { payOut = true; Go("mypay"); });
        // who can be paid
        Box(267, 853, 1286, 68, 16, Panel_, Edge); T("To be paid, a player needs Project Gravel on their own PC.", bold, 17.5f, White, 290, 875, 0, 1050); T("Their money is kept in their own game, so only their app can add it.", text, 16, Grey, 290, 900, 0, 1050); Hollow("pay why", "WHY?", 1408, 864, 122, 46, 15, () => Go("whypay"));
    }

    // ---- All players, with pay switched on: a job, a salary and what they do right now. With pay off the page is as it always was
    string jobFor = "";                                   // whose list of jobs is open
    void PayRows(List<ProjectGravel.PlayerRecord> l, HashSet<string> here, float up) {
        float top = 392 + up, room = 516 - up, view = room * sheet.KY; const float row = 44; float[] at = { 311, 508, 652, 762, 948, 1096, 1196, 1395 }; string[] heads = { "Player", "Group", "Spawning", "Job", "Salary", "Earned", "Right now" };
        Box(267, 337 + up, 1286, 583 - up, 16, Panel_, Edge); for (int i = 0; i < heads.Length; i++) T(heads[i], bold, 16, Grey, at[i], 367 + up, 0, at[i + 1] - at[i] - 10); Rule(288, 390 + up, 1531, 390 + up, Edge);
        if (l.Count == 0) { T(some == "HERE NOW" ? "Nobody is in your game right now." : find != "" ? "Nobody matches your search." : some == "STOPPED" ? "Nobody is stopped." : some == "TRUSTED" ? "You have not trusted anybody yet. Click MANAGE on a player." : "Nobody yet. Players show up here once they join a game you host, while this app is open.", text, 17, Grey, 288, 420 + up); jobFor = ""; return; }
        var old = g.Clip; var inside = new RectangleF(270, top, 1262, room); int before = spots.Count; g.SetClip(inside); var list = g.Rows(top); float openAt = -1;
        for (int i = 0; i < l.Count; i++) {
            float y = top + row / 2 + i * row - Off("people"); if (y < top - row || y > top + view + row) continue; var p = l[i]; string key = p.Key, name = p.Name; bool on = here.Contains(key); Rule(288, y + row / 2, 1531, y + row / 2, Edge); if (on) Dot(294, y, Green); if (jobFor == key && y > top && y < top + view) openAt = y;
            bool noted = !string.IsNullOrEmpty(p.Note); N(name, bold, 18, White, at[0], noted ? y - 10 : y, 186); if (noted) N(p.Note, text, 15, Grey, at[0], y + 13, 186); Swatch(p.GroupId, at[1], y); N(People.Title(p.GroupId), text, 16.5f, White, at[1] + 20, y, 116); Spawning(key, p.GroupId, at[2], y, 100);
            bool boss = on && game.Players.Any(q => q.Steam == key && q.Place == 0); if (boss) T(!Wages.Set.Own ? "You are the host" : Wages.Ready ? Lang.Fill("You are the host. Next pay in {0}", Lang.Of(For_(Wages.Next(Wages.Self)))) : "You are the host", text, 16.5f, Grey, at[3], y, 0, 420); else { JobBox(key, at[3], y, 170); SalaryCell(key, name, on, at[4], y); T(Wages.Dollars(Wages.Of(key).Earned), bold, 16.5f, White, at[5], y, 0, 92); } RightNow(key, p, on, at[6], y); Mine("person " + key, key, at[7], y);
        }
        g.Transform = list; Keep(before, inside); g.Clip = old; Bar("people", 1534, top, room, l.Count * row, view); if (jobFor != "") { if (openAt < 0) jobFor = ""; else { g.Rows(top); JobList(jobFor, at[3], openAt, 212, top, top + view); g.Transform = list; } }
    }
    bool PayLine() {                                      // pay is on, but something is missing: said in place of the usual line
        var bad = PayTrouble(); string t, go, to; if (bad != null) { if (bad[1] == "") return false; t = bad[0]; go = bad[1] == "OPEN CREW SYNC" ? "Open Crew Sync" : "Open Mods"; to = bad[2]; } else if (Wages.Set.Checked == "" || Wages.Set.Checked != Wages.Version()) { t = "Pay waits: look first if your money is right."; go = "Open Jobs"; to = "jobs"; } else return false;
        float x = T(t, text, 18, Orange, 267, 251); Link("pay line", go, 17, x + 18, 251, () => Go(to)); return true;
    }
    void Arrow(float x, float y, bool up, Color c) { float d = up ? -1 : 1; var was = g.Fix(x, y); using (var p = new Pen(c, 2.2f)) g.DrawLines(p, new[] { new PointF(x - 5, y - 2.5f * d), new PointF(x, y + 2.5f * d), new PointF(x + 5, y - 2.5f * d) }); g.Transform = was; }
    void JobBox(string key, float x, float y, float w) {
        string id = "job " + key, job = Wages.Of(key).Job; bool open = jobFor == key; Box(x, y - 15, w, 30, 0, Dark, open || Hot(id) ? Yellow : Edge, open ? 2 : 1.5f); N(job == "" ? "Choose a job" : job, job == "" ? text : bold, 16, job == "" ? Grey : White, x + 11, y, w - 38); Arrow(x + w - 15, y, open, open || Hot(id) ? Yellow : Grey);
        Spot_(id, x, y - 18, w, 36, () => { jobFor = open ? "" : key; Invalidate(); });
    }
    void JobList(string key, float x, float y, float w, float top, float bottom) {      // under the box, or above it where there is more room. A click beside it closes it
        const float step = 31; string now = Wages.Of(key).Job, hint = Wages.Hint(key); float h = Wages.Jobs.Length * step + 10, from = y + 19; if (from + h > bottom && y - 19 - h >= top - 60) from = y - 19 - h; else if (from + h > bottom) from = Math.Max(top - 60, bottom - h);
        spots.Add(new Spot { Id = "jobs close", At = new RectangleF(0, 0, sheet.VW, sheet.VH), Do = () => { jobFor = ""; Invalidate(); } }); Box(x, from, w, h, 0, Panel_, Yellow, 2); Spot_("jobs none", x, from, w, h, () => { });
        for (int i = 0; i < Wages.Jobs.Length; i++) {
            string job = Wages.Jobs[i], id = "jobs pick " + i; float ly = from + 5 + step / 2 + i * step; bool on = job == now, hot = Hot(id); if (on || hot) Box(x + 4, ly - step / 2 + 1, w - 8, step - 2, 0, on ? Yellow : Faint, null); var c = on ? Dark : White; bool tip = job == hint && !on; float room = w - 24 - (tip ? 74 : 0); N(job, on ? bold : text, 16.5f, c, x + 13, ly, room);
            if (tip) T("Suggested", bold, 12.5f, Yellow, x + w - 11, ly, 2, 72); Spot_(id, x + 4, ly - step / 2, w - 8, step, () => { string who_ = key; jobFor = ""; PaySet(() => { var k = Wages.Of(who_, true); var f = People.Find(who_); if (f != null) k.Name = f.Name; k.Job = on ? "" : job; }); });
        }
    }
    void SalaryCell(string key, string name, bool on, float x, float y) {
        int much = Wages.MuchOf(key); var l = on ? Wages.LineOf(key) : null; Action<string, string, Color, Action> press = (id, t, c, a) => { Box(x, y - 14, 138, 28, 7, Hot(id) ? Faint : Dark, Hot(id) ? Yellow : Edge); T(t, bold, 14.5f, c, x + 69, y, 1, 126); Spot_(id, x, y - 18, 138, 36, a); };
        if (on && Crew.Set.Share && (l == null || !l.Can)) press("nopay " + key, l == null ? "No app. Why?" : "Old app. Why?", Orange, () => Go("whypay"));
        else if (l != null && l.Wish && much > 0 && Wages.Paused(key) && Wages.Set.WhenAfk) press("resume " + key, "Paused. Go on?", Orange, () => { Wages.Answer(key, false); Look(true); });
        else press("salary " + key, much == 0 ? "Not paid" : Rate(much, Wages.Set.Minutes), much == 0 || !on ? Grey : l != null && l.Wish ? Yellow : White, () => AskMuchFor(key, name));
    }
    void RightNow(string key, ProjectGravel.PlayerRecord p, bool on, float x, float y) {
        if (!on) { T(Ago(p.Seen), text, 16.5f, White, x, y, 0, 188); return; } int still = Hours.StillFor(key, DateTime.UtcNow); var me = game.Players.FirstOrDefault(q => q.Steam == key); var car = me == null ? null : game.Machines.FirstOrDefault(m => m.Driver == me.Place); var l = Wages.LineOf(key); bool away = Wages.Away(key), paid = l != null && l.Wish && Wages.MuchOf(key) > 0 && Wages.Ready;
        string t = away ? Lang.Fill("Lunch break, {0}", Lang.Of(For_(still))) : car != null ? Lang.Of(car.Name) : Lang.Of("On foot"), under = Wages.Note_(key) != "" ? Wages.Note_(key) : paid && !Wages.Paused(key) ? Lang.Fill("Next pay in {0}", Lang.Of(For_(Wages.Next(key)))) : l != null && l.Can && !l.Wish ? "Has not said yes to pay" : "";
        N(t, bold, 16, away ? Orange : Green, x, under == "" ? y : y - 9, 188); if (under != "") N(under, text, 14, Wages.Note_(key) != "" ? Orange : Grey, x, y + 11, 188);
    }
    // somebody has not moved for a while: the host says whether that is a paid break
    string LunchFor() { return !Wages.Set.On || game == null || game.State != "hosting" ? "" : game.Players.Where(p => p.Place != 0 && Wages.Asks(p.Steam)).OrderByDescending(p => Hours.StillFor(p.Steam, DateTime.UtcNow)).Select(p => p.Steam).FirstOrDefault() ?? ""; }
    void LunchBar(string key) {
        var p = game.Players.First(q => q.Steam == key); Box(267, 337, 1286, 62, 12, Panel_, Orange, 2); N(Lang.Fill("Is {0} on a lunch break?", p.Name), bold, 18.5f, White, 290, 357, 760); T(Lang.Fill("Not moved for {0}, and still paid. Nothing changes until you choose.", Lang.Of(For_(Hours.StillFor(key, DateTime.UtcNow)))), text, 16, Grey, 290, 381, 0, 780);
        Solid("lunch pause", "PAUSE PAY", 1140, 345, 185, 46, 15.5f, () => { Wages.Answer(key, true); Say(Lang.Fill("Pay for {0} is paused until they move", p.Name)); }); Hollow("lunch keep", "KEEP PAYING", 1338, 345, 195, 46, 15.5f, () => { Wages.Answer(key, false); Say(Lang.Fill("{0} has a paid lunch break", p.Name)); });
    }

    // ---- a guest on Crew Sync: do you want to be paid?
    float WagePanel(float y) {
        var o = Wages.Now(); bool yes = Wages.Yes; Box(267, y, 1286, 124, 16, Panel_, o != null && yes ? Yellow : Edge, o != null && yes ? 2 : 1.5f); T("DO YOU WANT TO BE PAID?", head, 20, White, 290, y + 28);
        string say = !Wages.ModPays ? "Your Crew Sync is too old for pay. Update it on the Mods page." : !Wages.HostCan ? "The host needs a newer Crew Sync before they can pay you." : o == null ? "This host does not pay. You can play here just the same." : Lang.Fill("{0} pays {1} every {2}. It goes into your own money in the game.", o.Host, Wages.Dollars(o.Much), Lang.Of(Mins(o.Minutes)));
        T(say, text, 17.5f, o == null ? Grey : White, 290, y + 60, 0, 730);
        T(o == null ? "" : !yes ? "Off until you say yes. It is for role play: please do not use it to boost your money." : o.Paused ? "You are on a lunch break. Your pay goes on when you move." : Lang.Fill("Yes, until you leave. Your job: {0}. Next pay: {1}", Lang.Of(o.Job), Lang.Of(For_(o.Next))), text, 16.5f, yes && o != null && o.Paused ? Orange : yes ? Green : Grey, 290, y + 94, 0, 730);
        if (o != null) {
            Tab("wage no", "NO", 1050, y + 18, 100, 54, !yes, () => { Wages.Yes = false; Look(true); }); Tab("wage yes", "YES", 1160, y + 18, 100, 54, yes, () => { if (yes) return; Action go = () => { Wages.Yes = true; Look(true); }; if (Wages.Set.Told) { go(); return; }
                Ask("This is for role play", "It is a wage for doing a job, not a money glitch. The money stays yours in your other games too, so it can spoil the fun of earning it. Please do not use it to boost your money. You can say no at any time.", "FAIR ENOUGH, PAY ME", () => { PaySet(() => Wages.Set.Told = true); go(); }, "NO THANKS"); });
        }
        T(Wages.Dollars(Wages.Total(false)), bold, 23, Yellow, 1530, y + 28, 2); T("Earned so far", text, 15.5f, Grey, 1530, y + 53, 2, 150); Hollow("wage history", "HISTORY", 1378, y + 68, 152, 46, 15.5f, () => { payOut = false; Go("mypay"); }); return y + 134;
    }

    // ---- My pay: like the account at a bank
    bool payOut; string payPick = "";
    static CultureInfo Days { get { try { return CultureInfo.GetCultureInfo(Lang.Now == "de" ? "de-DE" : Lang.Now == "fr" ? "fr-FR" : "en-GB"); } catch { return CultureInfo.InvariantCulture; } } }
    static string DayName(DateTime local) { var d = local.Date; string s = d.ToString(d.Year == DateTime.Now.Year ? "dddd, d MMMM" : "d MMMM yyyy", Days); if (d == DateTime.Today) s = Lang.Of("Today") + ", " + d.ToString("d MMMM", Days); else if (d == DateTime.Today.AddDays(-1)) s = Lang.Of("Yesterday") + ", " + d.ToString("d MMMM", Days); return char.ToUpper(s[0]) + s.Substring(1); }
    static string Clock_(DateTime a, DateTime b) { string x = a.ToLocalTime().ToString("HH:mm"), y = b.ToLocalTime().ToString("HH:mm"); return x == y ? x : Lang.Fill("{0} to {1}", x, y); }
    static string Paydays(int n) { return n == 1 ? "1 payday" : n + " paydays"; }
    static string SessionKey(Wages.Session s) { return (s.Out ? "o" : "i") + s.Id + "|" + s.Host; }
    void MyPayPage() {
        Title("MY PAY", 1370); Hollow("mypay back", "BACK", 1390, 175, 163, 46, 16, Back); Tab("mypay in", "EARNED", 267, 229, 170, 46, !payOut, () => { payOut = false; scroll["mypay"] = 0; Invalidate(); }); Tab("mypay out", "PAID OUT AS HOST", 445, 229, 230, 46, payOut, () => { payOut = true; scroll["mypay"] = 0; Invalidate(); });
        T("Kept on this PC only, with this PC's own clock.", text, 16, Grey, 1553, 252, 2, 640); var week = DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7));
        Box(267, 287, 638, 92, 16, Yellow, null); T(payOut ? "Paid out so far" : "Earned so far", bold, 17, Dark, 290, 311); T(Wages.Dollars(Wages.Total(payOut)), bold, 40, Dark, 290, 348, 0, 590); Box(915, 287, 314, 92, 16, Panel_, Edge); T(Wages.Dollars(Wages.Since(payOut, week)), bold, 27, White, 938, 322, 0, 270); T("This week", text, 16.5f, Grey, 938, 356); Box(1239, 287, 314, 92, 16, Panel_, Edge); T(Wages.Dollars(Wages.Since(payOut, DateTime.Today)), bold, 27, White, 1262, 322, 0, 270); T("Today", text, 16.5f, Grey, 1262, 356);
        var l = Wages.Set.Book.Where(s => s.Out == payOut && s.Parts.Count > 0).OrderByDescending(s => s.To).ToList(); Box(267, 389, 772, 494, 16, Panel_, Edge);
        if (l.Count == 0) { T(payOut ? "You have not paid anybody yet." : "Nothing yet.", bold, 20, White, 653, 610, 1); T(payOut ? "Switch pay on under Site rules, Jobs." : "Sync with a host who pays, and say yes to pay on Crew Sync.", text, 17, Grey, 653, 640, 1, 720); }
        // one line for each session, under its day
        const float top = 397, view = 478, head_ = 34, step = 72; float all = 0; string day = ""; foreach (var s in l) { string d = DayName(s.From.ToLocalTime()); if (d != day) { day = d; all += head_; } all += step; } var pick = l.FirstOrDefault(s => SessionKey(s) == payPick) ?? l.FirstOrDefault();
        var old = g.Clip; var inside = new RectangleF(270, top, 750, view); int before = spots.Count; g.SetClip(inside); var list = g.Part(267, 772, sheet.X(267, false), 772 * sheet.KX, top); float tall = view * sheet.KY, y = top - Off("mypay"); day = "";
        foreach (var s in l) {
            string d = DayName(s.From.ToLocalTime()), key = SessionKey(s), id = "pay " + key; if (d != day) { day = d; if (y + head_ > top && y < top + tall) T(d, bold, 15.5f, Grey, 290, y + 19); y += head_; } if (y + step < top || y > top + tall) { y += step; continue; }
            if (s == pick || Hot(id)) Box(272, y, 744, step, 0, s == pick ? Faint : Dark, null); Rule(290, y, 1012, y, Edge, 1); int who_ = s.Parts.Select(p => p.Steam).Distinct().Count(); N(!s.Out ? s.Host : who_ == 1 ? s.Parts[0].Who : Lang.Fill("Your game, {0} players paid", who_), bold, 18.5f, White, 290, y + 17, 520);
            N(string.Join(", ", s.Parts.GroupBy(p => p.Job).OrderByDescending(p => p.Sum(z => (long)z.Much)).Select(p => Lang.Of(p.Key)).ToArray()), bold, 15.5f, Yellow, 290, y + 38, 520); T(Clock_(s.From, s.To) + ", " + Lang.Of(Paydays(s.Parts.Sum(p => p.Times))), text, 15, Grey, 290, y + 57); T((s.Out ? "" : "+") + Wages.Dollars(Wages.Sum(s)), bold, 21, s.Out ? Orange : Green, 1006, y + step / 2, 2);
            Spot_(id, 272, y, 744, step, () => { payPick = key; Invalidate(); }); y += step;
        }
        g.Transform = list; Keep(before, inside); g.Clip = old; Bar("mypay", 1022, top + 4, view - 8, all, tall);
        // the chosen one, and sums
        Box(1049, 389, 504, 208, 16, Panel_, Edge); if (pick != null) {
            N(pick.Out ? Lang.Of("Who got paid") : Lang.Fill("Paid by {0}", pick.Host), bold, 18.5f, White, 1070, 414, 460); T(DayName(pick.From.ToLocalTime()) + ", " + Clock_(pick.From, pick.To), text, 15, Grey, 1070, 437, 0, 460); var parts = pick.Parts.Select(p => new[] { p.Out(pick), Lang.Of(p.Job), Wages.Dollars(p.Much), p.Times > 1 ? p.Times + " x" : "" }).ToList(); if (pick.Out) parts = pick.Parts.GroupBy(p => p.Who + "\t" + p.Job).Select(p => new[] { p.First().Who, Lang.Of(p.First().Job), Wages.Dollars(p.Sum(z => (long)z.Much)), p.Sum(z => z.Times) > 1 ? p.Sum(z => z.Times) + " x" : "" }).ToList();
            for (int i = 0; i < parts.Count && i < 5; i++) { float ry = 464 + i * 27; if (i == 4 && parts.Count > 5) { T(Lang.Fill("and {0} more", parts.Count - 4), text, 16, Grey, 1070, ry); break; } N(parts[i][0], text, 16, White, 1070, ry, 150); N(parts[i][1], text, 16, Grey, 1232, ry, 160); T(parts[i][3], text, 15, Grey, 1430, ry, 2); T(parts[i][2], bold, 16.5f, White, 1532, ry, 2); }
        }
        PaySums(payOut ? "WHAT YOU PAID FOR" : "WHAT YOU EARNED IT FROM", Wages.By(payOut, true), 607, 158, true); PaySums(payOut ? "WHO YOU PAID" : "WHO PAID YOU", Wages.By(payOut, false), 775, 108, false);
    }
    void PaySums(string title, List<KeyValuePair<string, long>> l, float y, float h, bool job) {
        Box(1049, y, 504, h, 16, Panel_, Edge); T(title, head, 16.5f, White, 1070, y + 22, 0, 460); int most = (int)((h - 38) / 23); for (int i = 0; i < l.Count && i < most; i++) { float ry = y + 48 + i * 23; if (i == most - 1 && l.Count > most) { T(Lang.Fill("and {0} more", l.Count - i), text, 15, Grey, 1070, ry); break; } N(job ? Lang.Of(l[i].Key) : l[i].Key, text, 16, White, 1070, ry, 190); if (job) { float part_ = Math.Max(5, 150f * l[i].Value / Math.Max(1, l[0].Value)); Box(1270, ry - 4, 150, 8, 0, part_ > 70 ? Dark : Yellow, null); if (part_ > 70) Box(1270, ry - 4, part_, 8, 0, Yellow, null); else Box(1270 + part_, ry - 4, 150 - part_, 8, 0, Dark, null); } T(Wages.Dollars(l[i].Value), bold, 16, Yellow, 1532, ry, 2); }
        if (l.Count == 0) T("-", text, 16, Grey, 1070, y + 48);
    }

#if TEST
    // every button of the pages about pay is pressed, at a small and a big window: it has to do something, and nothing may stop
    internal static void PressPay(Core.LiveGame live, Action feed, Action<string, bool> ok) {
        using (var w = new Window()) { w.intro = null; w.WindowState = FormWindowState.Normal; w.MinimumSize = Size.Empty; string[] outside = { "why copy" };
            foreach (var z in new[] { new Size(1000, 640), new Size(1366, 728), new Size(3440, 1392) }) foreach (string view in new[] { "jobs", "jobs new", "jobs wrong", "people", "people open", "people lunch", "mypay", "mypay out", "whypay", "crew" }) using (var b = new Bitmap(z.Width, z.Height)) using (var on = Graphics.FromImage(b)) {
                var wrong = new List<string>(); int did = 0; Action draw = () => w.OnPaint(new PaintEventArgs(on, new Rectangle(Point.Empty, z))); string key = live.Players[1].Steam;
                Action start = () => {
                    feed(); w.ask = null; w.trail.Clear(); w.ClientSize = z; w.page = view.Split(' ')[0]; w.find = ""; w.some = "ALL"; w.jobFor = view == "people open" ? key : ""; w.payOut = view == "mypay out"; w.payPick = ""; w.status = ""; w.scroll.Clear(); w.game = live; w.running = true; w.hot = w.focus = w.down = "";
                    if (view == "jobs new") Wages.Set.Checked = ""; if (view == "jobs wrong") Crew.Set.Share = false; if (view == "people lunch") Hours.Pretend(key, 42); draw();
                };
                Func<string> now = () => Files.Json().Serialize(Wages.Set) + w.page + (w.ask == null ? "" : w.ask.Title) + w.status + w.jobFor + w.payOut + w.payPick + w.some + Wages.Paused(key) + Wages.Asks(key) + Crew.Set.Mode + Crew.Set.Share + Crew.Set.Zones + Crew.Set.Picture + Crew.Set.Dots + Files.Json().Serialize(Crew.Set.People) + string.Join("|", Core.Set.Select(q => q.Key + q.Value).ToArray());
                start(); if (view == "people lunch" && !w.spots.Any(q => q.Id == "lunch pause")) wrong.Add("no alert"); var ids = w.spots.Skip(w.first).Where(q => q.Id != null && q.Bar == null && !q.Drag && (!q.Id.StartsWith("why ") || q.Id == "why back") && !outside.Contains(q.Id) && q.Id != "jobs none" && q.Id != "search" && q.Id != "version" && (!q.Id.StartsWith("crew ") || q.Id == "crew pay")).Select(q => q.Id).Distinct().ToList();
                foreach (var id in ids) {
                    start(); var spot = w.spots.LastOrDefault(q => q.Id == id); if (spot == null) { wrong.Add(id + " is gone"); continue; } float x = (spot.At.X + spot.At.Width / 2) * w.scale, y = (spot.At.Y + spot.At.Height / 2) * w.scale; if (x > z.Width || y > z.Height || x < 0 || y < 0) { wrong.Add(id + " outside"); continue; } var hit = w.At(new Point((int)x, (int)y)); if (hit != spot && view != "people open") { wrong.Add(id + " is under " + (hit == null ? "nothing" : hit.Id)); continue; } if (hit != spot) continue;
                    string was = now(); try { var e = new MouseEventArgs(MouseButtons.Left, 1, (int)x, (int)y, 0); w.OnMouseDown(e); w.OnMouseUp(e); if (now() != was) did++; else if (id != "some ALL" && id != "mypay in" && id != "mypay out" && !(id.StartsWith("pay i") || id.StartsWith("pay o") || id == "pay fix")) wrong.Add(id + " does nothing"); if (w.ask != null && w.ask.Title == "Something went wrong") wrong.Add(id + ": " + w.ask.Text); w.game = live; draw(); } catch (Exception e) { wrong.Add(id + ": " + e.GetType().Name + " " + e.Message); }
                }
                ok("every button, " + view + " " + z.Width + " (" + did + " of " + ids.Count + ")" + (wrong.Count > 0 ? ": " + string.Join(", ", wrong.ToArray()) : ""), wrong.Count == 0 && did > 0);
            }
            // the drop-down: open, pick, closed, the next one
            { var z = new Size(1366, 728); using (var b = new Bitmap(z.Width, z.Height)) using (var on = Graphics.FromImage(b)) { feed(); w.ask = null; w.ClientSize = z; w.page = "people"; w.some = "ALL"; w.find = ""; w.jobFor = ""; Action draw = () => { w.game = live; w.running = true; w.OnPaint(new PaintEventArgs(on, new Rectangle(Point.Empty, z))); }; Action<string> press = id => { draw(); var q = w.spots.Last(p => p.Id == id); var e = new MouseEventArgs(MouseButtons.Left, 1, (int)((q.At.X + q.At.Width / 2) * w.scale), (int)((q.At.Y + q.At.Height / 2) * w.scale), 0); w.OnMouseDown(e); w.OnMouseUp(e); draw(); };
                string a = live.Players[1].Steam, c = live.Players[2].Steam; Wages.Of(a, true).Job = Wages.Of(c, true).Job = ""; press("job " + a); bool opened = w.jobFor == a && w.spots.Any(q => q.Id == "jobs pick 0"); press("jobs pick 0"); ok("a click opens the jobs, a second one picks and closes", opened && w.jobFor == "" && Wages.Of(a).Job == "Hauling" && !w.spots.Any(q => q.Id == "jobs pick 0")); press("job " + c); press("jobs pick 1"); ok("then the next player", Wages.Of(c).Job == "Excavating" && Wages.Of(a).Job == "Hauling" && w.jobFor == "");
                press("job " + a); press("jobs pick 0"); ok("the same job again takes it off", Wages.Of(a).Job == ""); press("job " + a); var away = new MouseEventArgs(MouseButtons.Left, 1, 600, 600, 0); w.OnMouseDown(away); w.OnMouseUp(away); ok("a click beside it closes it and changes nothing", w.jobFor == "" && Wages.Of(a).Job == ""); } }
        }
    }
#endif

    // ---- why not everybody can be paid
    void WhyPayPage() {
        Title("WHY CAN'T EVERYBODY BE PAID?", 1370); Hollow("why back", "BACK", 1390, 175, 163, 46, 16, Back); Box(267, 231, 1286, 334, 16, Panel_, Edge); T("Everybody has their own piggy bank", bold, 25, White, 290, 264);
        Words("Dirt Town keeps your friend's money in their own game, on their own PC. You can't reach into it from yours, not even as the host. The app on their PC has to put the money in, after they said yes.", text, 18, White, 290, 288, 1230);
        for (int i = 0; i < 2; i++) {
            float y = 350 + i * 102; bool good = i == 0; Box(290, y, 560, 92, 12, Dark, Edge); T("YOUR PC", bold, 14.5f, Grey, 312, y + 21); T("You send the wage", bold, 19, White, 312, y + 46); T("Your own money stays as it is.", text, 16, Grey, 312, y + 71); var c = good ? Green : Red; var was = g.Fix(910, y + 46);
            using (var p = new Pen(good ? Yellow : Red, 3.4f)) if (good) { g.DrawLines(p, new[] { new PointF(884, y + 46), new PointF(932, y + 46) }); g.DrawLines(p, new[] { new PointF(920, y + 34), new PointF(933, y + 46), new PointF(920, y + 58) }); } else { g.DrawLines(p, new[] { new PointF(898, y + 34), new PointF(922, y + 58) }); g.DrawLines(p, new[] { new PointF(922, y + 34), new PointF(898, y + 58) }); } g.Transform = was;
            Box(970, y, 560, 92, 12, Dark, c, 2); T(good ? "A FRIEND WITH THE APP" : "A FRIEND WITHOUT THE APP", bold, 14.5f, c, 992, y + 21, 0, 520); T(good ? "Their app puts it in" : "Nobody is there to put it in", bold, 19, White, 992, y + 46, 0, 520); T(good ? "They said yes, so the money goes in." : "So no money moves. They play on as always.", text, 16, Grey, 992, y + 71, 0, 520);
        }
        Box(267, 575, 760, 278, 16, Panel_, Edge); T("WHO NEEDS THE APP?", head, 19, White, 290, 603); string[][] rows = { new[] { "Playing in your game", "Only you" }, new[] { "Vehicle rules, limits and lockdown", "Only you" }, new[] { "Zones, messages and cleanup", "Only you" }, new[] { "Seeing your map, zones and rules", "You and your friend" }, new[] { "Getting paid", "You and your friend" }, new[] { "Live Dash on a second screen", "Whoever wants it" } };
        for (int i = 0; i < rows.Length; i++) { float y = 638 + i * 37; if (i > 0) Rule(290, y - 18.5f, 1004, y - 18.5f, Edge, 1); T(rows[i][0], text, 17.5f, White, 290, y, 0, 440); T(rows[i][1], bold, 17, rows[i][1].StartsWith("You and") ? Yellow : White, 1004, y, 2, 250); }
        Box(1037, 575, 516, 278, 16, Panel_, Yellow, 2); T("GET YOUR FRIEND PAID", head, 19, White, 1060, 603); string[] steps = { "Download Project Gravel. It is free.", "Open Mods and install Crew Sync.", "Start Dirt Town and join your game.", "In the app: Players, Crew Sync, SYNC WITH THE HOST.", "Click YES at DO YOU WANT TO BE PAID?" };
        for (int i = 0; i < steps.Length; i++) { float y = 631 + i * 26; Box(1060, y - 11, 22, 22, 0, Yellow, null); T((i + 1).ToString(), bold, 14.5f, Dark, 1071, y, 1); T(steps[i], text, 16.5f, White, 1094, y, 0, 440); }
        Box(1060, 752, 470, 30, 0, Dark, Edge); T(RepoLink.Substring(8), text, 16, White, 1076, 767, 0, 440); Solid("why copy", "COPY THE GITHUB LINK", 1060, 781, 470, 44, 16, () => { try { Clipboard.SetText(RepoLink); Say("The link is copied. Paste it to your friend."); } catch { Say("The link could not be copied. Try again."); } }); T("The app has to stay open while they play.", text, 15.5f, Grey, 1060, 834, 0, 470);
        Box(267, 863, 1286, 58, 14, Panel_, Green, 2); { float x = T("THIS APP IS COMPLETELY FREE", head, 20, Green, 290, 892); T("The money on these pages is in-game money in Dirt Town, never real money. There is nothing to buy.", text, 17.5f, White, x + 26, 892, 0, 1530 - x - 26); }
    }
}
static class PartText { public static string Out(this Wages.Part p, Wages.Session s) { string x = p.From.ToLocalTime().ToString("HH:mm"), y = p.To.ToLocalTime().ToString("HH:mm"); return s.Out ? p.Who : x == y ? x : Lang.Fill("{0} to {1}", x, y); } }
