<p align="center">
  <img src="assets/branding/blanket-time-smash-logo.png" alt="Blanket Time Smash" width="420">
</p>

# Blanket Time Smash

A friendslop Super Smash Bros. Melee-style platform fighter.

**Status:** playable test version, 0.1.0, for Windows and Linux. It has four fighters, practice against bots, and online matches through Steam. A match between two homes has not been tested yet, and neither has Steam on Linux. There is one plain stage so far.

## Play

Download the Windows or Linux file from the [releases page](https://github.com/coadyduffney/blanket-time-smash/releases), unpack it, open Steam and start the game. `HOW TO PLAY.txt` inside has the details.

- **Host / Join:** play online. The host gets a 5-character code for the others to type in. Everyone needs the same version.
- **Practice:** against up to seven bots.
- **20XX:** one against one, John against John, with a bot that plays like a machine.

Steam shows the game as "Spacewar", Valve's test app, because it has no Steam page of its own.

| | Keyboard | Controller (Xbox names) |
|---|---|---|
| Move | WASD or arrows | Left stick |
| Walk | Hold Ctrl | Tilt the stick gently |
| Jump | Space | A or Y |
| Attack | J | X |
| Smash | K | Right stick |
| Special | U | B |
| Shield, dodge | L or Shift | Triggers or left bumper |
| Grab | H | Right bumper |
| Leave | Esc | |
| Connection info | F3 | |

## Fighters

| Fighter | Plays like | Neutral special | Side | Up | Down |
|---|---|---|---|---|---|
| **John Blanket Time** | The all-rounder | Throws a pillow | Tackle | Leap | Leaves an alarm clock |
| **Meatball with Glasses** | Heavy and hard to launch | Bouncing small meatball | Binoclard Bash: headbutt, glasses first | Springs up high | Belly slam |
| **Anne** | Light and slow, controls the stage | Double-Double: hot coffee that leaves a burning puddle | Walker Charge | Lid's Not On: rides a coffee geyser | Smoke Break: sits down and heals |
| **Moss Guy** | Floaty, with long reach | Spore Puff: moss that slows people | Caffeine Kick: a dash, then a crash | Vine Swing: pulls him up, or an opponent to him | Quick Smack: one bong rip heals 8% |

## Goals

- Online play over Steam, each person on their own PC: about 4 players normally, 8 in a larger battle mode.
- Melee as the reference for movement and hits, with our own twist.
- Rollback netcode, so your own actions respond almost instantly.
- Cheap content: adding a friend, move or stage should be mostly art and numbers.

"Done" means 4 friends join by code from their own PCs, pick characters, play a full match that feels good, and rematch without restarting.

## How it is built

Five parts with strict boundaries:

| Part | Project | Job |
|---|---|---|
| Simulation | `src/Bts.Sim` | Deterministic game rules. Input for one tick in, next state out. No Godot, no floating point. |
| Rollback session | `src/Bts.Rollback` | Input prediction, save and restore, re-running ticks, desync detection, drop-out handling. Includes a fake network with delay and packet loss for tests. |
| Lobby | `src/Bts.Lobby` | Join codes, version check, the lobby everyone sees, and starting a match. Knows nothing about Steam. |
| Steam | `game/steam` | Connects the lobby and the match to Steam. |
| Presentation | `game` | The Godot project: drawing, animation, sound, menus, controllers. Reads the simulation state and never changes it. |

Fighters are 3D models rendered to 2D sprite sheets by a Blender script. Their moves are data files in `src/Bts.Sim/Content`.

## Requirements

- Windows. The finished game also runs on Linux.
- .NET SDK 8 or later
- Godot 4.7.2, the **.NET build**. The standard build cannot run C#, and saving the project with it changes `project.godot`.
- Steam, for playing online
- Python 3, for the music, sounds and packaging
- Blender 4.2 or later, only for rendering fighters

## Build, run and test

```powershell
dotnet build BlanketTimeSmash.sln
dotnet test BlanketTimeSmash.sln
```

After cloning, let Godot import the pictures and sounds once, then start the game:

```powershell
Godot_v4.7.2-stable_mono_win64_console.exe --headless --path game --import
Godot_v4.7.2-stable_mono_win64.exe --path game
```

To try online play on one PC without Steam, start the game several times like this. The copies find each other. `--local=50` also adds a delay of 50 ms.

```powershell
Godot_v4.7.2-stable_mono_win64.exe --path game -- --local
```

The music is generated, not stored in git. After cloning, and after changing the script, render it (about 5 minutes; name tracks to render only those):

```powershell
python tools/make_music.py
```

Downloaded sound packs are kept out of git too, because their licences forbid sharing the sounds apart from the game. Get [Sound FX Starter Pack Vol. 1](https://store.godotengine.org/asset/ovani-sound/sound-fx-starter-pack-vol/) by Ovani Sound from the Godot Asset Store and unzip its contents into `assets/sfx-packs/ovani-starter-1/`. It may be used in the game commercially, credit is optional, and it must not be used to train AI. The hit, heavy hit, menu and match result sounds in `game/sounds` are trimmed copies from it, made by `python tools/import_pack_sounds.py`, so they are covered by the same licence. **Take them out, also of the git history, before making this repository public.**

To render a fighter again after changing them, use their folder name in `art/fighters`:

```powershell
python tools/render_sprites.py base
```

The tests cover the fixed-point maths, the simulation rules, lobbies, and rollback behaviour including random faults, forced rollbacks, desyncs and players dropping out.

## Package a release

```powershell
python tools/package.py
```

This runs the tests, then writes a zip for Windows and a `.tar.gz` for Linux to `build/`. It takes about 4 minutes and needs the music and the export templates of Godot's .NET build. The version number is in `game/project.godot` and in `src/Bts.Lobby/BuildInfo.cs`.

## Repository layout

```
src/                         simulation, rollback and lobby
tests/                       xUnit tests for all three
game/                        Godot project, with the rendered fighters and sounds
art/fighters/                what the fighters are rendered from
assets/branding/             logos, cover art and original badge sources
lib/steam/                   Steam's files for Windows and Linux
packaging/                   texts that go into the packages
tools/                       scripts for sprites, sounds, music and packaging
docs/playtest-stage-1.md     what to try online, and a table for the results
docs/superpowers/specs/      design specs, one for the game and one for most fighters
docs/superpowers/plans/      implementation plans
docs/superpowers/mockups/    screen mockups (open index.html)
```

## Documentation

- [Foundation design](docs/superpowers/specs/2026-12-31-game-foundation-design.md): goals, architecture, gameplay, art pipeline, build order.
- Fighters: [Meatball](docs/superpowers/specs/2027-01-01-meatball-design.md), [Anne](docs/superpowers/specs/2027-01-01-anne-design.md), [Moss Guy](docs/superpowers/specs/2027-01-01-moss-guy-design.md)
- [Online playtest](docs/playtest-stage-1.md)
- [Stage 1 plan: online test](docs/superpowers/plans/2026-12-31-stage-1-online-test.md)
- [Screen mockups](docs/superpowers/mockups/index.html)

## Roadmap

Done: movement, fighting, grabs, shields and dodges, four fighters, character select, lives and results, lobbies, online matches through Steam, music and sounds, and packages for Windows and Linux.

Next:

1. Test online with friends in different homes.
2. Review the code written since the first playable version, and run the 10-minute online stress test.
3. More fighters, and real stages.
4. An 8-player camera and markers for fighters off the screen.
5. A rematch vote, and changing the controls in the game.

## Not in this version

Items, a single-player mode beyond practice and 20XX, story mode, teams, rankings, accounts, matchmaking with strangers, replays, rejoining mid-match, several players on one PC, and anything Nintendo's: the style is the reference, the content is ours.
