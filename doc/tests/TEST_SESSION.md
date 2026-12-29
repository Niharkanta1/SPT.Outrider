# Tests in a raid

For builds from 0.10.0 on. There are two kinds: the scripted test checks every feature one after another, a normal raid shows how it feels.

## Scripted test

1. Start any raid alone, or as Fika host. Not through the headless: it has no player to act around. Customs, Woods or Interchange, at daytime. Factory is too small for the quiet scenes.
2. Press **Ctrl+F8** wherever you are. You take no damage until the test ends. The ordinary bots disappear; bosses stay.
3. The script looks up to a minute for a place that suits all scenes, away from bosses and minefields, and moves you there. If you walk away, it brings you back before the next wave.
4. Do nothing but watch. The game names every wave on screen. Do not shoot: a killed bot counts as a failure.
5. After the message "Scripted test over", leave the raid and close the game. The raid is empty then.

Ctrl+F8 again stops the test early. It takes about 10 to 25 minutes.

| Wave | What the script does | Good when |
|---|---|---|
| Spawn ten bots at once | 4 PMCs and 6 scavs | all come, all stand on the ground |
| Placed far away and out of sight | Muster brings 3 PMCs as in a normal raid | none appears too close or in your sight |
| Scavs shoot in time | 3 scavs meet you in the open | first shot within 2 s of a clear line of fire |
| PMCs shoot in time | The same with 3 PMCs | within 1.4 s |
| Retreat and heal, twice | 3 PMCs in a fight with you lose 60% of their health | a treatment helps |
| Calm bot treats its wounds | 2 PMCs and a scav are hurt far from you; only the PMCs count | their health goes up |
| Hit while healing | 3 PMCs are hit just after they began | ready to fight within 6 s |
| Peek | 3 PMCs lose sight of you, in cover | they peek |
| Search for a lost target | 2 PMCs lose sight of you | they look at a place or find you |
| Remember an enemy the game forgot | 3 careful PMCs lose sight of you for about a minute | they watch or search the place where you were |
| Loot its own kill | 2 PMCs each kill a scav, far from you | they search the body |
| Scav goes back to its post | 2 scavs are put 75 to 105 m from their post | they come back within the limit |
| PMC goes to a task place | 1 PMC gets a place 45 to 80 m away | it arrives |
| One goes round the side | 2 PMCs fight you | one of them comes from the side |
| Search a container the game's bots ignore | 2 PMCs, as at an airdrop | they search it |
| Leave through an exit | 1 PMC is sent home | it waits at the exit and is gone |

The raid report has a table "Scripted test" with the place, the result, the longest frame and the reason for every bot. "Not tested" means that the scene could not be set up, for example because the place has no fitting cover. That says nothing about the feature. During and after a scripted test Muster brings nobody by itself, so its refills need a normal raid of 15 minutes or more: see "Bot placement" in the report.

# Staged fights

Since 0.38.0. Four USEC fight four BEAR face to face, three times, with other skills and styles each time. You watch.

1. Start a raid on **Factory**, alone or as Fika host, not through the headless. Start early in the raid.
2. Press **Ctrl+F2**. All other bots leave; bosses are switched off. Bots ignore you and you take no damage until you leave the raid.
3. The bots wait in place until all eight are there. You are moved to a spot with a view of both sides, and the fight begins 8 s later. Stay out of the line of fire: your body still stops bullets.
4. After "Staged fights over", leave the raid. The report has a table "Staged fights"; the raid page and the 3D replay show the fights.

A fight ends when one side is dead, or after 4 minutes. Change the fights in F12, "Staged fights", such as `VeryHard Ghosts vs Hard Raiders; Easy Rookies vs Easy Rookies`.

# Normal raids

They still show what no script can: whether bots seem human, whether fights are fair, and rare problems.

## Before the first raid

In the F12 menu, under Outrider:

1. **Developer, Practice mode: on.** You take no damage, so gear does not matter, and stamina, arm stamina and breath do not run out (since 0.12.1). Too much weight or a broken leg can still stop you from sprinting. Bots still see you and shoot at you. Works in solo or as Fika host. It does nothing when you join a headless.
2. Leave everything else as it is.

Hunger and thirst can still run out in a long raid. Take food and water.

## During a raid

- Play as you like. 15 minutes or more per raid, because retreats and trips need time.
- When a bot does something odd, press **Ctrl+F7**. The recording keeps the time, the place and the five nearest bots. No notes needed.

## Which raids

| Step | Why |
|---|---|
| 1. Scripted test on Woods or Customs | Shows quickly whether the new parts run at all |
| 2. A normal raid on a large map, **played nearly to its end** | Bots leave only after 30% of the raid, most of them late |
| 3. If you like, a raid through the headless | Shows whether PMC levels follow yours there |

If you can, have an open task with a place on one of these maps. PMC groups should come there.

## What to watch with 0.19.0

It contains everything below, so one normal raid answers all of it.

- **Squads:** do PMCs come in groups of three or four, and do they stay together on the way?
- **The way to the middle:** PMCs should meet you at busy places in the first minutes. The report has the row "PMCs reach a busy place".
- **PMCs and scavs** should nearly always fight each other. Does the map still feel full?

## What to watch with 0.18.1

It contains everything below, so one normal raid answers all of it. A large map with open views fits best: Customs, Woods or Shoreline.

- **Scavs that pop up:** distant scavs are now switched off beyond 250 m instead of 360 m. Aim with a scope at places more than 250 m away: does a scav appear out of nothing? If so, press Ctrl+F7.
- **Frame rate:** the report has the row "Distant scavs switched off" with the average number and the slowest switch.

## What to watch with 0.17.1

It contains everything below, so one normal raid answers all of it. The scripted test has passed 15 of 17 waves; these points are left:

- **Retreats:** does a badly hurt bot stand still near a wall without healing? The report counts "Stopped before the exact place and recovered there".
- **Peeks:** do bots behind cover look out after they lost you?

## What to watch with 0.17.0

It contains everything below, so one normal raid answers all of it.

- **Healing after a fight:** in Satellite, do PMCs get back to nearly full health before they loot or walk on? The report has the row "Calm PMCs are healthy, s".
- **Too long:** does a PMC crouch and heal for minutes, or start again and again? Press Ctrl+F7 next to it.
- **Magazines:** search dead bots. Each should have about three spare magazines, less what it used, and loose rounds.

## What to watch with 0.16.0 and 0.16.1

It contains everything of 0.15.0 below, so one raid answers both. Interchange fits best, because its hot zones are built in.

- **Hot zones:** do PMC groups come to the places with priority 1 to 3 more often than to 6 and 7?
- **Healing (0.16.1):** do bots with light wounds keep fighting while they see you? The report counts it under "Fight on with a light wound". A bot that heals in your sight should be badly hurt.
- **View of senses:** play the raid **without** it, because it costs frame time. For a short look press Ctrl+F10:

| Shape | Meaning |
|---|---|
| Outline around a bot | What it could see at the height of its eyes, cut by walls. Bushes are not counted |
| Its colour | Green: does not know you. Yellow: remembers you. Orange: senses you. Red: sees you |
| Blue circle | Inside it the bot hears your last step. Appears after your first step |
| Violet circle | The same for your last shot. Above 150 m only the text says it |
| Line to you | Drawn while the bot sees or senses you |

The range is 100 m; F12, Developer, changes it from 20 to 200 m. The game has no radius for "senses": it is a state, for example because the group of the bot sees you. The view works in solo and as Fika host, not through the headless.

## What to watch with 0.15.0

One normal raid on a large map until about 5 minutes before its end:

- **Frame rate:** is it steadier? If not, play the next raid with "Performance, Stop distant scavs" off, to compare.
- **Start:** are the PMC groups apart?
- **Exits:** do PMCs walk to exits from 15 minutes before the end?
- **Push:** reload or heal when a bot knows where you are. Does it come?
- **Distant scavs:** does one stand frozen, sink into the ground or appear out of nothing? Press Ctrl+F7 next to it.

## What to watch with 0.14.2

One normal raid on a large map, played nearly to its end, answers all of this:

- **Exits:** do PMCs leave late in the raid? With 0.14.1 nobody did.
- **Bodies:** does a bot still stand or kneel at one body for more than about a minute? Press Ctrl+F7 next to it.
- **PMC numbers:** do new PMCs come soon enough after you killed several?

## What to watch with 0.14.0

- **Exits:** do PMCs go to exits late in the raid, wait and vanish? Nothing should lie there afterwards.
- **Squads:** does one of a PMC group come from your side while another keeps shooting? Do groups feel different from each other?
- **Airdrops:** do bots kneel at one and search it?
- **Hot zones:** press Ctrl+F9 at one or two places, then look in the next raid whether PMC groups come there.
- **Gear:** do PMCs fit your level? If another server mod sets their level, Outrider now overrides it. To keep the other mod's levels, set `pmcLevels` to `false` in `SPT_Runtime\user\mods\Outrider\config.json`.
- **Player scavs:** some late scavs roam alone or in pairs.

## What to watch with 0.13.0

- Do bots notice your steps and shots from a fitting distance, neither deaf nor all-knowing? Guards of bosses changed most.
- Do PMCs with a scope open fire from farther away than others?
- Do scavs stand still less after distant gunfire?

## What to watch from 0.12.2

- Do PMCs still stand somewhere without a reason? If so, press Ctrl+F7 next to them.
- Does looting look right, 5 to 20 s?
- Do scavs guard, and only sometimes walk to another place?
- After the raid: "Trips" and the lines below it in "Feature checks", "Noises let go", and the looting times.

To see bots at your task places, choose a map where one of your open tasks has a place.

## Afterwards

Close the game and say that you are done. The report shows what bots looted, and has a table "Feature checks": how often each feature came up, how often it went well. "never" means that the feature is still untested, not that it works.

## What practice mode cannot show

- Whether fights are too hard or too easy. Play one raid without it at the end, with cheap gear.
- What Fika clients see.
