# Blackbox: recording and tools

**State:** built (M1), extended with every module. Requirements: FR-016, FR-026.

## Purpose

Show why a bot did something, without another raid.

## Parts

| Part | What it does |
|---|---|
| Recorder | Writes decisions, targets, paths, slow frames and events to one file per raid, up to a set size |
| Summary | One text page per raid with totals and one table per module |
| `replay` | Runs the recorded decisions again, also with other settings, and lists differences |
| `report` | One web page per raid with a timeline per bot |
| `gaps` | Lists places no path reaches |
| `audit` | Checks every patch target against the installed game |

## What each new module must add

| Module | In the recording | In the summary |
|---|---|---|
| Difficulty | Values given to each bot | First shot delay, shots per hit and hits per fight, by bot type and distance |
| Squads | Reports, orders and their end | Orders given, done and dropped; delay of reports |
| Magpie | Target, value, start, end, items before and after | Attempts by result; items lost or duplicated (must be 0) |
| Errand | Objective, steps, end | Objectives by result; how bots spread over the map; extractions |
| Muster | Every spawn try with reason, place and distance to players | Spawns by type and time; nearest spawn to a player; cap overruns (must be 0) |
| Quartermaster | Level, tier, weapon, ammunition and armour class of each bot | Bots by tier; share outside the allowed range |

## Rules

- Recording changes no behaviour, and its file writing runs outside the game's main thread.
- No names, accounts or profile ids of players in the recording.
- On during development, off by default from 1.0.

## Settings

| Setting | Default | Range |
|---|---:|---|
| Largest recording | 32 MB | 1 to 256 |
| Recordings to keep | 10 | 1 to 100 |
