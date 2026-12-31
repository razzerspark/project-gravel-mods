// Crew Sync finds its way to whoever could use it: a small box when you join somebody's game, and a question before anything is
// downloaded. The box is drawn inside this window. It is no Windows message and never takes the keyboard from the game. Made by razzerspark.
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Window {
    const double HintStays = 15, HintSlides = .8;
    DateTime hintAt; bool hintShown, hintDone; int hintAway; readonly Timer hintTick = new Timer { Interval = 30 };
    double HintAge { get { return (DateTime.UtcNow - hintAt).TotalSeconds; } }
    bool HintWanted { get { return Crew.Role == "guest" && !Crew.Join && !hintDone && Core.Set["join by itself"] != "no" && Core.On(Core.Set["crew hint"]) && page != "home"; } }      // on Home the same question is already there, big
    bool HintBox { get { return HintWanted && hintShown && page != "crew" && ask == null && HintAge < HintStays + HintSlides; } }
    // the host: somebody wants in. A guest: the host offers a wage. Both wait for an answer, on whatever page one is
    Crew.Guest HintGuest() { return !Crew.Set.Share || game == null || game.State != "hosting" ? null : Crew.Guests(game).FirstOrDefault(x => x.On && x.State == "wait"); }
    bool HintOffer { get { return Crew.Synced && !Wages.Yes && !wageAsked && Wages.ModPays && Wages.HostCan && Wages.Purse != null && Wages.Now() != null; } }
    // once a second. Each game asks once; a game is over when nobody has been a guest for ten seconds, or when another host is there
    string HintLook() {
        if (Crew.Link == "moved") hintShown = hintDone = wageAsked = false;
        hintAway = Crew.Role == "guest" ? 0 : hintAway + 1; if (hintAway > 10) hintShown = hintDone = wageAsked = false;
        if (Crew.Role == "guest" && Crew.Alive && !Crew.Join && !hintDone) { string by = Core.Set["join by itself"]; if (by == "pay" && Core.On(Core.Set["crew hint"])) { Crew.Join = Wages.Yes = wageAsked = true; } else if (by == "map" && Core.On(Core.Set["crew hint"])) Crew.Join = true; }      // they asked for it: no click at all the next time
        if (HintWanted && !hintShown) { hintShown = true; hintAt = DateTime.UtcNow; }
        if (HintBox && HintAge > HintStays - 1.1 && !hintTick.Enabled) { hintTick.Tick -= HintMove; hintTick.Tick += HintMove; hintTick.Start(); }
        var in_ = HintGuest(); return "|" + HintWanted + HintBox + HintOffer + (in_ == null ? "" : in_.Steam);
    }
    void HintMove(object sender, EventArgs e) { if (IsDisposed || !HintBox) hintTick.Stop(); if (!IsDisposed) Invalidate(); }
    void HintPaint() {
        if (page != "crew" && (page != "home" || FullHome || Plays) && ask == null) {
            const float bx = 1106, by = 98, bw = 440, bh = 118; var wants = HintGuest();
            if (wants != null) {
                Box(bx, by, bw, bh, 14, Panel_, Yellow, 2.4f); N(Lang.Fill("{0} wants to join your crew", wants.Name), bold, 18, White, bx + 20, by + 26, bw - 40); T(Wages.Set.On ? "They see your map, and can be paid." : "They see your map, zones and rules.", text, 16, Grey, bx + 20, by + 51, 0, bw - 40);
                Solid("let yes", "LET THEM IN", bx + 18, by + 68, 170, 36, 14.5f, () => { CrewLet(wants.Steam, wants.Name, true); Say(Lang.Fill("{0} is in", wants.Name)); }); Hollow("let no", "NO", bx + 198, by + 68, 80, 36, 14.5f, () => CrewLet(wants.Steam, wants.Name, false)); Hollow("let look", "LOOK", bx + 288, by + 68, 100, 36, 14.5f, () => Go("crew")); return;
            }
            if (HintOffer && page != "home") {
                var o = Wages.Now(); Box(bx, by, bw, bh, 14, Panel_, Yellow, 2.4f); N(Lang.Fill("{0} wants to pay you", o.Host), bold, 18, White, bx + 20, by + 26, bw - 40); T(Lang.Fill("{0} every {1}, in-game money, for role play.", Wages.Dollars(o.Much), Lang.Of(Mins(o.Minutes))), text, 16, Grey, bx + 20, by + 51, 0, bw - 40);
                Solid("offer yes", "YES, PAY ME", bx + 18, by + 68, 170, 36, 14.5f, () => { CrewYes(); Say("You are getting paid"); }); Hollow("offer no", "NO THANKS", bx + 198, by + 68, 130, 36, 14.5f, CrewNo); Link("offer look", "More", 15, bx + 350, by + 86, () => Go("crew")); return;
            }
        }
        if (HintBox) {
            const float x = 1106, w = 440, h = 142; if (Hot("hint yes") || Hot("hint no") || Hot("hint never")) hintAt = DateTime.UtcNow.AddSeconds(3 - HintStays);      // somebody is about to click: stay
            float gone = (float)Math.Max(0, Math.Min(1, (HintAge - HintStays) / HintSlides)); gone *= gone; float y = 98 - gone * (h + 14); var clip = g.Clip; g.SetClip(new RectangleF(0, 90, W, H - 90));
            Box(x, y, w, h, 14, Panel_, Yellow, 2); T("You joined a game. Want to get paid?", bold, 18.5f, White, x + 20, y + 26, 0, w - 40); T("In-game money for playing, if the host pays.", text, 16, Grey, x + 20, y + 51, 0, w - 40);
            Solid("hint yes", "YES, PAY ME", x + 18, y + 68, 150, 36, 14.5f, () => { if (Core.Installed(Crew.ModId) != "" && Crew.Alive) CrewYes(); CrewOpen(false); }); Hollow("hint map", "JUST THE MAP", x + 178, y + 68, 140, 36, 14.5f, () => CrewOpen(true)); Hollow("hint no", "NOT NOW", x + 328, y + 68, 96, 36, 14.5f, () => { hintDone = true; Look(true); });
            Link("hint never", "Don't ask again", 15, x + 20, y + 124, () => Safe(() => { Core.Set["join by itself"] = "no"; Core.SaveSettings(); Look(true); })); g.Clip = clip;
        } else if (HintWanted && hintShown && page != "crew" && !locked) {      // it slid away: this small one stays in the bar
            const float x = 1052; bool hot = Hot("hint small"); Box(x, 27, 170, 36, 9, hot ? Faint : Panel_, Yellow, 1.5f); Icon_("nav_people", x + 21, 45, 18, Yellow); T("GET PAID", head, 13.5f, White, x + 37, 45, 0, 126); Spot_("hint small", x, 27, 170, 36, () => CrewOpen(false));
        }
    }
    // every way to Crew Sync. Without the mod it asks first: nothing is downloaded without that click
    void CrewOpen(bool join) {
        if (Core.Installed(Crew.ModId) != "") { if (join && Crew.Role == "guest" && Crew.Alive && !Crew.Join) CrewJoin(); Go(Plays ? "home" : "crew"); return; }
        var mod = Core.Find(Crew.ModId); if (mod == null || Core.Game == "") { Go("crew"); return; }
        Ask("Download Crew Sync?", "With it the host can pay you in-game money, and you see their map and rules. It is free and made by us. Dirt Town has to be closed for a moment.", "DOWNLOAD AND TURN ON",
            () => Do(new[] { mod }, running ? (Action)null : () => { Say("Crew Sync is ready. Start Dirt Town."); Go("crew"); }), "NOT NOW");
    }
}
