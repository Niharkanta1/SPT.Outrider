# Settings and presets

**State:** module switches and basic settings built. Presets are spec only (M3b to M7). Requirements: FR-013, FR-017, FR-020, FR-021.

## Purpose

A player should get a good raid with **two choices**: which modules are on, and one preset. Everything else is optional.

## Where settings live

| Place | Holds | Why there |
|---|---|---|
| F12 page (BepInEx) | Module switches, preset choices, main sliders | Easy to reach |
| `BepInEx/config/Outrider/*.json` | Values per bot type, profiles, styles, your own presets | Too much for F12 |
| Server mod folder, `config.json` | Quartermaster and the server part of Muster, including hostility between PMCs and scavs | The server cannot read the game's files |

On Fika only the settings of the machine that runs the AI count: the host or the headless. The headless has no F12 page, so its files are what counts there. `deploy.ps1` gets an option to copy them.

## The F12 page

| Group | Contents |
|---|---|
| Modules | One switch each |
| Difficulty | Preset, six sliders, "also change bosses" |
| Personality | Mixed or one profile; squad style |
| Combat | One switch per behaviour |
| Looting | Who loots, swap gear |
| Objectives | Who has objectives, extraction, hot zones and their pull |
| Placement | Amounts, limits, distances, least number of scavs |
| Performance | Evaluations per frame |
| Recording, Developer | As today, and the view of senses (Ctrl+F10) |

## Which value wins

From weak to strong:

1. Built-in default
2. Chosen preset
3. Bot type
4. Squad style
5. Personality of the bot
6. Your own slider

Difficulty skips 4 and 5. A bot's small random offset is added last and never leaves 0 to 100.

## Rules

- Module switches count from the next raid. Sliders too, so that a recording has one set of values.
- Every value has a range. A wrong one is corrected and named in the log; a broken file is set aside, and defaults are used.
- Files carry a version number. Older ones are converted, unknown newer ones refused.
- A preset holds settings only: no paths, names or profile data. So it can be shared.
- The recording stores the values used, so a replay needs no settings file.

## Done when

- [ ] A new player can change difficulty in under a minute, without a file.
- [ ] A broken file never stops the game or a raid.
- [ ] A preset copied to another computer gives the same bots.
- [ ] The headless uses its own files, and the raid summary shows which.
