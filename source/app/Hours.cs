// Who drove what, and for how long, in the games you host. Host Tools says who sits where every two seconds; this only adds it up.
// It stays on this PC (hours.json). The page with everybody's strengths is in here as well. Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

static class Hours {
    public const string Host = "host"; public const int Wide = 10, Warn = 15 * 60, Away = 60 * 60; const int MostPeople = 1000, MostKinds = 200;      // metres, seconds
    public class Driven { public string Name = ""; public double Seconds; }
    public class Person { public string Name = ""; public Dictionary<string, Driven> By = new Dictionary<string, Driven>(); public double Here, Still, Longest; public DateTime Seen; }
    public class Kept { public Dictionary<string, Person> People = new Dictionary<string, Person>(); public List<string> Hidden = new List<string>(); }
    class Spot { public int X, Z; public DateTime Since; public double Counted; }
    static Kept book; static bool unsaved; static DateTime saved, last; static string run = ""; static readonly Dictionary<string, Spot> spots = new Dictionary<string, Spot>();
    static string Store { get { return Files.In("hours.json"); } }
    public static Kept Book { get {
        if (book != null) return book; book = Files.Get<Kept>(Store) ?? new Kept(); if (book.People == null) book.People = new Dictionary<string, Person>(); if (book.Hidden == null) book.Hidden = new List<string>();
        foreach (var k in book.People.Where(p => p.Value == null || p.Value.By == null).Select(p => p.Key).ToList()) book.People.Remove(k);
        foreach (var p in book.People.Values) { foreach (var k in p.By.Where(b => b.Value == null || !Fine(b.Value.Seconds)).Select(b => b.Key).ToList()) p.By.Remove(k); if (!Fine(p.Here)) p.Here = 0; if (!Fine(p.Still)) p.Still = 0; if (!Fine(p.Longest)) p.Longest = 0; } return book; } }
    static bool Fine(double s) { return s >= 0 && s < 1e9; }
    public static void Fresh() { book = null; unsaved = false; run = ""; spots.Clear(); last = saved = DateTime.MinValue; }
    public static void Save() { try { Files.Put(Store, Files.Json().Serialize(Book)); unsaved = false; saved = DateTime.UtcNow; } catch { } }
    public static void Flush() { if (unsaved) Save(); }
    public static string Key(Core.Player p) { return p.Place == 0 ? Host : p.Steam; }

    // once a second. Only real time counts, and never more than a few seconds at once: a sleeping PC or a paused game adds nothing
    public static void Look(Core.LiveGame g, DateTime now) {
        double passed = (now - last).TotalSeconds; last = now; if (g == null || g.State != "hosting" || g.Paused) { spots.Clear(); if (unsaved) Save(); return; }
        if (g.Run != run) { run = g.Run; spots.Clear(); } if (passed <= 0 || passed > 6) { passed = 0; spots.Clear(); } var here = new HashSet<string>();
        foreach (var p in g.Players) {
            string k = Key(p); if (k == "" || p.Place == 0 && p.X == 0 && p.Z == 0) continue; here.Add(k); Person who; if (!Book.People.TryGetValue(k, out who)) Book.People[k] = who = new Person(); who.Name = p.Name; who.Seen = now; if (Book.Hidden.Remove(k)) unsaved = true;
            Spot s; if (!spots.TryGetValue(k, out s) || (double)(p.X - s.X) * (p.X - s.X) + (double)(p.Z - s.Z) * (p.Z - s.Z) > Wide * Wide) spots[k] = s = new Spot { X = p.X, Z = p.Z, Since = now };
            double still = (now - s.Since).TotalSeconds; if (still >= Away) { who.Still += still - s.Counted; s.Counted = still; who.Longest = Math.Max(who.Longest, still); }
            who.Here += passed; if (passed > 0) unsaved = true; var m = g.Machines.FirstOrDefault(x => x.Driver == p.Place); if (m == null || still >= Away) continue;      // parked for an hour with somebody in it is not driving
            Driven d; if (!who.By.TryGetValue(m.Id, out d)) { if (who.By.Count >= MostKinds) continue; who.By[m.Id] = d = new Driven(); } d.Name = m.Name; d.Seconds += passed;
        }
        foreach (var k in spots.Keys.Where(k => !here.Contains(k)).ToList()) spots.Remove(k);
        if (Book.People.Count > MostPeople) foreach (var k in Book.People.Where(p => p.Key != Host && !here.Contains(p.Key)).OrderBy(p => p.Value.Seen).Take(Book.People.Count - MostPeople).Select(p => p.Key).ToList()) Book.People.Remove(k);
        if (unsaved && DateTime.UtcNow - saved > TimeSpan.FromMinutes(2)) Save();
    }
    public static int StillFor(string key, DateTime now) { Spot s; return spots.TryGetValue(key, out s) ? (int)Math.Max(0, (now - s.Since).TotalSeconds) : 0; }
#if TEST
    public static void Pretend(string key, int minutes, DateTime? now = null) { Spot s; if (spots.TryGetValue(key, out s)) s.Since = (now ?? DateTime.UtcNow).AddMinutes(-minutes); }
#endif
    public static double Total(Person p) { return p.By.Values.Sum(d => d.Seconds); }
    // what somebody is, from the hours they really drove: nothing is invented
    public static string Rank(string key) {
        Person p; if (!Book.People.TryGetValue(key, out p) || p.By.Count == 0 || Total(p) < 3600) return "Trainee"; var top = p.By.OrderByDescending(d => d.Value.Seconds).First();
        bool best = top.Value.Seconds >= 7200 && Book.People.Count(o => o.Value.By.ContainsKey(top.Key)) > 1 && Book.People.All(o => o.Key == key || !o.Value.By.ContainsKey(top.Key) || o.Value.By[top.Key].Seconds < top.Value.Seconds);
        return Lang.Fill(best ? "Lead operator: {0}" : "Operator: {0}", top.Value.Name);
    }
    public static void Forget(string key) { Book.People.Remove(key); Book.Hidden.Remove(key); spots.Remove(key); Save(); }
    public static bool IsHidden(string key) { return Book.Hidden.Contains(key); }
    public static void Hide(IEnumerable<string> keys) { foreach (var k in keys) if (!Book.Hidden.Contains(k)) Book.Hidden.Add(k); Save(); }
    public static void ShowAll() { Book.Hidden.Clear(); Save(); }
}

partial class Window {
    static string Span(double s) { return s >= 60 ? For_((int)s) : "0 min"; }
    // how long somebody has stood still: nothing at first, then amber, then red
    bool StillNote(string key, float x, float middle, float most, float px = 16) {
        int s = Hours.StillFor(key, DateTime.UtcNow); if (s < Hours.Warn) return false; N(Lang.Fill(s >= Hours.Away ? "AFK for {0}" : "Still for {0}", Lang.Of(For_(s))), bold, px, s >= Hours.Away ? Red : Orange, x, middle, most); return true;
    }
    void AskKick(Core.LiveGame l, int place) {
        var p = l.Players.FirstOrDefault(z => z.Place == place); if (p == null) return; int s = Hours.StillFor(p.Steam, DateTime.UtcNow);
        Ask(Lang.Fill("Kick {0}?", p.Name), (s >= Hours.Warn ? Lang.Fill("They have been within 10 metres for {0}.", Lang.Of(For_(s))) + " " : "") + Lang.Of("They leave your game now and see that the host removed them. They can join again. To keep them from spawning, use MANAGE."), "KICK", () => Safe(() => { Fleet.Kick(l, place); Say(Lang.Fill("Kicking {0}", p.Name)); }));
    }
    void StrengthsPage() {
        Title("STRENGTHS"); T("Who is good at what, from the time they really drove in your games.", text, 18, White, 267, 251);
        var here = new HashSet<string>(game == null || game.State != "hosting" ? new string[0] : game.Players.Select(p => Hours.Key(p)).Where(k => k != "")); var all = Hours.Book.People.ToList();
        var l = all.OrderByDescending(p => here.Contains(p.Key)).ThenByDescending(p => Hours.Total(p.Value)).ThenBy(p => p.Key, StringComparer.Ordinal).ToList(); int now = l.Count(p => here.Contains(p.Key));
        string[] heads = { "Players", "Here now", "Time driven" }, values = { all.Count.ToString(), now.ToString(), Span(all.Sum(p => Hours.Total(p.Value))) };
        for (int i = 0; i < 3; i++) { float x = 267 + i * 432; Box(x, 280, 422, 58, 12, Panel_, Edge); T(values[i], bold, 23, Yellow, x + 20, 309); T(heads[i], text, 17, Grey, x + 402, 309, 2); }
        const float top = 350, view = 526, step = 126; if (l.Count == 0) { Box(267, top, 1286, 120, 14, Panel_, Edge); T("Nothing yet. Host a game with this app open, and the time counts by itself.", text, 18, Grey, 290, top + 60); }
        var old = g.Clip; var inside = new RectangleF(262, top, 1296, view); int before = spots.Count; g.SetClip(inside);
        for (int i = 0; i < l.Count; i++) {
            float y = top + 1 + i * step - Off("strengths"); if (y > top + view || y + step < top) continue; var p = l[i].Value; string key = l[i].Key; bool on = here.Contains(key), away = Hours.StillFor(key, DateTime.UtcNow) >= Hours.Away;
            Box(267, y, 1286, 116, 14, Panel_, away ? Red : Edge, away ? 2.4f : 1.5f); Dot(293, y + 30, on ? Green : Grey); N(key == Hours.Host ? Lang.Of("You") : p.Name, bold, 21, White, 310, y + 30, 300); N(Hours.Rank(key), bold, 16.5f, Yellow, 290, y + 59, 320);
            if (!on || !StillNote(key, 290, y + 88, 320)) T(on ? "Here now" : "Last here: " + Ago(p.Seen), text, 16, on ? Green : Grey, 290, y + 88, 0, 320);
            var by = p.By.Values.OrderByDescending(d => d.Seconds).Take(3).ToList(); double most = by.Count == 0 ? 1 : Math.Max(1, by[0].Seconds);
            for (int n = 0; n < by.Count; n++) { float m = y + 27 + n * 31; N(by[n].Name, text, 17, White, 640, m, 205); Box(855, m - 6, 300, 12, 0, Dark, null); Box(855, m - 6, by[n].Seconds < 60 ? 6 : Math.Max(6, (float)(300 * by[n].Seconds / most)), 12, 0, n == 0 ? Yellow : Grey, null); T(Span(by[n].Seconds), bold, 16.5f, White, 1172, m, 0, 110); } if (by.Count == 0) T("Has not driven yet", text, 17, Grey, 640, y + 58);
            T(Lang.Fill("{0} in your games", Lang.Of(Span(p.Here))), bold, 16.5f, White, 1531, y + 27, 2, 235); if (p.Still > 0) T(Lang.Fill("AFK so far: {0}", Lang.Of(Span(p.Still))), text, 15.5f, Grey, 1531, y + 53, 2, 235); if (key != Hours.Host && People.Find(key) != null) { Mine("strong " + key, key, 1395, y + 88); var seat = on && away && Fleet.CanKick(game) ? game.Players.FirstOrDefault(q => q.Steam == key) : null; if (seat != null) { var l0 = game; string kid = "kick " + key; Box(1290, y + 74, 95, 28, 7, Hot(kid) ? Red : Dark, Red); T("KICK", head, 14, Hot(kid) ? Dark : White, 1337, y + 88, 1); Spot_(kid, 1290, y + 70, 95, 36, () => AskKick(l0, seat.Place)); } }
        }
        Keep(before, inside); g.Clip = old; Bar("strengths", 1562, top, view, l.Count * step - 9, view);
        T("Counts while you host with this app open, and stays on this PC. AFK: within 10 metres for an hour. Digging on one spot can look the same.", text, 16, Grey, 267, 898, 0, 1286);
    }
}
