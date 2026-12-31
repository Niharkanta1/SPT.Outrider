# Errand: objectives and extraction

**State:** trips and scav posts run in raids since 0.8.0. Goals, scav duties and noises run since 0.12.2 (Shoreline: 34 of 70 trips arrived). Visits to your task places never came up yet. Exits, airdrops and hot zones were built in 0.14.0. In the first normal raid (0.14.1, Customs) nobody left, because looting and noises went before leaving; since 0.14.2 leaving goes first. The next raid (Interchange) showed the real cause there: none of the 6 exits passed the check of the ground. 0.15.0 also looks up to 30 m around an exit and reports why it refuses one; not tested yet. No airdrop came and no hot zone was marked. Requirements: FR-024.

## Purpose

Bots that have a reason to be somewhere: they cross the map for a task, visit good loot spots, and leave the raid when they are done.

## What the game already does

- **Measured:** bots without an enemy hold their position 50% of the time and walk to a point 19% of the time.
- **Found:** quest zones exist in the map as named triggers (`TriggerWithId`: quest, place item and visit zones). The game can walk a bot to an exit and has a "wants to leave" time (`BotExfiltrationData`). **To check:** whether bots leave that way today. Our recordings do not tell it apart from other removals.

## Built in 0.12.0

Decided by the user (2026-12-27): a PMC always has a goal, and scavs mostly guard.

### Goals of PMCs

| Goal | Single PMC | Group | Where to | There |
|---|---:|---:|---|---|
| Loot | 40% | 36% | One of the 60 richest groups of loot on the map; the richest and those in hot zones first | The game's own looting works there for 60 to 140 s |
| Quest | 50% | 45% | A place that belongs to a task | Looks around for 20 to 60 s |
| Hunt | 10% | 18% | An airdrop that lies on the ground, the home of a boss, the six richest places, areas where bosses can appear | Moves around for 30 to 90 s |
| Overlook | 40% with a sniper or marksman rifle, before the others are drawn | the same | The highest place near an area that can be reached and has a wide view | Crouches and watches for 90 to 210 s, then loots nearby |

- **From the edge to the middle (0.19.0).** Before, PMCs chose the nearest places: in most recordings they were 45 to 100 m from their start after 5 minutes. Now they set off 3 to 10 s after they came instead of 10 to 40 s. Until a group has been at a busy place, but for 10 minutes at most, it minds long ways less, prefers goals near busy places, walks at full speed and stays only 25 to 50 s to loot elsewhere. Busy are hot zones, the six richest groups of loot and the homes of bosses.
- **Fewer stops on the way in (0.19.1, not tested in a raid).** On the way inwards a PMC stops only for noises within 20 to 40 m, and for 45 s after a stop only within 8 to 16 m. It then listens for 5 to 12 s.
- The shares were 60/30/10 before 0.19.0, and groups hunted four times as often instead of twice.
- No place for the goal: another goal. A new one follows 3 s after the last.
- Bots know where a boss **lives**, not where he is. Everybody may know of an airdrop for 15 minutes.
- Followers of a group go with their leader.
- **Leaders wait (0.19.3).** On its way a leader stops when a member is more than 60 m behind, until everybody is within 25 m: at most 45 s per trip, or 150 s while that member treats wounds.
- **Going home (0.19.8, not tested in a raid).** On the way to an exit a PMC ignores noises as it does on the way inwards, waits for members at most 20 s in all, and stops to treat itself only when it bleeds, has lost a leg or has less than 60% health.
- **Going home comes first (0.19.9, not tested in a raid).** From the time a group goes home its bots end the errand they are on, no longer search, push, flank or watch for a remembered enemy, and leave an enemy behind that nobody in the group has seen for 8 s, that has not hit them for 8 s and that they believe at least 15 m away. An enemy in sight still comes first. While all exits are closed, bots go on as before and look again every 30 s.
- **Latecomers (0.19.9, not tested in a raid).** Groups that come less than 5 minutes before the first ones go home, or later, only loot something close by, hurry, and set off after 3 minutes: not before the first groups, and by 10 minutes before the end where they came early enough.
- **Members led away again (0.45.6, not tested in a raid).** While a leader stands still, the game sends members away as soon as Errand gives them back. One that is more than 25 m away again within 90 s of its return stays crouched with its leader for 20 s, then 40 s, then 80 s.
- **Members sent away by the game (0.19.4, not confirmed).** The game sends calm members to a point far from their leader (`PcReq:goToPoint`). More than 25 m away they go back to the leader.
- An airdrop is searched with the game's own looting code (0.14.0, not tested in a raid).
- **Who goes to an airdrop (0.20.0, not tested in a raid).** When it lies on the ground, the two nearest free PMC groups or single PMCs within 600 m drop their errand and hurry there; for 5 minutes others may take their place. Going home waits for it until 10 minutes before the end of the raid, not longer. Before, only PMCs out to hunt chose it, and nobody went.

### Duties of scavs

Every 90 to 240 s a calm scav draws anew: guard 70%, roam and loot within its leash 20%, move to a place up to 200 m away 10%. That place is its new post.

### Trips on Streets (0.45.1, not tested in the game)

- **The armoured car:** the game sends every bot within 40 m of it into cover until it is gone, and it stops for minutes. PMCs and scavs now hide only when it drives and is within 12 m (`VehicleRules`, `VehicleCalm`, patch on `BotBewareBTR.ShallRunAway`). The field `_endPeriodOfIgnore` looks fitting, but that method never reads it.
- **Listening again and again:** within 45 s of one stop a PMC listens for at most 3 s (`NoiseRules.Settled`).
- **Counting:** a trip that goes on after a fight or a stop is one trip, not a new one. The report names what stopped bots on the way.

### Noises

**Measured** (Interchange, 0.11.0): after a noise the game keeps a place to check. Bots without an enemy stood still because of it for 63% of all scav time and 19% of PMC time, one of them for 8 minutes. Every new shot began that anew, and Errand had to wait.

Now a PMC listens for 10 to 25 s and a scav for 20 to 35 s, careful ones longest. Then the bot treats the noise as looked into, by the game's own function. A bot on its way stops only for noises within 40 to 80 m. Shots at the bot itself always count, and nothing is dropped within 20 s of a hit or while healing.

### Visits to your task places

Every 4 to 7 minutes one or two free bots within 450 m, mostly PMCs, go to a place of your open tasks. Items that you have to find count as places too. If none of your tasks has a place on the map, nobody is sent.

## Built in 0.14.0

Not tested in a raid.

- **Exits:** PMC groups and player scavs set off between 15 and 10 minutes before the end of the raid (since 0.15.0, decided by the user; before, from 30% of the raid on). They then stop only for enemies. On raids of 20 minutes it begins in the middle. They go to an open exit, near ones first, wait there as long as a player (5 to 30 s) and are gone without a body. Exits with a price, a switch or a car are for players. After three exits without a way they stay.
- **Exits with a switch (0.45.4, the switch worked in a raid on Reserve).** On Reserve every exit has a condition, so bots could never leave. Exits that need nothing but a switch (`WorldEvent`; there `EXFIL_Bunker` and `EXFIL_Bunker_D2`) now count: the leader goes to the first switch of the chain, works there for 4 s, and from then on the exit is open for all bots until the end of the raid. Bots choose this only when no other exit is open to them. The game's own switch and exit stay as they are, so nothing opens for players and Fika has nothing to pass on; if a player switches the exit on, bots use it at once.
- **One group per switch (0.45.5, not tested in a raid).** On Reserve all groups set off within half a minute for the same switch, met there and died. Now only the first group that chooses an exit goes to its switch, or another one when that leader is dead. The others go to the exit itself and wait there. When nobody has worked the switch after 60 s of waiting at the exit, it opens for bots anyway. The table "Ways home" of the report lists every step.
- **Exits beyond the walkable ground (0.19.7, not tested in a raid).** On Interchange no bot in 12 recordings came closer than 61 m to the railway exit or 71 m to Emercom, because the ground that bots can walk on ends there; Outrider looked only 30 m around an exit. Now it looks up to 100 m away for the nearest safe ground with a complete way to a place where the game puts bots, or takes that place itself if it is within 130 m. Bots leave there only while no player within 400 m can see them. Exits that need a flare ("flare" or "sniper" in the name) are for players if they are that far away.
- **Hot zones:** Ctrl+F9 adds the place where you stand to `BepInEx/config/Outrider.hotzones.json`. A weight from 0 (off) to 10 says how much it attracts. PMCs, most of all groups, go there.
- **Fights at a hot zone count (0.19.6; PMCs were at 6 of 7 zones in a raid).** A visit counted only when the trip ended in peace, and fights often begin right at the zone. Now every PMC within 20 m on the same floor has been there (`HotZones.IsAt`). A PMC whose trip a fight stops there has arrived: the zone rests as after any visit, and the PMC no longer hurries inwards.
- **Hot zone priorities (0.16.0, not tested in a raid):** priority 1 attracts 2 times, each step less 0.2, at least 0.5; no priority counts as 1 time. New marks get the next number. Loot within 50 m of a hot zone attracts more, by twice the pull of the zone (half of it before 0.19.0). After a visit a strong hot zone is free again sooner: 300 s for priority 1, 600 s without. The seven places on Interchange that the user marked on 2026-12-27 are built in (`HotZones`), so the headless has them too. An own entry within 15 m replaces a built-in one. F12: "Hot zones" (BuiltInAndMine, BuiltIn, Mine, Off) and "Hot zone pull" (Low half, Normal, High twice).

## Objectives

| Kind | Steps | Source |
|---|---|---|
| **Visit** | Travel, look around 10 to 30 s | Quest zones |
| **Plant or fix** | Travel, kneel 20 to 40 s, watch | Quest zones for placing items |
| **Loot run** | Travel, loot the area with Magpie | The game's loot clusters |
| **Hold** | Travel, guard a good place 1 to 4 min | Our own map data |
| **Hunt** | Move between two busy places, attack who comes | Our own map data |
| **Boss hunt** | Visit places where a boss may be. The bot does not know whether he is there | Boss zones of the map |
| **Extract** | Travel to an exit, wait, leave | Exits open for that bot |

### Places the map already has

**Found:** every map names its areas and says where bots appear in them (Customs 16, Woods 13, Shoreline 22, Streets 21 areas), with patrol routes. Task places are in the scene too. Both are read from the running game, so nothing has to be collected or copied for a first version.

### Your own task places

Decided by the user (2026-12-26): you should meet PMCs or scavs where your tasks lead you. A place with an open task of yours attracts PMC groups six times as much until one group was there, and they stay three times as long. They know the place, **never where you are**. Works for the player on the machine that runs the AI. Fika clients need a message to the host, which comes later.

### Scavs stay at their post

Decided by the user (2026-12-26). **Measured** in 25 raids: the game lets scavs wander; the median per raid is 14 to 199 m from where they appeared, the most 439 m. A calm scav further than 60 m away goes back and then guards the area within 30 m. It does not search for a lost target more than 90 m from its post. The distance can be set; 0 lets it roam. Player scavs are not told apart yet.

### Our own map data

One file per map, written by us from in-game coordinates. Per place: name, kind, position, radius, how attractive it is, how long to stay, and which floor. 15 to 40 places on a large map. **No data from Questing Bots or any other mod.** A developer key saves the place you stand on, so collecting them is quick.

## A bot's raid

1. **Spawn.** The bot, or the leader of a squad, draws two to five objectives.
2. **Go.** The first is near its start, later ones lead towards an exit.
3. **Meanwhile.** Fights and good loot interrupt it. After that it goes on where it stopped, unless more than 5 minutes have passed.
4. **Leave.** When the list is done, the bag is full, it is badly hurt without medicine, or time runs out.

### Choosing

`score = attraction x personality x direction x freshness / (1 + distance / 200 m) / (1 + others going there)`

- At most two groups go for one place at the same time; one on Factory.
- A place counts as fresh again after 10 minutes.
- **Never uses the live position of a player.** Only where an objective is, and how many bots chose it.

### Who does what

| | Scavs | Player scavs | PMCs |
|---|---|---|---|
| Objectives per raid | 0 to 1, near the start | 1 to 3, mostly loot | 2 to 5 |
| Furthest from start | 150 m | 400 m | The whole map |
| Leaves the raid | No | Yes | Yes |

Bosses, followers, snipers and other special types stay with the game.

### Moving

- Long ways by `Navigator`, in parts.
- Runs in the open, walks indoors, stops every 30 to 60 s to listen for 2 to 5 s.
- Squad members follow at 5 to 15 m, not in one line. If the leader stops, they spread out.
- No way there: two tries, then the next objective. That place stays blocked for this bot.

## Extraction

1. The bot picks an open exit that it may use, preferably near its last objective.
2. Paid, shared and train exits are ignored in the first version.
3. It waits at the exit as long as a player must, and can be shot there.
4. Then it leaves the raid with its gear. That frees a place for Muster.

| Leaves | Default |
|---|---|
| Earliest | After 30% of the raid time |
| Latest start for the exit | 8 minutes before the end |
| Spread | Bots draw their own time, so they do not all leave together |

## Works together with

- **Overwatch** always goes first. With it off, Errand gives the bot back as soon as the game has an enemy.
- **Magpie** does loot steps. With it off, they are skipped.
- **Muster** says where a bot started and counts the free place.
- The **game's own loot patrol** pauses while Errand holds a bot.

## Proof first

| Question | How to find out |
|---|---|
| Which quest zones exist on each map, and can bots reach them? | List them at raid start and test the ways, on all maps |
| How does a bot leave without counting as dead, also for Fika clients? | Try the game's own exit action on one bot |
| Do distant bots keep walking, or does the game put them to sleep? | Send one bot 400 m away from the player and watch its stand-by state |

## Settings

| Setting | Default |
|---|---|
| Errand on or off | On |
| Objectives for scavs, player scavs, PMCs | On |
| Objectives per PMC | 2 to 5 |
| Most groups per place | 2 |
| Bots extract | On |
| Boss hunts | On, for 5% of PMC groups |

## Budget

At most 0.05 ms per frame on average. An objective is chosen once, not on every evaluation.

## Done when

- [ ] On Customs, Woods and Interchange at least 70% of started objectives are finished or interrupted by a fight.
- [ ] Never more than the allowed number of groups at one place.
- [ ] A bot goes on with its objective after a fight.
- [ ] Bots leave through exits, and no Fika client sees a frozen or dead copy.
- [ ] No bot tries an unreachable place more than twice.
