# Settings and presets

**State:** built. The first plan with files per bot type was not needed. Requirements: FR-013, FR-017, FR-020, FR-021.

## Purpose

A player should get a good raid with **two choices**: which modules are on, and one preset. Everything else is optional.

## Where settings live

| Place | Holds |
|---|---|
| F12 page (BepInEx) | Modules, difficulty, personality, combat, objectives, looting, placement, performance |
| `https://127.0.0.1:6969/outrider`, the settings page of the server (0.42.0) | Loadouts, PMC levels, who is on each map. Exports and imports all of it as a preset file. Only the computer of the server can save |
| `config.json` in the server mod folder | The same settings as the page, each with an explanation. Counts after a restart of the server |
| `BepInEx/config/Outrider.hotzones.json` | Hot zones you marked with Ctrl+F9 |

On Fika only the F12 settings of the machine that runs the AI count: the host or the headless. The headless has no F12 page, so its file `BepInEx/config/com.deadwolf.outrider.cfg` is what counts there.

## Developer options

Practice mode, "Bots ignore you", "Record decisions", staged fights, the scripted test, the view of senses and map scans stand under "Developer". The release leaves them out: they are not in F12, their keys do nothing, and values left in a file from a test build do not count. `deploy.ps1` installs a build with them, `deploy.ps1 -Install -Release` the one for players.

## Which value wins

From weak to strong:

1. Built-in default
2. Chosen preset
3. Bot type
4. Squad style
5. Personality of the bot
6. Your own slider, with "Custom"

Difficulty skips 4 and 5. A bot's small random offset is added last and never leaves 0 to 100.

## Rules

- Most changes count from the next raid, so that a recording has one set of values.
- Every value has a range. A wrong one is corrected.
- A preset holds settings only: no paths, names or profile data. So it can be shared.
- When a default changes, a value that is still the old default is renewed once; changed values stay.

## Done when

- [ ] A new player can change difficulty in under a minute, without a file.
- [ ] A broken file never stops the game or a raid.
- [ ] A preset copied to another computer gives the same bots.
- [ ] The headless uses its own files, and the raid summary shows which.
