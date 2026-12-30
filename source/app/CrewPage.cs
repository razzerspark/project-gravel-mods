// The Crew Sync page: the host decides, a guest syncs and reads the rules. Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

partial class Window {
    void CrewSet(Action change) { Safe(() => { change(); Crew.Save(); Look(true); }); }
    bool CrewOld { get { var m = Core.Find(Crew.ModId); return m != null && Core.Installed(Crew.ModId) != "" && Core.Outdated(m); } }
    // the empty map of a guest who sees nothing of the host yet
    RectangleF CrewNoteAt { get { var r = GridSheet; return new RectangleF(r.Left + (r.Width - 640) / 2, r.Top + 22, 640, 190); } }
    void CrewNote(RectangleF r) {
        float w = 640, x = r.Left + (r.Width - w) / 2, y = r.Top + 22; Box(x, y, w, 190, 16, Panel_, Yellow, 2); T("THIS IS THE PLAIN MAP", head, 24, White, x + w / 2, y + 36, 1);
        Words(CrewWhy(), text, 18, White, x + 30, y + 62, w - 60); if (Core.Installed(Crew.ModId) == "") Solid("crew page", "GET CREW SYNC", x + 170, y + 130, 300, 44, 17, () => CrewOpen(false)); else if (!Crew.Join) Solid("crew sync", "SYNC WITH THE HOST", x + 170, y + 130, 300, 44, 17, CrewJoin, Crew.Alive); else Hollow("crew leave", "UNSYNC", x + 220, y + 130, 200, 44, 17, CrewLeave);
    }
    void CrewJoin() { Crew.Join = true; Look(true); }
    void CrewLeave() { Crew.Join = false; Look(true); }
    static string CrewWhy() {
        if (Core.Installed(Crew.ModId) == "") return "Install the Crew Sync mod to see the host's map, zones and rules.";
        if (Crew.Role != "guest") return "Join somebody's game first.";
        if (!Crew.Join) return "Not synced. The host has to allow Crew Sync before you see their map, zones and rules.";
        switch (Crew.Link) {
            case "synced": return "Synced. You see what the host sees. Your own zones and settings are untouched.";
            case "waiting": return "Waiting for the host to let you in. They have to click ALLOW.";
            case "refused": return "The host does not share with you right now.";
            case "searching": return "Looking for the host.";
            case "closed": return "No answer. The host has not switched sharing on, or does not have Crew Sync. I keep trying.";
            case "nohost": return "The host was not found. Leave the game and join it again with this app's mods running.";
            case "norelay": return "Steam could not keep the internet addresses hidden, so the line was closed.";
            case "old": return "You and the host have different versions of Crew Sync. Update both.";
            default: return "One moment.";
        }
    }
    void CrewPage() {
        Title("CREW SYNC", 1370); Hollow("crew pay", "MY PAY", 1390, 175, 163, 46, 16, () => { payOut = Crew.Role != "guest" && Wages.Set.On; Go("mypay"); }); bool have = Core.Installed(Crew.ModId) != "", guest = Crew.Role == "guest";
        T(guest ? "You are a guest in this game. The host decides what you see." : "Let your guests see your map, zones and rules on their own screen. You stay in control.", text, 18, White, 267, 247);
        if (guest) CrewGuestPage(); else CrewHostPage();
        // the mod it needs
        var mod = Core.Find(Crew.ModId); bool runs = have && Crew.Alive; Box(267, 836, 1286, 88, 16, Panel_, !have || CrewOld ? Yellow : Edge); Box(285, 850, 60, 60, 10, Dark, Edge); Icon_("nav_people", 315, 880, 32, have ? Yellow : Grey); T("Crew Sync mod", bold, 20, White, 364, 866);
        N(!have ? "Host and guest both need it. Guests without it play on as always." : CrewOld ? "There is a newer one." : !running ? "Installed. It starts with the game." : runs ? "Running. It uses Steam's relays, so nobody sees anybody's internet address." : "Installed, but it does not answer. Restart Dirt Town.", text, 16.5f, have && running && !runs ? Orange : Grey, 364, 896, have && !CrewOld ? 760 : 940);
        if (have && !CrewOld) { bool hint = Core.On(Core.Set["crew hint"]); T("Suggest it when I join a game", text, 16.5f, White, 1462, 880, 2, 310); Toggle("crew hint", hint, 1478, 866, () => Set_("crew hint", hint ? "false" : "true")); }
        if (mod != null && (!have || CrewOld)) Solid("crew get", have ? "UPDATE" : "INSTALL", 1342, 857, 190, 46, 17, () => Do(new[] { mod }), !busy);
    }
    void CrewHostPage() {
        var s = Crew.Set; bool share = s.Share; const float top = 276;
        Box(267, top, 1286, 118, 16, Panel_, share ? Yellow : Edge, share ? 2 : 1.3f); T("Share with my guests", bold, 21, White, 290, top + 34); Toggle("crew share", share, 1478, top + 20, () => CrewSet(() => s.Share = !s.Share));
        T("Who gets in", text, 17.5f, share ? White : Grey, 290, top + 84); CrewTab("crew mode ask", "ASK ME FIRST", 420, top + 62, 180, s.Mode == "ask", share, () => CrewSet(() => s.Mode = "ask")); CrewTab("crew mode all", "EVERYBODY", 610, top + 62, 160, s.Mode == "all", share, () => CrewSet(() => s.Mode = "all"));
        T(!share ? "Off. Your guests see nothing of this." : s.Mode == "ask" ? "Each guest waits until you click ALLOW." : "Every guest with the mod can sync.", text, 16.5f, Grey, 794, top + 84, 0, 740);
        float y = top + 130; Box(267, y, 636, 132, 16, Panel_, Edge); T("WHAT THEY SEE", head, 19, White, 290, y + 26); T("Zones and rules always", text, 16, Grey, 880, y + 26, 2);
        T("My map picture", text, 18, White, 290, y + 64); Toggle("crew picture", s.Picture, 830, y + 50, () => CrewSet(() => s.Picture = !s.Picture)); T("Where players and vehicles are", text, 18, White, 290, y + 103); Toggle("crew dots", s.Dots, 830, y + 89, () => CrewSet(() => s.Dots = !s.Dots));
        Box(917, y, 636, 132, 16, Panel_, Edge); T("WHO CAN CHANGE ZONES", head, 19, White, 940, y + 26); CrewTab("crew zones nobody", "LOCKED", 940, y + 46, 150, s.Zones == "nobody", share, () => CrewSet(() => s.Zones = "nobody")); CrewTab("crew zones pick", "PEOPLE I PICK", 1100, y + 46, 200, s.Zones == "pick", share, () => CrewSet(() => s.Zones = "pick")); CrewTab("crew zones all", "EVERYBODY", 1310, y + 46, 170, s.Zones == "all", share, () => CrewSet(() => s.Zones = "all"));
        T(s.Zones == "nobody" ? "Only you change zones. Guests can look." : s.Zones == "pick" ? "Switch it on for each player below." : "Every synced guest can add, change and remove zones.", text, 16.5f, s.Zones == "all" ? Orange : Grey, 940, y + 111, 0, Crew.Was != null ? 370 : 600);
        if (Crew.Was != null) Hollow("crew back", "PUT MY ZONES BACK", 1322, y + 92, 210, 44, 14.5f, () => Ask("Put your zones back?", Lang.Fill("The zones of {0} go back to how they were before guests changed them. What you changed there since then goes too.", Crew.Was.Site), "PUT BACK", () => Safe(() => { Crew.PutBack(); Say("Your zones are back"); Look(true); })));
        y += 144; float tall = 824 - y; Box(267, y, 1286, tall, 16, Panel_, Edge); T("YOUR GUESTS", head, 19, White, 290, y + 26); var l = Crew.Guests(game).OrderBy(x => x.Name).ThenBy(x => x.Steam).Take(7).ToList();
        if (l.Count == 0) { T(game == null ? "Nobody is here. Start Dirt Town and host a game." : "Nobody has joined your game yet.", text, 18, Grey, 910, y + tall / 2, 1); return; }
        T("Crew Sync", bold, 15, Grey, 820, y + 26); T("Changes zones", bold, 15, Grey, 1400, y + 26, 1); if (Wages.Set.On) T("Wants pay", bold, 15, Grey, 1275, y + 26, 1); float row = Math.Min(38, (tall - 46) / 7);
        for (int i = 0; i < l.Count; i++) {
            var p = l[i]; float a = y + 46 + row * i + row / 2; string steam = p.Steam, name = p.Name; if (i > 0) Rule(288, a - row / 2, 1532, a - row / 2, Edge); var one = Crew.Of(steam); bool yes = p.State == "yes";
            Dot(296, a, !share ? Grey : p.On && yes ? Green : p.On && p.State == "wait" ? Yellow : Grey); N(name, bold, 18, White, 314, a, 480); T(!share ? "Off" : !p.On ? "Not synced" : yes ? "Sees your map" : p.State == "wait" ? "Wants in" : "Stopped", text, 17, p.On && p.State == "wait" ? Yellow : Grey, 820, a);
            if (!yes) Solid("crew yes " + steam, "ALLOW", 1010, a - 15, 110, 30, 14, () => CrewSet(() => { var q = Crew.Of(steam, true); q.Name = name; q.Allow = true; q.Stop = false; }), share); if (yes || p.State == "wait") Hollow("crew no " + steam, yes ? "STOP" : "NO", 1130, a - 15, 90, 30, 14, () => CrewSet(() => { var q = Crew.Of(steam, true); q.Name = name; q.Stop = true; q.Allow = false; }), share);
            if (s.Zones == "pick") Toggle("crew edit " + steam, one != null && one.Edit, 1374, a - 13, () => CrewSet(() => { var q = Crew.Of(steam, true); q.Name = name; q.Edit = !q.Edit; })); else T(s.Zones == "all" ? "Yes" : "No", text, 17, Grey, 1400, a, 1);
            if (Wages.Set.On) { var w = Wages.LineOf(steam); bool want = w != null && w.Wish; T(want ? "Yes" : "No", text, 17, want ? Green : Grey, 1275, a, 1); }
        }
    }
    void CrewTab(string id, string t, float x, float y, float w, bool on, bool can, Action a) { if (can) Tab(id, t, x, y, w, 44, on, a); else { Box(x, y + 3, w, 38, 8, Panel_, Edge); T(t, head, 15, on ? White : Grey, x + w / 2, y + 22, 1, w - 14); Explain(id, x, y, w, 44); } }
    void CrewGuestPage() {
        const float top = 276; bool on = Crew.Synced; Box(267, top, 1286, 118, 16, Panel_, on ? Green : Yellow, 2); Dot(296, top + 34, on ? Green : Crew.Join ? Yellow : Grey); T(on ? "Synced with the host" : Crew.Join ? "Not there yet" : "Not synced", bold, 22, White, 314, top + 34); Words(CrewWhy(), text, 17, Grey, 314, top + 54, Crew.Join ? 780 : 700);
        if (Crew.Join) Hollow("crew leave", "UNSYNC", 1130, top + 32, 190, 54, 18, CrewLeave); else Solid("crew sync", "SYNC WITH THE HOST", 1050, top + 32, 270, 54, 18, CrewJoin, Crew.Alive); Hollow("crew map", "OPEN MAP", 1340, top + 32, 190, 54, 18, () => { Go("zones"); if (!gmOpen) Safe(GridOpen); }, Crew.Alive);
        float y = top + 130, tall = 824 - y; if (on) { y = WagePanel(y); tall = 824 - y; } if (!on) { Box(267, y, 1286, tall, 16, Panel_, Edge); T("The rules of this site show up here once you are synced.", text, 19, Grey, 910, y + tall / 2, 1); return; }
        var r = Crew.Site.Rules; Box(267, y, 636, tall, 16, Panel_, Edge); T("RULES ON THIS SITE", head, 20, White, 290, y + 28); N(Crew.Site.Site, bold, 17, Yellow, 640, y + 28, 245); float a = y + 66; Action<string, Color> say = (t, c) => { Dot(296, a, c); T(t, text, 18.5f, White, 314, a, 0, 570); a += 34; };
        if (r.Locked) say("Lockdown: guests cannot spawn vehicles right now", Red); say(r.Each > 0 ? Lang.Fill(r.Each == 1 ? "You can have {0} vehicle" : "You can have {0} vehicles", r.Each) : "No limit on your vehicles", r.Each > 0 ? Yellow : Green); if (r.Site > 0) say(Lang.Fill("The whole site holds {0} vehicles", r.Site), Yellow); if (r.Modded > 0) say(Lang.Fill("Modded vehicles on the site: {0}", r.Modded), Yellow);
        if (r.Q != "") say(Lang.Fill("Q brings: {0}", r.Q), Green); if (r.Known > 0) say(Lang.Fill("{0} of {1} vehicles are allowed", r.Allowed, r.Known), r.Allowed < r.Known ? Yellow : Green); var shut = Crew.Site.Zones.Where(z => z.On && !z.Free && !z.Light).ToList(); var light = Crew.Site.Zones.Where(z => z.On && z.Light).ToList();
        if (shut.Count > 0) say(Lang.Fill("No spawning in: {0}", string.Join(", ", shut.Select(z => z.Name).ToArray())), Red); if (light.Count > 0) say(Lang.Fill("Light vehicles only in: {0}", string.Join(", ", light.Select(z => z.Name).ToArray())), Orange); say(Crew.MayEdit ? "You may change the zones on the map" : "Zones are locked by the host", Crew.MayEdit ? Green : Grey);
        Box(917, y, 636, tall, 16, Panel_, Edge); T("VEHICLES WITH RULES", head, 20, White, 940, y + 28); var rows = r.Most.Select(m => new[] { m.Key, m.Value == 0 ? Lang.Of("None") : Lang.Fill("{0} at most", m.Value) }).Concat(r.Blocked.Select(b => new[] { b, Lang.Of("Not allowed") })).ToList(); int most = (int)((tall - 60) / 30);
        if (rows.Count == 0) T("Every vehicle may be used.", text, 18, Grey, 940, y + 70); for (int i = 0; i < rows.Count && i < most; i++) { float b = y + 66 + i * 30; if (i == most - 1 && rows.Count > most) { T(Lang.Fill("and {0} more", rows.Count - i), text, 17, Grey, 940, b); break; } N(rows[i][0], text, 17, White, 940, b, 420); T(rows[i][1], bold, 16, Yellow, 1530, b, 2); }
    }
}
