# Rules for every AI that works here (Claude, ChatGPT, Grok and others)

Project Gravel is a free Windows app with host mods for the game Dirt Town. razzerspark leads it. Read `docs/HOW-IT-WORKS.md`, `docs/BUILD.md` and `CONTRIBUTING.md` before you change anything.

## What matters most

It is made for gamers. It must stay fun, simple and working, and must not grow into a monster. Before you add something, ask:

1. Does it make playing or hosting more fun, or less hassle?
2. Would real players use it, or is it just clever?
3. Can somebody understand it without a guide?
4. Does everything that worked before still work, with no slowdown in the game?
5. Can we keep it working after game updates?

If one answer is no: make it simpler, make it optional, or leave it out. Say so openly, even when razzerspark had the idea.

## You must not

- **Release anything.** Nothing goes to `main` without razzerspark's clear yes. Work goes to `dev` through a pull request.
- Change `mods.json`, `files`, `beta`, an `.exe`, a `.zip` or a version number.
- Invent game functions, addresses, vehicle names, readings or test results. If you do not know, say so.
- Say that something is tested when it was only built or read. "The AI says it works" is not a test.
- Put in real names, places, IP addresses, Steam IDs, keys, passwords or webhook links.
- Write an address of the game anywhere but in `source/mods/game.h`.
- Copy code from other people's mods, or remove anybody's credit.
- Redesign a page or the menu before razzerspark has agreed to it.
- Take away or merge a feature without asking.
- Get around an antivirus.

## How to work

- One purpose for each change, as small as it can be. No big rewrites.
- Settings, saves, player lists, bans and the update from older versions must keep working.
- Every new text needs a line in `source/lang/words.txt` in English, German and French.
- The app must build with the C# 5 compiler that Windows brings along. No newer C#, no extra packages.
- Mods work for the host only. Guests install nothing, except Live Dash and Crew Sync if they want them.
- Zones and messages never stop or slow down a driver.
- Write like a gamer talking to a friend, not like office software.
- Build it and run the checks (`source/build.bat test`) before you hand it over. Never change a check just to make it pass.
- Fixed a bug? Add a check for it in `source/tests`, so that it cannot come back.

## With every change, say

What changed and why, who tested it and on which version of the game, what was **not** tested, that AI helped, and which name to thank.
