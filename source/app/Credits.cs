// Who made this possible. Names are written exactly as each person wants them. Made by razzerspark.
using System;
using System.Drawing;

partial class Window {
    const string LoaderPage = "https://github.com/Fabinext/DirtTownCommunityLoader";
    const string TwoOff = "https://twooff.app/";
    // one person or group: the name big, what they are, what they did
    void Thanks(string name, string role, string what, float x, float y, float w, float h, float big, bool main = false) {
        Box(x, y, w, h, 16, Panel_, main ? Yellow : Edge, main ? 2.4f : 1.5f); Box(x, y + 18, 5, h - 36, 0, Yellow, null);
        float at = y + 11 + big * .55f; N(name, head, big, Yellow, x + 26, at, w - 50); at += big * .55f + 14; if (role != "") { N(role, bold, 17.5f, White, x + 26, at, w - 50); at += 16; } Words(what, text, 17, Grey, x + 26, at, w - 50);
    }
    void SmallThanks(string title, string name, string what, float x, float w, string link, string shown, Action open) {
        const float y = 699, h = 186; Box(x, y, w, h, 16, Panel_, Edge); N(title, head, 20, White, x + 22, y + 28, w - 40); if (name != "") N(name, bold, 19, Yellow, x + 22, y + 55, w - 40);
        if (what != "") Words(what, text, 16, Grey, x + 22, y + (name != "" ? 71 : 52), w - 40); if (link != "") Link(link, shown, 16, x + 22, y + h - 20, open);
    }
    void CreditsPage() {
        Title("CREDITS", 1370); Hollow("credits back", "BACK", 1390, 175, 163, 46, 16, Back); T("Thank you to everybody who made this possible.", text, 19, White, 267, 248);
        Thanks("Cory Warden", "Contributing Developer & Lead Tester", "Helps decide what goes into each update and writes code for it, such as the map that lines itself up and zones in any shape. Founder of the Dirt Town Community Hub.", 267, 270, 1286, 158, 30, true);
        T("His own app:", text, 16, Grey, 293, 408); Link("credits twooff", "TwoOff", 16, 293 + Wide(Lang.Of("His own app:"), text, 16) + 10, 408, () => Safe(() => Core.Open(TwoOff)));
        // everybody else in one list: the name, and what it was
        Box(267, 440, 1286, 247, 16, Panel_, Edge); T("TESTERS AND IDEAS", head, 20, White, 289, 466);
        string[][] list = { new[] { "unknown743", "Testing, and the idea that became Site Paint" }, new[] { "Stephanie \"Bandersaur\"", "Testing, and telling us about antivirus warnings" }, new[] { "O.L", "Testing in real multiplayer sessions" }, new[] { "TYtheTITAN", "Testing in real multiplayer sessions" }, new[] { "The Community", "Our wonderful test dummies: everybody who tried something, broke it and told us" } };
        for (int i = 0; i < list.Length; i++) { float a = 506 + i * 38; Rule(289, a - 19, 1531, a - 19, Edge, 1); if (i < list.Length - 1) N(list[i][0], bold, 18, Yellow, 289, a, 330); else T(list[i][0], bold, 18, Yellow, 289, a); T(list[i][1], text, 17, White, 640, a, 0, 890); }
        const float w = 306; SmallThanks("MADE BY", "razzerspark", "Creator and developer of Project Gravel Mod Manager and its mods, built with assistance from Claude and ChatGPT.", 267, w, "credits github", "See it on GitHub", () => Safe(() => Core.Open(Core.GitHub)));
        SmallThanks("MOD LOADER", "Fabinext & veilednet", "Project Gravel’s mods are powered by Fabinext’s Dirt Town Community Loader, building upon the original work of veilednet.", 584, w, "credits loader", "Loader page", () => Safe(() => Core.Open(LoaderPage)));
        SmallThanks("8-PLAYER MOD", "PSYCHO", "Creator of Dirt Town More Players, an independently developed mod that is installed separately from Project Gravel.", 901, w, "credits psycho", "His page", () => Safe(() => Core.Open(Core.PsychoPage)));
        SmallThanks("ADDITIONAL CREDITS", "", "", 1218, 335, "", "", null); string[] also = { "Skyturns — Creators of Dirt Town.", "Omar Cornut — Creator of Dear ImGui.", "Typography — Montserrat and Inter.", "Icons — Lucide." };
        for (int i = 0; i < also.Length; i++) { Dot(1246, 762 + i * 28, Yellow); T(also[i], text, 15, White, 1259, 762 + i * 28, 0, 282); }
        T("Project Gravel is an independent, community-driven fan project and is not affiliated with or endorsed by Skyturns.", text, 15.5f, Grey, 910, 899, 1, 1286); T("Built for the community, shaped by the community.", bold, 17, Yellow, 910, 923, 1);
    }
}
