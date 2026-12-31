// The pointless button on Home. It counts. That is all it does. Honest. Made by razzerspark.
using System;
using ProjectGravel;

// How often it was clicked since the app was opened. Kept nowhere: a new start of the app begins at 0 again
static class Pointless {
    public const string Page = "https://gravel-run.razzerspark.workers.dev";
    public const int First = 5, Again = 50;
    public static int Clicks;
    public static Action<string> Show = Core.Open;
    public static bool Opens(int n) { return n == First || n > 0 && n % Again == 0; }
    public static void Click() { if (Clicks < int.MaxValue) Clicks++; if (Opens(Clicks)) Show(Page); }
}
partial class Window {
    void PointlessButton(float x, float middle, float w) { Small("home pointless", Pointless.Clicks == 0 ? "POINTLESS BUTTON" : "POINTLESS BUTTON " + Pointless.Clicks, x, middle, w, () => Safe(Pointless.Click)); }
}
