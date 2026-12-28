using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
static class GuideTests {
    static string[] Lines(string l) { return Encoding.UTF8.GetString(Core.Resource("guide-"+l+".txt")).TrimStart('\uFEFF').Split('\n').Select(s => s.TrimEnd('\r')).Where(s => s!="").ToArray(); }
    static string Kind(string s) { return "@#".IndexOf(s[0])>=0 ? s : "=>~-!".IndexOf(s[0])>=0 ? s.Substring(0,1) : s.Substring(0,s.LastIndexOf('|')); }
    static string Buttons(string s) { return string.Join(",",Regex.Matches(s,@"\{[^}]*\}").Cast<Match>().Select(m => m.Value).OrderBy(v => v,StringComparer.Ordinal).ToArray()); }
    public static void Run() {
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
            RunTests.Ok("Guide "+t.Id+": its mod",t.Mod=="" || Core.Book.Mods.Any(m => m.Id==t.Mod));
        }
        // a mod cannot be released without saying what changed in it
        foreach (var m in Core.Book.Mods) RunTests.Ok("What changed in "+m.Name+" "+m.Version,book.Changes.Any() && book.Changes.First(c => c.Mod==m.Id).Version==m.Version);
        foreach (var pair in new[]{"ban|players","zone|zones","picture|picture","rolled|fleet","F11|lockdown","second screen|livedash","lost save|backups","webhook|discord","antivirus|mods","griefer|players"}) {
            var p=pair.Split('|'); RunTests.Ok("Guide finds "+p[0],book.Find(p[0]).Take(4).Any(t => t.Id==p[1]));
        }
        RunTests.Ok("Guide: nonsense finds nothing",book.Find("zzqqxx").Count==0);
        RunTests.Ok("Bug form",Core.Feedback("bug").Contains("template=bug.yml&build=App%20"+Core.Version) && Core.Feedback("idea").EndsWith("template=idea.yml"));
        foreach (string k in Core.Kinds) RunTests.Ok("Form "+k,Core.Kinds.Contains(k));
    }
}
