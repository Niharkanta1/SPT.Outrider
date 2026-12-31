# Blackbox: recording and tools

**State:** built (M1), extended with every module. Since 0.42.0 it is a tool for testing only and off by default ("Developer", "Record decisions"). Watching raids again, on a map or in 3D, belongs to the mod Outrider 3D Replay, which records by itself and asks Outrider through `OutriderInfo` what its bots do. Requirements: FR-016, FR-026.

## Purpose

Show why a bot did something, without another raid.

## Parts

| Part | What it does |
|---|---|
| Recorder | Writes decisions, targets, paths, slow frames and events to one file per raid, up to a set size |
| Summary | One text page per raid with totals and one table per module; written even when recording is off |
| `replay` | Runs the recorded decisions again, also with other settings, and lists differences |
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
- Names in the game may be recorded, accounts and profile ids not.
- Off by default since 0.42.0. The short text report is written after every raid in any case.

## Settings

| Setting | Default | Range |
|---|---:|---|
| Largest recording | 96 MB | 1 to 256 |
| Recordings to keep | 10 | 1 to 100 |
