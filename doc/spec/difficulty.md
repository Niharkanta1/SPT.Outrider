# Difficulty and personality

**State:** spec only. Next after the healing fix (M3b). Requirements: FR-011, FR-012.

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
| **Recoil control** | How much long bursts drift, how long bursts are | Recoil per metre, burst time, pause between shots |
| **Sight range** | How far it notices you; rain, fog and night still count | Sight distance multiplier |
| **Hearing range** | How far it hears you | Hearing distance multiplier |

**Where it aims** is a choice, not a slider: *Game* (default), *Body* or *Any visible part*. Headshots stay possible by chance in all three.

### Presets

| Slider | Easy | Normal | Hard | Realistic |
|---|---:|---:|---:|---:|
| Reaction | 25 | 50 | 65 | 55 |
| Aim speed | 30 | 50 | 65 | 60 |
| Accuracy | 25 | 50 | 65 | 50 |
| Recoil control | 30 | 50 | 65 | 40 |
| Sight range | 40 | 50 | 55 | 45 |
| Hearing range | 40 | 50 | 55 | 50 |

- **Vanilla** is a fifth choice: Outrider touches none of these values.
- **Realistic** is quick up close, but automatic fire at range misses a lot.
- **Custom** appears when you move a slider.

### By bot type

Added to the preset, then limited to 0 to 100.

| Type | Offset | Why |
|---|---:|---|
| Scavs | -10 | Sloppy |
| Player scavs | 0 | Mixed |
| PMCs | +5 | Trained |
| Raiders and Rogues | +10 | Professional |
| Bosses and followers | 0 | Already tuned by the game; only changed when you switch it on |

Each bot also gets its own offset between -8 and +8, fixed for the raid, so a group is never five copies of one bot. With Quartermaster on, PMC level adds -5 to +5.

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

**Found:** the game has a set of multipliers for one bot (`BotSettingsInGameModif`: aim speed, accuracy, spread, sight, hearing, trigger delay) and files with detailed values per type and difficulty (`Aiming`, `Shoot`, `Scattering`, `Look`, `Hearing`).

## Proof first

| Question | How to find out |
|---|---|
| Do bots of one type share one settings object? Then a change would hit all of them | Compare the addresses of two scavs' settings in a raid |
| Do the multipliers work, and in which direction? | Give single bots extreme values and compare first shot delay and hits in the recording |
| Does the game reset them, for example when a bot turns peaceful? | Read them again every 10 s and count changes |
| What are the vanilla numbers for first shot delay and hits by distance? | Recording of one raid with Vanilla. This is the baseline for every preset |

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

- [ ] First shot delay and hit rate at 25, 50 and 100 m rise from Easy to Normal to Hard, in recordings of the same map.
- [ ] Vanilla changes no value of any bot.
- [ ] The shortest delay from first sight to first shot is 0.2 s or more in every preset.
- [ ] Two profiles behave differently in the same recorded situations when replayed.
- [ ] No measurable cost per frame: values are written once per bot.
