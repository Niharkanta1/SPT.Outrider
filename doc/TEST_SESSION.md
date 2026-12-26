# Tests in a raid

For builds from 0.9.4 on. There are two kinds: the scripted test checks every feature one after another, a normal raid shows how it feels.

## Scripted test

1. Start any raid alone, or as Fika host. Not through the headless: it has no player to act around. Customs, Woods or Interchange, at daytime. Factory is too small for the quiet scenes.
2. Press **Ctrl+F8** wherever you are. You take no damage until the test ends. The ordinary bots disappear; bosses stay.
3. The script looks up to a minute for a place that suits all scenes, away from bosses, and moves you there. If you walk away, it brings you back before the next wave.
4. Do nothing but watch. The game names every wave on screen. Do not shoot: a killed bot counts as a failure.
5. After the message "Scripted test over", leave the raid and close the game. The raid is empty then.

Ctrl+F8 again stops the test early. It takes about 5 to 15 minutes.

| Wave | What the script does | Good when |
|---|---|---|
| Spawn ten bots at once | 4 PMCs and 6 scavs | all come, all stand on the ground |
| Retreat and heal, twice | 3 PMCs in a fight with you lose 60% of their health | a treatment helps |
| Calm bot treats its wounds | 2 PMCs and a scav are hurt far from you; only the PMCs count | their health goes up |
| Hit while healing | 3 PMCs are hit just after they began | ready to fight within 6 s |
| Peek | 3 PMCs lose sight of you, in cover | they peek |
| Search for a lost target | 2 PMCs lose sight of you | they look at a place or find you |
| Loot its own kill | 2 PMCs each kill a scav, far from you | they search the body |
| Scav goes back to its post | 2 scavs are put 75 to 105 m from their post | they come back within the limit |
| PMC goes to a task place | 1 PMC gets a place 45 to 80 m away | it arrives |

The raid report has a table "Scripted test" with the place, the result, the longest frame and the reason for every bot. "Not tested" means that the scene could not be set up, for example because the place has no fitting cover. That says nothing about the feature.

# Normal raids

They still show what no script can: whether bots seem human, whether fights are fair, and rare problems.

## Before the first raid

In the F12 menu, under Outrider:

1. **Developer, Practice mode: on.** You take no damage, so gear does not matter. Bots still see you and shoot at you. Works in solo or as Fika host. It does nothing when you join a headless.
2. Leave everything else as it is.

Hunger and thirst can still run out in a long raid. Take food and water.

## During a raid

- Play as you like. 15 minutes or more per raid, because retreats and trips need time.
- When a bot does something odd, press **Ctrl+F7**. The recording keeps the time, the place and the five nearest bots. No notes needed.

## Which raids

| Raid | Why |
|---|---|
| Interchange | Done on 2026-12-26 with 0.9.0 |
| Customs | Next, with 0.9.1: healing during a retreat, looting own kills. Compares with all earlier recordings |
| Factory | Not needed for now |

If you can, have an open task with a place on one of these maps. PMC groups should come there.

## Afterwards

Close the game and say that you are done. The report shows what bots looted, and has a table "Feature checks": how often each feature came up, how often it went well. "never" means that the feature is still untested, not that it works.

## What practice mode cannot show

- Whether fights are too hard or too easy. Play one raid without it at the end, with cheap gear.
- What Fika clients see.
