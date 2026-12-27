# Outrider: Implementation Plan

**Status:** M0 passed on 2026-12-25; M1 passed on 2026-12-26; M2 passed on 2026-12-26; M3 in progress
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
| **Errand** | Objectives, quest locations, travel, extraction | Questing Bots (spawning comes in 1.1) | Yes |
| **Blackbox** | Decision recording and test tools | None | Yes; on during development, off by default from 1.0 |
| **Muster** (1.1) | Bot placement: how many, where, when | Spawn mods | Yes |
| **Quartermaster** (1.1) | Loadouts that fit bot and player level | Bot loadout mods | Yes |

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

### M3: Overwatch, first playable

- [x] Measure what native bots know about targets they cannot see (0.5.0, `tests/M3_TEST.md`), to replace only what is unfair. On Customs they were mostly fair: a player who moved unseen was still known exactly in 13 of 1,674 samples, with an average error of 80 m. So Outrider keeps the native senses. What is missing is behaviour: in none of 20 long losses did a bot move 5 m towards the last known place within 15 s. Open: 19 times a bot learned a player's exact place without sight. Hearing without any error is the likely cause, not confirmed.
- [x] Enemy memory with confidence decay; sight and sound observations. Not built: the game's own memory already keeps the last known place. Overwatch ignores it after 60 s.
- [ ] Throttle native vision by LOD. Postponed: its cost has not been measured, and it needs a patch on a busy method. Measure first.
- [ ] Gate `BotsGroup.ReportAboutEnemy` so native group reporting can't bypass fairness rules. Moved to M6 with delayed squad reports: 0.5.0 showed that groups share a target at once, but it is no way to see through walls.
- [ ] Actions: engage, take cover, search, retreat, hold. Measured in 20 raids first: native bots already hold (57% of combat time), use cover, shoot from it and heal, so those stay native. But in 238 of 450 cases a bot that came under fire was still within 3 m after 5 s, and nothing native looks like a retreat. Built: search (0.5.1), run to cover and retreat (0.6.0). On Interchange with 0.6.0 search worked: 24 searches, 14 of them found the target. Shelter never started: 34 times no place passed the game's hiding check. 0.6.1 uses its own check, tests up to 24 places that are not next to each other, and counts how many places each step removes. On Customs it gave 8 runs from 16 choices, and search again found the target in 16 of 23 cases. 0.6.2 lets only bots that can sprint run, gives up on slow runs, drops a wall test that removed nearly every place, and loads its code before the raid (the first use had cost 96 ms in one frame).
- [ ] Reload and heal through native systems. Built in 0.6.0 for bots that retreat; in the 0.6.1 raid the game refused treatment right after a sprint, and one treatment was cut off after 25 s. 0.6.2 tries again and waits up to 45 s. Tested on Factory: starting works, but the two bots that nobody disturbed ended with less health (48 to 34% and 42 to 26%), after one finished treatment each in 24 and 45 s. Nobody hit them in their shelter. Our calls match the game's own heal action, so 0.7.0 records every treatment, by the game and by us. It showed the cause: first aid takes 6 s and treats one wound, then the game blocks the next one for 5 s (`HEAL_DELAY_SEC`). We took that pause for a refusal and began surgery, 33 s long, on a bot that still bled. 0.7.1 does all first aid first, waits out the pause, allows 90 s, and no longer retreats again soon when there was nothing to treat. The 0.7.1 raid (Customs, 335 s) could not show it: the only retreat was found by the enemy as its first aid began. It showed a fault of the game instead: a treatment cancelled that early stays "running" for 30 s. 0.7.2 ends such treatments after 2 to 3 s; raid pending.

**Gate:** fairness tests pass; a bot that loses sight of you searches instead of tracking you; action switching stays within the agreed limit.

### M3b: Difficulty and personality

Moved up from M6 on 2026-12-26. Spec: `spec/difficulty.md`.

- [x] Count a heal only when health rose or a bleeding stopped (0.7.0).
- [ ] Record the time from first sight to first shot, and aim time and spread by distance. Built in 0.7.0; raid pending. Hits need a patch and are left out for now.
- [x] Find out how to change one bot's values without changing others, and in which direction. The game's code shows it: `BotCurrentSettings` belongs to one bot, and `Apply` multiplies it, as the game does for flash and smoke. The detailed groups (`Look`, `Shoot`, `Aiming`) are shared, so they are never written. 0.7.0 reads the values back in the raid.
- [ ] Difficulty sliders, presets and offsets per bot type. Built in 0.7.0 with five sliders. Customs raid: 26 bots changed, values read back as intended, none shared, none reset. Comparing presets needs raids with other presets. Recoil control waits, because its values are shared.
- [ ] Four personality sliders and six profiles, fed into the existing search and shelter rules. Built in 0.7.0; raid pending.
- [x] Investigate and ambush: measured in 10 raids, the game does both (`spec/overwatch.md`). Not built.
- [ ] Peek around and over cover. Built in 0.8.0; raid pending.
- [ ] Push (`spec/overwatch.md`). Built in 0.15.0; raid pending.

**Gate:** first shot delay and hit rate rise from Easy to Hard in recordings; Vanilla changes nothing; no reaction under 0.2 s.

### M4: Magpie

Spec: `spec/magpie.md`.

- [ ] Measure what the game's own looting already does. Visits measured from old recordings (`spec/magpie.md`): PMCs loot often. What they take is recorded since 0.9.0; raid pending.
- [ ] Loot own kills with the game's own body search. Built in 0.9.0; raid pending.
- [ ] Prove that a held bot can run and cancel the game's own item moves.
- [ ] Looting takes 5 to 20 s by size, and bots check bodies of others (built in 0.12.0; raid pending).
- [ ] Loot index built at raid start and updated by loot events.
- [ ] Avoid mines and locked doors while a module moves a bot.
- [ ] Choose, reserve, approach, open, search and take.
- [ ] Item value, space, weight and gear upgrade rules.
- [ ] Safe cancel when combat starts mid-transaction.
- [ ] Check `DiscardLimitsEnabled`, which Looting Bots documents as a cause of PMC discard errors.

**Gate:** no lost or duplicated items across 50 interrupted loot attempts; Fika clients see the same items as the host.

### M5: Errand

Spec: `spec/errand.md`.

- [ ] Developer key that saves places for our own map data.
- [ ] Objectives from in-scene quest zones plus our own per-map JSON. Built in 0.8.0 from quest zones and the map's bot areas, including places of the player's own tasks; raid pending. Our own JSON only if these are not enough.
- [ ] Scavs stay near their post (0.8.0; raid pending).
- [ ] Goals for PMCs, duties for scavs, letting go of old noises, visits to the player's task places (built in 0.12.0; raid pending).
- [ ] Take loot out of airdrops. Built in 0.14.0 with the game's own looting code; raid pending.
- [ ] Hot zones that the user marks (Ctrl+F9) or writes into a file. Built in 0.14.0; 3 of 7 reached in one raid. Priorities, built-in places for Interchange and F12 presets built in 0.16.0; raid pending.
- [ ] Scoring by distance, value, direction and crowding.
- [ ] Steps: travel, hold, search area, loot area (asks Magpie), extract.
- [ ] Followers stay with their leader.
- [ ] Extraction: bots leave through exits, also for Fika clients. Built in 0.14.0 for PMCs and player scavs; raid and client pending.

**Gate:** bots complete objectives on three maps without crowding one location, and give way correctly to combat and looting.

### M6: Squads and depth

Spec: `spec/squads.md`.

- [ ] Flanking: one goes round the side while another keeps the enemy busy. Built in 0.14.0; raid pending.
- [x] Delayed squad reports, orders to pin: left out. `BotsGroup.ReportAboutEnemy` sets one shared position that the reporter itself uses, so a delay would blind him too. The one who keeps the enemy busy fights under the game's own AI.
- [ ] Squad styles: Raiders, Operators, Ghosts, Rookies, Regulars. Built in 0.14.0; raid pending.
- [x] Teamwork and Tactics sliders: replaced by the choice of a style. Tactics is a value of the style; Teamwork only made sense with delayed reports.
- [ ] Precomputed cover cache per map, only if measurements show a need.

**Gate:** squad scenarios in section 7 pass, and a recording can explain every order.

### M7: Release

- [ ] Presets, settings page (`spec/configuration.md`), documentation and a check that no third-party code or data is included.
- [ ] Full benchmark and soak test, solo and headless.
- [ ] Custom navmeshes, only for maps with measured gaps.

### 1.1: Placement and loadouts

Specs: `spec/muster.md` and `spec/quartermaster.md`. Both need a small server part, `Outrider.Server`, in the same download.

- [x] Server project with a proof: one hook in bot generation, called once per bot (0.14.0, 5,600 bots).
- [ ] Whose level counts in a headless raid. 0.14.0 uses the average level of the players, not the headless's own; raid pending.
- [ ] Quartermaster: item ratings, level policy, offline test. Built in 0.14.0 and tested offline; raid pending. At least three spare magazines and loose rounds built in 0.17.0.
- [ ] Muster (built in 0.10.0 without a server part; placement and hostility work, refill by count works since 0.11.0): order one group at a chosen point; then the plan for a whole raid, limits and distance checks. Hostility between PMCs and scavs comes with a least number of living scavs, so that PMCs cannot empty the map.
- [x] Turn each off automatically when another mod does the same job (0.14.0, `Rivals`; tested offline only).
- [ ] Benchmark again, since more living bots cost more.

**Gate:** bots never spawn in view of or right beside a player; limits hold for a full raid; every loadout tier is better than the one before; with both off, raids and bots are as before.

**Later:** low-cost simulation of distant bots, hotspot director.

## 6. Test tooling

### What each map tool is for

| Tool | Use | Limits |
|---|---|---|
| **Dynamic Maps** (installed, 1.4.0) | Glance at positions during a raid | Shows where, not why |
| **Satellite 2.0.0** (supports SPT 5.0, not found in either install) | Live browser map and raid replay | Has no built-in support for Outrider decisions |
| **Blackbox** (ours) | Why each bot did what it did; replay with other settings | No detailed map picture |

Satellite needs its plugin on every player's game **and** the headless. Its page is `https://127.0.0.1:6969/satellite/`.

**Satellite bridge.** Satellite looks up SAIN, ORBIT and COMET by assembly name, so it will not recognise Outrider automatically. It also reads `Brain.ActiveLayerName()`:

1. In developer mode only, postfix that method (the auditor rejects it because game code inlines it, so this needs a documented exception and proof that Satellite's own call is still caught) to return text such as `Overwatch: Search`. Confirm this shows up in Satellite.
2. Later, propose an Outrider integration to its author. Do not pretend to be another mod.

### Tools to build

| Tool | Milestone | What it does |
|---|---|---|
| `outrider audit` | M0 | Checks every patch target for existence, signature, `[InlinedInto]` and `[SharedBody]` |
| `deploy.ps1` | M0 | Builds and copies to both installs; stops if a game is running or the builds differ |
| Developer keys | M0 | Send the nearest bot to a point, release all, write a report; forced actions come in M3 |
| Blackbox recorder | M1 | Writes snapshots, scores, leases, actions and failures to a size-limited file |
| `outrider replay` | M1 | Reruns a recording offline with other settings and lists changed decisions |
| `outrider report` | M1 | Makes one HTML file: per-bot timeline, scores, path trace and warnings |
| Benchmark table | M1 | Adds one CSV line per raid, for the section 8 comparisons |

The report flags bots that may be stuck, rapid action switching, repeated path failures, very long leases and incomplete recordings. Targets with no supporting observation (M3) and abandoned loot (M4) come with the modules that produce them.

### Daily test loop

1. Run unit tests, then replay saved raids. No game needed.
2. Run `deploy.ps1`, which includes the patch audit.
3. Play or spectate a raid in solo with Dynamic Maps open.
4. Review movement in Satellite and decisions in the Blackbox report.
5. Save any bad moment as a replay test, fix it, and repeat.
6. Repeat on the headless before closing a milestone.

## 7. Behaviour scenarios

| # | Scenario | Pass |
|---:|---|---|
| 1 | Bot sees you, then loses sight | Searches the last known area; never aims at your hidden position |
| 2 | Bot hears one distant shot | Investigates an area, not your exact position |
| 3 | Shots land while looting | Magpie releases within the reaction delay; items stay intact |
| 4 | Shots land while questing | Errand pauses, then resumes or replans |
| 5 | Destination becomes unreachable | Limited retries, then another choice |
| 6 | Two bots want one container | Only one reserves it |
| 7 | Squad leader dies | A new leader is chosen or members act alone |
| 8 | One bot spots you | Squadmates learn only after the configured delay |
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

## 12. Conflicts

Since 0.14.0 Outrider detects these and turns the overlapping module off with a warning in the log: SAIN (Overwatch), Looting Bots (Magpie), Questing Bots, ORBIT and Phobos (Errand), several spawn mods (Muster), APBS (Quartermaster). Not detected: Waypoints and other mods built on BigBrain. No combination was tried in a raid.
