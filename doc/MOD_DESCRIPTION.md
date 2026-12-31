# Forge page

## Form

| Field | Value |
|---|---|
| Name | Outrider - AI Improvements |
| Mod GUID | `com.deadwolf.outrider` |
| Teaser | One standalone bot AI mod: smarter fights, better hearing, looting, objectives, extractions, scav and PMC placement, and gear that fits your level. Every module can be switched off. |
| Category | Bots |
| Source code | https://github.com/Niharkanta1/SPT.Outrider |
| License | MIT |
| Version | 1.0.0 |
| SPT version | `~5.0.0` |
| Fika | Compatible (the AI runs on the host or headless) |
| Dependencies | None |

## Description

Paste everything below this line.

---

# Outrider - AI Improvements

Outrider makes raids feel alive. PMCs arrive from the edge of the map, go for hot zones and tasks, loot, fight and leave through exits. Scavs guard their places and come to look when they hear you.

It is **one standalone mod**. You don't need BigBrain, Waypoints or a separate spawn, looting or questing mod. It keeps the game's own combat and adds what is missing.

**This is the first full release.** Expect rough edges, and please report what looks wrong.

## What it does better than the game's own bots

| Situation | The game alone | With Outrider |
|---|---|---|
| A bot loses sight of you | Stays where it is and forgets you | Searches for you |
| A bot is shot at in the open | Often still stands there after 5 s | Runs to cover |
| A path cannot be found | The game can freeze for half a second | Not seen again in our raids |
| PMCs have no enemy | They have no goal | They do tasks, loot, hunt and leave through exits |
| PMCs die | Nobody replaces them | New groups arrive during the raid |
| A PMC meets a scav | Mostly nothing | Enemies in 95% of cases, and you can change it |
| PMC gear | Average level about 30, whatever yours is | Mostly your level to 10 above |

These come from recorded raids. The numbers are in the [readme](https://github.com/Niharkanta1/SPT.Outrider#at-a-glance).

## Features

**Combat (Overwatch)**
- Bots search for an enemy they lost instead of forgetting it
- They run to cover, retreat, treat wounds, peek and push a weak enemy
- Squads have a style, and one member may come round your side
- Every bot has its own skill, from easy to very hard. Bosses are always deadly
- Better hearing, more with a headset. PMCs with a scope see farther
- Bots notice shots that pass close by, drop what they are doing and take cover
- A squad member covers a friend who heals
- Skilled PMCs and bosses come round corners with the gun up, or hold the angle
- Bots don't hurt their friends. You can switch that off

**Navigation (Trailhead)**
- Stops endless path searches that can freeze the game
- Bots avoid minefields and sniper zones
- PMCs run about half of the way, as far as their stamina allows

**Looting (Magpie)**
- Bots search their kills and bodies they find, in a believable time
- Loose items and containers stay with the game's own looting

**Objectives (Errand)**
- PMCs do tasks, loot and hunt, hot zones first
- PMCs head for the exits in the last 15 to 10 minutes, and go to the power switch first where an exit needs it
- Mark your own hot zones with a key

**Bot placement (Muster)**
- PMC groups start where players start, spread over the map
- Scavs come right after them, scattered and away from the edge of the map
- New groups arrive during the raid, so late raids are not empty
- At most 25 bots at once. Distant scavs are paused to save frames

**Loadouts (Quartermaster)**
- Most PMCs are at your level or up to 10 above
- They carry the guns, ammunition and armour that traders sell at their level. No silenced meta guns at level 4
- At least three spare magazines per gun, as far as there is room

## Maps

It works on every map. PMCs head for busy places first, and most maps have them built in:

| Map | Built-in hot zones |
|---|---|
| Customs | Three-storey and two-storey dorms, stronghold, new and old gas station, Big Red, military checkpoint |
| Factory | Office, medical tent, rooms |
| Ground Zero | TerraGroup and its park, Capital Insight and its square, Empire, Nakatani, crossing between Empire and Fusion |
| Interchange | Mall centre, Goshan side, behind IDEA, both floors towards OLI, OLI, power station |
| The Lab | Main working area, security, laboratory, recreation, testing, technical level |
| Labyrinth | Assembly room, central hall, hall with the tractor, both shrines, before the observation room |
| Lighthouse | Three water treatment buildings, chalet, USEC cottages, long road (middle and towards Shoreline) |
| Reserve | Command bunker, both Knights, both Bishops, both Pawns, train yard, radar dome |
| Shoreline | Both wings of the resort, power station, pier, weather station, villa, scav farm |
| Streets of Tarkov | LexOs, Concordia, Pinewood hotel, Klimov mall, post office, abandoned factory |
| Woods | Sawmill, military camp, USEC camp, scav town, checkpoint, outskirts |
| Icebreaker, Terminal | None. There PMCs go for the richest loot and boss areas, or for zones you mark |

On the Lab, Labyrinth, Icebreaker and Terminal no new groups arrive during the raid. Outrider changes how bots behave there; who comes is up to the server, except that the Lab starts with 7 to 9 PMCs.

## Requirements

- SPT 5.0
- No other mods
- Fika is optional. The AI runs on the host or headless

## Installation

1. Close the game and the server.
2. Open the downloaded archive.
3. Extract its contents into your SPT folder. Two folders are added:
   - `BepInEx\plugins\Outrider`
   - `SPT_Runtime\user\mods\Outrider`
4. Start the server, then the game.
5. Fika headless: also copy `BepInEx\plugins\Outrider` into the headless folder.

**To remove it,** delete those two folders.

## Settings

Press **F12** in the game and open **DeadW0Lf-Outrider**. Most changes count from the next raid.

| Setting | Default |
|---|---|
| Modules | All on |
| PMCs against scavs | Balanced (enemies in 95%) |
| Bot skill | Mixed |
| Fewest PMCs alive | 5 |
| Fewest scavs alive | 20 on large maps |
| Most bots alive | 25 |

Loadouts, PMC levels, boss chances and the number of PMCs per map have their own page. While the server runs, open `https://127.0.0.1:6969/outrider`, or choose **Outrider** on the server's page. The browser warns about the certificate, because the SPT server makes its own.

- **Export preset** saves all these settings in one small file that you can share
- **Import preset** loads such a file. Look at it, then press **Save**
- Restart the server after a change

You can save only on the computer of the server. The same settings are in `SPT_Runtime\user\mods\Outrider\config.json`, each with an explanation.

| Key | Action |
|---|---|
| Ctrl+F9 | Mark a hot zone where you stand |

## Goes well with

- **Paper Maps**: a worn paper map in the raid, on the M key
- **Outrider 3D Replay**: records your raids and shows them again in the browser, on a map or in 3D, with what each bot was doing

Both are separate mods, and Outrider does not need them.

## Other mods

When Outrider finds another mod for bot combat, looting, quests, spawns or loadouts that it knows, it switches its own matching module off. These combinations are not tested. For the best result, use Outrider without them.

**Butter** (performance) does a different job and should work together with Outrider. Not tested in a raid. If bots act oddly, set its preset to `EngineAndPhysicsOnly`.

## What it lacks

- **Retreats still fail often.** In our last four long raids 39 of 67 ended well
- PMCs reach their goal in about half of the trips. A fight ends many of them
- On Reserve bots can work the switches of the bunker exits, but none has left through one in a test yet
- PMCs go to airdrops, but none has taken anything out in our tests yet
- Bots that lost you often ignore your steps
- Healing can get stuck because of a fault in the game. Outrider ends it and gives the bot the health it should have got; this is new and has had few raids
- Tested mostly on Customs, Interchange and Factory. Many newer features have had few raids
- A full Fika raid with a joining client is not tested yet
- It doesn't promise more frames. Outrider itself takes less than 1% of a frame, but more living bots cost more
- Mods made for one thing, such as SAIN for combat or Looting Bots for looting, go further in their field

## How to report a bug

Do this **before you start the game again**, because the next start replaces the log.

**With Outrider 3D Replay installed (best)**

1. Open `https://127.0.0.1:6969/outrider3dreplay` on the computer that runs the server.
2. Open the raid and go to the moment where the problem shows.
3. Press **Bug report**. You get one zip file with the recording, the reports, the log, the settings and your mod versions.
4. Post the zip and say what you expected and what happened instead.

It takes IP addresses, your Windows user name and the names of players out. Look through the file anyway, because other mods can write anything into the log.

**Without it,** send these two files:

- the newest `.txt` file from `BepInEx\Outrider\reports`
- `BepInEx\LogOutput.log`

For a headless client, take both files from the headless folder.

**Please also write:**

- the map, and roughly how many minutes into the raid it happened
- what the bot did, and what you expected
- solo, Fika host or headless
- your other mods, above all those that change bots, spawns or loadouts
- settings you changed

**If the game froze or crashed,** say so, and add any new files ending in `-freeze.txt` from the reports folder.

**Before you post a log:** with Fika it can contain your public IP address, and it may show your Windows user name. Search for both and remove them.

Post it on [GitHub](https://github.com/Niharkanta1/SPT.Outrider/issues), one report per problem, or in the comments on this page.

## Privacy

Outrider sends nothing over the internet.
