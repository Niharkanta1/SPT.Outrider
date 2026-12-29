# Magpie: looting

**State:** looting time and bodies of others built in 0.12.0; in raids it adds 4 to 5 s at containers and 13 to 14 s at bodies. In six raids 21 of 38 searches of a body finished. First part built in 0.9.0; in its first raid (Interchange, 2026-12-26) 2 of 3 searches finished. Bots loot their own kills, and the raid report shows what bots take. Requirements: FR-023.

## Purpose

Bots that loot like players: they pick a good place, search it, take what is worth carrying, put on better gear, and drop everything when somebody shoots.

## What the game already does

- **Measured:** PMCs without an enemy spend about 60% of their time in the game's own loot patrol. Scavs spend 19% there.
- **Found:** the game can take loot out of containers, bodies and from the ground, compares gear by itself, swaps equipment and knows prices (`BotLootingData`). It also groups loot into clusters and reserves them for a group.

- **Measured** in 18 raids of 2026-12-26: a PMC goes to a loot point about 5 times and to a body about twice per raid, a scav once and 0.2 times.
- **Measured:** after a visible kill within 60 m, PMCs went to a body in 25 of 54 cases. In 18 others they had another enemy. In 11 they were calm and walked off: that is the gap Magpie closes. No such case was seen for scavs.
- **Found:** real looting is on by default for all types (`USE_REAL_LOOTING`), and the game already swaps gear. Its body search runs only in its calm state, not while a bot still watches the place of a fight.

So Magpie is **not** a second looting system. It decides *whether*, *where*, *what for* and *when to stop*, and lets the game move the items. That is safer: items moved by the game's own code stay correct for Fika players too.

## Built in 0.9.0

- **Who:** scavs, PMCs, raiders and rogues. Bosses, their followers, snipers and other special types stay with the game.
- **Own kill:** the game's list of bodies says who did it. The bot must be calm for 2 to 13 s (before 0.20.0: 5 to 25 s; bold bots less), above 35% health and within 60 m. It walks there, then the game's own body search runs, which also moves the items. At most 75 s, three tries.
- **Killed PMCs (0.20.0, not tested in a raid).** A PMC wants the gear of a PMC it killed: within 120 m and for 7 minutes, after 2 to 13 s of calm. Until then it does not set out on an errand, for at most 45 s longer. Noises and the game's own looting do not call it away, an enemy or a shot does. A bot remembers several bodies, killed PMCs first, and searching one no longer makes it forget the others. Who goes home does not turn back.
- **Second visit (0.14.2):** the game's search of a body does not end when a bot comes back to the same one; one bot stood there for 355 s. After 75 s per bot and body, all visits together, Outrider ends it the way the game does (`LeaveBody`). Not tested in a raid.
- **Interrupted:** the game's own cancel ends a running item move. The body stays free for others.
- **Measured from now on:** every visit to a body or loot point, by the game or by us: items and value before and after, new weapon, time.
- **Left out until the numbers show a need:** our own choice of containers, reservations, prices and gear rules below.

## Built in 0.12.0

- **Looting takes time:** 5 to 20 s, by the number of cells. Before, the game took the first thing 3 to 10 s after it reached any container. A bot now searches 2 to 10 s longer, depending on the container. At a body it kneels 8 to 20 s, depending on backpack, rig and pockets. "Looting time, percent" changes that; 0 gives the game's own speed.
- **Bodies of others:** a calm bot that sees a body within 30 m decides once. Reckless bots (aggression 75 or more) always go, at once. Other PMCs go in half of the cases and scavs in 30%, after they were calm for 5 to 25 s.

## First step: measure

One recording of normal raids must answer this before any behaviour is built:

| Question | Why |
|---|---|
| How many containers, bodies and loose items does a bot loot per raid, and what does it take? | If PMCs loot well already, Magpie only adds choice and gear rules |
| How long does it stand still while looting? | Over 60 s without a pause looks like a bot |
| Do bots loot the enemy they just killed? | Players expect it most of all |
| Do scavs ever swap to a better weapon? | Decides the gear part |

## How a bot loots

### 1. Choose

Every 10 s, for a bot without an enemy for 30 s that has room left:

`score = value x fit / (walking time + search time) x safety`

| Part | Meaning |
|---|---|
| Value | What this **kind** of container usually holds, never what is inside this one. For bodies: the gear that can be seen |
| Fit | Free space and weight left; needs such as medicine or ammunition count double |
| Time | Way from Trailhead, plus the usual search time |
| Safety | Lower near a recent fight; zero within 60 m of a known enemy |

Its own kill comes first: a PMC within 120 m, a scav within 60 m, after 2 to 13 s of looking around.

### 2. Reserve

One bot per container or body. The reservation ends when the bot leaves, dies or after 90 s. Members of one squad share a body: the killer goes first.

### 3. Approach

By `Navigator`. A squad keeps one member on watch. No way there: not tried again for 5 minutes.

### 4. Search and take

- Search time as for a player: about 1 s per item found, at least 3 s.
- Takes in this order: medicine it lacks, ammunition for its weapon, better gear, then valuables by price per slot.
- Leaves the rest. A bot must not empty a whole room.

### 5. Better gear

| Item | Swaps when |
|---|---|
| Weapon | Clearly better **and** at least two magazines of ammunition for it |
| Armour, helmet | Higher class and at least 60% durability |
| Backpack, rig | At least four more slots; content is moved first |

Never while an enemy is known. Bosses and special types never swap.

### 6. Stop

A shot nearby, a hit or a known enemy ends looting at once. The running item move is finished or cancelled through the game's own cancel function; Magpie never leaves a half-moved item. The bot may come back after 60 s without contact.

## Who loots how much

| | Scavs | Player scavs | PMCs |
|---|---|---|---|
| Loots | A little | A lot | By personality |
| Least price per slot | 0 | 5,000 roubles | 10,000, more at high level |
| Goes out of its way | 30 m | 80 m | 60 m |
| Stops when bag is full | 60% | 100% | 85%, then heads for an exit with Errand |

Aggressive bots loot less and move on. Opportunistic bots loot most.

## Works together with

- **Errand** asks for "loot this area" through Core. With Magpie off, it skips that step.
- **Quartermaster** gives bots some free space, so that looting makes sense.
- With Magpie off, the game's own loot patrol goes on as usual.

## Proof first

| Question | How to find out |
|---|---|
| Can a held bot run the game's `LootItemsAsync`, with a container and with a body? | One bot, one container, in the developer mode |
| Does cancelling it halfway leave a valid inventory? | 50 cancelled tries; compare every item before and after |
| Do Fika clients see the same items? | A client looks into a container a bot has just looted |
| Does the discard limit cause errors, as Looting Bots reports for PMCs? | Read the setting and the log after swaps |

If the game's function cannot be used for held bots, use single native item moves with the same rules.

## Settings

| Setting | Default |
|---|---|
| Magpie on or off | On |
| Who may loot: scavs, player scavs, PMCs | All |
| Containers, bodies, loose items: each on or off | On |
| Swap gear | On |
| Least price per slot, by type | Table above |
| Most time looting without a pause | 45 s |

## Budget

At most 0.05 ms per frame on average. The index is built while the raid loads and changed only by loot events. No scan of the whole map during a raid.

## Done when

- [ ] No item lost or duplicated in 50 interrupted tries.
- [ ] A Fika client sees the same items as the host.
- [ ] A bot under fire stops looting within its reaction time.
- [ ] No two bots reserve the same container.
- [ ] A bot that kills somebody and is left alone loots the body in at least 60% of cases.
