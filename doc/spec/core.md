# Core

**State:** built (M1), tested in raids. Requirements: FR-001, 002, 014, 015, 021, 022, 027.

## Purpose

One place that hooks the game's bot brains, decides who controls each bot, and spreads the work over frames. Every other module depends on it.

## How it works

| Part | What it does |
|---|---|
| Brain hook | One prefix on `AICoreAgent<BotLogicDecision>.Update`. While a module holds a bot, its native brain is paused; otherwise the game runs as usual |
| Registry | Knows every living bot, from activation to death or removal |
| Snapshot | Copies what a decision needs once, so rules never read the game twice |
| Decision engine | Gives one module a lease on the bot, or leaves it to the game |
| Scheduler | Evaluates near and held bots often, distant ones rarely |

### Who gets the bot

Highest row wins. The lease ends as soon as the module stops asking for the bot.

| Priority | Activity | Owner |
|---:|---|---|
| 1 | Bosses, their followers and other special types | The game, always |
| 2 | Combat | Overwatch, or the game |
| 3 | Extraction | Errand |
| 4 | Looting | Magpie |
| 5 | Objectives | Errand |
| 6 | Patrol and idle | The game |

The bot also goes back to the game when a native behaviour with a higher priority than the interrupted one wants to run, such as avoiding a grenade.

### How often a bot is evaluated

| Tier | Nearest player | Interval |
|---|---|---:|
| Held by a module | Any | 0.1 s |
| High | Up to 150 m, or in a fight | 0.2 s |
| Medium | Up to 200 m | 0.5 s |
| Low | Up to 400 m | 1.5 s |
| Dormant | Further away | 5 s |

At most four evaluations run per frame by default. The tier changes how often a bot thinks, never what it may know.

## Known facts

- **Measured:** Core and Blackbox together cost 0.01 to 0.02 ms per frame with 22 to 30 bots. The agreed limit is 0.05 ms on average and 0.1 ms for 95% of frames.
- Sight, hearing, memory, aiming and medicine of a held bot keep running, because the bot's own update drives them, not its brain.
- A held bot does not open doors, avoid mines or get up by itself. `Navigator` replaces the doors part.

## Changes the other specs need

| Change | Needed by |
|---|---|
| Difficulty and personality values in the snapshot, so replays stay exact | Difficulty |
| Avoid known mines while a module moves a bot | Magpie, Errand |
| Remember an interrupted objective, so Errand can resume it | Errand |
| A squad record shared by its members | Squads |
| A small server part, see `quartermaster.md` | Muster, Quartermaster |

## Failure

An error in a module turns that module off for the raid. An error in Core returns every bot to the game.

## Done when

- [x] No untracked bots and no leaks over several raids in one session.
- [x] Recorded decisions replay without a difference.
- [ ] The changes above, each with the module that needs it.
