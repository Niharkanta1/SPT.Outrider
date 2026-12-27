# M2 Test Guide

M2 passed on 2026-12-26. The current test is in [TEST_SESSION.md](TEST_SESSION.md).

## Finished: build 0.4.5, looser path limits

0.4.5 lets a bot lose 16 ms in a burst (was 8) and all bots together 30 ms in a frame (was 10). One hosted Interchange raid on 2026-12-26 (730 s, up to 30 bots), Trailhead on, no Outrider errors:

- Trailhead cut 1 of 213 attempts short (61 of 208 with 0.4.3).
- 10 of the 11 noted bursts found a way. The other one belonged to a bot that searched together with 10 others.
- No freeze from path searches. The slowest frames took 52 to 62 ms, when 6 to 11 bots searched at once; most of those searches succeeded.

---

## Finished: build 0.4.4, does Trailhead cost native bots their way?

Two hosted Interchange raids on 2026-12-26, Takeover test off:

| Trailhead | Off | On |
|---|---:|---:|
| Length, s | 722 | 820 |
| Outrider errors | 0 | 0 |
| Attempts with a failed search / cut short | 189 / 0 | 94 / 1 |
| Notable bursts, all of which found a way | 31 | 6 |
| Most time lost before a way was found, ms | 8.2 | 5.7 |
| Longest frame for all bot brains, ms | 28.2 | 23.9 |

- **An ordinary long way costs 5 to 8 ms of failed searches, then the game finds one.** The old limit of 8 ms per bot was right at the edge.
- **Two bots often set off in the same frame.** That happened twice with Trailhead off and lost 12.7 and 13.8 ms, more than the old limit of 10 ms per frame. The game then tries about 270 more searches, all skipped, and the bot gets no way. This fits the thousands of skips and the standing bots of the 0.4.3 raid.
- **The burst of hundreds of failures did not occur** in either raid, so how it ends without the limit is still unknown. It stays capped.

---

## Finished: build 0.4.3 on Woods and Interchange

Two hosted raids on 2026-12-26, Trailhead and Takeover test on. No Outrider errors, no freezes from path searches, no failed release.

| | Woods | Interchange |
|---|---:|---:|
| Length, s | 376 | 825 |
| Most bots at once | 33 | 29 |
| Test moves that arrived | 20 of 21 | 19 of 23 |
| Long failed paths that reached the goal when searched on | 35 of 35 | 73 of 88 |
| Attempts with a failed search / cut short by Trailhead | 41 / 1 | 208 / 61 |
| Native travel time spent standing still | 1.3% | 7.1% |

- **Long trips:** two bots each completed about 250 m across Interchange in parts.
- **Unreachable places:** none on Woods. On Interchange most are straight above or below the point the search reached, 5 to 11 m apart: the right spot on the wrong floor. Bots did stand at some of them, so at least those are reachable another way.
- **Open question:** at 166, 245 and 608 s bots stood still for 9 to 14 s while going somewhere, at the same time as `PathGuard` skipped hundreds of their searches.

---

## Finished: build 0.4.3, doors compared with native bots

One hosted Customs raid on 2026-12-26 (569 s, up to 27 bots), Trailhead and Takeover test on. No Outrider errors, no freezes from path searches, no failed release. 16 of 21 test moves arrived; the other 5 ended early.

- **Doors work.** Four held bots opened a shut door and went through (`Shut > Interacting > Open`).
- **Walking through shut doors is the game's own behaviour.** Native bots crossed 76 doorways, 29 of them while the door was shut and stayed shut. Held bots do the same now and then. Nothing to fix.
- **A long trip was completed:** 283 m, in two parts.
- One 47 ms Outrider frame came from writing the first door note. That code runs only with the Takeover test on.

### Unreachable places on Customs

From `outrider gaps` over the three raids with 0.4.1 to 0.4.3:

- The two places that failed most, about 91, 16, -50 and 468, 15, -51, are roofs where sniper scavs stand. Other bots try to reach them and cannot.
- 417, 1, 26 and 418, 1, 36 failed from some directions, but bots stood there and a search from nearer by worked.
- Customs needs no navmesh repairs. Modules should avoid goals that only a sniper can reach.

---

## Finished: build 0.4.2, doors and long trips

One hosted Customs raid on 2026-12-26 (583 s, up to 31 bots), Trailhead and Takeover test on. No Outrider errors, no freezes from path searches, no failed release. 19 of 23 test moves arrived; the other 4 ended early.

- **The spikes are gone.** After the first minute the slowest Outrider frame took 2.6 ms (13.7 ms with 0.4.1). The game's slow search was never needed.
- **Long trips:** three were started and followed 4 partial paths, but fights and native wishes ended all three. The longest covered 164 m on foot, across two parts.
- **`PathGuard` hardly touches the native fallback.** Bots had a failed search in 68 frames; in 62 a later search succeeded, 4 were cut short.
- **Doors are mixed.** The game's door code now runs for held bots: one stopped at a shut door that then started to move, before a native wish ended the test. Another stood at a shut door for 18 s, then got through while it still read Shut. The same bot went back through that place in about 1.5 s under native control, so the door itself may be unusual.

---

## Finished: build 0.4.1, long trips

One hosted Customs raid on 2026-12-26 (684 s, up to 31 bots), Trailhead and Takeover test on. No Outrider errors, no freezes from path searches, all 20 takeovers released cleanly, 13 arrived and 7 ended early because the bot had something else to do.

- **Long paths are cut short, not blocked.** Searching on from the end of 80 long failed paths reached the goal in 61 cases, in 2 to 5 parts.
- **The game already has an answer for them.** After a failed direct search `BotMover.GoToPoint` links a way through the game's own waypoints. One tested bot arrived 277 m away that way, after walking 460 m. A failed native search therefore does not mean that the bot got no path.
- **That answer is slow.** Each of the four long trips that started in mid-raid came with an Outrider frame of 12 to 14 ms.
- **Doors are still open.** Only one door was used. It was open already, and the bot passed 1.4 m from its middle while the door was in use. The game's `BottomY` is 0, so the test looked at the wrong height again.

---

## Finished: build 0.4.0, doors and movement

One hosted Customs raid (664 s) and one Factory raid (381 s) on 2026-12-26, Trailhead and Takeover test on:

| | Customs | Factory |
|---|---:|---:|
| Outrider errors | 0 | 0 |
| Freezes caused by path searches | 0 | 0 |
| Longest frame for all bot brains, ms | 21.6 | 8.6 |
| Outrider per frame, average / p95, ms | 0.007 / 0.023 | 0.003 / 0.016 |
| Test moves: arrived / ended by a fight or death | 18 / 4 | 7 / 10 |
| Test moves stuck or without a path | 0 | 0 |

- **Doors did not work.** Two bots went past a door that was shut before and after, without slowing down. The game opens doors in `BotDoorOpener.UpdateDoorInteractionStatus`, which only native actions call, so it never ran for a held bot. The bots most likely walked through the shut doors; the recording cannot show it for certain.
- **Most doors were not tested.** 24 of 30 checks found "no floor behind it", probably because the test looked at the height of the door's middle instead of the floor.
- **Doors are not the main cause of failed paths.** Of 78 failures checked, 16 ended within 4 m of a door, 12 of them open and none locked.
- **Long failed paths are probably cut short, not blocked.** Eight searches for one goal ended at five places, 91 to 120 m from the start, and bots walked between the two areas in other raids.

---

## Finished: build 0.3.1, path search freezes

Build 0.3.1 adds the first part of Trailhead: it skips native path searches that are bound to fail. Bots should move and fight as before, without the freezes seen on large maps. Doors and stuck recovery come in later builds.

## Raids to run

Customs, hosted, about 8 minutes, `Takeover test` off, Blackbox on. Use the same bot settings each time, and take part in fights: the freezes came from bots that were fighting.

| # | Trailhead | Restart first |
|---:|---|---|
| 1 | On (default) | Yes |
| 2 | Off | No |
| 3 | On | No |

Freezes depend on where the bots go, so one raid without any proves little. More raids with Trailhead on are always useful.

Collect with `deploy.ps1 -Collect` before starting the game again.

## What to look at

| Look at | Where | Good | Bad |
|---|---|---|---|
| Freezes caused by path searches | Web page, "Worth a look" | None with Trailhead on | Any long frame with most of its time in path searches |
| Time spent on searches | Summary, "Native pathfinding" | Lower per minute than with Trailhead off | Higher |
| Searches skipped | Summary, "Trailhead" | Above 0 on Customs | 0 while freezes remain |
| Outrider errors | Summary | 0 | Any |
| Possibly stuck bots | Web page | No more than with Trailhead off | More |
| Your own impression | In the raid | Bots move, take cover and chase as usual | Bots stand still in fights |

## How it decides

- The same search (start within a 2 m cell, target within a 1 m cell) is not repeated for 10 s after it failed, then for 20 s and at most 30 s.
- A bot may lose 16 ms (8 ms before 0.4.5) on failed searches in a burst, then 4 ms per second. Successful searches are free.
- After 30 ms (10 ms before 0.4.5) lost in one frame, bots that already lost time in that frame wait for the next one.
- Failures quicker than 0.1 ms are ignored: they do no harm.
- A skipped search looks to the game like any other failed one.

## Results, 2026-12-26

Three hosted Customs raids with 0.3.1 in one game session:

| | Raid 1 | Raid 2 | Raid 3 |
|---|---:|---:|---:|
| Trailhead | On | On | **Off** |
| Takeover test | Off | On | Off |
| Length, s | 554 | 536 | 370 |
| Most bots at once | 27 | 28 | 29 |
| Freezes caused by path searches | 0 | 0 | **6, of 495 to 512 ms** |
| Longest frame for all bot brains, ms | 17.6 | 27.3 | 496.1 |
| Path search time per minute, ms | 75 | 90 | 691 |
| Outrider errors | 0 | 0 | 0 |

In raid 3 a bot repeated the same burst every 3 s for 15 s, for a target about 50 m above it: 257 searches in one frame, 244 of them failed, about 2 ms each. With Trailhead on, a bot is stopped after losing about 8 ms.

Each raid had different fights, so the two raids without a freeze are strong evidence, not a repeat of the same situation.
