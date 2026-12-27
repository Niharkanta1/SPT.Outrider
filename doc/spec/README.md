# Outrider module specs

One file per module: what it does, how it works, its settings, and how we know it is done. For the developer of Outrider and for players who want to follow the plan.

| Spec | Module | Milestone | State on 2026-12-27 |
|---|---|---|---|
| [core.md](core.md) | Core: hook, scheduler, control of bots | M1 | Built, tested in raids |
| [trailhead.md](trailhead.md) | Trailhead: navigation | M2 | Built, tested in raids |
| [overwatch.md](overwatch.md) | Overwatch: combat | M3 | Search and running to cover work; retreats often fail |
| [difficulty.md](difficulty.md) | Overwatch: difficulty and individual personality | M3b | Works; presets not compared yet |
| [squads.md](squads.md) | Overwatch: squad styles and tactics | M6 | Built in 0.14.0, raid test pending |
| [magpie.md](magpie.md) | Magpie: looting | M4 | First part works |
| [errand.md](errand.md) | Errand: objectives and extraction | M5 | Goals and duties work; exits, airdrops and hot zones built in 0.14.0, raid test pending |
| [muster.md](muster.md) | Muster: bot placement (spawning) | 1.1 | Works; player scavs built in 0.14.0, raid test pending |
| [quartermaster.md](quartermaster.md) | Quartermaster: loadouts that progress | 1.1 | Built in 0.14.0, raid test pending |
| [blackbox.md](blackbox.md) | Blackbox: recording and tools | M1 | Built, tested in raids |
| [configuration.md](configuration.md) | Settings, presets and precedence for all modules | M3b to M7 | Switches built, presets spec only |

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
4. Bots know only what they saw, heard or were told. No setting changes that.
5. Decision rules live in Core without game code, so tests and replays cover them.
6. All code and data are our own. Other mods give ideas only.
7. Work runs on the machine that runs the AI: solo, Fika host or headless.
8. Every module has numbers in the raid summary that show whether it works.
