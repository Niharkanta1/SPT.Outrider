# Outrider module specs

One file per module: what it does, how it works, its settings, and how we know it is done. For the developer of Outrider and for players who want to follow the plan.

| Spec | Module | State on 2026-12-31 (1.0.0) |
|---|---|---|
| [core.md](core.md) | Core: hook, scheduler, control of bots | Works |
| [trailhead.md](trailhead.md) | Trailhead: navigation | Works |
| [overwatch.md](overwatch.md) | Overwatch: combat | Works; retreats, peeks and reloading out of sight are weak |
| [difficulty.md](difficulty.md) | Overwatch: difficulty and individual personality | Works; presets not compared |
| [squads.md](squads.md) | Overwatch: squad styles and tactics | Works |
| [magpie.md](magpie.md) | Magpie: looting | Works; PMCs rarely finish looting PMCs they killed |
| [errand.md](errand.md) | Errand: objectives and extraction | Works; airdrops and the switch exits of Reserve do not yet |
| [muster.md](muster.md) | Muster: bot placement (spawning) | Works |
| [quartermaster.md](quartermaster.md) | Quartermaster: loadouts that progress | Works; not checked through the headless |
| [blackbox.md](blackbox.md) | Blackbox: recording and tools | For testing only, off by default |
| [configuration.md](configuration.md) | Settings and presets for all modules | Built |

"Works" means that it ran in many raids without errors. How often each part succeeds: [test results](../tests/RESULTS.md#how-often-each-feature-worked). Notes such as "0.29.0, runs in raids" inside a file say since which build a part exists.

`../SPECS.md` holds the overall design and `../IMPLEMENTATION_PLAN.md` the order of work. Where a file here and `SPECS.md` disagree about one module, the file here wins.

## How to read them

Every statement about the game has one of these marks when it matters:

- **Measured:** seen in our own raid recordings.
- **Found:** read in the game's or the server's own files for the pinned build. Not yet tried in a raid.
- **To check:** an assumption. It has a task under "Proof first" and must be settled before code depends on it.

Numbers in tables of defaults are **starting values**. Raids decide the final ones.

## Rules for every module

1. Measure what the game already does. Add only what is missing. Replace something only when a measurement shows that it is wrong.
2. A module that is off applies no patch, does no work and builds no index.
3. Modules never call each other. They ask Core for a bot, and Core decides (see `core.md`).
4. Bots know what they saw, heard or were told. Since 0.44.0 they may also "cheat fairly" (user, 2026-12-30): guess close to an enemy they lost and keep it in mind. The setting "Fair help for bots" turns the help off.
5. Decision rules live in Core without game code, so tests and replays cover them.
6. All code and data are our own. Other mods give ideas only.
7. Work runs on the machine that runs the AI: solo, Fika host or headless.
8. Every module has numbers in the raid summary that show whether it works.
