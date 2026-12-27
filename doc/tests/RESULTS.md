# Test results

Everything measured so far, up to 2026-12-27. **Raid tests cover builds up to 0.12.2. Builds 0.13.0 and 0.14.0 are not tested in a raid yet**; for those there are only the offline checks below.

- 49 raids, about nine hours, on Factory, Customs, Woods, Interchange and Shoreline. All on one computer, two of them on a Fika headless.
- One raid had an Outrider error: with 0.12.1 the objectives module failed and switched itself off, as it should. Fixed in 0.12.2.
- Most raids since 0.8.0 ran in practice mode: the player takes no damage. They say nothing about how hard fights are.
- No raid was a clean repeat of another. Differences between two raids are hints; only large ones prove something.

## Milestones

| Milestone | Question | Result |
|---|---|---|
| M0, passed 2026-12-25 | Can Outrider take a bot from the game's AI and give it back? | 138 clean releases, 5 to review, 0 failed, in 9 raids |
| M1, passed 2026-12-26 | Does it track and record every bot without changing it? | No bot missed, 80,202 recorded decisions replayed without a difference |
| M2, passed 2026-12-26 | Does navigation cure the freezes from path searches? | Path guard off: 6 freezes of 495 to 512 ms. On: none |
| M3, in progress | Does the combat module add what is missing? | Searching works. Retreats still often fail in normal raids |

How these tests were done: [M0](M0_TEST.md), [M1](M1_TEST.md), [M2](M2_TEST.md), [M3](M3_TEST.md). The current test: [TEST_SESSION.md](TEST_SESSION.md).

## What the unmodded bots do

Measured in recordings while the game's own AI was in control, or read in the game's code where marked.

| Subject | Finding |
|---|---|
| Path searches | 0.2 to 8% fail on Factory and Customs, 15% on Woods, 33% on Interchange |
| Freezes | One frame of 474 ms spent 461 ms on 313 path searches of a single bot, 300 of them failed |
| Losing sight of a player | In 0 of 20 losses longer than 15 s did the bot move 5 m towards the last known place |
| Knowing too much | An unseen player who had moved was known exactly in 13 of 1,674 samples; average error 80 m. Mostly fair |
| Under fire | In 238 of 450 cases still within 3 m after 5 s |
| In a fight | 57% of the time is holding a position. They use cover and shoot from it |
| Retreat | Nothing like it was seen |
| Noises | Bots without an enemy stood still because of a noise: scavs 63% of all their time, PMCs 19% (Interchange, 0.11.0) |
| Memory | An enemy is forgotten after 50 s (code) |
| Groups | One sees you, all know the exact place at once |
| Doors | 29 of 76 crossings went through a door that was shut |
| Minefields | The navigation data leads straight through them. Three scripted bots died there |
| PMCs against scavs | Only 2% of pairs were enemies, although the settings asked for 60% |
| Scopes | Do not extend a bot's sight (code) |

## The scripted test

Waves of bots, each for one feature. "3 of 3" means 3 bots did it. "-" means that the scene could not be set up, which says nothing about the feature.

| Wave | 0.9.3 | 0.9.4 | 0.10.0 | 0.10.2 | 0.10.3 | 0.11.0 |
|---|---:|---:|---:|---:|---:|---:|
| Spawn ten bots at once | 10 of 10 | 10 of 10 | 10 of 10 | 10 of 10 | 10 of 10 | 10 of 10 |
| Placed far away and out of sight | | | 3 of 3 | 3 of 3 | 3 of 3 | 3 of 3 |
| Scavs shoot in time | | | | | | 1 of 1 |
| PMCs shoot in time | | | | | | - |
| Retreat and heal, twice | 0 of 6 | 6 of 6 | 6 of 6 | 6 of 6 | 1 of 6 | 4 of 5 |
| Calm bot treats its wounds | | 2 of 2 | 1 of 2 | 1 of 2 | 2 of 2 | 2 of 2 |
| Hit while healing | 0 of 1 | 0 of 3 | 3 of 3 | 0 of 1 | 3 of 3 | 1 of 3 |
| Peek | - | 2 of 3 | 0 of 2 | 1 of 3 | 1 of 3 | - |
| Search for a lost target | 0 of 2 | 2 of 2 | 0 of 2 | 2 of 2 | 1 of 1 | 2 of 2 |
| Remember an enemy the game forgot | | | | | | - |
| Loot its own kill | 2 of 2 | 2 of 2 | 2 of 2 | 0 of 2 | 2 of 2 | 2 of 2 |
| Scav goes back to its post | 1 of 2 | 2 of 2 | 1 of 2 | 2 of 2 | 2 of 2 | 2 of 2 |
| PMC goes to a task place | 1 of 1 | 1 of 1 | 1 of 1 | 1 of 1 | 1 of 1 | 1 of 1 |

All on Woods. A first run with 0.9.2 on Interchange only tested spawning (10 of 10).

## Features in normal raids

How often each feature came up and how often it went well.

| Feature | 0.9.0 Interchange | 0.10.0 Interchange | 0.10.3 Customs | 0.11.0 Interchange | 0.12.1 Customs | 0.12.2 Shoreline | Together |
|---|---:|---:|---:|---:|---:|---:|---:|
| Search: saw the target again | 14 of 18 | 11 of 14 | 8 of 11 | 25 of 28 | 43 of 64 | 35 of 43 | **136 of 178** |
| Run to cover: got there | 3 of 3 | 3 of 3 | 1 of 1 | 5 of 6 | 4 of 5 | 4 of 4 | **20 of 22** |
| Shoot at once: fired | | | | 9 of 15 | 9 of 14 | 12 of 16 | **30 of 45** |
| Retreat: healed or reloaded | 0 of 3 | 0 of 5 | 1 of 3 | 2 of 4 | 0 of 3 | 1 of 3 | **4 of 21** |
| Peek: saw the target | 3 of 28 | 10 of 26 | 6 of 13 | 6 of 29 | 7 of 39 | 9 of 42 | **41 of 177** |
| Trips: arrived | 30 of 83 | 31 of 71 | 52 of 91 | 42 of 112 | failed | 34 of 70 | **189 of 427** |
| Loot a body: searched to the end | 2 of 3 | 1 of 2 | 2 of 4 | 4 of 7 | 3 of 9 | 9 of 13 | **21 of 38** |
| Fell out of the map | 0 | 0 | 0 | 0 | 0 | 0 | **0** |

A trip that did not arrive was not always a failure: a fight ends it too. Only 0 to 3 per raid found no way. A peek that sees nobody is a peek all the same.

Placement: on Interchange (0.11.0) refills held 4.9 PMCs and 19.8 scavs on average, for a target of 5 and 20. Hostility since 0.10.3: 65 to 68% of pairs instead of 60, and 38 to 39% instead of 40 the other way.

## Cost, raid by raid

All times in milliseconds per frame, on the main thread. "Bot brains" is the game's own AI, measured in the same raid. "Long frames" are frames over 50 ms after the first 20 s, whatever the cause.

| Date | Build | Map | Tested | Length, s | Bots avg / max | Frame avg | Outrider avg | p95 | Longest | Bot brains avg | Bytes per frame | Long frames |
|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 2026-12-25 | 0.2.0 | Factory | Everything off (Core only) | 430 | 6.1 / 8 | 4.2 | 0.002 | 0.010 | 0 | 0.03 | 14 | - |
| 2026-12-25 | 0.2.0 | Factory | Defaults, nothing holds bots | 471 | 8.4 / 11 | 4.3 | 0.003 | 0.015 | 0 | 0.05 | 50 | - |
| 2026-12-25 | 0.2.0 | Factory | Takeover test | 421 | 6.6 / 10 | 4.4 | 0.003 | 0.018 | 1 | 0.04 | 58 | - |
| 2026-12-26 | 0.2.0 | Customs | Takeover test; freezes of up to 0.5 s in native path searches | 486 | 22.7 / 28 | 6.8 | 0.006 | 0.024 | 2 | 0.29 | 102 | - |
| 2026-12-26 | 0.2.1 | Customs | Baseline | 1294 | 16.1 / 28 | 5.5 | 0.005 | 0.017 | 2 | 0.08 | 53 | 21 |
| 2026-12-26 | 0.3.0 | Customs | First path guard | 897 | 20.0 / 29 | 8.8 | 0.008 | 0.023 | 5 | 0.09 | 90 | 50 |
| 2026-12-26 | 0.3.1 | Customs | Path guard on | 554 | 19.6 / 27 | 6.9 | 0.008 | 0.022 | 3 | 0.10 | 66 | 9 |
| 2026-12-26 | 0.3.1 | Customs | Path guard on, takeover test | 536 | 18.8 / 28 | 8.6 | 0.010 | 0.026 | 18 | 0.10 | 105 | 27 |
| 2026-12-26 | 0.3.1 | Customs | Path guard **off**: six freezes of about 0.5 s | 370 | 25.4 / 29 | 8.0 | 0.011 | 0.026 | 3 | 0.20 | 103 | 18 |
| 2026-12-26 | 0.4.0 | Customs | Doors and movement | 664 | 14.3 / 25 | 6.9 | 0.007 | 0.023 | 3 | 0.09 | 73 | 38 |
| 2026-12-26 | 0.4.0 | Factory | Doors and movement | 381 | 4.1 / 9 | 4.4 | 0.003 | 0.016 | 1 | 0.02 | 43 | 15 |
| 2026-12-26 | 0.4.1 | Customs | Long trips | 684 | 28.9 / 31 | 7.8 | 0.015 | 0.030 | 14 | 0.12 | 118 | 20 |
| 2026-12-26 | 0.4.2 | Customs | Doors, long trips | 583 | 23.9 / 31 | 5.8 | 0.010 | 0.024 | 3 | 0.12 | 104 | 15 |
| 2026-12-26 | 0.4.3 | Customs | Doors compared with native bots | 569 | 20.9 / 27 | 5.9 | 0.017 | 0.036 | 47 | 0.08 | 105 | 21 |
| 2026-12-26 | 0.4.3 | Woods | Movement | 376 | 30.4 / 33 | 8.7 | 0.012 | 0.033 | 2 | 0.10 | 114 | 9 |
| 2026-12-26 | 0.4.3 | Interchange | Movement; path guard too strict | 825 | 25.5 / 29 | 7.6 | 0.015 | 0.048 | 20 | 0.11 | 113 | 47 |
| 2026-12-26 | 0.4.4 | Interchange | Path guard **off** | 722 | 21.6 / 30 | 7.5 | 0.009 | 0.021 | 2 | 0.09 | 84 | 58 |
| 2026-12-26 | 0.4.4 | Interchange | Path guard on | 820 | 22.6 / 30 | 8.1 | 0.009 | 0.022 | 3 | 0.09 | 92 | 31 |
| 2026-12-26 | 0.4.5 | Interchange | Looser path limits | 730 | 27.3 / 30 | 7.2 | 0.009 | 0.022 | 16 | 0.10 | 93 | 22 |
| 2026-12-26 | 0.5.0 | Customs | What native bots know | 617 | 25.4 / 30 | 7.6 | 0.011 | 0.027 | 3 | 0.13 | 100 | 11 |
| 2026-12-26 | 0.6.0 | Interchange | Search | 811 | 23.0 / 30 | 7.1 | 0.011 | 0.032 | 10 | 0.07 | 116 | 20 |
| 2026-12-26 | 0.6.1 | Customs | Cover and retreat | 818 | 22.6 / 29 | 8.8 | 0.014 | 0.033 | 28 | 0.12 | 130 | 26 |
| 2026-12-26 | 0.6.2 | Factory | Healing | 575 | 4.3 / 9 | 4.9 | 0.005 | 0.025 | 5 | 0.03 | 63 | 21 |
| 2026-12-26 | 0.7.0 | Customs | Skill and personality | 947 | 18.4 / 30 | 8.3 | 0.017 | 0.036 | 139 | 0.09 | 134 | 100 |
| 2026-12-26 | 0.7.1 | Customs | Healing | 335 | 23.4 / 30 | 7.4 | 0.018 | 0.040 | 3 | 0.11 | 153 | 21 |
| 2026-12-26 | 0.9.0 | Interchange | Trips, posts, peeking, own kills | 1294 | 18.2 / 30 | 6.2 | 0.017 | 0.049 | 16 | 0.06 | 158 | 37 |
| 2026-12-26 | 0.9.2 | Interchange | Scripted | 191 | 2.4 / 28 | 5.5 | 0.018 | 0.010 | 59 | 0.02 | 227 | 12 |
| 2026-12-26 | 0.9.3 | Woods | Scripted | 638 | 6.9 / 27 | 4.4 | 0.007 | 0.013 | 49 | 0.02 | 102 | 14 |
| 2026-12-26 | 0.9.4 | Woods | Scripted | 397 | 7.3 / 20 | 5.9 | 0.014 | 0.030 | 40 | 0.02 | 192 | 12 |
| 2026-12-26 | 0.10.0 | Woods | Scripted | 513 | 6.2 / 31 | 5.3 | 0.011 | 0.028 | 41 | 0.02 | 155 | 16 |
| 2026-12-26 | 0.10.0 | Interchange | Placement | 1287 | 18.1 / 32 | 6.3 | 0.016 | 0.048 | 27 | 0.06 | 178 | 51 |
| 2026-12-26 | 0.10.2 | Woods | Scripted; minefields | 749 | 7.2 / 25 | 4.9 | 0.009 | 0.027 | 50 | 0.04 | 131 | 21 |
| 2026-12-26 | 0.2.1 | Customs | Headless: baseline | 1020 | 17.6 / 29 | 16.8 | 0.016 | 0.035 | 11 | 0.23 | 150 | 60 |
| 2026-12-27 | 0.10.3 | Woods | Scripted | 446 | 10.7 / 33 | 5.9 | 0.021 | 0.033 | 71 | 0.04 | 242 | 64 |
| 2026-12-27 | 0.10.3 | Customs | Hostility, placement | 1187 | 16.7 / 26 | 7.1 | 0.032 | 0.063 | 141 | 0.08 | 234 | 59 |
| 2026-12-27 | 0.11.0 | Woods | Scripted | 792 | 5.7 / 19 | 4.7 | 0.009 | 0.024 | 47 | 0.03 | 132 | 28 |
| 2026-12-27 | 0.11.0 | Interchange | Refill, skill levels, memory | 1657 | 26.1 / 32 | 7.5 | 0.031 | 0.081 | 16 | 0.10 | 348 | 146 |
| 2026-12-27 | 0.12.1 | Customs | Goals; objectives module failed after 10 s | 1347 | 27.9 / 34 | 8.8 | 0.037 | 0.080 | 147 | 0.16 | 317 | 81 |
| 2026-12-27 | 0.12.2 | Shoreline | Goals, duties, noises | 1272 | 29.0 / 35 | 8.4 | 0.038 | 0.101 | 147 | 0.11 | 407 | 53 |

The ten raids of builds 0.1.x are not in this table: that recording did not exist yet.

- **The cost has grown with the features,** from 0.005 ms (0.2.1) to 0.038 ms (0.12.2). The budget is 0.5 ms on average and 2 ms for p95.
- **Single frames are the weak point.** Outrider's longest one took 147 ms in both 0.12 raids. In the scripted test whole frames of 872 ms (0.9.4, while ten bots spawned) and 969 ms (0.10.3) occurred, cause unknown.
- **Long frames** came 1 to 5 times a minute with the early builds, which hardly touched bots, and 2.5 to 5.3 times a minute in the normal raids of 0.11.0 to 0.12.2; the worst was one 0.7.0 raid with 6.3. Their causes are not fully known.
- **A living bot costs about 0.25 ms per frame,** estimated across raids. Muster keeps more bots alive, so it costs far more than Outrider's own code.
- **Not measured:** the same raid with and without Outrider, and any comparison with another mod.

## Loadouts (Quartermaster, 0.14.0)

5,600 bots generated on a private copy of the server, 0 failures, every bot armed and with ammunition. Making a bot takes 1 to 2 ms, as before. Averages for PMCs with the preset "Fair":

| Your level | Level of PMCs | Ammunition penetration | Armour class | Helmet class |
|---:|---:|---:|---:|---:|
| 1 | 8.9 | 18.3 | 3.6 | 0.3 |
| 5 | 10.6 | 21.1 | 3.6 | 0.3 |
| 14 | 15.1 | 26.2 | 3.7 | 0.7 |
| 25 | 23.6 | 33.8 | 3.8 | 1.7 |
| 36 | 34.0 | 38.5 | 4.1 | 2.7 |
| 48 | 44.8 | 41.4 | 4.4 | 3.2 |
| 65 | 59.9 | 43.9 | 4.5 | 3.5 |
| **Without Outrider, any level** | about 30 | about 29 | about 4.1 | about 2.9 |

Scavs use ammunition with a penetration of 5 to 7 instead of 11 to 15.

## Offline checks of 0.14.0

- 283 unit tests passed.
- All 9 patch targets exist in the game, and none is inlined or shared with other code.
- The 0.12.2 recording from Shoreline replays 88,080 decisions, 0 different.

## Open

- Retreats end without healing in most normal raids, and the game sometimes refuses surgery.
- 0.13.0 and 0.14.0 in a raid: hearing, sight with scopes, squads, flanking, exits, airdrops, hot zones, player scavs, loadouts.
- Comparison of the difficulty presets.
- A Fika client during a full raid with everything on.
- One rare error inside the game's own `LootPatrolLayer.GetDecision`, seen twice.
