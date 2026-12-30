// Project Gravel Mod Manager: what tells the host that something happened, quiet mode, and the host's card in the game.
// Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// ---- quiet: "false", "true" until the host ends it, or the moment it ends (seconds since 1970)
static class Quiet {
    static readonly DateTime Zero = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    static long Now { get { return (long)(DateTime.UtcNow - Zero).TotalSeconds; } }
    static long Until { get { long n; return long.TryParse(Core.Set["quiet"], out n) ? n : 0; } }
    public static bool On { get { long n = Until; return n > 0 ? n > Now : Core.On(Core.Set["quiet"]); } }
    public static bool ForGood { get { return Until == 0 && On; } }
    public static int Minutes { get { return Until > Now ? (int)((Until - Now + 59) / 60) : 0; } }
    public static void Set(bool on, int minutes) { Core.Set["quiet"] = !on ? "false" : minutes > 0 ? (Now + minutes * 60).ToString() : "true"; Core.SaveSettings(); Core.PushTells(); }
    public static bool Tick() { if (Until <= 0 || Until > Now) return false; Set(false, 0); return true; }       // it has run out
}

// ---- notes from Windows, for a host who is in the game or elsewhere; off until wanted
static class Note {
    // setting, what it says on the page, the switch for the same thing on the game's own screen, comes through in quiet mode, on at first
    public class Kind { public string Id, Name, Tell; public bool Big, First; }
    static Kind K(string id, string name, string tell, bool big, bool first) { return new Kind { Id = id, Name = name, Tell = tell, Big = big, First = first }; }
    public static readonly Kind[] Kinds = {
        K("join", "Somebody joins", "tell joins", false, true), K("leave", "Somebody leaves", "tell leaves", false, true), K("blocked", "Somebody is blocked", "tell the host", false, true), K("spawn", "A vehicle comes out", null, false, false), K("return", "A vehicle goes back", null, false, false),
        K("cleanup", "The cleanup is about to start", null, false, true), K("lunch", "Somebody you pay has stopped moving", null, false, true), K("lockdown", "The lockdown goes on or off", "always", true, true), K("session", "Your session has ended", null, false, true), K("preset", "The preset of a site was loaded", null, false, true), K("update", "An update is ready", null, false, true), K("problem", "A mod did not start with the game", null, true, true) };
    public static Action<string, string> Out; static DateTime last; static readonly List<string[]> held = new List<string[]>();
    public static readonly int[] Gaps = { 5, 8, 15, 30, 60, 120 };
    public static int Gap { get { int n; return int.TryParse(Core.Set["note gap"], out n) && n >= 5 && n <= 600 ? n : 8; } }
    public static bool Wanted(string id) { return Core.On(Core.Set["note " + id]); }
    public static void Show(string id, string title, string text) {
        var k = Kinds.First(x => x.Id == id); if (Out == null || !Core.On(Core.Set["notify"]) || !Wanted(id) || Quiet.On && !k.Big) return;
        held.Add(new[] { title, text }); if (k.Big) last = DateTime.MinValue; Tick();
    }
    // every second: one at a time; what came in between goes out together
    public static void Tick() {
        if (held.Count == 0 || Out == null || DateTime.UtcNow - last < TimeSpan.FromSeconds(Gap)) return; var l = held.ToList(); held.Clear(); last = DateTime.UtcNow;
        string title = l.Count == 1 ? l[0][0] : l.Count + " things happened", text = l.Count == 1 ? l[0][1] : string.Join(", ", l.Take(6).Select(x => x[0]).ToArray()) + (l.Count > 6 ? " and " + (l.Count - 6) + " more" : "") + ".";
        try { Out(Short(title, 60), Short(text, 240)); } catch { }
    }
    static string Short(string s, int most) { return s.Length <= most ? s : s.Substring(0, char.IsHighSurrogate(s[most - 1]) ? most - 1 : most).Trim() + "..."; }
    public static void Drop() { held.Clear(); }
}

partial class Window {
    // ---- Notifications
    void NotesPage() {
        Title("NOTIFICATIONS", 1370); Hollow("notes back", "BACK", 1390, 175, 163, 46, 16, Back); T("What tells you that something happened in the game you host.", text, 18, White, 267, 251);
        bool quiet = Quiet.On, win = Core.On(Core.Set["notify"]), have = Core.Installed("host_tools") != ""; int left = Quiet.Minutes;
        Box(267, 279, 1286, 146, 16, Panel_, quiet ? Yellow : Edge, quiet ? 2.4f : 1.5f); T("Quiet mode", bold, 20, White, 288, 307); T(!quiet ? "Off." : (left > 0 ? "On for " + (left == 1 ? "1 more minute" : left + " more minutes") : "On") + ". Only what is marked as important still comes through.", text, 16.5f, quiet ? Yellow : Grey, 288, 332);
        Action<bool, int> hush = (on, n) => Safe(() => { Quiet.Set(on, n); if (on) Note.Drop(); Look(true); }); Tab("quiet off", "OFF", 1010, 298, 80, 42, !quiet, () => hush(false, 0)); Tab("quiet hour", "1 HOUR", 1098, 298, 110, 42, quiet && left > 0, () => hush(true, 60)); Tab("quiet on", "UNTIL I SWITCH IT OFF", 1216, 298, 314, 42, Quiet.ForGood, () => hush(true, 0)); Rule(288, 354, 1530, 354, Edge);
        T("Windows notes", bold, 20, White, 288, 390); Toggle("notify", win, 470, 376, () => { Set_("notify", win ? "false" : "true"); if (win) Note.Drop(); }); Hollow("note test", "SHOW ONE", 556, 369, 120, 42, 15, () => { if (Note.Out != null) Note.Out("This is a Windows note", "This is how it looks. Is nothing there? Check Focus Assist or Do Not Disturb in Windows."); }, win);
        T("At most one every", text, 18, win ? White : Grey, 1090, 390); int gap = Note.Gap; Pick_("gap", "note gap", gap, Note.Gaps, gap + " seconds", 1262, 390);
        Box(267, 441, 1286, 441, 16, Panel_, Edge); T("When", bold, 16, Grey, 288, 463); T("In the game", bold, 16, Grey, 1130, 463, 1); T("Windows", bold, 16, Grey, 1400, 463, 1); Rule(288, 481, 1531, 481, Edge); bool sixth = !Older("1.6");
        for (int i = 0; i < Note.Kinds.Length; i++) {
            var k = Note.Kinds[i]; float y = 498 + i * 33; float x = T(k.Name, text, 18, White, 288, y); if (k.Big) Chip("Important", x + 16, y, Yellow, Edge); if (i > 0) Rule(288, y - 16.5f, 1531, y - 16.5f, Edge);
            if (k.Tell == "always") T("Always", text, 16.5f, Grey, 1130, y, 1); else if (k.Tell == null) T("-", text, 16.5f, Grey, 1130, y, 1); else if (!have || k.Tell != "tell the host" && !sixth) T(have ? "Needs Host Tools 1.6" : "Needs Host Tools", text, 16, Grey, 1130, y, 1);
            else { bool on = Core.On(Core.Set[k.Tell]); Toggle("tell " + k.Id, on, 1104, y - 14, () => Safe(() => { Core.Set[k.Tell] = on ? "false" : "true"; Core.SaveSettings(); Core.PushTells(); Look(true); })); }
            bool w = Note.Wanted(k.Id); if (win) Toggle("note " + k.Id, w, 1374, y - 14, () => Set_("note " + k.Id, w ? "false" : "true")); else { T("Off", text, 16, Grey, 1400, y, 1); Explain("note off "+k.Id,1362,y-17,76,34); }
        }
        T("Windows notes come while this app is open. What happens close together is put into one. All of it is on the History page too.", text, 16.5f, Grey, 267, 909);
        Hollow("notes reset", "RESET", 1433, 890, 120, 42, 15, () => Ask("Reset the notifications?", "All of the switches on this page go back to how they were at first. Windows notes are off then.", "RESET", () => Safe(() => { foreach (var d in Core.Defaults) if (Core.NotePart(d[0])) Core.Set[d[0]] = d[1]; Note.Drop(); Core.SaveSettings(); Core.PushTells(); Look(true); })));
    }

    // ---- the host's card in the game. The game's screen is drawn small, and the card can be taken and put somewhere else
    const string Tools = "host_tools"; static readonly RectangleF Tv = new RectangleF(288, 409, 816, 459);
    static readonly int[] Bigs = { 50, 60, 70, 80, 90, 100, 110, 125, 150, 175, 200 }, Clears = { 0, 5, 10, 15, 20, 30, 40, 50, 60, 70, 80, 90 }; static readonly string[][] Shows = { new[] { "players", "How many players" }, new[] { "vehicles", "How many vehicles" }, new[] { "time", "How long you have hosted" }, new[] { "refused", "Who was refused last, for 30 seconds" } };
    PointF held; bool holding; float? cardX, cardY; RectangleF cardAt;      // where the hand holds it, and where it is while it is held (0 to 100)
    static int Ini_(string name, int normal, int least, int most) { int n; return int.TryParse(Core.GetIni(Tools, name), out n) ? Math.Max(least, Math.Min(most, n)) : normal; }
    static float[] Place_() { var p = (Core.GetIni(Tools, "display place") ?? "bottom").Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries); int x, y; return p.Length == 2 && int.TryParse(p[0], out x) && int.TryParse(p[1], out y) ? new float[] { Math.Max(0, Math.Min(100, x)), Math.Max(0, Math.Min(100, y)) } : null; }
    void Put_(float x, float y) { Rule_("display place", (int)Math.Round(x) + " " + (int)Math.Round(y)); }
    void CardPage() {
        bool old = Older("1.6"); Title("YOUR CARD IN THE GAME", 1370); Hollow("card back", "BACK", 1390, 175, 163, 46, 16, Back); T(old ? "This needs Host Tools 1.6. Install or update it on the Mods page first." : "A small card that only you see while you host. A change shows in the game within a second.", text, 18, old ? Orange : White, 267, 251);
        bool on = Core.On(Core.GetIni(Tools, "host display") ?? "false"), locked = Core.Locked; Box(267, 279, 1286, 64, 16, Panel_, on ? Green : Edge); T("Show it while I host", bold, 20, White, 288, 311); if (old) Explain("card on",288,293,1243,38); else Toggle("card on", on, 1478, 297, () => Rule_("host display", on ? "false" : "true"));
        var place = Place_(); if (holding) place = cardX != null ? new[] { cardX.Value, cardY.Value } : place ?? new float[] { 50, 100 }; bool own = place != null; string shows = Core.GetIni(Tools, "display shows") ?? "players vehicles time refused"; int size = Ini_("display size", 100, 50, 200), clear = Ini_("display see-through", 15, 0, 90);
        Box(267, 359, 858, 561, 16, Panel_, Edge); T(own ? "Drag the card to where you want it." : "Drag the card to give it a place of its own.", text, 17, old ? Grey : White, 288, 384); if (old) Explain("card bottom",926,366,178,36); else Tab("card bottom", "BOTTOM CENTRE", 926, 366, 178, 36, !own, () => Rule_("display place", "bottom"));
        // the screen: sky, ground, and the card at its real size
        var flat = g.Fix(Tv.X + Tv.Width / 2, Tv.Y + Tv.Height / 2, true); var clip = g.Clip; g.SetClip(Tv); using (var b = new SolidBrush(Paint_("#5B7C8F"))) g.FillRectangle(b, Tv); using (var b = new SolidBrush(Paint_("#6E6248"))) g.FillPolygon(b, new[] { new PointF(288, 660), new PointF(470, 618), new PointF(690, 640), new PointF(900, 600), new PointF(1104, 632), new PointF(1104, 868), new PointF(288, 868) }); using (var b = new SolidBrush(Paint_("#54492F"))) g.FillPolygon(b, new[] { new PointF(288, 760), new PointF(610, 716), new PointF(1104, 752), new PointF(1104, 868), new PointF(288, 868) });
        float k = Tv.Width / 1920; var lines = new List<string>(); string who = shows.Contains("players") ? "3 players" : "", cars = shows.Contains("vehicles") ? "8 vehicles" : "", first = string.Join(", ", new[] { who, cars }.Where(s => s != "").ToArray()); if (first != "") lines.Add(first); if (shows.Contains("time")) lines.Add("Hosting for 1 h 5 min"); string bad = shows.Contains("refused") ? "Refused: Dave, Excavator" : "";
        if (own) {
            k *= size / 100f; string head1 = locked ? "LOCKDOWN ON" : "YOUR GAME"; float w = Math.Max(Wide(head1, head, 17 * k), lines.Concat(new[] { bad }).Where(s => s != "").Select(s => Wide(s, bold, 17 * k)).DefaultIfEmpty(0).Max()) + 34 * k, h = (15.4f + 23 * (1 + lines.Count + (bad != "" ? 1 : 0))) * k, edge = 16 * k, roomX = Tv.Width - w - edge * 2, roomY = Tv.Height - h - edge * 2; float x = Tv.X + edge + roomX * place[0] / 100, y = Tv.Y + edge + roomY * place[1] / 100; cardAt = new RectangleF(x, y, w, h);
            using (var b = new SolidBrush(Color.FromArgb((int)(255 * (1 - clear / 100f)), 16, 17, 20))) g.FillRectangle(b, cardAt); using (var b = new SolidBrush(locked ? Red : Yellow)) g.FillRectangle(b, x, y, 6 * k, h); float at = y + 17 * k; T(head1, head, 17 * k, locked ? Red : Yellow, x + 20 * k, at); foreach (var s in lines) { at += 23 * k; T(s, bold, 17 * k, White, x + 20 * k, at); } if (bad != "") T(bad, bold, 17 * k, Orange, x + 20 * k, at + 23 * k);
        } else {
            float w = 420 * k, h = 78 * k, x = Tv.X + (Tv.Width - w) / 2, y = Tv.Bottom - h - 26 * k; cardAt = new RectangleF(x, y, w, h); using (var b = new SolidBrush(Paint_("#E7D594"))) g.FillRectangle(b, cardAt); T("YOUR GAME", bold, 19 * k, Dark, x + w / 2, y + 24 * k, 1); T("3 players, 8 vehicles, 1 h 5 min", text, 19 * k, Dark, x + w / 2, y + 52 * k, 1);
        }
        if (Hot("card") || holding) using (var p = new Pen(White, 2)) g.DrawRectangle(p, cardAt.X - 2, cardAt.Y - 2, cardAt.Width + 4, cardAt.Height + 4); g.Clip = clip; using (var p = new Pen(Edge, 2)) g.DrawRectangle(p, Tv.X, Tv.Y, Tv.Width, Tv.Height);
        if (old) Explain("card drag",cardAt.X,cardAt.Y,cardAt.Width,cardAt.Height); else Spot_("card", cardAt.X - 6, cardAt.Y - 6, cardAt.Width + 12, cardAt.Height + 12, () => { }); g.Transform = flat; T(own ? "It snaps to the edges and the middle." : "This is the mod loader's card. It cannot be moved or resized.", text, 16, Grey, 288, 894);
        // how it looks
        Box(1141, 359, 412, 561, 16, Panel_, Edge); T("LOOK", head, 21, White, 1162, 390); bool can = own && !old; if (!can) Words("Size, see-through and what it shows are for a card with a place of its own.", text, 16.5f, Grey, 1162, 412, 370);
        else {
            Choice_("Size", "size", "display size", size, Bigs, 432); Choice_("See-through", "clear", "display see-through", clear, Clears, 484); Rule(1162, 516, 1531, 516, Edge);
            for (int i = 0; i < Shows.Length; i++) { string s = Shows[i][0]; bool yes = shows.Contains(s); float y = 545 + i * 46; if (i == 3) { T("Who was refused last", text, 17.5f, White, 1162, y - 8); T("for 30 seconds", text, 15, Grey, 1162, y + 13); } else T(Shows[i][1], text, 17.5f, White, 1162, y); Toggle("show " + s, yes, 1479, y - 14, () => Rule_("display shows", string.Join(" ", Shows.Select(z => z[0]).Where(z => (z == s) != shows.Contains(z)).ToArray()))); }
        }
        Rule(1162, 716, 1531, 716, Edge); string key = Core.GetIni(Tools, "display key") ?? "none"; bool wait = catching == "display key"; T("Key to show and hide it", text, 17.5f, old ? Grey : White, 1162, 746); Box(1162, 768, 150, 40, 6, Dark, wait ? Yellow : Edge, wait ? 2.4f : 1.5f); T(wait ? "Press a key" : key == "" || key.ToLowerInvariant() == "none" ? "No key" : key, bold, 16, wait ? Yellow : White, 1237, 788, 1);
        if (old) Explain("card on key",1162,768,369,40); else { Hollow("key display key", "CHANGE", 1322, 768, 110, 40, 15, () => { catching = wait ? "" : "display key"; keyNote = ""; Invalidate(); }); Hollow("no display key", "NONE", 1442, 768, 89, 40, 15, () => Rule_("display key", "none")); } if (keyNote != "") Words(keyNote, text, 15.5f, Yellow, 1162, 816, 370); T(locked ? "It shows the lockdown now, as that is on." : "A lockdown always shows on it, in red.", text, 15.5f, Grey, 1162, 896);
    }
    void Choice_(string t, string id, string set, int now, int[] steps, float y) { int less = steps.LastOrDefault(z => z < now), more = steps.FirstOrDefault(z => z > now); T(t, text, 17.5f, White, 1162, y); Step("less " + id, false, 1337, y, steps.Any(z => z < now), () => Rule_(set, less.ToString())); T(now + " %", bold, 16.5f, White, 1434, y, 1); Step("more " + id, true, 1491, y, more != 0, () => Rule_(set, more.ToString())); }
    PointF OnTv(PointF q) { float cx = Tv.X + Tv.Width / 2, cy = Tv.Y + Tv.Height / 2, k = Math.Min(sheet.KX, sheet.KY); var c = sheet.At(cx, cy - Up); return new PointF(cx + (q.X - c.X) / k, cy + (q.Y - Up - c.Y) / k); }      // from the window to the little screen
    bool Take(PointF q) { if (page != "card" || Older("1.6") || !RectangleF.Inflate(cardAt, 6, 6).Contains(q = OnTv(q))) return false; held = new PointF(q.X - cardAt.X, q.Y - cardAt.Y); return holding = true; }
    static float Snap(float v) { return v < 4 ? 0 : v > 96 ? 100 : Math.Abs(v - 50) < 2.5f ? 50 : v; }
    void Carry(PointF q) {
        q = OnTv(q);
        float k = Tv.Width / 1920 * Ini_("display size", 100, 50, 200) / 100f, edge = 16 * k, roomX = Tv.Width - cardAt.Width - edge * 2, roomY = Tv.Height - cardAt.Height - edge * 2;
        cardX = Snap(Math.Max(0, Math.Min(100, (q.X - held.X - Tv.X - edge) / Math.Max(1, roomX) * 100))); cardY = Snap(Math.Max(0, Math.Min(100, (q.Y - held.Y - Tv.Y - edge) / Math.Max(1, roomY) * 100))); Invalidate();
    }
    void Drop_() { holding = false; if (cardX != null) Put_(cardX.Value, cardY.Value); cardX = cardY = null; Invalidate(); }
    // a key for the card, while the page waits for one
    void Took(string n) {
        var used = new[] { "key q", "key whitelist", "key show", "key reload", "key despawn", "key lockdown", "key stamp", "key paint" }; if (n == "") keyNote = "That key can't be used. Try an F key, a letter or a number."; else if (n == "F10") keyNote = "F10 opens the mod loader's own menu. Pick another."; else if (n == "Q") keyNote = "Q is the game's own key for the vehicle. Pick another."; else if (used.Any(a => string.Equals(Core.Set[a], n, StringComparison.OrdinalIgnoreCase))) keyNote = n + " is already used for something else here."; else if (string.Equals(Core.GetIni(Tools, catching == "map key" ? "display key" : "map key") ?? "", n, StringComparison.OrdinalIgnoreCase)) keyNote = n + (catching == "map key" ? " already shows and hides your card in the game." : " already shows and hides your map in the game."); else { string set = catching; catching = keyNote = ""; Rule_(set, n); }
    }

    // ---- what the notes come from, once a second
    string problemRun = "", ready = ""; bool looking; DateTime lookAt = DateTime.MaxValue;
    // new versions: looked for when the app starts and every half hour while it is open, in the background. Only the list is read (a few
    // kilobytes); nothing is installed without a click
    void Lookout() {
        if (Core.On(Core.Set["check on startup"]) && !busy && !looking && DateTime.UtcNow >= lookAt) {
            looking = true; lookAt = DateTime.UtcNow.Add(Every); System.Threading.ThreadPool.QueueUserWorkItem(o => { bool got = false; try { Core.FetchBook(); got = true; } catch { } try { BeginInvoke((Action)(() => { looking = false; if (!got) lookAt = DateTime.UtcNow.AddMinutes(5); Look(true); })); } catch { } });
        }
        var l = Core.Game == "" ? new List<Mod>() : Core.Old().Where(Core.Fits).ToList(); string now = Core.AppOld ? "UPDATE TO " + Core.Book.AppVersion : l.Count == 1 ? "1 MOD UPDATE READY" : l.Count > 1 ? l.Count + " MOD UPDATES READY" : ""; if (now != ready) { ready = now; Invalidate(); }
        if (ready == "" || looking || busy || Core.Set["told"] == Core.Book.Number.ToString() || Core.AppOld && Core.Set["told"] == Core.Book.Number + " app") return;      // "app": asked while the app itself was old. Mods that could not come along are asked for once more
        if (noted != Core.Book.Number) { noted = Core.Book.Number; Note.Show("update", Core.AppOld ? "Version " + Core.Book.AppVersion + " is ready" : "Updates for your mods are ready", running ? "Install it when you have finished playing." : "Open Project Gravel to install it."); }
        if (running || ask != null || catching != "" || WindowState == FormWindowState.Minimized) return;      // asked once for each new version, and never in the middle of a game
        Core.Set["told"] = Core.Book.Number + (Core.AppOld ? " app" : ""); Core.SaveSettings(); string mods = l.Count == 0 ? "" : " Mods: " + string.Join(", ", l.Select(m => m.Name + " " + m.Version).ToArray()) + ".";
        Ask(Core.AppOld ? "Version " + Core.Book.AppVersion + " is ready" : "Updates are ready", (Core.AppOld && Core.Book.News != "" ? "New: " + Core.Book.News : Core.AppOld ? "There is a new version for you." : "Your mods have to match this app.") + mods + " Your settings stay.", "UPDATE NOW", CheckAll, "LATER");
    }
#if TEST
    static readonly TimeSpan Every = TimeSpan.FromSeconds(double.Parse(Environment.GetEnvironmentVariable("PG_LOOK") ?? "1800"));
#else
    static readonly TimeSpan Every = TimeSpan.FromMinutes(30);
#endif
    int noted = -1; readonly DateTime countFrom = DateTime.UtcNow.AddSeconds(20);
    void Watch() {
        Lookout(); BySite(); if (DateTime.UtcNow > countFrom) Counter.Look(DateTime.UtcNow);
        if (Quiet.Tick()) Say("Quiet mode has ended"); Note.Tick();
        if (!running) problemRun = ""; else if (now_.LoaderRan && !now_.Starting && problemRun == "") {
            var bad = Core.Book.Mods.Where(m => Core.Installed(m.Id) != "" && (!now_.Loaded(m) || now_.Refused(m))).Select(m => m.Name).ToList(); if (bad.Count == 0) problemRun = "fine"; else if (problemAt == DateTime.MinValue) problemAt = DateTime.UtcNow; else if (DateTime.UtcNow - problemAt > TimeSpan.FromSeconds(20)) { problemRun = "told"; Note.Show("problem", bad.Count == 1 ? bad[0] + " did not start" : bad.Count + " mods did not start", bad.Count == 1 ? "Restart Dirt Town, or look at the Mods page." : string.Join(", ", bad.ToArray()) + ". Restart Dirt Town, or look at the Mods page."); }
        }
        if (problemRun != "") problemAt = DateTime.MinValue;
    }
    DateTime problemAt = DateTime.MinValue;
}
