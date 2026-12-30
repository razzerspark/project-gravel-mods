# How it fits together

```
 The app  <--- small text files --->  The mods  <--->  Dirt Town
    |                                     |
    | looks for updates                   | started by the
    v                                     v
 mods.json on GitHub (main)       Dirt Town Community Loader
```

- **The app** finds the game, installs the loader and the mods, and is where the host clicks.
- **The mods** run inside the game. Only the host needs them. Live Dash and Crew Sync are for anybody who wants them.
- **They talk through text files** in the mod folders. The app writes what the host wants, the mod writes what is going on.
- **Updates:** the app reads `mods.json` on `main`, downloads what is newer and checks its fingerprint (SHA-256).

> **Changing `mods.json` on `main` is a release.** It reaches every player. `beta/mods.json` does the same for everybody who chose test versions.

## Where is what?

| Folder | What |
|---|---|
| `source/app` | The app: C#, one window, everything drawn by hand |
| `source/app/dash` | The Live Dash page |
| `source/mods` | The game mods: C++, one `.cpp` for each |
| `source/lang/words.txt` | Every text, as `English\|German\|French` |
| `source/mods/game.h` | Every place in the game that the mods use |
| `source/tools` | Building, [releasing](RELEASE.md) and [game updates](GAME-UPDATE.md) |
| `source/tests` | The checks: updates, settings, backups and more |
| `source/build.bat` | [Builds it all](BUILD.md) |
| `files`, `beta`, `mods.json` | What players download. Hands off, please |

## The app's files

| File | What |
|---|---|
| `Core.cs` | Finding the game, installing, updating, settings |
| `Ui.cs` | The window, and many of the pages |
| `Menu.cs` | The menu on the left |
| `Home.cs` | The first page |
| `More.cs` | Zones, Cleanup, Backups, History, Presets, Discord |
| `Site.cs` | What stands behind those pages |
| `People.cs`, `Permissions.cs` | Player groups and what they may do |
| `VehicleRules.cs` | Limits, cleanup and vehicle numbers |
| `Dash.cs` | Live Dash's little web server, for the browser on your own PC |
| `Phone.cs`, `Qr.cs` | The second door for phones: home network only, with a key in the address, shut until you open it. Also the code to scan and the one rule in the Windows firewall |
| `Paint.cs`, `Picture.cs` | Site Paint |
| `Versions.cs` | Going back to an older version, and test versions |
| `Lang.cs` | The languages |
| `Crew.cs`, `CrewPage.cs` | Crew Sync: what the host shares, who may see it, who may change zones |
| `Wages.cs`, `WagesPage.cs` | Jobs and pay: who is due and when, both sides' books (`pay.json`), and the pages |
| `Credits.cs` | Who we thank |

## The mods

| Mod | What |
|---|---|
| `host_tools.cpp` | Sees players and vehicles, limits, bans, lockdown, messages, zones |
| `zz_q_vehicle.cpp` | Q brings the host's pick, no dirt bikes |
| `vehicle_whitelist.cpp` | Only the vehicles on the list can be spawned |
| `force_despawn.cpp` | The host removes empty vehicles without asking |
| `live_dash.cpp` | Reads the vehicle you drive |
| `crew_sync.cpp`, `crew_line.h` | Carries the host's map, zones and rules to guests who may see them, over Steam's relays |
| `money_place.h` | Finds the player's money in the game's own code, for pay |
| `site_paint.cpp` | Paint on the ground |
| `blocked_attempts_log.cpp` | Who tried to spawn what |

`.mod.toml` beside each one holds its name, version and settings.

## Addresses

Numbers like `0x109C1E0` are places inside **one exact version** of `dirttown.exe`. They are all in `source/mods/game.h`, except those inside a vehicle, which are in `live_dash.cpp`. After a game update they can be wrong. Each mod that uses them looks first whether the game is the one it knows, and stays off if not. Never guess one: a wrong address can crash the game.

[When Dirt Town is updated](GAME-UPDATE.md) says how the new ones are found.

## An example: a zone

1. The host clicks NEW ZONE HERE. `More.cs` makes it, `Site.cs` keeps it.
2. `Site.cs` writes the zones to `zones.txt` in the Host Tools folder.
3. `host_tools.cpp` reads that file and looks who is where.
4. Whoever drives in reads the zone's name in the game.
