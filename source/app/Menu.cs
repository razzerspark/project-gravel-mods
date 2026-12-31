// One route table for the sidebar, keyboard shortcuts and selection.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

partial class Window {
    sealed class Section {
        public readonly string Id, Label, Icon;
        public readonly string[] Children; public readonly int Main;      // Main: how many show at once, the others behind MORE
        public Section(string id, string label, string icon, int main, params string[] children) {
            Id = id; Label = label; Icon = icon; Main = main; Children = children;
        }
    }
    // two menus. Who hosts has every tool; who plays in somebody's game sees only what is theirs
    static readonly Section[] sections = {
        new Section("home", "Home", "nav_home", 0),
        new Section("crew", "Players", "nav_people", 4,
            "crew","Who is here", "people","Everybody so far", "mypay","Pay history", "say","Messages",
            "jobs","More pay options", "groups","Groups", "strengths","Strengths", "history","Past games", "events","What happened"),
        new Section("fleet", "Vehicles", "truck", 3,
            "fleet","Out right now", "vehicles","Allowed vehicles", "limits","Vehicle limits", "cleanup","Cleanup", "pick","Q key vehicle", "live","Spawn log"),
        new Section("map", "Map", "pin", 2, "zones","Zones", "paint","Site Paint"),
        new Section("rules", "Rules", "nav_presets", 2, "rules","All rules", "presets","Saved rules"),
        new Section("dash", "Live Dash", "nav_dash", 2, "phone","Phone or iPad", "dash","On this PC"),
        new Section("mods", "Mods", "nav_mods", 2, "mods","Project Gravel", "workshop","Workshop"),
        new Section("settings", "Settings", "nav_settings", 3,
            "settings","General", "backups","Backups", "versions","Versions", "card","In-game card", "notes","Notifications", "discordset","Discord messages")
    };
    static readonly Section[] playing = {
        new Section("home", "Home", "nav_home", 0),
        new Section("map", "Map", "pin", 1, "zones","Map"),
        new Section("mypay", "Pay history", "$", 1, "mypay","Pay history"),
        new Section("dash", "Live Dash", "nav_dash", 2, "phone","Phone or iPad", "dash","On this PC"),
        new Section("mods", "Mods", "nav_mods", 2, "mods","Project Gravel", "workshop","Workshop"),
        new Section("settings", "Settings", "nav_settings", 3,
            "settings","General", "backups","Backups", "versions","Versions")
    };
    static readonly Section[] fresh = { playing[0], playing[4], playing[5] };      // the very first start
    bool menuMore; string menuWas = "";
    // who sits here: a host or a player. The game says so when it can, else what was picked last
    string sideNow = "", sideSaid = "";
    string Side { get {
        string now = Crew.Role == "guest" || game != null && game.State == "guest" ? "play" : game != null && game.State == "hosting" ? "host" : ""; if (now != sideNow) { sideNow = now; sideSaid = now; }
        if (sideSaid != "") return sideSaid; string kept; if (Core.Set.TryGetValue("side", out kept) && (kept == "play" || kept == "host")) return kept;
        return Crew.Set.Share || Wages.Set.On || Core.Installed("host_tools") != "" || Core.Installed("vehicle_whitelist") != "" || Journal.Sessions.Count > 0 ? "host" : ""; } }      // "": a new user, who is asked
    bool Plays { get { return Side == "play"; } }
    void SetSide(string to) { Safe(() => { sideSaid = to; jobFor = ""; Core.Set["side"] = to; Core.SaveSettings(); Look(true); }); }
    bool SimpleMenu { get { return !Plays && Core.On(Core.Set["simple"]); } }
    IEnumerable<Section> VisibleSections() {
        return Side == "" ? fresh : Plays ? playing : sections.Where(s => !SimpleMenu || s.Id != "rules");
    }
    string Route {
        get {
            if (page == "game") return fleet ? "fleet" : "here";
            if (page == "history" && events) return "events";
            return page;
        }
    }
    string SelectedTool() {
        if (qFor != "" || listFor != "") return fromPage == "groups" ? "groups" : "people";
        switch (page) {
            case "person": return "people"; case "whypay": case "here": return "crew";
            case "look": return "phone"; case "options": return "pick"; case "health": case "report": return "help";
            case "sites": case "compare": return "presets";
            case "game": return fleet ? "fleet" : "crew";
            default: return Route;
        }
    }
    Section ActiveSection() {
        string tool = SelectedTool(); var all = VisibleSections();
        return all.FirstOrDefault(s => s.Children.Where((v, i) => i % 2 == 0).Contains(tool)) ?? all.First();
    }
    void SideMenu() { SideMenu(true); SideMenu(false); }
    const float Step_ = 41;
    void SideMenu(bool upper) {                           // the sections, or the way back and out below them
        if (!upper) { SideFoot(); return; }
        Section active = ActiveSection();
        string tool = SelectedTool();
        int i=0;
        foreach (Section item in VisibleSections()) {
            float y=184+Step_*i++;
            bool on = item == active && tool != "help" && tool != "credits";
            string id = "nav " + item.Id;
            if (on || Hot(id)) Box(15,y-19,209,38,12,on ? Yellow : Faint,null);
            var colour = on ? Dark : White;
            Sign(item.Icon,42,y,25,colour);
            T(item.Label,bold,18.5f,colour,67,y,0,132);
            T(i.ToString(),text,14,on ? Dark : Grey,206,y,2);
            Spot_(id,15,y-20,209,Step_,() => Root(item.Id));
        }
        float top=184+Step_*i-14;
        if (SimpleMenu) { Hollow("show tools","SHOW ALL TOOLS",16,top-4,207,41,15,ShowTools); top+=44; }
        if (active.Children.Length>2 && tool != "help" && tool != "credits") {
            if (menuWas!=active.Id) { menuWas=active.Id; menuMore=false; } int at=Array.IndexOf(active.Children,tool)/2, whole=active.Children.Length/2; bool more=whole>active.Main, all=menuMore || at>=active.Main;
            Rule(24,top,215,top,Edge); int n=!more ? whole : all ? whole : active.Main+1;
            float step=Math.Min(36,(734-top-6)/n), y=top+6+step/2, tall=step-2;
            for (int j=0; j<(more && !all ? active.Main*2 : active.Children.Length); j+=2) {
                string target=active.Children[j], id="tool "+target;
                bool on=tool==target;
                if (Hot(id) || on) Box(15,y-tall/2,209,tall,8,Dark,null);
                if (on) Rule(21,y-11,21,y+11,Yellow,4);
                if (target=="paint") Sprayed(active.Children[j+1],bold,16.5f,37,y); else T(active.Children[j+1],bold,16.5f,on || Hot(id) ? Yellow : White,37,y);
                Spot_(id,15,y-tall/2,209,tall,() => Tool(target));
                y+=step;
            }
            if (more && !all) { bool hot=Hot("tool more"); if (hot) Box(15,y-tall/2,209,tall,8,Dark,null); T("More...",text,16.5f,hot ? Yellow : Grey,37,y); Spot_("tool more",15,y-tall/2,209,tall,() => { menuMore=true; Invalidate(); }); }
        }
    }
    void SideFoot() {
        string tool = SelectedTool();
        if (trail.Count>0) Hollow("nav back","BACK",16,746,207,38,15,Back);
        Rule(24,796,215,796,Edge);
        // everything that is not a tool, two in a row
        Foot("nav help","Help","nav_help",0,820,tool=="help",false,()=>Go("help"));
        Foot("nav credits","Credits","nav_people",1,820,tool=="credits",false,()=>Go("credits"));
        Foot("github","GitHub","nav_github",0,862,false,false,()=>Safe(()=>Core.Open(Core.GitHub)));
        Foot("discord","Discord","nav_discord",1,862,false,false,()=>Safe(()=>Core.Open(Core.Discord)));
        if (Core.Coffee!="") Foot("nav donate","Donate","heart",2,907,false,true,Donate);
    }
    void Donate() { Safe(()=>Core.Open(Core.Coffee)); }
    void Foot(string id,string t,string icon,int place,float y,bool on,bool gold,Action a) {      // place: 0 left, 1 right, 2 the whole row
        float x=place==1 ? 121 : 15, w=place==2 ? 209 : 103; bool hot=Hot(id);
        if (gold) Box(x,y-19,w,38,10,hot ? Faint : Dark,Yellow,1.5f); else if (on || hot) Box(x,y-19,w,38,10,on ? Yellow : Faint,null);
        var c=on ? Dark : gold ? Yellow : White; float ix=place==2 ? 78 : x+18;
        if (icon=="heart") Heart(ix,y,19,c); else Icon_(icon,ix,y,20,c);
        T(t,bold,place==2 ? 17 : 15.5f,c,ix+(place==2 ? 20 : 15),y,0,place==2 ? 110 : 67);
        Spot_(id,x,y-19,w,38,a);
    }
    void Sign(string icon,float x,float y,float size,Color c) {      // a picture, a dollar, or a pin on the map
        if (icon=="$") { T("$",bold,size*.94f,c,x,y,1); return; } if (icon!="pin") { Icon_(icon,x,y,size,c); return; }
        var was=g.Fix(x,y); float r=size*.32f, t=y-size*.12f; using (var p=new Pen(c,size*.085f)) { p.LineJoin=System.Drawing.Drawing2D.LineJoin.Round; using (var way=new System.Drawing.Drawing2D.GraphicsPath()) { way.AddArc(x-r,t-r,2*r,2*r,150,240); way.AddLine(x+r*.86f,t+r*.5f,x,y+size*.46f); way.CloseFigure(); g.DrawPath(p,way); } } using (var b=new SolidBrush(c)) g.FillEllipse(b,x-r*.36f,t-r*.36f,r*.72f,r*.72f); g.Transform=was;
    }
    void Heart(float x,float y,float size,Color c) {
        float r=size/2; using (var p=new System.Drawing.Drawing2D.GraphicsPath()) using (var b=new SolidBrush(c)) {
            p.AddBezier(x,y+r*.9f,x-r*1.7f,y-r*.2f,x-r*.8f,y-r*1.4f,x,y-r*.45f); p.AddBezier(x,y-r*.45f,x+r*.8f,y-r*1.4f,x+r*1.7f,y-r*.2f,x,y+r*.9f);
            p.CloseFigure(); g.FillPath(b,p);
        }
    }
    void ShowTools() {
        Safe(() => {
            string old=Core.Set["simple"];
            Core.Set["simple"]="false";
            try { Core.SaveSettings(); } catch { Core.Set["simple"]=old; throw; }
            if (draft!=null) draft["simple"]="false";
            settingsEdits.Remove("simple");
            focus=""; Look(true);
        });
    }
    void Root(string id) {
        if (id=="settings" && page=="settings") return;
        trail.Clear();
        { var to=VisibleSections().FirstOrDefault(s => s.Id==id); if (to!=null && to.Children.Length>0) id=to.Children[0]; }
        OpenRoute(id); if (id=="zones" && Plays && Crew.Role=="guest" && !gmOpen) Safe(GridOpen);
    }
    void Tool(string target) {
        if (target==Route && qFor+listFor=="" && carSession=="") return;
        if (target=="pick" && Core.Installed("zz_q_vehicle")=="" ||
            target=="vehicles" && Core.Installed("vehicle_whitelist")=="" ||
            target=="paint" && Core.Installed("site_paint")=="") {
            Go("mods"); Say(target=="pick" ? "Install Q Vehicle first." : target=="paint" ? "Install Site Paint first." : "Install Vehicle Whitelist first.");
            return;
        }
        Go(target);
    }

    // Store how to get back, not copies of live players, vehicles or game rules.
    sealed class Visit {
        public string Route, Find, Filter, Q, List, Owner, Source, Session, Number, Vehicle, QFilter, PlayerFilter;
        public float Offset;
    }
    readonly List<Visit> trail = new List<Visit>();
    void Go(string target) {
        if (target == Route && qFor+listFor=="" && carSession=="") return;
        if (trail.Count == 24) trail.RemoveAt(0);
        trail.Add(new Visit { Route=Route, Find=find, Filter=part, Offset=Off(page),
            Q=qFor, List=listFor, Owner=who, Source=fromPage, QFilter=from, PlayerFilter=some,
            Session=carSession, Number=carNo, Vehicle=carName });
        OpenRoute(target);
    }
    void Back() {
        if (trail.Count==0) { if (page!="home") Root("home"); return; }
        var last=trail[trail.Count-1];
        trail.RemoveAt(trail.Count-1);
        OpenRoute(last.Route);
        qFor=last.Q; listFor=last.List; who=last.Owner; fromPage=last.Source;
        if (listFor!="") Safe(LoadList);
        if (page=="pick") from=last.QFilter;
        if (page=="people") some=last.PlayerFilter;
        if (page=="history") { carSession=last.Session; carNo=last.Number; carName=last.Vehicle; shownFor=""; }
        part=last.Filter; box.Text=last.Find; scroll[page]=last.Offset;
        Look(true);
    }
    // A section change clears the Back trail. Keep edits until Save or exit.
    readonly Dictionary<string,string> settingsEdits = new Dictionary<string,string>();
    void OpenRoute(string id) {
        if (page=="settings" && draft!=null) {
            settingsEdits.Clear();
            foreach (var p in draft)
                if (p.Value != (p.Key=="game" ? Core.Game : Core.Set[p.Key]))
                    settingsEdits[p.Key]=p.Value;
        }
        if (id=="fleet" || id=="here") { fleet=id=="fleet"; id="game"; }
        if (id=="history" || id=="events") { events=id=="events"; shownFor=""; id="history"; }
        OpenPage(id);
        if (id=="settings")
            foreach (var p in settingsEdits) draft[p.Key]=p.Value;
    }
}
