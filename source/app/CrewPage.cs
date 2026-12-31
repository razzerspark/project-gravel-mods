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
        Words(CrewWhy(), text, 18, White, x + 30, y + 62, w - 60); if (Core.Installed(Crew.ModId) == "") Solid("crew page", "SET IT UP FOR ME", x + 170, y + 130, 300, 44, 17, () => CrewOpen(false)); else if (!Crew.Join) Solid("crew sync", "SHOW ME THE HOST'S MAP", x + 170, y + 130, 300, 44, 17, CrewJoin, Crew.Alive); else Hollow("crew leave", "LEAVE CREW", x + 220, y + 130, 200, 44, 17, CrewLeave);
    }
    void CrewJoin() { Crew.Join = true; Look(true); }
    void CrewLeave() { Crew.Join = false; hintDone = true; Look(true); }
    static string CrewWhy() {
        if (Core.Installed(Crew.ModId) == "") return "Install the Crew Sync mod to see the host's map, zones and rules.";
        if (Crew.Role != "guest") return "Join somebody's game first.";
        if (!Crew.Join) return "Not synced. The host has to allow Crew Sync before you see their map, zones and rules.";
        switch (Crew.Link) {
            case "synced": return "Synced. You see what the host sees. Your own zones and settings are untouched.";
            case "waiting": return "Waiting for the host to let you in. They have to click LET THEM IN.";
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
        bool host = Side != "play"; Title(host ? "PLAYERS" : "GET PAID", 1138); SideSwitch(1148, 175);
        if (host) CrewHostPage(); else CrewGuestPage(231);
    }
    // the one switch between the two halves of the app, on Home and on Crew and pay
    void SideSwitch(float x, float y) { Tab("side play", "I'M PLAYING", x, y, 200, 46, Plays, () => SetSide("play")); Tab("side host", "I'M HOSTING", x + 205, y, 200, 46, !Plays, () => SetSide("host")); }
    void CrewMod(bool host) {                             // the mod it needs, in one line
        bool have = Core.Installed(Crew.ModId) != "", runs = have && Crew.Alive, old = CrewOld; var mod = Core.Find(Crew.ModId); if (!host && (!have || old)) return; Box(267, 880, 1286, 44, 12, Panel_, !have || old ? Yellow : Edge); Dot(290, 902, !have || old || running && !runs ? Orange : runs ? Green : Grey);
        N(!have ? "Crew Sync mod: not installed. Host and players both need it." : old ? "Crew Sync mod: there is a newer one." : !running ? "Crew Sync mod: installed. It starts with the game." : runs ? "Crew Sync mod: running. Nobody sees anybody's internet address." : "Crew Sync mod: installed, but it does not answer. Restart Dirt Town.", text, 16, have && running && !runs ? Orange : Grey, 306, 902, 640);
        if (!host) { string by = Core.On(Core.Set["crew hint"]) ? Core.Set["join by itself"] : "no"; T("When I join a game", text, 16, White, 1112, 902, 2, 180); JoinTab("ASK ME", "", 1122, 100, by); JoinTab("PAY ME", "pay", 1226, 100, by); JoinTab("JUST THE MAP", "map", 1330, 130, by); JoinTab("NO", "no", 1464, 72, by); }
        if (mod != null && (!have || old)) Solid("crew get", old ? "UPDATE" : "INSTALL", 1352, 879, 190, 46, 15, () => Do(new[] { mod }), !busy);
    }
    void JoinTab(string t, string to, float x, float w, string now) { bool on = now == to; string id = "join " + (to == "" ? "ask" : to); Box(x, 887, w, 30, 7, on ? Yellow : Hot(id) ? Faint : Dark, on ? (Color?)null : Edge); T(t, head, 13, on ? Dark : White, x + w / 2, 902.5f, 1, w - 12); Spot_(id, x, 884, w, 36, () => { Core.Set["crew hint"] = "true"; Set_("join by itself", to); hintDone = to == "no"; }); }

    // ---- the host
    void CrewHostPage() {
        var s = Crew.Set; bool share = s.Share; float y = 231; CrewMod(true);
        // who may see it
        Box(267, y, 1286, 74, 14, Panel_, share ? Yellow : Edge, share ? 2 : 1.3f); T("SHARE MY MAP", head, 19, White, 290, y + 26, 0, 330); T(share ? "They see your map, zones and rules on their own screen." : "Off. Nobody sees it.", text, 16, Grey, 290, y + 52, 0, 440); Toggle("crew share", share, 1478, y + 23, () => CrewSet(() => s.Share = !s.Share));
        T("Who gets in", text, 17, share ? White : Grey, 905, y + 37, 2, 160); CrewTab("crew mode ask", "ASK ME FIRST", 925, y + 15, 180, s.Mode == "ask", share, () => CrewSet(() => s.Mode = "ask")); CrewTab("crew mode all", "EVERYBODY", 1115, y + 15, 160, s.Mode == "all", share, () => CrewSet(() => s.Mode = "all"));
        HostPay(315); HostCrew(441, 341, 7);
        // what they see and may change
        y = 792; const float low = 78; Box(267, y, 638, low, 14, Panel_, Edge); T("WHAT THEY SEE", head, 17, White, 290, y + 22, 0, 300); T("Zones and rules always", text, 15.5f, Grey, 882, y + 22, 2, 300);
        T("Map picture", text, 17, White, 290, y + 54, 0, 180); Toggle2("crew picture", s.Picture, 482, y + 54, () => CrewSet(() => s.Picture = !s.Picture)); T("Players and vehicles", text, 17, White, 580, y + 54, 0, 240); Toggle2("crew dots", s.Dots, 836, y + 54, () => CrewSet(() => s.Dots = !s.Dots));
        Box(915, y, 638, low, 14, Panel_, Edge); T("WHO CAN CHANGE ZONES", head, 17, White, 938, y + 22, 0, 330); if (Crew.Was != null) Link("crew back", "Put my zones back", 15.5f, 1378, y + 22, () => Ask("Put your zones back?", Lang.Fill("The zones of {0} go back to how they were before guests changed them. What you changed there since then goes too.", Crew.Was.Site), "PUT BACK", () => Safe(() => { Crew.PutBack(); Say("Your zones are back"); Look(true); })));
        CrewTab("crew zones nobody", "ONLY ME", 938, y + 33, 150, s.Zones == "nobody", share, () => CrewSet(() => s.Zones = "nobody")); CrewTab("crew zones pick", "PEOPLE I PICK", 1098, y + 33, 200, s.Zones == "pick", share, () => CrewSet(() => s.Zones = "pick")); CrewTab("crew zones all", "EVERYBODY", 1308, y + 33, 170, s.Zones == "all", share, () => CrewSet(() => s.Zones = "all"));
    }
    // ---- the host's two most used parts: on Home, and on Players and pay
    void HostPay(float y) {
        var w = Wages.Set; Box(267, y, 1286, 116, 14, Panel_, w.On ? Yellow : Edge, w.On ? 2 : 1.3f); T("PAY MY PLAYERS", head, 19, White, 290, y + 26, 0, 330); Toggle("crew pays", w.On, 1478, y + 13, PaySwitch); Hollow("crew more", "MORE OPTIONS", 1270, y + 5, 180, 42, 14.5f, () => Go("jobs"));
        if (!w.On) { T("Give your players a wage in the game. Your own money stays as it is.", text, 17.5f, White, 290, y + 60, 0, 1200); T("They need this app too, and they have to say yes.", text, 16, Grey, 290, y + 90, 0, 1200); }
        else {
            float x = T("Everybody gets", text, 17, White, 560, y + 26, 0, 170) + 14; Chooser("crew much", Wages.Dollars(w.Much), w.Much, Wages.Sums, x, y + 26, 108, n => PaySet(() => w.Much = n), AskMuch); x = T("every", text, 17, White, x + 218, y + 26, 0, 60) + 14; Chooser("crew every", Mins(w.Minutes), w.Minutes, Wages.Every, x, y + 26, 108, n => PaySet(() => w.Minutes = n), null);
            Rule(290, y + 53, 1530, y + 53, Edge); PayCheck(y + 84);
        }
    }
    void HostCrew(float y, float tall, int most) {
        var s = Crew.Set; var w = Wages.Set; bool share = s.Share; Box(267, y, 1286, tall, 14, Panel_, Edge); T("PLAYERS IN YOUR GAME", head, 19, White, 290, y + 25, 0, 300); var l = Crew.Guests(game).OrderBy(x => x.State == "wait" && x.On ? 0 : 1).ThenBy(x => x.Name).ThenBy(x => x.Steam).Take(most).ToList();
        if (l.Count == 0) { T(game == null ? "Nobody is here. Start Dirt Town and host a game." : "Nobody has joined your game yet.", text, 18, Grey, 910, y + 122, 1); T("To play with you they need nothing. To get paid or see your map, they need this app.", text, 16.5f, Grey, 910, y + 154, 1, 1000); Hollow("crew link", "COPY THE LINK FOR A FRIEND", 770, y + 180, 280, 46, 14.5f, CopyRepo); jobFor = ""; }
        else {
            bool pay = w.On, pick = s.Zones == "pick"; if (pay) { T("Job", bold, 15, Grey, 780, y + 25); T("Pay", bold, 15, Grey, 966, y + 25); } if (pick) T("Zones", bold, 15, Grey, 1329, y + 25, 1, 90); const float row = 41; float open = -1;
            for (int i = 0; i < l.Count; i++) {
                var p = l[i]; float a = y + 46 + row * i + row / 2; string steam = p.Steam, name = p.Name; Rule(288, a - row / 2, 1532, a - row / 2, Edge); var one = Crew.Of(steam); bool yes = p.State == "yes", wants = p.On && p.State == "wait", out_ = p.State == "no"; if (jobFor == steam) open = a;
                Dot(296, a, share && p.On && yes ? Green : wants ? Yellow : Grey); N(name, bold, 17.5f, White, 314, a, 208);
                T(wants ? "Wants to join in" : out_ ? "You said no" : p.On && yes && share ? "Sees your map" : share ? "Not in the app yet" : "Plays with you", text, 16, wants ? Yellow : Grey, 530, a, 0, wants || out_ || p.On && yes && share ? 118 : 230);
                if (share && (wants || out_)) Solid("crew yes " + steam, "LET IN", 652, a - 23, 104, 46, 14, () => CrewLet(steam, name, true)); else if (share && p.On && yes) Hollow("crew no " + steam, "HIDE MAP", 652, a - 23, 104, 46, 13.5f, () => CrewLet(steam, name, false));
                if (pay) { JobBox(steam, 780, a, 170); CrewPayOf(steam, name, p, 966, a, pick ? 300 : 400); }
                if (pick) Toggle2("crew edit " + steam, one != null && one.Edit, 1308, a, () => CrewSet(() => { var q = Crew.Of(steam, true); q.Name = name; q.Edit = !q.Edit; }));
                Mine("person " + steam, steam, 1395, a);
            }
            if (jobFor != "") { if (open < 0) jobFor = ""; else JobList(jobFor, 780, open, 212, y + 45, 924); }
        }
    }
    void CrewLet(string steam, string name, bool yes) { CrewSet(() => { var q = Crew.Of(steam, true); q.Name = name; q.Allow = yes; q.Stop = !yes; }); }
    void CrewPayOf(string steam, string name, Crew.Guest p, float x, float y, float room) {      // in a few words: is this one being paid, and if not, what is missing
        var l = Wages.LineOf(steam); int much = Wages.MuchOf(steam); bool want = l != null && l.Wish; string t; Color c = Grey;
        if (much == 0) t = "Not paid"; else if (!p.On) t = "Has to click YES, PAY ME in their app"; else if (p.State != "yes") t = p.State == "no" ? "You said no" : "Let them in first"; else if (l == null || !l.Can) t = "Has to update Crew Sync"; else if (!want) t = "Has to click YES, PAY ME in their app"; else if (!Wages.Ready) { t = "Said yes. Waits for you"; c = Orange; } else if (Wages.Note_(steam) != "") { t = Wages.Note_(steam); c = Orange; } else if (Wages.Paused(steam)) { t = "On a break"; c = Orange; } else { t = Lang.Fill("{0} in {1}", Wages.Dollars(much), Lang.Of(For_(Wages.Next(steam)))); c = Green; }
        T(t, want ? bold : text, 16.5f, c, x, y, 0, room);
    }
    // on: said once more what it is, and sharing goes on with it, as pay needs it
    void PaySwitch() {
        var w = Wages.Set; if (w.On) { PaySet(() => w.On = false); return; } Action go = () => PaySet(() => { w.On = true; if (!Crew.Set.Share) { Crew.Set.Share = true; Crew.Save(); } });
        Ask("This is for role play", "It is a wage for doing a job, not a money glitch. Your own money stays as it is. Please do not use it to boost numbers: that ruins the experience. Some players like to earn it all themselves, so it is always their choice.", "SWITCH IT ON", go);
    }
    void PayCheck(float y) {                              // the one question a host has to answer, or what is missing, in one line
        var s = Wages.Set; bool sure = s.Checked != "" && s.Checked == Wages.Version(); var bad = PayTrouble();
        if (bad != null) { bool idle = bad[1] == "" && Wages.Purse == null && !(Crew.Alive && game != null && game.State != "guest"); if (!idle) Dot(296, y, Orange); T(idle ? sure ? "Ready. Pay starts by itself when you host." : "Host a game, then answer one question here. That is all." : bad[0], text, 17.5f, idle ? White : Orange, idle ? 290 : 314, y, 0, 940); if (bad[1] != "" && bad[2] != "crew") Solid("crew fix", bad[1], 1290, y - 23, 240, 46, 15, () => Go(bad[2])); return; }
        if (!sure) { float x = T(Lang.Fill("Do you have {0} in the game right now?", Wages.Dollars(Wages.Purse.Value)), bold, 19, White, 290, y, 0, 690); T("Asked only once.", text, 16, Grey, x + 20, y, 0, 1000 - x); Solid("crew right", "YES", 1040, y - 24, 150, 48, 17, () => PaySet(() => s.Checked = Wages.Version())); Hollow("crew wrong", "NO, IT IS WRONG", 1205, y - 24, 230, 48, 15, PayWrong); return; }
        int n = game.Players.Count(p => { var l = Wages.LineOf(p.Steam); return p.Place != 0 && l != null && l.Can && l.Wish && Wages.MuchOf(p.Steam) > 0; }); Dot(296, y, Green); T(n == 0 ? "All set. Whoever says yes gets paid by itself." : n == 1 ? "All set. 1 player is being paid." : Lang.Fill("All set. {0} players are being paid.", n), bold, 17.5f, Green, 314, y, 0, 800); T(s.Real ? "It comes out of your own money." : "Your own money stays as it is.", text, 16, s.Real ? Orange : Grey, 1530, y, 2, 400);
    }
    void PayWrong() { PaySet(() => { Wages.Set.On = false; Wages.Set.Checked = ""; Ask("Then pay stays off", "Your money was not touched. Please make a report, so that this can be fixed.", "MAKE A REPORT", OpenReport); }); }
    void CopyRepo() { try { System.Windows.Forms.Clipboard.SetText(RepoLink); Say("The link is copied. Paste it to your friend."); } catch { Say("The link could not be copied. Try again."); } }
    void CrewTab(string id, string t, float x, float y, float w, bool on, bool can, Action a) { if (can) Tab(id, t, x, y, w, 44, on, a); else { Box(x, y + 3, w, 38, 8, Panel_, Edge); T(t, head, 15, on ? White : Grey, x + w / 2, y + 22, 1, w - 14); Explain(id, x, y, w, 44); } }
    // ---- a guest: one card, and in it always the one next step
    void CrewYes() { SayYes(); Look(true); }
    void SayYes() { Wages.Yes = Crew.Join = wageAsked = true; hintDone = false; }      // one click for all of it: sync with the host, and be paid
    void CrewNo() { SayNo(); Look(true); }
    void SayNo() { Wages.Yes = false; wageAsked = true; }
    bool wageAsked;                                       // yes or no was said in this game: the box does not ask again
    const string RolePlay = "It is a wage for role play, not a cheat for more money. It stays in your game for good, so only say yes if you want it. You can stop any time.";
    void CrewGuestPage(float y) {
        const float x = 267, w = 1286, h = 252, left = 300; CrewMod(false); bool have = Core.Installed(Crew.ModId) != "", old = CrewOld, guest = Crew.Role == "guest", alive = guest && Crew.Alive, synced = Crew.Synced, yes = Wages.Yes && Crew.Join; var o = synced ? Wages.Now() : null; bool paid = o != null && yes;
        Box(x, y, w, h, 18, Panel_, paid && !o.Paused ? Green : Yellow, 2.4f);
        if (paid) CrewPaid(o, x, y, w, h);
        else {
            string[] step = { "Set it up", "Join a game", "Say yes", "The host lets you in" }; int at = !have || old ? 0 : !alive ? 1 : !yes ? synced || Crew.Join ? 4 : 2 : !synced ? 3 : 4;
            if (at < 4) for (int i = 0; i < 4; i++) { float sx = left + i * 312; bool done = i < at, now = i == at; Box(sx, y + 20, 34, 34, 0, now ? Yellow : Dark, done ? Green : now ? Yellow : Edge, 2); if (done) using (var p = new Pen(Green, 3.2f)) { var was = g.Fix(sx + 17, y + 37); g.DrawLines(p, new[] { new PointF(sx + 9, y + 37), new PointF(sx + 15, y + 43), new PointF(sx + 26, y + 30) }); g.Transform = was; } else T((i + 1).ToString(), bold, 18, now ? Dark : Grey, sx + 17, y + 37, 1); T(step[i], now ? bold : text, 17, done ? Green : now ? White : Grey, sx + 46, y + 37, 0, 250); }
            string big, say; float t = at < 4 ? y + 92 : y + 54, b = y + h - 72;
            if (!have) { big = "Get paid while you play"; say = running ? "Close Dirt Town first, then click this. It is free." : "The host of the game can pay you in-game money. It is free, and this is all you need."; Solid("crew start", "SET IT UP FOR ME", left, b, 320, 56, 20, CrewGet, !busy && !running); }
            else if (old) { big = "Crew Sync needs an update"; say = "One click, then start Dirt Town again."; var m = Core.Find(Crew.ModId); Solid("crew start", "UPDATE CREW SYNC", left, b, 320, 56, 20, () => Do(new[] { m }), !busy && m != null); }
            else if (!guest) { big = "Now join your friend's game"; say = "Join it in Dirt Town as always. This page sees it by itself."; if (!running) Solid("crew start", "LAUNCH DIRT TOWN", left, b, 320, 56, 20, Launch, !busy && Core.Game != ""); }
            else if (!alive) { big = "Restart Dirt Town once"; say = "Crew Sync starts together with the game. After that, join again."; }
            else if (!Crew.Join) { big = "Do you want to get paid?"; say = RolePlay; Solid("crew start", "YES, PAY ME", left, b, 300, 56, 21, CrewYes); Hollow("crew sync", "JUST SHOW ME THE MAP", left + 320, b, 300, 56, 16, CrewJoin); T("Both ask the host to let you in.", text, 16, Grey, left + 644, b + 28, 0, 560); }
            else if (!synced) { bool wait = Crew.Link == "waiting", look = Crew.Link == "searching" || Crew.Link == "" || Crew.Link == "synced"; big = wait ? "Nearly there. The host has to let you in" : look ? "Looking for the host" : "The host is not ready yet"; say = wait ? "Tell them: click LET THEM IN, in their app." : look ? "This takes a few seconds." : CrewWhy(); Hollow("crew leave", "CANCEL", left, b, 200, 56, 17, CrewLeave); if (yes) T("You said yes to pay. It starts by itself.", text, 17, Green, left + 224, b + 28, 0, 700); }
            else if (!Wages.ModPays || !Wages.HostCan) { big = "No pay here yet"; say = !Wages.ModPays ? "Your Crew Sync is too old for pay. Update it on the Mods page." : "The host needs the newest Crew Sync before they can pay you."; }
            else if (Wages.Purse == null) { big = "No pay here yet"; say = "Your money in the game was not found, so you cannot be paid."; }
            else if (yes) { big = "You said yes. Now the host has to start it"; say = "Tell them: on Home, switch on PAY MY PLAYERS. It then starts by itself."; Hollow("wage no", "NO PAY FOR ME", left, b, 240, 56, 16, CrewNo); }
            else if (o == null) { big = "The host does not pay right now"; say = "You can play here just the same. Want it if they start?"; Solid("wage yes", "YES, IF THEY START", left, b, 300, 56, 18, CrewYes); }
            else { big = Lang.Fill("{0} pays {1} every {2}. Do you want it?", o.Host, Wages.Dollars(o.Much), Lang.Of(Mins(o.Minutes))); say = RolePlay; Solid("wage yes", "YES, PAY ME", left, b, 300, 56, 21, CrewYes); if (!wageAsked) Hollow("wage no", "NO THANKS", left + 320, b, 200, 56, 17, CrewNo); else T("You said no. You can still change your mind.", text, 16.5f, Grey, left + 324, b + 28, 0, 600); }
            T(big, bold, 29, White, left, t, 0, w - 66); Words(say, text, 18, White, left, t + 24, w - 66);
        }
        // below: the site, or what one gets
        float d = y + h + 10; bool line = have && !old; if (!synced) { CrewGets(d, line ? 870 : 924); return; }
        Box(267, d, 1286, 54, 14, Panel_, Edge); Dot(296, d + 27, Green); T("You see the host's map, zones and rules", bold, 18, White, 314, d + 27, 0, 660); Solid("crew map", "OPEN MAP", 1130, d + 4, 190, 46, 16, () => { Go("zones"); if (!gmOpen) Safe(GridOpen); }, Crew.Alive); Hollow("crew leave", "LEAVE CREW", 1340, d + 4, 190, 46, 16, CrewLeave);
        CrewRulesHere(d + 64, 870 - d - 64);
    }
    // ---- Home for a host: what one does while hosting, and nothing else. The old Dashboard is one click away, for whoever likes it all at once
    bool FullHome { get { return Side == "host" && Core.On(Core.Set["full home"]); } }
    void HomeHost() {
        Title("HOME", 928); PointlessButton(938, 199, 200); SideSwitch(1148, 175); LaunchButton("home go", 267, 231, 422, 48, 19, true); bool dash = Core.Installed(Dash.ModId) != "", tools = Core.Installed("host_tools") != "", crew = Core.Installed(Crew.ModId) != "", live = game != null && game.State == "hosting";
        Big("home dash", "nav_dash", "LIVE DASH", dash ? "Phone, iPad or this PC" : "Not installed", 699, 231, Grey, Edge, () => { if (dash) DashWhere(); else Go("dash"); }); int zones = Places.All.Count(p => p.On && p.Site == Core.SiteName()); Big("home map", "pin", "MAP", zones == 0 ? "No zones yet" : zones == 1 ? "1 zone" : zones + " zones", 1131, 231, Grey, Edge, () => { Go("zones"); if (!gmOpen) Safe(GridOpen); });
        if (!tools || !crew) {
            Box(267, 289, 1286, 252, 18, Panel_, Yellow, 2.4f); T("Host in two clicks", bold, 29, White, 300, 343); Words(running ? "Close Dirt Town first, then click this. It is free." : "This gets the mods a host needs: tools, map, pay, vehicle list and Live Dash. It is free, and you can take each one out again.", text, 18, White, 300, 367, 1220);
            Solid("home setup", "SET IT UP FOR ME", 300, 469, 320, 56, 20, HostGet, !busy && !running); T("Your friends need nothing to play with you.", text, 16.5f, Grey, 644, 497, 0, 860);
        } else { HostPay(289); HostCrew(415, 326, 6); }
        // what one does next, each with a word on what it is
        int idle = live ? game.Machines.Count(Lies) : 0, guests = live ? game.Players.Count(p => p.Place != 0) : 0; float y = tools && crew ? 751 : 551; string[][] l = {
            new[] { "tile say", "nav_discord", "MESSAGE", guests == 0 ? "When somebody is here" : "To everybody's screen" }, new[] { "tile cars", "truck", "VEHICLES", !live ? "See what is out" : idle > 0 ? idle == 1 ? "1 has rolled over" : idle + " have rolled over" : game.Machines.Count + " out right now" }, new[] { "tile clean", "nav_backups", "TIDY UP", "Send back unused ones" },
            new[] { "tile zone", "pin", "NEW ZONE", live ? "Right where you stand" : "While you host" }, new[] { "tile rules", "nav_presets", "RULES", "Limits and what is allowed" }, new[] { "tile mods", "nav_mods", "MODS", Core.Old().Count > 0 ? "Updates are ready" : "Everything is fine" } };
        Action[] go = { () => Write(-1, ""), () => Go("fleet"), () => Go("cleanup"), NewZone, () => Go("rules"), () => Go("mods") }; bool[] can = { guests > 0 && !Older("1.5"), true, true, live && !Older("1.3"), true, true }; const float w = 206; float h = 132;
        for (int i = 0; i < 6; i++) { float x = 267 + i * (w + 10); bool hot = can[i] && Hot(l[i][0]), warn = i == 1 && idle > 0 || i == 5 && Core.Old().Count > 0; Box(x, y, w, h, 14, hot ? Faint : Panel_, hot ? Yellow : warn ? Orange : Edge, hot || warn ? 2 : 1.4f); Sign(l[i][1], x + 34, y + 36, i == 1 ? 36 : 27, can[i] ? Yellow : Grey); T(l[i][2], head, 17.5f, can[i] ? White : Grey, x + 18, y + 80, 0, w - 34); T(l[i][3], text, 15, warn ? Orange : Grey, x + 18, y + 106, 0, w - 34); if (can[i]) Spot_(l[i][0], x, y, w, h, go[i]); }
        Link("home full", "Show the full dashboard", 16, 275, y + h + 22, () => Set_("full home", "true"));
    }
    void HostGet() { var l = new[] { "host_tools", Crew.ModId, Dash.ModId, "vehicle_whitelist", "blocked_attempts_log" }.Select(Core.Find).Where(m => m != null && (Core.Installed(m.Id) == "" || Core.Outdated(m))).ToList(); if (l.Count == 0 || Core.Game == "") { Go("mods"); return; } Do(l, () => Say("Done. Now start Dirt Town and host a game.")); }
    // Home for somebody who plays with friends: all they need, on the first page
    void HomePlay() {
        Title("HOME", 928); PointlessButton(938, 199, 200); SideSwitch(1148, 175); LaunchButton("home go", 267, 231, 422, 48, 19, true); bool dash = Core.Installed(Dash.ModId) != "";
        Big("home dash", "nav_dash", "LIVE DASH", dash ? "Phone, iPad or this PC" : "Not installed", 699, 231, Grey, Edge, () => { if (dash) DashWhere(); else Go("dash"); });
        Big("home map", "pin", "MAP", Crew.Synced ? "The host's map, live" : Crew.Role == "guest" ? "Only your own spot" : "Join a game first", 1131, 231, Crew.Synced ? Green : Grey, Crew.Synced ? Green : Edge, () => { Go("zones"); if (Crew.Role == "guest" && !gmOpen) Safe(GridOpen); });
        CrewGuestPage(289);
    }
    // the very first start: one question, and the app is half as big for whoever only plays
    void HomeFirst() {
        Title("WELCOME", 1553); T("What do you want to do? You can change it on Home at any time.", text, 20, White, 267, 248); string[][] l = { new[] { "I PLAY WITH FRIENDS", "Join a friend's game. Get paid, see their map, and have a dashboard on your phone.", "I'M PLAYING" }, new[] { "I HOST GAMES", "Your own game, your rules. Zones, limits, players, and a wage for your crew.", "I'M HOSTING" } };
        for (int i = 0; i < 2; i++) { float x = 267 + i * 648; string id = i == 0 ? "first play" : "first host"; bool hot = Hot(id); int n = i; Box(x, 290, 638, 470, 24, hot ? Faint : Panel_, hot ? Yellow : Edge, 2.4f); Box(x + 40, 334, 110, 110, 18, Dark, Edge); if (i == 0) T("$", bold, 62, Yellow, x + 95, 389, 1); else Icon_("nav_people", x + 95, 389, 60, Yellow); T(l[i][0], head, 34, White, x + 40, 494, 0, 560); Words(l[i][1], text, 21, White, x + 40, 526, 556); Solid(id, l[i][2], x + 40, 660, 300, 60, 21, () => SetSide(n == 0 ? "play" : "host")); }
    }
    void CrewGet() { var m = Core.Find(Crew.ModId); if (m == null || Core.Game == "") { Go("mods"); return; } Do(new[] { m }, () => Say("Done. Now start Dirt Town and join your friend.")); }
    void CrewPaid(Wages.Offer o, float x, float y, float w, float h) {
        const float left = 300; bool stop = o.Paused; Color tone = stop ? Orange : Green; float bar = 860, part_ = Math.Max(0, Math.Min(1, 1 - o.Next / (float)Math.Max(60, o.Minutes * 60)));
        T(stop ? "YOU ARE ON A BREAK" : "YOU ARE GETTING PAID", head, 27, tone, left, y + 42, 0, 800); T(Lang.Fill("{0} pays you {1} every {2}.", o.Host, Wages.Dollars(o.Much), Lang.Of(Mins(o.Minutes))), bold, 20, White, left, y + 82, 0, 860); T(Lang.Fill("Your job: {0}", Lang.Of(o.Job)), text, 17.5f, White, left, y + 112, 0, 860);
        T(stop ? "Your pay goes on as soon as you move." : o.Next <= 5 ? "Payday! Any moment now." : Lang.Fill("Next pay in {0}", Lang.Of(For_(o.Next))), bold, 17.5f, stop ? Orange : White, left, y + 152, 0, 860); Box(left, y + 170, bar, 16, 0, Dark, Edge, 1); if (part_ > .012f) Box(left, y + 170, bar * part_, 16, 0, stop ? Orange : Yellow, null);
        T("It goes into your own money in the game. Keep this app open.", text, 16.5f, Grey, left, y + 216, 0, 860);
        Rule(1196, y + 24, 1196, y + h - 24, Edge); T("Earned so far", text, 17, Grey, 1374, y + 40, 1, 320); T(Wages.Dollars(Wages.Total(false)), bold, 42, Yellow, 1374, y + 82, 1, 320); T(Lang.Fill("Today: {0}", Wages.Dollars(Wages.Since(false, DateTime.Today))), text, 17, White, 1374, y + 120, 1, 320);
        Hollow("wage history", "PAY HISTORY", 1254, y + 144, 240, 44, 15, () => { payOut = false; Go("mypay"); }); Hollow("wage no", "STOP MY PAY", 1254, y + 192, 240, 44, 15, CrewNo);
    }
    void CrewGets(float y, float to) {                              // not synced: three reasons to do it
        float tall = to - y; const float w = 422; string[][] l = { new[] { "GET PAID", "In-game money from the host for playing. You choose, and you can stop any time." }, new[] { "SEE THE HOST'S MAP", "Their zones, and where everybody is. Live, also on your phone." }, new[] { "KNOW THE RULES", "How many vehicles you can have, and where you can spawn them." } }; string[] icon = { "", "pin", "nav_presets" };
        for (int i = 0; i < 3; i++) { float x = 267 + i * (w + 10); Box(x, y, w, tall, 16, Panel_, Edge); Box(x + 24, y + 26, 60, 60, 12, Dark, Edge); if (i == 0) T("$", bold, 34, Yellow, x + 54, y + 56, 1); else Sign(icon[i], x + 54, y + 56, 32, Yellow); T(l[i][0], head, 20, White, x + 24, y + 118, 0, w - 48); Words(l[i][1], text, 18, White, x + 24, y + 140, w - 48); }
        T("Your own zones, rules and settings stay as they are.", text, 16, Grey, 910, y + tall - 24, 1, 1200);
    }
    void CrewRulesHere(float y, float tall) {
        var r = Crew.Site.Rules; Box(267, y, 638, tall, 16, Panel_, Edge); T("RULES ON THIS SITE", head, 19, White, 290, y + 26, 0, 320); N(Crew.Site.Site, bold, 17, Yellow, 640, y + 26, 245); var said = new List<KeyValuePair<string, Color>>(); Action<string, Color> say = (t, c) => said.Add(new KeyValuePair<string, Color>(t, c));
        if (r.Locked) say("Lockdown: guests cannot spawn vehicles right now", Red); say(r.Each > 0 ? Lang.Fill(r.Each == 1 ? "You can have {0} vehicle" : "You can have {0} vehicles", r.Each) : "No limit on your vehicles", r.Each > 0 ? Yellow : Green); if (r.Site > 0) say(Lang.Fill("The whole site holds {0} vehicles", r.Site), Yellow); if (r.Modded > 0) say(Lang.Fill("Modded vehicles on the site: {0}", r.Modded), Yellow);
        if (r.Q != "") say(Lang.Fill("Q brings: {0}", r.Q), Green); if (r.Known > 0) say(Lang.Fill("{0} of {1} vehicles are allowed", r.Allowed, r.Known), r.Allowed < r.Known ? Yellow : Green); var shut = Crew.Site.Zones.Where(z => z.On && !z.Free && !z.Light).ToList(); var light = Crew.Site.Zones.Where(z => z.On && z.Light).ToList();
        if (shut.Count > 0) say(Lang.Fill("No spawning in: {0}", string.Join(", ", shut.Select(z => z.Name).ToArray())), Red); if (light.Count > 0) say(Lang.Fill("Light vehicles only in: {0}", string.Join(", ", light.Select(z => z.Name).ToArray())), Orange); say(Crew.MayEdit ? "You may change the zones on the map" : "Zones are locked by the host", Crew.MayEdit ? Green : Grey);
        float gap = Math.Min(33, (tall - 58) / Math.Max(1, said.Count)); for (int i = 0; i < said.Count; i++) { float a = y + 52 + gap * (i + .5f); Dot(296, a, said[i].Value); T(said[i].Key, text, Math.Min(18, gap * .62f), White, 314, a, 0, 570); }
        Box(915, y, 638, tall, 16, Panel_, Edge); T("VEHICLES WITH RULES", head, 19, White, 938, y + 26); var rows = r.Most.Select(m => new[] { m.Key, m.Value == 0 ? Lang.Of("None") : Lang.Fill("{0} at most", m.Value) }).Concat(r.Blocked.Select(b => new[] { b, Lang.Of("Not allowed") })).ToList(); int most = (int)((tall - 60) / 30);
        if (rows.Count == 0) T("Every vehicle may be used.", text, 18, Grey, 940, y + 70); for (int i = 0; i < rows.Count && i < most; i++) { float b = y + 66 + i * 30; if (i == most - 1 && rows.Count > most) { T(Lang.Fill("and {0} more", rows.Count - i), text, 17, Grey, 940, b); break; } N(rows[i][0], text, 17, White, 940, b, 420); T(rows[i][1], bold, 16, Yellow, 1530, b, 2); }
    }

#if TEST
    // the two halves of the app: which one opens, that every page is still in the menu, and that one yes is enough
    internal static void PressHalves(Core.LiveGame live, Action<string, bool> ok) {
        using (var w = new Window()) {
            Action<string, string, Core.LiveGame> at = (side, role, g_) => { Core.Set["side"] = side; Crew.Role = role; w.game = g_; w.sideNow = w.sideSaid = ""; }; string was = live.State;
            string[] all = { "crew", "people", "mypay", "say", "jobs", "groups", "strengths", "history", "events", "fleet", "vehicles", "limits", "cleanup", "pick", "live", "zones", "paint", "rules", "presets", "phone", "dash", "mods", "workshop", "settings", "backups", "versions", "card", "notes", "discordset" };
            at("host", "", null); var there = w.VisibleSections().SelectMany(s => s.Children.Where((c, i) => i % 2 == 0)).ToList(); ok("every page a host had is still in the menu, once", all.All(p => there.Count(t => t == p) == 1) && there.Count == all.Length); ok("a host's menu has eight parts", w.VisibleSections().Count() == 8);
            at("play", "", null); ok("a player's menu has six", w.Plays && w.VisibleSections().Count() == 6 && w.VisibleSections().SelectMany(s => s.Children).All(c => c != "rules" && c != "jobs" && c != "people"));
            live.State = "hosting"; at("play", "", live); ok("who hosts gets the host's half by itself", w.Side == "host"); at("host", "guest", null); ok("who joins gets the player's half by itself", w.Side == "play"); w.SetSide("host"); ok("a click on the other half counts, in a game too", w.Side == "host" && Core.Set["side"] == "host"); live.State = "alone"; at("play", "", live); ok("alone in your own game it stays as picked", w.Side == "play"); live.State = was;
            // what is said once can count for every game
            Action<string> joins = by => { Core.Set["join by itself"] = by; Core.Set["crew hint"] = "true"; Crew.Role = "guest"; Crew.Alive = true; Crew.Link = ""; Crew.Join = Wages.Yes = w.wageAsked = w.hintDone = false; w.HintLook(); };
            joins(""); ok("nobody is synced or paid without being asked", !Crew.Join && !Wages.Yes); joins("map"); ok("just the map: no yes to pay", Crew.Join && !Wages.Yes); joins("pay"); ok("pay me every time: no click at all", Crew.Join && Wages.Yes); w.CrewLeave(); Wages.Leave(); w.HintLook(); ok("whoever leaves is not pulled back in", !Crew.Join && !Wages.Yes); joins("no"); ok("no is no", !Crew.Join && !w.HintWanted);
            joins(""); w.SayYes(); ok("one click: synced, and yes to pay", Crew.Join && Wages.Yes); w.SayNo(); ok("pay can be stopped, the map stays", Crew.Join && !Wages.Yes); Crew.Join = Wages.Yes = false; Crew.Role = "";
            Wages.Set.On = Crew.Set.Share = false; w.ask = null; w.PaySwitch(); ok("pay is not switched on without the word about role play", !Wages.Set.On && w.ask != null); w.ask.Do(); w.ask = null; ok("switching pay on switches sharing on", Wages.Set.On && Crew.Set.Share); w.PaySwitch(); ok("and off again in one click", !Wages.Set.On && w.ask == null);
        }
    }
#endif
}
