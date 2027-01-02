# Development setup

How to get from a fresh clone to a running game. Commands are for PowerShell on Windows, run from the repository's top folder.

## Tech stack

| What | Version | Used for |
|---|---|---|
| C# on .NET | `net8.0`, SDK 8 or later | All code |
| Godot, .NET build | 4.7.2 exactly | Drawing, sound, input, export |
| Steamworks.NET | 2025.165.0, in `lib/steam` | Lobbies and connections through Steam |
| xUnit | 2.9.3, from NuGet | Tests |
| Python | 3 (3.12 is known to work), no packages needed | Music, sounds, rendering, packaging |
| Blender | 4.2 or later | Rendering fighters, nothing else |
| Edge, Chrome or Chromium | Any recent version | Rendering stages, nothing else |

The simulation, rollback and lobby code are our own. There is no database, server or web service: players connect through Steam.

## What to install

1. [.NET SDK](https://dotnet.microsoft.com/download) 8 or later.
2. [Godot 4.7.2](https://godotengine.org/download/archive/4.7.2-stable/), the **.NET** build. The standard build cannot run C#, and saving the project with it changes `project.godot`. Put its folder on your `PATH`; the commands below use its usual file names.
3. Python 3.
4. Steam, to play online. Not needed for anything else.
5. Blender, only if you change how a fighter looks or moves.
6. Edge, Chrome or Chromium, only if you change how a stage looks. Windows comes with Edge.

Development happens on Windows. The finished game also runs on Linux, and the project is set up to build there, but developing on Linux has not been tried.

## First run

```powershell
git clone https://github.com/coadyduffney/blanket-time-smash.git
cd blanket-time-smash
dotnet build BlanketTimeSmash.sln
python tools/make_music.py
Godot_v4.7.2-stable_mono_win64_console.exe --headless --path game --import
Godot_v4.7.2-stable_mono_win64.exe --path game
```

- `make_music.py` generates the music, which is not in git. It takes about 5 minutes and is only needed once, or when that script changes. Without it the game has no music. See [Music and sound](music-and-sound.md).
- `--import` prepares pictures and sounds. Repeat it after adding or changing any.
- After changing C# code, run `dotnet build` again before starting the game.
- From then on, `.\play.ps1` builds, imports what changed and starts the game in one go. If PowerShell refuses to run scripts, use `powershell -ExecutionPolicy Bypass -File play.ps1`.

Six sounds are not in git either, because of their licence. Without them the game runs, but hits, menus and match results are silent. [Music and sound](music-and-sound.md#the-sounds-that-are-not-in-git) says how to get them.

## Test

```powershell
dotnet test BlanketTimeSmash.sln
```

This takes a few minutes. While working, run one project or class:

```powershell
dotnet test tests/Bts.Sim.Tests --filter "FullyQualifiedName~MossTests"
```

| Project | Covers |
|---|---|
| `Bts.Sim.Tests` | Fixed-point maths, movement, combat, every fighter and stage, bots, and whether the pictures match the moves and stages |
| `Bts.Rollback.Tests` | Prediction, lost and late packets, desyncs, players dropping out |
| `Bts.Lobby.Tests` | Join codes, lobby messages, hosting, joining, leaving, the link to the Steam helper |

Drawing, sound, controllers and Steam have no automatic tests. Try those in the game.

## Try online play on one PC

Steam allows one copy per account, so there is a local mode. Start the game two or more times like this, and the copies find each other, up to 8:

```powershell
Godot_v4.7.2-stable_mono_win64.exe --path game -- --local
```

The game starts in fullscreen, so first set **Screen** to Windowed in Settings. All copies on one PC share that setting.

`--local=50` also delays everything by 50 ms. Real Steam play needs two PCs with two accounts.

In a match, F3 (View on a controller) shows ping, rollbacks, whether the checksums agree, the frame rate, and which keyboard or controller is in use.

## Tools

| Command | Does |
|---|---|
| `.\play.ps1` | Builds the game, imports what changed and starts it. Options such as `--local` go to the game. |
| `python tools/make_music.py [track ...]` | Writes the music to `game/music`. Not in git. |
| `python tools/make_sounds.py` | Writes the generated sounds to `game/sounds`. |
| `python tools/import_pack_sounds.py` | Copies the pack's sounds to `game/sounds`. |
| `python tools/render_sprites.py <fighter>` | Renders a fighter from `art/fighters` to `game/fighters`. |
| `python tools/render_stages.py [stage ...]` | Renders the drawings in `art/stages` to `game/stages`. |
| `python tools/check_docs.py` | Checks links, file names and version numbers in the docs. |
| `python tools/package.py` | Tests, exports and packages a release. See [Releasing](releasing.md). |

## When something goes wrong

| Problem | Likely cause |
|---|---|
| Godot cannot find the C# classes, or runs old code | Run `dotnet build BlanketTimeSmash.sln`, and check that it is the .NET build of Godot. |
| Missing pictures or sounds | Run the `--import` command. |
| `project.godot` changed by itself | It was saved by the standard build or another version of Godot. Undo it. |
| "Steam isn't running" | Start Steam and sign in. |
| Players cannot join each other | Their builds differ. Everyone needs the same version. |
| "The match had to stop" | The PCs disagreed about the match. The game's log has the details: `%APPDATA%\Godot\app_userdata\Blanket Time Smash\logs` on Windows, `~/.local/share/godot/app_userdata/Blanket Time Smash/logs` on Linux. Compare the logs of both players. |
