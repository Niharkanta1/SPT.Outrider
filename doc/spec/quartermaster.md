# Quartermaster: loadouts that progress

**State:** built in 0.14.0, gear from traders in 0.23.0; tested offline with thousands of bots and in use in raids since. How it does through the headless was not checked. Requirements: FR-030.

## Purpose

Bots carry gear that fits their level, and their level fits yours. Early on you meet pistols and thin armour, later good rifles and strong plates, with surprises in both directions.

## What the server already does

**Found** in SPT 5.0.0:

- A PMC's level is drawn between 70 below and 10 above yours, or from a range given by its difficulty.
- Each bot type has weighted lists of weapons, complete weapon builds, armour, ammunition and loot.
- There are places for rules by level, but PMCs use only part of it: armour plates, random attachments and a few bans depend on level. The list that would change the weights of weapons and gear by level is empty.

So the server can build valid bots. Quartermaster changes **which choices are likely**, not how a bot is put together.

## Built in 0.14.0

- Ratings for ammunition, weapons and armour from the items' own data; the weights of a bot's lists move towards what fits its level.
- PMC level around yours, with the presets below. On a headless: average or highest level of the players.
- Settings in `config.json` beside the server mod. It turns itself off when it finds APBS.
- Test: with `OUTRIDER_SELFTEST=<count>` set, a **copy** of the server makes that many bots per level, writes a table and ends.
- Not built: ratings for scopes, bags and medicine, rules for night raids and single maps, equal gear within a group.

## Supplies, built in 0.17.0

**Found:** the server draws 1, 2 or 3 spare magazines for a PMC, about equally often, and 1 or 2 for a scav. Loose rounds go only to guns with a built-in magazine. PMCs carry a medkit, something against heavy bleeding and a surgery kit in the secure container (all of 420 test bots); scavs have no surgery kit there.

- **Magazines:** at least 3 spare ones for every gun with magazines (`leastMagazines`, 0 to 6). What does not fit into the rig and the pockets goes into the backpack. A scav without a backpack may still have 2. Not known: whether bots reload from the backpack.
- **Loose rounds** (`looseAmmo`): 20 to 30 rounds for the first gun of every bot, or one stack where a stack holds less (0.19.0; before, about 200 for a PMC). The server itself gives some more to guns that are loaded round by round.
- Bosses, raiders and rogues get them too. Your own scav is unchanged. With the preset `Server` all of this is off.
- Medicine is unchanged.
- **Guns (0.20.0):** the server gives every PMC a pistol besides its gun, and 15% one more gun in the backpack. Now a PMC has one gun, 10% also a pistol (`secondGunPercent`; -1 for the server's own numbers). Self-test with 420 PMCs: 91% one gun, 9% two. Bosses, raiders and scavs are unchanged.

## Design

A server mod (`Outrider.Server`) in the same download. It acts at one point: when the server has copied the list of a bot type for one bot and before it picks items. Only that copy changes, never the database, so other mods keep working.

### 1. Rate every item once

While the server starts, each item in the bot lists gets a rating from 0 to 100, **calculated from the item's own data**:

| Item | Rated by |
|---|---|
| Ammunition | Penetration, damage, armour damage |
| Armour, plates, helmets | Class, material, durability, area covered |
| Weapons | Best ammunition they can fire, fire rate, recoil, handling |
| Scopes and attachments | Kind and effect on recoil and handling |
| Bags and rigs | Slots |
| Medicine | What it can treat, and how often |

This has two advantages over hand-made lists: it is our own work, and weapons added by other mods are rated automatically. Bosses keep their own gear.

### 2. Tiers

| Tier | Bot level | Typical | Rating aimed at |
|---:|---|---|---:|
| 1 | 1 to 9 | Pistols, shotguns, simple rifles, class 2 to 3 | 15 |
| 2 | 10 to 19 | Submachine guns, basic rifles, class 3 to 4 | 32 |
| 3 | 20 to 29 | Good rifles, class 4, simple scopes | 48 |
| 4 | 30 to 41 | Tuned rifles, class 4 to 5 | 63 |
| 5 | 42 to 54 | Strong ammunition, class 5 | 77 |
| 6 | 55 and up | The best, still not every time | 88 |

Between tiers the target moves smoothly with every level, so nothing jumps at level 20.

### 3. Pick

New weight of an item = its normal weight, times how close its rating is to the target. A spread decides how strict that is.

- **Spread:** 12 points by default. About two thirds of the gear lies within 12 points of the target.
- **Lucky find:** 5% of bots get one item from up to two tiers higher.
- **Poor day:** 10% of PMCs come one tier lower, like a player on a budget run.
- **It must fit together:** ammunition is chosen with the weapon; armour may be at most one tier away from the weapon.
- At least three items stay possible in every slot. If fewer are left, the spread is widened.

### 4. By type

| Type | Level and gear |
|---|---|
| **PMCs** | Tiers as above |
| **Scavs** | Always cheap. The target rises from 8 to 25 between your levels 1 and 40 |
| **Player scavs** | Like scavs, with a wider spread |
| **Raiders, Rogues** | Unchanged by default |
| **Bosses, followers** | Unchanged |

### 5. PMC level

| Policy | Meaning |
|---|---|
| **Around you** (default) | 80% at your level to 10 above, 10% 1 to 5 below, 5% 6 to 10 below, 5% 11 to 20 above (user, 2026-12-29; 0.22.0: evenly 5 below to 10 above). Limits of a map do not widen it. `pmcLevelBands` |
| **Server** | The server's own choice |
| **Fixed** | A range you set, also per map |

**With Fika** the level is the average of all players in the raid, or the highest if you choose that. On a headless the game asks for bots with the headless's own profile, whose level says nothing. **To check**, and important for your setup.

### 6. Beyond weapons

- Night raid: more night vision and suppressors from tier 3.
- Large open maps: more scopes. Factory: fewer.
- Medicine by tier, always enough to stop a bleeding, since Overwatch lets bots heal.
- Free space in the bag, so that Magpie makes sense.
- Members of one group lie within one tier of each other.

### 7. Gear from the traders (0.23.0, checked with 840 PMCs on a test server, runs in raids)

**Why.** The server's own lists hold 19 long guns for BEAR, nearly all modern, and no body armour below class 3. Until 0.22.0 Outrider aimed at the worst part of them. At level 4 that still gave AS VAL, SVDS, DVL-10 and class 3 to 4 armour.

**Now** (`TraderStock`, `StockRules`, `Quartermaster.Shop`): a PMC carries what the traders of this server sell at the PMC's level, assembled as sold. Items that other mods add to traders count too.

- Barter goods and rewards of tasks count 10 levels later, guns with a silencer from level 20 on. Fence does not count, because he sells anything to everybody.
- Within the allowed goods, better ones become likelier as the level rises (`StockRules.Target`).
- From level 20 on, 20% to 80% of PMCs take a gun from the server's lists instead, with its own parts, if traders sell that gun at their level.
- Presets: Hardcore shops 5 levels higher, Relaxed 5 lower. A lucky find is 5 levels higher.

| PMC level | Body armour | Helmet | Class |
|---|---:|---:|---|
| 1 | 50% | 40% | 2 to 3 |
| 15 | 74% | 69% | 2 to 4 |
| 25 | 91% | 90% | 3 to 5 |
| 35 | 100% | 100% | 3 to 6 |
| 40 and up | 100% | 100% | 4 to 6 |

## Example

You are level 12. A PMC of level 14 aims at a rating of about 33: most likely a submachine gun or a basic rifle with ordinary ammunition and class 3 or 4 armour. One in twenty carries something you want to have.

## Working with others

- APBS or another loadout mod found: Quartermaster turns itself off and says so.
- Mods that add weapons: rated and used when they add them to the bot lists. An option adds suitable new items by itself; off by default.
- Works without the raid part of Outrider, and the raid part works without it.

## Proof first

| Question | How to find out |
|---|---|
| Is `BotEquipmentFilterService.FilterBotEquipment` called once for every bot, with a copy? | A small test mod that logs calls |
| Whose level does the server use on a headless? | Log it in one headless raid |
| Which lists does the server keep in memory between bots? | Generate 200 bots and compare |
| How long does one bot take, before and after? | The same test, timed |

## Settings

A readable file next to the server mod, plus a preset choice:

| Preset | Spread | PMC level | Lucky find |
|---|---:|---|---:|
| **Fair** (default) | 12 | by the ranges above | 5% |
| **Hardcore** | 10 | the same | 10% |
| **Relaxed** | 12 | the same | 3% |
| **Server** | Outrider changes nothing | | |

## Test without a raid

A tool command generates 1,000 bots per tier and lists weapons, armour classes, ammunition and failures. This is where the numbers get tuned, **not in raids**.

## Done when

- [ ] In 1,000 bots per tier the average rating lies within 5 points of the target, and every tier is better than the one before.
- [ ] No bot without a working weapon, ammunition for it and a way to stop a bleeding.
- [ ] Building a bot takes at most 20% longer than before.
- [ ] With Quartermaster off, the server's bots are exactly as before.
- [ ] A headless raid uses the players' level.
