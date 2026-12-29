# Forge page

## Form

| Field | Value |
|---|---|
| Name | Outrider - AI Improvements |
| Mod GUID | `com.deadwolf.outrider` |
| Teaser | One standalone bot AI mod: smarter fights, better hearing, looting, objectives, extractions, scav and PMC placement, and gear that fits your level. Every module can be switched off. |
| Category | Bots |
| Source code | https://github.com/Niharkanta1/SPT.Outrider |
| License | MIT |
| Version | 0.38.1 |
| SPT version | `~5.0.0` |
| Fika | Compatible (the AI runs on the host or headless) |
| Dependencies | None |

## Description

Paste everything below this line.

---

# Outrider - AI Improvements

Outrider makes raids feel alive. PMCs arrive from the edge of the map, go for hot zones and tasks, loot, fight and leave through exits. Scavs guard their places and come to look when they hear you.

It is **one standalone mod**. You don't need BigBrain, Waypoints or a separate spawn, looting or questing mod. It keeps the game's own combat and adds what is missing.

**This is an early version (0.x).** Expect rough edges, and please report what looks wrong.

## Features

**Combat (Overwatch)**
- Bots search for an enemy they lost instead of forgetting it
- They run to cover, retreat, treat wounds, peek and push a weak enemy
- Squads have a style, and one member may come round your side
- Every bot has its own skill, from easy to very hard. Bosses are always deadly
- Better hearing, more with a headset. PMCs with a scope see farther
- Bots notice shots that pass close by, drop what they are doing and take cover
- A squad member covers a friend who heals

**Navigation (Trailhead)**
- Stops endless path searches that can freeze the game
- Bots avoid minefields and sniper zones

**Looting (Magpie)**
- Bots search their kills and bodies they find, in a believable time

**Objectives (Errand)**
- PMCs do tasks, loot and hunt, hot zones first
- PMCs head for the exits in the last 15 to 10 minutes
- Mark your own hot zones with a key

**Bot placement (Muster)**
- PMC groups start where players start, spread over the map
- Scavs come right after them, scattered and away from the edge of the map
- New groups arrive during the raid, so late raids are not empty
- At most 25 bots at once. Distant scavs are paused to save frames

**Loadouts (Quartermaster)**
- Most PMCs are at your level or up to 10 above
- They carry the guns, ammunition and armour that traders sell at their level. No silenced meta guns at level 4
- At least three spare magazines per gun, as far as there is room

**Recorder (Blackbox)**
- Records each raid and shows it in your browser: play it back on a map with every bot, a kill list, a heatmap, and the gear, skills and decisions of each bot
- Maps with floors for every location except Labyrinth, realistic or drawn on paper
- Shows exits, minefields and sniper zones
- List of all your raids. Select the ones you no longer want and delete them
- Small files, about 2 to 5 MB per raid. Only the last 10 recordings are kept, and you can change that number

## Requirements

- SPT 5.0
- No other mods
- Fika is optional. The AI runs on the host or headless

## Installation

1. Close the game and the server.
2. Open the downloaded archive.
3. Extract its contents into your SPT folder. Two folders are added:
   - `BepInEx\plugins\Outrider`
   - `SPT_Runtime\user\mods\Outrider`
4. Start the server, then the game.
5. Fika headless: also copy `BepInEx\plugins\Outrider` into the headless folder.

**To remove it,** delete those two folders.

## Settings

Press **F12** in the game and open **DeadW0Lf-Outrider**. Most changes count from the next raid.

| Setting | Default |
|---|---|
| Modules | All on |
| Bot skill | Mixed |
| Fewest PMCs alive | 5 |
| Fewest scavs alive | 20 on large maps |
| Most bots alive | 25 |

Loadouts, PMC levels, boss chances and the number of PMCs per map are in `SPT_Runtime\user\mods\Outrider\config.json`. Every setting is explained there. Restart the server after a change.

| Key | Action |
|---|---|
| Ctrl+F6 | Give all bots back to the game's AI |
| Ctrl+F7 | Mark this moment in the recording |
| Ctrl+F9 | Mark a hot zone where you stand |
| Ctrl+F10 | Show what bots near you see and hear |
| Ctrl+F11 | Scan the map for the raid page (not needed for maps that come with the mod) |

## Your raids in the browser

While the SPT server runs, open its page, `https://127.0.0.1:6969`, and choose **Outrider**, or go straight to `https://127.0.0.1:6969/outrider`. The browser warns about the certificate, because the SPT server makes its own. You can delete raids only on the computer of the server.

The maps come with the mod. Only Labyrinth has none yet: press **Ctrl+F11** there once during a raid and stand still for about a minute.

## Goes well with

- **Paper Maps**: a worn paper map in the raid, on the M key
- **Outrider 3D Replay**: the raids that Outrider records, in 3D

Both are separate mods, and Outrider does not need them.

## Other mods

When Outrider finds another mod for bot combat, looting, quests, spawns or loadouts that it knows, it switches its own matching module off. These combinations are not tested. For the best result, use Outrider without them.

## Known limits

- Tested mostly on Interchange and Customs, less on other maps
- Retreating bots often don't manage to heal in time
- Built-in hot zones exist only for Interchange. Elsewhere PMCs go for the richest loot and boss areas
- Many of the newer features have had few raids so far
- A full Fika raid with a joining client is not tested yet

## Reporting a problem

Press Ctrl+F7 when a bot behaves oddly. After the raid, send me the report from `BepInEx\Outrider\reports` and `BepInEx\LogOutput.log`, with the map and what you saw.

## Privacy

Outrider sends nothing over the internet. All recordings stay on your computer.
