<p align="center"><img src="images/banner.png" alt="Project Gravel Mod Manager: host mods for Dirt Town. One app, one click." width="100%"></p>

<p align="center">
<a href="https://github.com/razzerspark/project-gravel-mods/raw/main/Project%20Gravel%20Mod%20Manager.exe"><img src="images/download.png" alt="Download the app" height="52"></a>
&nbsp;
<a href="https://discord.gg/dirttownhub"><img src="images/discord.png" alt="Join the Discord" height="52"></a>
</p>

<p align="center">Take control of the Dirt Town games you host.<br><b>Only the host needs it.</b> Your friends install nothing.</p>

![The mods page, with three mods installed](images/mods.png)

## The mods

| | Mod | What it does |
|:-:|---|---|
| 🛻 | **Q Vehicle** | No dirt bikes. When anyone in your game presses Q, they land in the driver's seat of the vehicle you picked, from the game or from your own vehicle mods |
| ✅ | **Vehicle Whitelist** | You choose which vehicles can be spawned |
| 🧹 | **Force Despawn** | You remove any empty vehicle without asking its owner |
| 📋 | **Blocked Attempts Log** | Keeps a list of who tried to spawn what |

Install only the ones you want. You can switch them on and off while you play.

## Get started

1. **[Download the app](https://github.com/razzerspark/project-gravel-mods/raw/main/Project%20Gravel%20Mod%20Manager.exe)** and close Dirt Town.
2. Open it. It finds your game by itself.
3. Click **INSTALL** on the mods you want.
4. Click **LAUNCH DIRT TOWN** and host a game.

> [!NOTE]
> Windows may say it does not know this app, because it is new and not signed. Click **More info**, then **Run anyway**. The code is in the [source](source) folder if you want to look first.

To update, click **CHECK FOR UPDATES** in the app. New mods show up there too.

## Help test version 2.0

Q Vehicle 3.2 and Force Despawn are new and have not been through many real games yet. If you host, please try these with a friend:

1. You both press Q. Do you each end up in the driver's seat?
2. Press Q again straight away. It should tell you to wait a few seconds.
3. Press Q on a slope, beside a building and next to other vehicles.
4. Have a friend sit in your vehicle, then press Q. Their vehicle should stay.
5. With Force Despawn, stand beside an empty vehicle and press Delete twice. Does it disappear on both screens?

Tell us how it went on [Discord](https://discord.gg/dirttownhub): what you did, what happened and how many of you were playing. If something went wrong, add the file `mods\modloader.log` from your Dirt Town folder before you start the game again, because each start clears it. It holds the names of the players in your game. If a mod gives you trouble, switch it off in the app.

## Pick what Q brings

![The Q Vehicle page, with every vehicle to choose from](images/q-vehicle.png)

**OPTIONS** on that page sets how Q works: getting in automatically, one vehicle per player, how long to wait between presses, and how close it appears.

![The Q options page](images/q-options.png)

## Pick what can be spawned

![The vehicles page, with four vehicles blocked](images/vehicles.png)

## See who tried

![The live list of players who tried to spawn a blocked vehicle](images/live-list.png)

## Questions

<details><summary><b>Do my friends need it?</b></summary><br>No. Only the host installs it. The mods do nothing when you join somebody else's game.</details>
<details><summary><b>How does Q Vehicle work?</b></summary><br>Pick a vehicle in the app and host a game. Everyone who presses Q gets that vehicle instead of a dirt bike, one each. It appears on clear, flat ground a few steps away, and they are put in the driver's seat. Each player waits 5 seconds between vehicles, which you can change. If there is no safe spot, nothing spawns and the game says so. Nobody can get a dirt bike from the menu either, and dirt bikes already parked on the map go back to the yard. The map must have the dirt bike unlocked, because the game checks that before it asks the host. On maps with a sled, Q still calls the sled.</details>
<details><summary><b>How does Force Despawn work?</b></summary><br>Stand beside a vehicle and press Delete to see which one it is and whose. Press it again within 6 seconds to remove it. "Send back" in the game's own list also goes through at once. It is for the host only, and it does not remove a vehicle with somebody in it.</details>
<details><summary><b>Can I change the keys?</b></summary><br>Yes, in Settings. F6 turns Q Vehicle on or off, F7 does the same for the whitelist, F8 shows blocked attempts, F9 reads your list again and Delete is for Force Despawn. Q itself is the game's own key and stays as it is.</details>
<details><summary><b>Are my saves safe?</b></summary><br>The app copies your saves to a backup folder before it installs, updates or removes a mod. The last ten copies are kept.</details>
<details><summary><b>Dirt Town updated and the mods stopped. What now?</b></summary><br>They switch off when the game changes, until I have updated them. Click CHECK FOR UPDATES later.</details>
<details><summary><b>How do I remove it?</b></summary><br>Click Remove on each mod, then delete the app. To take the mod loader out too, delete <code>version.dll</code> in your Dirt Town folder. Leave it if other mods use it.</details>

## Community spotlight

**[Dirt Town More Players](https://github.com/blakeorlwnad/DirtTownMorePlayers)** by PSYCHO lets the host allow up to 8 players. It is his own separate mod, so get it from his page and ask him about it.

## Credits

Made by **razzerspark**. The mods run on the Dirt Town Community Loader by Fabinext, based on veilednet's Dirt Town Mod Loader. The fonts are changed versions of Montserrat and Inter, and the icons are from Lucide. Their licences are in [licenses](licenses).

This is a fan project. It is not made or endorsed by the developers of Dirt Town.
