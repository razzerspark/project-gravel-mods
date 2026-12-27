# Build it yourself

You need a Windows PC. For the app you do not need to install anything.

## The app

1. On GitHub, switch from `main` to the **`dev`** branch.
2. Press **Code**, then **Download ZIP**, and unpack it. (With Git: clone your fork and check out `dev`.)
3. Open the `source` folder and double-click **`build.bat`**.
4. Your app is now `source/out/Project Gravel DEV.exe`.

Windows may warn you because the file came from the internet. You can open `build.bat` and `tools/build.ps1` in Notepad first and read what they do.

**Good to know:** your DEV app uses the same settings and the same game as the normal app. Close the normal app first, and make a backup on its Backups page before you try something risky.

## The game mods

Only needed when you change something in `source/mods`. They need a free compiler, once:

1. Open the Start menu, type `cmd` and press Enter.
2. Type this and press Enter: `winget install -e --id BrechtSanders.WinLibs.POSIX.UCRT`
3. Close that window and open a **new** one.
4. Go to the `source` folder there and type: `build.bat mods`

The finished mods are in `source/out/mods`, a folder for each.

**To try one:** close Dirt Town. In the game's `mods` folder, keep a copy of that mod's folder somewhere else, then put yours in its place. To go back, install the mod again in the app.

## The checks

Type `build.bat test` in the `source` folder. It takes about a minute and looks at what would hurt players most: updates, settings, backups, bans, and whether every download is the right file. It uses a pretend game, so yours is not touched.

GitHub runs the same checks on every pull request. **A red cross means it cannot be released yet.** Click it to read which check failed.

## And more

- `build.bat release`: [making a release](RELEASE.md)
- `build.bat game`: [when Dirt Town was updated](GAME-UPDATE.md)

## When it stops

The red line says why. The usual ones:

| It says | Do this |
|---|---|
| the app has mistakes | The lines above it name the file and the line. The last thing you changed is the first suspect |
| lang/words.txt line ... | Every text needs English, German and French, with a `\|` between them |
| needs g++, which was not found | Do the steps above and open a new window |
| some checks failed | Each line that starts with FAILED says what went wrong |
| is not the released file | Something in `files` was changed. Get a fresh copy |

Still stuck? Ask on [Discord](https://discord.gg/dirttownhub) and paste what the window says.

## What a build does not tell you

It only tells you that the code can be read by the computer. Whether it **works** you find out in Dirt Town. Anything for more than one player needs a host and at least one guest.
