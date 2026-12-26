# Muster: bot placement

**State:** spec only (1.1). Requirements: FR-029.

## Purpose

Decide **how many** bots of which kind appear, **where** and **when**, so that a raid stays alive to the end and nobody appears next to you.

What a bot wears and carries is a separate module, [quartermaster.md](quartermaster.md).

## What the game already does

- **Measured:** on Customs, Woods and Interchange 27 to 33 bots appear in the first minute; only up to 11 more follow in raids of 5 to 17 minutes. So the middle and end of a raid are empty.
- **Found:** the server file of each map holds the bot limit (Customs 30, Woods 35, Streets 48), scav waves, bosses and PMC groups. On Customs and Woods eight PMC groups may appear, on Interchange ten, all at the start. Each has a chance of 50 to 100%.
- **Found:** each map has a least distance to a free spawn point (10 m on Factory, 50 to 90 m elsewhere) and a limit of 2 to 8 bots per zone. **To check:** whether the first is measured from players.

## Design

Two parts, one switch:

| Part | Runs on | Job |
|---|---|---|
| **Server part** | SPT server | Takes the map's own PMC and scav waves out of the raid data when Muster is on. Leaves bosses and special events alone |
| **Raid part** | The machine that runs the AI | Plans and triggers every PMC and scav group during the raid |

If one of the two is missing, Muster stays off and the game spawns as usual. A raid without any bots must be impossible.

## The plan of a raid

Drawn while the raid loads.

| Kind | Default | When |
|---|---|---|
| **PMC groups at the start** | 60% of the map's PMC places | First 60 s, at player start points |
| **PMC groups later** | The other 40% | Spread over 15 to 60% of the raid time; they stand for players who started far away |
| **Scavs at the start** | 40% of the scav places | First 3 minutes, in their zones |
| **Scav waves** | 1 to 4 per wave | Every 3 to 6 minutes while places are free, until 5 minutes before the end |
| **Player scavs** | 25% of later scavs, alone or in pairs | From 25% of the raid time |
| **Bosses** | The game's own chances and places | As in the game |

### Limits

| | Factory | Customs, Interchange, Shoreline, Reserve | Woods, Lighthouse | Streets | Ground Zero |
|---|---:|---:|---:|---:|---:|
| Living bots, at most | 12 | 24 | 26 | 28 | 14 |
| PMCs among them | 5 | 10 | 11 | 12 | 6 |

- 20% of the places are kept free for bosses and events.
- **Performance brake:** if frames take over 25 ms on average for 30 s, no new group appears until they are faster. Living bots are never removed for this.

### Group sizes

| Size, % | 1 | 2 | 3 | 4 | 5 |
|---|---:|---:|---:|---:|---:|
| PMCs | 40 | 30 | 18 | 8 | 4 |
| Scavs | 60 | 25 | 15 | 0 | 0 |

## Where a group may appear

A point must pass **every** check for **every** living player, scavs and headless players included:

1. At least as far away as the map allows: 40 m on Factory, 80 m on most maps, 120 m on Woods, Lighthouse and Shoreline.
2. Not in sight: no free line from the player's eyes, and beyond 200 m not inside the view either.
3. On the navmesh and connected to the rest of the map.
4. At least 30 m from other groups that are enemies; 100 m for PMCs at the start.
5. Not used in the last 5 minutes.
6. Not in a zone the game has closed.

Among the good points the choice is random, with more weight on empty parts of the map. If none is good, the group waits 20 s and tries again, five times. Then it is dropped. **It is never forced.**

A player's position is used only to keep bots away. It never becomes a target for them.

## Falling and bad places

- Built in 0.8.0, not tested (Trailhead, for every bot the game or we place): a bot that falls more than 15 m below its last safe place is put back there. The recording also names bots that appear off the walkable ground.
- **Measured** in 25 raids: no ordinary bot fell. So the raid report decides whether more is needed.

## Without hitches

- **Measured** in 25 raids: 22 of 649 long frames came within a second of a new bot (after the first 25 s). That is hardly more than by chance, so creating single bots is not the main cause of long frames. The first 25 s are not covered.

- Bot profiles are ordered from the server ahead of time, one group at a time, so that the next two groups are always ready.
- At most one bot is created per half second after the start.
- **To check:** whether creating a bot causes the freezes of 0.1 to 0.3 s that some raids show.

## Who fights whom

**Found:** on every map checked, the game's table says PMC groups attack scavs with a chance of 80 to 90%. SPT's server replaces that list with one that names only PMCs, so scavs fall back to "warn" (`DEFAULT_SAVAGE_BEHAVIOUR`). For scavs, PMCs are neutral until attacked. **Measured** in 6 raids: PMCs targeted scavs 60 times, but nine times a PMC and a scav stayed within 15 m without any enemy. They may not have seen each other.

**Decided by the user (2026-12-26):** PMCs must not always attack scavs, because they could empty the map of them. SPT's own `pmc.json` stays unchanged. Hostility and the number of scavs are planned together.

### Hostility setting

Set by the server part before the raid, when Muster is on:

| Choice | PMCs attack scavs | Scavs attack PMCs |
|---|---|---|
| As SPT | Untouched | Untouched |
| **Balanced** (default) | 60% | 40% |
| Wiki | 100% | 100% |
| Own values | 0 to 100% | 0 to 100% |

The percentages are starting values, to be tuned with recordings. A bot that is not hostile still defends itself. **To check:** whether the game draws the chance once per group or per bot, and whether scavs accept a chance at all.

### Keeping scavs on the map

- **Least number:** at least 40% of the map's scav places should be alive until 5 minutes before the end. PMC groups never take these places.
- **Refill:** below that number the next scav wave comes after 60 to 120 s instead of 3 to 6 minutes. All distance and sight checks still count, and so do the living limit and the performance brake.
- **Not endless:** refills add at most 50% of the raid's planned scavs, so a fight cannot feed itself for the whole raid.
- **Away from the fight:** a refill appears at least 100 m from living PMC groups.
- Scavs killed by players are refilled in the same way.
- The recording notes who killed each scav (player, PMC, boss, other), so that the percentages can be tuned.

### Who should fight whom


**Reference**, from the Tarkov wiki (given by the user, 2026-12-26). It says who is an enemy at all; the setting above says how often. "Now" was read from the Customs map table and SPT's `pmc.json`; other maps can differ.

| Bot | Should attack | Should leave alone | Now |
|---|---|---|---|
| USEC | BEAR, scavs, raiders, bosses and guards, cultists, Black Division | Own squad; rogues at a distance | Scavs dropped from the list; cultists neutral; rogues always enemies |
| BEAR | USEC, scavs, raiders, rogues, bosses and guards, cultists, Black Division | Own squad | Scavs dropped from the list; cultists neutral |
| Scavs | USEC, BEAR, cultists, Black Division | Scavs, bosses and guards | USEC and BEAR neutral |
| Raiders | USEC, BEAR, Black Division | Scavs | Not checked |
| Rogues | BEAR, Black Division | USEC get a warning first | Not checked |
| Bosses and guards | USEC, BEAR, Black Division | Scavs | As wanted for Reshala; others not checked |
| Cultists | Everyone | Cultists | Not checked |
| Black Division | Everyone | Black Division | Not checked |

Rules for player scavs (karma, warnings) stay with the game. Before building, check which bot types stand for raiders and Black Division in this game version.

## Working with others

- Another spawn mod found (for example ABPS, MOAR or Better Spawns Plus): Muster turns itself off and says so.
- Fika: only the host or headless spawns. All players count for the distance checks.
- Errand: a bot that left the raid frees its place.
- Squads: all members of a group belong to one native group from the start.

## Proof first

| Question | How to find out |
|---|---|
| Can we order a group at a chosen point through the game's own spawner, with working brains and enemies? | One PMC pair by a developer key |
| Do Fika clients see such bots correctly? | The same with a client in the raid |
| What does creating one bot cost, with and without a ready profile? | Time it in the recording |
| Does removing the waves on the server leave quests, bosses and events intact? | One raid per map without Muster's own groups |

## Settings

| Setting | Default |
|---|---|
| Muster on or off | On |
| Amount of PMCs, scavs | 100%, from 25 to 200% |
| Most living bots, per map | Table above |
| Least distance to players, per map | List above |
| PMC groups later in the raid | On |
| Player scavs | On |
| Hostility between PMCs and scavs | Balanced |
| Least number of living scavs | 40% of the scav places, from 0 to 80% |
| Most refilled scavs | 50% of the planned scavs, from 0 to 200% |
| Boss chances | Unchanged; or one factor for all |
| Performance brake | On |

## Done when

- [ ] In ten raids no bot appeared closer than allowed or in sight of a player.
- [ ] The number of living bots never exceeds the limit.
- [ ] At half time a raid still has at least 60% of the bots it had after 5 minutes, unless players killed more.
- [ ] With "Balanced", PMCs do not wipe out the scavs: in ten raids the least number holds at half time, except while a refill is on its way or its limit is used up.
- [ ] No new long frame caused by spawning.
- [ ] With Muster off, or its server part missing, raids are exactly as before.

## Already built

`BotWaves` (0.9.2) brings a group of any type into a running raid at chosen spawn points: the server makes the profiles, `SpawnChoice` picks one area near the wanted place, and the game creates the bots in the same way as boss groups, past the limits for ordinary waves. Only the scripted test uses it so far (`../TEST_SESSION.md`). Proven on Interchange on 2026-12-26 with 0.9.2: ten bots of two types ordered at once all came within 4 s and stood on the ground, in every later wave as well, and the longest frames were 20 to 69 ms. Removing 25 bots in one frame took 68 ms, so bots are now removed one per tick (0.9.3). One frame of 872 ms came while ten bots appeared on Woods (0.9.4 run); Outrider used 0.03 ms of it. Its cause is unknown, so Muster should bring bots in smaller groups.
