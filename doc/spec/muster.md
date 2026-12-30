# Muster: bot placement

**State:** first part built, placement and hostility proven in raids; refill by count since 0.11.0 (held 4.9 PMCs and 19.8 scavs for a target of 5 and 20). With 0.14.1 on Customs only 4.3 PMCs on average, and at least 5 for 45% of the time. Player scavs built in 0.14.0; they came three times in that raid. See "Already built". Requirements: FR-029.

## Purpose

Decide **how many** bots of which kind appear, **where** and **when**, so that a raid stays alive to the end and nobody appears next to you.

What a bot wears and carries is a separate module, [quartermaster.md](quartermaster.md).

## What the game already does

- **Measured:** on Customs, Woods and Interchange 27 to 33 bots appear in the first minute; only up to 11 more follow in raids of 5 to 17 minutes. So the middle and end of a raid are empty.
- **Found:** the server file of each map holds the bot limit (Customs 30, Woods 35, Streets 48), scav waves, bosses and PMC groups. On Customs and Woods eight PMC groups may appear, on Interchange ten, all at the start. Each has a chance of 50 to 100%.
- **Found:** each map has a least distance to a free spawn point (10 m on Factory, 50 to 90 m elsewhere) and a limit of 2 to 8 bots per zone. **To check:** whether the first is measured from players.

## Design

**Changed while building (0.10.0): no server part.** The game itself already fills the map at the start, and its table of enemies can be changed on the client. **Measured** in 13 normal raids of 10 to 22 minutes: PMCs fall from 6-11 after one minute to 1-5 after 15 to 21 minutes, scavs from 7-22 to 3-7. So Muster leaves the start, the bosses and the game's own waves alone and only adds groups later. Outrider stays one mod, and a raid without bots cannot happen. The parts below that split the start of the raid or need a server are kept as ideas, not as plan.

Two parts, one switch:

| Part | Runs on | Job |
|---|---|---|
| **Server part** | SPT server | Takes the map's own PMC and scav waves out of the raid data when Muster is on. Leaves bosses and special events alone |
| **Raid part** | The machine that runs the AI | Plans and triggers every PMC and scav group during the raid |

If one of the two is missing, Muster stays off and the game spawns as usual. A raid without any bots must be impossible.

## Limit, start and sleep (0.15.0, not tested in a raid)

**Decided by the user (2026-12-27):** 23 to 25 bots at most, bosses included, because frames dropped from 130 to 70 or 80 per second.

- **Measured** in 5,236 windows of 5 s from the recorded raids: each living bot costs 0.16 to 0.24 ms per frame, wherever it is. Outrider itself takes 0.05 ms for all.
- **Limit:** 25 on a large map ("Most bots alive"). Scavs fill what PMCs and bosses leave free. Above the limit the farthest calm scav leaves, at least 150 m away and out of sight. The game's own limit for ordinary bots is lowered too.
- **Sleep (closer since 0.18.0):** scavs farther than 250 m from every player and 140 m from every PMC are switched off, and wake at 200 and 100 m. They also wake when a player aims within 14 degrees of them, up to 700 m away, and then stay awake for 30 s. PMCs, player scavs, bosses and snipers never sleep.
- **PMCs without a body ("ghosts"), decided against:** measured, they would save only another 0.13 to 0.37 ms per frame ([results](../tests/RESULTS.md)).
- **Start:** the game puts PMC groups as close as 24 m to each other. Groups within 200 m of another one or of a player (130 m until 0.20.0) get another place in the first moments.
- **Areas take turns:** in one raid 12 of 14 PMC refills came in the same area. An area that was used counts less.
- **PMC refills** come after 30 to 60 s, and end 15 minutes before the raid does, because PMCs then go home.
- **Player scavs** have the skill levels, character and senses of PMCs, with scav gear.
- **Bosses:** 40% of the server's chance (`bossChancePercent`). SPT's data says 75% for Killa and 50% for Tagilla.

## Refill by count (0.11.0)

**Decided by the user (2026-12-27):** refills follow the number of living bots, not the clock. The time plan and the limits further down are replaced by this section.

| | Factory | Ground Zero | Reserve | Customs, Interchange, Shoreline, Woods, Lighthouse | Streets |
|---|---:|---:|---:|---:|---:|
| Share of a large map | 0.4 | 0.64 (0.5 before 0.19.1) | 0.9 | 1 | 1.1 |
| Fewest PMCs alive | 2 | 5 (3 before 0.39.1) | 5 | 5 | 6 |
| PMCs that refills keep (0.19.6) | 2 | 6 (4 before 0.39.1) | 6 | 6 | 7 |
| Fewest scavs alive | 8 | 13 | 18 | 20 | 22 |
| Most bots of all kinds | 10 | 16 | 23 | 25 | 25 |

- Below a number, new groups come until it is reached again: PMCs in groups of 1 to 4 with 30 to 60 s between them (45 to 90 s before 0.15.0), scavs in groups of 1 to 3 with 15 to 30 s. The first pause begins with the loss, so a kill is not replaced in the same moment. Since 0.14.2 the pause is half as long while fewer than half of the wanted number are alive.
- **One PMC in reserve (0.19.6).** Refills began only when fewer than the least were alive, so every death left too few for 35 to 148 s. On Interchange at least 5 PMCs were alive for 60 to 65 % of the time after minute 5. Now a group comes when fewer than 6 are alive (`MapPlan.KeptPmcs`). A simulation with the death rate of four raids gives 95 to 97 %, and about one PMC more on average; scavs make room, because the limit of all bots stays. Factory keeps its 2.
- From 60 s after the start until 5 minutes before the end. An empty large map is full after about 5 minutes.
- Both numbers are settings (0 to 12 and 0 to 30). There is no limit per raid any more.
- All rules for places still count: far from players, out of sight, away from minefields. On small maps the distances between groups shrink with the map.
- **Measured:** a frame takes about 0.25 ms longer per additional living bot (7.3 ms with 24 bots, 9.2 ms with 32 on Interchange).
- If many bosses and starting PMCs are alive, the total limit can hold scavs below their number until some die. The report shows for how much of the raid the numbers held.

**Leaders (0.19.5, worked for the one group that came in a raid).** Our groups arrive bot by bot, so the game names no leader and the members part. When all PMCs or player scavs of a group are there, Outrider makes the first one the leader with the game's own function (`BotHandle.Lead`).

## The plan of a raid (replaced for refills)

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
| PMCs (0.19.8; before 25, 35, 25, 15) | 35 | 35 | 20 | 10 | 0 |
| Scavs | 60 | 25 | 15 | 0 | 0 |

**PMC groups since 0.19.0 (not tested in a raid):** before, 62% of the groups at the start were single PMCs, 34% pairs and 3% threes. The server part now writes the shares above into the map files (`largerPmcGroups`) and lowers the chance of every group, so that as many PMCs come as before: about 4 groups instead of 6 or 7 on a large map. Not on Factory and in the Lab. Later groups come whole even if fewer PMCs are missing; distant scavs leave to make room, and after a minute without room the group comes smaller. A later group is never larger than the least number of PMCs of the map.

**Scavs right after the PMCs (0.22.0, asked for by the user, 2026-12-28; checked with the points of nine maps, not tested in a raid).** Until then the first scavs came after 73 s, because the server part held back the game's own refill for 60 s and Muster waited as long.

- As soon as the PMC groups are at their starts (about 15 s), Muster orders a group of 1 or 2 scavs every 2 s until the numbers are reached.
- Places near hot zones, the richest loot and homes of bosses count up to three times as much (fully within 50 m, not at all beyond 150 m).
- Points at the edge of the map come last: those that see at least 140 degrees without any other point farther than 25 m (`MusterPlaces.IsAtEdge`).
- From then on the game's own refill of scavs is stopped, because it knows neither rule. Its waves of the first moment stay.
- Drawn 200 times per map: no group at the edge, 74% near a hot zone on Interchange, the next group 159 m away (median).

**Who is there at the start (0.21.0, checked on the server with 400 drawn raids per map, not tested in a raid).** The server part draws every raid anew (`RaidStarts`, `MapStarts`), from `maps` in its `config.json`:

| Map | PMCs | Scavs at the start | Bosses, % |
|---|---|---:|---|
| Customs | 8 to 10 | 5 | Reshala 30, Goons 30, Partisan 30, cultists 15, Bloodhounds 5 |
| Factory, day and night | 5 to 7 | 3 | Tagilla 30; cultists 20 at night |
| Interchange | 9 to 13 | 5 | Killa 30 |
| Lab | 7 to 9 | 0 | raiders as the server has them |
| Lighthouse | 7 to 10 | 5 | Zryachiy 100, Goons 30, Partisan 30; Rogues as the server has them |
| Reserve | 8 to 10 | 5 | Glukhar 30 |
| Ground Zero, both | 8 to 11 | 5 | from level 20 on cultists 44, Kolontay 30 |
| Shoreline | 9 to 13 | 5 | Sanitar 30, Goons 30, Partisan 30, cultists 15 |
| Streets | 7 to 10 | 5 | Kaban 30, Kolontay 30 |
| Woods | 9 to 13 | 5 | Shturman 30, Goons 30, Partisan 30, cultists 15, Bloodhounds 5 |

- Snipers come in addition. Bosses that are not listed do not come, so there is no Tagilla on Interchange.
- The game's own refill of scavs waits until second 60. Then it and Muster fill up to the numbers of the F12 menu (20 scavs, 25 bots in all on large maps).
- The map files have no place for Bloodhounds, so they take that of the Goons.

**The whole map (0.20.1, not tested in a raid).** In the 0.20.0 raid on Interchange every group that was moved landed in the south, and one found no start and stayed in the middle. Starts at the edge often have no ground for bots at the start itself. Now:

- `StartGround` looks for the nearest ground up to 110 m from every start of players from which a way leads into the map, one start at a time in the first seconds. The report of the raid says how many starts work.
- `StartRules.Rank` prefers starts at least 200 m from all players and other PMCs. Maps without that much room (Reserve, Ground Zero, Factory) get the most distant ones.
- Groups that still wait for their place do not block starts near them.
- Later PMC groups go to such starts too, about a second after their last member arrived. Only player scavs come in where player scavs do.

**PMCs start where players start (0.20.0; replaced in part by 0.20.1).** SPT puts its PMCs at starts of player scavs, some in the middle of the map. After 1.5 s Outrider moves each group to a start of PMC players: at least 100 m from other PMCs, at the usual distance from players and out of their sight, away from minefields, and only where a way leads out. Without such a place the group stays. Later groups of PMCs and player scavs come in at those starts of player scavs that ordinary scavs do not use, mostly at the edge; after two tries without a good one, anywhere as before. Shares of the groups since 0.19.8: 35/35/20/10 for 1 to 4.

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
| **Balanced** (default) | 95% (60% before 0.19.0) | 95% (40%) |
| Wiki | 100% | 100% |
| Own values | 0 to 100% | 0 to 100% |

The percentages are starting values, to be tuned with recordings. A bot that is not hostile still defends itself. **To check:** whether the game draws the chance once per group or per bot, and whether scavs accept a chance at all.

### PMC squads of the same side

**Found (2026-12-28):** SPT asks for 85% enemies between squads of one side, but the game never makes them enemies: no PMC targeted one of its own side in nine recorded raids. Two USEC squads were seen looting side by side.

**Decided by the user (2026-12-28), built in 0.19.8, not tested in a raid:** the larger of the two squads sets the chance, because more people agree less easily to let others pass.

| Larger squad | Enemies |
|---|---|
| 1 (both solo) | 85% |
| 2 or 3 | 95% |
| 4 | 100% |

`SquadDice` rolls once per pair, for both directions. A squad arrives one by one, so the roll is compared again when it grows; its largest size counts. USEC against BEAR stays with the game. "As SPT" switches this off too. **Limit:** two squads that the game puts into one native group share what they know and stay friends.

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

**0.10.0, placement tested in the game on 2026-12-26 (script on Woods, 21 minutes on Interchange). Hostility failed: 2% of pairs were enemies instead of 60%. 0.10.3 uses its own dice, proven on Customs and Woods on 2026-12-27: 65 to 68% of PMCs hostile to a scav, 38 to 39% the other way. The planner described here was replaced in 0.11.0:**

- `MusterPlanner` (Core): later PMC groups of 1 to 4, together 60% of the map's PMC places, between 15 and 60% of the raid; scav waves of 1 to 3 every 3 to 6 minutes, after 1 to 2 minutes when fewer than 40% of the scav places are filled; at most 1.5 times the scav places per raid; nobody in the last 5 minutes. Limits per map as in the table above. No new group while frames took over 25 ms for 30 s.
- `Muster` (Plugin): the place is chosen when the bots are ready. Checks 1, 2 (sight at any distance), 3, 4 and 5; scavs also keep 100 m from PMCs. Without a good place it tries again after 20 s, five times.
- `Hostility`: decides once per pair of groups with its own dice and puts the enemies into the game's list of single enemies (`EnemiesByPairLogic`), because the game's own chance per type never made an enemy (measured on Woods, 2026-12-26). PMCs and scavs are taken out of the table in the raid's map data, which is undone after the raid. With "As SPT" nothing is changed, so PMCs then rarely attack scavs first. The report shows how many pairs really were enemies.
- Off on the Lab, the Labyrinth and other maps with special rules.
- **0.14.0, not tested in a raid:** 25% of the scav groups that come after a quarter of the raid are player scavs: alone or in pairs, they roam the whole map, loot and leave through an exit. Boss chances are a setting of the server part. Muster turns itself off when it finds another spawn mod.
- Not built: profiles ordered ahead, 200 m rule for the view, settings per map.

**Found:** bots of the same side in the same zone join one native group, so a group from Muster shares what it knows. Whether it also has a leader is shown by the scripted test.

**Earlier:**

`BotWaves` (0.9.2) brings a group of any type into a running raid at chosen spawn points: the server makes the profiles, `SpawnChoice` picks one area near the wanted place, and the game creates the bots in the same way as boss groups, past the limits for ordinary waves. Only the scripted test uses it so far (`../tests/TEST_SESSION.md`). Proven on Interchange on 2026-12-26 with 0.9.2: ten bots of two types ordered at once all came within 4 s and stood on the ground, in every later wave as well, and the longest frames were 20 to 69 ms. Removing 25 bots in one frame took 68 ms, so bots are now removed one per tick (0.9.3). One frame of 872 ms came while ten bots appeared on Woods (0.9.4 run); Outrider used 0.03 ms of it. Its cause is unknown, so Muster should bring bots in smaller groups.
