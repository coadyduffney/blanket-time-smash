# Adding a stage

A stage is a floor and some platforms in the rules, and two drawings. Nothing on it moves. The Bog is a good example to copy.

1. **Layout.** In `src/Bts.Sim/Stage.cs`, add the stage to the end of `StageId` and its numbers to the end of `All`. The order must match. A platform is its middle, its height and half its width, in units; a fighter is 40 units wide. Everyone must be able to reach every platform with single jumps, which are at least 110 units high. A test checks that.
2. **Drawings.** Make `art/stages/<stage>/background.svg` and `stage.svg`, in any program that saves SVG files, or by hand.

   | Drawing | Size in pixels | Contains |
   |---|---|---|
   | `background.svg` | 2880 x 1650 | Everything behind the fight. The floor of the stage is 960 pixels from the top, in the middle. |
   | `stage.svg` | 2 per unit, and 60 units wider than the floor at each end | The floor and the platforms. The bottom edge is 150 units below the top of the floor. |

   Keep the background paler than the stage, so that fighters and platforms stand out. The camera works out from the layout how far it looks, and shows the edges of the background only when fighters are far apart. Draw it to the edges, but keep what matters near the middle. Letters need a font that the PC has: The Drive-Thru uses Segoe Script, which comes with Windows.
3. **Render and import.**

   ```powershell
   python tools/render_stages.py <stage>
   Godot_v4.7.2-stable_mono_win64_console.exe --headless --path game --import
   ```

   In both new `.import` files, set `mipmaps/generate` to `true` and import again. Without it the pictures flicker when the camera is far away. Commit the `.import` files with the pictures.
4. **Select screen.** Add a line to `All` in `game/StagePictures.cs`. The ID is the folder's name. `game/StageSelect.cs` has room for eight stages and Random, so a ninth stage needs smaller tiles there.
5. **Test.** Add the stage to `ThePicturesFitTheStage` in `tests/Bts.Sim.Tests/StageTests.cs`. The other tests there find it by themselves. Then play on it, and check that feet and ledges are where the drawing shows them.
6. **Docs.** Add the stage to the table in the [README](../README.md#stages).
