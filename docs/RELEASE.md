# Making a release

For razzerspark, or somebody he asked. **Nothing goes out without his yes.**

## Before

1. All that belongs in it is in `dev`, and the check on GitHub is green.
2. Somebody tried it in Dirt Town. What concerns guests needs a host and a guest.
3. Raise the version in `source/app/Core.cs`, in small steps: 3.5.12, 3.5.13. A mod that changed gets a new version in its `.mod.toml`.
4. Write `source/NEWS.txt`: what is new, for players, in one to three sentences, up to 400 letters.
5. Say what changed in the app at the top of `source/app/res/history.json`. A mod that changed gets a line in all three `source/app/res/guide-*.txt`, under its `#name`. The checks stop you when it is missing.
6. In `README.md`, add a part `## New in 3.5.13`, and thank by name whoever made or tested something.

## Get it ready

In the `source` folder:

```
build.bat release          for everybody, and for people on test versions
build.bat release beta     only for people on test versions
```

**Then push it to a branch called `try-` and the version, for example `try-3.5.14`.** GitHub opens both new downloads on a real Windows PC. Only when that check is green may it go out. 3.5.13 went out without this and did not open for anybody.

It builds everything, makes the new lists, puts the files in their places and runs all checks. It stops when something does not fit, and says what. **It publishes nothing.** Look at the changes in Git, and open the new app once.

## Out it goes

Ask razzerspark. After his yes, bring it to `main` in **two steps**. GitHub shows old files for up to five minutes, and nobody should be offered a download that is not there yet:

1. Everything except the two big downloads, `Project Gravel Mod Manager.exe` and `beta/Project Gravel BETA.exe`. Wait six minutes.
2. Those two downloads.

Then:

```
build.bat live
```

It compares every file that players get with the ones on your PC. Say "it is out" only when all of them are the same.

## It went wrong

- **Never put an old list back.** Apps take no list with a lower number, so nothing would happen.
- Make a new release with a higher version that has the old behaviour, the same way as above.
- Until then players can go back by themselves: Settings, Versions, GO BACK. That is why files of older versions are never deleted or changed.
