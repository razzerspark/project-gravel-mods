using System;
using System.Linq;

static class GreyReason {
    static readonly string[][] reasons={
        new string[] { "home go,launch","Select your Dirt Town folder in Settings.","settings" },
        new string[] { "home say,say new,say send","Host with Host Tools 1.5 or later and wait for a guest.","mods" },
        new string[] { "home zone,zone add","Load a named site with Host Tools 1.3 or later.","mods" },
        new string[] { "shop all on,shop all off","Those Workshop mods are already in that state.","" },
        new string[] { "save events","There are no events in this view to save.","" },
        new string[] { "clean now","No eligible vehicles or Host Tools needs updating.","mods" },
        new string[] { "say add","All 50 message slots are full.","" },
        new string[] { "hook test,hook gone,discord on","Add a Discord webhook first.","" },
        new string[] { "note test,note off","Turn on Windows notes first.","" },
        new string[] { "sp prev,sp next,sp newer,sp older,day more","There is no page or date beyond this one.","" },
        new string[] { "sp use","Start Dirt Town with Site Paint running.","mods" },
        new string[] { "sp undo","Site Paint needs a live session and a recent stamp.","mods" },
        new string[] { "psycho open","The 8 player app is already open.","" },
        new string[] { "q usual","The default Q vehicle is already in use.","" },
        new string[] { "list drop","This player or group already uses the shared list.","" },
        new string[] { "q for","Check Host Tools 1.4 or later and install Q Vehicle.","mods" },
        new string[] { "list for","Install Host Tools 1.4 or later.","mods" },
        new string[] { "picked back","Select an eligible empty vehicle with Host Tools 1.3 or later.","mods" },
        new string[] { "stop run","Host a game before choosing a session ban.","" },
        new string[] { "group new","You already have 12 custom groups.","" },
        new string[] { "only mods","The installed mods already match this release.","" },
        new string[] { "clean on,display","Install Host Tools 1.3 or later.","mods" },
        new string[] { "clean warn","Install Host Tools 1.5 or later.","mods" },
        new string[] { "light z,card on,card bottom,card drag","Install Host Tools 1.6 or later.","mods" },
        new string[] { "preset arrow","Save another preset to have a choice.","presets" },
        new string[] { "less,more,home less","This is the limit for this setting.","" },
        new string[] { "gm undo","There is nothing to undo on this map.","" },
        new string[] { "gm add,gm site,gm share,gm picture,gm adjust,gm open","Host a game or close Dirt Town, then unlock zones in Map Options.","" },
        new string[] { "gm less,gm more,gm shorter,gm longer,gm dim,gm bright,gm in,gm out","This is the limit for this setting.","" },
        new string[] { "crew sync,crew map","The Crew Sync mod has to run, here and at the host.","mods" },
        new string[] { "crew mode,crew zones,crew yes,crew no","Switch sharing on first.","" },
        new string[] { "pin here","Host a game with your character on the site first.","" },
        new string[] { "preview add,preview replace","Open the site from the file first. A site holds up to 60 zones.","" },
        new string[] { "wait,health refresh","Wait for the current task to finish.","" },
        new string[] { "now","This cannot be used right now.","" },
    };
    public static string[] For(string id,bool busy,string page) {
        if ((page=="compare" || page=="sites") && (id.StartsWith("less ") || id.StartsWith("more "))) id="preset arrow";
        if (busy && (id=="home go" || id=="launch" || id.StartsWith("only mods ") || id=="hook test")) id="wait";
        foreach (var r in reasons)
            if (r[0].Split(',').Any(k => id==k || id.StartsWith(k+" ",StringComparison.Ordinal))) return r;
        return reasons[reasons.Length-(busy?2:1)];
    }
}
partial class Window {
    string reasonLine="";
    void Explain(string id,float x,float y,float w,float h) {
        string key="why "+id;
        var row=GreyReason.For(id,busy,page);
        if (Hot(key)) reasonLine=row[1];
        Spot_(key,x,y,w,h,() => {
            string route=row[2];
            if (route=="" || Route==route) Ask("WHY?",row[1],"OK",null);
            else Ask("WHY?",row[1],route.ToUpperInvariant(),() => Go(route));
        });
    }
    void ReasonFoot() {
        if (reasonLine=="" || ask!=null) return;
        Box(240,H-39,1080,37,6,Panel_,Yellow);
        T(reasonLine,bold,16,White,780,H-20,1,1050);
    }
}
