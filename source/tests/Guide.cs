using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
static class GuideTests {
    static string[] Lines(string l) { return Encoding.UTF8.GetString(Core.Resource("guide-"+l+".txt")).TrimStart('\uFEFF').Split('\n').Select(s => s.TrimEnd('\r')).Where(s => s!="").ToArray(); }
    static string Kind(string s) { return "@#".IndexOf(s[0])>=0 ? s : "=>~-!".IndexOf(s[0])>=0 ? s.Substring(0,1) : s.Substring(0,s.LastIndexOf('|')); }
    static string Buttons(string s) { return string.Join(",",Regex.Matches(s,@"\{[^}]*\}").Cast<Match>().Select(m => m.Value).OrderBy(v => v,StringComparer.Ordinal).ToArray()); }
    public static void Run(string repo) {
        var en=Lines("en");
        foreach (string l in new[]{"de","fr"}) {
            var other=Lines(l); RunTests.Ok("Guide "+l+": as many lines",other.Length==en.Length);
            for (int i=0;i<Math.Min(en.Length,other.Length);i++) if (Kind(en[i])!=Kind(other[i]) || Buttons(en[i])!=Buttons(other[i])) { RunTests.Ok("Guide "+l+" line "+(i+1),false); break; }
        }
        var book=GuideBook.Read("en"); var pages=Window.SearchPages().Select(h => h.Target).ToList();
        RunTests.Ok("Guide topics",book.Topics.Count>=30 && book.Topics.Select(t => t.Id).Distinct().Count()==book.Topics.Count);
        foreach (var t in book.Topics) {
            RunTests.Ok("Guide "+t.Id+": complete",t.Title!="" && t.Purpose!="" && t.Words!="" && t.Steps.Count>1 && t.Notes.Count>0);
            RunTests.Ok("Guide "+t.Id+": its page",t.Page=="" || t.Page=="health" || pages.Contains(t.Page));
            RunTests.Ok("Guide "+t.Id+": its mod",t.Mod=="" || File.Exists(Path.Combine(repo,"source","mods",t.Mod+".mod.toml")));      // a new mod is in the lists only from its release on
        }
        // a mod cannot be released without saying what changed in it
        // the newest entry is the mod as it is in source/mods (a beta can be ahead of the public list), and the released one is still told
        foreach (var m in Core.Book.Mods) {
            string made=System.IO.Path.Combine(repo,"source","mods",m.Id+".mod.toml");
            string newest=System.Text.RegularExpressions.Regex.Match(System.IO.File.ReadAllText(made),"(?m)^version = \"([^\"]+)\"").Groups[1].Value;
            var told=book.Changes.Where(c => c.Mod==m.Id).Select(c => c.Version).ToList();
            RunTests.Ok("What changed in "+m.Name+" "+newest,told.Count>0 && told[0]==newest && told.Contains(m.Version));
        }
        foreach (var pair in new[]{"ban|players","zone|zones","picture|picture","rolled|fleet","F11|lockdown","second screen|livedash","lost save|backups","webhook|discord","antivirus|mods","griefer|players","salary|jobs","lunch|jobs","earn|getpaid","ipad|mydash","bigger|sizes","minimap|gamemap","haul road|draw","calibrate|picture"}) {
            var p=pair.Split('|'); RunTests.Ok("Guide finds "+p[0],book.Find(p[0]).Take(4).Any(t => t.Id==p[1]));
        }
        RunTests.Ok("Every topic is in one part of the menu, and every part has some",Window.GuideGrouped());
        RunTests.Ok("Guide: nonsense finds nothing",book.Find("zzqqxx").Count==0);
        RunTests.Ok("Bug form",Core.Feedback("bug").Contains("template=bug.yml&build=App%20"+Core.Version) && Core.Feedback("idea").EndsWith("template=idea.yml"));
        foreach (string k in Core.Kinds) RunTests.Ok("Form "+k,Core.Kinds.Contains(k));
    }
}
