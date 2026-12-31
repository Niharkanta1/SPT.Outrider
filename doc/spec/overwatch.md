# Overwatch: combat

**State:** in progress (M3). 0.11.0 adds shooting at once and a longer memory, not tested. Requirements: FR-004 to 008. Skill and character of a bot: [difficulty.md](difficulty.md). Teamwork: [squads.md](squads.md).

## Purpose

Bots that fight like people: they react to fire, break off when it goes badly, and come looking for you when they lose you.

## What the game does and what we add

Measured in recordings of 20 raids.

| Part of a fight | The game | Overwatch |
|---|---|---|
| Seeing and hearing | Mostly fair: a player who moved unseen was known exactly in about 1% of samples | Stays native; strength set by difficulty |
| Aiming and shooting | Works | Stays native; strength set by difficulty |
| Holding, shooting from cover | Works; 57% of fighting time is holding | Stays native |
| A clear shot while holding, walking or searching | These actions contain no shooting | **Shoot at once** |
| Losing the target | Bots stay where they are, and forget it after about 50 s | **Search**, **Remember** |
| Fire in the open | In 238 of 450 cases the bot was still within 3 m after 5 s | **Run to cover** |
| Badly hurt | Nothing that looks like a retreat | **Retreat, reload, heal** |
| Hearing a shot far away | To measure | Investigate |
| Pushing a weak enemy | Partly | Push |
| Suppressing, flanking | Partly | In squads |

## Behaviours

Most urgent first. A bot runs at most one. All of them end at once when the target is gone, and never apply to bosses, followers and other special types.

### 1. Run to cover (built)

- **Starts:** under fire or hit in the open for 0.3 to 0.8 s, the enemy is over 10 m away, and the bot can sprint. Bold bots wait until they are hit. Bots that shoot while moving are left alone.
- **Does:** tests up to 24 of the game's cover places within 20 m, nearest first, for one where something solid stands between it and the enemy. Runs there.
- **Ends:** on arrival; the game fights on from there. Also after 12 s, or when the bot is too slow.

### 2. Retreat and recover (built, new treatment order in 0.7.1 not tested)

- **Starts:** health below 35 to 55%, depending on the bot, while exposed or in sight of the enemy.
- **Does:** runs to a hidden place 12 to 40 m away and at least 8 m further from the enemy. Ducks, reloads, then treats its wounds: all first aid first (6 s each, 5 s apart by the game's own rule), surgery last (33 s).
- **Ends:** nothing left to treat, found by the enemy, hit, or after 90 s.
- **Success:** health is higher, a bleeding has stopped, or part of the medicine was used. "The game says finished" is not enough, because a cancelled treatment looks the same.
- **Light wounds wait (built in 0.16.1, not tested in a raid):** while a bot sees its enemy or is shot at, and for 2 s after, it does not begin first aid for a light wound. First aid that the game began is stopped when an enemy shows up, unless it has run for 4 s or more of its 6. Light means: no heavy bleeding, at least half health, head and chest at least 40%. Everything else is treated as before; surgery and injectors are not touched. It works by lengthening the game's own pause between two first aids (`WoundWatch`), which every native behaviour respects, so it needs no patch.
- **Stuck treatments (built in 0.7.2, not tested):** the game cancels a treatment when the bot is hit, and Outrider does when the bot is found. If the weapon is still being put away at that moment, the treatment never reports its end. First aid then blocks the bot until the game's 30 s timer; no such timer was found for surgery. **Measured** once: 30.04 s, nothing treated, enemy in sight for much of it. Outrider ends a cancelled treatment that still runs after 2 to 3 s, for every bot, also those the game controls. The raid summary counts them and says whether the weapon was ready.
- **First aid that hangs without a cancel (built in 0.9.1, not tested):** in two of four retreats with first aid, it began in the same moment as the sprint ended, had no effect and ran for 30 s. A bot now stops, waits 0.8 s and only then reloads and heals. First aid that runs for more than 9 s is ended, for every bot; one that works takes at most 6 s.
- **From the scripted run with 0.9.3 (Woods), fixed in 0.9.4, proven in the next run (all 25 treatments in 6 retreats helped):** all 4 retreats ended before a treatment began. Three bots reached their place and were given back at once, because they still saw the enemy on arrival. They now have 3 s to duck, the place must hide both shoulders and not only the middle of the body, and a bot whose place was found may try another one after 15 s. One bot was given back as too slow after 2.5 s; that limit is now 3.5 s. In 16 of 20 cases no place was found; Outrider now searches the game's cover places itself (`CoverMap`), because the game's search depends on where the bot last was.
- **Calm bots (`TendBehaviour`, built in 0.9.4, worked in 2 of 2 scenes):** the game treats wounds only in a fight and in the behaviour that follows it. In the scripted run, hurt bots on patrol walked on for 40 s without treatment, and one died. A patrolling bot that is bleeding or below 75% health now stops, crouches and treats itself once it was not hit for 8 s.
- **Hurt legs or no breath (built in 0.17.1):** such a bot walks behind a hidden place at most 9 m away instead of staying in the open. A bot that lies down gets up for a retreat.
- **Stops a step short (built in 0.17.1, not proven):** a bot that stands still for 1 s within 2.5 m of its place, or for 2.5 s hidden anywhere after a real run, has arrived and heals there.
- **Healed before it goes on (built in 0.17.0, reached 95% in 4 of 4 scenes with 0.17.1):** on Customs, calm PMCs spent about a third of their time below 95% health ([results](../tests/RESULTS.md)). A calm PMC now treats itself until every part that can be treated is at 95%, at most 240 s and 20 treatments.
  - It starts 5 s after the last hit and the last enemy, also while the game would search a body or check a noise. Looting and trips wait. Contact with an enemy ends it.
  - Outrider chooses the body part. The game treats only parts between 5% and 65%, so parts just after surgery stay at almost nothing. Its surgery takes the first destroyed part, also the head, which cannot be operated, and then never reaches the arms and legs.
  - A part on which two treatments did nothing is left out. The effect can come up to 2.5 s after the end, and the game may refuse new treatments for some seconds; Outrider waits for both. Bots on their way to an exit stop only when badly hurt.
- **Surgery only when the fight is over (0.44.0, not tested in the game):** it waits 35 s after the bot or its group saw an enemy within 120 m or was shot at, 20 s after any shot within 60 m, and as long as a known enemy is within 25 m. One that runs is broken off when an enemy shows up within 80 m, unless it has run for 14 s.
- **Injector and painkiller in a fight (0.44.0, not tested in the game):** a PMC, player scav or boss with a destroyed part or less than 60% health takes an injector if it has one (about 37% of PMCs), after 1.5 s without danger, also first of all in a retreat; again after 150 s. For a destroyed part it also gets the game's painkiller effect, as several bosses do, without needing the item.
- **Lost treatments are made good (0.44.0, `HealCredit`, not tested in the game):** a bot that went through a whole treatment (5.5 s of first aid, 17 s of surgery) without effect gets up to 60 health, the end of its bleeding, or the restored part with 60% of its health. Its kit pays. A treatment that was hit or broken off early gives nothing.
- **Surgery waits for free hands (built in 0.29.5, not tested in a raid):** surgery that begins the moment first aid ends uses up the kit, repairs nothing and never reports its end. It now waits until the weapon was ready for 1.5 s, at most 8 s, for bots of the game and of Outrider. One that still hangs is ended after 24 s.
- **Forgotten healing mark (built in 0.9.5, not tested):** after a hit cancels first aid, the game can clear the mark of the first aid but not that of the bot, which then counts as healing for 7 to 10 s with its weapon ready. Seen in 2 recorded cases and likely in a third. Outrider clears it within a second.
- **To check with recordings:** other healing faults players report: body parts under 5% health are not healed, a bleeding costs more than the item has left, and surgery is tried on parts that cannot have it.

### Grenades (0.44.0, `GrenadeBehaviour`, not tested in the game)

- **On the enemy:** it is hidden 12 to 35 m away, the news is at most 10 s old. Bold bots do it more often. The bot then waits 4 s with its gun on the place.
- **To get away:** the bot is below half health, bleeding or low on ammunition, and the enemy is within 25 m. The grenade lands between the two, at least 9 m from the bot, which then runs 14 m away, behind something if possible.
- Only from behind cover, never with a friend within 11 m of the place, one per bot in 30 s and per group in 12 s. Curve, turn and throw are the game's own. Only fragmentation grenades.

### Looking the right way (0.44.0, `GuessRules`, `FightHelp`, not tested in the game)

- The game keeps the place where an enemy was last seen. For 20 s, and while it moved less than 30 m, a bot looks 40% (easy) to 90% (boss) of the way towards its real place. Peeks, corners and grenades use the same guess.
- A bot that the game controls and that looks more than 50 degrees away from a known enemy within 45 m turns to it.
- On its way round a corner a bot leans to the side on which the view opens. It tries both sides with a line to the enemy's place; when that does not decide, it leans the way it walks. A lean goes by where the bot looks, so an enemy to the right of its way means a lean to the left.
- **First shot** (`FirstShot`, 0.45.3; corners, pushing, going round the side): on the first clear sight the bot stops and Outrider aims and shoots for 0.8 s, then the game's shooting goes on, at most 2.5 s in all. Delay: its reaction time, half of it when the gun was up. It aims beside the target by 0.7 % (elites) to 3.5 % (easy) of the distance. On its way it stops running and puts the gun up once the view to an enemy within 30 m opens.
- The setting "Fair help for bots" switches the guess, the turning, the painkiller and the lost treatments off.

### Safe ways, reloading and suppressing fire (0.45.0, not tested in the game)

- **Safe way (`RouteRules`):** of the places that hide a bot it takes the one with the best mix of cover and metres in the enemy's view. More than 14 m in view of an enemy within 45 m is worse than fighting. Looks along the straight line, not the real path.
- **Out of sight (`BreakAwayRules`):** without such a place a badly hurt bot goes to any spot within about 8 m that hides it when it crouches.
- **Reload (`ReloadRules`):** below 30% of a magazine a bot in danger in the open goes behind cover to reload, unless the enemy is within 12 m. With nobody in sight for 2 s it reloads where it stands below 50%.
- **Hidden until it can operate:** below 60% health with surgery still to do, a bot stays in its shelter until the fight is over, at most 90 s in all.
- **Suppressing fire (`SuppressBehaviour`):** one member shoots bursts of 0.7 s for up to 5 s at the hidden enemy while a friend within 80 m flanks, pushes, searches or retreats. News at most 12 s old, half a magazine, no friend in the line, and the first wall at most 4 m before the enemy.

### Sixth sense (0.44.1, `SixthSense`, `BotHandle.Track`, not tested in the game)

- **Never forgets:** the game drops a living enemy after about 50 s. While it is within 120 m, a bot keeps it for 90 to 240 s, depending on persistence. The game's clock is held 10 s short of forgetting, so for the game the last sight stays old.
- **Feels where it went:** from 4 s after the last sight, the place that the bot and its group believe in moves near the real one, every 4 s (boss) to 12 s (easy). It is off by up to 6% (boss) to 25% (easy) of the distance, at least 2 m, and never exact.
- **Push or hold:** two bots per enemy (four scavs) go there, see Search; the others hold and face it.
- **Hurt bots heal first:** 4 s without sight or hit, and below 70% health, bleeding or with a destroyed part, a bot changes to a hidden place within 28 m and treats itself there as in a retreat (`LullRules`).
- Bots on their way home still leave lost enemies behind. Off with "Fair help for bots", except the healing.

### 3. Search (built, works)

- **Starts:** nobody in the group has seen the target for 5 to 12 s but somebody did within 60 s, the place is 4 to 80 m away, and health is above 50%.
- **Does:** walks to the last known place, looks around, then checks up to three places about 10 m further on. At most two bots per target.
- **Ends:** sees the target, comes under fire, finds nothing, or after 75 s.
- **Measured:** 30 of 47 searches in two raids ended with the bot seeing its target.

### 4. Investigate (not needed for now)

**Measured** in 10 raids: the game does this itself. Calm scavs spend about 64% of their time in its "target" behaviour, mostly holding after a sound; PMCs check sounds too. Kept here as an idea.

- **Starts:** a shot or steps heard without a known enemy, or a dead teammate found.
- **Does:** goes to an area, not a point. The area is larger the further away the sound was: radius about 10% of the distance for shots and 25% for steps, at least 3 m.
- **Proof first:** in 0.5.0 a bot learned a player's exact place without sight 19 times. Confirm that hearing causes it, and add the same error there.

### 5. Push (built in 0.15.0, not tested in a raid)

- **Starts:** the enemy reloads, heals, has less than 45% health or stands alone against three. The bot saw the trouble in the last 4 s, or reloading and healing within 25 m, saw the enemy itself in the last 10 s, is 12 to 60 m away and has at least 55% health.
- **Who:** aggression counts 70%, courage 30%. A bot that leaves a chance alone waits 25 s.
- **Does:** runs from cover to cover towards the place where it believes the enemy to be, at most 18 m at a time and three times.
- **Ends:** sees the enemy (then the game's own fight goes on, from closer), is hit, arrives, or after 25 s.

### 6. Ambush (not needed for now)

The game's own holding after a sound already looks like this.

- **Starts:** a careful bot heard somebody come near and was not seen.
- **Does:** stays still behind cover with its weapon on the most likely way in, up to 40 s.

### Cover a friend who heals (built in 0.29.0, not tested in a raid)

- The nearest healthy member of the same squad within 30 m takes it; one guard per friend. It breaks off hunting, pushing and flanking.
- It goes to cover within 12 m of the friend with a view to the place where it believes the enemy to be, rather in front of the friend than behind. Glass counts as view.
- It watches that side until 6 s after the last treatment, because bots pause 5 s between two wounds, and at most 60 s. When it sees the enemy or is shot at, it fights as usual.
- Not when it sees the enemy already, is under fire, is below 40% health, or treats itself or reloads.

### 7. Peek (built in 0.8.0; 41 of 177 in normal raids saw the target)

- **Starts:** the bot is in cover, lost sight of its enemy at least 2 s ago itself, also when friends still see it (0.17.1), the place is 5 to 90 m away, and it is not healing, reloading or under fire.
- **Does:** leans around the edge that the game knows for that cover place: slowly (3 s), quickly (0.9 s) or three very short times. Behind low cover without an edge it stands up for 1.4 s. Calm bots watch, bold ones look briefly, nervous ones jiggle.
- **Ends:** sees the enemy (the game's combat takes over at once), comes under fire, or is done. Then a pause of 6 to 22 s.
- **Left out:** jump peeks. The game lets bots jump, but they lose their aim. Maybe later for the Elite preset.

### 8. Shoot at once (built in 0.11.0; fired in 30 of 45 cases in normal raids)

- **Found:** the game's action for holding a position only looks and reloads; it never aims or shoots. A bot in cover chooses holding instead of attacking.
- **Measured** on Customs with 0.10.3: from first sight to first shot, scavs took 2.3 s, PMCs 3.4 s and bosses 1.8 s (medians). Outrider itself was part of the cause: it made scavs aim 20% slower than the game does.
- **Starts:** the bot sees its enemy, nothing stands in the line of fire, it has not shot for 1 s, and its reaction time is over: about 0.45 s for an easy scav, 0.35 s normal, 0.2 s for a hard PMC, 0.05 s for the best. Not while it heals or reloads, nor under fire on its way to cover.
- **Also (0.17.1):** a bot that walks in full view, or stands behind cover with a clear view, and has not shot for 2.5 s. It gets 0.6 s or 1.2 s more, because these actions of the game normally do shoot.
- **Does:** runs the game's own action for shooting from the spot, once per brain update as the game does. Aim, spread and trigger stay the game's.
- **Ends:** after 4 s, after 0.7 s without a line of fire, or when hit. Then the game or another behaviour goes on.
- Not for bosses, which Outrider never holds. They only get faster through their skill.
- The report splits the time to the first shot: sight to clear line of fire, and from there to the shot.

### 9. Remember (built in 0.11.0; since 0.44.1 only for enemies that Sixth sense gives up)

- **Found:** the game drops a lost enemy after about 50 s. A retreat with treatment took 45 to 68 s, so the bot came out of it knowing nothing and went back on patrol.
- Every bot keeps its own note: the last enemy, where it believed that enemy to be, and since when. It lasts 90 to 240 s, depending on persistence. It holds nothing the bot did not know, and is dropped when that enemy dies.
- **Hiding goes on** when the game forgets the enemy; the bot keeps looking towards the remembered place while it heals.
- **Afterwards** a bolder, healthy bot goes there and searches as in 3. A careful or hurt one, or a scav too far from its post, stays and watches that direction for 15 to 40 s. Once per piece of news.
- **Any enemy it notices, the old or a new one, ends this at once**, and the bot fights.

### 10. Leave a useless place (built in 0.19.2; 8 of 10 worked in four raids)

Two bots can see each other and shoot for minutes without effect, for example through armoured glass. After 25 to 45 s with the same enemy, from the same place and without a hit on either side, a bot moves: bold ones go round the enemy, the others go aside or back. Code: `Standoff.cs`, `StandoffBehaviour.cs`.

## Rules against odd behaviour

- After each behaviour a pause: 15 s for cover, 60 s for retreat, 30 s for search, 5 s after contact.
- At most six changes of behaviour per bot and minute of fighting.
- Values such as patience and courage are fixed per bot, so the same bot always reacts alike.

## Settings

| Setting | Default |
|---|---|
| Overwatch on or off | On |
| Run to cover, Retreat, Search, Investigate, Push, Ambush: each on or off | On |
| Difficulty preset and personality | See `difficulty.md` |

## Budget

At most 0.1 ms per frame on average and 2 ms for one choice of a place. The first use of its code loads before the raid.

## Done when

- [x] Bots that lose you come looking, without knowing where you went.
- [ ] Of runs to cover, at least 70% arrive.
- [ ] Of retreats that reach their place and are not disturbed, at least 70% end with more health.
- [ ] No bot runs in sight of its enemy at walking pace.
- [ ] At most six changes of behaviour per minute of fighting.

## Shots at calm bots (0.36.0)

- **Why:** the game tells a bot only about hits and some near misses. A bot on its way to loot walked on for 8 s under fire.
- **Notices:** a PMC or scav without an enemy, when a shot of one of its enemies passes within 2 m plus 2% of the distance, or hits a wall up to 4 m in front of it. Bosses and guards keep the game's own ways.
- **Does:** counts as under fire, so errands and looting end and the game sends it to cover. It remembers the rough place of the shooter (wrong by up to 12% of the distance), then searches it or watches it, by character. What it saw itself in the last 4 s is not replaced.
- **Squad:** members within 35 m without an enemy learn the place too.
