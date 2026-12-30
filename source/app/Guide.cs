// The guide to every tool and mod, what changed in each mod, and feedback on GitHub. The texts are in res/guide-en.txt, -de and -fr:
//   @id|page|mod   = title   > purpose   ~ words to find it by   - a step   ! good to know   {A BUTTON} is written as the app shows it
//   #mod   version|app version|what changed       Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

class GuideTopic {
    public string Id="",Page="",Mod="",Title="",Purpose="",Words="";
    public readonly List<string> Steps=new List<string>(),Notes=new List<string>();
}
class ModChange { public string Mod,Version,App,Text; }
class GuideBook {
    public readonly List<GuideTopic> Topics=new List<GuideTopic>();
    public readonly List<ModChange> Changes=new List<ModChange>();
    static string Named(string s) { return Regex.Replace(s,@"\{([^}]+)\}",m => Lang.Of(m.Groups[1].Value)); }
    public static GuideBook Read(string language) {
        var book=new GuideBook(); GuideTopic now=null; string mod="";
        var raw=Core.Resource("guide-"+language+".txt") ?? Core.Resource("guide-en.txt");
        foreach (var line in Encoding.UTF8.GetString(raw).TrimStart('\uFEFF').Split('\n').Select(l => l.Trim()).Where(l => l!="")) {
            string rest=line.Substring(1).Trim();
            if (line[0]=='@') { var p=rest.Split('|'); mod=""; book.Topics.Add(now=new GuideTopic { Id=p[0],Page=p[1],Mod=p[2] }); }
            else if (line[0]=='#') mod=rest;
            else if (mod!="") { var p=line.Split(new[]{'|'},3); book.Changes.Add(new ModChange { Mod=mod,Version=p[0],App=p[1],Text=Named(p[2]) }); }
            else if (line[0]=='=') now.Title=rest;
            else if (line[0]=='>') now.Purpose=Named(rest);
            else if (line[0]=='~') now.Words=rest;
            else if (line[0]=='-') now.Steps.Add(Named(rest));
            else if (line[0]=='!') now.Notes.Add(Named(rest));
        }
        return book;
    }
    static string[] Parts(string wanted) { return wanted.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries); }
    public static bool Has(string text,string wanted) { return Parts(wanted).All(p => text.IndexOf(p,StringComparison.CurrentCultureIgnoreCase)>=0); }
    public static bool Any(string text,string wanted) { return Parts(wanted).Any(p => p.Length>1 && text.IndexOf(p,StringComparison.CurrentCultureIgnoreCase)>=0); }
    // Best first: the title, then the words it is known by, then anything that is written in it.
    public List<GuideTopic> Find(string wanted) {
        if (wanted.Trim()=="") return Topics.ToList();
        return Topics.Select(t => new { Topic=t, Rank=Has(t.Title,wanted)?0:Has(t.Title+" "+t.Words+" "+t.Purpose,wanted)?1:Has(t.Title+" "+t.Words+" "+t.Purpose+" "+string.Join(" ",t.Steps.Concat(t.Notes).ToArray()),wanted)?2:3 })
            .Where(x => x.Rank<3).OrderBy(x => x.Rank).Select(x => x.Topic).ToList();
    }
}
static partial class Core {
    public static readonly string[] Kinds={"bug","idea","translation"};
    // Opens a form on GitHub in the browser. The app itself sends nothing.
    public static string Feedback(string kind) {
        string link=GitHub+"/project-gravel-mods/issues/new?template="+kind+".yml";
        if (kind!="bug") return link;
        string mods="";
        try { mods=string.Join(", ",Book.Mods.Where(m => Installed(m.Id)!="").Select(m => m.Name+" "+Installed(m.Id)).ToArray()); } catch { }
        string build=""; try { build=Build(); } catch { }
        return link+"&build="+Uri.EscapeDataString("App "+Version+(Beta?" BETA":"")+"; Dirt Town "+(build==""?"not known":build)+"; "+(mods==""?"no mods":mods));
    }
}
partial class Window {
    GuideBook guide; string guideFor="";
    int helpTab; string topic="start",modShown="host_tools";
    GuideBook Guide { get { if (guide==null || guideFor!=Lang.Now) { guide=GuideBook.Read(Lang.Now); guideFor=Lang.Now; } return guide; } }
    void HelpTab(int n) { helpTab=n; box.Text=""; scroll["guidelist"]=scroll["guide"]=0; Invalidate(); }
    void ShowTopic(string id) {
        if (page!="help") Go("help"); HelpTab(1); topic=id;
        int at=GuideRows("").FindIndex(t => t.Value!=null && t.Value.Id==id); scroll["guidelist"]=Math.Max(0,(at-5)*GuideRow);
    }
    void ShowChanges(string mod) { if (page!="help") Go("help"); HelpTab(2); modShown=mod; }
    // which part of the menu a topic belongs to, so that the list reads like the menu. While you search, the best hit is first and there are no parts
    static string GuideGroup(GuideTopic t) {
        if (t.Id=="start" || t.Id=="dashboard" || t.Id=="sizes") return "Getting started"; if (t.Id=="health" || t.Id=="feedback") return "Help"; if (t.Id=="lockdown") return "Site rules";
        var s=sections.Skip(1).FirstOrDefault(x => x.Children.Contains(t.Page)) ?? sections.FirstOrDefault(x => x.Id==t.Page); return s==null?"Help":s.Label;
    }
    static readonly string[] GuideGroups={"Getting started","Players","Vehicles","Site rules","Activity","Mods","Settings","Help"};
    // a row is a topic, or a heading when the topic is null
    List<KeyValuePair<string,GuideTopic>> GuideRows(string wanted) {
        if (wanted.Trim()!="") return Guide.Find(wanted).Select(t => new KeyValuePair<string,GuideTopic>("",t)).ToList();
        var l=new List<KeyValuePair<string,GuideTopic>>(); foreach (var h in GuideGroups) { var part=Guide.Topics.Where(t => GuideGroup(t)==h).ToList(); if (part.Count==0) continue; l.Add(new KeyValuePair<string,GuideTopic>(h,null)); l.AddRange(part.Select(t => new KeyValuePair<string,GuideTopic>(h,t))); }
        return l;
    }
#if TEST
    internal static bool GuideGrouped() { using (var w=new Window()) { var rows=w.GuideRows(""); return w.Guide.Topics.All(t => GuideGroups.Contains(GuideGroup(t))) && rows.Count(r => r.Value!=null)==w.Guide.Topics.Count && rows.Count(r => r.Value==null)==GuideGroups.Length && w.GuideRows("ban").All(r => r.Value!=null); } }
#endif
    const float GuideRow=42;
    void HelpHead() {
        Title("HELP",640);
        string[] names={"QUESTIONS","TOOL GUIDE","MOD UPDATES"};
        for (int i=0;i<3;i++) { int n=i; Tab("help tab "+i,names[i],660+206*i,175,198,46,helpTab==i,() => HelpTab(n)); }
        Hollow("health","HEALTH CHECK",1330,175,223,46,16,() => Go("health"));
    }
    void FeedbackBox(float y) {
        Box(1008,y,545,166,16,Panel_,Edge); T("SEND FEEDBACK",head,22,White,1030,y+29);
        Words("Opens a form on GitHub. Posts there are public, and you need a free account.",text,16.5f,White,1030,y+49,500);
        string[] names={"BUG","IDEA","TRANSLATION"}; float[] wide={130,130,200}; float x=1030;
        for (int i=0;i<3;i++) { string kind=Core.Kinds[i]; Hollow("feedback "+kind,names[i],x,y+108,wide[i],44,15,() => Safe(() => Core.Open(Core.Feedback(kind)))); x+=wide[i]+12; }
    }
    // The list on the left. Whatever is chosen stays in view of the search.
    void GuideList(int count,Func<int,string> name,Func<int,string> right,Func<int,bool> on,Action<int> pick,Func<int,string> part=null) {
        const float top=292,view=638;
        Box(267,top-6,412,view+12,14,Panel_,Edge); var old=g.Clip; var inside=new RectangleF(270,top,384,view); int first=spots.Count; g.SetClip(inside);
        for (int i=0;i<count;i++) {
            float y=top+i*GuideRow-Off("guidelist"); if (y+GuideRow<top || y>top+view) continue; int n=i; string id="guide row "+i; if (part!=null && part(i)!="") { T(part(i).ToUpperInvariant(),head,14.5f,Yellow,283,y+GuideRow/2+5,0,340); Rule(283,y+GuideRow-3,638,y+GuideRow-3,Edge,1); continue; } bool here=on(i);
            if (here || Hot(id)) Box(275,y+2,376,GuideRow-4,8,here?Yellow:Faint,null);
            string r=right(i); N(name(i),bold,17,here?Dark:White,289,y+GuideRow/2,r==""?350:250); if (r!="") T(r,text,15,here?Dark:Grey,638,y+GuideRow/2,2,96);
            Spot_(id,275,y,376,GuideRow,() => pick(n));
        }
        g.Clip=old; Inside(first,inside); Bar("guidelist",658,top,view,count*GuideRow,view);
    }
    // Rows that are half out of view cannot be clicked where they are not drawn.
    void Inside(int first,RectangleF view) { view=g.Stretch(view); for (int i=spots.Count-1;i>=first;i--) { var s=spots[i]; s.At=RectangleF.Intersect(s.At,view); if (s.At.Width<=0 || s.At.Height<=0) spots.RemoveAt(i); } }
    void GuidePage() {
        SearchBox(267,230,412); var found=Guide.Find(find);
        T(find.Trim()==""?"Pick a tool, or search for anything.":found.Count==1?"1 topic found":found.Count+" topics found",text,17,find.Trim()!="" && found.Count==0?Orange:Grey,698,253);
        if (find.Trim()!="" && found.Count>0 && !found.Any(t => t.Id==topic)) { topic=found[0].Id; scroll["guide"]=0; }
        var rows=GuideRows(find); GuideList(rows.Count,i => rows[i].Value.Title,i => "",i => rows[i].Value!=null && rows[i].Value.Id==topic,i => { topic=rows[i].Value.Id; scroll["guide"]=0; Invalidate(); },i => rows[i].Value==null?Lang.Of(rows[i].Key):"");
        Box(698,286,855,650,14,Panel_,Edge); var now=Guide.Topics.First(t => t.Id==topic);
        if (found.Count==0) { T("Nothing found. Try another word, or ask on Discord.",text,18,Grey,722,330); return; }
        var m=now.Mod==""?null:Core.Book.Mods.FirstOrDefault(x => x.Id==now.Mod); float edge=1530;
        if (now.Page!="" && now.Page!="help") { Solid("guide open","OPEN IT",edge-130,297,130,46,16,() => Tool(now.Page)); edge-=142; }
        if (m!=null) { Hollow("guide log","ITS UPDATES",edge-160,297,160,46,15,() => ShowChanges(m.Id)); edge-=172; }
        N(now.Title,head,25,White,722,321,edge-740);
        const float top=350,view=576; var old=g.Clip; g.SetClip(new RectangleF(700,top,826,view)); float y=top+6-Off("guide"),start=y;
        y=Words(now.Purpose,bold,18.5f,Yellow,722,y,780)+8;
        if (m!=null) { bool has=Core.Installed(m.Id)!=""; T(has?Lang.Of("Needs the mod")+" "+m.Name+". "+Lang.Of("You have it."):Lang.Of("Needs the mod")+" "+m.Name+". "+Lang.Of("Install it on the Mods page."),text,16,has?Grey:Orange,722,y+12,0,780); y+=32; } else y+=4;
        for (int i=0;i<now.Steps.Count;i++) { Found(now.Steps[i],722,y); T((i+1).ToString(),head,18,Yellow,722,y+12); y=Words(now.Steps[i],text,18,White,756,y,740)+11; }
        if (now.Notes.Count>0) { y+=8; T("GOOD TO KNOW",head,18,White,722,y+10); y+=32; foreach (var n in now.Notes) { Found(n,722,y); Dot(732,y+12,Edge); y=Words(n,text,17.5f,White,756,y,740)+9; } }
        g.Clip=old; Bar("guide",1532,top,view,y-start+20,view);
    }
    void Found(string line,float x,float y) { if (find.Trim()!="" && GuideBook.Any(line,find)) Box(x-13,y+1,4,Math.Max(18,RawTall(line,text,18,740)-4),0,Yellow,null); }
    void ChangesPage() {
        SearchBox(267,230,412); string want=find.Trim();
        var mods=Core.Book.Mods.Where(m => want=="" || GuideBook.Has(m.Name+" "+string.Join(" ",Guide.Changes.Where(c => c.Mod==m.Id).Select(c => c.Version+" "+c.Text).ToArray()),want)).ToList();
        T("What changed in each mod. Newest first.",text,17,Grey,698,253);
        Hollow("app notes","WHAT CHANGED IN THE APP",1290,230,263,46,14,() => { Go("versions"); PatchTab(true); });
        if (mods.Count>0 && !mods.Any(m => m.Id==modShown)) { modShown=mods[0].Id; scroll["guide"]=0; }
        GuideList(mods.Count,i => mods[i].Name,i => { string v=Core.Installed(mods[i].Id); return v==""?"Not installed":v; },i => mods[i].Id==modShown,i => { modShown=mods[i].Id; scroll["guide"]=0; Invalidate(); });
        Box(698,286,855,650,14,Panel_,Edge); var now=mods.FirstOrDefault(m => m.Id==modShown);
        if (now==null) { T("Nothing found. Try another word, or ask on Discord.",text,18,Grey,722,330); return; }
        var about=Guide.Topics.FirstOrDefault(t => t.Mod==now.Id); string have=Core.Installed(now.Id);
        if (about!=null) Solid("guide how","HOW IT WORKS",1360,297,170,46,15,() => ShowTopic(now.Id=="host_tools"?"players":about.Id));
        N(now.Name,head,25,White,722,321,600);
        T(have==""?Lang.Fill("Not installed. The newest is {0}.",now.Version):have==now.Version?Lang.Fill("You have {0}, the newest.",have):Lang.Fill("You have {0}. The newest is {1}.",have,now.Version),text,17,have!="" && have!=now.Version?Orange:Grey,722,358);
        const float top=382,view=544; var old=g.Clip; g.SetClip(new RectangleF(700,top,826,view)); float y=top+6-Off("guide"),start=y;
        foreach (var c in Guide.Changes.Where(c => c.Mod==now.Id)) {
            T(c.Version,head,21,c.Version==have?Green:Yellow,722,y+15); T(Lang.Fill("App {0}",c.App),text,15,Grey,722,y+40);
            float end=Words(c.Text,text,18,White,850,y+3,650); if (c.Version==have) { T("You have this one",text,15,Green,850,end+12); end+=24; }
            y=Math.Max(end,y+54)+12; Rule(722,y-4,1505,y-4,Edge); y+=6;
        }
        g.Clip=old; Bar("guide",1532,top,view,y-start+20,view);
    }
}
