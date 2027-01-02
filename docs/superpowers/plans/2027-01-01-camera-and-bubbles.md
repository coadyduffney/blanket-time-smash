# Camera Limits and Off-Screen Bubbles Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** One player flying off no longer shrinks the fight, and whoever is off the screen shows up in a bubble at its edge.

**Architecture:** The calculations go into three small files in `game` that use no Godot, so that `tests/Bts.Sim.Tests` can compile and test them like `Landing.cs`. `ArenaCamera` and `BoxArena` use them, and a new node draws the bubbles.

**Tech Stack:** C# on .NET 8, xUnit, Godot 4.7.2 .NET (Compatibility renderer).

**Spec:** `docs/superpowers/specs/2027-01-01-camera-and-bubbles-design.md`. Every number is there.

## Global Constraints

- Nothing in `src` changes. The game reads the match state and never changes it.
- The tested files use `System.Numerics.Vector2` and no `Godot` namespace.
- The screen is 1280 x 720. Lengths in units have Y up, and pixels have Y down.
- Scripted runs of the game use the scratch `APPDATA`, never the owner's settings. Temporary film scenes are removed before a commit.
- The stage and sound `.import` files that were already changed in the working copy stay out of every commit.
- Docs change in the same commit as what they describe. `python tools/check_docs.py` passes before each commit.

## Review Focus

1. Eight fighters off the same edge or corner: every bubble is visible and none covers another. Task 2.
2. Someone hovering at the edge of the screen: the bubble does not flicker. Task 2.
3. A fighter who loses a life in the bubble, and comes back: no bubble is left behind, and the new one does not glide in from the old place. Task 3.
4. A fighter on the return platform is in view on every stage. Task 1.
5. Watching after being out, when your own fighter is not active: no error, and nobody's bubble or name is missing. Tasks 3 and 4.

---

### Task 1: Camera limits

**Files:** Create `game/ViewLimits.cs`. Modify `game/ArenaCamera.cs`, `tests/Bts.Sim.Tests/Bts.Sim.Tests.csproj`. Test: `tests/Bts.Sim.Tests/ViewLimitsTests.cs`.

**Interfaces:**
- Produces: `internal readonly record struct ViewLimits(float Side, float Bottom, float Top)` with `static ViewLimits Of(Stage stage)`. `Bottom` is negative.
- Produces: `float HowFarOut(float x, float y, Stage stage)`, 0 at or inside the limits and 1 at or beyond the blast zone, the largest of the three directions.
- Produces on `ArenaCamera`: `Vector2 ToSteadyScreen(Vector2 units)`, which is `ToScreen` without shake.

- [ ] **Step 1: Write the failing tests.**
  - `TheFortHasTheLimitsOfTheDesign`: `Of(Fort) == new ViewLimits(650, -350, 410)`.
  - `EveryStageIsInView`, for every `StageId`: every platform's ends are within `Side`, every platform is at least 150 below `Top`, `ReturnHeight + 80 <= Top`, and each limit is nearer than the blast zone.
  - `HowFarOutGrowsFromTheLimitToTheBlastZone`, on the Fort: x 650 gives 0, x 775 gives 0.5, x -775 gives 0.5, x 900 and 2000 give 1, y 555 gives 0.5, y -425 gives 0.5.
- [ ] **Step 2: Run** `dotnet test tests/Bts.Sim.Tests --filter ViewLimitsTests`. Expected: does not compile, `ViewLimits` is missing.
- [ ] **Step 3: Implement** `ViewLimits`. In `ArenaCamera.Wanted`, clip the grown rectangle to the limits with `Rect2.Intersection`. If someone is so far out that nothing is left, use the whole area of the limits.
- [ ] **Step 4: Run** the tests. Expected: PASS.
- [ ] **Step 5: Measure** 4 matches each of 2, 4 and 8 practice bots on the Fort and The Charging Lot with a temporary scene. Expected: with 8 players on the Fort the lowest 5% of zooms are 0.9 or more (0.74 before), and the medians do not fall.
- [ ] **Step 6: Commit** together with Task 3, because without bubbles this would hide players.

### Task 2: Where bubbles go

**Files:** Create `game/BubbleLayout.cs`. Modify the test project file. Test: `tests/Bts.Sim.Tests/BubbleLayoutTests.cs`.

**Interfaces:**
- Produces: `internal static class BubbleLayout` with `float Largest = 46`, `float Smallest = 30`, `float Gap = 6`, `float ComeBack = 20`.
- Produces: `static bool IsOut(Vector2 middle, bool wasOut)`, for a place on screen in pixels. The screen counts from 0 to 1280 and from 0 to 650, because the panels hide what is lower. Someone who was out is back only `ComeBack` pixels inside.
- Produces: `static float RadiusAt(float howFarOut)`.
- Produces: `static void Place(ReadOnlySpan<Vector2?> middles, int first, Span<Vector2> places)`, where null means no bubble. Places are the centres of bubbles, on the edge of the rectangle from (58, 158) to (1222, 542).

- [ ] **Step 1: Write the failing tests.**
  - `SomeoneAtTheEdgeDoesNotFlicker`: x -1 is out; then x 10 is still out; x 21 is back; x 10 is not out for someone who was in.
  - `TheBubbleIsNearestToTheFighter`: (1500, 300) gives (1222, 300), (640, -200) gives (640, 158), (600, 900) gives (600, 542).
  - `BubblesNeverCoverEachOther`: 8 at (1500, 300), 8 at (1500, -300) in the corner, and 1000 random sets from a fixed seed. Every pair is at least 98 apart, and all are on the edge of the rectangle.
  - `YoursKeepsItsPlace`: with 8 at the same place, `places[first]` is where it would be alone, for every `first`.
  - `BubblesShrinkOnTheWayOut`: 0 gives 46, 0.5 gives 38, 1 gives 30.
- [ ] **Step 2: Run** with `--filter BubbleLayoutTests`. Expected: does not compile.
- [ ] **Step 3: Implement.** Treat the edge of the rectangle as one closed line. Place `first`, then the others in player order, each at the nearest free spot along the line: try offsets 0, +4, -4, +8, -8 and so on, until it is at least `2 * Largest + Gap` from all that are placed.
- [ ] **Step 4: Run** the tests. Expected: PASS.
- [ ] **Step 5: Commit** `feat: work out where bubbles for fighters off the screen go`.

### Task 3: Drawing the bubbles

**Files:** Create `game/FighterBubbles.cs`. Modify `game/BoxArena.cs`, `docs/architecture.md`, `README.md`, `packaging/HOW TO PLAY.txt`.

**Interfaces:**
- Consumes: everything from Tasks 1 and 2, and `BoxArena.DrawFighter`, which gets the canvas, the place of the feet and the zoom as parameters so that arena and bubbles share the flash, stretch and colours.
- Produces: `internal sealed partial class FighterBubbles : Node2D` with `void Show(MatchState state, IReadOnlyList<Seat> seats, ArenaCamera camera, int localPlayer)` and `bool IsShown(int player)`.

- [ ] **Step 1: Implement.** One node per player over the overlay. It draws a dark disc with `ClipChildren = AndDraw`, and a child with `FighterSprites.Material` draws the fighter, 1.35 radii tall and centred. Ring and arrow are drawn by another child that is not clipped. Places glide by 0.35 of the way per tick; a bubble that has just appeared starts in its place. `Active == false` or a new `FallTick` removes it at once. `DrawTag` skips players with a bubble.
- [ ] **Step 2: Build and film** with a temporary scene that sets the positions: one fighter off each edge; all five fighters at the top; 8 off one corner; one on the way to the blast zone, through losing a life and coming back; the local player out and watching. Expected: clipped round pictures, no bubble over another, over the clock, controls or panels, and none left behind.
- [ ] **Step 3: Measure** 600 ticks with 8 bubbles at 1280 x 720. Expected: the average frame takes at most 2 ms longer than without. If not, draw at most the fighter without the disc's clipping and say so in the ledger.
- [ ] **Step 4: Run** all tests except `PerfectBotTests`. Expected: PASS. Update the "match on screen" row in `docs/architecture.md`, explain the bubble in one line in the packaged guide, and the roadmap in the README.
- [ ] **Step 5: Commit** `feat: stop the camera at the edge of the action, and show who is beyond it in a bubble`.

### Task 4: Names that do not cover each other

**Files:** Create `game/NameRows.cs`. Modify `game/BoxArena.cs`, the test project file. Test: `tests/Bts.Sim.Tests/NameRowsTests.cs`.

**Interfaces:**
- Produces: `internal static class NameRows` with `float RowHeight = 18`, `int MostRows = 3` and `static void Choose(ReadOnlySpan<Vector2?> places, ReadOnlySpan<float> widths, int first, Span<int> rows)`. A place is the middle of the baseline, null means no name, and a row is how many heights to move up.

- [ ] **Step 1: Write the failing tests.**
  - `NamesApartStayWhereTheyAre`: places 100 apart with widths of 60 give all zeros.
  - `ANameThatWouldCoverAnotherMovesUp`: two at the same place give rows 0 and 1, and the 0 belongs to `first`, for both values of `first`.
  - `NoNameMovesMoreThanThreeRows`: 8 at the same place have rows from 0 to 3, and `rows[first] == 0`.
  - `SomeoneWithoutANameTakesNoRoom`: with null in between, the others keep row 0.
- [ ] **Step 2: Run** with `--filter NameRowsTests`. Expected: does not compile.
- [ ] **Step 3: Implement**, `first` and then in player order, each in the lowest row in which it covers no name already placed, or row 3 if there is none. In `BoxArena`, use it with more than 4 players, glide between rows by 0.3 per tick, and draw the local player's name last.
- [ ] **Step 4: Run** the tests, then film 8 bots in a crowd. Expected: PASS, and names in the film can be read.
- [ ] **Step 5: Commit** `feat: keep names readable when fighters stand close together`.

### Task 5: The whole thing

- [ ] **Step 1: Run every test** and `python tools/check_docs.py`. Expected: all pass.
- [ ] **Step 2: Film** 8 practice bots on all eight stages for 20 seconds each. Expected: no errors in the log, nothing overlaps, fighters on the return platform are in view.
- [ ] **Step 3: Open the game for the owner** to judge the limits and the size of the bubbles.

After Task 5, one review of the whole branch, before it is merged.
