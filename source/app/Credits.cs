// Who made this possible. Names are written exactly as each person wants them. Made by razzerspark.
using System;
using System.Drawing;

partial class Window {
    const string LoaderPage = "https://github.com/Fabinext/DirtTownCommunityLoader";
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
        Thanks("Cory Warden", "Founder of the Dirt Town Community Hub & Lead Tester", "For his continuous stream of ideas, suggestions, testing and feedback. Many of the features you see today, along with countless improvements and bug fixes, came from his contributions.", 267, 270, 1286, 130, 30, true);
        Thanks("unknown743", "Tester & Ideas Contributor", "For helping with testing and suggesting a way to guide drivers around worksites — an idea that eventually became the in-game paint feature.", 267, 411, 636, 124, 24);
        Thanks("Stephanie \"Bandersaur\"", "Tester", "For helping with testing and bringing antivirus warnings to our attention, allowing us to address them in later versions.", 917, 411, 636, 124, 24);
        Thanks("O.L & TYtheTITAN", "Testers", "For taking the time to test the application and its mods in real multiplayer sessions, helping us identify issues and improve the experience.", 267, 546, 636, 142, 24);
        Thanks("The Community", "Our Wonderful Test Dummies", "To everyone who jumped into a game, tried something new, broke something and told us about it. We may not know all your names, but every contribution mattered. Thank you for helping shape Project Gravel.", 917, 546, 636, 142, 24);
        const float w = 306; SmallThanks("MADE BY", "razzerspark", "Creator and developer of Project Gravel Mod Manager and its mods, built with assistance from Claude and ChatGPT.", 267, w, "credits github", "See it on GitHub", () => Safe(() => Core.Open(Core.GitHub)));
        SmallThanks("MOD LOADER", "Fabinext & veilednet", "Project Gravel’s mods are powered by Fabinext’s Dirt Town Community Loader, building upon the original work of veilednet.", 584, w, "credits loader", "Loader page", () => Safe(() => Core.Open(LoaderPage)));
        SmallThanks("8-PLAYER MOD", "PSYCHO", "Creator of Dirt Town More Players, an independently developed mod that is installed separately from Project Gravel.", 901, w, "credits psycho", "His page", () => Safe(() => Core.Open(Core.PsychoPage)));
        SmallThanks("ADDITIONAL CREDITS", "", "", 1218, 335, "", "", null); string[] also = { "Skyturns — Creators of Dirt Town.", "Omar Cornut — Creator of Dear ImGui.", "Typography — Montserrat and Inter.", "Icons — Lucide." };
        for (int i = 0; i < also.Length; i++) { Dot(1246, 762 + i * 28, Yellow); T(also[i], text, 15, White, 1259, 762 + i * 28, 0, 282); }
        T("Project Gravel is an independent, community-driven fan project and is not affiliated with or endorsed by Skyturns.", text, 15.5f, Grey, 910, 899, 1, 1286); T("Built for the community, shaped by the community.", bold, 17, Yellow, 910, 923, 1);
    }
}
