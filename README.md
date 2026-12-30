# Outrider

A bot AI mod for SPT 5.0. One download covers combat, navigation, looting, objectives, bot placement and loadouts, and every part can be switched off.

> **Status: 0.38.4, in development.** Much of what came with 0.13.0 and later has run in few raids; it is marked **new** below. Expect rough edges.

- [How the game's bots behave](#how-the-games-bots-behave)
- [The approach](#the-approach)
- [What Outrider adds](#what-outrider-adds)
- [What works, and what does not yet](#what-works-and-what-does-not-yet)
- [What it costs](#what-it-costs)
- [How it differs from other mods](#how-it-differs-from-other-mods)
- [Install](#install)
- [Settings and keys](#settings-and-keys)

## How the game's bots behave

Before adding anything, we recorded raids and measured what the bots of SPT 5.0 do by themselves. They are better than their reputation in some ways:

- **They mostly play fair.** A player who had moved unseen was still known exactly in only 13 of 1,674 samples. On average the bot was wrong by 80 m.
- **They fight from cover.** They hold positions, shoot from cover, and heal.
- **They hardly ever get stuck.**

These are the gaps:

| Situation | What the bots do |
|---|---|
| They lose sight of you | They stay where they are. In 20 of 20 longer losses nobody went to look at the last known place. After 50 s you are forgotten |
| They come under fire | In 238 of 450 cases still within 3 m after 5 s |
| They are badly hurt | No retreat. Wounds that remain after a fight stay untreated |
| They have a clear shot while walking or holding | Some of their actions contain no shooting at all |
| They hear a noise | They stand and listen, for minutes. In one raid this took 63% of all scav time |
| They have no enemy | PMCs have no goal. Now and then they stand somewhere without a reason |
| They kill somebody | They leave the body |
| They come back to a body they searched | The search never ends. One bot stood there for six minutes |
| The raid goes on | PMCs die and nobody replaces them, so late raids are empty |
| A PMC meets a scav | Mostly nothing: 2% of the pairs were enemies |
| They carry a scope or a headset | It makes no difference |
| A path cannot be found | One bot can search hundreds of times in one frame. **That freezes the game for half a second** |

## The approach

1. **Measure first.** Outrider has its own diagnostic recorder. Each feature starts with a recording that shows what is missing.
2. **Keep what works.** The game's senses, aiming, cover shooting and item handling stay. Outrider takes over a bot for one task, such as a search, then gives it back.
3. **Bots stay fair.** They act on what they saw or heard. PMCs may visit places of your tasks, but they are never told where you are.
4. **One hook, one decision.** All modules share one connection to the bot's brain. One place decides which module gets the bot, so two features never pull at the same bot.
5. **Decisions can be replayed.** The rules contain no game code. A recorded raid can be run again on the desktop, also with other settings.
6. **When something fails, the game takes over.** After an error a bot goes back to the game's AI. A module with repeated errors switches itself off for that raid.

## What Outrider adds

| Module | What it does |
|---|---|
| **Trailhead**, navigation | Stops the path searches that freeze the game. Moves bots on long ways and through doors. Avoids minefields and sniper zones. Puts bots back that fall through the map |
| **Overwatch**, combat | Search for a lost enemy, remember it longer, run to cover, retreat and heal, peek (slow, quick, jiggle), shoot at once when the shot is clear, treat wounds in quiet moments. Every bot has its own skill and character |
| **Overwatch**, senses (**new**) | Better hearing, more with a headset; PMCs with a scope see farther |
| **Overwatch**, squads (**new**) | Groups have a style: Raiders, Operators, Ghosts, Rookies or Regulars. One member keeps you busy while another comes from the side. A group that loses half its people loses courage |
| **Magpie**, looting | Bots search their kills and sometimes bodies they find. Looting takes 5 to 20 s, depending on size |
| **Errand**, objectives | PMCs do tasks (50%), loot (40%) or hunt (10%; groups more often). They head from the edge of the map for its busy places first. Snipers watch from high places. Scavs mostly guard. Bots come to places of your open tasks. Noises are let go after a while |
| **Overwatch**, push (**new**) | Bots run from cover to cover at an enemy that reloads, heals, is badly hurt or stands alone against three |
| **Errand**, exits (**new**) | PMCs and player scavs leave through exits, search airdrops, and visit hot zones that you mark yourself |
| **Muster**, placement | Brings new PMC and scav groups during the raid, far from you and out of sight. Decides how often PMCs and scavs are enemies. **New:** some scavs behave like player scavs |
| **Muster**, limit (**new**) | At most 25 bots at once, bosses included. Distant scavs leave the raid or are switched off until somebody comes near |
| **Quartermaster**, loadouts (**new**) | A server part. 80% of PMCs are at your level or up to 10 above, 15% up to 10 below, 5% 11 to 20 above. They carry what traders sell at their level; scavs carry cheap gear. PMCs carry one gun, one in ten also a pistol. Bots carry at least three spare magazines per gun and 20 to 30 loose rounds |
| **Blackbox**, for testing | Off by default. Writes down every decision of every bot, to find faults. To watch your raids again on a map or in 3D, install the separate mod [Outrider 3D Replay](https://github.com/Niharkanta1/SPT.3DReplay), which records them itself |

**Skill levels.** With the default setting every bot draws its own:

| | Easy | Normal | Hard | Very hard |
|---|---:|---:|---:|---:|
| Scavs | 10% | 30% | 60% | |
| PMCs | 10% | 10% | 60% | 20% |

Bosses, their guards, raiders and rogues are always deadly. Five sliders set reaction, aim speed, accuracy, sight and hearing of a normal PMC; all other levels move with them.

**Loadouts.** Without Outrider the server gives PMCs an average level of about 30, whatever yours is. With the preset "Fair", in a test with 5,600 bots:

| Your level | PMC level | Ammunition penetration |
|---:|---:|---:|
| 1 | 9 | 18 |
| 14 | 15 | 26 |
| 36 | 34 | 39 |
| 65 | 60 | 44 |

## What works, and what does not yet

From six normal raids with builds 0.9.0 to 0.12.2:

| Feature | Result |
|---|---|
| Freezes of 0.5 s from path searches | Six in one raid without Trailhead, none in the two raids with it. Not seen again since |
| Search for a lost enemy | Ended with the enemy found in 136 of 178 searches. **This is too high:** in 19 of the 67 cases we could check, the bot only sensed the enemy. Counted correctly since 0.14.1: 35 of 51 |
| Run to cover | Reached it in 20 of 22 |
| Shoot at once | Fired in 30 of 45 |
| Trips to a goal | Arrived in 189 of 427; many of the others ended in a fight |
| Loot a body | Finished in 21 of 38 |
| Refill | Held 4.9 PMCs and 19.8 scavs on average, for a target of 5 and 20 |
| **Retreat and heal** | **Only 4 of 21.** One cause was found after the first raid with 0.14.0: bots broke off because they sensed an enemy that they could not see. Fixed in 0.14.1, but the next raid still had only 1 of 5 |

**Not proven yet:** airdrops, and how the difficulty presets compare. Joining Fika clients leave the AI to the host; a full raid with a client is still open.

All results, with the failures: [doc/tests/RESULTS.md](doc/tests/RESULTS.md).

## What it costs

Averages of normal raids, hosted on one computer, milliseconds per frame:

| Raid | Living bots | Whole frame | The game's bot brains | **Outrider** |
|---|---:|---:|---:|---:|
| Interchange, 0.11.0 | 26 | 7.5 | 0.10 | **0.031** |
| Customs, 0.12.1 (without objectives) | 28 | 8.8 | 0.16 | **0.037** |
| Shoreline, 0.12.2 | 29 | 8.4 | 0.11 | **0.038** |
| Customs, 0.14.1 | 26 | 8.4 | 0.14 | **0.054** |

- **Outrider's own code takes less than 1% of a frame.** In 95% of the frames it needs 0.1 ms or less.
- **More living bots cost much more:** roughly 0.25 ms per frame for each, 0.09 ms for a calm distant one. Distant scavs are therefore switched off until a player or PMC comes near or a player aims at them; in recorded raids that would save about 1 ms per frame. Muster keeps raids populated, so late raids run slower than empty ones. Lower "Fewest scavs alive" if you need the frames.
- **Single frames are longer.** Outrider's longest one took 147 ms, in the game's slow path search. 0.14.1 no longer uses it: its longest frame there was 26 ms, and none of the 107 long frames of that raid were Outrider's. In the scripted test, which spawns many bots, two frames took almost a second. Raids also have 2 to 5 frames over 50 ms per minute. Their causes are not fully known, and early builds that hardly touched the bots had them too.
- **Making a bot** takes the server 1 to 2 ms, the same with and without Quartermaster.

We have not measured the same raid with and without Outrider. So we claim that the freezes from path searches are gone and that our code is cheap, **not that your frame rate goes up**.

## How it differs from other mods

These mods defined what good bots in SPT look like. Outrider shares no code or data with them. The table follows their own pages, read on 2026-12-27; check there for the current state.

| Mod | What it does | How Outrider differs |
|---|---|---|
| [SAIN](https://forge.sp-tarkov.com/mod/791/sain-solarints-ai-modifications-full-ai-combat-system-replacement) | Replaces the combat AI of almost all NPCs. Needs BigBrain and Waypoints | Keeps the game's combat and adds what is missing. SAIN is the larger combat system and has been played for years |
| [Questing Bots](https://github.com/dwesterwick/SPTQuestingBots) | Sends bots to quest objectives; can spawn PMCs and player scavs. Needs BigBrain | Same idea with fewer kinds of objectives. Places come from the map itself, plus hot zones you mark |
| [Looting Bots](https://hub.sp-tarkov.com/files/file/1096-looting-bots/) | Bots loot items, containers and bodies on patrol | Leaves items and containers to the game's own looting; adds bodies, airdrops and a realistic time. Looting Bots is more thorough |
| [ORBIT](https://github.com/Chazut/ORBIT/wiki) | Objectives, squads, sniper posts and ambushes. Combat stays with SAIN or the game | Covers combat, placement and loadouts too. ORBIT's objectives go further |

**What one mod gives you:** no BigBrain or Waypoints, one settings page, and modules that know of each other. A bot in a fight does not start looting because another mod says so.

**What you give up:** depth in each field, a large community, and years of testing.

**Is it faster?** We don't know. The pages we found named older SPT versions, so we had nothing to measure against.

**Together with them:** Outrider's matching module switches itself off when it finds one of these mods, or one of several spawn mods. The log says so. These combinations are not tested.

## Install

You need SPT 5.0.0 with EFT 1.3.5.1-48982. Fika is optional.

Extract the release archive into your SPT folder, with the game and the server closed. To build it yourself you need the .NET 10 SDK, and SPT must have been started once so that its interop files exist. Close the game and the server, then run in the project folder:

```powershell
# One installation: name its folder twice
powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -GamePath C:\SPT -HeadlessPath C:\SPT -Install

# With a Fika headless client in its own folder
powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -GamePath C:\SPT -HeadlessPath C:\SPT-headless -Install
```

It runs all tests, checks every hook against your game files and then copies:

- `BepInEx\plugins\Outrider`, in the game and the headless
- `SPT_Runtime\user\mods\Outrider`, the server part

`-Remove` in place of `-Install` takes the mod files out again; your settings stay.

**Fika:** the AI runs on the host or the headless. Joining clients stay idle.

## Settings and keys

Everything about raids is in the F12 menu under Outrider. Most changes apply from the next raid.

| Setting | Default | For |
|---|---|---|
| Modules | All on, except the diagnostic recorder | Switch off whole parts |
| Bot skill | Mixed | One level for all (Easy, Normal, Hard, VeryHard), your own sliders, or Vanilla |
| PMCs against scavs | Balanced | How often they are enemies |
| Fewest PMCs / scavs alive | 5 / 20 on a large map | Life in the raid against frame rate |
| Squad style | Mixed | One style for all groups, or off |
| PMCs leave through exits | On | |

Server settings: open `https://127.0.0.1:6969/outrider` while the server runs. The page changes loadouts, PMC levels and who is on each map, and exports or imports all of it as a preset file. Changes count after a restart of the server. Only the computer of the server can save.

The same settings are in `config.json` in the server part, with the presets `Fair`, `Hardcore`, `Relaxed` and `Server` (change nothing). If another mod sets the level of PMCs, set `pmcLevels` to `false`; `pmcLevelBands` sets the ranges, `traderGear` whether PMCs carry what traders sell at their level, `silencersFromLevel` who may have a silencer. `leastMagazines` and `looseAmmo` set the spare ammunition of all bots, `secondGunPercent` how many PMCs have a pistol.

Hot zones: seven on Interchange are built in. Add your own with the key; they go to `BepInEx\config\Outrider.hotzones.json`, where you can edit names, priorities (1 attracts most) and weights (0 turns one off). In F12, "Hot zones" chooses built-in, yours, both or none, and "Hot zone pull" how much they attract.

To see what bots notice, switch on "Show senses" with Ctrl+F10: it draws their field of view and hearing range around you. For testing only.

| Key | Action |
|---|---|
| Ctrl+F2 | Start or stop staged fights: four USEC against four BEAR while bots ignore you (made for Factory) |
| Ctrl+F6 | Give all bots back to the game's AI |
| Ctrl+F7 | Mark this moment, when "Record decisions" is on |
| Ctrl+F8 | Start or stop the scripted test |
| Ctrl+F9 | Mark a hot zone where you stand |
| Ctrl+F10 | Show or hide what bots near you see and hear |
| Ctrl+F11 | Scan the map, for drawing maps of the replay and of Paper Maps |

**Found a bot that behaves oddly?** Switch on "Record decisions" under Developer in F12, play again and press Ctrl+F7 next to it. The recording and a short report are in `BepInEx\Outrider\reports`.

## More

- [Test results](doc/tests/RESULTS.md) and [how to test](doc/tests/TEST_SESSION.md)
- [What each module does in detail](doc/spec/README.md)
- [Plan and open work](doc/IMPLEMENTATION_PLAN.md)

## Licence

[MIT](LICENSE)
