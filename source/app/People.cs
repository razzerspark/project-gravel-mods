// Who may do what in the game you host, by Steam account. The list itself stays on this PC (players.json); what the game
// needs of it goes to Host Tools as players.txt, so a ban runs out by itself and holds while this app is closed.
// Made by razzerspark.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ProjectGravel;

static class People {
    public static readonly string[] Groups = { "trusted_operator", "guest", "restricted" }, Titles = { "Trusted", "Everyone else", "Restricted" };
    public static readonly string[][] Rights = { new[] { "spawn", "Spawn vehicles" }, new[] { "use_q", "Use Q" }, new[] { "spawn_modded", "Spawn modded vehicles" }, new[] { "in_lockdown", "Spawn in a lockdown" }, new[] { "no_limits", "Go over the limits" } };
    const long ForGood = 9999999999; const int Most = 1000;
    public static PermissionBook Book = Fresh();          // after the lists above, which it needs
    public static bool Damaged;                           // the list could not be read and was put aside
    static bool unsaved; static DateTime saved;
    static string Store { get { return Path.Combine(Core.Home, "players.json"); } }

    static PermissionBook Fresh() {
        var b = PermissionBook.CreateDefault();
        foreach (var id in Groups) Normal(b, id);
        return b;
    }
    static void Normal(PermissionBook b, string id) {     // what a group may do until the host changes it
        var r = b.Groups.First(g => g.Id == id).Rules; bool trusted = id == Groups[0], few = id == Groups[2];
        foreach (var x in Rights) r.Actions[x[0]] = x[0] == "spawn" ? Effect.Allow : x[0] == "use_q" || x[0] == "spawn_modded" ? few ? Effect.Deny : Effect.Allow : trusted ? Effect.Allow : Effect.Deny;
        r.MaxVehicles = few ? (int?)1 : null; r.QVehicle = ""; r.DenyVehicles.Clear();
    }
    public static void Load() {
        Damaged = false; Book = Fresh(); if (!File.Exists(Store)) return;
        foreach (var f in new[] { Store, Store + ".bak" }) try { var b = PermissionBook.Read(File.ReadAllText(f)); if (b != null) { Book = b; if (f != Store) unsaved = true; return; } } catch { }
        Damaged = true; try { File.Copy(Store, Path.Combine(Core.Home, "players damaged " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".json"), true); } catch { }
    }
    public static void Save() {
        Directory.CreateDirectory(Core.Home); File.WriteAllText(Store + ".new", Book.ToJson(), new UTF8Encoding(false));
        if (File.Exists(Store)) File.Delete(Store);
        File.Move(Store + ".new", Store); File.Copy(Store, Store + ".bak", true);      // the copy comes after, so one of the two is always whole and up to date
        Damaged = false; unsaved = false; saved = DateTime.UtcNow; Push();
    }
    public static void Flush() { if (unsaved) try { Save(); } catch { } }

    // ---- groups
    public static PermissionGroup Group(string id) { return Book.Groups.First(g => g.Id == id); }
    public static bool May(string group, string right) { Effect e; return Group(group).Rules.Actions.TryGetValue(right, out e) && e == Effect.Allow; }
    public static void Set(string group, string right, bool on) { Group(group).Rules.Actions[right] = on ? Effect.Allow : Effect.Deny; Save(); Journal.Add("permission_change", "", "", "", "ok", Title(group) + ": " + Rights.First(r => r[0] == right)[1].ToLowerInvariant() + (on ? " on" : " off"), "Host"); }
    public static void SetMost(string group, int n) { Group(group).Rules.MaxVehicles = n < 1 ? (int?)null : n; Save(); }
    public static void Reset() { foreach (var id in Groups) Normal(Book, id); Save(); }
    public static string Title(string id) { int i = Array.IndexOf(Groups, id); return i < 0 ? Group(id).Name : Titles[i]; }
    public static string Says(string id) {                // a group in a few words
        if (!May(id, "spawn")) return "Cannot spawn anything.";
        var l = new List<string>(); if (!May(id, "use_q")) l.Add("No Q."); if (!May(id, "spawn_modded")) l.Add("No modded vehicles.");
        if (May(id, "in_lockdown")) l.Add("Can spawn in a lockdown."); int? n = Group(id).Rules.MaxVehicles; if (May(id, "no_limits")) l.Add("Limits do not count."); else if (n != null) l.Add(n == 1 ? "1 vehicle at a time." : n + " vehicles at a time."); int no = Group(id).Rules.DenyVehicles.Count; if (no > 0) l.Add(no == 1 ? "1 vehicle blocked." : no + " vehicles blocked.");
        return l.Count == 0 ? "Your normal rules and limits." : string.Join(" ", l.ToArray());
    }

    // ---- a Q vehicle and a list of their own, for a group ("guest") or a player (their Steam account)
    static RuleSet Rules(string who) { var p = Find(who); return p != null ? p.Rules : Group(who).Rules; }
    public static string Name(string who) { var p = Find(who); return p != null ? p.Name : Title(who); }
    public static string OwnQ(string who) { return Rules(who).QVehicle ?? ""; }                       // "" = as the group, or the usual one
    public static string Q(string who) { var p = Find(who); string q = OwnQ(who); return q != "" || p == null ? q : OwnQ(p.GroupId); }
    public static void SetQ(string who, string id) { Rules(who).QVehicle = id; Save(); Journal.Add("permission_change", Find(who) == null ? "" : Name(who), id, "", "ok", (Find(who) == null ? Title(who) + ": " : "") + (id == "" ? "Q as usual" : "Q vehicle"), "Host"); }
    public static bool OwnList(string who) { var p = Find(who); return p == null ? Rules(who).DenyVehicles.Count > 0 : p.OwnList; }
    public static HashSet<string> Blocked(string who) { var p = Find(who); return new HashSet<string>(p != null && !p.OwnList ? Group(p.GroupId).Rules.DenyVehicles : Rules(who).DenyVehicles, StringComparer.OrdinalIgnoreCase); }
    public static void SetBlocked(string who, IEnumerable<string> ids) { var p = Find(who); if (p != null) p.OwnList = true; var r = Rules(who); r.DenyVehicles = ids.Distinct(StringComparer.OrdinalIgnoreCase).ToList(); Save(); }
    public static void DropList(string who) { var p = Find(who); if (p != null) p.OwnList = false; Rules(who).DenyVehicles.Clear(); Save(); }

    // ---- players
    public static PlayerRecord Find(string key) { return Book.Players.FirstOrDefault(p => p.Key == key); }
    public static void Put(string key, string group) { var p = Find(key); if (p == null) return; p.GroupId = group; Save(); Journal.Add("permission_change", p.Name, "", "", "ok", "group: " + Title(group), "Host"); }
    public static void Forget(string key) { Book.Players.RemoveAll(p => p.Key == key); Book.Restrictions.RemoveAll(r => r.PlayerKey == key); Save(); }
    public static Restriction Ban(string key) { return Book.Restrictions.FirstOrDefault(r => r.PlayerKey == key && r.Action == "" && (r.UntilUtc == null || r.UntilUtc > DateTime.UtcNow)); }
    public static void Stop(string key, TimeSpan? how, string run) {      // no time and no run: for good
        Book.Restrictions.RemoveAll(r => r.PlayerKey == key); Book.Restrict(key, "", "", DateTime.UtcNow, how, false, run != "").Run = run; Save(); var p = Find(key); Journal.Add("restriction", p == null ? key : p.Name, "", "", "ok", "stopped " + Left(Ban(key)), "Host");
    }
    public static void Lift(string key) { Book.Restrictions.RemoveAll(r => r.PlayerKey == key); Save(); var p = Find(key); Journal.Add("restriction", p == null ? key : p.Name, "", "", "ok", "may spawn again", "Host"); }
    public static string Left(Restriction r) {
        if (r.UntilSessionEnds) return "until the game is closed"; if (r.UntilUtc == null) return "until you let them";
        double m = Math.Ceiling((r.UntilUtc.Value - DateTime.UtcNow).TotalMinutes); return m <= 1 ? "for 1 more minute" : m <= 120 ? "for " + m + " more minutes" : m <= 2880 ? "for " + Math.Ceiling(m / 60) + " more hours" : "for " + Math.Ceiling(m / 1440) + " more days";
    }
    // every second: who is here, and what has run out
    public static void Look(Core.LiveGame g, bool running) {
        bool now = Book.RemoveExpired(DateTime.UtcNow) > 0; if (Book.Restrictions.RemoveAll(r => r.UntilSessionEnds && (!running || g != null && g.State != "guest" && r.Run != g.Run)) > 0) now = true;
        if (g != null && g.State == "hosting") foreach (var x in g.Players.Where(q => q.Steam != "")) {
            var p = Find(x.Steam); if (p == null || p.Name != x.Name) { p = Book.GetOrAddPlayer(x.Steam, x.Name); now = true; } p.Seen = DateTime.UtcNow; unsaved = true;
        }
        if (Book.Players.Count > Most) {                  // only those without rules are forgotten, the longest away first
            var gone = Book.Players.Where(p => p.GroupId == Book.DefaultGroupId && Ban(p.Key) == null && !p.OwnList && OwnQ(p.Key) == "").OrderBy(p => p.Seen ?? DateTime.MinValue).Take(Book.Players.Count - Most).ToList(); foreach (var p in gone) Book.Players.Remove(p); if (gone.Count > 0) now = true;
        }
        if (now || unsaved && DateTime.UtcNow - saved > TimeSpan.FromMinutes(5)) Save();
    }

    // ---- for the game
    static int Bits(string group) { int b = 0; for (int i = 0; i < Rights.Length; i++) if (May(group, Rights[i][0])) b |= 1 << i; return b; }
    public static string Text() {
        var t = new StringBuilder("# What each player may do in a game you host. The mod manager writes this.\r\n"); int n = 0; var lists = new Dictionary<string, int>(); var not = new StringBuilder(); int lines = 0;
        Func<string, int> list = who => {                 // players with the same list share it
            var l = Blocked(who).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(); if (l.Count == 0) return 0; string k = string.Join("|", l.ToArray()).ToLowerInvariant(); int no; if (lists.TryGetValue(k, out no)) return no; if (lines + l.Count > 8000) return 0;
            lists[k] = no = lists.Count + 1; lines += l.Count; foreach (var id in l) not.Append("not\t" + no + "\t" + id + "\r\n"); return no; };
        t.Append("guest\t" + Bits("guest") + "\t" + (Group("guest").Rules.MaxVehicles ?? 0) + "\t0\t0\t" + Q("guest") + "\t" + list("guest") + "\r\n");
        foreach (var p in Book.Players.OrderByDescending(q => Ban(q.Key) != null)) {      // Host Tools reads 1024 of them: the stopped ones first
            var r = Ban(p.Key); if (r == null && p.GroupId == "guest" && OwnQ(p.Key) == "" && !p.OwnList || p.Key.Length != 17 || ++n > 1024) continue;
            long until = r == null ? 0 : r.UntilUtc == null ? ForGood : (long)Math.Ceiling((r.UntilUtc.Value.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds);
            t.Append(p.Key + "\t" + Bits(p.GroupId) + "\t" + (Group(p.GroupId).Rules.MaxVehicles ?? 0) + "\t" + until + "\t" + (r != null && r.UntilSessionEnds ? r.Run : "0") + "\t" + Q(p.Key) + "\t" + list(p.Key) + "\r\n");
        }
        t.Append(not);
        return t.Append("end\r\n").ToString();
    }
    public static void Push() { if (!Damaged && Core.Installed("host_tools") != "") Core.PutPlayers(Text()); }
}
