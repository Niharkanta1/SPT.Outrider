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
| Version | 0.43.0 |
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

## What it does better than the game's own bots

| Situation | The game alone | With Outrider |
|---|---|---|
| A bot loses sight of you | Stays where it is and forgets you | Searches for you |
| A bot is shot at in the open | Often still stands there after 5 s | Runs to cover |
| A path cannot be found | The game can freeze for half a second | Not seen again in our raids |
| PMCs have no enemy | They have no goal | They do tasks, loot, hunt and leave through exits |
| PMCs die | Nobody replaces them | New groups arrive during the raid |
| A PMC meets a scav | Mostly nothing | Enemies in 95% of cases, and you can change it |
| PMC gear | Average level about 30, whatever yours is | Mostly your level to 10 above |

These come from recorded raids. The numbers are in the [readme](https://github.com/Niharkanta1/SPT.Outrider#at-a-glance).

## Features

**Combat (Overwatch)**
- Bots search for an enemy they lost instead of forgetting it
- They run to cover, retreat, treat wounds, peek and push a weak enemy
- Squads have a style, and one member may come round your side
- Every bot has its own skill, from easy to very hard. Bosses are always deadly
- Better hearing, more with a headset. PMCs with a scope see farther
- Bots notice shots that pass close by, drop what they are doing and take cover
- A squad member covers a friend who heals
- Skilled PMCs and bosses come round corners with the gun up, or hold the angle
- Bots don't hurt their friends. You can switch that off

**Navigation (Trailhead)**
- Stops endless path searches that can freeze the game
- Bots avoid minefields and sniper zones
- PMCs run about half of the way, as far as their stamina allows

**Looting (Magpie)**
- Bots search their kills and bodies they find, in a believable time
- Loose items and containers stay with the game's own looting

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
| PMCs against scavs | Balanced (enemies in 95%) |
| Bot skill | Mixed |
| Fewest PMCs alive | 5 |
| Fewest scavs alive | 20 on large maps |
| Most bots alive | 25 |

Loadouts, PMC levels, boss chances and the number of PMCs per map have their own page. While the server runs, open `https://127.0.0.1:6969/outrider`, or choose **Outrider** on the server's page. The browser warns about the certificate, because the SPT server makes its own.

- **Export preset** saves all these settings in one small file that you can share
- **Import preset** loads such a file. Look at it, then press **Save**
- Restart the server after a change

You can save only on the computer of the server. The same settings are in `SPT_Runtime\user\mods\Outrider\config.json`, each with an explanation.

| Key | Action |
|---|---|
| Ctrl+F6 | Give all bots back to the game's AI |
| Ctrl+F9 | Mark a hot zone where you stand |
| Ctrl+F10 | Show what bots near you see and hear |

## Goes well with

- **Paper Maps**: a worn paper map in the raid, on the M key
- **Outrider 3D Replay**: records your raids and shows them again in the browser, on a map or in 3D, with what each bot was doing

Both are separate mods, and Outrider does not need them.

## Other mods

When Outrider finds another mod for bot combat, looting, quests, spawns or loadouts that it knows, it switches its own matching module off. These combinations are not tested. For the best result, use Outrider without them.

## What it lacks

- **Retreats are weak.** Only 24 of 90 badly hurt bots that retreated recovered. 0.43.0 chooses better cover, but that is not proven yet
- PMCs often don't reach their goal. A fight ends many trips
- Bots that lost you often ignore your steps
- Healing can get stuck. Outrider ends it after a while, but the bot loses that time
- Built-in hot zones exist only for Interchange. Elsewhere PMCs go for the richest loot and boss areas, or for zones you mark
- Tested mostly on Customs, Interchange and Factory. Many newer features have had few raids
- A full Fika raid with a joining client is not tested yet
- It doesn't promise more frames. Outrider itself takes less than 1% of a frame, but more living bots cost more
- Mods made for one thing, such as SAIN for combat or Looting Bots for looting, go further in their field

## Reporting a problem

Switch on "Record decisions" under Developer in F12, play again, and press Ctrl+F7 when a bot behaves oddly. After the raid, send me the files from `BepInEx\Outrider\reports` and `BepInEx\LogOutput.log`, with the map and what you saw.

## Privacy

Outrider sends nothing over the internet.
