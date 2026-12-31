# Squads: styles and tactics

**State:** styles, flanking, voice lines and loss of courage built in 0.14.0, covering a friend who heals in 0.29.0; all run in raids ([results](../tests/RESULTS.md#how-often-each-feature-worked)). **Left out:** delayed reports, pinning by order, regrouping and the two sliders. See "Built in 0.14.0". Requirements: FR-009, FR-010, FR-028.

## Purpose

A group of bots that feels like a team with its own character, and that shares what it knows like people do: by telling each other, with a delay.

## Built in 0.14.0

- **Styles** as in the tables below, without Teamwork. Every group of two or more PMCs or scavs draws one.
- **Round the side:** while one member fights the enemy (it saw it within the last 4 s), another walks to a place 15 to 25 m beside the enemy. Needs a style with Tactics 40 or more, 60% health, and 20 to 80 m to the enemy. The way may be 100 m long and must not lead past the enemy within 10 m. It ends after 40 s.
- **Losses:** when half of a group of three or more is dead, the others lose courage, calm groups less.
- **Why no delayed reports:** `BotsGroup.ReportAboutEnemy` sets one position for the whole group, and the reporter uses the same one. A delay would take his own knowledge from him.

## Squad styles

Every group of two or more draws one style. It moves the sliders of all members halfway towards its own values, so members still differ.

| Style | In a raid | Aggression | Courage | Composure | Persistence | Teamwork | Tactics | Talk |
|---|---|---:|---:|---:|---:|---:|---:|---|
| **Raiders** | Push hard together, loud, chase you | 90 | 80 | 60 | 85 | 75 | 50 | A lot |
| **Operators** | Quiet, cover each other, flank, retreat in order | 60 | 65 | 90 | 65 | 95 | 95 | Little |
| **Ghosts** | Avoid fights, wait in ambush, slip away | 20 | 35 | 70 | 30 | 65 | 75 | None |
| **Rookies** | Noisy, scatter, get in each other's way | 55 | 30 | 20 | 40 | 15 | 10 | Too much |
| **Regulars** | Balanced | 50 | 50 | 50 | 50 | 50 | 50 | Normal |

| Chance, % | Scav groups | PMC groups, level under 15 | 15 to 39 | 40 and up |
|---|---:|---:|---:|---:|
| Raiders | 15 | 15 | 25 | 25 |
| Operators | 0 | 5 | 20 | 40 |
| Ghosts | 10 | 10 | 15 | 15 |
| Rookies | 40 | 40 | 10 | 0 |
| Regulars | 35 | 30 | 30 | 20 |

### The two squad sliders

| Slider | Low | High |
|---|---|---|
| **Teamwork** | Reports take 6 s and often fail; members drift apart | Reports take 1 s; members stay within 25 m and help each other |
| **Tactics** | Everybody walks the shortest way | One pins you while another flanks; good choice of position |

## Sharing what they know

**Measured:** the game gives the whole group a target's exact place at once, also over 100 m.

1. A member sees or hears an enemy.
2. After a delay (1 to 6 s, by Teamwork) the others in range get a report: 50 m by voice, unlimited with a headset on both sides.
3. The report carries an error of 2 to 10 m, never the live place.
4. A report is 20 to 95% reliable, by Teamwork. A lost one may be sent again after 5 s.
5. After 30 s without news it is only good for a search.

A bot that is hit always knows by itself that somebody shoots, and roughly from where.

## Roles and orders

The leader gives an order every 1 to 2 s at most. If he dies, the member with the most courage takes over after 5 s.

| Order | Who | Needs |
|---|---|---|
| **Pin** | The one with the best view and enough ammunition | A known place, a weapon with 20 rounds or more |
| **Flank** | One, rarely two | Tactics 40 or more, a way that comes in 45 to 120 degrees to the side and stays under 80 m |
| **Watch the back** | One, in groups of four or more | Nothing |
| **Regroup** | All | Two members further than 40 m away |
| **Withdraw** | All, one after another | Half the squad dead or badly hurt; Composure decides whether it is orderly |

A member refuses an order that its own state forbids, such as flanking with 30% health. An order ends when it is done, after 40 s, or when the place it was based on is out of date.

## Works together with

- **Overwatch:** orders are behaviours of the same module, below cover and retreat, above search.
- **Magpie and Errand:** the leader chooses the objective; members loot in turns, so one always watches.
- **Muster:** decides group sizes. **Quartermaster:** gives a group gear of similar quality.

## Proof first

| Question | How to find out |
|---|---|
| Can reports be delayed at `BotsGroup.ReportAboutEnemy`, and does every way of sharing pass through it? | Patch audit, then count reports against changes of knowledge in one raid |
| Can a held bot shoot at a place to pin somebody? | Try the game's own suppress action on one bot |
| Do voice lines work for held bots? | Try three lines in a raid |

## Settings

| Setting | Default |
|---|---|
| Squad style | Mixed; or one style for all |
| Delay of reports | By Teamwork; or a fixed 0 to 10 s |
| Flanking, pinning: each on or off | On |
| Talking | On |

## Done when

- [ ] No member acts on a report before its delay has passed.
- [ ] One bot pins while another flanks in a recorded fight, and a failed flank ends within 5 s.
- [ ] After the leader's death the squad has a new one or splits up, and nobody stands still.
- [ ] You can tell Raiders from Ghosts without looking at the recording.
