# Architecture

```
game            Godot: drawing, sound, menus, controllers
 └ game/steam   ILobbyService over Steam
src/Bts.Lobby     join codes, the lobby, starting a match
src/Bts.Rollback  prediction, re-running ticks, desyncs, drop-outs
src/Bts.Sim       the rules of the fight
```

Each part only knows the ones below it. Nothing in `src` may use Godot or Steam.

## How online play works

There is no server. Every PC runs the whole match and sends only its player's inputs to the others, 60 times a second.

1. An input takes effect 2 ticks after it was pressed, which hides some of the delay.
2. When another player's input has not arrived, the PC assumes that they keep doing what they did last, and carries on.
3. When the real input arrives and differs, the PC goes back to that tick and runs the match again from there, within one frame. That is a rollback.
4. After 8 ticks without real inputs the match waits.
5. Every 30 ticks the PCs compare checksums. If they differ, the match ends with a report in the log.
6. A player who is silent for 3 seconds is dropped. The others agree on the tick, and the match goes on.

The numbers are in `SessionConfig` and `DesyncDetector`.

## The Steam helper

The game never connects to Steam itself. On the first Host or Join it starts a second copy of itself without a window, the helper, which does that and passes everything on through a named pipe.

The reason is Steam Input. Steam gives the window of a program that connects to it the controller settings of its app ID. Ours is Spacewar's, and with those settings no button reaches the game. The helper has no window, so the game in front keeps its controller. Do not call Steam from the game itself, or this comes back.

- `HelperLobbyService` is the side of the game. To the rest of the game it looks like any other `ILobbyService`.
- `HelperLoop` is the side of the helper. It runs `SteamLobbyService` and ends when the game says goodbye or is gone.
- `ShortWait` is there because Windows rounds short waits up to 16 ms in a program without a window, which would be a frame of extra delay online.
- The helper writes its own log, `logs/steam-helper.log`, next to the log of the game.

## Rules for the simulation

All of this works only if every PC calculates exactly the same. In `src/Bts.Sim`:

- No `float`, `double`, `decimal`, `DateTime`, `Dictionary` or `HashSet`. A test looks for these. Use `Fix` for fractions.
- No clock, no files, no randomness except from the seed in the match state.
- Everything that changes during a match is in `MatchState`, and is copied and part of its checksum. A field that is left out causes desyncs that are hard to find.
- Numbers belong in the data: moves in `Content/*.json`, bodies in `Kinds.cs`, stages in `Stage.cs`, shared rules in `BoxRules.cs` and `MovementRules.cs`.

## Rules for the game project

- It reads the simulation's state and never changes it.
- Anything that happens once, such as a sound or a spark, starts from an event of `EventFeed`. Otherwise a rollback plays it twice.
- Animations follow the simulation's ticks. They never decide when a hit happens.
- Keep `input_devices/buffering/agile_event_flushing` on in `game/project.godot`. On Linux, Godot reads controllers just after it hands out the input of a frame, so without this every controller press arrives one drawn frame late. Keys, and controllers on Windows, do not have the problem, which makes it easy to miss.

- On the screens with a `Hand` (the lobby, Practice and the stages), nothing has the focus. The hand takes all input, and everything it can press is added to it with `AddTarget`. The other menus go from item to item with Godot's focus.
- Steam can add a copy of a controller, and then every press arrives twice. Anything that counts presses has to skip those with `InputDevices.IsCopy`.

## Who can play together

`BuildInfo.Compatibility` combines the version, the protocol number and the results of a trial fight on every stage that every copy of the game runs for itself. Players only meet if all three are the same, so changing the numbers of a move or a stage already keeps old and new copies apart. Raise `Protocol` by hand when packets or lobby messages change.

## Where things are

| To change | Look in |
|---|---|
| A move's timing, damage or reach | `src/Bts.Sim/Content/*-moves.json` |
| What kinds of moves are possible | `src/Bts.Sim/Moves.cs`, `src/Bts.Sim/Combat.cs`, `src/Bts.Sim/Shots.cs`, `src/Bts.Sim/Grabs.cs` |
| Running, jumping, ledges, dodging | `src/Bts.Sim/Movement.cs`, `src/Bts.Sim/MovementRules.cs` |
| Tumbling, teching, lying down, getting up | `src/Bts.Sim/Knockdown.cs` |
| Stages | `src/Bts.Sim/Stage.cs` for platforms and boundaries, `game/StagePictures.cs` for how they look |
| Lives, time, the countdown at the start and who wins | `src/Bts.Sim/MatchRules.cs`, `src/Bts.Sim/Standings.cs` |
| Keys and buttons | `game/LocalInput.cs`, `game/project.godot` |
| Keyboard or controller, and what its buttons are called | `game/InputDevices.cs`, `game/PadNames.cs`, `game/ControlHints.cs` |
| Switching between screens | `game/Main.cs` |
| Settings | `game/SettingsScreen.cs`, `game/GameWindow.cs` for the window, `game/InputDevices.cs` for the input, `game/Sounds.cs` for the volume, `game/Music.cs` for the music |
| How to play and move sets | `game/HowToPlayScreen.cs`, `game/FighterGuide.cs`. Damage on that page comes from the move data |
| The match on screen | `game/MatchScreen.cs`, `game/BoxArena.cs` |
| Names over the fighters | `game/BoxArena.cs`, `game/NameRows.cs` |
| How far the camera looks, and the bubbles for fighters beyond that | `game/ArenaCamera.cs`, `game/ViewLimits.cs`, `game/FighterBubbles.cs`, `game/BubbleLayout.cs` |
| Which sound plays when | `game/MatchSounds.cs`, and `AnnounceStart` in `game/MatchScreen.cs` for the countdown at the start |
| Bots | `game/BotInput.cs`, and `game/PerfectBot.cs` for 20XX |
| The lobby | `src/Bts.Lobby/LobbyRoom.cs`, `game/LobbyScreen.cs` |
| Choosing a fighter for Practice, and choosing a stage | `game/SelectScreen.cs`, `game/StageSelect.cs` |
| The hand and the token on those screens | `game/Hand.cs` for input and looks, `game/HandToken.cs` and `game/HandInput.cs` for the rules |
| Typing a join code | `game/MenuScreen.cs`, and `game/CodePad.cs` with a controller |
| Steam | `game/steam/SteamLobbyService.cs`, and `game/steam/SteamHelper.cs` for starting the helper |
| What the game and the helper tell each other | `src/Bts.Lobby/HelperMessages.cs`, `src/Bts.Lobby/HelperLobbyService.cs`, `src/Bts.Lobby/HelperLoop.cs` |

The reasons behind these choices are in the [foundation design](superpowers/specs/2026-12-31-game-foundation-design.md). It is the original plan, so where it differs from the code, the code is right.
