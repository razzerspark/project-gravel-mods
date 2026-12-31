using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

class GravelHit {
    public string Target,Caption,Group,Keywords,Filter;
    public int Question=-1;
    public string Topic="";
    public string Terms="";
    public static string Aliases(string id) {
        switch (id) {
            case "strengths": return " hours time driven operator skill afk idle stunden fahrzeit untätig heures conduite inactif";
            case "people": return " kick ban unban block stop player timeout sperren bann bannen entsperren rauswurf ausschließen exclure bannir bloquer expulser débloquer";
            case "groups": return " ban permissions trusted restricted roles rights trusted players trusted group freunde rechte vertrauen confiance rôles autorisations";
            case "zones": return " zone map karte carte plan grid picture pins coordinates landmark raster grille";
            case "paint": return " paint stamp farbe stempel peinture tampon arrows signs markings road pfeile flèches";
            case "backups": return " backup restore recovery saves wiederherstellen sauvegarde restaurer";
            case "versions": return " update beta rollback downgrade version mise à jour aktualisieren revert previous";
            case "dash": return " telemetry speed tacho télémétrie second screen rpm gauges dashboard speedometer";
            case "phone": return " phone mobile iphone ipad android tablet qr code scan handy telefon téléphone tablette wifi wlan telemetry";
            case "settings": return " language sprache langue languages sprachen langues hotkeys shortcuts keys contrast animation";
            case "jobs": return " pay wage salary money job employment work shift lunch break afk lohn gehalt geld arbeit salaire argent travail paye";
            case "mypay": return " pay wage salary money history bank earned lohn verdienst geld salaire argent gagné";
            case "whypay": return " pay money guest github download why warum pourquoi";
            case "crew": return " sync share guest guests host map zones rules teilen gast karte partager invité carte";
            case "cleanup": return " tidy despawn abandoned unused idle aufräumen nettoyage";
            case "fleet": return " rolled stuck flipped rescue protect send back rollover recover truck umgekippt retourné";
            case "say": return " chat welcome announce broadcast whisper private message nachricht bienvenue";
            case "rules": return " limits cap maximum lockdown rules limite limit regeln règles switches";
            case "limits": return " limits cap maximum protected type vehicle limit limite geschützt protégé";
            case "vehicles": return " blacklist whitelist allowed block vehicles liste freigabe";
            case "pick": return " dirt bike default bike motorrad moto";
            case "presets": return " preset load rules handover templates übergabe passation";
            case "history": return " session reports yesterday logs yesterday verlauf historique";
            case "live": return " blocked attempts spawn log";
            case "discordset": return " webhook discord channel";
            case "notes": return " quiet alerts mute notifications";
            case "card": return " overlay hud infobox transparency";
            case "report": return " bug problem crash diagnostic support";
            case "workshop": return " subscriptions steam addons";
            case "credits": return " testers thanks contributors";
            case "here": return " online guests connected visitors";
            case "compare": return " differences changes";
            case "sites": return " automatic presets";
            case "options": return " cooldown delay wait";
            case "mods": return " install uninstall loader";
            case "home": return " overview dashboard";
            default: return "";
        }
    }
    public GravelHit(string id,string title,string group,string extra="",bool literal=false) {
        Target=id; Caption=literal?title:Lang.Of(title); Group=Lang.Of(group);
        Terms=literal?"":group=="Page"?Aliases(id):extra;
        Keywords=Caption+" "+title+" "+extra+(literal || group!="Page" ? "" : Aliases(id));
    }
    public static List<GravelHit> Match(IEnumerable<GravelHit> entries,string value) {
        var query=value.Trim(); var parts=query.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
        return entries.Where(e => parts.All(p => e.Keywords.IndexOf(p,StringComparison.CurrentCultureIgnoreCase)>=0))
            .OrderBy(e => e.Caption.Equals(query,StringComparison.CurrentCultureIgnoreCase)?0:e.Caption.StartsWith(query,StringComparison.CurrentCultureIgnoreCase)?1:(" "+e.Terms+" ").IndexOf(" "+query+" ",StringComparison.OrdinalIgnoreCase)>=0?2:e.Topic!=""?4:3)
            .Take(8).ToList();
    }
}
partial class Window {
    bool finding;
    int findIndex;
    List<GravelHit> findAll,findHits;
    Bitmap findBackdrop;
    internal static List<GravelHit> SearchPages() {
        var result=new List<GravelHit>();
        Action<string,string> pageLink=(route,title) => { if (!result.Any(h => h.Target==route)) result.Add(new GravelHit(route,title,"Page")); };
        pageLink("home","Home"); pageLink("here","Here now");
        foreach (var s in sections) for (int i=0;i<s.Children.Length;i+=2)
            pageLink(s.Children[i],s.Children[i+1]);
        pageLink("help","Help"); pageLink("credits","Credits"); pageLink("compare","COMPARE PRESETS");
        pageLink("sites","A PRESET FOR EACH SITE"); pageLink("options","Q OPTIONS");
        pageLink("report","PROBLEM REPORT");
        result.Add(new GravelHit("people","Manage a player","Players","person"));
        result.Add(new GravelHit("mods","Mods","Page","mods"));
        result.Add(new GravelHit("settings","Settings","Page"));
        for (int i=0;i<Faq.Length;i++) {
            string alias=Faq[i][0]=="How do I stop one player from spawning?" ? " ban unban timeout block player sperren bannen bannir bloquer" : "";
            result.Add(new GravelHit("help",Faq[i][0],"Help",Lang.Of(Faq[i][1])+alias) {Question=i});
        }
        var book=GuideBook.Read(Lang.Now);
        foreach (var t in book.Topics) result.Add(new GravelHit("help",t.Title,"Tool guide",t.Words,true) {Topic=t.Id});
        return result;
    }
    void StartFind() {
        if (ClientSize.Width<=0 || ClientSize.Height<=0 || ask!=null || catching!="" || intro!=null || finding || holding || gmDrag!=null || pinDrag>=0 || pulling!="") return;
        findAll=SearchPages();
        foreach (string s in new[]{"Language","Dirt Town folder","Backup folder","Mods folder","FIND MY GAME","KEY BINDS","Q Vehicle on/off","Whitelist on/off","Show blocked attempts","Reload settings","Force despawn","Lockdown","Next stamp","Paint the stamp","Look for updates by itself","Back up saves before updating","Let the host spawn anything","Simple mode: show only the basics","High contrast","Start animation"})
            findAll.Add(new GravelHit("settings",s,"Settings"));

        if (game!=null && game.State!="guest") {
            foreach (var p in game.Players) findAll.Add(new GravelHit(p.Place!=0 && !string.IsNullOrEmpty(p.Steam)?"person":"here",p.Name,"Players","",true) { Filter=p.Steam });
            foreach (var m in game.Machines) {
                string number=Fleet.No(m.Serial);
                findAll.Add(new GravelHit("fleet",(number+" "+m.Name).Trim(),"Vehicles",m.Id,true) {Filter=number==""?m.Name:number});
            }
        }
        Bitmap capture=null;
        try {
            capture=new Bitmap(ClientSize.Width,ClientSize.Height);
            using (var canvas=Graphics.FromImage(capture)) PaintPage(canvas);
            findBackdrop=capture; capture=null;
        } catch (Exception error) {
            Problem.Note(error); Invalidate(); return;
        } finally { if (capture!=null) capture.Dispose(); }
        finding=true; focus=down=hot=""; ink.MaxLength=64; ink.UseSystemPasswordChar=false; ink.Text="";
        FilterFind(); Invalidate();
    }
    void FilterFind() { if (finding) { findHits=GravelHit.Match(findAll,ink.Text); findIndex=0; Invalidate(); } }
    void StopFind() {
        finding=false; findAll=findHits=null; focus=down=hot="";
        if (findBackdrop!=null) { findBackdrop.Dispose(); findBackdrop=null; }
        ink.Visible=false; ink.Text=""; ActiveControl=null; Focus(); Invalidate();
    }
    void VisitHit(GravelHit h) {
        StopFind();
        if (h.Target=="report") OpenReport();
        else {
            Go(h.Target);
            if (h.Question>=0) { HelpTab(0); opened=h.Question; }
            if (h.Topic!="") ShowTopic(h.Topic);
            if (h.Target=="person") who=h.Filter;
            if (h.Target=="fleet" && h.Filter!=null) { part="ALL"; box.Text=h.Filter; }
            if (h.Target=="people") { some="ALL"; box.Text=""; }
        }
        Invalidate();
    }
    bool FindKeys(Keys k) {
        if (k==(Keys.Control|Keys.K) && ask==null) { if (finding) StopFind(); else StartFind(); return true; }
        if (!finding) return false;
        var key=k & Keys.KeyCode;
        if (key==Keys.Escape) StopFind();
        else if (key==Keys.Enter) { if (findHits.Count>0) VisitHit(findHits[findIndex]); }
        else if (key==Keys.Up || key==Keys.Down || key==Keys.Tab) {
            if (findHits.Count>0) findIndex=(findIndex+findHits.Count+(key==Keys.Up?-1:1))%findHits.Count;
            Invalidate();
        } else return false;
        return true;
    }
    void PaintFind() {
        if (findBackdrop!=null) g.Behind(findBackdrop);
        g.Shade(Color.FromArgb(190,Dark)); g.Fix(W/2,H/2);
        spots.Clear(); first=0;
        Box(359,106,867,690,18,Panel_,Edge);
        T("FIND ANYTHING",head,23,White,386,149);
        Hollow("find exit","ESC",1080,124,115,46,16,StopFind);
        Box(386,192,809,51,0,Dark,Yellow);
        inkAt=g.At(new RectangleF(405,195,765,44));
        if (findHits.Count==0) T("No matches.",text,17,Grey,399,290);
        for (int i=0;i<findHits.Count;i++) {
            var h=findHits[i]; float y=261+59*i; string id="find result "+i;
            bool on=i==findIndex;
            Box(386,y,809,51,8,on?Yellow:Hot(id)?Faint:Dark,Edge);
            N(h.Caption,bold,18,on?Dark:White,405,y+25,556);
            N(h.Group,bold,16,on?Dark:Grey,991,y+25,186);
            Spot_(id,386,y,809,51,() => VisitHit(h));
        }
        T("Enter to open. Arrow keys to choose. Esc to close.",text,16,Grey,386,757,0,800);
        if (IsHandleCreated) BeginInvoke((Action)PlaceBox);
    }
}
