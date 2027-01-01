# Stage 1: Online Test Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Eight plain boxes that move, jump and hit each other over Steam, proving rollback online play before any real characters exist.

**Architecture:** A deterministic C# simulation with no Godot dependency, a rollback session on top of it, and a swappable byte transport (in-memory for tests, Steam for play). A small Godot project reads the simulation state and draws it.

**Tech Stack:** Godot 4.7.2 .NET build, C# targeting `net8.0`, .NET SDK 10, xUnit, Steamworks.NET.

**Spec:** `docs/superpowers/specs/2026-12-31-game-foundation-design.md`

**Scope:** Build-order stage 1 only. Stages 2 to 6 each get their own plan, written after the previous stage so it can use what we learned.

**Add-on decision:** Klotho was the strongest existing option (plain C# core, peer-to-peer rollback). It calls 2 to 4 players its best fit, and its public pages mention neither a Steam transport nor agreed mid-match drop-out. We write our own session layer, as the spec defaults to.

## Global Constraints

- `Bts.Sim` and `Bts.Rollback` never reference Godot or Steam.
- 60 ticks per second. In `Bts.Sim`: no `float`, `double`, `decimal`, wall-clock time, engine physics, or `Dictionary`/`HashSet` iteration.
- Player count is 1 to 8. Never assume 4.
- Input delay 2 ticks, maximum prediction 8 ticks, both configurable.
- Presentation reads simulation state and never changes it.
- Steam test app ID is 480. Do not buy an app ID.
- Fixed-point type `Fix` is a `long` with 16 fractional bits. Simulation Y points up; Godot drawing flips it.
- All projects target `net8.0` with `<RollForward>Major</RollForward>`, nullable enabled, warnings as errors.
- Commits are local. Do not create a remote or push.

## Review Focus

1. A player's game freezes for 2 seconds (dragging the window does this on Windows): the others pause, then everyone continues in sync. Task 5.
2. One player loads 8 seconds slower than the rest: the match waits for them. Task 5.
3. A player with a broken connection is dropped while their own game still runs: they see a lost-connection message, not a ghost match. Task 6.
4. Damaged packets, or packets left over from the last match: ignored, with no crash. Tasks 3 and 4.
5. A join code typed in lowercase or pasted with spaces: works. Task 9.

## File Map

```
BlanketTimeSmash.sln, Directory.Build.props, .gitignore, .gitattributes
src/Bts.Sim/        Fix.cs  FixVec2.cs  InputFrame.cs  BoxFighter.cs  MatchState.cs  Simulation.cs  BoxRules.cs
src/Bts.Rollback/   ITransport.cs  LoopbackNetwork.cs  Packets.cs  SessionConfig.cs
                    RollbackSession.cs  TimeSync.cs  DesyncDetector.cs  DropCoordinator.cs
src/Bts.Lobby/      JoinCode.cs  StartMessage.cs  BuildInfo.cs
tests/Bts.Sim.Tests/  tests/Bts.Rollback.Tests/  tests/Bts.Lobby.Tests/
tools/Bts.Bench/    Program.cs
game/               project.godot  Bts.Game.csproj  Main.tscn  Main.cs  BoxArena.cs  LocalInput.cs
                    DebugOverlay.cs  steam/SteamService.cs  steam/SteamLobby.cs  steam/SteamTransport.cs
                    branding/logo.png  branding/splash.png  branding/icon.png  branding/icon.ico
                    branding/ink-dab.png  branding/ink-dab-orange.png  branding/ink-stroke.png
                    branding/Bevan-Regular.ttf  branding/Bevan-OFL.txt
```

---

### Task 1: Tools, repository and fixed-point maths

**Files:** Create the root files, `src/Bts.Sim/{Fix,FixVec2,InputFrame}.cs`; test `tests/Bts.Sim.Tests/FixTests.cs`.

**Interfaces — Produces:**
- `readonly struct Fix { long Raw; static Fix FromInt(int); static Fix FromRaw(long); static Fix Ratio(int num, int den); int ToIntFloor(); }` with `+ - * /`, unary `-`, comparisons, `Fix.Abs/Min/Max/Clamp`
- `readonly record struct FixVec2(Fix X, Fix Y)` with `+` and `-`
- `[Flags] enum Buttons : ushort { None=0, Jump=1, Attack=2, Gone=0x8000 }`
- `readonly record struct InputFrame(sbyte StickX, sbyte StickY, Buttons Buttons)`; stick range -100 to 100; `static InputFrame Neutral`

- [ ] **Step 1: Install tools**

```powershell
winget install --id Microsoft.DotNet.SDK.10 -e
winget install --id GodotEngine.GodotEngine.Mono -e --version 4.7.2
```

Open a new shell. `dotnet --list-sdks` shows a `10.` line; the Godot .NET console executable's `--version` contains `4.7.2` and `mono`. If winget lacks that exact version, stop and tell the owner. Leave the existing standard Godot installed.

- [ ] **Step 2: Create the repository and solution**

`git init -b main`. Create the solution with `dotnet new sln --format sln`, plus `Bts.Sim` and `Bts.Sim.Tests` (xUnit). `.gitignore` covers `bin/ obj/ .godot/ build/ *.user`; `.gitattributes` marks images as binary. Commit the existing `docs/` and both logos first as `docs: add design, plan and logos`.

- [ ] **Step 3: Write failing tests**

```csharp
[Fact] public void MultipliesFractions() => Assert.Equal(Fix.Ratio(3, 4), Fix.Ratio(3, 2) * Fix.Ratio(1, 2));
[Fact] public void DividesNegatives() => Assert.Equal(Fix.Ratio(-5, 2), Fix.FromInt(-5) / Fix.FromInt(2));
[Fact] public void FloorsNegatives() => Assert.Equal(-2, Fix.Ratio(-3, 2).ToIntFloor());
[Fact] public void LargeStageValuesDoNotOverflow() =>
    Assert.Equal(Fix.FromInt(25_000_000), Fix.FromInt(5000) * Fix.FromInt(5000));
```

- [ ] **Step 4:** Run `dotnet test`. Expected: compile failure, `Fix` not defined.
- [ ] **Step 5:** Implement the three types. Multiplication is `(a.Raw * b.Raw) >> 16`; division is `(a.Raw << 16) / b.Raw`.
- [ ] **Step 6:** Run `dotnet test`. Expected: 4 passed.
- [ ] **Step 7:** Commit `feat: add fixed-point maths and input types`.

---

### Task 2: Box fighting simulation

**Files:** Create `src/Bts.Sim/{BoxRules,BoxFighter,MatchState,Simulation}.cs`; test `tests/Bts.Sim.Tests/SimulationTests.cs`.

**Interfaces — Produces:**
- `struct BoxFighter { FixVec2 Pos, Vel; sbyte Facing; bool Active, Grounded, JumpHeld, AttackHeld; int AttackTicks, HitstunTicks, Damage, Falls; byte HitMask; }`; `Pos` is the centre of the feet
- `sealed class MatchState { int Tick; uint Rng; int PlayerCount; BoxFighter[] Fighters /* length 8 */; static MatchState Create(int playerCount, uint seed); void CopyFrom(MatchState); ulong Checksum(); }`
- `static class Simulation { static void Step(MatchState state, ReadOnlySpan<InputFrame> inputs); }`

**`BoxRules` values** (units, units per tick):

| Rule | Value | Rule | Value |
|---|---|---|---|
| Box | 40 wide, 60 tall | Attack | 12 ticks, active on ticks 3 to 8 |
| Floor | y = 0, x from -400 to 400 | Attack reach | 50 in front of box, 40 tall, centred |
| Run speed | 6 | Damage | 10 per hit |
| Jump speed | 14 | Knockback X | 6 + damage / 10, away from attacker |
| Gravity | 0.75 | Knockback Y | 8 + damage / 20 |
| Maximum fall | 14 | Hitstun | 15 ticks |
| Boundary | x beyond ±900, y below -500 or above 900 | Spawns | evenly spaced from x -300 to 300 at y 0 |

Rules: jump and attack trigger on a new press only. Boxes do not block each other. One attack hits each opponent at most once (`HitMask`). Knockback uses damage after the hit. Resolve all hits against positions from after movement, then apply them together, so player order never decides a trade. Crossing the boundary adds one to `Falls`, resets damage and velocity, and returns the box to its spawn. `Gone` sets `Active` false permanently.

- [ ] **Step 1: Write failing tests**

Use a helper `Run(state, ticks, params InputFrame[] inputs)` that holds the inputs.

```csharp
[Fact] public void StickMovesBox()             // 10 ticks right: X rises by exactly 60
[Fact] public void HeldJumpOnlyJumpsOnce()     // hold jump 120 ticks: airborne once, then grounded at y 0
[Fact] public void AttackHitsOncePerSwing()    // two boxes 60 apart, one swing: target Damage == 10
[Fact] public void HigherDamageLaunchesFurther() // target Damage 100 vs 0: greater |Vel.X|
[Fact] public void SimultaneousAttacksTrade()  // both facing, same tick: both Damage == 10
[Fact] public void CrossingBoundaryRespawns()  // place at x 901: Falls == 1, Damage == 0, Pos == spawn
[Fact] public void GonePlayerIsRemovedForGood()// Gone one tick, then right for 10: Active false, Pos unchanged
[Theory, InlineData(1), InlineData(4), InlineData(8)]
public void SameInputsGiveSameChecksum(int players) // 3600 random ticks twice, equal at every tick
[Fact] public void CopyRestoresExactly()       // copy, run 30, restore, rerun: same checksum
[Fact] public void ChecksumSeesEveryField()    // change each BoxFighter field in turn: checksum differs
```

The comments are the required assertions. The random inputs use `new Random(1234)` in the test project only.

- [ ] **Step 2:** Run `dotnet test`. Expected: compile failure.
- [ ] **Step 3:** Implement. `Checksum` is 64-bit FNV-1a over every field explicitly. `CopyFrom` allocates nothing.
- [ ] **Step 4:** Add a test that reads `src/Bts.Sim/*.cs` and fails on the words `float`, `double`, `decimal`, `DateTime`, `Dictionary` or `HashSet`.
- [ ] **Step 5:** Run `dotnet test`. Expected: all pass.
- [ ] **Step 6:** Commit `feat: add deterministic box simulation`.

---

### Task 3: Packets and a fake bad network

**Files:** Create `src/Bts.Rollback/{ITransport,LoopbackNetwork,Packets}.cs`; test `tests/Bts.Rollback.Tests/{LoopbackTests,PacketTests}.cs`.

**Interfaces — Produces:**
- `interface ITransport { void Send(int peer, ReadOnlySpan<byte> data, bool reliable); bool TryReceive(out int peer, out byte[] data); }`; peers are player indexes
- `sealed class LoopbackNetwork(int peers, int seed) { int OneWayMs, JitterMs, LossPercent; long NowMs; ITransport For(int peer); void Advance(int ms); void Cut(int peer); void CutLink(int a, int b); }`
- `record InputPacket(uint MatchId, int SenderTick, int AckTick, sbyte TickAdvantage, byte DropEpoch, int ChecksumTick, ulong Checksum, int FirstTick, InputFrame[] Inputs)`; `AckTick` is the last unbroken tick received from the recipient; `ChecksumTick` is -1 for none
- `record DropRequest(uint MatchId, byte Target)`, `DropPrepare(uint MatchId, byte Target)`, `DropAck(uint MatchId, byte Target, int LastTick)`, `DropCommit(uint MatchId, byte Target, int DropTick)`, `Leave(uint MatchId)`
- `static class Packets { static byte[] Write(object packet); static bool TryRead(ReadOnlySpan<byte> data, out object packet); }`

- [ ] **Step 1: Write failing tests**

```csharp
[Fact] public void DeliversAfterDelay()          // OneWayMs 50: nothing at 49, delivered at 50
[Fact] public void LosesOnlyUnreliablePackets()  // LossPercent 100: reliable arrives, unreliable does not
[Fact] public void SameSeedSameDelivery()        // 1000 sends with jitter and loss: identical order
[Fact] public void CutPeerSendsAndReceivesNothing()
[Fact] public void EveryPacketTypeRoundTrips()
[Fact] public void RejectsTruncatedPackets()     // every shorter prefix of each packet: TryRead false
[Fact] public void RandomBytesNeverThrow()       // 100,000 random buffers of 0 to 300 bytes
```

- [ ] **Step 2:** Run the tests. Expected: compile failure.
- [ ] **Step 3:** Implement. One type byte, then little-endian fields. At most 64 inputs per packet; reject larger counts, negative first ticks and trailing bytes. Reliable loopback messages arrive in order.
- [ ] **Step 4:** Run the tests. Expected: all pass.
- [ ] **Step 5:** Commit `feat: add packets and simulated network`.

---

### Task 4: Rollback session

**Files:** Create `src/Bts.Rollback/{SessionConfig,RollbackSession}.cs`; test `tests/Bts.Rollback.Tests/{SessionHarness,RollbackTests}.cs`.

**Interfaces — Produces:**
- `record SessionConfig(int PlayerCount, int LocalPlayer, uint MatchId, uint Seed) { int InputDelay=2; int MaxPrediction=8; int TimeoutMs=3000; int StartGraceMs=15000; }`
- `enum StepResult { Advanced, Waiting, Ended }`
- `enum EndReason { None, Desync, LostConnection }`
- `sealed class RollbackSession(SessionConfig, ITransport) { StepResult Update(InputFrame local, long nowMs); MatchState Current; int ConfirmedTick; int LastRollbackTicks; EndReason EndReason; }`
- Test-only `SessionHarness(int players, int oneWayMs, int jitterMs, int loss, int seed)` owning a network and sessions: `RunMs(int ms)`, `Pause(int peer)`, `Resume(int peer)`, `ConfirmedChecksum(int peer, int tick)`. It drives each session every 16 or 17 ms, averaging 60 per second, with seeded random inputs. The session exposes confirmed checksums to it through `InternalsVisibleTo`.

**Behaviour each `Update` follows, in order:**
1. Read all packets. Ignore a wrong `MatchId`, unknown sender, or input ticks already received.
2. If a received input differs from the one predicted, restore the state from before the earliest wrong tick and re-run to the present.
3. Update `ConfirmedTick`: the last tick for which every active player's input is known.
4. If `Current.Tick - ConfirmedTick > MaxPrediction`, return `Waiting`.
5. Otherwise schedule the local input for `Current.Tick + InputDelay`, save the state, and step once.
6. In every case, send each peer all inputs they have not acknowledged.

Ticks before `InputDelay` are neutral for everyone. Missing inputs repeat the last known one. State and input history are 64-tick rings with no allocation while running.

- [ ] **Step 1: Write failing tests**

```csharp
[Fact] public void PerfectNetworkStaysInSync()       // 2 players, 0 ms, 10 s: equal confirmed checksums
[Theory, InlineData(2), InlineData(4), InlineData(8)]
public void BadNetworkStaysInSync(int players)        // 50 ms one way, 10 jitter, 2% loss, 60 s: equal
[Fact] public void WrongPredictionRollsBack()        // 50 ms: LastRollbackTicks > 0 at least once
[Fact] public void MatchesPlainSimulation()          // confirmed state equals Simulation.Step on the same inputs
[Fact] public void WaitsAtPredictionLimit()          // cut link: never more than 8 ticks past ConfirmedTick
[Fact] public void IgnoresPacketsFromAnotherMatch()  // inject InputPacket with other MatchId: checksum unaffected
```

- [ ] **Step 2:** Run the tests. Expected: compile failure.
- [ ] **Step 3:** Implement the behaviour above.
- [ ] **Step 4:** Run the tests. Expected: all pass.
- [ ] **Step 5:** Commit `feat: add rollback session`.

---

### Task 5: Pace matching, freezes and mismatch detection

**Files:** Create `src/Bts.Rollback/{TimeSync,DesyncDetector}.cs`; modify `RollbackSession.cs`; test `tests/Bts.Rollback.Tests/{TimeSyncTests,DesyncTests}.cs`.

**Interfaces — Produces:**
- `sealed class TimeSync { void Record(int peer, int localTick, int remoteTick, sbyte remoteAdvantage); bool ShouldSkip(int localTick); }`. Lead over a peer is `(localAdvantage - remoteAdvantage) / 2`, where `localAdvantage = localTick - remoteTick`. Skip one tick when the largest lead is at least 2, no more than once per 10 ticks.
- `sealed class DesyncDetector { void RecordLocal(int tick, ulong sum, byte epoch); bool RecordRemote(int tick, ulong sum, byte epoch); void ClearFrom(int tick); }`. Returns true on a mismatch. Sums are compared only when tick and epoch both match, in whichever order they arrive.

Checksums are taken every 30 confirmed ticks. A mismatch ends the session with `EndReason.Desync`.

- [ ] **Step 1: Write failing tests**

```csharp
[Fact] public void FastPlayerSlowsDown()             // one session driven 2% fast for 60 s: lead stays <= 3 ticks
[Fact] public void TwoSecondFreezeRecovers()         // 4 players, pause one 2000 ms, resume: in sync, nobody ended
[Fact] public void WaitsForSlowLoader()              // one session first updates at 8000 ms: all then play in sync
[Fact] public void DetectsAlteredState()             // alter one confirmed Damage: every session ends as Desync within 2 s
[Fact] public void DifferentEpochsAreNotCompared()
```

- [ ] **Step 2:** Run the tests. Expected: failures.
- [ ] **Step 3:** Implement. No timeout applies to a peer until its first packet arrives or `StartGraceMs` passes.
- [ ] **Step 4:** On a mismatch, expose `string DesyncReport` on the session: match ID, tick, both checksums, and every fighter field.
- [ ] **Step 5:** Run the tests. Expected: all pass.
- [ ] **Step 6:** Commit `feat: add pace matching and mismatch detection`.

---

### Task 6: Players dropping out

**Files:** Create `src/Bts.Rollback/DropCoordinator.cs`; modify `RollbackSession.cs`; test `tests/Bts.Rollback.Tests/DropTests.cs`.

**Interfaces — Produces:** `RollbackSession.Leave()`, `RollbackSession.IsActive(int player)`.

**Protocol.** Survivors may have received different final inputs, so they must agree on one tick:
1. The arbiter is the lowest-index active player this PC still hears from, itself included.
2. When a peer is silent for `TimeoutMs`, or sends `Leave`, send `DropRequest` to the arbiter. The arbiter ignores a timeout request for a peer it still hears from, unless the request repeats for another `TimeoutMs`; it then drops the target, because the match cannot continue with that link broken. The arbiter handles one drop at a time and discards any request whose sender or target has already been dropped, so two players blaming each other lose only one of them. When two such requests are ready together, the higher-index target goes. A PC that is not the arbiter in its own view ignores requests.
3. The arbiter sends `DropPrepare`. Each peer stops accepting the target's inputs and replies with `DropAck` and its last unbroken tick.
4. When all other active peers have replied, the arbiter sends `DropCommit` with `DropTick = lowest LastTick + 1`. A peer that never replies times out and is dropped too.
5. On commit, everyone replaces the target's inputs from `DropTick` onward with `Gone`, rolls back to it, clears checksums from it, and increments `DropEpoch`.
6. A player who receives a commit naming themself ends with `LostConnection`. So does a player in a match of 3 or more who loses every peer at once. In a 2-player match the survivor stays active.

Only accept drop messages from the current arbiter. All are sent reliably. This does not cover the arbiter failing partway through sending commits; mismatch detection ends that match cleanly.

- [ ] **Step 1: Write failing tests**

```csharp
[Theory, InlineData(0), InlineData(3)]                // 0 is the host and arbiter
public void MatchContinuesAfterDrop(int dropped)       // 4 players, 50 ms, 2% loss: survivors in sync 30 s later
[Fact] public void TwoPlayersDropTogether()            // 8 players, cut 0 and 5: six survivors in sync
[Fact] public void LeaveDropsWithoutTimeout()          // Leave(): inactive for everyone within 500 ms
[Fact] public void DroppedPlayerIsTold()               // cut one of 4: its own session ends as LostConnection
[Fact] public void OneBrokenLinkDropsOnePlayer()       // CutLink(1, 2) of 4: exactly one dropped, three in sync
[Fact] public void SurvivorOfTwoStaysInMatch()
```

- [ ] **Step 2:** Run the tests. Expected: failures.
- [ ] **Step 3:** Implement the protocol.
- [ ] **Step 4:** Run the tests. Expected: all pass, including Tasks 4 and 5.
- [ ] **Step 5:** Commit `feat: agree on dropped players`.

---

### Task 7: Long run and speed check

**Files:** Create `tests/Bts.Rollback.Tests/SoakTests.cs`, `tools/Bts.Bench/{Bts.Bench.csproj,Program.cs}`.

- [ ] **Step 1:** Add `EightPlayersTenMinutes`, marked `[Trait("Category","Soak")]`: 8 players, 50 ms one way, 10 ms jitter, 2% loss, 600,000 ms of simulated time. Assert equal checksums at every compared tick, nobody ended, and at least 34,000 confirmed ticks.
- [ ] **Step 2:** Run `dotnet test -c Release --filter Category=Soak`. Expected: pass. Fix any failure at its cause; do not loosen the numbers.
- [ ] **Step 3:** Write the benchmark: 8 fighters, restore one state, then save and step 8 ticks, repeated 10,000 times after warm-up. Print the median, 99th percentile and bytes allocated per repeat. Exit 1 if the 99th percentile is over 2 ms or anything is allocated. The 2 ms limit leaves room for real fighters, which will cost more than boxes.
- [ ] **Step 4:** Run `dotnet run -c Release --project tools/Bts.Bench`. Expected: exit 0.
- [ ] **Step 5:** Commit `test: add ten-minute soak and rollback benchmark`.

---

### Task 8: See and play it offline

**Files:** Create `game/{project.godot,Bts.Game.csproj,Main.tscn,Main.cs,BoxArena.cs,LocalInput.cs,DebugOverlay.cs}` and `game/branding/*`.

**Interfaces — Produces:**
- `BoxArena : Node2D { void Show(MatchState state, IReadOnlyList<string> names); }`
- `LocalInput { InputFrame Read(); }`
- `Main.StartMatch(SessionConfig config, ITransport transport, IReadOnlyList<string> names)`

- [ ] **Step 1:** Create the project with `Godot.NET.Sdk/4.7.2`, assembly name `Bts.Game`, and `dotnet/project/solution_directory="../"`. Physics runs at 60 ticks; window is 1280 x 720 and resizable; title is `Blanket Time Smash`. Add the project to the solution.
- [ ] **Step 2: Add the branding.** Copy `assets/branding/blanket-time-smash-logo.png` to `logo.png`, `assets/branding/blanket-time-smash-logo-dark.png` to `splash.png` and `ink-dab.png`, `ink-dab-orange.png` and `ink-stroke.png` from `docs/superpowers/mockups/art/` under the same names. Ask the owner before downloading the Bevan font and its licence from Google Fonts; until then use the default font. Make `icon.png` (256 x 256, transparent) from the figure and clock in `assets/branding/source/bt-logo-no-bg.png`, roughly x 175 to 850 and y 30 to 590, centred without stretching or lettering. Make `icon.ico` with 16, 32, 48 and 256 sizes. Set the splash background to `#101416` and show the whole splash image without stretching. Look at the icon at 32 pixels before accepting it.
- [ ] **Step 3: Build the menu.** Match `docs/superpowers/mockups/screens/s1menu.png`; open `docs/superpowers/mockups/index.html#s1menu` in a browser to see it move. Positions are for 1280 x 720 and scale with the window.
  - Background: diagonal gradient `#E58036`, `#D96A28`, `#C0531B` from top left to bottom right. Near-black `#101416` above a line from (0, 132) to (865, 0), and below a line from (0, 672) to (1280, 632).
  - Title: `logo.png` 827 wide with its top left at (-50, 6). The ink runs off the left edge on purpose.
  - Items: `Host`, `Join` with a code box, `Offline test` and `Quit`, stacked from (800, 190), tilted 3 degrees upward to the right, Bevan at 54 px in `#101416`. The code box is `#F3ECD8`.
  - The selected item turns white on `ink-dab.png`. Mouse, arrow keys and controller all move the selection; Enter or the bottom face button activates it.
  - Host and Join are faded and skipped by the selection until Task 9, so `Offline test` starts selected.
- [ ] **Step 4: Implement input.** Keyboard: A/D or arrows move, Space jumps, J attacks. Controller: left stick with a 20% dead zone, bottom face button jumps, left face button attacks. No input is read while the window is unfocused.
- [ ] **Step 5: Implement the offline test.** The local player plus 7 bots with seeded random inputs, each with its own `RollbackSession` on a `LoopbackNetwork` at 50 ms, 10 ms jitter and 2% loss. Call `Update` from `_PhysicsProcess`.
- [ ] **Step 6: Draw it.** Eight distinct colours, name and damage above each box, the attack area while active, the floor, and a camera showing the whole boundary. F3 toggles the overlay: tick, confirmed tick, rollback ticks, waiting count, checksum status, frame time. If waiting lasts over half a second, show `Waiting for <name>...`. When a session ends, show the reason and a button back to the menu. Esc leaves the match. Match `s1match.png` and `s1end.png` in `docs/superpowers/mockups/screens/` for colours, overlay, key hints and the end message; the waiting message uses white Bevan on `ink-stroke.png`, as in `waiting.png`. The camera still shows the whole boundary, so boxes are smaller than in the mockup.
- [ ] **Step 7: Verify.** `dotnet build` has no warnings. Run the game, play the offline test for 2 minutes, and check that boxes move, jump, hit and respawn, checksums show OK, frame time stays under 16.6 ms, and your own box responds without visible jumping. Compare the menu at 1280 x 720 with `s1menu.png`, and check it at 1920 x 1080. Save a menu and a match screenshot for the owner.
- [ ] **Step 8:** Commit `feat: add playable offline box test`, including both `assets/branding/blanket-time-smash-logo*.png` files and `docs/superpowers/mockups/` if they are not committed yet.

---

### Task 9: Steam lobbies and connections

**Files:** Create `src/Bts.Lobby/{JoinCode,StartMessage,BuildInfo}.cs`, `tests/Bts.Lobby.Tests/LobbyTests.cs`, `game/steam/{SteamService,SteamLobby,SteamTransport}.cs`; modify `game/Main.cs`.

**Interfaces — Produces:**
- `static class JoinCode { static string Create(Random random); static bool TryNormalize(string typed, out string code); }`; 5 characters from `ABCDEFGHJKMNPQRSTUVWXYZ23456789`
- `record StartMessage(uint MatchId, uint Seed, ulong[] PlayerIds) { byte[] Write(); static bool TryRead(ReadOnlySpan<byte>, out StartMessage); }`; array order is player order
- `static class BuildInfo { const string Version = "0.1.0"; }`
- `SteamTransport(ulong[] playerIds, ulong localId) : ITransport`

- [ ] **Step 1: Check the library first.** Add the `Steamworks.NET` NuGet package (2024.8.0 at planning time). Confirm that `SteamNetworkingMessages.SendMessageToUser` exists and whether `steam_api64.dll` is included. Neither was confirmed during planning. If the DLL is missing, take it only from the project's official GitHub release matching the package's SDK version, after asking the owner. If the call is missing, stop and report.
- [ ] **Step 2: Write failing tests**

```csharp
[Theory, InlineData("abcde"), InlineData(" ABCDE "), InlineData("ab cde"), InlineData("AB-CDE")]
public void AcceptsMessyCodes(string typed)            // normalizes to "ABCDE"
[Theory, InlineData(""), InlineData("ABCD"), InlineData("ABCDEF"), InlineData("ABCD0")]
public void RejectsBadCodes(string typed)
[Fact] public void StartMessageRoundTrips()            // 8 players
[Fact] public void StartMessageRejectsBadData()        // truncated, 0 or 9 players, duplicate IDs
```

- [ ] **Step 3:** Run the tests, see them fail, implement `Bts.Lobby`, and run them again. Expected: all pass.
- [ ] **Step 4: Implement `SteamService`.** Initialise with app ID 480, run callbacks each frame, start relay access, shut down on exit. If Steam is unavailable, Host and Join show `Steam isn't running. Open Steam, then try again.` and the offline test still works.
- [ ] **Step 5: Implement `SteamLobby`.** Host creates a public lobby of 8 with data `bts=1`, `bts_ver=<Version>` and `bts_code=<code>`. Join searches worldwide on `bts` and `bts_code`, checks the version, then joins. Show the code with a copy button, player names, and Start for the host (2 to 8 players). Starting closes the lobby to new players and sends `StartMessage` reliably. Messages: `No game found with that code.`, `That game is full.`, `You need the latest version.` Match `s1lobby.png` for the lobby. Show code errors, and the Steam message from Step 4, as the red note beside Host and Join in `steam.png`, so the code can be fixed in place. The larger error screens belong to stage 6.
- [ ] **Step 6: Implement `SteamTransport`.** Channel 0 for match packets, channel 1 for lobby messages. Accept message sessions only from current lobby members. Accept `StartMessage` only from the lobby owner. Map Steam IDs to player indexes and discard anything unknown. Close sessions when the match ends.
- [ ] **Step 7:** Show each player's ping and whether Steam relayed the connection in the F3 overlay. After a match, return to the same lobby so the host can start again.
- [ ] **Step 8: Verify what one PC can.** With Steam running, host and see a code. With Steam closed, see the message. An unknown code shows its error.
- [ ] **Step 9:** Commit `feat: add Steam lobbies and transport`.

---

### Task 10: Package it and play with friends

**Files:** Create `game/export_presets.cfg`, `tools/package.ps1`, `docs/playtest-stage-1.md`.

- [ ] **Step 1:** Add a Windows x64 export including the .NET runtime, the program icon, `steam_api64.dll` and `steam_appid.txt` containing `480`. Export templates must match the 4.7.2 .NET build; ask the owner before downloading them.
- [ ] **Step 2:** `tools/package.ps1` runs the non-soak tests, exports, and writes `build/BlanketTimeSmash-0.1.0.zip`. It stops on the first failure. Extract the zip to a new folder and confirm the offline test runs from there.
- [ ] **Step 3:** Write the playtest sheet: how to unzip and start, the possible Windows warning for unsigned programs, that Steam will show "Spacewar", the controls, and a results table (names, ping, relayed or direct, longest wait, mismatch, comments).
- [ ] **Step 4:** Commit `build: package stage 1 test`.
- [ ] **Step 5: Owner test, 2 or more PCs.** The owner shares the zip and hosts. Pass when a friend on a different home connection joins by code with no router changes, plays 10 minutes with no mismatch, and starts a second match from the same lobby. Also have one player quit mid-match.
- [ ] **Step 6: Owner test, up to 8 PCs.** Repeat with as many friends as are available and record the player count actually reached.
- [ ] **Step 7: Decide.** Record the results in the playtest sheet. If 8 players struggles, try input delay 3 and 4 before asking the owner about a lower cap. If app ID 480 is the problem, ask the owner to choose between a paid ID and a relay server. Stage 2 is planned only after the 2-PC test passes.

---

## Deferred from the spec

- Preventing repeated sounds and effects during re-run ticks: stage 3, when sounds and effects exist.
- Content version checks: stage 4. The program version check covers this stage.
- Steam friend invites, connection quality in the lobby and ready status: stage 6.
