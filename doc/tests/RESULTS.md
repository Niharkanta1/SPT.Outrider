# Test results

Everything measured so far, up to 2026-12-31 and build 0.45.6. 1.0.0 ran in four raids on Customs without errors.

- 122 raids, about 24 hours, on all maps except Icebreaker. All on one computer, some of them on a Fika headless.
- Two raids had an Outrider error, with 0.12.1 and 0.18.0. The module switched itself off, as it should; both are fixed. None of the 60 raids since 0.19.8 had one.
- Many raids ran in practice mode: the player takes no damage. They say nothing about how hard fights are.

- No raid was a clean repeat of another. Differences between two raids are hints; only large ones prove something.

## How often each feature worked

Added up from the reports of 60 raids with 0.19.8 to 0.45.6 (11 hours, among them staged fights and short raids for map scans). Rules changed in between, so newer builds can be better or worse than the sum. "Good" is what the report counts as success.

| Feature | Raids | Times | Good |
|---|---:|---:|---:|
| Search for a lost enemy, saw it | 49 | 1,523 | 816 |
| Run to cover, arrived | 49 | 311 | 263 |
| Safe way to a hiding place | 10 | 202 | 168 |
| Retreat, healed or reloaded | 38 | 212 | 85 |
| Push a weak enemy | 39 | 233 | 180 |
| Go round the side | 45 | 371 | 221 |
| Work a corner, saw the target with the gun up | 18 | 222 | 121 |
| Shoot on first sight | 8 | 98 | 74 |
| Turn to an enemy close by, within a second | 12 | 511 | 332 |
| Suppressing fire | 9 | 60 | 35 |
| Grenades | 10 | 26 | 21 |
| Peek, saw the target | 47 | 188 | 65 |
| Reload out of sight | 5 | 9 | **0** |
| Cover a friend who heals | 24 | 81 | 59 |
| Calm bot treats its wounds | 41 | 184 | 149 |
| Loot a kill or a body it saw, finished | 37 | 406 | 131 |
| PMCs loot PMCs they killed, finished | 42 | 266 | **13** |
| Hot zones that had PMCs | 21 | 143 | 64 |
| Places of your tasks that had bots | 24 | 70 | 14 |
| Set off for an exit and left | 9 | 32 | 16 |
| Airdrops from which somebody took something | 15 | 18 | **0** |

- Leaving was counted on Interchange, Ground Zero and Customs. On Lighthouse five PMCs left as well, but the report missed them.
- "Trips" are not in the table: before 0.45.1 each stop counted as a new trip. In the last four long raids 54 of 112 arrived.

## 1.0.1 without Fika on Factory, two short raids (2027-01-01, 30 and 22 s recorded, practice mode off, played by the user)

- As a PMC and as a player scav. No Outrider errors, 0 living targets dropped in both.
- As a PMC: one scav kept the player as its enemy from first contact to the end and fired 3 times towards the player at close range.
- As a player scav: bots fought around the player; one BEAR and one scav fired once each in the player's direction.
- No bot went for a mounted gun, so the new rule for "runToStationary" is still unproven in a raid.

## 1.0.1 without Fika on Customs (2027-01-01, 89 s recorded, practice mode off, played by the user as a PMC)

- **Fixed in 1.0.1: without Fika, bots forgot the living player.** Once a second Outrider drops targets that have left the raid. It looked them up with the wrong number (`Id` instead of `RaidId`); in raids with Fika the lookup worked. In the only earlier raid without Fika (0.20.0, 2026-12-28) this happened 48 times, at least 43 times with the player as the target.
- Now 0 times. Role Solo, no Outrider errors. One scav fired 4 times at the player over 11 s from 57 to 74 m and kept the player as its enemy until the end of the raid; two scavs searched for the player after losing sight, one of them found the player again.
- **The user saw scavs that did not attack, and the recording agrees.** One had the player as its enemy, stood on one spot for 20 s in the game's "runToStationary" (go to a mounted gun) and was killed there by hand without a shot. Another came within 5 m in the same action without firing. Outrider did not step in, because its rule "shoot at once" left this action out. Added in 1.0.1 for enemies in full view within 30 m; NOT tested in a raid yet. Whether the two scavs could see the player is not recorded.
- Short: a few bots and one map. All other results in this file come from raids with Fika, except that one of 2026-12-28.

## 1.0.0 with SAIN and ORBIT on Customs (2027-01-01, about 1,760 s, practice mode off, played by the user)

- SAIN 5.0.0-rc5.1, ORBIT 4.0.0-rc2, PathingFixes, BigBrain. No Outrider error, no crash. Overwatch and Errand switched themselves off, Magpie was off in the settings: Outrider only placed bots (74, at most 25 at once) and never held one.
- 8.6 ms per frame on average, p95 13.4 ms, Outrider 0.014 ms. Frames say little here: the player stood in one place for about 24 minutes.
- 47 bots died, 28 of them without a recorded shot within 6 s. ORBIT ran with simulated fights for distant bots, which fits.
- PMCs walked 155 to 175 m a minute, scavs 81. Six PMCs left the raid.
- No bot fired at the player. The user played as a scav (said so afterwards; the recording does not show the side), so scavs that passed at 4 to 5 m without reacting are normal. The raid says nothing about whether bots shoot at a PMC player.
- ORBIT could not wake one distant scav on uneven ground for at least 60 s, until the raid ended.

## 1.0.0 on Customs, four raids, the last with SAIN (2026-12-31, practice mode off, played by the user)

The release build, without errors in all four. "Bursts" are what the replay mod records: shots of one bot less than 0.25 s apart count once.

| Raid | Length, s | Player died at, s | Bursts of bots per minute | Bursts in the first 3 minutes | Bots killed | Whole frame, ms |
|---|---:|---:|---:|---:|---:|---:|
| 20:12 | 526 | - | 24 | 33 | 13 | 6.5 |
| 20:23 | 454 | 223 | 28 | 60 | 12 | 7.4 |
| 22:36 | 174 | 67 | 28 | 74 | 9 | 9.5 |
| 23:00, with SAIN 5.0.0 RC5.1 and BigBrain 2.0.0 | 677 | 159 | 6 | 47 | 17 | 11.2 |

- **Outrider and SAIN run together.** Overwatch stepped back, no errors in either. SAIN counted 49 fights and 172 bullets, three fights with the player, who was killed in one. PMCs did 9 of 12 trips and looted.
- **"Nobody shoots" (report of a player) was not reproduced,** with or without SAIN. With SAIN the shooting fell to 2 or 3 bursts a minute, but only after the player's death. Why is not known.
- **Members were 77 m from their leader** on average with SAIN, against 9 m in the raid at 20:12; leaders waited 3 times in vain. One raid only.
- Not tested with SAIN: going home, because the raid ended before.
- Frame times differ too much between the raids without SAIN to say what SAIN costs.
- **No refills after the last player died** (`MusterPlaces.Score` allows no place without a living player). In the report they look like failures: "no good place". The same in earlier raids.

## Staged fights with 0.45.6 on Streets, Ground Zero and Shoreline (2026-12-31)

No Outrider errors in four raids (Streets 487 s, Ground Zero 278 s, Shoreline 567 s, Labyrinth 182 s), practice mode on. The first two hold a map scan, so their frame times do not count.

| Map | Hard Operators : Hard Raiders | Very hard Operators : easy Rookies | Normal Ghosts : hard Raiders |
|---|---|---|---|
| Streets | 2 : 0 | 1 : 0 | 3 : 0 |
| Ground Zero | 0 : 2 | 3 : 0 | 0 : 4 |
| Shoreline | 0 : 4 | 0 : 4 | 2 : 0 |

- The numbers are those left of 4. The rookies on Shoreline stood 3 m higher with cover beside them. Three fights of each kind on uneven ground say little about skill.
- Shoot on first sight 30 of 40, 0.17 to 0.27 s. Retreats only 2 of 10. Grenades 4 of 5; mostly no way to throw.
- The scan of the Labyrinth found no floor, because nothing lies above anything else there, and so measured no walls. Fixed in 0.45.7, needs one more scan.

## Raid with 0.45.6 on Lighthouse (2026-12-31, 2,045 s, played by the user, practice mode off)

- No Outrider errors, no native errors. 79 bots, at most 25 at once. Frames 9.8 ms on average, Outrider 0.06 ms (p95 0.20, one frame of 77 ms).
- **PMCs go home and get out.** Two groups set off at 1,817 and 1,845 s and walked 250 to 300 m to the Northern Checkpoint. All five PMCs still alive (bots 45, 48, 49, 44, 46) left there between 1,960 and 2,014 s. The report counts 0, because the game's own layer "Exfiltration" takes the last steps and Outrider does not see the end of the trip.
- Healing that the game does not begin: 3 times, all sent on (the two that can be read were bot 14). The head stood at 0% and counted as damaged, so the game wanted surgery again and again without beginning it. This may also be what held Faupi on Reserve.
- Members led away again and kept with their leader: 9 times. Trips 23 of 39. Retreats 11 of 17. Shoot on first sight 11 of 12, 0.22 s. Surgery 9 of 10. Hot zones 3 of 7. Grenades 3 of 3.
- PaperMaps 0.5.3: the train was awaited, arrived, stood and left. The stop worked out from the rails lay 7 m from the real one.

## Raid with 0.45.6 on Lighthouse (2026-12-31, ended by a freeze after 352 s)

- **Freeze explained: the BepInEx console window.** Its title began with "Select": after a click into it, Windows holds back everything written to it. The dump shows the main thread in `NtWriteFile`, called by the game's own `Debug.Log` in `BotHeadData.UpdatePatrolState`. The game used no processor time. Neither Outrider nor the map scan, which had ended before, was at work. The console window is now off in the user's game (`BepInEx.cfg`, `[Logging.Console]`).
- The map scan took 236 s and is complete, with 13 floors and the water.
- Too short to judge bots; exits are still untested.

## Raid with 0.45.5 on Reserve (2026-12-31, 1,494 s, played by the user)

- No Outrider errors, no native errors, 64 bots, at most 23 at once. Frames 8.3 ms on average; Outrider 0.41 ms on average with the map scan (Ctrl+F11) in it, p95 0.17 ms.
- **Exits: not tested.** The raid ended 6 s before bots begin to go home. Two exits with switches suit bots: D-2 at -117 -14 22, hermetic door at -58 -7 78.
- **Katto (USEC, bot 7) walked back and forth** between 1,265 and 1,494 s, on the stairs around 90 -3 -170. This was not about an exit. The leader stood in the game's "heal" for 210 s without a treatment (and for 125 s from 1,031 s on). Outrider brought Katto back to the leader 9 times, 7 of them within a minute of the last, and each time the game led Katto away again. Between 759 and 1,263 s it was the game's own fighting around the same stairs.
- Why the game wanted to heal and did not begin is open: no treatment was running, and no shots were recorded near by. The wounds are not in the recording. 0.45.6 works around it and writes the cause into the report. In the earlier recordings looked at, no bot stood like that without a treatment for more than 40 s, but several of them hold no decisions.
- Shoot on first sight 7 of 15, 0.28 s on average. Retreats 9 of 19. Trips 7 of 16. Hot zones 8 of 9.

## Raid with 0.45.4 on Reserve, on the headless (2026-12-31, 2,233 s, practice mode off)

- No Outrider errors, no native errors, 104 bots, at most 23 at once. 60 frames a second on the headless; Outrider 0.117 ms per frame on average, once 285 ms; slowest frame 829 ms. When and why is not known, because decisions were not recorded.
- **Switch exits: the switch works, nobody got out.** Two exits suit bots now (hermetic door and D-2). 7 times somebody set off for an exit, one bot worked a switch (`EXFIL_Bunker`), 0 left. By the recording of the user's game the PMC groups set off between about 1,840 and 1,870 s and came from two sides to the middle of the map (around 0, -7, 0), where the user also was. 7 PMCs died there or close by between 1,905 and 1,990 s, the last one at 2,099 s on its way south towards the door. So all groups probably went to the same switch and met there; the place of the switch was not recorded.
- Hot zones: 9 of 9 had PMCs (4 of 9 before). Trips 22 of 42. PMCs ran 49 % of the time.
- Shoot on first sight 17 of 21, 0.37 s on average, 0.70 s at most. Shoot at once 63 of 80. Suppressing fire 10 of 18. Going round the side 15 of 26. Pushes 8 of 11. Corners 2 of 4.
- Retreats 8 of 15, 1 died within a second. Safe way 34 of 37. Reload out of sight 0 of 3. Peeks 2 of 11. PMCs loot PMCs they killed 0 of 10.
- **Fewer scavs than ordered:** 7 of about 90 did not come (5 in the raid before). The game logged 8 "generate profile with same id" in both raids, so it probably gets some bots twice; not proven. Missing ones are ordered again half a minute later. Scavs 15.3 on average, enough for 67 % of the time.

## Raid with 0.45.3 on Reserve, on the headless (2026-12-31, 1,183 s, practice mode off)

- No Outrider errors, no native errors, 73 bots. The headless ran at 60 frames a second; its slowest frame took 145 ms. Outrider took 0.108 ms per frame on average, 34 ms at most.
- The user reported a freeze. In the raid there was none of about a second or more on either side: the recording of the user's game has no gap above 0.57 s after the start (it writes twice a second) and its clock matches the real time. When the freeze came is open; loading took 2.5 minutes, and the computer had under 3 GB of memory free with both games running.
- Shoot on first sight: 7 of 8 fired, 0.24 s after the first clear sight, at most 0.35 s (1.06 s in the case on Streets that led to 0.45.3). Work a corner: 4 of 4 saw the target with the gun up, 4 leaned, 3 shot ahead. The recording was off on the headless, so whether they leaned to the right side is not checked.
- Retreats: 11 of 16 good, 0 died. Safe way 27 of 36. Suppressing fire 3 of 5 fired. Reload out of sight 0 of 2. Grenades 3, 2 good. Peek 1 of 6.
- Trips: 2 of 15 arrived; 43 stops were an enemy. Hot zones: 4 of 9 had PMCs.
- Going home: never. Outrider found no exit on Reserve that suits bots, all six are "only for players". The raid also ended before it was time.
- From 941 s on the server sent no bots in 4 of 7 orders, no reason given. Scavs were enough for 55 % of the time.
- One native exception while a bot healed ("item that doesn't have a parent"), and the matching errors of Fika in the user's game.

## Raid with 0.45.2 on Streets (2026-12-31, 1,359 s, played by the user, practice mode off)

- No Outrider errors, no native errors; Outrider took 0.071 ms per frame on average, once 93 ms in one frame when the player died (cause: the step "once a second"; probably the report that is written then).
- The user died after 1,124 s to a hard PMC (bot 49) that worked a corner. It saw the user 3.7 m away at about 1,123.1 s. Outrider gave it back to the game in the same moment, and the first shot came after 1.06 s. It did not shoot ahead, because its news were 8.6 s old and the limit was 8 s.
- `AngleRules.Lean` leaned by the walk instead of the look, so to the wrong side in all 4 leans. Both fixed in 0.45.3, not tested in the game.
- PMCs, first clear line to the shot: median 1.1 s, 90 % within 5.6 s.
- Trips: 27 of 26 counted trips arrived. The armoured car: 7 bots did not wait for it. Six hot zones all had PMCs.
- Retreats: 4 of 14 good, 7 died. Safe way 24 of 26. Suppressing fire: 3 of 7 fired. Reload out of sight: 0 of 1. Grenades: 4 thrown. Going home: never, the raid ended too early.

## Raid with 0.45.0 on Shoreline (2026-12-30, 1,310 s, played by the user, practice mode off)

- No Outrider errors, no native errors; Outrider took 0.038 ms per frame on average.
- Knight, Big Pipe and Birdeye killed 6 of 13 PMCs in the first four minutes.
- One PMC died on a mine after 21 s: its group was placed 6 m from the minefield west of the village and spread into it. Since 0.45.1 starts keep 20 m away from mines where possible.
- No refill found a place after 795 s, because the player was dead; Muster places nobody without a living player.
- Trips: 11 of 37 arrived, PMC tasks 0 of 5.
- New parts of 0.45.0, too few to judge: safe way 4 of 6 good; one retreat, the bot died; suppressing fire once, no bullet fired; reloading out of sight never.

## Why trips failed on Streets (2026-12-30, from the recording of 0.44.1)

| What PMCs did | Share of their time, Streets | Woods |
|---|---:|---:|
| Had an enemy | 39 % | 21 % |
| Walked Outrider's ways (own trip or after the leader) | 22 % | 44 % |
| Stood and listened to noises | 12 % | 6 % |
| Hid from the armoured car | 4 % | 0 % |

- Of 37 stops on the way, 17 were an enemy and 8 the armoured car. Every hiding began 36 to 41 m from it; a group of three stood 88 to 95 s, because the car had stopped.
- A trip counted anew after every stop, so "5 of 45" looked worse than it was.
- Changed in 0.45.1, not tested in the game: see "Trips on Streets" in `doc/spec/errand.md`.

## Raid with 0.44.1 on Streets (2026-12-30, 1,206 s, played by the user)

No Outrider errors. Practice mode and "Bots ignore you" were on for at least a part of the raid, so this shows fights between bots only.

| | Result |
|---|---|
| Search, saw the target | 14 of 27 |
| Retreat, healed or reloaded | 6 of 7; nobody died, but 4 of the 7 ended below 57% health (8, 37, 47 and 56%) |
| Stuck treatments | 2, no surgery among them; 11 old timers were ignored |
| Work a corner | 19 of 27 saw the target with the gun up |
| Turn to an enemy close by | 36 of 61 looked there within a second |
| PMCs run on their way | 48% |
| Trips that arrived | **5 of 45**; PMC tasks 0 of 9 |
| Scavs alive after 5 minutes | 3.6 on average |
| Outrider per frame | 0.05 ms of 10.5 ms |

- Head hits of skilled PMCs stay rare: hard 3 of 40 bullets, very hard 0 of 22.
- Why so few trips arrive is unknown.

## Raid with 0.44.1 on Woods (2026-12-30, 940 s, played by the user)

No Outrider errors. Practice mode was on and "Bots ignore you" was on for at least a part of the raid, so this shows fights between bots only.

| | Result |
|---|---|
| Search, saw the target | 14 of 17; the other 3 changed to another target |
| Retreat, healed or reloaded | 6 of 7; none died within a second of setting off |
| Stuck treatments | 0 (10 and 2 in the two raids with 0.43.0); 5 old timers were ignored |
| Surgery | waited for the end of a fight 16 times; one operation recorded, none broken off |
| Whole treatments without effect | 2 of 19, made good |
| Grenades | 2 thrown at an enemy, none to get away |
| Turn to an enemy close by | 8 of 17 looked there within a second |
| Enemies kept that the game would have forgotten | 1; 69 new rough places |
| Trips that arrived | 25 of 50; PMC tasks 0 of 4 |
| Outrider per frame | 0.03 ms of 6.4 ms |

- **Bots went back into the fight badly hurt.** Of the 6 retreats that ended as "recovered", 5 ended below 56% health (44, 54, 55, 16 and 51%). Likely cause: surgery was still forbidden, so nothing counted as left to do.
- **PMCs die on the move:** 12 PMCs died, 5 of them while walking and shooting in the open ("attackMoving", an action of the game), 2 on a run to cover. All 12 had fired in their last 15 s.
- Two scavs of one group went on looting for 15 s although they had an enemy. Seen once.
- Changed in 0.45.0, not tested in the game: see "Safe ways, reloading and suppressing fire" in `doc/spec/overwatch.md`.

## Surgery in the middle of a fight (2026-12-30)

23 surgeries in three recordings (Ground Zero with 0.38.4, Customs with 0.41.1 and 0.41.2):

- 8 began within 35 s after the bot had seen an enemy; four of them after 1, 2, 4 and 16 s, the others after 25 to 30 s or with others fighting close by.
- **The three earliest had no enemy at that moment**, and Outrider's rule took "no enemy" for "safe".
- Changed in 0.44.0, not tested in the game: what counts is the last fight, shots of anybody within 60 m, and an enemy within 25 m.

## When bots lose their enemy (2026-12-30)

Every moment in four recordings (Ground Zero and Customs, 0.38.4 to 0.41.2) at which a living bot had an enemy and then none:

| Time since the group saw it | Enemy alive | Enemy dead or gone |
|---|---|---|
| Below 5 s | 6 | 178 |
| 5 to 45 s | 0 | 23 |
| 45 to 60 s | 119 | 3 |
| Longer | 24 | 6 |

- **The game forgets a living enemy after about 50 s**, not after seconds. Its setting is 52 s for most bots. "No enemy" right after a fight nearly always means that the enemy is dead. An earlier note here said otherwise; it was wrong.
- The 6 early cases were all a human player; the reason is unknown.
- Changed in 0.44.1, not tested in the game: see "Sixth sense" in `doc/spec/overwatch.md`.

## Two normal raids with 0.43.0 (2026-12-30, played by the user)

No Outrider errors in either.

| | Customs, 776 s | Factory, 422 s |
|---|---|---|
| Search, saw the target | 35 of 62 | 33 of 109 |
| Retreat, healed or reloaded | 2 of 4 | 1 of 2 |
| Work a corner, saw the target | 3 of 5 | 15 of 25 |
| Peek, saw the target | 0 of 2, 59 left out as useless | 5 of 9, 217 left out |
| Stuck treatments, surgeries among them | 10, 6 | 2, 1 |
| Head hits of very hard PMCs | 0 of 11 | 10 of 19 |
| Slowest choice of a place, average | 5.4 ms, 0.73 ms | 0.29 ms, 0.24 ms |

- No bot died within a second of setting off on a retreat, but 6 retreats are too few to judge.
- The stuck treatments are the ones that 0.43.1 should prevent; that build was not installed yet.

## Why treatments hang (2026-12-30, from the recordings since 2026-12-29)

- **The game forgets a timer.** With every first aid it sets one that stops first aid after 30 s, and never takes it back. When it runs out during a later treatment, it brings the weapon back into the hands. The bot then waits for an end that never comes.

| When such a timer ran out during it | Hung or cut short | Otherwise |
|---|---|---|
| Surgery | 32 of 41 hung | 4 of 61 hung |
| First aid | 32 of 32 cut short | |

- **First aid right after a finished surgery hangs too:** 22 of 30 begun at once. Of those begun later, some within 4 s hung, none after 4.8 s (few cases).
- The wait for free hands (0.29.5) helped only by chance, because the timer was the main cause.
- Changed in 0.43.1, not tested in the game: old timers are ignored, and first aid waits 5 s after a surgery.

## Staged fights on Factory, 0.43.0 (2026-12-30, 444 s, automatic, twice three fights)

- No Outrider errors.
- **The new retreats are not proven.** Only 2 took place: one healed (2 treatments, 19 s), the other ended after 8.6 s when the fight was over. None was found or hit, and no bot had to move on to a second place, so that part has not run in the game yet.
- Places against several known enemies hid the bot from all of them in 5 of 5 choices.
- **The slowest choice of a place took 12.1 ms**, against 0.5 to 0.7 ms on Factory before (up to 10.4 ms on other maps). Whether that was a single first call or happens often is unknown. The search was then limited to 4 more places after the first good one, and the report now gives the second slowest and the average; not run yet.
- Head hits: PMC very hard 8 of 68, hard 6 of 186, normal 1 of 102, easy 2 of 100. Work a corner: 16 of 33.

## Staged fights on Factory, 0.42.1 (2026-12-30, 460 s, automatic, twice three fights)

- No Outrider errors. **The recorder of Outrider 3D Replay 0.6.0 ran in the game for the first time:** 445 s, 62 bots, shots, kills and what Outrider made each bot do; the server serves the raid in 2D and 3D. The headless is not tested.
- **"Aim for the head" now has an effect.** Cause of the failure before: the game aims at the middle of the body whenever it can hit it and never reads the part that was set. The aim point was on the head in 624 of 1,297 looks after such a choice.
- Bullets on the head: very hard PMCs 7 of 63 (11%), hard 5 of 226 (2%), normal 0 of 52, easy 1 of 51. On Customs before the fix: very hard 1 of 18, hard 0 of 41. Few bullets, and the spread stays as it was. Bosses have not been tested with the fix.
- "Work a corner": 33 times, 16 saw the target with the gun up. Retreats: 3, none good.
- Winners: hard Operators against hard Raiders 1 to 1, very hard against easy 2 to 0, normal against hard 1 to 1.

## 0.41.2 on Customs (2026-12-30, 671 s, played by the user)

- No Outrider errors, 43 bots, at most 25 at once. No corpse errors in the game log.
- "Work a corner": 11 times, 8 with the target in sight and the gun up, held the angle first twice, one bot died. In 0.41.0 most had no way there.
- "Go after your steps": 2 times, both saw the player. The first time that it came up.
- **"Aim for the head" does not work:** 80 of 237 choices were the head, but bosses and guards hit it with 0 of 43 bullets and PMCs with 1 of 63. The counter works now (scavs hit players in the head with 2 of 4), so the game probably does not follow the choice.
- "Cover a friend who heals" never came up. 5 stuck treatments were ended, 2 of them surgeries.

## 0.41.1 on Customs (2026-12-30, 1,308 s, practice mode off, played by the user)

- **No crash:** the player died at about 740 s and the raid went on for more than nine minutes to a normal end. The report was also written at the death (one frame of 91 ms). No Outrider errors; 0.07 ms of 7.5 ms per frame.
- **Corners:** 27 times, 5 good. 16 ended with "no way there": no whole path to the enemy, and the bot stood for about 4 s. Nobody held an angle. All were PMCs; none was against the player. Covering a healing friend failed the same way in 11 of 12 cases. Changed in 0.41.2.
- **Aim for the head:** 80 of 268 choices. The count of head hits is wrong (0 of about 120, although three bots died of head shots by bots). Changed in 0.41.2, so whether the game obeys is still open.
- **A scav bled to death while switched off** (383 s): the game could not make its corpse and logged errors. The same error is in logs of 2026-12-28 and 2026-12-29. Changed in 0.41.2.
- **PMCs running:** 52 % of the looks, stamina 90 % on average.
- **PMCs alive after five minutes:** 5.9 on average. Partisan was the only boss and died to a BEAR at 158 s.

## 0.41.0 on Customs (2026-12-30, 697 s recorded, practice mode off, played by the user; the game crashed)

- **Crash:** the player died at 421 s and then watched bots. The game ended at about 697 s while switching to another bot, without an error in any log and without a crash file, so there is no raid report, only the recording.
- **Sleeping scavs never woke after the death:** 7 of 20 bots were switched off until the end. A BEAR squad shot at one of them (bot 38) for more than three minutes. A camera on such a bot is switched off too; that this ended the game is likely, not proven. Changed in 0.41.1, not tested in the game.
- **PMCs running (0.40.0):** without an enemy, on Outrider's ways, 54 % of the moving time faster than 3.6 m/s.
- **Corners (0.41.0):** four times, all PMCs; one of them against the player (bot 9, for 6 s from 3 to 10 m away), killed by the player 3 s later. No Knight squad; the only boss was Partisan. Hits on heads were not saved, because the report is missing.
- **Outrider errors:** none in the log. Outrider took 0.04 ms of 6.7 ms per frame.

## 0.39.1 on Customs (2026-12-30, 1,872 s, practice mode off, played by the user)

No Outrider errors, 7.8 ms per frame.

- **PMCs walked:** calm PMCs ran 5% of the time they moved (measured from their positions), and 0 to 2% on most of Outrider's own trips. Changed in 0.40.0, not tested in the game: about half of the time, as far as their stamina allows.
- **Scavs:** aimed in 0.7 s at up to 50 m instead of 0.9 s, first sight to first shot 2.2 s instead of 4.4 s. Bots that had lost the player heard steps 18 times and went after them 3 times, once with success. Calm bots noticed 28 times that they were shot at.
- **Three bosses, killed by the player:** Knight, Big Pipe and Birdeye ran at the player round corners (native `runToEnemy` and `goToEnemy`, which never shoot) until 3 to 12 m. Knight fired no shot in his last minute, Big Pipe four from 67 m and none close up, Birdeye one. Changed in 0.41.0, not tested in the game.
- **PMCs alive after five minutes:** 5.3 on average for a target of 5, six later groups between 505 and 1,140 s.
- 25 of 93 trips got there.

## 0.38.4 on Ground Zero (2026-12-30, 742 s, practice mode off, played by the user)

No Outrider errors, 6.0 ms per frame, 0.03 ms of it Outrider. The user found scavs deaf and harmless and met no PMC.

- **Scavs:** at least 12 were killed by the player. Nearly all of them already had the player as an enemy, but steps were only told to bots without an enemy: 2 times in 12 minutes. Unseen at 30 to 50 m they acted on news 36 s old (median), 19 m off, and mostly held their position. One stood still while the player ran at it from 43 m to 11 m.
- Scavs aimed for 0.9 s, PMCs for 0.3 s at up to 50 m. First sight to first shot: 4.4 s for scavs, 1.5 s for PMCs (medians).
- **PMCs:** ten came, all in the north, while the player was in the south. They fought each other, six died, and one passed 29 m from the player unseen. Four were left, which is just the number that refills keep on this map, so no new ones came.

Changed in 0.39.0, not tested in the game: bots that lost their enemy hear steps and go there, scavs search sooner and up to four at once, more of them are aggressive, and they aim faster and better.

## Staged fights on Factory, 0.38.4 (2026-12-30, 326 s, four USEC against four BEAR)

| Fight | USEC | BEAR | Winner | Left | Took, s |
|---|---|---|---|---:|---:|
| 1 | Hard, Operators | Hard, Raiders | BEAR | 3 of 4 | 71 |
| 2 | VeryHard, Operators | Easy, Rookies | USEC | 4 of 4 | 42 |
| 3 | Normal, Ghosts | Hard, Raiders | BEAR | 1 of 4 | 106 |

- No error of Outrider; 5.46 ms per frame on average.
- Nobody shot during the countdown. Two bots shot half a second before it, while the last ones were still arriving.
- No bot was killed by a friend; 28 hits on friends did no damage. One USEC died of its own grenade, the second such death in six fights.
- Surgery waited for the end of a fight 13 times. One surgery took place, it worked and nobody was hit during it.

### The same fights again, 0.38.4 (2026-12-30, 336 s)

| Fight | USEC | BEAR | Winner | Left | Took, s |
|---|---|---|---|---:|---:|
| 1 | Hard, Operators | Hard, Raiders | USEC | 3 of 4 | 49 |
| 2 | VeryHard, Operators | Easy, Rookies | USEC | 2 of 4 | 114 |
| 3 | Normal, Ghosts | Hard, Raiders | USEC | 1 of 4 | 55 |

- No error of Outrider; 5.47 ms per frame on average. No bot was killed by a friend or by itself; 2 hits on friends did no damage.
- Three shots fell during the countdown of the first fight, none before the other two.
- Surgery waited for the end of a fight 18 times; of 2 surgeries one worked and one was interrupted by a hit. Three stuck treatments were ended.
- Both retreats failed to heal or reload, as in the run before.

## Staged fights on Factory, 0.38.3 (2026-12-30, 282 s, four USEC against four BEAR)

| Fight | USEC | BEAR | Winner | Left | Took, s |
|---|---|---|---|---:|---:|
| 1 | Hard, Operators | Hard, Raiders | USEC | 2 of 4 | 61 |
| 2 | VeryHard, Operators | Easy, Rookies | BEAR | 1 of 4 | 82 |
| 3 | Normal, Ghosts | Hard, Raiders | USEC | 3 of 4 | 33 |

- No error of Outrider; the whole frame took 4.98 ms on average.
- The levels arrived: reaction time 0.07 to 0.11 s for VeryHard and about 0.42 s for Easy. One fight of each kind says nothing about who wins on average.
- **The fights were not fair.** The waiting fighters shot before the signal: 2, 5 and 8 recorded bursts. Fixed in 0.38.4.
- A BEAR was shot in the head by its own side in fight 2, another BEAR died of its own grenade in fight 3. In all recordings kept, 6 of 256 kills by bots hit the own squad and 3 the bot itself; 28 more were between squads of the same side, which may be enemies.
- Of 5 surgeries, 3 ended with a hit and one hung. In all recordings kept, 17 of 83 surgeries begun within 20 s of seeing an enemy were interrupted by a hit, and 31 restored the part; of 101 begun later than 60 s, 6 and 52. Since 0.38.4 surgery waits.

## 0.38.1 on Customs (2026-12-30, 806 s, practice mode on for a part, played by the user)

- No error of Outrider, 56 bots, at most 25 at once. Outrider 0.094 ms per frame on average, whole frame 9.15 ms.
- 132 frames over 50 ms, 12 of them because of Outrider, the longest 4.5 s. Most of them began at 558 s, in the minute in which maps were being drawn on the same computer with three programs at once. **Do not compare the frame times of this raid with others.**

## 0.36.0 on Shoreline, Factory and Customs (2026-12-30, played by the user)

| Map | Outrider errors | Whole frame, average ms | Frames over 50 ms (because of Outrider) | Calm bots noticed shots | Friends warned |
|---|---:|---:|---:|---:|---:|
| Shoreline | 0 | 6.62 | 104 (79) | 8 times, 4 bots | 2 |
| Factory | 0 | 4.98 | 15 (0) | never | 0 |
| Customs | 0 | 8.74 | 16 (0) | 8 times, 3 bots | 3 |

The map was scanned during the raid on Shoreline, which very probably caused the 79 frames. What the bots did after they noticed the shots is not checked yet.

## 0.35.0 on Woods (2026-12-30, 558 s)

- 32 bots, no error of Outrider, 0.028 ms per frame on average (whole frame 6.07 ms). 39 sniper zones, 25 minefields and 4 passages recorded.
- An aggressive PMC (bot 3) kept walking to its loot while a guard of Shturman shot at it from 36 to 40 m: shots at 342.9, 345.7 and 351.2 s. The game reported "under fire" only at 351.3 s, never named an enemy, and the bot went on to its loot at 363.4 s. It never shot back.
- Fixed in 0.36.0. Checked on 12 recordings only (from above, without heights): the new rule notices the first shot, and stops 0 to 6 errands per raid. Not yet tested in a raid.

## The Lab and Terminal (0.34.0, 2026-12-29 and 30)

- The Lab, 301 s: 8 of 8 PMCs, no raiders. The map file of the server has none at the start: the first group may come after 300 s (60%), one after 900 s (60%), the others when a player uses an exit. The raid was over before the first could come.
- Terminal, 307 s, opened with `openTerminal`: loads, 55 bots of the map's own story came, at most 29 at once, no Outrider error. No exits were found for bots.
- Ctrl+F11 on Woods, Customs, Reserve and Shoreline: the ground has its colours again.

## Starts on eight maps (0.33.0, 2026-12-29, the short raids of the map scans, 64 to 257 s)

| Map | PMCs drawn and came | Closest two squads after placement, m | Nearest PMC to the player, m | Bosses and others that came |
|---|---:|---:|---:|---|
| Ground Zero 21+ | 9 of 9 | 72 | 108 | Kolontay with 2 guards |
| Factory, day | 6 of 6 | 52 | 45 | none |
| Streets | 9 of 9 | 206 | 232 | Kaban with 6 guards, 2 snipers |
| Woods | 11 of 11 | 360 | 468 | Goons |
| Customs | 10 of 10 | 185 | 258 | none |
| Reserve | 8 of 8 | 327 | 170 | none |
| Lighthouse | 10 of 10 | 390 | 387 | Zryachiy, 7 Rogues |
| Shoreline | 10 of 10 | 494 | 534 | 2 of the type `sentry` |

All PMCs were there within 13 s, whole squads close to their leader (at most 27 m). Icebreaker has its own 8 Rogues; Outrider leaves it alone. No later groups in raids this short. Not covered: the Lab, Labyrinth, Terminal, Factory at night, Ground Zero for beginners.

## 0.33.0 on Ground Zero (2026-12-29, 257 s, practice mode on)

| Question | Result |
|---|---|
| Errors | None of Outrider, PaperMaps 0.1.1 or Outrider 3D Replay 0.3.0 |
| Names | All 25 bots and the player recorded, all in Latin letters |
| Cost | Outrider 0.03 ms of 6.3 ms per frame |
| Error of the game | 147 times within 1.2 s in `ForcedForHelpAssaultLayer.RecheckCoverData` (empty cover place): scav 22 (`HelpExtended`, `runToCover`, no module held it) stood still for that time |
| Retreats | 0 of 4 healed or reloaded; three were found by the enemy, one bot was removed at the end of the raid |
| Surgery | 4 under the game, 2 helped, 2 interrupted by a hit |
| Hitches | 19 frames of about 65 ms with a memory clean-up of the mods' runtime, every 4 s from 81 to 110 s and from 153 to 206 s. The raid on Interchange with 0.29.3 had 101, also in spells, before PaperMaps existed. Outrider allocates 0.6 KB per frame, too little to explain them. ModProfiler and Satellite were installed; not proven which mod it is |

## 0.32.0 with the map scans (2026-12-29, Ground Zero and Interchange, short)

| Question | Result |
|---|---|
| Ctrl+F11 with the search for water | Works: 27 s on Ground Zero, 82 s on Interchange. Ground Zero has one pond; everything else on both maps is puddles painted on the ground |
| Pictures from outside | The ground was up to 7 m out of place near the edges of the photo tiles, because the camera aimed 200 m above the roofs. Fixed in 0.33.0, not tested in the game; the maps that come with the mod are corrected |
| Paper map (PaperMaps 0.1.0) | Opened, then switched itself off with an error when the whole sheet was in view. Fixed in 0.1.1 |
| Recorder of Outrider 3D Replay 0.2.0 | Stayed off while Blackbox recorded, as it should |

## 0.31.1 on Ground Zero (2026-12-29, 1465 s of a raid of 1800 s, practice mode on for a part)

- No Outrider error. 6.61 ms per frame, Outrider 0.03 ms. 52 bots, at most 16 at once.
- Surgery that waits for free hands (0.29.5): partly better. 5 of 9 operations restored the part: 5 of 6 under the control of the game (the sixth was broken off by a hit; 54 of 165 before), but 0 of 3 while Outrider held the bot: 23.8 s, 18.6 s and 0.4 s long. The report calls 7 of 9 helpful, because it also counts a used-up part of the kit. It waited 32 times; no surgery had to be ended as stuck.
- The scan with Ctrl+F11 (0.31.1) took 30 s and caused 77 long frames in the first minute. Without it 50 frames over 50 ms were left in 24 minutes, none because of Outrider; the two longest (198 and 283 ms) lie in the last 6 s.
- PMCs: 9 at the start, 3 came at 330 s and 2 at 541 s; all 14 died, the last at 1263 s. At least 3 were alive in 46 % of the time after 5 minutes. After 900 s none come any more, because everybody goes home 15 minutes before the end; on a map of 30 minutes that is half of the raid.
- 2 player scavs left by the Nakatani stairs. 7 trips of PMCs to exits, none arrived.
- Stuck first aid ended 3 times (bots 7 and 4 among them); cancelled first aid that still counted cleared 5 times.
- "Avoid cover where another bot just died" and "Left a body because of shots" never came up.

## 0.29.3 on Interchange (2026-12-29, 2102 s, practice mode on for a part)

- No Outrider error. 6.63 ms per frame, Outrider 0.03 ms. 58 bots, at most 25 at once. Longest frame of Outrider 609 ms, from the map photos.
- "Cover a friend who heals" for the first time: 6 times by 4 bots; 5 ended because the guard saw the enemy, 1 because the friend was ready; 3 times no place with a view. Whether the friends survived because of it is not recorded.
- "Leave cover that hides nothing": 5 of 5. "Avoid cover where another bot just died" and "Left a body because of shots" never came up.
- Exits have their names of the game (Emercom Checkpoint, Railway Exfil and four only for players). Three bots left by exits: 2 USEC by Emercom, 1 player scav by the railway.
- Map pictures: 13.8 MB in JPEG quality 65, so not half the size as expected. The ground of the south-east quarter is missing, because the game does not draw far ground; changed in 0.29.4.
- Glass: 71 samples of near bots that did not see the player, glass alone in none.
- Surgery: bot 35 had seven operations on its left arm between 658 and 850 s, and the arm was still destroyed. In all recordings 111 of 165 operations under the control of the game left the part destroyed, but only 10 of 44 under that of Outrider. Cause found: surgery that begins the moment first aid ends hangs. Of the operations without a hit, 39 of 42 begun at once after first aid failed, but only 1 of 16 without any treatment in the minute before. Good ones took 18 to 20 s and one use of the kit. Changed in 0.29.5, not tested.

## 0.29.1 on Ground Zero (2026-12-29, 645 s, practice mode on for a part)

- No Outrider error. 6.54 ms per frame, Outrider 0.11 ms. 36 bots, at most 16 at once. The user saw nothing wrong with the scavs.
- The new map camera works: right colours, six pictures in 5 s, 12.3 MB. Two rounds of photos caused most of the 61 long frames of Outrider (longest 422 ms); they came in bursts at 70 and 210 s.
- Glass: in 342 samples a bot within 50 m knew the player and did not see them. Something stood between them in 309; glass alone in 1. So glass did not blind bots in this raid; no scene with a glass door was recorded for certain.
- "Cover a friend who heals", "Leave cover that hides nothing", "Avoid cover where another bot just died" and "Left a body because of shots" never came up. Only 5 treatments in the whole raid.
- The raid page drew bots on other levels at 40%, hard to see, and used the inner names of exits. Changed in 0.29.2.

## 0.26.0 on Ground Zero (2026-12-29, 598 s, practice mode on for a part)

- No Outrider error, no freeze. 6.76 ms per frame, Outrider 0.07 ms. 44 bots, at most 16 at once.
- The raid page has everything new: path of the player, 164 shots (21 of the player), 17 squad records, 3 exits, 27 kills. The recording was compressed to 0.7 MB.
- The map camera ran for the first time: 6 pictures in 5 s. The ground was plain blue and the rest too dark, because an orthographic camera is drawn forward. New way in 0.26.1, not tested.
- One frame of 5.4 s came from the user's Mod Profiler (it instrumented 667 methods in 5.34 s), not from Outrider. The camera ran 29 s later; its longest frame took 0.4 s.
- **A bot that seemed to loot in a fight** (user): BEAR 7 ran to the place where its partner had been shot 12 s before, and healed there, 21 m from the player. Not looting. In ten recordings, 23 times a PMC with an enemy came within 2.5 m of a fresh death of its own side, and 11 of 103 dead PMCs died that way. One other PMC (2026-12-28) searched a body under fire for 0.4 s. Both are addressed in 0.27.0, not tested.
- The same bot knew the player's place within 2 m and was under fire, but did not see them for 11 s, while the player saw it clearly. The user suspects a glass door; the recording cannot tell. In ten recordings bots began to heal under fire 21 times, and 9 of them were dead within 15 s (without fire: 4 of 34). Addressed in 0.28.0, not tested.
- Shots of 0.26.0 and 0.27.0 are recorded from the feet of the shooter, so their length is wrong.
- All 4 pairs of PMC squads of one side were enemies. Two scavs heard steps, 11 m away.
- 4 of 5 PMC groups of the start had to be moved; the closest two were 108 m apart, less than the 200 m wanted. The map is small.

## 0.22.0 on Interchange (2026-12-29, 2480 s, practice mode on for a part, player level 4)

- No Outrider error, no freeze. 6.64 ms per frame, Outrider 0.03 ms. 63 bots, at most 25 at once.
- **Scavs come early:** first ordered at 14 s, all on their way at 60 s. 39 groups: 26 near a hot place, none at the edge.
- 11 PMCs in 4 groups, the closest two 223 m apart. No new ones in the last 15 minutes, as planned; 1 was left at the end.
- 2 PMCs left by an exit, the first ones since 0.19.9.
- Hearing steps came up once (40 m).
- **Gear was far too good for the level** (user: silenced MPX, good rounds, class 4 and 5). Cause and new way: `doc/spec/quartermaster.md`, section 7.

| PMC level (0.23.0, test server, both sides) | Penetration, median | Class of armour | Silencer |
|---|---:|---|---:|
| 1 to 4 | 14 | none 43%, 2 57% | 0% |
| 5 to 9 | 14 | none 54%, 2 30%, 3 16% | 0% |
| 10 to 14 | 15 | none 29%, 2 33%, 3 38% | 0% |
| 15 to 24 | 18 | none 15%, 2 25%, 3 56%, 4 4% | 11% |
| 25 to 34 | 23 | none 4%, 3 63%, 4 33% | 31% |
| 35 to 49 | 30 | 3 17%, 4 64%, 5 13%, 6 7% | 30% |
| 50 and up | 32 | 4 44%, 5 46%, 6 11% | 38% |

## 0.21.0 on Interchange (2026-12-28, 1701 s, practice mode on, player level 4)

- No Outrider error, no freeze. 6.98 ms per frame, Outrider 0.03 ms.
- **PMC placement works:** 9 PMCs in 6 groups, all moved, the closest two 202 m apart. All 5 later groups came in at starts of players.
- **Scavs came late:** PMCs at 12 s, the first 3 scavs at 73 s, 16 more until 209 s. Some groups appeared at the edge.
- **Levels were wrong:** the user met PMCs of about level 20 and 70. By design 10% of PMCs were drawn from all levels. In 0.22.0 all are 5 below to 10 above (560 bots on a test copy, 0 failures: 1 to 14 for a player of level 4).
- **Scavs were easy to sneak up on:** one did not notice the player creeping from 45 to 13 m within a minute; another one stood listening to an older noise while the player came from 49 to 12 m.
- PMCs alive after 5 minutes: 5.9 on average, scavs 18.6. Three bots set off for exits, none got out before the raid was left.

## 0.20.0 on Interchange (2026-12-28, 842 s, the game froze)

- **PMC starts: failed.** All groups that were moved landed on the south side, 113 to 320 m apart; one found no start and stayed in the middle of the map. A later pair came in at a start of player scavs. Changed in 0.20.1, not tested in a raid.
- **Freeze: cause unknown.** The game stopped responding 74 s after the last player was gone, and Windows closed it. There is no crash dump and no Outrider error, and Outrider took 0.01 to 0.03 ms per frame on average until then. That does not clear it. The game logged 20 errors of bots that failed to change weapons, the last one some 12 s before. Older logs of that kind are gone, so there is nothing to compare with. Since 0.20.1 a second thread writes a note and a small memory dump when no frame comes for 20 s.
- Bots set out for the airdrop, and PMCs searched PMCs they had killed.
- The raid before it was the tutorial (423 s, no error). It does not count for tuning.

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

| Wave | 0.9.3 | 0.9.4 | 0.10.0 | 0.10.2 | 0.10.3 | 0.11.0 | 0.14.0 | 0.17.0 | 0.17.1 a | 0.17.1 b | 0.17.1 c |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Spawn ten bots at once | 10 of 10 | 10 of 10 | 10 of 10 | 10 of 10 | 10 of 10 | 10 of 10 | 10 of 10 | 10 of 10 | 10 of 10 | 10 of 10 | 10 of 10 |
| Placed far away and out of sight | | | 3 of 3 | 3 of 3 | 3 of 3 | 3 of 3 | 3 of 3 | 3 of 3 | 3 of 3 | 3 of 3 | 3 of 3 |
| Scavs shoot in time | | | | | | 1 of 1 | 2 of 2 | 1 of 2 | 2 of 3 | 2 of 2 | 2 of 2 |
| PMCs shoot in time | | | | | | - | 2 of 2 | 1 of 3 | 3 of 3 | 3 of 3 | 3 of 3 |
| Retreat and heal, twice | 0 of 6 | 6 of 6 | 6 of 6 | 6 of 6 | 1 of 6 | 4 of 5 | 2 of 5 | 4 of 6 | 3 of 4 | 3 of 6 | 4 of 4 |
| Calm bot treats its wounds | | 2 of 2 | 1 of 2 | 1 of 2 | 2 of 2 | 2 of 2 | 2 of 2 | 2 of 2 | 0 of 2 | 2 of 2 | 2 of 2 |
| Hit while healing | 0 of 1 | 0 of 3 | 3 of 3 | 0 of 1 | 3 of 3 | 1 of 3 | 2 of 3 | 1 of 3 | 1 of 1 | - | 1 of 1 |
| Peek | - | 2 of 3 | 0 of 2 | 1 of 3 | 1 of 3 | - | 0 of 3 | 0 of 3 | - | - | 0 of 2 |
| Search for a lost target | 0 of 2 | 2 of 2 | 0 of 2 | 2 of 2 | 1 of 1 | 2 of 2 | 2 of 2 | 1 of 1 | 2 of 2 | 2 of 2 | 2 of 2 |
| Remember an enemy the game forgot | | | | | | - | - | - | - | - | - |
| Loot its own kill | 2 of 2 | 2 of 2 | 2 of 2 | 0 of 2 | 2 of 2 | 2 of 2 | 2 of 2 | 2 of 2 | 2 of 2 | 2 of 2 | 2 of 2 |
| Scav goes back to its post | 1 of 2 | 2 of 2 | 1 of 2 | 2 of 2 | 2 of 2 | 2 of 2 | 2 of 2 | 2 of 2 | 2 of 2 | 2 of 2 | 2 of 2 |
| PMC goes to a task place | 1 of 1 | 1 of 1 | 1 of 1 | 1 of 1 | 1 of 1 | 1 of 1 | 1 of 1 | 1 of 1 | 1 of 1 | 1 of 1 | 1 of 1 |
| One goes round the side | | | | | | | 0 of 1 | 1 of 1 | 1 of 1 | 1 of 1 | 1 of 1 |
| Search a container the game's bots ignore | | | | | | | - | 0 of 2 | - | 2 of 2 | 1 of 1 |
| Leave through an exit | | | | | | | - | 1 of 1 | 1 of 1 | 1 of 1 | 1 of 1 |

### What the 0.14.0 run showed (Woods, 2026-12-27, 745 s, 0 Outrider errors)

- **Bots "saw" enemies that they only sensed.** The game's mark for a visible enemy is also set when a bot merely senses it, even if it never saw it: 41% of those samples in this raid. Outrider believed it, so retreats and flanking moves ended too early. 0.14.1 counts only real sight.
- **Older numbers for searches are too good for the same reason.** Of the 67 searches in normal raids that can be checked, 19 ended with an enemy that was only sensed.
- **Outrider's own long frames were hidden.** The recorder compared the length of one frame with Outrider's work in the next. The five-second averages show the truth: one to four long frames per raid were Outrider's, up to 199 ms, out of 46 to 179. In normal raids those that could be traced came from a slow path search inside the game, which 0.14.1 no longer uses.
- **Going round the side** worked in 11 of 13 tries during the other waves, though some of the 9 that ended with "saw the target" may only have sensed it. In its own wave the bot had walked off to 112 m before it could begin.
- **Exits and containers** were not tested, because the script found no fitting ground or loot. 0.14.1 looks harder.
- **Peek:** the bots saw you most of the time, so there was little to peek at.

All on Woods. A first run with 0.9.2 on Interchange only tested spawning (10 of 10).

### 0.17.0 on Customs, in detail

9 of 17 waves passed fully, 5 partly, 2 failed, 1 could not be tested. No Outrider error.

| Wave | Good | Why not all |
|---|---:|---|
| Spawn ten; far and out of sight; calm healing; search; loot a kill; back to post; task place; round the side; exit | all | |
| Retreat and heal, twice | 4 of 6 | All 4 retreats that began healed. The other two bots lay down, could not run and stayed |
| PMCs shoot in time | 1 of 3 | 2.4 and 3.5 s instead of 1.4 s |
| Scavs shoot in time | 1 of 2 | 3.0 s instead of 2.0 s |
| Hit while healing | 1 of 3 | Ready again after 10.9 and 11.5 s instead of 6 s |
| Peek | 0 of 3 | Not one peek began. Two of the bots saw the player most of the time |
| Search a container | 0 of 2 | Both noticed the player on the way and broke off. The scene is at fault; it proves nothing about the feature |
| Remember an enemy | not tested | The game did not forget the player in 110 s |

- **Treatments:** 15 of 16 helped. Outrider started all of them.
- **Not shown:** healing up to 95%. The wave ends after the first treatment that helps (54% to 60 and 62%).
- **Longest frame** 257 ms; 1 of 16 long frames was Outrider's (140 ms).

### 0.17.1 on Customs, in detail

Three runs on 2026-12-28 with three builds, each fixing what the run before had shown: 11, 12 and 15 of 17 waves passed. No Outrider error.

**Do not compare the numbers directly with 0.17.0.** Four scenes changed: shooting counts only the time with a clear line of fire, calm healing must reach 95%, the container is farther from the player, and "hit while healing" is not judged when the game itself starts the treatment again. Each run also took place at another spot.

| What | Run a | Run b | Run c |
|---|---|---|---|
| Calm healing, from 54% | Stopped at 62% | 95 and 96% after 46 s | 95 and 97% after 46 s |
| Shoot at once: fired | 5 of 7 | 8 of 8 | 19 of 21 |
| Retreats that healed | 3 of 4 | 3 of 6 | 4 of 4 |
| Peeks that saw the target, all waves | 4 of 4 | None began | 3 of 3 |
| Containers searched | 2, judged wrongly | 2 of 2 | 1; the other bot took nothing |

- **Calm healing:** the effect of a treatment can come a moment after its end. Outrider counted it as useless and gave up. Fixed after run a.
- **Late scav in run a:** it stood behind cover with a clear view for 6.6 s without a shot. "Shoot at once" now covers that action.
- **Retreats in run b:** three bots stood still near their wall until the 12 s were over and never healed. A bot that stops there now counts as arrived. **Not proven:** in run c all four bots reached the exact place, so the new rule was never used.
- **Peek:** began in other waves, but not in its own. In run c both bots left their cover first. This scene stays open.
- **Hit while healing:** only 2 of 9 bots could be judged (ready after 3.3 and 1.4 s). In the other cases the game sent the bot to cover and healed it again within 2 s.
- **Longest frame** 623, 247 and 257 ms; in each run one of 15 to 17 long frames was Outrider's (143, 160 and 144 ms).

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

### The first normal raid with 0.14.1 (Customs, 2026-12-27, 1,978 s, 0 errors)

Not part of the table above, because "saw the target" now means real sight.

| Feature | Result |
|---|---|
| Search | 35 of 51 found the target again |
| Run to cover | 6 of 7 |
| Shoot at once | 21 of 28 |
| Go round the side | 3 of 5 |
| Retreat | 1 of 5; two bots died within a second of setting off |
| Peek | 1 of 27 saw the target |
| Trips | 42 of 129 arrived |
| Hostility | 60% and 38% of pairs, for a target of 60 and 40 |
| Refill | 4.3 PMCs and 19.5 scavs on average; at least 5 PMCs only 45% of the time |
| Exits | **Nobody left** |
| Long frames | 107, **none because of Outrider**; its longest frame took 26 ms |

**Why nobody left, and why bots stand around:** the game's own search of a body does not end when a bot comes back to the same body. One bot stood there for 355 s and took nothing. Bots spent 8% of all their time that way (1 to 5% in earlier raids), and Outrider waited for them. 0.14.2 ends such a search after 75 s per body and lets bots go home in any case.

### Normal raid with 0.14.2 (Interchange, 2026-12-27, 2,222 s, 0 errors)

- **Frame rate:** the player saw drops from 130 to 70 or 80 frames per second. In 5-second averages the frame took 7.4 to 14.4 ms. Outrider's own code took 0.05 ms. Over 5,236 windows of 5 s from all recorded raids each living bot costs 0.16 to 0.24 ms per frame, near or far. This raid had 26 on average and 30 at most. The slowest minutes came with almost all bots far away, so part of the drops has another cause.
- **Exits:** nobody left again. None of the 6 exits passed the check of the ground around it.
- **Body search:** 6 endless searches ended by 0.14.2; the longest visit took 65 s (355 s before).
- **Search:** 44 of 58. **Run to cover:** 3 of 4. **Shoot at once:** 10 of 19. **Round the side:** 2 of 2. **Remembered enemy:** 41 of 41.
- **Retreat:** 1 of 5. **Peek:** 7 of 61.
- **Hot zones:** 7 used, 3 reached. **Your task places:** both reached.
- **PMC numbers:** 4.6 on average, at least 5 for 60% of the time; 12 of 14 refills came in the same area.
- **Start:** two PMC groups of different sides stood 24 m apart.

### Healing during a fight (the two normal raids with 0.14.1 and 0.14.2)

55 treatments; 105 bots fought and 97 bots died.

| When | Treatments | Hit during it | Dead within 8 s | Helped |
|---|---:|---:|---:|---:|
| Began while the enemy was in sight or the bot under fire | 10 | 5 | 1 | 5 |
| Calm at first, then the fight began | 8 | 1 | 3 | 4 |
| Enemy known but out of sight | 17 | 0 | - | 16 |
| No enemy | 20 | - | - | - |

So 18 of 55 (33%) overlapped a fight. 17 of these were started by the game itself, 1 by Outrider. About 1 in 10 fighting bots did it. Several began at 80 to 92% health, for light wounds. 0.16.1 stops that.

### Calm PMCs that stay hurt (the same two raids)

Health from the Satellite recordings, matched with Outrider's own; about one sample per second, only while the PMC had no enemy.

| Raid | 95% and more | 75 to 95% | 50 to 75% | Below 50% |
|---|---:|---:|---:|---:|
| Customs, 0.14.1 | 3,602 | 738 | 881 | 129 |
| Interchange, 0.14.2 | 8,277 | 297 | 5 | 0 |

So calm PMCs were hurt for 33% of the time on Customs and 4% on Interchange. Causes: the game treats only parts between 5% and 65%; surgery kept choosing the head; Outrider treated calm bots only below 75% health, and not while the game searched bodies or checked noises. One PMC walked for about 5 minutes with an arm at 2 of 60. 0.17.0 changes all of these; not tested in a raid.

## What a distant bot costs (0.18.0, Customs, 2026-12-28)

The body cost test (Ctrl+F3) brought 20 scavs, 105 to 215 m away and calm, while the player stood still. For 12 s at a time it switched one part of all of them off, three times each, with everything on before and after. Median frame with all awake: 5.4 to 7.4 ms. The graphics card was at half load, so the processor set the pace.

| Switched off | Saved per frame, all 20 | Range | Per bot |
|---|---:|---:|---:|
| Everything, as for sleeping scavs | 1.85 ms | 1.71 to 2.07 | 0.092 ms |
| Only the game's own pause of the AI, body stays | 1.48 ms | 1.20 to 1.97 | 0.074 ms |
| Only animators | 1.34 ms | 1.07 to 1.70 | 0.067 ms |
| Only drawing | 0.67 ms | 0.56 to 0.77 | 0.033 ms |

The parts overlap, so they do not add up. Switching a body off took 0.6 ms on average, on again 1.5 ms (2.7 ms at most).

**What it is worth in a raid.** Four sets of rules, replayed on five normal raids of 2026-12-27 (Shoreline, Customs twice, Interchange twice):

| Who sleeps | Bots asleep on average | Saved per frame |
|---|---:|---:|
| Scavs beyond 360 m from players and 180 m from PMCs (0.15.0) | 5.4 to 12.9 | 0.50 to 1.19 ms |
| Scavs beyond 250 m and 140 m (**0.18.0**) | 9.4 to 15.2 | 0.86 to 1.40 ms |
| The same, and calm PMCs that go on without a body | 11.3 to 19.3 | 1.04 to 1.77 ms |

PMCs without a body would add 0.13 to 0.37 ms, because only 1 to 4 calm PMCs are that far away at a time. That is little for a feature that has to walk bots through the map without a body, so it was not built. None of this shortens single long frames.

**In two short raids** (4 and 3 minutes, player standing still) fewer slept than the replay suggests: 3.8 and 1.6 on average, 6 and 3 at most. Both ended before the map had settled, so a full raid must show the real number. Switching the first scav off took 79 ms of one frame in the first of them; the first use now happens while the raid loads, and the longest such frame in the second raid was 8.6 ms. Waking a scav by aiming at it is tested offline only.

## Where long frames come from (recordings up to 2026-12-28)

Looked at closely: the two full raids of 2026-12-27 with everything on (0.14.1 Customs, 0.14.2 Interchange), 177 frames over 50 ms after the first minute, compared with a second recording of where the player stood and looked.

| Cause | Share | Evidence |
|---|---:|---|
| The game's memory clean-up | 33% (59) | Once a minute, mostly 55 to 80 ms. Counted by the game itself |
| A menu opens or closes | about 22% (39) | The view freezes or comes free at that moment. About 6 would be chance |
| Not explained | about 45% (79) | On Customs mostly while walking and turning: 51% of the frames of 50 to 100 ms, 13% of the time. That fits scenery being loaded or shown, but is not proven |
| Outrider, bot brains, path searches | 0 | None used more than 15 ms in any of the frames without a clean-up |

- **Not the cause:** bots that appear, fight or die. Long frames follow them about as often as chance would have it.
- **The clean-up stays on in raids on purpose.** The game would switch it off on computers with 25 GB or more, but SPT's server prevents that. SPT runs all bots on the player's computer, so memory could run out.
- **The match of the two recordings is not exact:** about 40% of the long frames were found in both. The shares for menus and walking are estimates.

## Bots hunting somebody who left (0.18.0, Shoreline, 2026-12-28)

A normal raid of 18 minutes, ended early because of errors on the screen. The view of senses was on, but it had no part in them.

- **What happened:** the log got 71,540 errors of the game's own AI. Six more came up inside Outrider, which switched its combat module off at 127 s. **The raid says nothing about combat with 0.18.0.**
- **Cause, an Outrider bug:** to keep the bot limit, Outrider sent 12 distant scavs away. The game tells nobody about a bot that leaves this way, so others kept it as their target. One PMC aimed for 13 minutes at the spot where such a scav had stood. The game's shooting action does not check for that and failed in every update.
- **Since when:** bots leave through exits since 0.14.0, distant scavs since 0.15.0. Neither had been in a full normal raid before.
- **Cost:** 242 frames over 50 ms in 18 minutes, the longest 2.4 s, and bot brains took 0.58 ms per frame. Every error writes a page of text to the log. The cost of this raid is therefore not in the table below.
- **Fixed in 0.18.1:** whoever leaves is forgotten by everybody first; once a second Outrider looks for bots with a target that is gone and frees them; a failure of the game's shooting action no longer switches the combat module off. The scripted test has a new wave for it.
- **Checked in two scripted tests on Customs (2026-12-28), without a single such error.** In the first, 13 of 18 waves passed. The new wave could not check anything, because the groups were neutral to each other and nobody fought. With the scene corrected, a second run of three waves passed all of them: both PMCs forgot at once a scav that left in the middle of the fight, one of one went round the side, three of three retreated and healed. In the first run those two were 0 of 2 and 1 of 2, so these results vary from run to run. Not tested in the first run: remembering an enemy, and the container.

Not affected by this: at least 6 PMCs alive after 5 minutes, at most 26 bots after the first minute, 40 of 128 trips arrived. Nobody left through an exit, because the raid ended too early.

## Larger groups and the way to the middle (0.19.0, Customs, 2026-12-28)

Ten minutes, the player standing still in practice mode. No Outrider error, 5.5 ms per frame, 13 frames over 50 ms.

| Question | Result |
|---|---|
| Do PMCs and scavs fight? | Yes. PMCs hostile in 99% of pairs, scavs in 98% |
| Does the map stay full? | Yes. 5 PMCs from the second to the ninth minute, 15 to 19 scavs, 24 or 25 bots |
| Groups of three or four? | None: three pairs and two single PMCs. With the new shares that happens in 8% of all raids, so one raid proves nothing |
| Do groups stay together? | Not always. In one pair the leader walked on and the other one stayed behind |
| Do PMCs reach the busy places? | **No, not one group in ten minutes.** They set off early, 20 to 27 s after the start, but had moved only 113 m after 5 minutes (median) and 416 m after 10. None of the trips to busy places, tasks or loot was finished. They stop for noises again and again, and there is more shooting now |

## Fewer stops and members that follow (0.19.0, second build, Customs, 2026-12-28)

PMCs on their way inwards stop only for noises right next to them, and members go after a leader who is more than 25 m away. The player stood still again. No Outrider error.

| | First build | Second build |
|---|---:|---:|
| PMCs at the start | 8 | 11 |
| PMCs that set off, or followed | 4 of 8 | 11 of 11 |
| PMC groups that reached a busy place | 0 | 3, after 202 s on average |
| Trips that got there (all bots) | 4 of 38 | 11 of 36 |
| PMCs alive in minute 5 | 5 | 9 |
| Whole frame / Outrider, ms | 5.5 / 0.030 | 7.2 / 0.049 |

- The start had one group of four, three pairs and one single PMC. The group of four walked 475 m in five minutes without being moved.
- **Found: Outrider tore squads apart.** The game sets some followers down up to 50 m from their leader. The rule that moves close groups apart took such a leader for a group of its own and moved it about 600 m away. It happened to two of the four squads.
- Changed afterwards, not yet tested in a raid: a squad is a leader and those who follow it (`BotFollower.BossToFollow`), wherever they stand. It is moved as a whole, and members go after their own leader only.
- One raid per build, with different squads and places, so the numbers show a direction and no more.

## Squads stay whole (0.19.0, third build, Customs, 2026-12-28)

A squad is a leader and those who follow it, and is moved as a whole. The player stood still again. No Outrider error, 7.4 ms per frame, Outrider 0.050 ms, 10 frames over 50 ms.

- 14 PMCs at the start: squads of 4, 3, 3 and 3 and one single PMC. Only the single one was moved.
- Median distance between members and leader: 17 to 34 m in the four squads. In the raid before, the two torn squads had 163 and 331 m. Calm members: 11 m on average (50 m before).
- During fights members still drift to 100 or 150 m and come back afterwards.
- **Only 1 of 5 groups reached a busy place**, after 198 s (3 in the raid before); 9 of 74 trips got there. PMCs had moved 147 m after five minutes (median). Of the trips, 30 ended because of a close noise, against 18 before. The likely reason is that more PMCs meet earlier: 5 of 14 died within five minutes. Not proven.
- 9 PMCs alive in minute 5, 8 in minute 9; the bots stayed at 25 most of the time.

## Why few PMCs reach the busy places (three recordings of 0.19.0, 2026-12-28)

| | First | Second | Third |
|---|---:|---:|---:|
| Calm PMC time spent on noises | 31% | 28% | 34% |
| Of that, in stops within 45 s of another stop | 56% | 63% | 83% |
| PMC time with an enemy within 100 m of the player | 2% | 0% | 18% |

- **A bot forgot that it had just listened** as soon as it walked on, so where many shoot it stopped every few metres.
- Since 0.19.1 (not yet tested in a raid) a PMC on its way inwards that has stopped once stops again within 45 s only for noises within 8 to 16 m, and listens half as long. Enemies in sight and hits stop it as before.
- **The test distorts itself:** a player who cannot die and stands still holds squads in endless fights. One squad of the third raid fought for more than five minutes 26 m from the player.
- The pause between an interrupted trip and the next one is short already (8 to 10 s in the usual case), so starting again sooner would gain little.

## Ground Zero with 16 bots, and duels without end (0.19.1 and 0.19.2, 2026-12-28)

Ten minutes each, the player standing still. No Outrider error in either.

| | 0.19.1 | 0.19.2 |
|---|---:|---:|
| PMCs at the start | 10 | 4 |
| Bots from minute 4 on | 16 | 14 to 16 |
| Longest time a PMC had an enemy without a break, s | 454 | 82 |
| Path searches of the game | 135,254 | 6,792 |
| Members that went after their leader | never | 2 times |
| PMC groups that reached a busy place | 2 | 2 |
| Whole frame / Outrider, ms | 5.4 / 0.056 | 5.2 / 0.020 |

- **Found in the first: duels without end.** Two PMCs and a scav saw each other at 80 m and shot from cover for more than five minutes without effect, probably through armoured glass. "Shoot at once" of Outrider joined in every ten seconds.
- Since 0.19.2 (`StandoffBehaviour`) a bot moves after 25 to 45 s with the same enemy, from the same place, without a hit on either side. In the second raid that happened 3 times, after 34 s on average, and all 3 got to their new place.
- **Found in the first: followers were left alone.** On Ground Zero the game runs calm followers with the layer `PatrolFollower`, which Outrider did not take for calm.
- Long treatments (up to 136 s) are real: about 7 s per wound, and the game makes an operation on a leg last 70 s.
- The two raids had different numbers of PMCs, so only the differences that follow from the changes count.

## Long ways, waiting leaders and members sent away (0.19.2 to 0.19.4, 2026-12-28)

Ten minutes each in daylight, the player standing still. No Outrider error and no native error in any of them.

| | Customs 0.19.2 | Customs 0.19.3 | Interchange 0.19.4 |
|---|---:|---:|---:|
| PMCs at the start | 6 | 10 | 4 |
| Trips begun / arrived | 21 / 2 | 26 / 9 | 38 / 1 |
| Trips without a way | 9 | 4 | 1 |
| PMC groups that reached a busy place | 1 | 3 | 1 |
| Calm members from their leader, m | 58 | 14 | 14 |
| Calm PMC time spent on noises | 13 % | 17 % | 22 % |
| Whole frame / Outrider, ms | 5.6 / 0.032 | 8.6 / 0.054 | 5.8 / 0.026 |

- **Noises:** 13 to 22 % of the calm time, against 28 to 34 % in the three Customs raids with 0.19.0.
- **Found: long ways failed at their first part.** One search covers only part of a long way. Outrider sent the bot to its very end, at the edge of the search, where the next search often failed. Since 0.19.3 (`StageRules`) a part ends after 85 % of the way, and after a failure at 60 and 35 %. No shorter part was needed in the two raids since.
- **Found: a leader left its companion behind,** which healed for two minutes; they were about 500 m apart. Since 0.19.3 (`WaitRules`) leaders wait up to 45 s, or 150 s for somebody who treats wounds. Of 4 waits only 1 ended with everybody close; on Customs the next point was the reason.
- **Found: the game sends calm members to a point** (layer `PcReq:goToPoint`), up to 150 m from their leader and for minutes. Since 0.19.4 they go back to their leader. It did not happen on Interchange, so this is not confirmed.
- **Found: PMC groups that come later have no leader,** so every member goes its own way. Changed in 0.19.5 (`BotHandle.Lead`), not tested in a raid.
- On Interchange most trips ended because of a fight; every new start counts as a trip. PMCs reached the inside of the mall. Nobody was counted as having got to one of the seven hot zones, **but that was a mistake of the report:** 5 of 12 PMCs came within 20 m of zone 1 on the same floor, one of them also of zones 4 and 5. One on its way to zone 1 got within 2 m, then a fight ended its trip. In the 37-minute raid of 2026-12-27 PMCs were at five of the seven zones. Since 0.19.6 such visits count; not tested in a raid.
- On Interchange at least 5 PMCs were alive for only 65 % of the time (60 % in the 37-minute raid of 2026-12-27). A new group was ordered only after the number had fallen below 5. Since 0.19.6 one PMC more is kept (`pmc_refill.py`: 95 to 97 % in a simulation); not tested in a raid.
- The raids had different numbers of PMCs and different maps, so they show a direction only.

## PMC reserve, hot zones and later groups (0.19.6, 2026-12-28)

Interchange, 34 minutes. The player stood still at first, then played (from about minute 24 at the latest) with practice mode on. No Outrider error and no native error.

- **PMCs:** 10 at the start. At least 5 were alive all the time from minute 5 to 25; afterwards for 25 %, because the player killed 7 and refills end 15 minutes before the raid does. Together 77 %. With so many at the start only one refill was needed, so the reserve is shown to work once: it was ordered when 5 were left, 33 s after the loss, and all 3 were there 5 s later.
- **Hot zones:** PMCs were at 6 of 7 (all but zone 6); 14 trips to them arrived. 6 groups reached a busy place, 265 s after they came on average.
- **Later groups have a leader (0.19.5):** the one group that came followed it, 2 of 2. Its members were 1 to 38 m apart, mostly under 20 m, until the player killed all three about four minutes later.
- Calm members were 16 m from their leader on average.
- **Still open:** no exit on Interchange suits bots, so nobody goes home, but refills stop as if they did. Cause: the walkable ground ends 61 to 80 m before the exits, and Outrider looked 30 m around them. Changed in 0.19.7, not tested in a raid. One frame took 1,982 ms, Outrider 0.01 ms of it; cause unknown. Outrider itself once took 57.8 ms.

## Exits, squads of one side and slow frames (0.19.7, 2026-12-28)

Interchange, 35 minutes, played by the user with practice mode on, left about 5 minutes before the end. 75 bots, no Outrider error, no native error.

- **Exits:** 2 of 6 suit bots now (before: none). Two PMC groups set off, nobody left the raid. One was stopped 9 times in 2 minutes by noises and then killed; the other waited about 80 s for a member that treated wounds and met an enemy on the way. Changed in 0.19.8, not tested in a raid.
- **PMC squads of the same side never fought each other**, here and in nine earlier recordings. Changed in 0.19.8, not tested in a raid.
- **PMCs:** 6.4 alive on average, at least 5 for 64 % of the time after minute 5. Hot zones: 5 of 7.
- **Slow frames, cause unknown:** 14.2 ms on average and about 4,360 frames over 50 ms, against 7.6 ms and 82 in the raid before on the same map. Outrider took 0.07 ms on average. Recording is an unlikely cause: it runs on its own thread, and frames were faster while more was recorded. They also do not follow the number of bots, the player's place or movement. Large Java builds ran on the same PC during 93 % of the raid, but frames were as slow in the gaps between them, and one earlier raid with builds was smooth. So the builds are a suspect, not a proven cause. A raid with nothing else running would tell.

## Leaving works, and what the user saw (0.19.9, 2026-12-28)

Interchange, 37 minutes, played by the user with practice mode on. 78 bots, no Outrider error, no native error.

- **Leaving works:** 4 bots left the raid, three PMCs and a player scav, between minute 32 and 34, by two exits. Bots left a lost enemy behind 5 times.
- **PMC squads of the same side** are enemies: 6 of 6 pairs, in 100% of 266 checks. PMCs killed PMCs 7 times, 3 of them of their own side.
- **PMCs alive:** 4.6 on average after minute 5, at least 5 for 65% of the time, fewest 0.
- **Frames:** 7.3 ms on average, 216 over 50 ms, one of them Outrider's; the longest 1,774 ms. No Java build ran this time. That makes builds a stronger suspect for the slow raid before (14.2 ms), but it is one raid each. Recording was on in both.
- **PMCs appeared inside the map.** SPT puts its PMCs at starts of player scavs: one group of the start stood in the middle of the mall, 220 m from the next start of a PMC player, two others 50 and 79 m from one. Later groups came in at places that ordinary scavs use, one of them inside the mall.
- **Loot of killed PMCs:** of 7, the killer searched 2 and took something from both. The others: one killer turned back 6 m before the body because of a noise, one searched another body and then followed its leader, one walked on to its errand before its waiting time was over, one went home, one was killed 10 s later.
- **Airdrop:** one landed, nobody went. Only PMCs out to hunt chose it, one in ten.
- **Guns:** every PMC carries a pistol besides its gun, and 15% have a third gun in the backpack. Both are the server's own numbers.
- **Scavs:** half of them shoot within 1.6 s of a clear line of fire, but one in ten needs 10 s or more. Their shots spread about 1.6 times as wide as those of PMCs. The levels were still the old ones, 20% hard.

All of these were changed in 0.20.0, **not tested in a raid**. Checked offline: loadouts of 420 test PMCs (91% one gun, 9% with a pistol, none with three), and the starts in the map files: 7 to 36 areas for PMC players and 7 to 26 for player scavs on every map.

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
| 2026-12-27 | 0.14.0 | Woods | Scripted | 745 | 7.2 / 31 | 5.8 | 0.017 | 0.036 | 199 | 0.04 | 186 | 179 |
| 2026-12-27 | 0.14.1 | Customs | Normal raid with everything | 1978 | 25.7 / 34 | 8.4 | 0.054 | 0.095 | 26 | 0.14 | 439 | 107 |
| 2026-12-27 | 0.14.2 | Interchange | Normal raid with everything | 2222 | 25.9 / 30 | 9.1 | 0.051 | 0.116 | 19 | 0.12 | 476 | 96 |
| 2026-12-27 | 0.17.0 | Customs | Scripted | 667 | 2.2 / 18 | 6.5 | 0.020 | 0.041 | 140 | 0.03 | 241 | 16 |
| 2026-12-28 | 0.17.1 a | Customs | Scripted | 614 | 5.1 / 21 | 4.6 | 0.015 | 0.033 | 143 | 0.03 | 623 | 16 |
| 2026-12-28 | 0.17.1 b | Customs | Scripted | 652 | 2.1 / 19 | 4.4 | 0.014 | 0.030 | 160 | 0.02 | 247 | 17 |
| 2026-12-28 | 0.17.1 c | Customs | Scripted | 684 | 2.2 / 21 | 4.3 | 0.014 | 0.032 | 144 | 0.02 | 257 | 15 |
| 2026-12-28 | 0.18.0 | Customs | Body cost test, bodies off half of the time | 383 | 19.9 / 20 | 6.0 | 0.034 | 0.085 | 48 | 0.03 | 566 | 19 |
| 2026-12-28 | 0.18.0 | Customs | Short raid, player stands still | 237 | 24.8 / 25 | 7.2 | 0.043 | 0.100 | 15 | 0.10 | 331 | 11 |
| 2026-12-28 | 0.18.0 | Customs | The same, after the fix for the first sleeper | 185 | 24.8 / 25 | 5.9 | 0.038 | 0.088 | 10 | 0.14 | 357 | 7 |

The ten raids of builds 0.1.x are not in this table: that recording did not exist yet.

- **The cost has grown with the features,** from 0.005 ms (0.2.1) to 0.054 ms (0.14.1). The budget is 0.5 ms on average and 2 ms for p95.
- **Single frames are the weak point.** Before 0.14.1 the raid reports understated Outrider's part in them, see above. Outrider's longest one took 147 ms in both 0.12 raids. In the scripted test whole frames of 872 ms (0.9.4, while ten bots spawned) and 969 ms (0.10.3) occurred, cause unknown.
- **Long frames** came 1 to 5 times a minute with the early builds, which hardly touched bots, and 2.5 to 5.3 times a minute in the normal raids of 0.11.0 to 0.12.2; the worst was one 0.7.0 raid with 6.3. For their causes, see above.
- **A living bot costs about 0.25 ms per frame,** estimated across raids, fights included. A calm distant one costs 0.09 ms, see below. Muster keeps more bots alive, so it costs far more than Outrider's own code.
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

**Spare ammunition (0.17.0),** 1,680 bots each before and after, 0 failures, same time per bot. PMCs usually have two guns, so 6 means 3 for each.

| Bots | Spare magazines before | After | Loose rounds before | After |
|---|---|---|---:|---:|
| PMCs | 1 to 7, mostly 3 or 4 | 6 (95%), 3 (5%) | 1 | 204 |
| Scavs with magazine guns | 1 or 2 | 3 (91%), 2 (9%, no backpack) | - | - |
| All scavs | | | 11 | 49 |
| Rogues | 2 to 6 | 6 (98%), 3 (2%) | 1 | 129 |

**Fewer loose rounds (0.19.0),** 420 bots of each kind: PMCs, bosses and rogues carry 25 on average, 20 to 30 in at least 97% of all cases; scavs 26 on average, 20 to 30 in 80%.

The other scavs have shotguns that are loaded shell by shell; they carry loose shells.

## Offline checks of 0.14.0

- 283 unit tests passed.
- All 9 patch targets exist in the game, and none is inlined or shared with other code.
- The 0.12.2 recording from Shoreline replays 88,080 decisions, 0 different.

## Open

- 1.0.0 itself, above all the Labyrinth: hot zones, map place and names.
- Exits behind a switch on Reserve: the switch works, nobody has got out.
- Airdrops, reloading out of sight, and PMCs that loot PMCs they killed: they almost never end well.
- Retreats: 39 of 67 good in the last four long raids. The goal is 70%.
- Comparison of the difficulty presets, and of a raid with and without Outrider.
- A Fika client during a full raid with everything on.
- Outrider together with other mods. For Butter only its source was read, see the [plan](../IMPLEMENTATION_PLAN.md#12-other-mods).
- One rare error inside the game's own `LootPatrolLayer.GetDecision`, seen twice.
