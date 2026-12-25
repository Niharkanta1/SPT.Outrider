# Outrider — Technical Specification

**Status:** Draft  
**Target:** SPT 5.0.0 / EFT 1.3.5.1-48982; exact build declared per release  
**Implementation:** Standalone C# BepInEx 6 IL2CPP client plugin (`net10.0`)  
**Plan:** `IMPLEMENTATION_PLAN.md`  
**External AI/navigation frameworks:** None

---

## 1. Vision

Build one original, performance-conscious bot AI mod for SPT with switchable modules: Trailhead (navigation), Overwatch (combat), Magpie (looting), Errand (objectives), and Blackbox (test recording), all on a shared Outrider Core. Bots should behave more like human tactical-shooter players: perceive threats fairly, remember incomplete information, make context-aware decisions, use the game's movement and combat systems, and coordinate with teammates.

The framework owns its perception, memory, decision-making, tactical planning, squad coordination, configuration, and scheduling. It does **not** depend on BigBrain, Waypoints, SAIN, or another third-party bot-AI framework.

### 1.1 Core principles

1. Fair information: no permanent wallhack, global enemy tracking, or instant squad-wide knowledge.
2. Believable behaviour: bots can hesitate, lose contact, make mistakes, and have distinct personalities.
3. Tactical intent: actions are selected from context, risk, resources, objectives, and personality.
4. Native game execution: reuse EFT's existing bot, movement, navigation, weapon, animation, and interaction systems wherever possible.
5. Performance first: staggered scheduling, explicit work budgets, caching, LOD, and bounded memory.
6. Modular ownership: game integration is isolated from the AI core.
7. Explainability: debug mode can show why an action was selected.
8. Graceful compatibility: version-sensitive integration points are validated and fail safely.

---

## 2. Scope

### 2.1 In scope

- Standalone BepInEx plugin.
- Direct integration with EFT/SPT bot AI and lifecycle APIs.
- Harmony patches only where necessary and validated against the target build.
- Own perception, sound investigation, threat tracking, and memory.
- Own hierarchical decision model and utility-based action selection.
- Own tactical action lifecycle and interruption.
- Native EFT movement execution, with Trailhead improving path requests, doors, and stuck recovery.
- Looting through native inventory transactions.
- Objectives, travel, and extraction.
- Fika host and headless support.
- Decision recording and offline replay.
- Cover selection, flanking, suppression, retreat, healing, regrouping, and investigation where supported by game APIs.
- Squad communication, shared reports, temporary roles, and coordinated tactics.
- Configurable bot profiles, personalities, difficulty, and presets.
- Central scheduler, performance LOD, metrics, and debug tooling.
- Optional raid-level AI Director as an independent module.

### 2.2 Explicitly out of scope

- BigBrain integration or dependency.
- Waypoints integration or dependency.
- SAIN integration or dependency.
- Replacing Unity's pathfinding engine. Custom navmesh data is allowed only for maps with measured gaps.
- Bot spawn control in 1.0 (planned for 1.1).
- Copying or adapting code or data from other mods, whatever their licence.
- Reimplementing weapon handling, animation, ballistics, or movement physics.
- Runtime neural-network/LLM inference.
- Guaranteed human-level tactical performance.
- Multiplayer beyond running AI on the Fika host or headless client.

---

## 3. Runtime and dependency model

### 3.1 Required runtime

- SPT/EFT build targeted by the release.
- BepInEx 6 IL2CPP loader and .NET 10 runtime supplied by the target SPT environment.
- Harmony patching facilities available in that environment.
- Unity/EFT assemblies for native bot, world, navigation, and combat integration.

BigBrain and Waypoints are **not required** and must not be referenced by the project, package manifest, or user installation instructions. The only exception is detecting them by plugin ID at startup to warn about a conflict.

### 3.2 Standalone integration strategy

The plugin integrates directly with the game's existing AI objects and APIs.

Use this order of preference:

1. Public or stable EFT/SPT extension APIs.
2. Existing bot owner, brain, decision, movement, and navigation interfaces.
3. Narrow Harmony patches around specific decision points where direct extension is unavailable.
4. Reflection only for version-sensitive members that cannot be accessed otherwise, isolated behind adapters and validated at startup.

Do not broadly replace the entire EFT bot controller. Preserve native systems for pathfinding, movement, aiming, shooting, weapon state, animation, and interactions unless a measured requirement proves replacement necessary.

#### IL2CPP rules

- The plugin derives from `BasePlugin`; injected Unity components are registered with `ClassInjector`.
- Game methods support Harmony prefixes and postfixes, not transpilers.
- Inlined methods may never reach a patch. Methods with shared bodies may affect unrelated callers. Audit both before patching.
- Every game member read crosses from .NET to native code and may allocate a wrapper. Copy needed values once per decision.

#### Brain hook

Prefix `AICoreAgent<BotLogicDecision>.Update`. If a module holds the bot's lease, run its action and skip the native update; otherwise let the native update run. Prefer this over patching strategy methods that return generic IL2CPP structs.

Releasing a bot must leave its native brain able to continue. This is the first go/no-go test.

Static inspection of the pinned build found these candidate hooks without an inlining flag: `BotOwner.Activate`, `BotOwner.Dispose`, `BotsController.Init`, `LookSensor.CheckAllEnemies`, `EnemyInfo.CheckLookEnemy`, `BotHearingSensor.OnSoundPlayed`, `BotPathFinderCorePoints.FindPath`. `BotOwner.PostActivate` is flagged as inlined and must not be used. Runtime confirmation is still required.

### 3.3 Integration boundary

`IGameBotAdapter` exposes a small, version-isolated API:

- Read bot identity, position, health, stance, weapon state, current task, and squad membership.
- Read native enemy observations and game perception events.
- Query native path availability and request movement to a destination.
- Request aiming, firing, stance, reload, heal, interaction, and other supported actions.
- Subscribe to bot spawn/despawn, damage, shot, death, raid start, and raid end events.

Core AI code consumes framework-owned snapshots and does not directly access Unity/EFT objects. All Unity/EFT calls remain on the main thread unless the relevant API explicitly documents thread safety.

### 3.4 Native navigation contract

Trailhead improves how paths are requested but does not replace Unity pathfinding. It routes `BotPathFinderCorePoints.FindPath` through `NavMesh.CalculatePath`, applies one shared path budget, and handles doors, retries, and stuck bots. When Trailhead is off, native behaviour is unchanged.

The framework asks the native EFT navigation/movement layer to move bots to tactical destinations.

The AI may score candidate destinations and routes using available game information, but the game remains responsible for path calculation and physical movement. If the native API cannot expose a required query, use a small adapter or a narrowly scoped patch; do not silently introduce a third-party navigation dependency.

---

## 4. Architecture

```text
Outrider
├── Core            (no EFT/Unity references)
│   ├── Snapshots, Memory, Decision, Scheduling
│   ├── Activity    (leases and priorities)
│   ├── Overwatch, Magpie, Errand, Trailhead   (pure decision logic)
│   └── Configuration, Profiles
├── Plugin          (EFT/Unity/BepInEx/Harmony)
│   ├── Bootstrap, PatchRegistry, BuildCompatibility
│   ├── Adapters    (bot, navigation, combat, inventory, world)
│   ├── Modules     (one folder per module)
│   ├── Fika        (optional authority adapter)
│   └── Diagnostics (Blackbox recorder, developer commands)
├── Tools           (audit, replay, report, deploy)
└── Tests
```

Start with these four projects. Split further only when there is a clear need.

### 4.0 Activity leases

One owner controls a bot at a time. Priority, highest first: protected native behaviour, combat/survival, extraction, looting, objectives, native patrol. Each lease has an owner, reason, start time, and cancel path. Modules ask Core for a lease and never call each other directly.

A disabled module registers no patches, jobs, or indexes.

### 4.1 Data flow

1. Game events and scheduled jobs produce observations.
2. Observations update private bot memory.
3. A communication model selectively shares reports with squad members.
4. The central scheduler chooses which bots need decision evaluation.
5. Utility considerations score eligible actions within the current high-level mode.
6. The action executor validates and requests execution through native EFT systems.
7. Completion, failure, and interruption update bot state and cooldowns.
8. Metrics and optional decision traces record the outcome.

The decision engine must not call Unity or EFT APIs directly.

---

## 5. Perception and fair information

### 5.1 Vision

Vision evaluation should use available game perception data and, where necessary, controlled line-of-sight checks. Consider field of view, distance, obstruction, target exposure/movement, lighting information exposed by the game, bot stance, suppression, and perception skill.

Avoid a raycast for every bot-target pair every frame. Schedule visibility checks, batch them where possible, reuse short-lived results, and invalidate cached results when relevant positions or geometry change.

Prefer native EFT perception where it is reliable and exposes sufficient information. The framework may augment it, but must not accidentally double-count perception or grant information unavailable to the bot.

### 5.2 Hearing

Convert supported game events into sound observations:

- Gunshots and suppressed shots.
- Footsteps and movement.
- Explosions and impacts.
- Doors and other relevant interactions when exposed by the game.

Each observation contains event type, estimated position, timestamp, uncertainty, and confidence. Do not claim exact localization when the event only supports an approximate direction or area.

### 5.3 Enemy tracks

Each track stores last-known position, last observation time, source, confidence, estimated movement when enough observations exist, and threat estimate.

Confidence decays with time and uncertainty. A bot that loses visual contact must search a plausible area rather than aim indefinitely at a stale exact position.

### 5.4 Information sources

Keep direct observation, squad report, and inference distinct. Each source has separate confidence and expiry rules. Squad reports have configurable delay, range, and reliability.

---

## 6. Memory

Each bot owns bounded short-term memory:

- Enemy tracks.
- Recent sounds and investigation areas.
- Suppression and incoming-fire direction.
- Known danger areas.
- Recently searched locations.
- Squad orders and role assignments.
- Recent tactical actions and failure cooldowns.

Squad memory is a separate blackboard containing only communicated information. Use TTL, confidence decay, fixed collection limits, and safe cleanup. Never retain destroyed Unity/EFT entity references.

---

## 7. Decision architecture

### 7.1 Hybrid model

Use a hierarchical state machine for broad operating modes and Utility AI for action selection within each mode.

Modes:

- Idle/Patrol
- Suspicious
- Investigating
- Combat
- Disengaging
- Regrouping
- Healing/Recovering
- Objective movement

Modes constrain eligible actions; they should not encode every tactical choice as a fixed script.

### 7.2 Utility scoring

Score eligible actions from normalized considerations:

```text
score(action) =
    weightedConsiderations(context)
    * personalityModifier
    * difficultyModifier
    * actionAvailability
```

Considerations include threat proximity, health, injury, ammo, suppression, cover quality, enemy confidence, squad role, teammate position, route availability, recent repetition, and risk tolerance.

Use thresholds, cooldowns, hysteresis, and interruption priorities to prevent action oscillation. Keep scoring deterministic for a fixed snapshot except for explicitly configured tie-breaking.

### 7.3 Initial action catalogue

- Hold position.
- Seek/reposition to cover.
- Peek and observe.
- Engage a confirmed target through native combat controls.
- Suppress a credible enemy position.
- Reload at a safe opportunity.
- Heal/recover behind cover.
- Investigate sound.
- Search a last-known area.
- Flank.
- Push with teammate support.
- Retreat/disengage.
- Regroup.
- Guard a location.
- Follow a squad objective.

### 7.4 Action lifecycle

Every action implements preconditions, start, update, completion, failure, cancellation/interruption, cooldown, and diagnostic reason. An active action is not restarted on every decision tick.

---

## 8. Tactical systems

### 8.1 Cover

Generate candidate destinations using available world geometry and native navigation information. Evaluate protection relative to known threat directions, route exposure, travel cost, reachability, occupancy, teammate conflicts, and recent rejection.

The framework chooses a tactical destination; native EFT navigation and movement execute the route. Cache candidates and reevaluate only when relevant context changes.

### 8.2 Flanking

Require a credible enemy position and sufficient confidence. Score candidate destinations for angle, route cost, exposure, and squad coordination. Avoid duplicate flank assignments. Abort when contact confidence collapses, route execution fails, or the squad needs immediate defence.

### 8.3 Suppression

Require a credible enemy position and a tactical purpose. Consider weapon, ammo, distance, and squad intent. Apply ammunition/time budgets and stop when the purpose expires or confidence becomes too low.

### 8.4 Retreat and survival

Evaluate retreat using health, injury, suppression, ammunition, isolation, and threat superiority. Select a reachable safer destination rather than simply moving directly away from the enemy.

### 8.5 Investigation

Use uncertainty regions and candidate search points. Do not treat approximate sound positions as exact enemy positions.

---

## 9. Squad intelligence

A squad blackboard stores objectives, communicated enemy reports, threat level, roles, flank/push plans, regroup points, and report expiry.

Temporary roles may include coordinator, point/observer, support, flanker, rear security, and recovery priority. Reassign roles when members die or become unavailable.

Coordination must avoid duplicate assignments, preserve local autonomy, allow communication failure/delay, and never turn squad reports into global omniscience. Solo bots must work without squad systems.

---

## 10. Personality and difficulty

Personality and difficulty are separate.

Personality profiles: Aggressive, Cautious, Defensive, Tactical, Opportunistic, and Unpredictable. Profiles modify action preferences and risk tolerance, not information access.

Difficulty may tune reaction delay, perception quality, memory retention, decision cadence, communication reliability, and supported native aim parameters. Never equate difficulty with wallhack vision or zero reaction time.

Configuration precedence:

`Global Defaults → Bot Type → Difficulty → Personality → Per-Profile Override`

---

## 11. Magpie, Errand, and AI Director

### 11.1 Magpie

Build one loot index at raid start and update it from loot events instead of repeated world scans. Flow: choose, reserve, approach, open, search, take, release. Use native inventory transactions. Combat may interrupt at any step, and cancellation must leave the inventory valid. Bots do not know a container's contents until they search it.

### 11.2 Errand

Objectives come from in-scene quest zones and project-owned map data. Score distance, value, direction, and crowding. Steps are travel, hold, search area, loot area, and extract. Errand requests looting through Core, and skips that step if Magpie is off. Objective choice never uses live player positions.

### 11.3 AI Director (after 1.0)

An Errand extension may distribute broad objectives around raid hotspots. It must not micromanage combat or grant player-location knowledge. Disabling it must not affect other modules.

---

## 12. Performance architecture

### 12.1 Central scheduling

Do not run the full AI pipeline from every bot's per-frame update. Use a central scheduler with staggered jobs and priority tiers.

Initial cadence targets (to be tuned by profiling):

| Work | Starting cadence |
|---|---:|
| Active action updates | As required by native game API |
| High-threat decisions | 4–8 Hz |
| Normal combat decisions | 2–4 Hz |
| Suspicious/investigation decisions | 1–2 Hz |
| Distant/idle decisions | 0.2–1 Hz |
| Squad coordination | 1–2 Hz |
| Memory cleanup | 1 Hz |

These are starting targets, not performance guarantees.

### 12.2 LOD

- High: nearby bots actively fighting or observing the player.
- Medium: nearby suspicious bots and squad participants.
- Low: distant or idle bots.
- Dormant: living, distant, inactive bots. Despawned bots are removed from the registry.

LOD changes update frequency and expensive work, never fairness rules.

### 12.3 Budgets and caching

- Central raycast budget.
- Staggered visibility and navigation queries.
- Cached cover and route evaluations.
- Immutable observation snapshots.
- Bounded queues, tracks, and logs.
- Minimize allocations in hot paths.
- Avoid blocking the Unity main thread.
- Keep Unity/EFT object access on the main thread unless explicitly documented thread-safe.

Batch project sight checks with `RaycastCommand` after confirming it at runtime. Throttle native vision work by LOD; adding AI without reducing native work can only increase cost.

Start single-threaded. Move only pure calculations to background workers after profiling proves a bottleneck. Worker jobs consume immutable primitive snapshots and return results.

### 12.4 Metrics

Record active bots per LOD tier, decision evaluations, raycasts, navigation queries, average and p95 job duration, allocations, scheduler backlog, action restarts, and failures.

---

## 13. Configuration and diagnostics

JSON configuration must have schema versioning, validation, safe defaults, preset import/export, and safe live reload for supported settings.

UI sections: General, Performance, Perception, Memory, Combat, Cover and Movement, Squad Tactics, Personalities, Difficulty, Bot Types, AI Director, Diagnostics.

Developer mode should expose bot mode, active action, top action scores, enemy tracks/confidence/source, squad role/objective, LOD, next scheduled update, and failure reasons. Diagnostics must be bounded and optional.

---

### 13.1 Blackbox

Blackbox writes size-limited recordings of snapshots, scores, leases, actions, and failures. The same Core code replays them offline, so replayed decisions must match when settings are unchanged. File writing happens off the main thread using copied data only.

Dynamic Maps shows live positions. Satellite shows the raid replay. Blackbox explains decisions. None is a runtime dependency.

### 13.2 Fika

Resolve authority once per raid: solo, host, client, or headless. Only solo, host, and headless run AI. All Fika calls stay in one optional adapter.

---

## 14. Testing

### Unit tests

Utility scoring, confidence decay, memory expiry, personality/difficulty modifiers, action lifecycle, configuration validation/migration, and squad role assignment.

### Integration tests

Plugin startup, build detection, Harmony target validation, bot spawn/despawn, native navigation adapter, native action adapter, configuration load/reload, and raid cleanup.

### In-raid scenarios

- Bot hears a distant shot.
- Bot sees a target and loses line of sight.
- Two bots receive one teammate's enemy report.
- Squad member is injured during a push.
- Bot runs low on ammunition.
- Bot is suppressed while moving.
- Native path request fails.
- Flank route becomes unavailable.
- Squad coordinator dies.
- Multiple squads converge on a hotspot.
- High bot count under performance monitoring.

Test against a clean SPT profile and a representative modded profile. Record exact SPT/EFT, BepInEx, and other tested mod versions.

---

## 15. Release milestones

See `IMPLEMENTATION_PLAN.md`.

---

## 16. Reference research

Use these projects to study behaviour, integration patterns, and compatibility lessons. They are references, not runtime dependencies. Use them for ideas only; do not copy or adapt their source or data.

- [SAIN](https://github.com/Solarint/SAIN) — behavioural and feature reference.
- [SPT](https://github.com/sp-tarkov) — platform and game integration context.
- [BepInEx](https://github.com/BepInEx/BepInEx) — plugin lifecycle.
- [Harmony](https://github.com/pardeike/Harmony) — runtime patching.

No BigBrain or Waypoints package, API, namespace, or installation step is part of this design.
