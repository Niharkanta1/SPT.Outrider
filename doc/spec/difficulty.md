# Difficulty and personality

**State:** built in 0.7.0, levels per bot in 0.11.0, runs in raids. Not built: recoil control, "Aim at" and offsets as settings. The presets were not compared yet. Requirements: FR-011, FR-012.

## Purpose

Two separate questions with separate settings:

- **Difficulty:** how well does a bot see, react and shoot?
- **Personality:** what does it prefer to do?

So a bot can be brave but a bad shot, or careful and deadly.

## Difficulty

### Sliders

Each runs from 0 to 100. **50 is the game's own value.** One step rule for all: 0 halves the skill and 100 doubles it, using `factor = 2^((value - 50) / 50)`.

| Slider | What changes in a raid | Game values behind it (found) |
|---|---|---|
| **Reaction** | Time from "could see you" to "knows you are there", and the delay before the first shot | Speed of gaining sight, first contact delay |
| **Aim speed** | How fast the bot settles on you | Aim speed multiplier, longest aiming time |
| **Accuracy** | How far shots spread, by distance, and when the bot moves or is hurt | Spread multiplier, spread per metre |
| **Recoil control** (later) | How much long bursts drift, how long bursts are | Recoil per metre, burst time, pause between shots. Shared by all bots of a type, so it needs a copy per bot |
| **Sight range** | How far it notices you; rain, fog and night still count | Sight distance multiplier |
| **Hearing range** | How far it hears you | Hearing distance multiplier |

**Where it aims** is a choice, not a slider: *Game* (default), *Body* or *Any visible part*. Headshots stay possible by chance in all three.

### Levels (0.11.0, runs in raids)

**Decided by the user (2026-12-27):** bots of one kind differ, and bosses and elites are deadly every time. Every bot draws its level when it appears:

| Bots | Easy | Normal | Hard | Very hard | Deadly |
|---|---:|---:|---:|---:|---:|
| Scavs, sniper scavs | 10% | 30% | 60% | - | - |
| PMCs | 10% | 10% | 60% | 20% | - |
| Bosses, guards, cultists, raiders, rogues | - | - | - | - | 100% |

Shares and sliders were changed by the user on 2026-12-28 (0.20.0, runs in raids); before, 70/20 for scavs and 40/40/10 for PMCs. The sliders now set a normal PMC, by default the column "PMC normal"; every other level keeps its distance to it:

| Slider | Scav easy | normal | hard | PMC easy | normal | hard | very hard | Deadly |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Reaction | 60 | 78 | 95 | 60 | **80** | 100 | 120 | 130 |
| Aim speed | 65 | 88 | 105 | 65 | **90** | 110 | 120 | 125 |
| Accuracy | 35 | 50 | 63 | 40 | **55** | 70 | 78 | 80 |
| Sight range | 60 | 70 | 75 | 65 | **75** | 79 | 83 | 83 |
| Hearing range | 45 | 50 | 55 | 50 | **52** | 56 | 60 | 60 |

- A normal scav shoots about as well as in the unmodded game, but notices and aims faster.
- A settings file keeps old defaults for ever. Outrider renews a value once if it is still the old default; changed values stay.
- Values over 100 follow the same step rule, up to 150. The game's aim time also has a fixed part that no value removes.
- The setting is called "Bot skill". **Mixed** is the default. Easy, Normal, Hard and Very hard put all scavs and PMCs at one level; **Custom** gives every scav and PMC exactly the sliders; **Vanilla** touches nothing. The shares for Mixed are settings, too.
- Bosses are deadly with every choice except Vanilla, unless "Bosses are always deadly" is off. Deadly bots do not panic under fire.
- Each bot gets its own offset between -4 and +4. Infected, the BTR gunner and event characters are left alone.
- Until 0.10.3 there was one preset for all, "Normal", with -10 for scavs. That made them aim 20% slower than the unmodded game, one cause of their slow reactions.

### Ears and scopes (0.13.0, runs in raids)

**Asked for by the user (2026-12-27).** These come on top of the level. Vanilla leaves them out; two settings scale or stop them.

| Bots | The game's hearing value | Times | Result before the level |
|---|---:|---:|---:|
| Scavs | 0.8 | 2 (1.4 until 0.21.0) | 1.6 |
| PMCs | 0.85 | 1.5 | 1.28 |
| PMCs with a headset | 0.85 | 2.03 | 1.72 |
| Guards of a boss | 0.85 | 2.35 | 2 |
| Bosses | 4.8 (Sanitar) | 1 | 4.8 |

- A bot hears a sound when it is closer than *strength of the sound* x *hearing value*, so twice the value is twice the distance.
- **Found (0.22.0):** for steps the game has two more distances per bot type, times the same factor: up to the short one a step is always heard, beyond the long one never, and between them chance decides. Scavs have 10 and 30 m, PMCs 26 and 56 m.
- **Steps (0.22.0, `FootstepRules`, `StepWatch`, runs in raids):** calm bots also hear a player's steps within 6 m plus 8 m per m/s of speed: about 10 m when creeping, 28 m when walking, 45 m when sprinting. Walls and other floors take 40% each, better ears add up to 50%. The bot turns there and gets a rough place, as for any other noise. Standing still makes no sound.
- Extra hearing stops at a value of 2.5. Bots that the game gives more keep it.
- Sight range of a PMC grows by a quarter for each doubling of the scope's magnification: 2x 25%, 4x 50%, 8x 75%, at most 80%. Weather and night still count. The game itself ignores scopes.
- The gear of PMCs is read again every 10 s, because they change weapons and loot headsets.

### Limits no preset can break

- At least 0.2 s from first sight to first shot, also at 100.
- No sight through walls, smoke or closed doors.
- A slider never tells a bot where you are.

## Personality

### Sliders

| Slider | Low | High | Changes |
|---|---|---|---|
| **Aggression** | Waits, defends | Comes at you | Patience before searching (12 to 3 s), search range (40 to 100 m), chance to push |
| **Courage** | Runs early | Stands its ground | Retreat below 65% down to 15% health; at 70 and more it takes cover only when hit |
| **Composure** | Panics under fire | Stays calm | Extra spread under fire (up to 1.5 times) and how fast that fades (5 to 1 s) |
| **Persistence** | Forgets you | Hunts you | Search ends after 30 to 120 s; 1 to 5 places checked |

**Teamwork** and **Tactics** are the other two sliders. They need squads, see `squads.md`.

### Profiles

| Profile | Aggression | Courage | Composure | Persistence |
|---|---:|---:|---:|---:|
| Aggressive | 85 | 75 | 55 | 70 |
| Cautious | 25 | 30 | 50 | 40 |
| Defensive | 20 | 60 | 65 | 25 |
| Tactical | 55 | 55 | 80 | 60 |
| Opportunistic | 60 | 35 | 50 | 45 |
| Unpredictable | Random | Random | Random | Random |

Every bot draws a profile when it spawns, plus -10 to +10 on each slider.

| Share of bots, % | Scavs | Player scavs | PMCs |
|---|---:|---:|---:|
| Aggressive | 15 | 20 | 25 |
| Cautious | 30 | 15 | 10 |
| Defensive | 20 | 10 | 10 |
| Tactical | 5 | 15 | 30 |
| Opportunistic | 20 | 30 | 20 |
| Unpredictable | 10 | 10 | 5 |

## How it works

1. A bot spawns. Core draws its offsets and profile from the raid's seed and the bot's number, so a replay gives the same bot.
2. Difficulty: the plugin writes the values once, after the game has loaded the bot's own settings, and only when they differ from 50.
3. Personality: the values go into the rules in Core, which already take such numbers as settings.
4. Composure changes the spread multiplier while the bot is under fire.

**Found** in the game's code (0.7.0):

- Each bot has its own multipliers (`BotCurrentSettings`). `Apply` with a length of 0 multiplies them until `Dismiss`. The game does the same for flash, smoke and wounds.
- Aim time = a fixed part + `AccuratySpeed` x angle x distance, at most 1.5 s. So a **higher** aim factor is slower.
- Spread = `ScatteringPerMeter` x distance to a power. A **higher** factor is worse.
- Sight gain, sight range and hearing: a **higher** factor is better. Smoke uses 0.625 for sight gain and 1.6 for aim and spread.
- The detailed values (`Look`, `Shoot`, `Aiming`) are shared by all bots of a type. **Never write to them.**
- PMCs have the same values at every game difficulty, so the game's own difficulty setting hardly changes them.

## Proof first

| Question | How to find out |
|---|---|
| Do the multipliers reach the bot? | **Yes** (Customs, 0.7.0): 26 bots changed, read back as intended, none shared |
| Does the game replace them during a raid? | **No** in one raid of 947 s; still checked every 10 s |
| How do aim time, spread and first shot delay look in a raid? | The "Shooting" table of the summary, compared between presets as raids come in |

If the multipliers fail, change a copy of the settings files per bot instead. The sliders stay the same.

## Settings

| Setting | Default |
|---|---|
| Difficulty preset | Normal |
| Six difficulty sliders | From the preset |
| Offset per bot type | Table above |
| Also change bosses | Off |
| Personality | Mixed; or one profile for all |
| Aim at | Game |

## Done when

- [ ] Aim time and spread at 25, 50 and 100 m, and the first shot delay, fall from Easy to Normal to Hard in recordings.
- [ ] Vanilla changes no value of any bot.
- [ ] The shortest delay from first sight to first shot is 0.2 s or more in every preset.
- [x] Two profiles behave differently in the same situation (unit test).
- [ ] No measurable cost per frame: values are written once per bot.
