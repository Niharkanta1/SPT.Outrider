# Tests in a raid

For 1.0.0. The keys below exist only in the test build (`deploy.ps1 -Install`), not in the release. There are three kinds: staged fights show one kind of fight again and again, the scripted test checks every feature one after another, a normal raid shows how it feels.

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

1. Start a raid, alone or as Fika host, not through the headless. **Factory** is made for it; Streets, Ground Zero and Shoreline work too, but on uneven ground one side may stand better. Start early in the raid.
2. Press **Ctrl+F2**. All other bots leave; bosses are switched off. Bots ignore you and you take no damage until you leave the raid.
3. The bots wait in place until all eight are there. You are moved to a spot with a view of both sides, and the fight begins 8 s later. Stay out of the line of fire: your body still stops bullets.
4. After "Staged fights over", leave the raid. The report has a table "Staged fights"; Outrider 3D Replay shows the fights.

A fight ends when one side is dead, or after 4 minutes. Change the fights in F12, "Staged fights", such as `VeryHard Ghosts vs Hard Raiders; Easy Rookies vs Easy Rookies`.

# Normal raids

They still show what no script can: whether bots seem human, whether fights are fair, and rare problems.

## Before the first raid

In the F12 menu, under Outrider:

1. **Developer, Practice mode: on,** if you only want to watch. For fair fights and for bots that lose you, leave it off. You take no damage, so gear does not matter, and stamina, arm stamina and breath do not run out (since 0.12.1). Too much weight or a broken leg can still stop you from sprinting. Bots still see you and shoot at you. Works in solo or as Fika host. It does nothing when you join a headless.
2. Leave everything else as it is.

Hunger and thirst can still run out in a long raid. Take food and water.

## During a raid

- Play as you like. 15 minutes or more per raid, because retreats and trips need time.
- When a bot does something odd, remember roughly when, and watch it afterwards in Outrider 3D Replay. With "Record decisions" on, **Ctrl+F7** marks the moment.

## What is open for 1.0.0

Play normally; one raid can answer several of these. Take other maps than Customs and Interchange when you can.

| Where | Question |
|---|---|
| Labyrinth, a short raid | Do PMCs go to the hot zones? Does Paper Maps show the right place and names? |
| Reserve, nearly to the end | Does a group leave through D-2 or the hermetic door? See "PMCs and player scavs go home" and the table "Ways home" |
| Any map with an airdrop | Does a bot take something out? Nobody has so far |
| Any map | Retreats, "Reload out of sight", "PMCs loot PMCs they killed": the weakest rows |
| With the mod Butter | "Stuck treatment ended", "Retreat" and "Shoot on first sight" compared with a raid without it |
| Through the headless | Do levels and gear of PMCs fit yours? |

## View of senses (Ctrl+F10)

Play raids **without** it, because it costs frame time.

| Shape | Meaning |
|---|---|
| Outline around a bot | What it could see at the height of its eyes, cut by walls. Bushes are not counted |
| Its colour | Green: does not know you. Yellow: remembers you. Orange: senses you. Red: sees you |
| Blue circle | Inside it the bot hears your last step. Appears after your first step |
| Violet circle | The same for your last shot. Above 150 m only the text says it |
| Line to you | Drawn while the bot sees or senses you |

The range is 100 m; F12, Developer, changes it from 20 to 200 m. The game has no radius for "senses": it is a state, for example because the group of the bot sees you. The view works in solo and as Fika host, not through the headless.

## Afterwards

Close the game and say that you are done. The report shows what bots looted, and has a table "Feature checks": how often each feature came up, how often it went well. "never" means that the feature is still untested, not that it works.

## What practice mode cannot show

- Whether fights are too hard or too easy. Play one raid without it at the end, with cheap gear.
- What Fika clients see.
