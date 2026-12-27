# Dirt Town was updated. What now?

**Players are safe.** Each mod that needs exact places in the game looks at the version first and stays off when it does not know it. Do not switch that off to "just try".

## 1. Is it broken at all?

Start the game and look at the Mods page. When it says that a mod does not fit this version yet, go on here. Update the mod loader first if [its page](https://github.com/Fabinext/DirtTownCommunityLoader) has a new one: without it nothing works.

## 2. Find where things went

Update your own Dirt Town, then type this in the `source` folder:

```
build.bat game
```

It only reads the game. Then it says for each place that our mods use:

| It says | It means |
|---|---|
| nothing | It is where it was |
| `MOVED` | It is somewhere else now, and the tool knows where |
| `CHANGED` | It is known where it is, but the game does something else there now. **Read it before you trust it** |
| `LOOK` | It was not found. Somebody has to look for it by hand |

The new numbers are in `out/game.h`, as a suggestion.

## 3. Look at them

This part needs somebody who can read machine code, or an AI that has the game's exe in front of it.

- Every `LOOK` and `CHANGED`: find it, read it, write down why you are sure.
- A few of the `MOVED` ones as well, above all those that are handed something: what is handed over may have changed.
- Places inside a **vehicle** (engine speed, gear, blade, bucket) are in `live_dash.cpp`, not in `game.h`. The tool does not know them.
- **Never guess.** A wrong number crashes the host's game, perhaps while it saves.

## 4. Change it

1. Put the numbers into `source/mods/game.h`, with the new name of the version in the first line. The loader's log shows that name.
2. Give each mod that you changed a new version in its `.mod.toml`.
3. `build.bat mods`

## 5. Try it, in this order

Make a backup of your saves first.

1. **Alone, on a site you do not mind losing:** the loader's log says ON for every mod. Q brings the right vehicle. A blocked vehicle is refused. Send one back, help a rolled one. Live Dash shows sensible numbers. Paint an arrow.
2. **Host with one friend:** they join, press Q, get blocked, get a message, get into a vehicle, drive into a zone. Lockdown on and off. Stop them, and let them again.
3. **Save, leave, load again.** Is everything still there?

Write down what was tried, by whom, and what was not.

## 6. Out to the players

First as a test version, then for everybody. The list of mods must know the new game: see [RELEASE.md](RELEASE.md).

Afterwards the stretches in `source/tools/game-places.txt` should be made again from the new game, so that the next update is as easy.
