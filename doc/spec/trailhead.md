# Trailhead: navigation

**State:** built (M2), tested in raids. Requirements: FR-003, FR-025.

## Purpose

Stop the freezes that failed path searches cause, and move bots safely for the other modules.

## How it works

**PathGuard** protects the game from its own repeated searches. It remembers failed searches for 10 to 30 s and limits the time lost to failures: 16 ms per bot in a burst and 30 ms per frame.

**Navigator** moves bots that a module holds:

1. At most one path search per frame, through a queue.
2. Ways over 60 m are walked in parts, because one search covers only about 100 to 200 m.
3. It opens doors with the game's own door code.
4. A bot that stops getting anywhere searches again, steps aside, and gives up after a fixed number of tries.
5. The game's slow search is the last resort, once per goal.

**Parts of a long way (0.19.3).** One search covers 100 to 200 m. The end of what it found is at the edge of the search, and a second search to that point often fails. So a part ends after 85 % of the way found, and at 60 and 35 % after failures (`StageRules`).

## Known facts

- **Measured:** without it, single frames froze for up to about 0.5 s on Customs. No such freeze since.
- **Measured:** native bots hardly ever get stuck and pass shut doors by themselves, so they get no extra help.
- **Measured:** unreachable places are mostly sniper roofs (Customs) or the wrong floor (Interchange). No map needs its own navmesh so far.

## Still to do

| Task | When |
|---|---|
| Locked doors: treat as closed unless the bot has the key or the door is open | M4 |
| Avoid mines and border zones for held bots | Built in 0.10.2, not tested: a way that crosses a minefield or sniper zone is refused |
| Walk quietly, normally or at a run, as the module asks | Run is built; quiet with M6 |
| Several bots with one goal arrive at different spots | M5 |
| Gap report for the remaining maps | As recordings arrive |

## Settings

Only the module switch. The limits are internal, because wrong values cost bots their way.

## Done when

- [x] No freeze from path searches in three raids.
- [x] No held bot retries forever.
- [ ] Held bots do not enter minefields.
