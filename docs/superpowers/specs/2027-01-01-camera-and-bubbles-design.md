# Camera limits and off-screen bubbles: design

Approved in conversation on 2027-01-01 ("Go with A").

**Why:** the camera zooms out to keep everyone in view, even past the blast zones, so one player flying off shrinks
the fight for all the others. In 24 matches of practice bots, fighters were off the screen at most 0.02% of the time.
With 8 players on Blanket Fort the zoom is usually 0.97, but 0.74 or less in the worst 5% of the match. Names also
cover each other when fighters stand close together.

**When this leaves a choice open, do what Melee does.** The numbers are starting points, to be tuned by playing.

## What changes

**Camera.** The view does not reach further than these limits. Inside them it follows everyone as it does today. The
screen's shape can make it show a little more on one axis.

| Edge | Limit |
|---|---|
| Sides | Halfway from the end of the floor to the blast zone: 250 units past the floor |
| Top | 200 above the highest platform, or 80 above where fighters come back, whichever is higher |
| Bottom | 350 below the floor, of which the damage panels cover the lowest part |

**Bubbles.** A living fighter whose middle is off the screen appears in a bubble at the edge nearest to them.

- It shows the live fighter with their animation, cut off at the edge of the bubble, a ring in their colour, and an
  arrow pointing to them.
- It is 46 pixels in radius when they leave the screen and shrinks to 30 at the blast zone.
- It goes when they are back by 20 pixels, so that it does not flicker.
- Bubbles slide along the edge instead of covering each other. Yours keeps its place. They stay clear of the controls
  and clock at the top and the damage panels at the bottom, and glide instead of jumping.
- It replaces the name over the fighter. Shake does not move it.

**Names.** With more than 4 players, a name that would cover another moves up, by at most 3 rows. Its arrow stays on the
fighter. Yours never moves and is drawn on top.

## Limits

- Only the picture changes. Nothing in `src` changes, so matches cannot go out of sync and no protocol number changes.
- It works for 1 to 8 players, on every stage, for every fighter, and after you are out and watching.

## Approaches

1. **Like Melee (chosen).** Limits and bubbles. The exact spot of someone far out is not visible.
2. Arrows only. Simpler, but they do not show what someone is doing.
3. Everyone stays in view, with tidier names. Everyone still shrinks.

## Not now

Melee's slow damage while in the bubble, because it changes the rules and mostly punishes long recoveries. Different
limits per player, and a camera setting.
