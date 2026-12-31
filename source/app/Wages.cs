// Project Gravel Mod Manager, pay: the host pays guests a wage for role play, when both want it. Made by razzerspark, whose idea it was.
// Every player's money lies in their own game, so the guest's own Crew Sync puts the wage in (source/mods/crew_line.h). The host's money stays as
// it is. Only with extreme role play does it come out of the host's money. The host can have a wage too. This file decides who is due, and when, and keeps both sides' books. Nobody is paid unless the host
// switched it on and saw that the money is read right, and the guest said yes. A yes counts until the guest leaves that game.
// The books stay on this PC (pay.json), with this PC's own clock.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

static class Wages {
    public const string Plain = "General work", Joke = "Leaning on a shovel"; public const int MostMuch = 100000000;
    public static readonly string[] Jobs = { "Hauling", "Excavating", "Front loading", "Dozing", "Rolling", "Hooklift driving", "Crushing", "Screening", Plain, Joke };
    public static readonly int[] Sums = { 5, 10, 25, 50, 75, 100, 150, 200, 250, 300, 400, 500, 750, 1000, 1500, 2000, 2500, 5000, 10000, 25000, 50000, 100000 }, Every = { 1, 2, 5, 10, 15, 20, 30, 45, 60, 90, 120 }, Aways = { 5, 10, 15, 20, 30, 45, 60 };

    // ---- what is kept
    public class Worker { public string Name = "", Job = ""; public int Much = -1; public long Earned; }      // Much: -1 as everybody, 0 is not paid
    public class Part { public string Who = "", Steam = "", Job = ""; public int Times, Much; public DateTime From, To; }      // one job in a row: many paydays, one line
    public class Session { public string Id = ""; public bool Out; public string Host = ""; public DateTime From, To; public List<Part> Parts = new List<Part>(); }
    public class Due { public bool Real; public string No = "", Steam = "", Name = "", Job = "", Run = ""; public int Much; public DateTime At; }
    public class Kept {
        public bool On, WhenAfk = true, Told, Real, Own; public int Much = 100, Minutes = 30, Afk = 30; public string Checked = "", Name = "";      // Real: extreme role play, the wages come out of the host's own money. Own: the host is paid too. Checked: the game version on which the host saw that the money is right
        public Dictionary<string, Worker> People = new Dictionary<string, Worker>(); public List<Session> Book = new List<Session>(); public List<string> Seen = new List<string>(); public List<Due> Open = new List<Due>(); public long OldIn, OldOut;
    }
    static Kept kept; static bool unsaved; static DateTime saved;
    public static Kept Set { get {
        if (kept != null) return kept; kept = Files.Get<Kept>(Files.In("pay.json")) ?? new Kept(); var k = kept; if (k.People == null) k.People = new Dictionary<string, Worker>(); if (k.Book == null) k.Book = new List<Session>(); if (k.Seen == null) k.Seen = new List<string>(); if (k.Open == null) k.Open = new List<Due>(); k.Checked = k.Checked ?? ""; k.Name = Places.Tidy(k.Name);
        k.Much = Math.Max(1, Math.Min(MostMuch, k.Much)); k.Minutes = Math.Max(1, Math.Min(1440, k.Minutes)); k.Afk = Math.Max(5, Math.Min(60, k.Afk)); k.Book.RemoveAll(s => s == null || s.Id == null || s.Parts == null || s.Parts.Any(p => p == null || p.Much < 0 || p.Times < 0)); k.Open.RemoveAll(d => d == null || d.No == null || d.Steam == null);
        foreach (var p in k.People.Where(p => p.Value == null).Select(p => p.Key).ToList()) k.People.Remove(p); foreach (var p in k.People.Values) { p.Job = Jobs.Contains(p.Job) ? p.Job : ""; p.Much = Math.Max(-1, Math.Min(MostMuch, p.Much)); if (p.Earned < 0) p.Earned = 0; } return k; } }
    public static void Save() { Files.Put(Files.In("pay.json"), Files.Json().Serialize(Set)); unsaved = false; saved = DateTime.UtcNow; }
    public static void Flush() { if (unsaved) try { Save(); } catch { } }
    public static void Fresh() { kept = null; unsaved = false; last = DateTime.MinValue; Leave(); run = ""; now.Clear(); clock.Clear(); drove.Clear(); lunch.Clear(); fine.Clear(); rang.Clear(); note.Clear(); Purse = null; ModPays = false; SteamName = ""; }
    public static Worker Of(string steam, bool make = false) { Worker w; if (!Set.People.TryGetValue(steam, out w)) { w = new Worker(); if (make) Set.People[steam] = w; } return w; }
    public static int MuchOf(string steam) { int m = Of(steam).Much; return m < 0 ? Set.Much : m; }

    public static Func<string> Version = Core.Build;      // the checks have no game

    // ---- what the mod says, read by Crew.cs
    public class Line { public bool Can, Wish; }
    public static bool ModPays; public static double? Purse; public static string SteamName = "";
    static readonly Dictionary<string, Line> now = new Dictionary<string, Line>(); static readonly List<string[]> done = new List<string[]>(), got = new List<string[]>(); static bool hostPays; static string offer = "";
    public static void Clear() { ModPays = hostPays = false; Purse = null; offer = ""; now.Clear(); done.Clear(); got.Clear(); }
    public static void Row(string[] r) {
        double d; if (r[0] == "pays") ModPays = true; else if (r[0] == "name" && r.Length == 2) SteamName = Places.Tidy(r[1]); else if (r[0] == "purse" && r.Length == 2 && double.TryParse(r[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out d)) Purse = d;
        else if (r[0] == "wage" && r.Length == 4) now[r[1]] = new Line { Can = r[2] == "1", Wish = r[3] == "1" }; else if (r[0] == "pay" && r.Length == 3) done.Add(r); else if (r[0] == "got" && r.Length == 4) got.Add(r); else if (r[0] == "canpay" && r.Length == 2) hostPays = r[1] == "1"; else if (r[0] == "terms" && r.Length == 7) offer = string.Join("\t", r.Skip(1).ToArray());
    }
    public static Line LineOf(string steam) { Line l; return now.TryGetValue(steam, out l) ? l : null; }

    // ---- the host, once a second
    static DateTime last; static string run = ""; static long lastNo;
    static readonly Dictionary<string, double> clock = new Dictionary<string, double>(); static readonly Dictionary<string, Dictionary<string, double>> drove = new Dictionary<string, Dictionary<string, double>>();
    static readonly HashSet<string> lunch = new HashSet<string>(), fine = new HashSet<string>(), rang = new HashSet<string>(); static readonly Dictionary<string, string> note = new Dictionary<string, string>();
    public static bool Ready { get { return Set.On && Set.Checked != "" && Set.Checked == Version() && Purse != null; } }
    public static bool Away(string steam) { return Hours.StillFor(steam, last) >= Set.Afk * 60; }
    public static bool Paused(string steam) { return Away(steam) && (!Set.WhenAfk || lunch.Contains(steam)); }
    public static bool Asks(string steam) { var l = LineOf(steam); return Set.On && Set.WhenAfk && l != null && l.Wish && MuchOf(steam) > 0 && Away(steam) && !lunch.Contains(steam) && !fine.Contains(steam); }      // on a lunch break? The host has to say
    public static void Answer(string steam, bool pause) { if (pause) { lunch.Add(steam); fine.Remove(steam); } else { fine.Add(steam); lunch.Remove(steam); } }
    public static int Next(string steam) { double c; clock.TryGetValue(steam, out c); return (int)Math.Max(0, Set.Minutes * 60 - c); }
    public static string Note_(string steam) { string s; return note.TryGetValue(steam, out s) ? s : ""; }
    public static string JobOf(Core.Machine m) {
        string id = m.Id ?? ""; if (id.Equals("hooklift", StringComparison.OrdinalIgnoreCase) || (m.Name ?? "").IndexOf("hooklift", StringComparison.OrdinalIgnoreCase) >= 0) return "Hooklift driving";
        switch (Core.TypeOf(new Core.Vehicle { Id = id, Name = m.Name ?? "" })) { case "Excavators": return "Excavating"; case "Wheel loaders": return "Front loading"; case "Bulldozers": return "Dozing"; case "Haul trucks": return "Hauling"; case "Rollers and compactors": return "Rolling"; case "Crushers": return "Crushing"; case "Screeners": return "Screening"; default: return ""; }
    }
    // what they drove most in this game, after two minutes of it. Only a hint: the host picks
    public static string Hint(string steam) { Dictionary<string, double> d; if (!drove.TryGetValue(steam, out d) || d.Count == 0) return ""; var top = d.OrderByDescending(x => x.Value).First(); return top.Value >= 120 ? top.Key : ""; }
    public static double HintFor(string steam) { string h = Hint(steam); return h == "" ? 0 : drove[steam][h]; }

    public static void Look(Core.LiveGame g, DateTime t) {
        double passed = (t - last).TotalSeconds; last = t; if (passed <= 0 || passed > 6) passed = 0; bool host = g != null && g.State == "hosting";
        if (host && g.Run != run) { run = g.Run; clock.Clear(); drove.Clear(); lunch.Clear(); fine.Clear(); rang.Clear(); note.Clear(); foreach (var d in Set.Open.Where(d => d.Run != run).ToList()) { Set.Open.Remove(d); unsaved = true; } }      // what was on its way when the last game ended is never sent again
        if (host) { Settle(g, t); if (!g.Paused) foreach (var p in g.Players.Where(p => p.Place != 0 && p.Steam.Length == 17)) Clock(g, p, passed, t); if (!g.Paused) OwnClock(g, passed, t); }
        if (unsaved && t - saved > TimeSpan.FromSeconds(20)) Flush();
    }
    static void Clock(Core.LiveGame g, Core.Player p, double passed, DateTime t) {
        string k = p.Steam; var m = g.Machines.FirstOrDefault(x => x.Driver == p.Place); bool away = Hours.StillFor(k, t) >= Set.Afk * 60; if (!away) { lunch.Remove(k); fine.Remove(k); rang.Remove(k); } else if (Asks(k) && rang.Add(k)) { Crew.Say(Lang.Fill("Is {0} on a lunch break? Look under Players.", p.Name)); Note.Show("lunch", Lang.Fill("Is {0} on a lunch break?", p.Name), "Open Players, Everybody so far to pause their pay."); }
        if (m != null && !away) { string j = JobOf(m); if (j != "") { Dictionary<string, double> d; if (!drove.TryGetValue(k, out d)) drove[k] = d = new Dictionary<string, double>(); double was; d.TryGetValue(j, out was); d[j] = was + passed; } }
        var l = LineOf(k); int much = MuchOf(k); if (!Ready || l == null || !l.Can || !l.Wish || much <= 0) { clock.Remove(k); return; } if (away && (!Set.WhenAfk || lunch.Contains(k))) return;      // on a break the clock stands still
        double c; clock.TryGetValue(k, out c); clock[k] = c += passed; if (c < Set.Minutes * 60 || Set.Open.Any(d => d.Steam == k)) return; clock[k] = 0;
        var w = Of(k, true); w.Name = p.Name;
        Set.Open.Add(new Due { No = NextNo(t), Real = Set.Real, Steam = k, Name = p.Name, Much = much, Job = w.Job == "" ? Plain : w.Job, Run = g.Run, At = t }); unsaved = true; try { Save(); } catch { }
    }
    public const string Self = "0", OwnGame = "Your own game"; public static string OwnJob = "";
    static void OwnClock(Core.LiveGame g, double passed, DateTime t) {      // the host's own wage: only while somebody plays with them, or it would be money for nothing
        if (!Ready || !Set.Own || !g.Players.Any(p => p.Place != 0)) { if (!Set.Own) clock.Remove(Self); return; } if (!Set.WhenAfk && Hours.StillFor(Hours.Host, t) >= Set.Afk * 60) return;
        var m = g.Machines.FirstOrDefault(x => x.Driver == 0); string j = m == null ? "" : JobOf(m); if (j != "") OwnJob = j; double c; clock.TryGetValue(Self, out c); clock[Self] = c += passed; if (c < Set.Minutes * 60 || Set.Open.Any(d => d.Steam == Self)) return; clock[Self] = 0;
        Set.Open.Add(new Due { No = NextNo(t), Steam = Self, Much = Set.Much, Job = OwnJob == "" ? Plain : OwnJob, Run = g.Run, At = t }); unsaved = true; try { Save(); } catch { }
    }
    static string NextNo(DateTime t) { lastNo = Math.Max(lastNo + 1, (long)(t - new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds); return lastNo.ToString(CultureInfo.InvariantCulture); }
    static void Settle(Core.LiveGame g, DateTime t) {     // what became of the payments that are on their way
        foreach (var r in done) {
            var d = Set.Open.FirstOrDefault(x => x.No == r[1] && x.Run == g.Run); if (d == null || r[2] == "wait") continue; Set.Open.Remove(d); unsaved = true; note.Remove(d.Steam);
            if (d.Steam == Self) { if (r[2] == "paid") Write(false, "own " + g.Run, OwnGame, "", "", d.Job, d.Much, t); try { Save(); } catch { } continue; }
            if (r[2] == "paid") { Of(d.Steam, true).Earned += d.Much; Write(true, g.Run, "", d.Name, d.Steam, d.Job, d.Much, t); Told(g, d); }
            else if (r[2] == "poor") { note[d.Steam] = "Not enough money"; Crew.Say(Lang.Fill("You do not have enough money to pay {0}", d.Name)); }
            else note[d.Steam] = r[2] == "lost" ? "Not paid, and not given back" : "Last pay did not arrive";
            try { Save(); } catch { }
        }
    }
    public static Action<Core.LiveGame, int, string> Tell = (g, place, text) => Fleet.Tell(g, place, text);
    static void Told(Core.LiveGame g, Due d) {            // a line in the guest's game, but not every minute
        if (Set.Minutes < 5 || Core.Compare(Core.Installed("host_tools"), "1.5") < 0) return; var p = g.Players.FirstOrDefault(x => x.Steam == d.Steam); if (p == null) return; string s = Lang.Fill("You were paid {0} for: {1}", Dollars(d.Much), Lang.Of(d.Job)); try { Tell(g, p.Place, Speech.Clean(s)); } catch { }
    }
    public static string Payer { get { return Set.Name != "" ? Set.Name : SteamName; } }
    public static void Lines(Core.LiveGame g, StringBuilder t) {      // for the mod: what each guest is offered, and what is due
        if (Ready) foreach (var p in g.Players.Where(p => p.Place != 0 && p.Steam.Length == 17)) {
            var l = LineOf(p.Steam); int much = MuchOf(p.Steam); if (l == null || !l.Can || much <= 0) continue; var w = Of(p.Steam); int next = Math.Min(86400, (Next(p.Steam) + 9) / 10 * 10);
            t.Append("terms\t" + p.Steam + "\t" + much + "\t" + Set.Minutes * 60 + "\t" + next + "\t" + (Paused(p.Steam) ? "1" : "0") + "\t" + (w.Job == "" ? Plain : w.Job) + "\t" + Short(Payer) + "\n");
        }
        foreach (var d in Set.Open.Where(d => d.Run == g.Run)) t.Append("pay\t" + d.Steam + "\t" + d.No + "\t" + d.Much + "\t" + d.Job + "\t" + (d.Real ? "1" : "0") + "\n");
    }
    static string Short(string s) { while (Encoding.UTF8.GetByteCount(s) > 60) s = s.Substring(0, s.Length - (s.Length > 1 && char.IsLowSurrogate(s[s.Length - 1]) ? 2 : 1)); return s; }

    // ---- a guest
    public class Offer { public int Much, Minutes, Next; public bool Paused; public string Job = "", Host = ""; }
    public static bool Yes; static string offerWas = ""; static DateTime offerAt; static string visit = "", hostName = "";
    public static bool HostCan { get { return hostPays; } }
    public static Offer Now() {
        var a = offer.Split('\t'); int m, e, n; if (a.Length != 6 || !int.TryParse(a[0], out m) || !int.TryParse(a[1], out e) || !int.TryParse(a[2], out n) || m <= 0 || e < 60) return null; string h = Places.Tidy(a[5]), j = Places.Tidy(a[4]);
        return new Offer { Much = m, Minutes = e / 60, Next = Math.Max(0, n - (int)(DateTime.UtcNow - offerAt).TotalSeconds), Paused = a[3] == "1", Job = Jobs.Contains(j) ? j : Plain, Host = h == "" ? Lang.Of("The host") : h };
    }
    public static void Visit(StringBuilder t, DateTime at) {      // while synced
        if (offer != offerWas) { offerWas = offer; offerAt = DateTime.UtcNow; } if (visit == "") visit = at.Ticks.ToString(CultureInfo.InvariantCulture); if (Yes) t.Append("wage\t1\n"); var o = Now(); if (o != null) hostName = o.Host;
        foreach (var r in got) {
            int much; string key = "in " + r[1]; if (Set.Seen.Contains(key) || !int.TryParse(r[2], out much) || much <= 0) continue; Set.Seen.Add(key); while (Set.Seen.Count > 1000) Set.Seen.RemoveAt(0);
            string j = Jobs.Contains(r[3]) ? r[3] : Plain, h = hostName; Write(false, visit, h == "" ? Lang.Of("The host") : h, "", "", j, much, at); try { Save(); } catch { } Crew.Say(Lang.Fill("You were paid {0} for: {1}", Dollars(much), Lang.Of(j)));
        }
    }
    public static void Leave() { Yes = false; visit = hostName = ""; offerWas = ""; }      // out of that game: the next host is a new question

    // ---- the books
    static void Write(bool outward, string id, string host, string who, string steam, string job, int much, DateTime t) {
        var s = Set.Book.LastOrDefault(x => x.Out == outward && x.Id == id && (outward || x.Host == host)); if (s == null) { s = new Session { Id = id, Out = outward, Host = host, From = t }; Set.Book.Add(s); } s.To = t;
        var p = s.Parts.LastOrDefault(x => x.Steam == steam); if (p == null || p.Job != job || p.To.ToLocalTime().Date != t.ToLocalTime().Date || p.Much > int.MaxValue - much) { p = new Part { Who = who, Steam = steam, Job = job, From = t }; s.Parts.Add(p); } p.Times++; p.Much += much; p.To = t; if (who != "") p.Who = who; unsaved = true;
        while (Set.Book.Count > 1500) { var o = Set.Book[0]; long sum = o.Parts.Sum(x => (long)x.Much); if (o.Out) Set.OldOut += sum; else Set.OldIn += sum; Set.Book.RemoveAt(0); }      // the oldest lines go, their money still counts
    }
    public static long Sum(Session s) { return s.Parts.Sum(p => (long)p.Much); }
    public static long Total(bool outward) { return Set.Book.Where(s => s.Out == outward).Sum(s => Sum(s)) + (outward ? Set.OldOut : Set.OldIn); }
    public static long Since(bool outward, DateTime local) { return Set.Book.Where(s => s.Out == outward).SelectMany(s => s.Parts).Where(p => p.To.ToLocalTime() >= local).Sum(p => (long)p.Much); }
    public static List<KeyValuePair<string, long>> By(bool outward, bool job) {
        return Set.Book.Where(s => s.Out == outward).SelectMany(s => s.Parts.Select(p => new { K = job ? p.Job : outward ? p.Who : s.Host, p.Much })).GroupBy(x => x.K).Select(x => new KeyValuePair<string, long>(x.Key, x.Sum(y => (long)y.Much))).OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
    }
    public static string Dollars(double n) { return (n < 0 ? "-$" : "$") + Math.Floor(Math.Abs(n)).ToString("N0", CultureInfo.InvariantCulture); }
    // "250", "$1,500" or "2500": whole dollars. -1 when it is none
    public static int Read(string s) { s = (s ?? "").Replace("$", "").Replace(",", "").Replace(" ", "").Trim(); int n; return s.Length <= 9 && int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n <= MostMuch ? n : -1; }
}
