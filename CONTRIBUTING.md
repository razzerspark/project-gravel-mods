# Working on Project Gravel

Thanks for helping! Here is how to do it without breaking anything for players.

## Two branches

| Branch | What it is | Who changes it |
|---|---|---|
| `main` | **Live.** Every player's app gets its updates from here | Only razzerspark, when something is released |
| `dev` | **The work area.** All changes come here first. Players never see it | Anybody, with a pull request |

## How to send a change

1. Press **Fork** at the top of the GitHub page. Leave **Copy the main branch only** switched off, because you need `dev`.
2. In your fork, make a new branch from `dev`.
3. Make one small change in the `source` folder, build it, run `build.bat test` and try it in the game.
4. Open a pull request to **`dev`** of `razzerspark/project-gravel-mods`. GitHub suggests `main` by itself, so pick `dev` in the list.
5. It is looked at, built and tested. When it is released, you are thanked by the name you choose.

## Please do not change these

- `mods.json`, the `files` folder, the `beta` folder, and any `.exe` or `.zip`. They are what players download.
- Version numbers. They are set when something is released.

## Never put these in

Real names, addresses, IP addresses, Steam IDs, passwords, keys or Discord webhook links.

## Read next

- [How it fits together](docs/HOW-IT-WORKS.md)
- [Build it yourself](docs/BUILD.md): double-click one file
- [Rules for AI helpers](AGENTS.md): give this to your Claude or ChatGPT first

Not sure about something? Ask on [Discord](https://discord.gg/dirttownhub) before you start.
