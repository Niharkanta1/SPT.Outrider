# Outrider: Implementation Plan

**Status, 2026-12-31:** 1.0.0 is built and pushed, with everything from M0 to M7 and the placement and loadouts first planned for 1.1. M0, M1 and M2 passed their gates. Later milestones are built and ran in raids, but **not every gate is met**; what is missing stands under each one and in [After 1.0](#after-10)
**Reads with:** `REQUIREMENTS.md` (what), `SPECS.md` (overall design), `spec/` (one detailed spec per module), `SPT_GUIDELINES.md` (rules)

This file is the only source for milestones and their order.

---

## 1. Names

**Outrider** is the mod: one download, one plugin, one settings page. Names are final and live in one constants file.

| Module | Job | Replaces | Can be disabled |
|---|---|---|---|
| **Outrider Core** | Brain hook, bot registry, scheduler, snapshots, activity control | BigBrain | No |
| **Trailhead** | Pathfinding, doors, stuck recovery, optional navmeshes | Waypoints | Yes |
| **Overwatch** | Perception, memory, combat, squads | SAIN | Yes |
| **Magpie** | Looting and gear upgrades | Looting Bots | Yes |
| **Errand** | Objectives, quest locations, travel, extraction | Questing Bots | Yes |
| **Blackbox** | Decision recording, for testing only | None | Off by default; hidden in the release |
| **Muster** | Bot placement: how many, where, when | Spawn mods | Yes |
| **Quartermaster** | Loadouts that fit bot and player level | Bot loadout mods | Yes |

Two companion mods are projects of their own, without a shared library: **Paper Maps** (a paper map in the raid) and **Outrider 3D Replay** (records raids and shows them in 2D and 3D). Outrider itself records no raids since 0.42.0.

## 2. Pinned target

| Item | Value |
|---|---|
| Game install | `F:\SPT-5.0` |
| Headless install | `F:\SPT-FIKA-headless` |
| SPT / EFT | 5.0.0 / 1.3.5.1-48982 |
| Unity | 6000.5.7f1, IL2CPP |
| Loader / runtime | BepInEx 6.0.0-be.94 / .NET 10 (`net10.0`) |
| Fika / Fika Headless | 3.0.0 / 2.0.0 |

`GameAssembly.dll` and the interop `Assembly-CSharp.dll` have matching hashes in both installs, so one build can target both. The deploy script must recheck this every time.

## 3. Why one mod can be cheaper

The saving comes from sharing work, not from putting several mods in one DLL.

| Shared once in Core | Used by |
|---|---|
| One brain hook per bot update | All modules |
| One snapshot per bot decision | All modules |
| One path queue and budget | Trailhead, Overwatch, Magpie, Errand |
| One raycast batch and budget | Overwatch, Magpie |
| One loot index, updated by events | Magpie, Errand |
| One distance and LOD calculation | All modules |

Rules:

- A disabled module applies no patches, schedules no jobs and builds no indexes.
- Only one module controls a bot at a time.
- Looting and questing never run full evaluations during combat.
- "Cheaper than separate mods" is a goal until section 8 measures it.

## 4. Who controls a bot

Core gives one module a **lease** on the bot. Highest eligible row wins:

| Priority | Activity | Owner |
|---:|---|---|
| 1 | Scripted, boss-specific and protected native behaviour | Native EFT |
| 2 | Combat, incoming fire, urgent healing | Overwatch, or native if Overwatch is off |
| 3 | Extraction | Errand |
| 4 | Active looting | Magpie |
| 5 | Objective travel and actions | Errand |
| 6 | Patrol and idle | Native EFT |

A lease has an owner, start time, reason and cancel path. Releasing it must stop movement, cancel pending item operations safely and return the bot to its native brain.

Every module combination must work. With Overwatch off, Magpie and Errand release the bot as soon as the native brain has an enemy.

## 5. Milestones

All results so far: [tests/RESULTS.md](tests/RESULTS.md).

Each milestone ends with a gate. Do not start the next one until the gate passes.

### M0: Technical proof (go/no-go)

- [x] Create the solution, `net10.0` plugin and unit test project.
- [x] Write the patch auditor and the deploy script (section 6).
- [x] Hook `AICoreAgent<BotLogicDecision>.Update`; pass through by default.
- [x] Take over one bot, move it to a point, then return it to native control.
- [ ] Detect authority: solo, Fika host, Fika client, headless. Host and headless confirmed in raids. A client joining the headless stayed idle (2026-12-26, 0.2.1).
- [x] Measure: hook cost, snapshot cost, `RaycastCommand` batch cost. On Factory all bot brains averaged 0.046 ms with the hook off and 0.040-0.049 ms in the two long raids with it on, so its cost is below the difference between raids.
- [x] Test at runtime: `NavMesh.Raycast` (works), `AddNavMeshData` and `RemoveNavMeshData` (work with empty data), `RemoveAllNavMeshData` (not tested; only needed to replace a whole map's navmesh, which is not planned).
- [x] Record failed path requests on three maps to see how good the native navmesh is. Result: 0.2-8% failed on Factory and Customs, 15% on Woods and 33% on Interchange. Unity found no complete path for any of the 618 failures checked.

**Gate:** 20 takeovers and releases with no stuck bot; three raids in a row with no leaked state or new log errors; works in solo and on the headless.
**Result:** passed. 138 clean releases, 5 to review, 0 failed over 9 raids with takeovers; Woods, Interchange and Factory ran in a row without a leak or new error. Carried into M1: one native exception in `LootPatrolLayer.GetDecision` (seen once), two Woods bots that never moved (type not recorded, not seen again), and the untested joining client.
**How to run it:** see [M0_TEST.md](tests/M0_TEST.md).
**If it fails:** try registering a native `AICoreLayer`, as BigBrain does, before going further.

### M1: Core and Blackbox

- [x] Bot registry, cleanup, snapshots, scheduler, LOD tiers.
- [x] Handle a brain that is rebuilt mid-raid (BigBrain 2.0 reports this when a bot changes zone): checked once a second; the old lease ends and the event is recorded. Not yet seen in a raid.
- [ ] Decide which native reactions, such as healing and avoiding grenades, must still run while a module holds a bot, because the brain hook pauses the whole native brain. Built: the bot goes back to the game when it has an enemy (unless the module is fighting for it), or when a native behaviour with a higher priority than the interrupted one wants to run. No held bot was under fire in any raid, so that test moves to M3, when Overwatch first holds bots in combat.
- [x] Activity leases with stub modules.
- [x] Module switches and minimal validated config. Switches apply from the next raid. Turning a module off mid-session leaves its patches in place, doing nothing, until the game restarts.
- [x] Blackbox recorder, replay tool and HTML report.
- [x] Benchmark table and baseline. Average per frame: Outrider 0.002-0.006 ms hosted and 0.016 ms on the headless; all native bot brains 0.03-0.29 ms hosted and 0.23 ms on the headless.

**Gate:** all bots are tracked and recorded while behaving exactly as vanilla; every module on/off combination loads cleanly; numeric budgets are agreed from the baseline.
**Result:** six raids (Factory and Customs, hosted and headless): no untracked bots, no Outrider errors, 40 of 40 test takeovers released cleanly, and no bot update held back unless the takeover test was on. All 80,202 recorded decisions replay identically. Module combinations: all 64 are covered by unit tests of the switch logic, three ran in raids. Budgets agreed, see section 8.
**How to run it:** see [M1_TEST.md](tests/M1_TEST.md).

### M2: Trailhead basics

- [x] Decide how to fix failed paths. With build 0.1.1 on Woods and Interchange, 430 of 436 failures checked had a partial Unity path with both ends on the navmesh, so the two ends are not connected. The median path ended 42 m short on Woods and 10 m short on Interchange, and a few targets failed again and again. Find what separates them (locked doors or navmesh gaps) before choosing between accepting partial paths, picking better targets, door links and custom navmeshes. 0.4.0 records where each partial path ends and the state of a door within 4 m of it. Its raids point to two causes and neither is a locked door: long searches stop after 90-190 m although the goal is probably reachable, and some goals 6-15 m above the bot are cut off. 0.4.1 confirmed the first cause on Customs: 61 of 80 long failed searches reached the goal when continued from where they stopped. The game has its own fallback for these (it links a way through its waypoints), so native bots need no fix and no custom navmesh for long ways. `Navigator` walks them in parts and uses that fallback, which takes over 10 ms, only as a last resort (0.4.2). 0.4.2 also counted how often `PathGuard` cuts the native fallback short: 4 of 68 times on Customs, but 61 of 208 on Interchange, where some bots stood still meanwhile. 0.4.4 showed why: an ordinary long way costs 5-8 ms of failures and bots set off together, so the limits were too tight. 0.4.5 raises them from 8 to 16 ms per bot and from 10 to 30 ms per frame; confirmed on Interchange (1 of 213 cut short).
- [x] Path queue, short-lived cache and limited retries. On Customs with 0.2.0, frames froze for up to 0.5 s inside the native bot brains, in bursts where several bots asked for a path to the same unreachable point every 3 s (7,319 of 11,898 requests failed). An earlier Customs raid had a 470 ms spike too. Confirmed with 0.2.1: one 474 ms frame spent 461 ms on 313 native path searches by a single bot, 300 of them failed (about 1.5 ms each). Outrider used 2 ms. Built in 0.3.0: `PathGuard` remembers failed searches for 10-30 s and limits them per bot and per frame. Its first Customs raid ran without errors (longest brain frame 23 ms), but had no burst of slow failures, so it proves nothing yet. It also counted quick failures (0.01 ms), which could limit a bot for no gain; 0.3.1 counts lost time instead. Tested with 0.3.1 on Customs: six freezes of about 0.5 s in the raid with Trailhead off, none in two raids with it on (`tests/M2_TEST.md`). The path queue for our own modules is part of `Navigator` in 0.4.0.
- [x] Door handling and stuck recovery. Measured first: in 1,630 bot-minutes on Customs, no moving bot stayed within 1 m for 20 s except one in standby, and bots other than bosses and snipers stood still while a travel, search or cover decision was active for 1-2% of the time, part of it normal behaviour. Native bots therefore get no stuck recovery. Built in 0.4.0 for bots that modules control: `Journey` (Core) notices a stalled bot, searches again, steps aside and gives up after a fixed number of tries; `Navigator` (plugin) runs at most one path search per frame. Doors are left to the game's own `BotDoorOpener`. In 0.4.0 it did not run for held bots, because only native actions call it; since 0.4.1 it is called once per frame for bots that `Navigator` moves. In 0.4.2 one held bot started to open a shut door and another waited 18 s at one; 0.4.3 settled it: held bots open shut doors, and native bots themselves cross shut doors without opening them (29 of 76 crossings).
- [x] Navmesh gap report per map. `outrider gaps` lists places no search reached, from recordings of 0.4.1 or newer. Customs is done: the worst places are sniper roofs, so no repairs. Woods has none. On Interchange searches stop at the right spot on the wrong floor.

**Gate:** fewer failed paths and stuck bots than vanilla on the same routes, and no bot retries forever.
**How to run it:** see [M2_TEST.md](tests/M2_TEST.md).

The counts below come from the reports of 60 raids with 0.19.8 to 0.45.6: [how often each feature worked](tests/RESULTS.md#how-often-each-feature-worked).

### M3: Overwatch, first playable

- [x] Measure what native bots know about targets they cannot see (0.5.0). They were mostly fair, so Outrider keeps the native senses. What was missing is behaviour.
- [x] Memory: the game forgets a living enemy after about 50 s. Outrider keeps it a while longer and looks for it at a rough place (0.44.1).
- [x] Search (0.5.1): saw the target in 816 of 1,523 cases.
- [x] Run to cover (0.6.0): 263 of 311 arrived.
- [ ] Retreat and recover (0.6.0, places and ways improved up to 0.45.0): 85 of 212 in all, 39 of 67 in the last four long raids. **Goal: 70%.**
- [x] Healing that hangs: causes found and fixed (0.43.1, 0.45.6), lost treatments are made good (0.44.0).
- [ ] Reload out of sight (0.45.0): 0 of 9.
- [ ] Throttle native vision by LOD. Not built. Sleeping scavs (0.15.0) and the limit of 25 bots save more.

**Gate:** fairness tests pass; a bot that loses sight of you searches instead of tracking you; action switching stays within the agreed limit.
**Result:** a bot that loses you searches. Bots may "cheat fairly" since 0.44.0 (user, 2026-12-30): they guess close to an enemy's real place and keep it in mind. The strict fairness of the first plan no longer applies. The limit for action switching was never measured.

### M3b: Difficulty and personality

- [x] Values of one bot change without touching others (0.7.0).
- [x] A level for each bot, sliders and presets (0.11.0, 0.20.0).
- [x] Hearing and sight by headset and scope (0.13.0), steps of players (0.22.0, 0.39.0).
- [x] Personalities and squad characters (0.7.0, 0.14.0).
- [x] Push (0.15.0): 180 of 233.
- [ ] Peek (0.8.0): saw the target in 65 of 188 cases.
- [x] Work corners (0.41.0): 121 of 222. Shoot on first sight (0.45.3): 74 of 98.
- [x] Grenades (21 of 26) and suppressing fire (35 of 60) (0.44.0, 0.45.0).
- [ ] Compare the presets. Head hits of very hard PMCs are above those of hard ones, but the counts are small.

**Gate:** first shot delay and hit rate rise from Easy to Hard in recordings; Vanilla changes nothing; no reaction under 0.2 s.
**Result:** not checked as a whole. Very hard bots react in 0.07 to 0.11 s on purpose, so the last part of the gate no longer applies.

### M4: Magpie

- [x] Measure what the game's own looting does. Containers and loose items stay with the game: PMCs loot often without help.
- [x] Loot own kills and bodies of others with the game's body search (0.9.0, 0.12.0): 131 of 406 finished; a fight or a noise ends most of them.
- [ ] PMCs loot PMCs they killed (0.20.0): 13 of 266. **Weak.**
- [x] Looting takes 5 to 20 s by size (0.12.0). Bots drop a body when shots fall.
- [x] Searches that never end are broken off (0.14.2).
- [ ] Interruption test: 50 interrupted tries without a lost or doubled item.
- [ ] `DiscardLimitsEnabled`, which Looting Bots names as a cause of errors: not checked.
- Left out: an index of all loot, own rules for value and gear upgrades. The game does both.

**Gate:** no lost or duplicated items across 50 interrupted loot attempts; Fika clients see the same items as the host.
**Result:** open. No loss was reported, but nobody counted.

### M5: Errand

- [x] Goals: quest places, loot, hunting; scavs guard, roam or move (0.8.0, 0.12.0).
- [x] Followers stay with their leader, leaders wait (0.19.0 to 0.19.5, 0.45.6).
- [x] Trips: in the last four long raids 54 of 112 arrived. A fight ends many. Before 0.45.1 every stop counted as a new trip, so older numbers look worse.
- [x] Hot zones on 11 maps, own marks (Ctrl+F9), priorities (0.14.0 to 1.0.0): 64 of 143 were visited. The six of the Labyrinth are not tested.
- [x] Places of your open tasks: 14 of 70 were visited.
- [x] Leaving through exits (0.14.0 to 0.19.9): worked on Interchange, Ground Zero, Customs and Lighthouse.
- [ ] Exits behind a switch (Reserve, 0.45.4 and 0.45.5): the switch works, nobody has got out yet.
- [ ] Airdrops (0.14.0, 0.20.0): groups set off for 18 airdrops, **nobody has taken anything yet**.

**Gate:** bots complete objectives on three maps without crowding one location, and give way correctly to combat and looting.
**Result:** trips and exits work on several maps, and fights interrupt them as they should. Open: airdrops, and nobody has measured crowding.

### M6: Squads and depth

- [x] Flanking (0.14.0): 221 of 371.
- [x] Squad styles: Raiders, Operators, Ghosts, Rookies, Regulars (0.14.0).
- [x] Cover a friend who heals (0.29.0): 59 of 81.
- [x] Bots do not hurt their friends (0.38.4).
- Left out: delayed squad reports and orders to pin. `BotsGroup.ReportAboutEnemy` sets one shared position that the reporter itself uses, so a delay would blind that bot too.
- Left out: a cover cache per map. The choice of a place takes 0.2 to 0.7 ms on average.

**Gate:** squad scenarios in section 7 pass, and a recording can explain every order.
**Result:** not checked as a whole. Staged fights (0.38.0) show the styles; nobody has judged whether a player can tell them apart.

### M7: Release

- [x] Settings page of the server with presets to export and import (0.42.0).
- [x] Release build without developer options (0.45.2), `build-release.bat`, MIT licence.
- [x] Readme, mod description, guide to report bugs. No code or data of other mods.
- [x] Custom navmeshes: not needed. No map has gaps that matter.
- [ ] Compare the same raid with and without Outrider.
- [ ] A full Fika raid with a joining client.
- [ ] Upload to the Forge. Check its rules for size and content first.

### Placement and loadouts (first planned for 1.1)

- [x] Muster (0.10.0 to 0.22.0): groups come far away and out of sight, starts at least 200 m apart where there is room, refills, a table per map, at most 25 bots, distant scavs sleep.
- [x] Quartermaster (0.14.0 to 0.23.0): PMC levels near yours, gear by what traders sell at that level, spare magazines and rounds.
- [x] Each turns itself off when another known mod does the same job (`Rivals`; tested offline only).
- [ ] Gear and levels of PMCs in a raid through the headless: not looked at.

**Gate:** bots never spawn in view of or right beside a player; limits hold for a full raid; every loadout tier is better than the one before; with both off, raids and bots are as before.
**Result:** where Muster was at work, never more than 26 bots were alive at once, for a limit of 25. The other parts are only partly checked.

## After 1.0

Nothing here is promised. Reports of players may change the order.

| Order | Work | Why |
|---:|---|---|
| 1 | Look at bug reports of 1.0 | Many features have run on one computer only |
| 2 | Labyrinth: map place, names and hot zones; Reserve: leave through the bunker exits | Built, never seen to work |
| 3 | Retreats, reloading out of sight, peeks | The weakest parts of a fight |
| 4 | Airdrops, PMCs that loot PMCs they killed | They almost never finish |
| 5 | A raid with the mod **Butter** | See section 12 |
| 6 | Full Fika raid with a joining client; interruption test for looting | Open gates |
| 7 | The same raid with and without Outrider | We make no claim about frame rate until then |
| 8 | The report counts "went home" as 0 when the game takes the last steps | Misleading number |

**Decided against: "ghosts",** PMCs without a body far from players. Measured, they would save only another 0.13 to 0.37 ms per frame, and fights, loot and bodies would have to be made up. Worth another look only with 40 or more bots.

## 6. Test tooling

### What each tool is for

| Tool | Use |
|---|---|
| **Outrider 3D Replay** | Watch a raid again in 2D or 3D, with what each bot did. Its button "Bug report" packs everything needed for a fault |
| **Raid report** | One text file per raid: errors, cost, how often each feature worked |
| **Blackbox** | Every decision of a raid, for replays with other settings. "Record decisions", off by default |
| **Paper Maps** | Where you are during a raid |

The bridge to Satellite that this plan once held was not built; the replay mod replaced it.

### Our tools

| Tool | What it does |
|---|---|
| `outrider audit` | Checks every patch target for existence, signature, `[InlinedInto]` and `[SharedBody]` |
| `outrider replay`, `outrider gaps` | Reruns a recording with other settings; lists places no path reaches |
| `deploy.ps1` | Tests, audits, builds and copies to both installs. `-Release` installs the build for players |
| `build-release.bat` | Makes the zip for the Forge, without developer options |
| Scripted test (Ctrl+F8), staged fights (Ctrl+F2) | Scenes that show single features ([how to](tests/TEST_SESSION.md)) |
| Map scan (Ctrl+F11) | Pictures, heights and walls for the maps of the two other mods |

### Test loop

1. Run unit tests, then replay saved raids. No game needed.
2. Run `deploy.ps1`, which includes the patch audit. Build several features before asking for a raid.
3. Play a normal raid. Use staged fights or the scripted test only for what a raid cannot show.
4. Read the raid report, then watch odd moments in the replay.
5. Save any bad moment as a test, fix it, and repeat.

## 7. Behaviour scenarios

| # | Scenario | Pass |
|---:|---|---|
| 1 | Bot sees you, then loses sight | Searches near where you were; does not follow you through walls |
| 2 | Bot hears one distant shot | Investigates an area, not your exact position |
| 3 | Shots land while looting | Magpie releases within the reaction delay; items stay intact |
| 4 | Shots land while questing | Errand pauses, then resumes or replans |
| 5 | Destination becomes unreachable | Limited retries, then another choice |
| 6 | Two bots want one container | Only one reserves it |
| 7 | Squad leader dies | A new leader is chosen or members act alone |
| 8 | One bot spots you | Squadmates learn it at once, as in the game (no delay, see M6) |
| 9 | Each module is turned off in turn | Remaining modules and native AI still work |
| 10 | Five raids in one session | No growth in tracked bots, handlers or memory |
| 11 | Fika client joins | AI runs only on the host or headless |

## 8. Performance test

Use the same machine, map, bot count and route. Run each case at least three times.

| Case | Purpose |
|---|---|
| A. No Outrider | Vanilla baseline |
| B. Core only | Cost of hooks and tracking |
| C. Core plus each module alone | Cost per module |
| D. Everything on | Real use |
| E. Everything on, Blackbox recording | Cost of recording |

**Measured:** Outrider takes 0.03 to 0.12 ms per frame on average in normal raids. None of the cases above was compared yet.

Budgets agreed on 2026-12-26, per frame with about 25 bots:

- Core and Blackbox: at most 0.05 ms average and 0.1 ms p95.
- Everything on, by 1.0: at most 0.5 ms average and 2 ms p95.
- No steady memory growth and no lasting scheduler backlog.

Measure on the machine that runs the AI. With a headless, that is the headless process, so its cost will not appear in your own frame rate.

There may be no SPT 5.0 build of SAIN, Waypoints or Questing Bots to compare against. Until there is, claim results only against vanilla.

## 9. Fika and headless

- AI runs only when solo, hosting, or headless. On a joining client, Outrider stays idle.
- Fika is optional. Detect it by name and keep Fika calls in one adapter.
- The headless has no useful screen, so diagnostics there use files, not overlays.
- Install Outrider in both locations. Authority detection decides which copy runs.

## 10. Original code only

- Do not copy, port or adapt code, data files, quest files, maps or navmeshes from any other mod, whatever its licence.
- Other mods may be studied for ideas, behaviour and lessons learned. Write our own design and implementation.
- Adapting code by renaming or restructuring it still counts as copying.
- Because nothing is reused, the release carries no credits or third-party notices for other mods.
- Links to other mods in these planning documents are research notes and are not shipped.

## 11. Main risks

| Risk | Response |
|---|---|
| Bot can't return cleanly to native AI | Tested first, in M0 |
| .NET to native calls cost too much | One snapshot per decision; measure in M0 |
| Navmesh gaps make questing look broken | Measure in M0, improve in M2 before M5 |
| Interrupted looting corrupts inventories | Use native transactions; 50-interruption gate in M4 |
| Scope grows too fast | Playable release after M3; one module at a time |
| Game update breaks hooks | Patch auditor; affected module disables itself |

## 12. Other mods

Outrider detects these and turns the overlapping module off, with a warning in the log: SAIN (Overwatch), Looting Bots (Magpie), Questing Bots, ORBIT and Phobos (Errand), several spawn mods (Muster), APBS (Quartermaster). Not detected: Waypoints and other mods built on BigBrain. Only SAIN was tried, in one raid on Customs: both ran without errors ([results](tests/RESULTS.md)).

**Butter** (performance, 0.32.0) does no work of ours, so nothing switches off. Compared by reading its source on 2026-12-31:

- No game method is patched by both, and it leaves the update of the bots' brains in place.
- It animates bots that nobody sees less often. Treatments and reloads depend on animations, so healing is the first thing to check.
- It holds a shot when a friend is in the line of fire, and spreads checks of enemies, noises and cover over several frames.
- If bots act oddly with it: its preset `EngineAndPhysicsOnly` leaves bots alone.
