# SPT 5.0 Modding and C# Engineering Guidelines

**Document:** `SPT_GUIDELINES.md`\
**Project:** Outrider, a standalone modular bot AI mod for SPT\
**Target:** SPT 5.0.x --- exact supported release must be pinned for
every build\
**Language:** C#\
**Runtime:** Unity IL2CPP, BepInEx 6, .NET 10 (`net10.0`)\
**Status:** Engineering standard

------------------------------------------------------------------------

## 1. Purpose

This document defines the engineering rules for developing and
maintaining a standalone SPT 5.0 mod. It covers SPT compatibility, EFT
integration, Harmony patching, C# code quality, architecture,
performance, testing, logging, configuration, and release maintenance.

The goal is to produce code that is:

-   Compatible with the exact supported SPT 5.0 build.
-   Safe around Unity and EFT lifecycle constraints.
-   Easy to read, review, debug, and extend.
-   Resilient to game updates and changed method signatures.
-   Performance-conscious in bot-heavy raid scenarios.
-   Independent of BigBrain, Waypoints, and SAIN.

This is a project guideline, not a claim that every SPT 5.0 release has
identical APIs. Verify all API and runtime details against the exact SPT
5.0 source, assemblies, and official documentation used by the build.

------------------------------------------------------------------------

## 2. SPT 5.0 compatibility rules

### 2.1 Pin the target

Every release and development branch must record:

-   Exact SPT version/build.
-   Corresponding EFT build.
-   BepInEx version/distribution.
-   .NET target framework and runtime requirements.
-   Harmony version supplied by or compatible with the environment.
-   Required game assemblies and their build provenance.
-   Optional mod integrations, if any.

Do not write compatibility claims such as "supports SPT 5" without
listing the tested patch/build.

Current development pin:

  Item               Value
  ------------------ ----------------------------------------
  Game install       `F:\SPT-5.0`
  Headless install   `F:\SPT-FIKA-headless`
  SPT / EFT          5.0.0 / 1.3.5.1-48982
  Unity              6000.5.7f1 (IL2CPP)
  BepInEx            6.0.0-be.94
  Fika / Headless    3.0.0 / 2.0.0

Reference game assemblies from `BepInEx\interop` and loader assemblies
from `BepInEx\core`. Never copy them into the release.

### 2.2 Verify APIs before coding

Before using an EFT or SPT type/member:

1.  Locate it in the assemblies/source for the target build.
2.  Confirm its visibility, signature, overloads, and lifecycle.
3.  Confirm whether it is safe to call from the Unity main thread only.
4.  Check whether another supported API already provides the same
    capability.
5.  Add a small adapter and an integration test or in-raid validation.
6.  Record version-sensitive assumptions in code comments or the
    compatibility notes.

Do not rely on old SAIN, BigBrain, Waypoints, or older SPT examples as
proof that an API still exists in SPT 5.0.

### 2.3 Keep game-specific code at the boundary

-   Keep EFT and Unity types out of the AI domain/core wherever
    practical.
-   Put game calls behind adapters in the integration layer.
-   Convert game objects into framework-owned snapshots before decision
    evaluation.
-   Do not let domain classes retain long-lived references to transient
    EFT/Unity objects.
-   Revalidate an entity before executing an action if it may have
    despawned or changed state.

### 2.4 Avoid unsupported assumptions

Do not assume:

-   A bot, player, weapon, or squad object is always available.
-   A transform or component remains valid after despawn.
-   A navigation destination is reachable.
-   A target observed previously is still alive or at the same position.
-   A Harmony patch target is unchanged across SPT updates.
-   A method can safely be called from a worker thread.
-   A server-side API is available to a client plugin, or vice versa.

Use null/state checks and explicit failure paths at integration
boundaries.

------------------------------------------------------------------------

## 3. Project architecture

Use a layered architecture with clear ownership.

``` text
src/
├── Outrider.Core/      No EFT, Unity, BepInEx, or Harmony references
├── Outrider.Plugin/    Bootstrap, adapters, patches, modules, Fika
├── Outrider.Tools/     Patch audit, replay, report
└── Outrider.Tests/     Unit and replay tests
```

Inside Core, Plugin and Tests every module has its own folder (`Core`, `Trailhead`,
`Overwatch`, `Magpie`, `Errand`, `Muster`, `Blackbox`, `Developer`). Namespaces stay flat.

The exact number of projects may be reduced if the mod is small, but the
dependency direction must remain clear.

### 3.1 Dependency direction

Allowed direction:

``` text
Plugin / Bootstrap
       |
       v
Game Integration ----> Core
       |                 ^
       v                 |
Patching ------------> Adapters
       |
       v
Diagnostics / Configuration
```

Preferred rule:

-   Core must not reference EFT, Unity, BepInEx, Harmony, or UI
    assemblies.
-   Integration may reference Core and game assemblies.
-   Patching may reference Integration and game assemblies.
-   Plugin/bootstrap composes the modules.
-   Configuration models should not depend on game objects.
-   Diagnostics should accept framework-owned data, not require live
    game entities.

Avoid circular project references.

### 3.2 Interfaces at boundaries

Create interfaces for external or unstable dependencies, not for every
class.

Good candidates:

-   `IGameBotAdapter`
-   `INavigationAdapter`
-   `ICombatActionAdapter`
-   `IVisibilityQuery`
-   `IClock`
-   `IConfigurationProvider`

Do not create an interface for a simple value object or a class with
only one trivial implementation unless it provides a real testing or
isolation benefit.

------------------------------------------------------------------------

## 4. C# coding standards

### 4.1 Language and framework

-   Use the C# language version supported by the selected SPT 5.0 build
    toolchain.
-   Use the target framework required by the actual runtime; do not
    upgrade it independently.
-   Avoid APIs unavailable in the target runtime.
-   Treat nullable reference annotations as a project-wide decision.
    Enable them if the toolchain and referenced assemblies support them
    reliably; otherwise use explicit null contracts and analysis.
-   Enable compiler warnings and resolve meaningful warnings.
-   Do not suppress warnings globally to make builds appear clean.

### 4.2 Naming conventions

  Element               Convention         Example
  --------------------- ------------------ -----------------------------
  Namespace             PascalCase         `Outrider.Core`
  Class/struct/record   PascalCase         `EnemyTrack`
  Interface             `I` + PascalCase   `INavigationAdapter`
  Method                PascalCase         `EvaluateThreat()`
  Property              PascalCase         `LastKnownPosition`
  Public constant       PascalCase         `DefaultUpdateInterval`
  Private field         `_camelCase`       `_scheduler`
  Local variable        camelCase          `targetConfidence`
  Parameter             camelCase          `botSnapshot`
  Enum                  PascalCase         `BotAlertState`
  Enum member           PascalCase         `Investigating`
  Async method          `Async` suffix     `LoadPresetAsync()`

Use descriptive names. Avoid abbreviations unless they are
well-established domain terms such as `AI`, `EFT`, `LOD`, or `ID`.

### 4.3 One responsibility per type

A class should have one clear reason to change.

Prefer:

-   `EnemyMemory` stores and expires tracks.
-   `ThreatEvaluator` calculates threat values.
-   `ActionSelector` chooses an action.
-   `ActionExecutor` manages action lifecycle.
-   `EFTBotAdapter` translates between game objects and framework
    snapshots.

Avoid a giant `BotManager`, `AIController`, or `Utils` class that owns
unrelated responsibilities.

### 4.4 Method size and complexity

-   Keep methods focused on one operation.
-   Extract meaningful steps into named private methods.
-   Prefer early returns for invalid or terminal conditions.
-   Avoid deeply nested conditionals.
-   Avoid methods with many unrelated parameters; introduce a context or
    request type when it improves clarity.
-   Keep decision scoring transparent and testable.
-   Avoid clever one-liners in tactical or lifecycle code.

A method should be short enough that its purpose and failure paths are
easy to understand. Do not enforce an arbitrary line count at the
expense of clarity.

### 4.5 Comments and XML documentation

Comments should explain intent, constraints, or non-obvious
decisions---not narrate syntax.

Use XML documentation for public APIs and important extension points:

``` csharp
/// <summary>
/// Evaluates whether the bot should retain its current tactical action.
/// </summary>
/// <param name="context">Immutable decision snapshot.</param>
/// <returns>True when the active action remains valid.</returns>
public bool ShouldContinue(DecisionContext context)
{
    // ...
}
```

Add comments for:

-   Harmony patch rationale and target signature.
-   SPT/EFT version-specific behaviour.
-   Thread-affinity requirements.
-   Non-obvious performance trade-offs.
-   Workarounds for game bugs or API limitations.

Do not leave misleading, stale, or speculative comments.

### 4.6 Braces and formatting

Use braces for all conditional and loop bodies, including single-line
statements.

``` csharp
if (bot == null)
{
    return;
}
```

Use consistent indentation, one statement per line, and the repository's
`.editorconfig` as the source of formatting truth. Do not mix formatting
styles across files.

------------------------------------------------------------------------

## 5. Null safety and game object lifecycle

Game objects are transient. Null and invalid-state handling is mandatory
at integration boundaries.

-   Validate bot/entity references before use.
-   Check Unity object validity using the appropriate Unity semantics;
    do not assume ordinary CLR null checks cover destroyed Unity objects
    in every context.
-   Do not store `Transform`, `GameObject`, `Player`, or other live game
    references in long-lived core memory.
-   Store stable identifiers and copied primitive/vector data instead.
-   Remove bot state on despawn and raid shutdown.
-   Make cleanup idempotent: calling cleanup twice must be safe.
-   Guard delayed callbacks and queued jobs against stale entity
    handles.
-   Do not swallow exceptions from unexpected lifecycle failures without
    logging context.

Core models should represent absence explicitly, for example with
nullable values or a result type, rather than magic coordinates or
sentinel IDs.

------------------------------------------------------------------------

## 6. Harmony patching standards

Harmony patches are a compatibility risk and must be treated as
controlled integration points.

### 6.1 Patch policy

-   Patch only when a supported extension point cannot achieve the
    requirement.
-   Keep each patch focused on one method and one purpose.
-   Prefer Prefix, Postfix, or Finalizer according to the actual need;
    do not use Transpilers by default.
-   Avoid patching broad, frequently called methods unless necessary and
    profiled.
-   Do not patch the same method from multiple internal modules without
    a documented owner.
-   Never assume a patch applied successfully.

-   Do not use Transpilers on game methods. Under IL2CPP the game code is
    native, so there is no game IL to edit.
-   Before using a target, check the interop assembly for `[InlinedInto]`
    (the patch may never run) and `[SharedBody]` (the patch may affect
    unrelated methods).
-   Avoid patching methods that pass or return generic IL2CPP structs.
-   Confirm at runtime that each patch is actually called.

### 6.2 Patch registry

All patches must be registered through one central registry.

The registry should:

-   Resolve the target method for the pinned build.
-   Validate the expected method signature.
-   Apply patches in a controlled startup phase.
-   Record success/failure per patch.
-   Disable dependent features when a required patch is unavailable.
-   Log the resolved target and compatibility result.
-   Unpatch owned patches during shutdown when the environment supports
    safe teardown.

Do not scatter `PatchAll()` calls throughout the codebase.

### 6.3 Patch implementation

-   Keep patch methods small.
-   Avoid complex tactical decisions inside Prefix/Postfix methods.
-   Capture the minimum required data and delegate to a service.
-   Avoid allocations and expensive queries in hot patch callbacks.
-   Preserve original game behaviour unless the feature explicitly owns
    that decision.
-   Do not change method arguments or return values without a documented
    reason.
-   Use `__state` only when state must safely pass between Prefix and
    Postfix.
-   Use Finalizers only when exception handling is genuinely required;
    do not use them to hide game exceptions.

### 6.4 Compatibility documentation

For every patch, document:

-   Target type and method.
-   Expected signature.
-   Patch type and purpose.
-   SPT/EFT build verified.
-   Feature dependent on the patch.
-   Failure behaviour if the target changes.

------------------------------------------------------------------------

## 7. Unity threading and performance

### 7.1 Main-thread rule

Assume Unity and EFT objects are main-thread-only unless the exact API
documents otherwise.

-   Do not access `GameObject`, `Transform`, `Physics`, NavMesh, EFT bot
    objects, or Unity components from background threads.
-   Do not use `Task.Run` to wrap Unity calls.
-   Do not block the main thread on `.Wait()`, `.Result`, or synchronous
    waits for asynchronous work.
-   Background work may process immutable snapshots containing primitive
    values and framework-owned data.
-   Return results to the main thread before applying game actions.

### 7.2 Hot-path rules

The following paths require particular care:

-   Bot update/scheduler callbacks.
-   Perception and visibility checks.
-   Target selection.
-   Utility scoring.
-   Navigation candidate evaluation.
-   Harmony callbacks invoked frequently.

In hot paths:

-   Avoid LINQ when it creates iterator or delegate allocations.
-   Avoid repeated reflection.
-   Avoid repeated component lookups; cache only with correct
    invalidation.
-   Avoid repeated configuration parsing.
-   Avoid string formatting and verbose logging.
-   Avoid unbounded collections.
-   Prefer squared-distance comparisons when only relative distance is
    needed.
-   Reuse buffers only when ownership and reentrancy are clear.
-   Profile before introducing object pools or unsafe optimizations.

### 7.2.1 IL2CPP interop cost

-   Treat every game property read as a native call that may allocate.
-   Copy needed values once per decision; never read game objects while
    scoring.
-   Convert IL2CPP collections and strings only outside hot paths.
-   Never touch IL2CPP objects from a worker thread.

### 7.3 Scheduling

-   Use a central scheduler with staggered bot updates.
-   Give urgent combat decisions higher priority than distant idle
    decisions.
-   Put explicit budgets on raycasts and navigation queries.
-   Bound queues and define what happens when a budget is exhausted.
-   Track scheduler backlog and skipped work.
-   Do not run a full decision pipeline for every bot every frame.

### 7.4 Performance evidence

Every optimization that adds complexity should have profiling evidence.
Record baseline and mod-enabled results under reproducible conditions,
including bot count, map, raid duration, and hardware.

------------------------------------------------------------------------

## 8. AI domain code standards

### 8.1 Immutable decision snapshots

The decision engine should consume immutable snapshots rather than live
EFT objects.

A snapshot may contain:

-   Bot identifier.
-   Position and facing.
-   Health/injury state.
-   Weapon/ammo state.
-   Current movement/action state.
-   Enemy tracks and confidence.
-   Squad role/objective.
-   Relevant configuration values.

Snapshots should be built on the main thread and contain only data
needed for evaluation.

### 8.2 Deterministic decision logic

-   Separate scoring from action execution.
-   Keep utility considerations as small, independently testable
    functions.
-   Avoid reading global mutable state during scoring.
-   Use an injected clock or supplied timestamp for time-dependent
    logic.
-   Make randomness explicit and seedable in tests.
-   Record the winning action and important score factors in debug mode.

### 8.3 Action lifecycle

Each tactical action must define:

-   Preconditions.
-   Start behaviour.
-   Update behaviour.
-   Completion condition.
-   Failure condition.
-   Interruption policy.
-   Cooldown.
-   Cleanup.

Do not let action classes directly own global scheduler state or patch
registration.

### 8.4 Fairness

No action may bypass the perception/memory model to obtain hidden player
information. A tactical action must state which observation or squad
report justifies its target or destination.

------------------------------------------------------------------------

## 9. Error handling and logging

### 9.1 Error handling

-   Catch exceptions at plugin, integration, patch, configuration, and
    asynchronous boundaries where recovery is possible.
-   Do not use empty catch blocks.
-   Do not catch `Exception` around ordinary core logic merely to keep
    execution moving.
-   Fail safely when a game object, patch target, or navigation request
    is invalid.
-   Include bot ID, feature name, and operation context in error logs
    when available.
-   Avoid logging sensitive or unnecessary player data.

### 9.2 Logging levels

  Level     Use
  --------- ----------------------------------------------------------
  Error     Feature/plugin cannot continue safely
  Warning   Recoverable failure, fallback, or compatibility concern
  Info      Startup, shutdown, configuration, major lifecycle events
  Debug     Decisions, state transitions, patch diagnostics
  Trace     High-frequency diagnostics; disabled by default

Never emit per-frame logs in normal operation. Rate-limit repeated
warnings.

### 9.3 Structured context

Prefer consistent messages:

``` text
[Perception] Visibility query skipped: budget exhausted. BotId={BotId}
[Navigation] Destination rejected: no native path. BotId={BotId}
[PatchRegistry] Patch unavailable: {TargetMethod}; feature disabled.
```

Avoid vague messages such as `Something went wrong`.

------------------------------------------------------------------------

## 10. Configuration standards

-   Use typed configuration models.
-   Keep configuration separate from runtime state.
-   Validate values at load time.
-   Clamp only when clamping is the documented behaviour; otherwise
    reject invalid values and use safe defaults.
-   Version the configuration schema.
-   Provide explicit migration code for supported older versions.
-   Do not silently discard unknown fields without a documented policy.
-   Do not write configuration on every setting read or every frame.
-   Save atomically where the environment permits.
-   Keep user-facing descriptions near the setting definition or in
    generated documentation.

Avoid scattering raw string keys and magic numbers throughout the
codebase.

------------------------------------------------------------------------

## 11. Testing and quality gates

### 11.1 Unit tests

Core logic should be testable without launching EFT.

Test:

-   Utility scoring and tie-breaking.
-   Confidence decay and expiry.
-   Memory limits and cleanup.
-   Personality/difficulty modifiers.
-   Action preconditions and interruption.
-   Squad role assignment.
-   Configuration validation and migration.
-   Scheduler priority and budget behaviour.

### 11.2 Integration tests

Validate against the exact SPT 5.0 target build:

-   Plugin startup and shutdown.
-   Build and dependency detection.
-   Patch target resolution and application.
-   Bot spawn/despawn lifecycle.
-   Native navigation adapter.
-   Native action adapter.
-   Configuration loading.
-   Raid cleanup.

### 11.3 In-raid scenarios

Maintain repeatable test scenarios for:

-   Target seen and then lost.
-   Sound-only investigation.
-   Bot suppressed while moving.
-   Unreachable cover destination.
-   Squad member death.
-   Flank interruption.
-   Low ammunition.
-   Healing under threat.
-   Multiple squads receiving separate reports.
-   High bot count and scheduler pressure.

### 11.4 Pull request quality gate

A change is ready to merge only when:

-   It builds with the pinned SPT 5.0 toolchain.
-   No new unexplained compiler warnings are introduced.
-   Formatting and analyzers pass.
-   Relevant unit tests pass.
-   Patch targets are verified if integration code changed.
-   Failure and cleanup paths are covered.
-   Performance-sensitive changes have profiling evidence.
-   Documentation/configuration is updated.
-   No BigBrain or Waypoints dependency has been introduced.

------------------------------------------------------------------------

## 12. Git and repository practices

### 12.1 Branches

Use short-lived branches:

-   `main` --- stable, releasable.
-   `develop` --- integration branch if the team needs one.
-   `feature/<short-name>`
-   `fix/<short-name>`
-   `compat/spt-5.x`

Avoid long-lived feature branches.

### 12.2 Commits

Use clear imperative commit messages:

``` text
feat(perception): add sound observation confidence
fix(navigation): handle rejected native path requests
refactor(memory): isolate enemy track expiry
test(decision): cover utility score tie-breaking
docs(config): document personality overrides
```

A commit should represent one logical change. Do not combine unrelated
refactors and behaviour changes.

### 12.3 Pull requests

Every pull request should describe:

-   Problem and intended behaviour.
-   Implementation approach.
-   SPT/EFT build tested.
-   Patch targets affected.
-   Tests performed.
-   Performance impact, if relevant.
-   Configuration or migration impact.
-   Known limitations.

------------------------------------------------------------------------

## 13. Documentation requirements

Keep all project documents in `doc/` and collected raid reports in
`reports/`. Maintain these project documents:

-   `README.md` --- installation, requirements, supported SPT build,
    basic usage.
-   `SPT_GUIDELINES.md` --- this document.
-   `SPECS.md` --- architecture and system design.
-   `spec/` --- one detailed spec per module; index in `spec/README.md`.
-   `REQUIREMENTS.md` --- functional and non-functional requirements.
-   `IMPLEMENTATION_PLAN.md` --- milestones and actionable tasks.
-   `CHANGELOG.md` --- user-visible changes.
-   `COMPATIBILITY.md` --- exact tested SPT/EFT and dependency matrix.
-   `ARCHITECTURE.md` --- module boundaries and dependency direction.
-   `CONFIGURATION.md` --- settings, defaults, ranges, precedence, and
    examples.
-   `PATCHES.md` --- Harmony targets, signatures, rationale, and
    verified builds.
-   `TEST_PLAN.md` --- unit, integration, and in-raid scenarios.

Update documentation in the same change as the feature whenever
practical.

------------------------------------------------------------------------

## 14. Definition of Done

A change is complete only when:

1.  It solves the stated requirement without unrelated scope.
2.  It follows the architecture and naming rules.
3.  It handles null, invalid, despawned, and interrupted states.
4.  It does not introduce unnecessary game coupling into Core.
5.  It has tests appropriate to its risk.
6.  It has been checked against the pinned SPT 5.0 build when game
    integration changes.
7.  It does not create unbounded work, memory, logging, or allocations.
8.  It has useful diagnostics and documented failure behaviour.
9.  Configuration and documentation are updated.
10. It introduces no BigBrain, Waypoints, or SAIN runtime dependency.

------------------------------------------------------------------------

## 15. Non-negotiable rules

-   Do not guess SPT 5.0 APIs; inspect the exact target
    assemblies/source.
-   Do not call Unity/EFT APIs from worker threads without explicit
    thread-safety guarantees.
-   Do not retain transient game objects in long-lived AI memory.
-   Do not patch methods without validating the target signature.
-   Do not use Harmony as a substitute for a clean adapter architecture.
-   Do not run the full AI pipeline for every bot every frame.
-   Do not hide exceptions with empty catch blocks.
-   Do not introduce unexplained magic numbers.
-   Do not create god classes or generic `Utils` dumping grounds.
-   Do not add dependencies on BigBrain, Waypoints, or SAIN.
-   Do not copy or adapt code or data from other mods; ideas only.
-   Do not claim compatibility without testing the exact SPT/EFT build.
