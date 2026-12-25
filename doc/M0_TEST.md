# M0 Test Guide

M0 answers one question: can Outrider take over a bot and give it back to the game's AI cleanly? There is no combat, looting or questing yet.

## Before you start

- Back up your profile folder: `F:\SPT-5.0\SPT_Runtime\user\profiles`.
- Close the game and the headless client.
- In PowerShell, from the project folder (the one with `deploy.ps1`):

```powershell
powershell -ExecutionPolicy Bypass -File .\deploy.ps1            # checks only
powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -Install   # copies to both installs
powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -Remove    # removes the DLLs from both
```

## Raids to run

| # | Raid | Setup |
|---:|---|---|
| 1 | Solo, any map with many bots | Defaults |
| 2, 3 | Solo, two other maps, same game session | Defaults |
| 4 | Solo, same map and bot settings as raid 1 | `Install brain hook` off, restart first |
| 5 | On the headless | Defaults |
| 6 | Solo, short test raid | `Run native API probes` on; this one may crash |

Stay in each raid for about 10 minutes and avoid fighting the bots. Testing is automatic: after 20 seconds Outrider moves up to three idle bots at a time, then watches each for 45 seconds after release.

With Fika installed, host every solo raid yourself: go through each screen until Fika asks you to host. If the raid opens without that step, it can load as a client with no host and hang.

Settings are in the F12 menu, or in `BepInEx\config\com.deadwolf.outrider.cfg`.

## Keys (solo or host)

| Key | Action |
|---|---|
| Ctrl+F5 | Send the nearest bot to where you are aiming |
| Ctrl+F6 | Release all bots |
| Ctrl+F7 | Write a report now |

## Results

Each raid writes a report to `BepInEx\Outrider\reports` in the install that ran the AI. For raid 5 that is `F:\SPT-FIKA-headless`.

After testing, gather everything into the project's `reports` folder:

```powershell
powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -Collect
```

This copies reports and the latest log into `reports\game` and `reports\headless`. The headless also keeps its previous log, which is collected too. The game replaces its log at each launch, so collect before restarting it.

| Look at | Good | Bad |
|---|---|---|
| Release `Clean` | 20 across the raids | |
| Release `Failed` | 0 | Any |
| Release `Review` | Few; these bots only stood still | A bot you saw stuck |
| Outrider errors | 0 | Any |
| Patch calls | Every applied patch above 0 | 0 means the game never called it |
| What the game wanted while bots were held | Only ordinary behaviours | Many switches to survival behaviours, such as grenades or healing |
| Bot brains rebuilt by the game | Any number, with no failed release | A failed release after one |
| Bots still registered at raid end | Same small number each raid | Grows every raid |

`Stalled` or `TimedOut` under Move is useful information, not a failure.

For the hook's full cost, compare "All bot brains" in raids 1 and 4.
