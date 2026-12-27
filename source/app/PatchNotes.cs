using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

class ChangeLine { public string Label,Body; }
class ReleaseNote {
    public ChangeLine[] Details;
    public string DateLabel() {
        var culture=System.Globalization.CultureInfo.GetCultureInfo(Lang.Now=="de"?"de-DE":Lang.Now=="fr"?"fr-FR":"en-GB");
        return DateTime.ParseExact(Day,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture).ToString(Lang.Now=="de"?"d. MMMM yyyy":"d MMMM yyyy",culture);
    }
    public string Id,Day,New,Better,Fixed;
    public bool Beta,Withdrawn,Gap;
    public IEnumerable<string> Lines() {
        if (Gap) yield return Lang.Of("No notes were kept for this version.");
        if (!string.IsNullOrEmpty(New)) yield return Lang.Of("New")+" — "+Lang.Of(New);
        if (!string.IsNullOrEmpty(Better)) yield return Lang.Of("Better")+" — "+Lang.Of(Better);
        if (!string.IsNullOrEmpty(Fixed)) yield return (Withdrawn ? "" : Lang.Of("Fixed")+" — ")+Lang.Of(Fixed);
        if (Details!=null) foreach (var entry in Details)
            yield return Lang.Of(entry.Label)+" — "+Lang.Of(entry.Body);
    }
    public static List<ReleaseNote> Parse(byte[] data) {
        try {
            var list=Files.Json().Deserialize<List<ReleaseNote>>(Encoding.UTF8.GetString(data));
            string last=null;
            foreach (var item in list) {
                if (!Regex.IsMatch(item.Id,@"^\d+(\.\d+){1,3}$") || !Regex.IsMatch(item.Day,@"^\d{4}-\d\d-\d\d$")
                    || (last!=null && Core.Compare(last,item.Id)<=0) || !item.Lines().Any()) return new List<ReleaseNote>();
                item.DateLabel(); last=item.Id;
            }
            return list;
        } catch { return new List<ReleaseNote>(); }
    }
}
class ReleaseVisit {
    public string Last="",Before="";
    public bool Advance(string version) {
        if (Last==version) return false;
        bool up=!string.IsNullOrEmpty(Last) && Core.Compare(version,Last)>0;
        Before=up?Last:""; Last=version; return up;
    }
}
partial class Window {
    List<ReleaseNote> patchBook=new List<ReleaseNote>();
    ReleaseVisit visit=new ReleaseVisit();
    bool patchOpen,patchMissed,patchPending;
    void PatchStart() {
        try {
            patchBook=ReleaseNote.Parse(Core.Resource("history.json"));
            if (patchBook.Count==0 || Environment.GetEnvironmentVariable("PG_TOUR")!=null) return;
            string path=Files.In("patch-visit.json");
            visit=Files.Get<ReleaseVisit>(path) ?? new ReleaseVisit();
            if (visit.Last==Core.Version) return;
            patchPending=visit.Advance(Core.Version);
            if (!patchPending) Files.Put(path,Files.Json().Serialize(visit));
        } catch { patchPending=false; }
    }
    bool Missed(ReleaseNote n) { return !string.IsNullOrEmpty(visit.Before) && Core.Compare(n.Id,visit.Before)>0 && Core.Compare(n.Id,Core.Version)<=0; }
    void PatchWelcome() {
        if (!patchPending || ask!=null || busy || intro!=null || !Visible) return;
        var lines=patchBook.Where(n => Missed(n) && !n.Withdrawn && !n.Beta).SelectMany(n => n.Lines()).Take(2).ToArray();
        if (lines.Length==0) lines=patchBook.Where(Missed).SelectMany(n => n.Lines()).Take(2).ToArray();
        patchPending=false;
        try { Files.Put(Files.In("patch-visit.json"),Files.Json().Serialize(visit)); } catch { return; }
        if (lines.Length==0) return;
        Ask("WHAT'S NEW",visit.Before+"  →  "+Core.Version+"\n\n"+string.Join("\n",lines),"PATCH NOTES",() => {
            Go("versions"); PatchTab(true); patchMissed=true;
        },"CLOSE");
    }
    void PatchTab(bool open) { patchOpen=open; patchMissed=false; box.Text=""; scroll["versions"]=0; Invalidate(); }
    void PatchPage() {
        SearchBox(267,230,720);
        if (!string.IsNullOrEmpty(visit.Before)) Tab("patch missed","WHAT I MISSED",1050,230,503,46,patchMissed,() => { patchMissed=!patchMissed; scroll["versions"]=0; });
        var state=g.Save();
        const float start=293,height=597;
        float used=0;
        try {
            g.SetClip(new RectangleF(267,start,1265,height));
            foreach (var n in patchBook) {
                if (patchMissed && !Missed(n)) continue;
                string body=string.Join("\n",n.Lines().ToArray());
                string badge=n.Withdrawn?Lang.Of("WITHDRAWN"):n.Beta?Lang.Of("TEST ONLY"):"";
                if (n.Id==Core.Version) badge+="  "+Lang.Of("INSTALLED");
                if (n==patchBook[0]) badge+="  "+Lang.Of("LATEST");
                if ((n.Id+" "+n.Day+" "+n.DateLabel()+" "+body+" "+badge).IndexOf(find.Trim(),StringComparison.OrdinalIgnoreCase)<0) continue;
                var rows=n.Lines().Select(line => line.Split(new[]{" — "},2,StringSplitOptions.None)).ToList();
                float h=Math.Max(112,32+rows.Sum(row => Tall(row.Last(),text,18,756)+12)),y=start+used-Off("versions");
                used+=h+12;
                if (y+h<start || y>start+height) continue;
                Box(268,y+1,1260,h-2,14,Panel_,n.Withdrawn?Red:n.Id==Core.Version?Green:Edge);
                T(n.Id,head,24,White,288,y+25); N(n.DateLabel(),text,16,Grey,288,y+56,275);
                N(badge.Trim(),bold,15,n.Withdrawn?Red:Yellow,288,y+86,266);
                float lineY=y+18;
                foreach (var row in rows) {
                    if (row.Length==2) N(row[0],bold,16,Yellow,582,lineY+11,135);
                    lineY=Words(row.Last(),text,18,White,728,lineY,756)+12;
                }
            }
            if (used==0) T(patchBook.Count==0?"Patch notes are unavailable.":"No notes match this search.",text,18,Grey,288,330);
        } finally { g.Restore(state); }
        Bar("versions",1535,start,height,used,height);
    }
}
