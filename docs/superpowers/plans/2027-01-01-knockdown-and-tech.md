# Knockdown, Teching and L-cancelling Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Strong hits knock people down unless they tech, and shield before landing halves an air attack's landing delay.

**Architecture:** Seven new values of `Motion` and a few fields on `BoxFighter`, with the rules in a new file `src/Bts.Sim/Knockdown.cs` that `Movement` calls. Pictures, sounds, bots and guides read the new state as they do today.

**Tech Stack:** C# on .NET 8, xUnit, Godot 4.7.2 .NET, Blender through `tools/render_sprites.py`.

**Spec:** `docs/superpowers/specs/2027-01-01-knockdown-and-tech-design.md`. Every number is there.

## Global Constraints

- In `Bts.Sim`: no `float`, `double`, `decimal`, `DateTime`, `Dictionary` or `HashSet`. Left and right are exact mirrors.
- Every new `BoxFighter` field goes into `MatchState.Checksum()` and is reset in `MatchState.PlaceAtSpawn`.
- New `Motion`, `MoveId` and `MatchEventKind` values go at the end of their enums.
- Rules hold for every fighter. No check for a particular `FighterKind`.
- Scripted runs of the game use the scratch `APPDATA`, never the owner's settings.
- The stage `.import` files that were already changed in the working copy stay out of every commit.
- Docs change in the same commit as what they describe. `python tools/check_docs.py` passes before each commit.

## Review Focus

1. Shield pressed during an air attack that ends before landing: no surprise air dodge. Task 1.
2. Knocked down at the very edge of a platform: they stay on it, and rolls stop at the edge. Task 3.
3. Losing a life or being grabbed while tumbling: nothing of the tumble is left afterwards. Task 2.
4. Several opponents hitting someone who lies down: it ends with a launch, never an endless hold. Task 3.
5. Shield already held from before the hit: that is not a new press, so no tech. Task 2.

---

### Task 1: L-cancelling

**Files:** Modify `src/Bts.Sim/{BoxFighter,MatchState,Movement,MovementRules}.cs`. Test: `tests/Bts.Sim.Tests/KnockdownTests.cs` (new).

**Interfaces:**
- Produces on `BoxFighter`: `int ShieldAge` (ticks since the latest new press of shield, capped at 60, starts at 60), `int CancelTick` (`BoxRules.Never` at first).
- Produces in `MovementRules`: `CancelWindow = 7`.

- [ ] **Step 1: Write the failing tests.** John, from a forward air (landing delay 10) just above the floor:
  - `ShieldJustBeforeLandingHalvesTheDelay`: press 7 ticks before landing gives `LandingLag == 5` and `CancelTick == LandTick`.
  - `ShieldTooEarlyDoesNothing`: press 8 ticks before gives `LandingLag == 10` and `CancelTick == BoxRules.Never`.
  - `HoldingShieldFromBeforeDoesNothing`: held for 30 ticks gives `LandingLag == 10`.
  - `SpecialsCannotBeCancelled`: John's up special (landing delay 20) keeps 20.
  - `ShieldDuringAnAirAttackNeverBecomesAnAirDodge`: press 2 ticks before a neutral air ends high up; `Motion` never becomes `AirDodge`.
- [ ] **Step 2: Run** `dotnet test tests/Bts.Sim.Tests --filter KnockdownTests`. Expected: does not compile, `ShieldAge` is missing.
- [ ] **Step 3: Implement.** Count `ShieldAge` in `Movement.ReadInput`, so that it also runs while frozen. Halve in `TryLand` where `LandingLag` is set, for air attacks only (`NeutralAir` to `DownAir`), and clear `ShieldBuffer`. In `ControlInAir`, clear `ShieldBuffer` while `AttackTicks > 0`.
- [ ] **Step 4: Run** the same command. Expected: PASS. Then all of `Bts.Sim.Tests` except `PerfectBotTests`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: halve the landing delay of an air attack with a well-timed shield`.

### Task 2: Tumbling and teching

**Files:** Create `src/Bts.Sim/Knockdown.cs`. Modify `src/Bts.Sim/{BoxFighter,BoxRules,Combat,MatchState,Movement,Simulation}.cs`, `game/FighterAnimation.cs`. Test: `KnockdownTests.cs`.

**Interfaces:**
- Consumes: `ShieldAge`.
- Produces: `Motion.Tumble`, `Motion.Down`, `Motion.Tech`, `Motion.TechRoll`; fields `int TechTicks` (what is left of the window), `int TechLockout`, `int TechTick`, `int DownTick`, `sbyte RollSide`.
- Produces: `public static class Knockdown` with constants `TumblePower = 14`, `TechWindow = 20`, `TechLockoutTicks = 40` and the durations, safe times and distances of the spec, plus
  `internal static void Land(ref BoxFighter fighter, int tick)`, `internal static void Control(ref BoxFighter fighter, int x, int y, int tick)` and `public static bool IsSafe(in BoxFighter fighter)`.

- [ ] **Step 1: Write the failing tests:**
  - `AStrongLaunchTumblesUntilTheyAct`: launch speed 14 gives `Motion.Tumble`, still so 5 ticks after the stun ends; 13 gives `Motion.Air`.
  - `JumpAttackSpecialOrAFlickEndsTheTumble` (theory): `Motion` is no longer `Tumble` on the next tick.
  - `ShieldDoesNotAirDodgeWhileTumbling`: `Motion` stays `Tumble`.
  - `ShieldBeforeLandingTechs`: press 20 ticks before landing gives `Motion.Tech`, `HitstunTicks == 0`, and `Stand` 26 ticks later.
  - `PressingTooEarlyOrTwiceMissesTheTech` (theory): 21 before; 30 and 10 before. Both give `Motion.Down`.
  - `HoldingShieldSinceBeforeTheHitIsNoTech`: `Motion.Down`.
  - `TheStickTurnsATechIntoARoll` (theory, left and right): `Motion.TechRoll`, ending exactly 150 units to that side.
  - `NothingHitsATechUntilItsSafeTimeEnds`: a jab misses at tick 20 and hits at tick 21.
  - `LosingALifeOrBeingGrabbedEndsTheTumble`: after each, `TechTicks`, `TechLockout` and `HitstunTicks` are 0 and `Motion` is `Return` or `Held`.
- [ ] **Step 2: Run** the filter. Expected: does not compile, `Motion.Tumble` is missing.
- [ ] **Step 3: Implement.** `Combat.Stun` sets `Tumble` when `HitPower >= TumblePower`. `Movement.TryLand` calls `Knockdown.Land` for a tumbling fighter and then returns; it sets `TechTick` or `DownTick` instead of `LandTick`. `TryGrabLedge` accepts `Tumble`. `IsInvulnerable` asks `Knockdown.IsSafe`. `FighterAnimation` takes `TumblePower` from here and shows "tumble" for `Tumble`; `Down`, `Tech` and `TechRoll` borrow "crouch", "spotDodge" and "dodgeRoll" until Task 4. `Down` only waits in this task and ends in `Stand` after 86 ticks.
- [ ] **Step 4: Run** the filter, then all of `Bts.Sim.Tests` except `PerfectBotTests`. Expected: PASS. Older tests that expect to stand after a strong launch get a launch below 14 or expect `Down`, whichever keeps what they are about.
- [ ] **Step 5: Commit** `feat: make strong hits tumble, and let shield tech the landing`.

### Task 3: Lying down and getting up

**Files:** Modify `src/Bts.Sim/{Knockdown,Combat,Grabs,Movement,BoxFighter,MatchState}.cs`, `game/FighterAnimation.cs`. Test: `KnockdownTests.cs`.

**Interfaces:**
- Produces: `Motion.GetUp`, `Motion.GetUpRoll`; field `bool MustGetUp`; `Knockdown.LyingHeight(FighterKind kind)`, two thirds of `Body.CrouchHeight`, used by `Movement.HeightOf` for `Down`.

- [ ] **Step 1: Write the failing tests:**
  - `NothingWorksBeforeTheThudIsOver`: every input at ticks 1 to 25 leaves `Motion.Down`.
  - `TheInputChoosesHowToGetUp` (theory): up, jump and shield give `GetUp`; left and right give `GetUpRoll`, ending exactly 130 units to that side.
  - `TheyGetUpByThemselvesAfterAWhile`: `GetUp` at tick 86 without input.
  - `GettingUpIsSafeOnlyAtFirst` (theory): `GetUp` to tick 22, `GetUpRoll` to tick 20.
  - `NobodyCanGrabSomeoneLyingDown`, and `ASpotAboveThemMisses`: a hit area from y 30 up misses John.
  - `AWeakHitForcesThemUpOnce`: a 3-damage hit keeps `Down` and sets `MustGetUp`; with the stick held left they still `GetUp` after 13 ticks; a second weak hit before that launches them.
  - `AStrongHitLaunchesThemFromTheFloor`: 7 damage gives `Grounded == false`.
  - `TheyStayOnThePlatformTheyFellOn`: knocked down 2 units from the edge with sideways speed, and rolling outwards from there, both end on the edge with `Grounded`.
- [ ] **Step 2: Run** the filter. Expected: does not compile, `Motion.GetUp` is missing.
- [ ] **Step 3: Implement.** The choice goes in `Knockdown.Control`. The weak hit is decided in `Combat.ResolveHits` before `Launch`. `StayOnSurface` stops all the new grounded motions at the edge. `GetUp` and `GetUpRoll` borrow "land" and "dodgeRoll" until Task 4.
- [ ] **Step 4: Run** the filter, `Bts.Sim.Tests` except `PerfectBotTests`, and all of `Bts.Rollback.Tests`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: let fighters who are knocked down choose how to get up`.

### Task 4: Get-up attack and the animations

They belong together: a move without rendered pictures fails `AttacksWereRenderedWithTheTimingOfTheMoves`.

**Files:** Modify `src/Bts.Sim/{Moves,Knockdown,Movement}.cs`, `src/Bts.Sim/Content/base-moves.json`, `art/fighters/*/animations.py`, `game/FighterAnimation.cs`, `docs/adding-a-fighter.md` if it lists what a fighter needs. Re-render `game/fighters/*`. Test: `KnockdownTests.cs`.

**Interfaces:**
- Produces: `MoveId.GetUpAttack`, `Motion.GetUpAttack`, animations `down`, `getUp`, `getUpRoll`, `getUpAttack`, `tech`, `techRoll`.

Move data, hitting behind first (an angle over 90 launches backwards):

```json
"getUpAttack": {
  "ticks": 50,
  "hits": [
    { "from": 18, "to": 21, "x": -62, "y": 2, "width": 58, "height": 30, "damage": 6, "angle": 135, "knockback": 8, "growth": 4 },
    { "from": 26, "to": 29, "x": 4, "y": 2, "width": 58, "height": 30, "damage": 6, "angle": 45, "knockback": 8, "growth": 4 }
  ]
}
```

- [ ] **Step 1: Write the failing tests:** `AttackSmashOrSpecialGetsUpSwinging` (theory: `Move == MoveId.GetUpAttack`), `TheGetUpAttackHitsBothSides` (one opponent 40 units to each side; both take 6 and fly away from the middle), `TheGetUpAttackIsSafeUntilTick16`, `ItCannotBeUsedAfterAWeakHit`.
- [ ] **Step 2: Run** the filter. Expected: does not compile, `MoveId.GetUpAttack` is missing.
- [ ] **Step 3: Implement the move** and run the filter. Expected: PASS, while `FighterAnimationTests` fails for the missing pictures.
- [ ] **Step 4: Pose the six animations** in `art/fighters/base/animations.py`. `down` starts with a bounce and ends lying still, at a length of 26, and its last picture stays. Lengths of the others are those of the spec. Look at each fighter with `python tools/render_sprites.py <id> --only down getUp getUpRoll getUpAttack tech techRoll --preview build/<id>-down.png` and give a fighter their own version where the shared one looks wrong: Meatball is round, and Moss Guy already has a lying pose.
- [ ] **Step 5: Render all five in full**, in the background. Expected: five new sheets, and no `.import` or `.uid` file missing after the Godot import.
- [ ] **Step 6: Map the new motions** in `FighterAnimation.Choose` and drop the borrowed ones. Run all of `Bts.Sim.Tests` except `PerfectBotTests`. Expected: PASS.
- [ ] **Step 7: Commit** `feat: add the get-up attack and animations for being knocked down`.

### Task 5: Sounds and effects

**Files:** Modify `src/Bts.Rollback/EventFeed.cs`, `game/{MatchSounds,BoxArena}.cs`, `tools/make_sounds.py`, `docs/music-and-sound.md`; generate `game/sounds/thud_*.wav` and `game/sounds/tech_1.wav`. Test: `tests/Bts.Rollback.Tests/EventFeedTests.cs`.

**Interfaces:**
- Consumes: `DownTick`, `TechTick`, `CancelTick`.
- Produces: `MatchEventKind.Down`, `MatchEventKind.Tech`, `MatchEventKind.Cancel`.

- [ ] **Step 1: Add the three events** to the list that `EventFeedTests` expects.
- [ ] **Step 2: Run** `dotnet test tests/Bts.Rollback.Tests --filter EventFeedTests`. Expected: does not compile.
- [ ] **Step 3: Implement.** Down: "thud" and dust on both sides. Tech: "tech" and a ring. Cancel: "tech", 6 dB quieter and a little higher, and a small ring at the feet.
- [ ] **Step 4: Run** the filter. Expected: PASS.
- [ ] **Step 5: Commit** `feat: add sounds and effects for knockdowns, techs and L-cancels`.

### Task 6: Bots

**Files:** Modify `game/PerfectBot.cs`, `game/BotInput.cs`. Test: `tests/Bts.Sim.Tests/PerfectBotTests.cs`.

- [ ] **Step 1: Write the failing test** `TheyNeverMissATechOrACancel`: over the matches of `TwoOfThemPutUpAFight`, no `Motion.Down`, at least one `Motion.Tech` or `TechRoll`, and every air attack that lands with a delay has `CancelTick == LandTick`.
- [ ] **Step 2: Run** `dotnet test tests/Bts.Sim.Tests --filter TheyNeverMissATechOrACancel`. Expected: FAIL.
- [ ] **Step 3: Implement.** In `PerfectBot.At`, so that trials see it too: when the fighter will land within the window, estimated from height and speed over the surface below, add a new press of shield, and keep shield released before that so as not to start the lockout. Count `Tumble` like `Air` in `Recover` and `GetsBack`. In `BotInput`, one landing from a tumble in three gets a press of shield.
- [ ] **Step 4: Run** all of `PerfectBotTests`. Expected: PASS, including `EveryoneIsAMatchForJohn`. If a fighter falls out of balance, report the numbers instead of loosening the test.
- [ ] **Step 5: Commit** `feat: teach the bots to tech and L-cancel`.

### Task 7: Guides, and seeing it in the game

**Files:** Modify `game/HowToPlayScreen.cs`, `README.md`, `packaging/HOW TO PLAY.txt`.

- [ ] **Step 1: Add a "Knockdown & Tech" panel** to `Basics`, and mention the L-cancel in "Tilts & Aerials". Seven panels have to fit the stack: shorten texts rather than shrink the font. Add a tech line to the controls in the README and the packaged guide, and move this to "Done" in the roadmap.
- [ ] **Step 2: Build the game** and film a scripted practice match with a knockdown, each way of getting up, a tech, a tech roll and an L-cancel, for John and Meatball. Film the How to play page. Expected: nothing overlaps, and nobody hovers or sinks into the floor.
- [ ] **Step 3: Run every test** and `python tools/check_docs.py`. Expected: all pass.
- [ ] **Step 4: Commit** `docs: explain knockdowns, teching and L-cancelling`.
- [ ] **Step 5: Open the game for the owner** to judge the timing.

After Task 7, one review of the whole branch, before it is merged.
