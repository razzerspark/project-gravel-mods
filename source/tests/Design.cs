// MY DASHBOARD: designs for Live Dash. What is kept, taken back and handed on, what a vehicle's payload really is, and that nothing from outside gets through that is not known.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

static class DesignTests {
    static string Text(DashDesign d) { return Files.Json().Serialize(Sorted(Files.Json().DeserializeObject(Files.Json().Serialize(DashDesigns.Clean(d))))); }
    // .NET does not always give the fields in the same order
    static object Sorted(object o) { var d = o as Dictionary<string, object>; if (d != null) { var s = new Dictionary<string, object>(); foreach (var k in d.Keys.OrderBy(k => k, StringComparer.Ordinal)) s[k] = Sorted(d[k]); return s; } var l = o as object[]; return l == null ? o : l.Select(Sorted).ToArray(); }
    public static void Run() {
        Action<string, bool> ok = (n, v) => RunTests.Ok("Design: " + n, v); string home = Core.Home; Core.Home = Path.Combine(Path.GetTempPath(), "gravel design " + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(Core.Home); string file = Path.Combine(Core.Home, "design.json"); try {
            // before anything is changed the phone keeps what it had
            DashLook.Forget(); DashDesigns.Forget(); ok("nothing changed: off and no number", !DashDesigns.On && DashDesigns.No == 0 && !File.Exists(file)); ok("starts with the all-round one", Text(DashDesigns.Of("")) == Text(DashDesigns.Starters[0].Value())); ok("nothing to undo", !DashDesigns.CanUndo && !DashDesigns.CanRedo);
            string first = Text(DashDesigns.Of("")); DashDesigns.Change("", s => s.main.look = "black"); long no = DashDesigns.No; ok("a change switches it on and is kept", DashDesigns.On && no > 0 && File.Exists(file)); DashDesigns.Forget(); ok("still there after a restart", DashDesigns.On && DashDesigns.No == no && DashDesigns.Of("").look == "black");

            // back and forth
            DashDesigns.Change("", s => s.main.look = "red"); DashDesigns.Change("", s => s.main.pages.RemoveAt(0)); int pages = DashDesigns.Of("").pages.Count; no = DashDesigns.No; DashDesigns.Undo(); ok("undo", DashDesigns.Of("").pages.Count == pages + 1 && DashDesigns.Of("").look == "red" && DashDesigns.No > no); DashDesigns.Undo(); ok("undo twice", DashDesigns.Of("").look == "black"); DashDesigns.Redo(); DashDesigns.Redo(); ok("redo twice", DashDesigns.Of("").pages.Count == pages && !DashDesigns.CanRedo);
            DashDesigns.Undo(); DashDesigns.Change("", s => s.main.look = "day"); ok("a new change ends redo", !DashDesigns.CanRedo); for (int i = 0; i < 5; i++) DashDesigns.Change("drag", s => s.main.from = i); DashDesigns.Undo(); ok("one drag is one step", DashDesigns.Of("").from == 21 && DashDesigns.Of("").look == "day");
            string was = Text(DashDesigns.Of("")); bool threw = false; try { DashDesigns.Change("", s => { s.main.look = "amber"; throw new Oops("no"); }); } catch (Oops) { threw = true; } ok("a change that fails changes nothing", threw && Text(DashDesigns.Of("")) == was);

            // one for all, and one for a vehicle only for whoever wants it
            ok("every vehicle has the same one", ReferenceEquals(DashDesigns.Of("hauler"), DashDesigns.Of("dozer"))); DashDesigns.Change("", s => s.own["hauler"] = new DashOwn { name = "Hauler", says = 20, really = 28, full = 28 }); ok("a payload alone gives no own design", ReferenceEquals(DashDesigns.Of("hauler"), DashDesigns.Of("")) && !DashDesigns.Json().Contains("hauler"));
            ok("20 is 28", DashDesigns.Fix("hauler") == ",\"fix\":{\"k\":1.4,\"full\":28}"); ok("not for others", DashDesigns.Fix("dozer") == ""); DashDesigns.Change("", s => { s.own["hauler"].really = null; }); ok("half a correction is none", DashDesigns.Fix("hauler") == ",\"fix\":{\"k\":1,\"full\":28}"); DashDesigns.Change("", s => s.own["x"] = new DashOwn { says = 0, really = -5, full = double.NaN }); ok("numbers that cannot be", DashDesigns.Fix("x") == "");
            DashDesigns.Change("", s => s.own["hauler"].design = DashDesigns.Starters[4].Value()); ok("its own design", DashDesigns.Of("hauler").pages.Count == 1 && DashDesigns.Of("dozer").pages.Count > 1 && DashDesigns.Json().Contains("\"hauler\"")); ok("the phone hears no names or loads", !DashDesigns.Json().Contains("Hauler") && !DashDesigns.Json().Contains("says"));

            // broken files, and a file with things in it that nobody knows
            foreach (var bad in new[] { "", "rubbish", "{}", "[]", "{\"main\":null}", "{\"main\":{\"pages\":null}}", "{\"no\":\"x\",\"main\":7}" }) { foreach (var f in Directory.GetFiles(Core.Home)) File.Delete(f); File.WriteAllText(file, bad); DashDesigns.Forget(); ok("broken file: " + (bad.Length > 20 ? bad.Substring(0, 20) : bad), DashDesigns.Of("").pages.Count > 0); }
            var wild = new DashDesign { look = "<b>", night = "x", auto = null, size = "Huge", grade = "../", from = 99, to = -1, pages = Enumerable.Range(0, 40).Select(i => new DashPage { name = "Name\n\u202Emuch too long for this", when = "never", p = new[] { "speed", "speed", "evil", null, "gear" }.Select(k => new DashTile { k = k, w = 77, z = -3, s = k == "gear" ? "bar" : "dial", c = "red;x", lo = -1, hi = double.PositiveInfinity }).ToList() }).ToList() }; wild.pages.Insert(0, null); var tame = DashDesigns.Clean(wild);
            ok("only what is known", tame.look == "normal" && tame.night == "red" && tame.auto == "off" && tame.size == "Normal" && tame.grade == "edge" && tame.from == 23 && tame.to == 0 && tame.pages.Count == DashDesigns.MostPages); ok("each reading once, in its limits", tame.pages[0].p.Count == 2 && tame.pages[0].p[0].w == 4 && tame.pages[0].p[0].z == 1 && tame.pages[0].p[0].c == "" && tame.pages[0].p[0].lo == null && tame.pages[0].p[0].hi == null && tame.pages[0].p[1].s == "num"); ok("a name stays short and clean", tame.pages[0].name.Length <= 12 && !Regex.IsMatch(tame.pages[0].name, @"\p{C}"));
            var turned = DashDesigns.Clean(new DashDesign { pages = { new DashPage { p = { new DashTile { k = "speed", lo = 50, hi = 30 } } } } }); ok("amber comes before red", turned.pages[0].p[0].lo == 30 && turned.pages[0].p[0].hi == 50);

            // the code for a friend
            foreach (var s in DashDesigns.Starters) { var d = s.Value(); string code = DashDesigns.ToCode(d); ok("code of " + s.Key, Text(DashDesigns.FromCode(code)) == Text(d) && Regex.IsMatch(code, @"\APG1-[A-Za-z0-9_\-]+\z") && Qr.Long(code) != null && s.Value().pages.All(p => p.p.All(t => DashDesigns.Keys.Contains(t.k)))); }
            var full = new DashDesign { look = "amber", night = "black", auto = "times", size = "Big", grade = "words", from = 20, to = 6, peaks = true, smart = true, messages = false, pages = Enumerable.Range(0, 6).Select(i => new DashPage { name = "Übersicht" + i, when = i == 1 ? "grade" : i == 2 ? "tip" : "", p = DashDesigns.Keys.Skip(i * 4).Take(24).Select(k => new DashTile { k = k, w = 2, z = 3, c = "#12ab9f", lo = 12.5, hi = 1000 }).ToList(), l = i % 2 == 0 ? new List<DashTile> { new DashTile { k = "payloadTonnes", s = "beer", w = 4 } } : null }).ToList() }; string big = DashDesigns.ToCode(full); ok("the fullest one there can be", Text(DashDesigns.FromCode(big)) == Text(full) && big.Length < 6100);
            string mine = DashDesigns.ToCode(DashDesigns.Starters[0].Value()); ok("words around it do not matter", DashDesigns.FromCode("here:\r\n " + mine + "\r\n") != null && DashDesigns.FromCode(mine.Insert(30, "\r\n")) != null); ok("half a code is none", DashDesigns.FromCode(mine.Substring(0, mine.Length - 6)) == null); var r = new Random(7); int through = 0; for (int i = 0; i < 400; i++) { var c = mine.ToCharArray(); int at = r.Next(4, c.Length); char to = "ABCDEFGHijklmnop0123"[r.Next(20)]; if (c[at] == to) continue; c[at] = to; var got = DashDesigns.FromCode(new string(c)); if (got != null && Text(got) != Text(DashDesigns.Starters[0].Value())) through++; } ok("a typing error is noticed", through == 0);
            foreach (var t in new[] { null, "", "PG1-", "PG2-" + mine.Substring(4), "PG1-!!!!!!!!!!!!!!", "PG1-AAAAAAAAAAAAAAAAAAAAAAAAAAAA", new string('A', 100000) }) ok("no code: " + (t ?? "null").Substring(0, Math.Min(12, (t ?? "null").Length)), DashDesigns.FromCode(t) == null);
            ok("nothing about anybody in a code", !Encoding.UTF8.GetString(Convert.FromBase64String(Pad(mine))).Contains(Environment.UserName + "\\"));

            // the grid of an iPad: in the file, in the code, and for whoever has an older app
            foreach (int n in new[] { 4, 5 }) {
                var d = DashDesigns.Starters[0].Value(); string plain = DashDesigns.ToCode(d); d.pad = n; string code = DashDesigns.ToCode(d); ok("grid in the code " + n, DashDesigns.FromCode(code).pad == n && DashDesigns.FromCode(plain).pad == 0 && Text(DashDesigns.FromCode(plain)) == Text(DashDesigns.Starters[0].Value()));
                var pc = Convert.FromBase64String(Pad(plain)); var gc = Convert.FromBase64String(Pad(code)); ok("the grid stands behind all that an older app reads " + n, pc.Take(pc.Length - 2).SequenceEqual(gc.Take(pc.Length - 2)));
                var l = DashDesigns.ForGrid(d.pages[0]); ok("the page on the phone is left alone " + n, d.pages[0].t == null && l.All(t => t.z > 1) && l.Select(t => t.k).SequenceEqual(d.pages[0].p.Select(t => t.k))); Window.DFill(l, n); d.pages[0].t = l; ok("filled up " + n, DashDesigns.Room(l, n) == 0 && l.Select(t => t.k).Distinct().Count() == l.Count && DashDesigns.Pack(l, n, true).Max(c => c.Y + c.H) == n);
                ok("a full grid comes through " + n, Text(DashDesigns.FromCode(DashDesigns.ToCode(d))) == Text(d) && DashDesigns.Clean(d).pages[0].t.Count == l.Count && Qr.Long(DashDesigns.ToCode(d)) != null); var many = new List<DashTile>(); Window.DFill(many, n); ok("only small ones " + n, many.Count == n * n);
            }
            { var d = DashDesigns.Starters[0].Value(); d.pad = 4; d.pc = 5; d.pages[0].m = DashDesigns.ForGrid(d.pages[0], true); Window.DFill(d.pages[0].m, 5); var q = DashDesigns.FromCode(DashDesigns.ToCode(d)); ok("the PC has its own grid", q.pad == 4 && q.pc == 5 && q.pages[0].t == null && q.pages[0].m.Count == d.pages[0].m.Count && Text(q) == Text(d) && DashDesigns.Clean(new DashDesign { pc = 7 }).pc == 0); }
            foreach (int n in new[] { -1, 1, 3, 6, 99 }) ok("no such grid: " + n, DashDesigns.Clean(new DashDesign { pad = n }).pad == 0);

            // tiles find their place, none on another and none outside
            for (int i = 0; i < 300; i++) { int cols = i % 2 == 0 ? 2 : 4; var l = Enumerable.Range(0, r.Next(1, 24)).Select(k => new DashTile { k = DashDesigns.Keys[k], w = new[] { 1, 2, 4 }[r.Next(3)], z = r.Next(1, 4) }).ToList(); var p = DashDesigns.Pack(l, cols); int rows = p.Max(c => c.Y + c.H); var seen = new int[cols, rows]; bool fine = p.Count == l.Count; for (int k = 0; k < p.Count; k++) { var c = p[k]; fine &= c.X >= 0 && c.X + c.W <= cols && c.H >= DashDesigns.Rows[l[k].z]; for (int a = 0; a < c.W && c.X + a < cols; a++) for (int b = 0; b < c.H; b++) seen[c.X + a, c.Y + b]++; } fine &= seen.Cast<int>().All(n => n <= 1); if (!fine || i == 299) { ok("tiles beside each other", fine); break; } }

            // every colour can be read in every look
            foreach (var look in DashDesigns.Looks) { var th = DashDesigns.Theme(look); Color back = ColorTranslator.FromHtml(th[1]); ok("words can be read: " + look, DashDesigns.Contrast(ColorTranslator.FromHtml(th[3]), back) >= 4.5 && DashDesigns.Contrast(ColorTranslator.FromHtml(th[4]), back) >= 4.5); ok("colours can be read: " + look, DashDesigns.Colours.Concat(DashDesigns.Palettes.SelectMany(p => p.Value)).Concat(new[] { "#000000", "#ffffff", "#808080", "#0000ff" }).All(c => DashDesigns.Contrast(DashDesigns.Readable(c, th[1]), back) >= 4.45)); }

            // the page knows the same readings, looks and ways as the app
            string page = Encoding.UTF8.GetString(Core.Resource("dash/js/vehicles.js")), js = Encoding.UTF8.GetString(Core.Resource("dash/js/design.js")); var there = Regex.Matches(page.Substring(0, page.IndexOf("const priority", StringComparison.Ordinal)), @"(\w+):\['").Cast<Match>().Select(m => m.Groups[1].Value).Where(k => k != "zoneColour").ToList(); ok("the same readings", there.All(DashDesigns.Keys.Contains) && DashDesigns.Keys.Where(k => !DashDesigns.IsPart(k)).All(there.Contains));
            foreach (var l in new[] { DashDesigns.Looks, DashDesigns.Styles, DashDesigns.Grades }) ok("the page knows " + l[0], js.Contains("[" + string.Join(",", l.Select(x => "'" + x + "'").ToArray()) + "]")); foreach (var k in DashDesigns.Keys) ok("sample and name for " + k, DashDesigns.Name(k) != "" && DashDesigns.Sample(k) != null && DashDesigns.Means(k).Length > 10); ok("every reading can be picked once", DashDesigns.Groups.SelectMany(g => g.Skip(1)).OrderBy(k => k).SequenceEqual(DashDesigns.Keys.OrderBy(k => k)));

            ok("every reading is in the list once", Window.DList.OrderBy(k => k).SequenceEqual(DashDesigns.Keys.OrderBy(k => k)));
            // the hand lands on the tile that is seen there, whatever the size of the window
            foreach (var f in Directory.GetFiles(Core.Home)) File.Delete(f); DashLook.Forget(); DashDesigns.Forget(); var set = new Dictionary<string, string>(Core.Set); foreach (var p in Core.Defaults) if (!Core.Set.ContainsKey(p[0])) Core.Set[p[0]] = p[1]; try { Window.ClickTiles(ok); Window.PressAll(ok); } finally { Core.Set.Clear(); foreach (var p in set) Core.Set[p.Key] = p.Value; }

            // a big window shows more, it does not only show it bigger
            foreach (var z in new[] { new Size(1920, 1032), new Size(2560, 1392), new Size(3440, 1392) }) { var p = Spread.Of(z, 1, 1); ok("normal letters on " + z.Width, p.Scale == 1 && p.KX > 1.2f && p.KY > 1.1f); ok("fill on " + z.Width, Spread.Of(z, Spread.Fill, 1).Scale > 1.1f); } ok("a small window still fits", Spread.Of(new Size(900, 517), 1, 1).Scale < .57f && Spread.Of(new Size(3840, 2100), 1, 1).Scale > 1.3f && Spread.Of(new Size(3840, 2100), 1, 1.5f).Scale == 1.5f);

            // somebody who had picked readings before
            foreach (var f in Directory.GetFiles(Core.Home)) File.Delete(f); DashLook.Forget(); DashLook.Pick(new[] { "speed", "map", "bar" }); DashDesigns.Forget(); var old = DashDesigns.Of(""); ok("what was picked before comes along", old.pages.Count == 1 && old.pages[0].p.Select(t => t.k).OrderBy(k => k).SequenceEqual(new[] { "map", "place", "speed" }) && !DashDesigns.On);
        } finally { try { Directory.Delete(Core.Home, true); } catch (IOException) { } Core.Home = home; DashLook.Forget(); DashDesigns.Forget(); }
    }
    static string Pad(string code) { string s = code.Substring(4).Replace('-', '+').Replace('_', '/'); while (s.Length % 4 != 0) s += "="; return s; }
}
