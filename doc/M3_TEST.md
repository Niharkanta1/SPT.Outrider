# M3 Test Guide

## Current test: build 0.6.2, the whole combat module

Play one normal raid with Trailhead, Overwatch and Blackbox on and the takeover test off. Any map, no fixed steps, but please get into a few fights. Then collect the logs before the next game start.

What is new:

- **Search:** a bot that lost its target waits 5 to 12 s, walks to the last known place, looks around and checks up to three places about 10 m further on. At most two bots per target.
- **Run to cover:** a bot shot at in the open reacts after 0.3 to 0.8 s and runs to a near place that hides it. Bold bots stand and fight until they are hit. Bots that shoot while moving are left alone.
- **Retreat:** below 35 to 55% health, depending on the bot, it runs 12 to 45 m away, then reloads and heals.

Bosses, their followers and other special types are left alone.

| Look at | Where | Good | Bad |
|---|---|---|---|
| Runs | Summary, "Runs to cover and retreats" | Mostly "reached cover" and "recovered" | Mostly "no way there", "took too long" or "native ..." |
| Hiding places | "Choices" line in the same section | "hiding" above 0 | Shows which step removes all places |
| Healing | Same table | Health after a retreat is higher | Heals 0 although Health is low |
| Searches | Summary, "Searches for a lost target" | "Saw the target", "found nothing" | Mostly "no way there" or "native ..." |
| Cost | "Slowest choice of a place" | Below 2 ms | Above 5 ms |
| In the raid | Your eyes | Bots break off, hide, come back | Bots freeze, run into fire, or do not shoot back |

## Finished: build 0.6.1

Result, Customs, 2026-12-26, 818 s, up to 29 bots, no Outrider errors, 0.014 ms per frame on average. 23 searches, 16 found the target. 8 runs to shelter: 2 reached cover, 6 were retreats, of which 1 ran to its end. No bot had more health afterwards: the game refused treatment right after the sprint, or the time limit cut it off. One scav fled at 1.2 m/s for 12 s. The first use cost 96 ms in one frame.

## Finished: build 0.6.0

Result, Interchange, 2026-12-26, 811 s, up to 30 bots, no Outrider errors, 0.010 ms per frame on average: 24 searches, 14 ended because the bot saw its target, 2 found nothing, 1 had no way there. No bot ran to cover or retreated: all 34 attempts ended with "no hiding place near", and one choice took 9.3 ms.

## Finished: build 0.5.0, what do native bots know?

Result, Customs, 2026-12-26, 617 s, up to 30 bots, no Outrider errors: a player who had moved unseen was still known exactly in 13 of 1,674 samples, average error 80 m; for bots as targets it was 19 of 452 and 16 m. Native senses stay. In none of 20 losses of a player that lasted over 15 s did the bot move 5 m towards the last known place within 15 s.


0.5.0 changes no bot. Twice a second it writes down what each fighting bot knows about its target, next to the truth. This is the baseline for Overwatch: our bots must be fairer than this, and we only need to replace what is unfair.

| # | Map | Trailhead | Blackbox | Takeover test | Length |
|---:|---|---|---|---|---|
| 1 | Customs, hosted | On | On | Off | About 8 minutes |

Please do this a few times during the raid:

1. Let a bot see you, then break line of sight and move at least 20 m to the side, quietly. Wait about 15 seconds.
2. Fire a few shots without being seen, then move away.

| Look at | Where | Fair | Unfair |
|---|---|---|---|
| Exact place known anyway | Summary, "What bots know about their target", row Player | Close to 0 of "Target moved unseen" | A large share |
| Average error then | Same table | Many metres | Below about 3 m |
| Never seen by the bot itself | Same table | Few | Most samples: the group hands out targets |

"Exact" means within 2 m. "Moved unseen" means the target went at least 5 m after everybody in the group lost sight of it. Hearing can explain a few exact hits, so the recording is checked before drawing conclusions.
