# Outrider — Requirements

**Status:** Built as 1.0.0 (2026-12-31). What is not met yet: `IMPLEMENTATION_PLAN.md`, "After 1.0"  
**Target:** SPT 5.0.0 / EFT 1.3.5.1-48982 (IL2CPP); exact build declared per release  
**Implementation:** Standalone C# BepInEx 6 IL2CPP plugin (`net10.0`)  
**Plan:** `IMPLEMENTATION_PLAN.md`  
**Detailed specs:** `spec/README.md`, one file per module  
**Third-party AI/navigation framework dependencies:** None

---

## 1. Product goal

Deliver one configurable, performance-friendly SPT mod covering bot combat, navigation, looting, questing, placement and loadouts, with each area switchable as a module. Bots should make believable decisions using limited information, coordinate with teammates, and adapt to threats, environment, equipment, personality, and difficulty.

The plugin owns its AI logic and integrates directly with EFT's native bot, navigation, movement, combat, and lifecycle systems. It must not require BigBrain, Waypoints, SAIN, Looting Bots, or Questing Bots.

| Module | Scope |
|---|---|
| Outrider Core | Brain hook, registry, scheduler, snapshots, activity control (always on) |
| Trailhead | Pathfinding, doors, stuck recovery, optional navmeshes |
| Overwatch | Perception, memory, combat, squads |
| Magpie | Looting and gear upgrades |
| Errand | Objectives, travel, extraction |
| Blackbox | Decision recording and test tools (off by default, left out of the release) |
| Muster | Bot placement: numbers, places, times |
| Quartermaster | Loadouts that fit bot and player level |

## 2. User goals

Users must be able to install the plugin with only its documented base runtime requirements, select and edit presets, configure bot types/personality/difficulty, tune performance budgets, enable or disable tactical systems, inspect decisions in debug mode, and import/export presets.

## 3. Functional requirements

Priority: P0 = first usable release; P1 = 1.0; P2 = optional later module.

### FR-001 — Standalone plugin lifecycle [P0]

- Load through the supported BepInEx lifecycle.
- Detect exact SPT/EFT build and required runtime components.
- Register and unregister events safely.
- Clean up bot state on despawn, death, and raid shutdown.
- Do not retain stale game object references.

**Acceptance:** Loads on the pinned build; repeated raid cycles do not accumulate state or event handlers.

### FR-002 — Native EFT AI integration [P0]

- Integrate directly with EFT bot owners, brains, decision interfaces, movement, and action APIs available in the target build.
- Own the tactical decision pipeline without using BigBrain or another external behaviour-layer framework.
- Preserve native movement, navigation, weapon handling, animation, and interactions wherever possible.
- Use narrow Harmony patches only where supported extension points are unavailable.
- Validate patch targets and disable affected features safely if a target changes.

**Acceptance:** Custom decision logic can control supported tactical behaviours while native game execution systems remain operational. No BigBrain assemblies, namespaces, or references are present; detecting it by plugin ID to warn about a conflict is allowed.

### FR-003 — Native navigation and movement [P0]

- Use EFT's native navigation/pathfinding and movement systems.
- Provide a version-isolated adapter for route queries and movement requests.
- Handle unreachable destinations, failed path requests, and interrupted movement.
- Do not require Waypoints. Navigation improvements belong to Trailhead (FR-025).

**Acceptance:** A failed native movement request produces a bounded retry, fallback, or action failure; it never traps a bot in an infinite retry loop. No Waypoints assemblies, namespaces, or references are present; detecting it by plugin ID to warn about a conflict is allowed.

### FR-004 — Perception [P0]

- Evaluate visibility using native game perception where suitable, supplemented by controlled line-of-sight checks where needed.
- Convert supported game sound events into observations.
- Store source, timestamp, confidence, and uncertainty.
- Budget and stagger expensive checks.
- Never grant bots implausible enemy information.

**Acceptance:** Losing sight transitions to last-known-position tracking; sound-only information is not treated as confirmed visual contact.

### FR-005 — Enemy memory [P0]

- Maintain bounded private enemy tracks.
- Store last-known position, timestamp, source, and confidence.
- Decay confidence and expire stale tracks.
- Safely remove despawned entities.

**Acceptance:** Bots investigate uncertain areas without treating stale coordinates as current target positions.

### FR-006 — Decision engine [P0]

- Implement hierarchical high-level modes and utility-based action selection internally.
- Actions expose preconditions, scoring, execution, completion, failure, interruption, cooldown, and diagnostic reason.
- Prevent rapid action switching through thresholds and hysteresis.

**Acceptance:** A fixed evaluation snapshot produces stable scoring; an active action is not restarted on every decision tick.

### FR-007 — Basic tactical actions [P0]

P0, where native APIs permit:

- Hold position.
- Seek/reposition to cover using native cover points.
- Search a last-known enemy area or sound area.
- Engage confirmed target through native combat controls.
- Reload and heal at appropriate opportunities.
- Retreat/disengage.

P1: regroup with squad.

**Acceptance:** Actions have explicit termination and failure paths; failed movement cannot lock a bot indefinitely.

### FR-008 — Cover evaluation [P1]

- Score destinations using threat direction, protection, route exposure, travel cost, reachability, and teammate occupancy.
- Use native movement/navigation to reach the chosen destination.
- Cache results and provide fallback behaviour.

**Acceptance:** Cover selection changes with threat direction and does not repeatedly retry rejected positions without a meaningful state change.

### FR-009 — Squad communication [P1]

- Share selected observations through an internal squad blackboard.
- Preserve source, timestamp, confidence, and expiry.
- Configure communication delay, range, and reliability.
- Do not grant global enemy knowledge.
- Gate native group reporting (`BotsGroup.ReportAboutEnemy`) so it cannot bypass delay, range, or reliability.

**Acceptance:** Squadmates can react to valid teammate reports; reports expire or lose confidence; solo bots work without squad logic.

### FR-010 — Squad tactics [P1]

- Assign temporary roles and objectives.
- Support coordinated push, flank, suppression, regroup, and rear security where applicable.
- Avoid duplicate assignments.
- Reassign roles when members become unavailable.
- Allow local bots to reject unsafe orders.

**Acceptance:** A squad can assign a flanker while other members support or maintain security; failed routes trigger replanning or cancellation.

### FR-011 — Personality profiles [P1]

Provide configurable Aggressive, Cautious, Defensive, Tactical, Opportunistic, and Unpredictable profiles. Personality changes action preferences and risk tolerance, not perception fairness.

- Sliders from 0 to 100: Aggression, Courage, Composure, Persistence, Teamwork, Tactics.
- Squad styles (Raiders, Operators, Ghosts, Rookies, Regulars) move the sliders of all members.
- Details: `spec/difficulty.md`, `spec/squads.md`.

**Acceptance:** Profiles produce measurable behavioural differences under equivalent scenarios without granting perfect information.

### FR-012 — Difficulty profiles [P1]

Keep difficulty separate from personality. Difficulty may tune reaction delay, perception quality, memory retention, decision cadence, communication reliability, and supported native aim parameters.

- Presets Easy, Normal, Hard and Realistic, and Vanilla, which changes nothing.
- Sliders from 0 to 100, 50 being the game's own value: Reaction, Aim speed, Accuracy, Recoil control, Sight range, Hearing range.
- At least 0.2 s from first sight to first shot at every setting.
- Details: `spec/difficulty.md`.

**Acceptance:** The same personality can be tested at multiple difficulty levels; difficulty does not equal wallhack vision or zero reaction time.

### FR-013 — Configuration [P0]

- Human-readable JSON with schema version.
- Validation, safe defaults, and actionable error messages.
- Module switches (FR-021).
- P1: preset import/export; per-bot-type, difficulty, and personality overrides; documented precedence.

Precedence, from weak to strong: `Default → Preset → Bot type → Squad style → Personality → User's slider`. Details: `spec/configuration.md`.

**Acceptance:** Missing fields receive defaults; invalid values are rejected or safely clamped; older schemas are migrated or rejected clearly.

### FR-014 — Central performance scheduler [P0]

- Central scheduler; no full AI evaluation for every bot every frame.
- Stagger bot jobs across frames.
- Prioritize by threat and relevance.
- Budget perception and navigation work.
- Expose scheduler backlog.
- Defer work safely when budget is exhausted.

**Acceptance:** Expensive checks are not synchronized for all bots; backlog and processing cost are observable.

### FR-015 — Performance LOD [P0]

Implement High, Medium, Low, and Dormant tiers. LOD changes update frequency and expensive work, not information fairness. Dormant means a living but distant and inactive bot; despawned bots are removed, not dormant.

**Acceptance:** Nearby active combat bots receive more work than distant idle bots; despawned bots receive no scheduled work.

### FR-016 — Diagnostics [P1]

Expose current mode, active action, action scores, enemy confidence/source, squad role, LOD, and recent failures in developer mode. Bound all logs and buffers.

**Acceptance:** Developers can explain a bot decision without unbounded memory growth.

### FR-017 — Configuration UI [P1]

Provide grouped settings, preset selection, safe live updates, restart-required indicators, and descriptions for advanced settings.

**Acceptance:** Supported settings can be changed without manually editing JSON; invalid values are reported.

### FR-018 — Optional AI Director [P2]

An extension of Errand may distribute broad patrol/investigation objectives around raid hotspots. It must not control individual combat decisions or grant player-location knowledge. It must respect bot limits and native navigation constraints.

**Acceptance:** Disabling the director leaves individual and squad combat AI operational.

### FR-019 — Compatibility and patch safety [P0]

- Maintain an exact tested build manifest.
- Isolate version-sensitive game calls.
- Validate Harmony targets before patching.
- Feature-gate optional patches.
- Log detected versions and active integrations.
- Refuse patch targets that are missing, changed, or flagged as inlined; review targets flagged as sharing a body.
- Detect overlapping AI mods and disable the overlapping module with a warning.
- Do not require BigBrain, Waypoints, or SAIN.

**Acceptance:** Changed patch targets are detected at startup and affected features fail safely with a clear message.

### FR-020 — Preset portability [P1]

Presets are versioned, contain user-facing configuration only, validate on import, and exclude machine-specific paths or runtime entity data.

**Acceptance:** A preset can be moved to another compatible installation and imported successfully.

### FR-021 — Module switches [P0]

- Trailhead, Overwatch, Magpie, Errand, Muster and Blackbox can each be turned on or off; Quartermaster through the preset `Server`.
- A disabled module applies no patches, schedules no jobs, and builds no indexes.
- Changes take effect on the next raid.

**Acceptance:** Every on/off combination loads and completes a raid; disabled modules report zero patches and zero scheduled work.

### FR-022 — Activity control [P0]

- Exactly one owner controls a bot at a time: native EFT or one module.
- Priority: protected native behaviour, combat/survival, extraction, looting, objectives, native patrol.
- Every handover records its reason and cleans up movement and pending work.
- With Overwatch off, other modules release the bot when the native brain has an enemy.

**Acceptance:** Combat interrupts looting and questing without leaving a stuck bot, and control returns to native AI cleanly.

### FR-023 — Magpie looting [P1]

- Find containers, corpses, and loose items through one shared, event-updated index.
- Reserve targets so bots do not compete for the same item.
- Consider value, space, weight, bot type, and gear upgrades.
- Use native inventory transactions with timeout and safe cancellation.
- Do not give bots knowledge of a container's contents before searching it.

**Acceptance:** 50 interrupted loot attempts produce no lost or duplicated items; Fika clients see the same result as the host.

### FR-024 — Errand objectives [P1]

- Build objectives from in-scene quest zones and project-owned per-map data.
- Score by distance, value, direction, crowding, and bot type.
- Support travel, hold, search area, loot area through Magpie, and extract.
- Keep followers with their leader.
- Do not use live player positions to choose objectives.

Which bots appear where is the job of Muster (FR-029).

**Acceptance:** Bots complete objectives on three maps, spread out across locations, and yield to combat and looting. Loot steps are skipped when Magpie is off.

### FR-025 — Trailhead navigation [P0 basics, P1 navmeshes]

- P0: better native path requests, central path budget, bounded retries, door handling, stuck recovery.
- P0: measure navigation gaps per map.
- P1: custom navmesh data only for maps with measured gaps.
- Turning Trailhead off restores native navigation.

**Acceptance:** Fewer failed paths and stuck bots than vanilla on the same routes.

### FR-026 — Blackbox and test tooling [P0]

- Record snapshots, scores, actions, leases, and failures to a size-limited file.
- Replay recordings offline with different settings and compare decisions.
- Write a short report per raid. Watching raids again belongs to the mod Outrider 3D Replay (0.42.0).
- Audit patch targets before launch and deploy to game and headless installs.
- Work alongside map and replay mods without requiring any.

**Acceptance:** A bad decision seen in a raid can be found in the report and reproduced offline.

### FR-027 — Fika and headless authority [P0]

- Run AI only in solo, on the Fika host, or on the headless client.
- Stay idle on joining clients.
- Fika remains optional and is isolated in one adapter.

**Acceptance:** Each bot has exactly one machine making its decisions in solo, hosted, and headless raids.

### FR-029 — Muster placement [P1]

- Plan the number, kind, group size, place and time of PMC and scav groups for the whole raid.
- Keep a least distance to every player and never spawn in a player's sight; drop a group rather than force it.
- Respect limits per map, and pause when frames get slow.
- Leave bosses and events to the game.
- Turn off when another spawn mod is present, or when its server part is missing.

**Acceptance:** In ten raids no bot appears too close to or in sight of a player, limits hold, PMCs do not wipe out the scavs, and a raid is never without bots. Details: `spec/muster.md`.

### FR-030 — Quartermaster loadouts [P1]

- Choose weapons, ammunition, armour and medicine by bot level, from ratings calculated from item data.
- Set PMC levels relative to the players in the raid, also with a headless.
- Change only a copy for each bot, never the server's database.
- Leave bosses unchanged.
- Turn off when another loadout mod is present.

**Acceptance:** In 1,000 generated bots per tier each tier is better than the one before, and every bot has a working weapon with ammunition. Details: `spec/quartermaster.md`.

---

## 4. Non-functional requirements

### NFR-001 — Performance

- No full decision evaluation for every bot every frame.
- Explicit budgets for perception and native navigation queries.
- Minimize allocations in hot paths.
- Measure low, typical, and stress bot populations.
- Establish numeric budgets from a reproducible baseline; do not claim unsupported FPS gains.
- Share snapshots, path queries, raycasts, and loot data between modules.
- Read each game object once per decision; avoid repeated .NET-to-IL2CPP calls.
- Throttle native AI work where safe, since added AI cannot be cheaper than vanilla on its own.

### NFR-002 — Stability

- Handle missing patch targets, despawned entities, invalid paths, and malformed configuration.
- Clean up all event subscriptions and scheduled jobs.
- Optional feature failures must not disable unrelated systems.

### NFR-003 — Fairness

- No permanent player tracking through walls. Fair help is allowed since 0.44.0 (user, 2026-12-30): a bot guesses close to an enemy it lost and keeps it in mind for a while. A setting turns it off.
- No instant global enemy knowledge.
- No perfect localization from approximate sound data.
- Reactions follow the skill of the bot: about 0.4 s for easy bots, about 0.1 s for very hard ones and bosses.
- Memory confidence decays.

### NFR-004 — Maintainability

- Keep Unity/EFT references out of core decision logic.
- Use adapters for native game integration.
- Keep Harmony patches narrow and documented.
- Avoid BigBrain and Waypoints references entirely.
- Document configuration and integration contracts.

### NFR-005 — Configurability

Important tactical and performance parameters must be configurable with playable defaults and documented safe ranges.

### NFR-006 — Compatibility

Each release declares exact tested SPT/EFT and BepInEx/runtime versions. Compatibility is never inferred from major/minor version alone.

### NFR-007 — Privacy

No telemetry or external network calls by default. Presets contain configuration only.

### NFR-008 — Original implementation

All shipped code and data must be original to this project. Other mods may inform ideas only; no code, quest data, maps, or navmeshes may be copied or adapted from them, whatever their licence.

---

## 5. Performance acceptance plan

Record a vanilla baseline and mod-enabled result using the same raid, map, bot population, player route, and machine. Compare main-thread CPU time, average and p95 frame time, scheduler time, raycasts, native navigation queries, managed allocations/GC, LOD distribution, and scheduler backlog.

Test low, typical, and stress populations. Define numeric budgets after baseline collection. A release fails performance acceptance if it creates sustained scheduler backlog, unbounded allocations, or a material regression beyond the agreed project budget.

---

## 6. Implementation milestones

See `IMPLEMENTATION_PLAN.md`, the only source for milestones, gates, and order.

---

## 7. Definition of Done

A feature is complete only when its requirements and configuration are documented; ownership and integration boundaries are clear; failure, interruption, and cleanup paths exist; core logic has tests; in-raid validation is complete; performance impact is measured; diagnostics are useful; and compatibility is verified against the pinned build.

---

## 8. Research references (not dependencies)

- [SAIN](https://github.com/Solarint/SAIN) — behavioural and feature reference.
- [Looting Bots](https://github.com/ozen-m/SPT-LootingBots), [Questing Bots](https://github.com/dwesterwick/SPTQuestingBots), [ORBIT](https://github.com/Chazut/ORBIT) — looting and objective references.
- [Satellite](https://github.com/MrFums/Satellite) — raid map and replay tool for testing.
- [SPT](https://github.com/sp-tarkov) — platform and game integration context.
- [BepInEx](https://github.com/BepInEx/BepInEx) — plugin lifecycle.
- [Harmony](https://github.com/pardeike/Harmony) — runtime patching.

BigBrain and Waypoints are intentionally excluded from the architecture, code references, dependencies, and installation requirements.
