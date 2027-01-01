<p align="center">
  <img src="assets/branding/blanket-time-smash-logo.png" alt="Blanket Time Smash" width="420">
</p>

# Blanket Time Smash

A friendslop Super Smash Bros. Melee-style platform fighter.

**Status:** playable test version, 0.1.0, for Windows and Linux. It has five fighters, eight stages, practice against bots, and online matches through Steam. An online match of three players, with both Windows and Linux PCs, has worked. Larger ones have not been tested yet.

## Play

Download the Windows or Linux file from the [releases page](https://github.com/coadyduffney/blanket-time-smash/releases), unpack it, open Steam and start the game. `HOW TO PLAY.txt` inside has the details.

- **Host / Join:** play online. The host gets a 5-character code for the others to type in, or to pick letter by letter with a controller. Everyone needs the same version.
- **Practice:** against up to seven bots.
- **20XX:** one against one, John against John, with a bot that plays like a machine. Always on 3 AM.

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
| Tech: spring up from a strong hit | Shield just before landing. To roll, already hold a direction while you are still stunned | The same |
| Land faster from an air attack | Shield just before landing | The same |
| Move sets / How to play | F1 | Menu |
| Leave | Esc | Menu, then Leave |
| Connection info | F3 | View |
| Back, in menus | Esc | B |

The game shows the controls of whichever you used last, with the names that are on your controller. To make it listen to only one of them, change **Device** on the Controls page of How to play.

## Fighters

| Fighter | Plays like | Neutral special | Side | Up | Down |
|---|---|---|---|---|---|
| **John Blanket Time** | The all-rounder | Throws a pillow | Tackle | Leap | Leaves an alarm clock |
| **Meatball with Glasses** | Heavy and hard to launch | Bouncing small meatball | Binoclard Bash: headbutt, glasses first | Springs up high | Belly slam |
| **Anne** | Light and slow, controls the stage | Double-Double: hot coffee that leaves a burning puddle | Walker Charge | Lid's Not On: rides a coffee geyser | Smoke Break: sits down and heals |
| **Moss Guy** | Floaty, with long reach | Spore Puff: moss that slows people | Caffeine Kick: a dash, then a crash | Vine Swing: pulls him up, or an opponent to him | Quick Smack: one bong rip heals 8% |
| **Drill Bit** | Long reach and preparation | Nail Gun: a fast, straight nail | Drill Bit: a lunge that hits again and again | Extension Ladder | Measure Twice: makes the next smash attack much stronger |

## Stages

Whoever hosts picks the stage in the lobby. In practice you pick it yourself.

| Stage | Platforms |
|---|---|
| **Blanket Fort** | Two pillows, and a blanket hanging above them |
| **The Drive-Thru** | The roofs of two menu boards |
| **The Bog** | Three mushrooms, each higher than the last |
| **Sunday Sauce** | One wide lasagna in the middle |
| **3 AM** | None, just a quilt in the sky |
| **The Charging Lot** | Five solar roofs over the widest floor, made for 8 players |
| **The Garage** | A stack of beer cases, and a long shop light hanging above it to the right |
| **The Pow Shed** | A hay bale and a hanging loft board straight above it, over the smallest floor |

## Goals

- Online play over Steam, each person on their own PC: about 4 players normally, 8 in a larger battle mode.
- Melee as the reference for movement and hits, with our own twist.
- Rollback netcode, so your own actions respond almost instantly.
- Cheap content: adding a friend, move or stage should be mostly art and numbers.

"Done" means 4 friends join by code from their own PCs, pick characters, play a full match that feels good, and rematch without restarting.

## For developers

Written in C# on .NET 8, with Godot 4.7.2 (.NET build) for everything on screen and Steam for connecting players. The rules of the fight are a separate library that gives exactly the same result on every PC, which rollback needs. Fighters are 3D models rendered to sprites with Blender, and their moves are data files.

With the .NET SDK, the .NET build of Godot and Python installed:

```powershell
dotnet build BlanketTimeSmash.sln
python tools/make_music.py
Godot_v4.7.2-stable_mono_win64_console.exe --headless --path game --import
Godot_v4.7.2-stable_mono_win64.exe --path game
```

After that, `.\play.ps1` builds and starts the game.

The music is not in git. `make_music.py` generates it, which takes about 5 minutes and is only needed once. A few sounds are missing too, because of their licence. [Development setup](docs/development.md) has the full steps.

| Read | For |
|---|---|
| [Development setup](docs/development.md) | Tech stack, requirements, building, running, testing, tools, fixing common problems |
| [Architecture](docs/architecture.md) | How the parts fit together, how online play works, the rules to follow |
| [Adding a fighter](docs/adding-a-fighter.md) | From design to select screen |
| [Adding a stage](docs/adding-a-stage.md) | Platforms, drawings and the select screen |
| [Music and sound](docs/music-and-sound.md) | Generating the music, changing or adding tracks and sounds |
| [Releasing](docs/releasing.md) | Versions, packaging and publishing |
| [Contributing](CONTRIBUTING.md) | How we work, and which docs to update when |
| [Online playtest](docs/playtest-stage-1.md) | What to try with friends, and the results |

```
src/          simulation, rollback and lobby
tests/        tests for all three
game/         Godot project, with the rendered fighters, stages and sounds
art/          what the fighters and stages are rendered from
assets/       logos
lib/steam/    Steam's files for Windows and Linux
packaging/    texts that go into the packages
tools/        scripts for sprites, stages, sounds, music, docs and packaging
docs/         the guides above; docs/superpowers has the original designs, plans and mockups
```

## Roadmap

Done: movement, fighting, grabs, shields and dodges, knockdowns and teching, L-cancelling, five fighters, eight stages, character and stage select, lives and results, lobbies, online matches through Steam, music and sounds, and packages for Windows and Linux.

Next:

1. Test online with more friends, up to 8.
2. Review the code written since the first playable version, and run the 10-minute online stress test.
3. More fighters.
4. An 8-player camera and markers for fighters off the screen.
5. A rematch vote, and choosing your own keys and buttons in the game.

## Not in this version

Items, a single-player mode beyond practice and 20XX, story mode, teams, rankings, accounts, matchmaking with strangers, replays, rejoining mid-match, several players on one PC, and anything Nintendo's: the style is the reference, the content is ours.
