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

## Without hitches

- Bot profiles are ordered from the server ahead of time, one group at a time, so that the next two groups are always ready.
- At most one bot is created per half second after the start.
- **To check:** whether creating a bot causes the freezes of 0.1 to 0.3 s that some raids show.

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
| Boss chances | Unchanged; or one factor for all |
| Performance brake | On |

## Done when

- [ ] In ten raids no bot appeared closer than allowed or in sight of a player.
- [ ] The number of living bots never exceeds the limit.
- [ ] At half time a raid still has at least 60% of the bots it had after 5 minutes, unless players killed more.
- [ ] No new long frame caused by spawning.
- [ ] With Muster off, or its server part missing, raids are exactly as before.
