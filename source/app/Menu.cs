// One route table for the sidebar, keyboard shortcuts and selection.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

partial class Window {
    sealed class Section {
        public readonly string Id, Label, Icon;
        public readonly string[] Children;
        public Section(string id, string label, string icon, params string[] children) {
            Id = id; Label = label; Icon = icon; Children = children;
        }
    }
    static readonly Section[] sections = {
        new Section("home", "Dashboard", "nav_home",
            "say","Messages", "zones","Zones", "cleanup","Cleanup", "rules","Site rules"),
        new Section("players", "Players", "nav_people",
            "here","Here now", "people","All players", "strengths","Strengths", "groups","Groups", "crew","Crew Sync and pay"),
        new Section("fleet", "Vehicles", "truck",
            "fleet","Fleet", "cleanup","Cleanup", "dash","Live Dash", "phone","On your phone"),
        new Section("rules", "Site rules", "nav_presets",
            "rules","All rules", "limits","Vehicle limits", "vehicles","Allowed vehicles", "pick","Default Q",
            "jobs","Jobs", "zones","Zones", "paint","Site Paint", "say","Messages", "presets","Presets"),
        new Section("activity", "Activity", "nav_history",
            "live","Spawn log", "history","Sessions", "events","Events"),
        new Section("mods", "Mods", "nav_mods", "mods","Project Gravel", "workshop","Workshop"),
        new Section("settings", "Settings", "nav_settings",
            "settings","General", "card","In-game card", "notes","Notifications",
            "discordset","Discord messages", "backups","Backups", "versions","Versions")
    };
    bool SimpleMenu { get { return Core.On(Core.Set["simple"]); } }
    IEnumerable<Section> VisibleSections() {
        return sections.Where(s => !SimpleMenu || s.Id != "rules" && s.Id != "activity");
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
            case "person": case "whypay": return "people"; case "mypay": return "crew";
            case "look": return "phone"; case "options": return "pick"; case "health": case "report": return "help";
            case "sites": case "compare": return "presets";
            default: return Route;
        }
    }
    Section ActiveSection() {
        string tool = SelectedTool();
        // Dashboard links are shortcuts, not the owners of these pages.
        if (tool == "home" || tool == "help" || tool == "credits") return sections[0];
        return sections.Skip(1).FirstOrDefault(s => s.Children.Contains(tool)) ?? sections[0];
    }
    void SideMenu() { SideMenu(true); SideMenu(false); }
    void SideMenu(bool upper) {                           // the sections, or the way back and out below them
        if (!upper) { SideFoot(); return; }
        Section active = ActiveSection();
        string tool = SelectedTool();
        int i=0;
        foreach (Section item in VisibleSections()) {
            float y=184+44*i++;
            bool on = item == active && tool != "help" && tool != "credits";
            string id = "nav " + item.Id;
            if (on || Hot(id)) Box(15,y-20,209,40,12,on ? Yellow : Faint,null);
            var colour = on ? Dark : White;
            Icon_(item.Icon,42,y,25,colour);
            T(item.Label,bold,18.5f,colour,67,y,0,132);
            T(i.ToString(),text,14,on ? Dark : Grey,206,y,2);
            Spot_(id,15,y-20,209,40,() => Root(item.Id));
        }
        if (SimpleMenu) Hollow("show tools","SHOW ALL TOOLS",16,398,207,41,15,ShowTools);
        float top=SimpleMenu ? 452 : 480;
        Rule(24,top,215,top,Edge);
        if (tool != "help" && tool != "credits") {
            float y=top+24, step=active.Children.Length>16 ? 27 : active.Children.Length>14 ? 30 : active.Children.Length>12 ? 32 : 37, tall=step-3;
            for (int j=0; j<active.Children.Length; j+=2) {
                string target=active.Children[j], id="tool "+target;
                if (SimpleMenu && (active.Id=="rules" || active.Id=="activity") && target!=tool) continue;
                if (SimpleMenu && active.Id=="home" && (target=="zones" || target=="rules")) continue;
                bool on=tool==target;
                if (Hot(id) || on) Box(15,y-tall/2,209,tall,8,Dark,null);
                if (on) Rule(21,y-11,21,y+11,Yellow,4);
                if (target=="paint") Sprayed(active.Children[j+1],bold,16.5f,37,y); else T(active.Children[j+1],bold,16.5f,on || Hot(id) ? Yellow : White,37,y);
                Spot_(id,15,y-tall/2,209,tall,() => Tool(target));
                y+=step;
            }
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
        if (id=="players") id=game!=null && game.State!="guest" ? "here" : "people";
        if (id=="activity") id="live";
        OpenRoute(id);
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
