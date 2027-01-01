<p align="center">
  <img src="assets/branding/blanket-time-smash-logo.png" alt="Blanket Time Smash" width="420">
</p>

# Blanket Time Smash

A friendslop Super Smash Bros. Melee-style platform fighter.

**Status:** early development. Stage 1 (the online test, with plain boxes standing in for fighters) is in progress on the `stage-1-online-test` branch. There are no real characters yet.

## Goals

- Online play over Steam, each person on their own PC: about 4 players normally, 8 in a larger battle mode.
- Melee as the reference for movement and hits, with our own twist.
- Rollback netcode, so your own actions respond almost instantly.
- Cheap content: adding a friend, move or stage should be mostly art and numbers.

"Done" means 4 friends join by code from their own PCs, pick characters, play a full match that feels good, and rematch without restarting.

## How it is built

Four parts with strict boundaries:

| Part | Project | Job |
|---|---|---|
| Simulation | `src/Bts.Sim` | Deterministic game rules. Input for one tick in, next state out. No Godot, no floating point. |
| Rollback session | `src/Bts.Rollback` | Input prediction, save and restore, re-running ticks, desync detection, drop-out handling. |
| Transport | in `Bts.Rollback` (in-memory), Steam later | Sends and receives bytes. The in-memory version fakes delay and packet loss for tests. |
| Presentation | Godot project (not started) | Drawing, animation, sound, menus, controllers. Reads the simulation state and never changes it. |

Art is 3D models rendered to 2D sprite sheets by a Blender script, then imported into Godot. Details are in the spec.

## Requirements

- Windows
- .NET SDK 8 or later
- For the game itself later: Godot 4.7 **.NET build** (the standard build cannot run C#) and Steam running

## Build and test

```powershell
dotnet build BlanketTimeSmash.sln
dotnet test BlanketTimeSmash.sln
```

The music is generated, not stored in git. After cloning, and after changing the script, render it (about 5 minutes; name tracks to render only those):

```powershell
python tools/make_music.py
```

Downloaded sound packs are kept out of git too, because their licences forbid sharing the sounds apart from the game. Get [Sound FX Starter Pack Vol. 1](https://store.godotengine.org/asset/ovani-sound/sound-fx-starter-pack-vol/) by Ovani Sound from the Godot Asset Store and unzip its contents into `assets/sfx-packs/ovani-starter-1/`. It may be used in the game commercially, credit is optional, and it must not be used to train AI. The hit, heavy hit and menu sounds in `game/sounds` are trimmed copies from it, made by `python tools/import_pack_sounds.py`, so they are covered by the same licence.

The tests cover the fixed-point maths, the simulation rules, and rollback behaviour including random faults, forced rollbacks, desyncs and players dropping out.

## Repository layout

```
src/Bts.Sim/                 deterministic simulation
src/Bts.Rollback/            rollback session and fake network
tests/                       xUnit tests for both
assets/branding/            logos, cover art and original badge sources
game/                        Godot project (font so far)
docs/superpowers/specs/      design spec
docs/superpowers/plans/      implementation plans, one per build stage
docs/superpowers/mockups/    screen mockups (open index.html)
```

## Documentation

- [Foundation design](docs/superpowers/specs/2026-12-31-game-foundation-design.md): goals, architecture, gameplay, art pipeline, build order.
- [Stage 1 plan: online test](docs/superpowers/plans/2026-12-31-stage-1-online-test.md)
- [Screen mockups](docs/superpowers/mockups/index.html)

## Roadmap

1. Online test: eight boxes over Steam with identical checksums. *(in progress)*
2. Movement in practice mode, with a placeholder rendered character that proves the art pipeline.
3. Fighting with the base moveset.
4. Two characters and the content system.
5. Two stages and the 8-player camera.
6. Menus, lobby, results, packaging and a full group playtest.

## Not in this version

Items, computer opponents (beyond a practice dummy), story mode, teams, rankings, accounts, matchmaking with strangers, replays, rejoining mid-match, several players on one PC, and anything Nintendo's: the style is the reference, the content is ours.
