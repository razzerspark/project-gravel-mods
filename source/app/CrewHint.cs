// Crew Sync finds its way to whoever could use it: a small box when you join somebody's game, and a question before anything is
// downloaded. The box is drawn inside this window. It is no Windows message and never takes the keyboard from the game. Made by razzerspark.
using System;
using System.Drawing;
using System.Windows.Forms;

partial class Window {
    const double HintStays = 15, HintSlides = .8;
    DateTime hintAt; bool hintShown, hintDone; int hintAway; readonly Timer hintTick = new Timer { Interval = 30 };
    double HintAge { get { return (DateTime.UtcNow - hintAt).TotalSeconds; } }
    bool HintWanted { get { return Crew.Role == "guest" && !Crew.Join && !hintDone && Core.On(Core.Set["crew hint"]); } }
    bool HintBox { get { return HintWanted && hintShown && page != "crew" && ask == null && HintAge < HintStays + HintSlides; } }
    // once a second. Each game asks once; a game is over when nobody has been a guest for ten seconds, or when another host is there
    string HintLook() {
        if (Crew.Link == "moved") hintShown = hintDone = false;
        hintAway = Crew.Role == "guest" ? 0 : hintAway + 1; if (hintAway > 10) hintShown = hintDone = false;
        if (HintWanted && !hintShown) { hintShown = true; hintAt = DateTime.UtcNow; }
        if (HintBox && HintAge > HintStays - 1.1 && !hintTick.Enabled) { hintTick.Tick -= HintMove; hintTick.Tick += HintMove; hintTick.Start(); }
        return "|" + HintWanted + HintBox;
    }
    void HintMove(object sender, EventArgs e) { if (IsDisposed || !HintBox) hintTick.Stop(); if (!IsDisposed) Invalidate(); }
    void HintPaint() {
        if (HintBox) {
            const float x = 1146, w = 400, h = 116; if (Hot("hint yes") || Hot("hint no") || Hot("hint never")) hintAt = DateTime.UtcNow.AddSeconds(3 - HintStays);      // somebody is about to click: stay
            float gone = (float)Math.Max(0, Math.Min(1, (HintAge - HintStays) / HintSlides)); gone *= gone; float y = 98 - gone * (h + 14); var clip = g.Clip; g.SetClip(new RectangleF(0, 90, W, H - 90));
            Box(x, y, w, h, 14, Panel_, Yellow, 2); T("You joined a game. Try Crew Sync?", bold, 18, White, x + 20, y + 25, 0, w - 36); T("See the host's map, zones and rules live.", text, 16, Grey, x + 20, y + 50, 0, w - 36);
            Solid("hint yes", "SYNC", x + 18, y + 68, 96, 32, 14, () => CrewOpen(true)); Hollow("hint no", "NOT NOW", x + 124, y + 68, 110, 32, 14, () => { hintDone = true; Look(true); });
            Link("hint never", "Don't ask again", 15, x + 262, y + 85, () => Safe(() => { Core.Set["crew hint"] = "false"; Core.SaveSettings(); Look(true); })); g.Clip = clip;
        } else if (HintWanted && hintShown && page != "crew" && !locked) {      // it slid away: this small one stays in the bar
            const float x = 1052; bool hot = Hot("hint small"); Box(x, 27, 170, 36, 9, hot ? Faint : Panel_, Yellow, 1.5f); Icon_("nav_people", x + 21, 45, 18, Yellow); T("TRY CREW SYNC", head, 13.5f, White, x + 37, 45, 0, 126); Spot_("hint small", x, 27, 170, 36, () => CrewOpen(true));
        }
    }
    // every way to Crew Sync. Without the mod it asks first: nothing is downloaded without that click
    void CrewOpen(bool join) {
        if (Core.Installed(Crew.ModId) != "") { if (join && Crew.Role == "guest" && Crew.Alive && !Crew.Join) CrewJoin(); Go("crew"); return; }
        var mod = Core.Find(Crew.ModId); if (mod == null || Core.Game == "") { Go("crew"); return; }
        Ask("Download Crew Sync?", "It shows guests the host's map, zones and rules. It is made by us, and it changes nothing in your own world. Dirt Town has to be closed for a moment.", "DOWNLOAD AND TURN ON",
            () => Do(new[] { mod }, running ? (Action)null : () => { Say("Crew Sync is ready. Start Dirt Town."); Go("crew"); }), "NOT NOW");
    }
}
