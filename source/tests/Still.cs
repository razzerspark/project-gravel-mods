// A vehicle without a moving drawing on Live Dash: its photo, its outline or its name, and never another file.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;

static class StillTests {
    static object Call(string name, params object[] a) { return typeof(Dash).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static).Invoke(null, a); }
    static void Picture(string file, int w, int h) { using (var b = new Bitmap(w, h)) b.Save(file, System.Drawing.Imaging.ImageFormat.Jpeg); }
    public static void Run() {
        Action<string, bool> ok = (n, v) => RunTests.Ok("Still picture: " + n, v); string had = Core.SavesRoot, at = Path.Combine(Path.GetTempPath(), "gravel still " + Guid.NewGuid().ToString("N")), pics = Path.Combine(at, "123", "mod-pictures"); Directory.CreateDirectory(pics);
        try {
            Core.SavesRoot = at; string known = Path.Combine(pics, "cat_d6-0123456789abcdef-p1.jpg"); Picture(known, 1600, 900);
            Dash.Know(new[] { new Core.Vehicle { Id = "cat_d6", Name = "D6 XE", Picture = known, Modded = true }, new Core.Vehicle { Id = "my_dozer", Name = "My Dozer", Modded = true } });
            ok("the photo of the mod", Dash.PhotoOf("cat_d6") == known && Dash.PhotoOf("CAT_D6") == known); ok("the game's own have none", Dash.PhotoOf("dirtbike") == "" && Dash.PhotoOf("trailer") == "");
            string late = Path.Combine(pics, "new_one-0123456789abcdee-p1.jpg"), later = Path.Combine(pics, "new_one-0123456789abcdef-p1.jpg"); Picture(late, 20, 10); Picture(later, 20, 10); File.SetLastWriteTimeUtc(late, DateTime.UtcNow.AddHours(-1)); Picture(Path.Combine(pics, "new_one-more-0123456789abcdef-p1.jpg"), 20, 10);
            ok("one that came later, the newest", Dash.PhotoOf("new_one") == later); foreach (var bad in new[] { "..", "../123", "a/b", "*", "", "a\\b", "new_one*" }) ok("no way to another file: " + bad, Dash.PhotoOf(bad) == "");
            foreach (var s in Core.Stock) { string id = s.Split('|')[0]; ok("outline of " + id, Dash.OutlineOf(id) == id); }
            Dash.Know(new[] { new Core.Vehicle { Id = "x_low", Name = "DRM - Lowboy Trailer", Modded = true }, new Core.Vehicle { Id = "x_thing", Name = "Big Ugly", Modded = true } }); ok("by its name", Dash.OutlineOf("x_low") == "trailer"); ok("nothing is made up", Dash.OutlineOf("x_thing") == "");
            var b = Dash.Photo(known); using (var i = Image.FromStream(new MemoryStream(b))) ok("made smaller", i.Width == 960 && i.Height == 540); ok("kept", ReferenceEquals(b, Dash.Photo(known)));
            // the whole way: what the page is told
            Dash.Know(new[] { new Core.Vehicle { Id = "cat_d6", Name = "D6 XE", Picture = known, Modded = true }, new Core.Vehicle { Id = "my_dozer", Name = "My Dozer", Picture = later, Modded = true } });
            Func<string, bool, string> say = (id, still) => { var s = new Dash.Shot { State = "active", Id = id, Name = id, Type = id, Still = still }; return (string)Call("Write", s); };
            ok("said: photo", say("cat_d6", true).Contains("\"picture\":{\"kind\":\"photo\",\"no\":\"")); ok("said: outline", say("dirtbike", true).Contains("\"kind\":\"outline\"")); ok("said: only a name", !say("zzz", true).Contains("picture")); ok("a moving one needs none", !say("cat_d6", false).Contains("picture")); ok("no path is told", !say("cat_d6", true).Contains("mod-pictures"));
        } finally { Core.SavesRoot = had; Dash.Know(new Core.Vehicle[0]); try { Directory.Delete(at, true); } catch { } }
    }
}
