# Outrider

A bot AI mod for SPT 5.0. One download covers combat, navigation, looting, objectives, bot placement and loadouts, and every part can be switched off.

> **Status: 1.0.1.** It fixes bots that forgot the player in raids without Fika. The latest raids ran without Outrider errors, but many features have had few raids so far. Expect rough edges.

- [The goal](#the-goal)
- [At a glance](#at-a-glance)
- [How the game's bots behave](#how-the-games-bots-behave)
- [The approach](#the-approach)
- [What Outrider adds](#what-outrider-adds)
- [Test results in numbers](#test-results-in-numbers)
- [What it costs](#what-it-costs)
- [How it differs from other mods](#how-it-differs-from-other-mods)
- [Maps](#maps)
- [How it is made](#how-it-is-made)
- [Install](#install)
- [Settings and keys](#settings-and-keys)

## The goal

Raids in SPT should feel as if other people were in them. They arrive, want something, get into fights, make mistakes and try to get out alive. Three things follow from that:

- **One mod.** Fighting, moving, looting, tasks, placement and gear have to know of each other. Separate mods can pull at the same bot.
- **Cheap.** Better bots are worth little if the game stutters.
- **Honest.** We measure what bots do before and after a change, and write down what does not work.

## At a glance

### What it covers

- **Combat:** searching, cover, retreats, healing, peeking, corners, flanking, squads, hearing and sight, skill levels
- **Navigation:** no freezing path searches, doors, minefields and sniper zones
- **Looting:** bodies and airdrops
- **Objectives:** tasks, hot zones, hunting, guarding and exits
- **Bot placement:** where PMCs and scavs start, later groups, and a limit on living bots
- **Loadouts:** PMC levels, and gear that fits them

It does not record your raids or draw a map. Two separate mods do that: [Outrider 3D Replay](https://github.com/Niharkanta1/SPT.3DReplay) and [Paper Maps](https://github.com/Niharkanta1/SPT.PaperMaps).

### What it does better than the game's own bots

| Situation | The game alone | With Outrider |
|---|---|---|
| A bot loses sight of you | Nobody went to look, in 20 of 20 longer losses | Bots search; 35 of 51 searches found the enemy |
| A bot is shot at in the open | Often still there after 5 s (238 of 450) | Runs to cover, and reached it in 20 of 22 runs |
| A path cannot be found | The game can freeze for half a second | Not seen again since Trailhead |
| PMCs have no enemy | They have no goal | They do tasks, loot, hunt and go home through exits |
| PMCs die | Nobody replaces them | New groups come: 5 to 6 PMCs alive on Customs after the first five minutes |
| A PMC meets a scav | 2% of the pairs were enemies | 95%, and you can change it |
| PMC gear | Average level about 30, whatever yours is | Mostly your level to 10 above, with what traders sell at that level |
| A corner | Bosses ran round it without shooting | PMCs and bosses come round with the gun up, or hold the angle. PMCs do this in about half of the cases; bosses are not tested yet |

Raids differ, and these numbers come from different builds. They show the direction, not an exact gain.

### What it lacks

- **Retreats still fail often.** In the four long raids since 0.45.3 39 of 67 ended well, against 24 of 90 before 0.43.0. In staged fights it was only 2 of 10.
- **Many trips don't arrive.** In the four long raids since 0.45.3 54 of 112 did. A fight ends many of them.
- **Bots that lost you often ignore your steps.** In a long raid on Customs they heard you 18 times and came 3 times.
- **Treatment can hang** because of a fault in the game. Outrider ends a stuck one and gives the bot the health it should have got. New since 0.44.0, with few raids so far.
- **Exits on Reserve are unproven.** Bots can work the switches of the bunker exits, but no bot has left through one in a test yet.
- **No looting of loose items and containers.** That stays with the game.
- **No built-in hot zones for Icebreaker and Terminal.** There PMCs go for rich loot and boss areas, or for zones you mark.
- **Little tested:** most raids were on Customs, Interchange and Factory; the other maps had few. The Lab, Icebreaker and Terminal had hardly any. A full Fika raid with a joining client is still open.
- **No promise of more frames.** Outrider itself is cheap, but more living bots cost more.
- **Less depth than the specialists.** SAIN, Questing Bots, Looting Bots and ORBIT each go further in their own field: see [below](#how-it-differs-from-other-mods).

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
| **Overwatch**, combat | Search for a lost enemy, remember it longer, run to cover, retreat and heal, peek (slow, quick, jiggle), shoot at once when the shot is clear, treat wounds in quiet moments, work corners, and notice shots that pass close by. A squad member covers a friend who heals. Bots don't hurt their friends. Every bot has its own skill and character |
| **Overwatch**, senses | Better hearing, more with a headset; PMCs with a scope see farther |
| **Overwatch**, squads | Groups have a style: Raiders, Operators, Ghosts, Rookies or Regulars. One member keeps you busy while another comes from the side. A group that loses half its people loses courage |
| **Magpie**, looting | Bots search their kills and sometimes bodies they find. Looting takes 5 to 20 s, depending on size |
| **Errand**, objectives | PMCs do tasks (50%), loot (40%) or hunt (10%; groups more often). They head from the edge of the map for its busy places first. Snipers watch from high places. Scavs mostly guard. Bots come to places of your open tasks. Noises are let go after a while |
| **Overwatch**, push | Bots run from cover to cover at an enemy that reloads, heals, is badly hurt or stands alone against three |
| **Errand**, exits | PMCs and player scavs leave through exits, visit hot zones, also ones you mark yourself, and go to airdrops, though none has taken anything out in our tests yet |
| **Muster**, placement | Brings new PMC and scav groups during the raid, far from you and out of sight. Decides how often PMCs and scavs are enemies. At the start, PMC groups are spread over the places where players start. Some scavs behave like player scavs |
| **Muster**, limit | At most 25 bots at once, bosses included. Distant scavs leave the raid or are switched off until somebody comes near |
| **Quartermaster**, loadouts | A server part. 80% of PMCs are at your level or up to 10 above, 15% up to 10 below, 5% 11 to 20 above. They carry what traders sell at their level; scavs carry cheap gear. PMCs carry one gun, one in ten also a pistol. Bots carry at least three spare magazines per gun and 20 to 30 loose rounds |
| **Blackbox**, for testing | Off by default. Writes down every decision of every bot, to find faults. To watch your raids again on a map or in 3D, install the separate mod [Outrider 3D Replay](https://github.com/Niharkanta1/SPT.3DReplay), which records them itself |

**Skill levels.** With the default setting every bot draws its own:

| | Easy | Normal | Hard | Very hard |
|---|---:|---:|---:|---:|
| Scavs | 10% | 30% | 60% | |
| PMCs | 10% | 10% | 60% | 20% |

Bosses, their guards, raiders and rogues are always deadly. Five sliders set reaction, aim speed, accuracy, sight and hearing of a normal PMC; all other levels move with them.

**Loadouts.** Without Outrider the server gives PMCs an average level of about 30, whatever yours is.

## Test results in numbers

Raids are marked with their build, because features changed in between.

| Feature | Result | From |
|---|---|---|
| Freezes of 0.5 s from path searches | Six in one raid without Trailhead, none in the two raids with it | 0.9.0 to 0.12.2 |
| Search for a lost enemy | Saw it in 816 of 1,523 | 0.19.8 to 0.45.6, 60 raids |
| Run to cover | Reached it in 263 of 311 | 0.19.8 to 0.45.6, 60 raids |
| Shoot at once | Fired in 896 of 1,244 | 0.19.8 to 0.45.6, 60 raids |
| Go round the side | Worked in 221 of 371 | 0.19.8 to 0.45.6, 60 raids |
| Loot a body | Finished in 131 of 406; a fight or a noise often comes first | 0.19.8 to 0.45.6, 60 raids |
| Trips to a goal | Arrived in 54 of 112 | 0.45.3 to 0.45.6, Reserve and Lighthouse |
| Shoot on first sight | Fired in 42 of 56 | 0.45.3 to 0.45.6, Reserve and Lighthouse |
| Go home through an exit | All five PMCs still alive left | 0.45.6, Lighthouse |
| PMCs run on their way | About half of the time | 0.41.1, Customs |
| Come round a corner with the gun up | Saw the target in 8 of 11, and in 16 of 33 | 0.41.2, Customs; 0.43.0, Factory |
| Bullets that hit the head | Very hard PMCs 15 of 131, hard PMCs 11 of 412. Bosses not tested | 0.42.1 and 0.43.0, Factory |
| Retreat and heal, before | Recovered in 24 of 90 | up to 0.42.1 |
| **Retreat and heal, now** | **Ended well in 39 of 67** | 0.45.3 to 0.45.6, Reserve and Lighthouse |

**Not working yet:** nobody took anything from 18 airdrops, no bot has left through the switch exits of Reserve, and hardly any PMC finishes looting a PMC it killed (13 of 266).

**Not proven yet:** how the difficulty presets compare, and a full raid with a joining Fika client. Such clients leave the AI to the host.

All results, with the failures: [doc/tests/RESULTS.md](doc/tests/RESULTS.md).

## What it costs

Averages of normal raids, hosted on one computer, milliseconds per frame:

| Raid | Living bots | Whole frame | The game's bot brains | **Outrider** |
|---|---:|---:|---:|---:|
| Interchange, 0.11.0 | 26 | 7.5 | 0.10 | **0.031** |
| Customs, 0.12.1 (without objectives) | 28 | 8.8 | 0.16 | **0.037** |
| Shoreline, 0.12.2 | 29 | 8.4 | 0.11 | **0.038** |
| Customs, 0.14.1 | 26 | 8.4 | 0.14 | **0.054** |
| Customs, 0.39.1 | up to 25 | 7.8 | 0.14 | **0.049** |
| Customs, 0.41.1 | up to 25 | 7.5 | 0.13 | **0.069** |
| Lighthouse, 0.45.6 | up to 25 | 9.8 | not noted | **0.060** |

- **Outrider's own code takes less than 1% of a frame.** In 95% of the frames it needs 0.15 ms or less.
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

**Butter** (performance) does a different job, and by its source the two should work together. Not tested in a raid. If bots act oddly, set its preset to `EngineAndPhysicsOnly`.

## Maps

The AI works on every map. On the Lab, Labyrinth, Icebreaker and Terminal no new groups arrive during the raid. Outrider changes how bots behave there; who comes is up to the server, except that the Lab starts with 7 to 9 PMCs.

| Map | Built-in hot zones |
|---|---|
| Customs | Three-storey and two-storey dorms, stronghold, new and old gas station, Big Red, military checkpoint |
| Factory | Office, medical tent, rooms |
| Ground Zero | TerraGroup and its park, Capital Insight and its square, Empire, Nakatani, crossing between Empire and Fusion |
| Interchange | Mall centre, Goshan side, behind IDEA, both floors towards OLI, OLI, power station |
| The Lab | Main working area, security, laboratory, recreation, testing, technical level |
| Labyrinth | Assembly room, central hall, hall with the tractor, both shrines, before the observation room |
| Lighthouse | Three water treatment buildings, chalet, USEC cottages, long road (middle and towards Shoreline) |
| Reserve | Command bunker, both Knights, both Bishops, both Pawns, train yard, radar dome |
| Shoreline | Both wings of the resort, power station, pier, weather station, villa, scav farm |
| Streets of Tarkov | LexOs, Concordia, Pinewood hotel, Klimov mall, post office, abandoned factory |
| Woods | Sawmill, military camp, USEC camp, scav town, checkpoint, outskirts |
| Icebreaker, Terminal | None. There PMCs go for the richest loot and boss areas, or for zones you mark |

The first place counts most, and places of one map can share a rank. PMCs also visit the places of your open tasks.

## How it is made

1. **Record.** A raid is recorded with every decision of every bot.
2. **Find the gap.** The recording shows what bots do wrong, and how often.
3. **Write the rule.** Rules are plain code without anything from the game, so tests on the desktop can check them: more than 700 at the moment.
4. **Replay.** Old raids run again with the new rule, without starting the game.
5. **Prove it in a raid.** The report after each raid counts how often each feature worked. Failures go into the [results](doc/tests/RESULTS.md) too.

**Parts:** `src/Outrider.Core` holds the rules, `src/Outrider.Plugin` everything that touches the game, `src/Outrider.Server` the loadouts and settings page, `src/Outrider.Tools` the patch checker and replays, and `src/Outrider.Tests` the tests.

**Where its data comes from:** the mod contains no pictures, sounds or models. Hot zones were marked by walking there in the game, or placed from scans of the maps. Loadouts are built from what the traders of your own server sell. No code or data comes from other mods.

**Map scans:** the developer build can photograph and measure a map from above. The maps of [Paper Maps](https://github.com/Niharkanta1/SPT.PaperMaps) and [Outrider 3D Replay](https://github.com/Niharkanta1/SPT.3DReplay) are made from these scans.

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
| PMCs against scavs | Balanced (95%) | How often they are enemies |
| Fewest PMCs / scavs alive | 5 / 20 on a large map | Life in the raid against frame rate |
| Most bots alive | 25 | Lower it if you need the frames |
| Work corners | On | |
| Bots hurt their friends | Off | |
| Squad style | Mixed | One style for all groups, or off |
| PMCs leave through exits | On | |

Server settings: open `https://127.0.0.1:6969/outrider` while the server runs. The page changes loadouts, PMC levels and who is on each map, and exports or imports all of it as a preset file. Changes count after a restart of the server. Only the computer of the server can save.

The same settings are in `config.json` in the server part, with the presets `Fair`, `Hardcore`, `Relaxed` and `Server` (change nothing). If another mod sets the level of PMCs, set `pmcLevels` to `false`; `pmcLevelBands` sets the ranges, `traderGear` whether PMCs carry what traders sell at their level, `silencersFromLevel` who may have a silencer. `leastMagazines` and `looseAmmo` set the spare ammunition of all bots, `secondGunPercent` how many PMCs have a pistol.

Hot zones: 11 maps have built-in ones, see [Maps](#maps). Add your own with the key; they go to `BepInEx\config\Outrider.hotzones.json`, where you can edit names, priorities (1 attracts most) and weights (0 turns one off). In F12, "Hot zones" chooses built-in, yours, both or none, and "Hot zone pull" how much they attract.

Press Ctrl+F9 to mark a hot zone where you stand.

### Developer options

The release for players leaves these out. They are there when you build Outrider yourself with `deploy.ps1`, under "Developer" in F12. "Show senses" draws the field of view and hearing range of bots around you.

| Key | Action |
|---|---|
| Ctrl+F2 | Start or stop staged fights: four USEC against four BEAR while bots ignore you (made for Factory) |
| Ctrl+F6 | Give all bots back to the game's AI |
| Ctrl+F7 | Mark this moment, when "Record decisions" is on |
| Ctrl+F8 | Start or stop the scripted test |
| Ctrl+F10 | Show or hide what bots near you see and hear |
| Ctrl+F11 | Scan the map, for drawing maps of the replay and of Paper Maps |

**Found a bot that behaves oddly?** See "How to report a bug" in the [mod description](https://github.com/Niharkanta1/SPT.Outrider/blob/main/doc/MOD_DESCRIPTION.md#how-to-report-a-bug), and post it as an [issue](https://github.com/Niharkanta1/SPT.Outrider/issues).

## More

- [Test results](doc/tests/RESULTS.md) and [how to test](doc/tests/TEST_SESSION.md)
- [What each module does in detail](doc/spec/README.md)
- [Plan and open work](doc/IMPLEMENTATION_PLAN.md)

## Licence

[MIT](LICENSE)
