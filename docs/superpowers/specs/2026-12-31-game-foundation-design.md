# Blanket Time Smash: foundation design

Status: draft, awaiting approval.

Labels: **[Decided]** was stated or agreed in conversation. **[Call]** is the designer's choice and can be changed.

## Intent

A Super Smash Bros. Melee-style platform fighter whose fighters, stages and moves are a group of friends and their in-jokes. It is "friendslop": silly on the surface, made for laughing together on voice chat. The fighting underneath should be crisp, because the jokes land better when the hits do.

The foundation comes first. After it, adding a friend, move or stage should be mostly art and numbers.

Examples from the owner:

- **Meatball with Glasses:** a literal meatball wearing glasses, with a move called "Binoclard Bash".
- Another character whose special is running you over in a Chinese EV.

## Goals

- [Decided] Online play, each person on their own PC. About 4 players in a typical match.
- [Decided] A larger battle mode. Target is 8 players.
- [Decided] Melee is the reference for movement and hits, with the owner's own twist.
- [Decided] Built in Godot with rollback online play.
- [Decided] Connect through Steam. Everyone in the group has Steam on Windows.
- New content is cheap to add.

**Done means:** 4 friends join by code from their own PCs, pick characters, play a full match that feels good, and rematch without restarting. An 8-player match also holds up.

## Non-goals for this version

Items, computer opponents (beyond a practice dummy), story mode, teams, rankings, accounts, matchmaking with strangers, replays, rejoining a match in progress, several players on one PC, moving stages, phones, consoles, selling the game.

## Anti-goals

- Controls that feel floaty or late. That fails even if every feature works.
- A new friend taking weeks to add.
- Players needing to change router settings.
- Nintendo characters, art, names or sound. The style is the reference; the content is ours.

## Approaches considered

| Approach | Trade-off |
|---|---|
| **Godot + rollback (picked)** | Own actions respond almost instantly. Requires our own movement and hit rules that give identical results on every PC. |
| Godot + host in charge | Simpler and more forgiving, but the host has an advantage and hits can look wrong to others, increasingly so with 8. |
| Unity + Photon Quantum | Rollback comes ready-made, but ties the game to a company's service and a heavier engine. |

The owner picked Godot + rollback because Melee-style play depends on responsiveness.

## Technology

- [Call] Godot 4.7 **.NET build** and C#. Rollback re-runs several ticks within one frame, so speed matters. The PC currently has the standard Godot 4.7.2 build, which cannot run C#, and no .NET SDK was listed. Both the .NET build and .NET SDK 8 or later are needed.
- [Call] Steam lobbies and Steam's relayed peer-to-peer connections. The C# Steam library is left to the builder.
- [Call] During development, use Valve's public test app ID (480). A game-specific ID needs a paid Steam developer registration. Do not buy one without asking the owner.

## Architecture

Four parts with strict boundaries:

1. **Simulation.** A plain C# library with no Godot dependency. Given a match state and every player's input for one tick, it produces the next state. It holds all rules: movement, collision, hits, damage, lives.
2. **Rollback session.** Collects inputs, predicts missing ones, saves and restores states, and re-runs ticks when a prediction was wrong. Knows nothing about Steam.
3. **Transport.** Sends and receives bytes. Two versions: Steam, and an in-memory one with fake delay and packet loss for tests.
4. **Presentation.** The Godot project: drawing, animation, camera, sound, menus, reading controllers. It reads the simulation state and never changes it.

### Simulation rules

- Fixed 60 ticks per second.
- Fixed-point or integer maths only. No floating point, engine physics, wall-clock time, or unordered collection iteration.
- Randomness comes from a seed stored in the match state.
- The whole state can be copied quickly and checksummed. Spawned objects live in fixed-size pools.
- Player count is a setting from 1 to 8. Nothing assumes 4.

### Rollback rules

- [Call] Each PC sends inputs to every other PC, and packets repeat recent unacknowledged inputs so a lost packet does not stall play.
- [Call] Missing inputs are predicted by repeating the player's last known input.
- [Call] Start with 2 ticks of input delay and at most 8 ticks of prediction. Beyond that, the match pauses briefly to let the late player catch up. Both values are adjustable.
- PCs regularly compare checksums of confirmed ticks. On a mismatch, end the match with a clear message and save logs for debugging.
- Sound and visual effects have stable IDs, so a re-run tick does not play them twice.
- [Call] If a player drops out, all PCs agree on the tick, that fighter is removed, and the match continues. This includes the host. Steam then assigns a new lobby owner.
- [Call] Joining requires the same game version and content. A mismatch shows "you need the latest version".

Evaluate existing Godot rollback add-ons briefly. Default to our own session layer unless one meets all the rules above.

## Gameplay

### Match

- Free-for-all. Damage is a percentage, higher damage means more knockback, and crossing the boundary around the stage costs a life. Last one standing wins.
- [Call] 4 lives and 8 minutes for up to 4 players; 2 lives and 8 minutes for 5 to 8. The host can change both.
- [Call] At time-out, most lives wins, then lowest damage. If still tied, it is a draw.
- [Call] Fighters return on a platform above the stage with 2 seconds of invulnerability.
- Eliminated players keep watching.

### Movement

Walk, dash, run, crouch, short and full hop, double jump, air control, fast fall, dropping through platforms, ledge grab and ledge options, air dodge with wavedashing, and a helpless fall after recovery specials.

[Call] No L-cancelling. Aerial attacks simply have reasonable landing recovery.

### Combat

- Knockback grows with damage and is affected by weight. Hits have a brief freeze, stun and influenceable launch angle.
- Shield that shrinks and can break, spot dodge, rolls, grab, pummel, throws, and teching (recovering on landing).
- Repeating a move weakens it slightly, as in Melee.

### Move slots

- Ground: jab, dash attack, three tilts, three chargeable smash attacks.
- Air: neutral, forward, back, up, down.
- Specials: neutral, side, up, down.
- Grab, pummel and four throws.

[Call] **A shared base moveset fills every slot.** A new character must supply only a look, basic stats and four specials. Any other slot can be replaced when there is a good joke for it. Without this, each friend would need more than 20 custom moves.

### Controls

Controllers and keyboard are both supported, with rebinding. [Call] Provide attack, special, jump, shield, grab and a smash-attack stick or its key equivalent. Jumping by pushing up is optional and off by default.

## Content system

Each character is one folder: rendered sprite sheets and their frame data, sounds, and a data file with stats and moves. The source Blender file and reference art are kept beside it but are not loaded by the game. Stages work the same way, with data for platforms, ledges, spawn points, boundaries and camera limits.

- A move is a timeline of reusable pieces: hit area, lunge or movement, projectile, summoned moving object, grab, invulnerability, sound and effect cues.
- Gameplay timing and hit areas come from data, never from animation.
- Very odd moves may use custom C# inside the simulation, following the same rules.
- Files are checked on load, with errors naming the file and field.
- Data edits reload in practice mode without rebuilding the game. Reloading is disabled online.
- [Call] Friends contribute drawings, photos and voice clips; the owner and Claude assemble them. No character editor in this version.
- A short written guide explains adding a character.

[Decided] Art is 3D models rendered to 2D sprite sheets (see Art pipeline). This replaces the earlier 2D cutout-puppet proposal.

## Art pipeline

[Decided] Characters are 3D models rendered to 2D sprites. One rig and one animation set produce every frame, so a revised pose means a re-render, not a redraw.

1. **Concept.** A turnaround (front, side, back) from hand drawing or an AI image tool such as ArtCraft. Friends' drawings and photos are the source material.
2. **Model.** Built in Blender, or a base mesh from an image-to-3D tool (Meshy, ArtCraft) that is then cleaned up. Chunky, readable proportions with a strong silhouette.
3. **Rig.** One shared skeleton for humanoid characters, so animations carry across them. Mixamo is an option for auto-rigging and placeholder animations; its licence terms must be checked before shipping. Odd characters such as the meatball get a custom rig.
4. **Animate.** Each move has anticipation, action and recovery. Frame counts are chosen to match the move's timeline in the content data, never the other way round.
5. **Render.** A script runs Blender headless with a fixed orthographic camera and a toon shader with outline, and writes one sprite sheet plus a frame-data file per animation. One command re-renders a whole character.
6. **Import.** A Godot tool builds sprite frame resources from the sheets. The presentation layer picks the frame from simulation state (move, frame number), so animation never affects timing.

**Effects.** Hit sparks, slashes, trails and auras are particle effects, flipbook sprites and shaders in Godot. Every effect starts from a simulation event (hit, land, spawn) with a stable ID, so a re-run tick does not play it twice. Effects live only in the presentation layer.

**Game feel.** These are part of the design, not polish:

- Hit freeze on impact, longer for stronger hits.
- Smear frames on fast swings.
- Screen shake and camera push that scale with knockback and final hits.
- Flash on hit, sound layers that scale with damage.

**Who does what.** Claude writes the render script, import tool, effects, shaders and event wiring, runs batch renders, and produces placeholder and first-pass models and animations. The owner sets art direction, approves designs, reviews animation and feel, and playtests. Final character meshes and key poses may need hand polish in Blender, possibly by an artist. Claude cannot judge feel by itself.

[Call] Blender and Godot MCP servers may be used to let Claude drive the tools directly. Each must be reviewed before it is installed.

**Pipeline done means:** one placeholder character with idle, run, jump, one attack and one special goes from Blender file to playable in Godot with one command, with hit freeze and one hit effect working.

## First content

Placeholder art is fine. All unnamed moves are [Call] placeholders for the owner to rename or replace.

- **Meatball with Glasses:** heavy and round. Side special: Binoclard Bash, a lunging headbutt. Others: throw a small meatball, a bouncing upward recovery, and a downward slam.
- **The Driver (temporary name):** average weight. Side special: the EV drives across the stage and launches opponents. Others: honk (short-range push), an airbag launch for recovery, and dropping a traffic cone. Only one EV per driver at a time.
- **Standard stage:** a main platform with three smaller ones.
- **Big stage:** wider, for 8 players, with more platforms and safe spawn spacing.

## Screens

- **Main menu:** Host, Join, Practice, Settings, Quit.
- **Lobby:** join code, player list, character choice, ready status and connection quality. The host picks the stage and rules. Duplicate characters are allowed with different colour tints.
- **Match:** damage and lives for each player along the bottom, name tags, and off-screen markers. The camera keeps living fighters in view within the stage's limits.
- **Results:** placement, then rematch or return to lobby.
- **Practice:** choose characters and stage, 1 to 7 dummies, set damage, reset, show hit areas, step frame by frame.
- **Errors:** plain messages for Steam not running, wrong code, full lobby, version mismatch and lost connection.

[Call] The code is a short code found through Steam lobby data. Steam friend invites are a bonus if they work under the test ID.

## Branding

[Decided] The game's logo combines the owner's "Blanket Time" badge with "Smash" on an ink splat. Two transparent versions, both 1412 x 1164:

- `assets/branding/blanket-time-smash-logo.png`: black splat, for orange and light backgrounds. Used on the main menu.
- `assets/branding/blanket-time-smash-logo-dark.png`: orange splat, for near-black backgrounds. Used on the startup splash. Never place it on the menu orange, where the splat disappears.

The original badge files, `assets/branding/source/blanket-time-logo.png` and `assets/branding/source/bt-logo-no-bg.png`, stay as sources. The owner's cover art is `assets/branding/blanket-time-cover.png`.

[Call] The window and program icon is the hooded figure and clock without the lettering, since text is unreadable at icon size.

[Decided] Main menu: the logo fills the left side as the title, with the menu items on the right. The background is burnt orange, shading from `#E58036` through `#D96A28` to `#C0531B`, with slanted near-black areas at the top and bottom. No photos of people.

[Call] Shared menu style:

- Colours: near-black `#101416`, menu orange `#D96A28`, logo orange `#D97B29` for small accents, cream `#D2C9AD`.
- Lettering: Bevan for titles, menu items and numbers; Verdana for everything else.
- The selected item sits on an ink splat: white text on black ink over orange, near-black text on orange ink over near-black.

[Call] `docs/superpowers/mockups/index.html` shows every screen in this style, with stills in `docs/superpowers/mockups/screens/`. Follow it for layout and look. Its player names and fighter drawings are placeholders. Where it differs from this spec on behaviour, this spec wins.

## Build order

1. **Online test.** Eight plain boxes move and hit each other over Steam. Pass when:
   - simulated 8-player matches with 100 ms round trips and 2% packet loss run for 10 minutes with identical checksums;
   - re-running 8 ticks with 8 fighters fits comfortably inside one 60 fps frame on the owner's PC;
   - the owner and at least one friend connect over the internet by code with no router changes. Repeat with as many friends as are available.
2. **Movement** in practice mode, tuned until the owner likes the feel. Uses one placeholder rendered character, which also proves the art pipeline end to end (see Art pipeline).
3. **Fighting** with the base moveset.
4. **Two characters** and the content system.
5. **Two stages** and the 8-player camera.
6. **Menus, lobby, results, packaging** and a full group playtest.

Online play must keep working at the end of every stage.

If the online test fails: with 8 players, first add input delay, then ask the owner about a lower cap. If Steam's test ID is unsuitable, ask the owner to choose between a paid ID and a small relay server.

## Testing

- Automated tests for simulation rules and content files.
- Matches with random inputs, forced rollbacks and fake bad connections, comparing checksums.
- Real playtests for feel, starting with the movement stage.

## Distribution

[Call] A zipped Windows build shared directly with friends. Everyone needs the same version. No installer or automatic updates.

## Left to the builder

Library choices, file formats, fixed-point precision, collision shapes, state layout, exact tuning numbers, menu details not covered under Branding, and temporary art and sounds.
