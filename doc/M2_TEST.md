# M2 Test Guide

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
- A bot may lose 8 ms on failed searches in a burst, then 4 ms per second. Successful searches are free.
- After 10 ms lost in one frame, bots that already lost time in that frame wait for the next one.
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
