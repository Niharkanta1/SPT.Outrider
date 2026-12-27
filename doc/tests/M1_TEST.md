# M1 Test Guide

M1 answers: does Outrider track and record every bot without changing how it behaves, and what does that cost? Build 0.2.0 does not improve bots yet. Trailhead, Overwatch, Magpie and Errand can be switched on, but do nothing.

## Install

Close the game and the headless client. In PowerShell, from the project folder:

```powershell
powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -Install
```

Settings are in the F12 menu, or in `BepInEx\config\com.deadwolf.outrider.cfg`. The headless has its own copy of that file. Settings left over from 0.1 are ignored.

## Raids to run

Five minutes each is enough; the first minute is not measured. Raids 1 to 3 use the same map and bot settings so that their costs can be compared.

| # | Raid | Settings | Restart first |
|---:|---|---|---|
| 1 | Hosted | Every module off, Blackbox off | Yes |
| 2 | Hosted, same map | Defaults | Yes |
| 3 | Hosted, same map | Defaults, `Takeover test` on | No |
| 4 | Hosted, another map; get shot at near bots being moved | Same as raid 3 | No |
| 5 | On the headless | Defaults | Yes |

With Fika installed, host every raid yourself: go through each screen until Fika asks you to host.

Raids 1 and 2 are one sample each. If their costs are close or odd, repeat them before setting budgets.

| Key (needs `Takeover test`) | Action |
|---|---|
| Ctrl+F5 | Send the nearest free bot to where you are aiming |
| Ctrl+F6 | Release all bots; this one always works |

## Collect

Do this before the game restarts more than once, because each launch replaces its log:

```powershell
powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -Collect
```

Results land in `reports\game` and `reports\headless`:

- `.md`: summary of one raid
- `.html`: the recording as a web page, with a timeline and map of every bot; open it in a browser
- `.jsonl`: the recording itself, for replay
- `benchmark.csv`: one line per raid

## What to look at

| Look at | Good | Bad |
|---|---|---|
| Active bots Outrider did not track | 0 | Any |
| Outrider errors | 0 | Any |
| Held back by Outrider, raids 1, 2 and 5 | 0: the game's AI was untouched | Any |
| Decisions that replay differently (web page) | 0 | Any |
| Records dropped | 0 | Any |
| Outrider, ms per frame | At most 0.2 average with 20 bots | Higher |
| Largest backlog | Small | Close to the number of bots |
| Release `Failed`, raids 3 and 4 | 0 | Any |
| "Ended, native combat" or "native ..." in raid 4 | Present: bots under fire went back to the game | A bot that kept walking while shot at |

The `Brain update` hook is installed only when Overwatch, Magpie, Errand or the takeover test is on. In raid 1 the summary should therefore not list `brain-update` under patch calls.
