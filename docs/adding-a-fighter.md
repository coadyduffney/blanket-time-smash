# Adding a fighter

Every fighter starts out with all of John's moves. A new one needs a body, a look and its own specials; any other move can be replaced too. Moss Guy is a good example to copy.

1. **Design.** Write down the look, the feel and the four specials, like [Moss Guy's design](superpowers/specs/2027-01-01-moss-guy-design.md).
2. **Kind and body.** In `src/Bts.Sim/Kinds.cs`, add the fighter to the end of `FighterKind` and its body to the end of `Bodies`. The order must match.
3. **Moves.** Add `src/Bts.Sim/Content/<name>-moves.json` with only the moves that differ from `base-moves.json`, and load it at the end of `All` in `src/Bts.Sim/Moves.cs`. Times are in ticks, 60 a second, and lengths in units. A special can combine hit areas, rushes, things that are thrown (and may come back), puddles, charges, slams, healing, vines, preparing the next smash, going back to where it started, giving the next hit back, changing how fast the fighter moves for a while, and guarding, which makes the next attack stronger, and any attack can hit `again` at set ticks. The records at the top of `Moves.cs` explain each. Prefer a new general piece over code that checks for one fighter.
4. **Model and animations.** Add `art/fighters/<name>/model.py` and `animations.py`. They are Python scripts that build and pose the model in Blender. Paint what should take the player's colour in pure green. For a fighter made of flat faces, see `facet_material` in `tools/sprites/rig.py` and the Dank Gnome. `SPOT` and `LINE` in the model tell the game where to draw a glow and lightning, like those on Bert BaldBeard's shield and sword.
5. **Render.** Look at a few animations first, then render everything. The Blender file for looking around in goes to `build/fighters`. Name things that the game should draw without the fighter in `PICTURES`, like the Dank Gnome's skull.

   ```powershell
   python tools/render_sprites.py <name> --only idle jab --preview build/preview.png
   python tools/render_sprites.py <name>
   ```

6. **Select screen and move sets.** Add a line to `game/Roster.cs` (the ID is the folder's name) and describe its specials in `game/FighterGuide.cs`. Give any other move that has a name of its own an entry in that fighter's `Names`. Damage for the rest of the kit is read from the move data.
7. **Effects and sounds.** If a special needs its own, see `game/BoxArena.cs`, `game/ImpactEffects.cs` and `game/MatchSounds.cs`.
8. **Import, build and test.** Run Godot's `--import`, so that the `.import` files exist, and commit them with the pictures. Add tests like `tests/Bts.Sim.Tests/MossTests.cs`.
9. **Docs.** Add the fighter to the table in the [README](../README.md#fighters).

The tests check by themselves that a new fighter has every animation, and that the sprites match the timing of the moves. **After changing a move's timing, render the fighter again**, or that test fails.
