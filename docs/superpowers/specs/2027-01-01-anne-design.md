# Anne: design

Approved in conversation on 2027-01-01: the suggested specials, with Walker Charge on the side and Smoke Break down.

**Why:** the third fighter, and the first who wins by controlling the stage instead of by hitting hard.

**Look.** An elderly lady in a coffee shop uniform: short and hunched, grey perm under a visor, big glasses, a
headset, an apron and orthopedic shoes. The player's colour shows on the visor and the apron. The uniform is a parody
without a real name or logo, because the game is meant for Steam.

**Feel.** Light, so she is launched easily, and slow on the ground. A small target.

**Moves.**
- Neutral special, Double-Double: lobs a hot coffee. Where it lands it leaves a steaming puddle, which burns whoever
  stands in it and makes them hop.
- Side special, Walker Charge: charges behind a walker and cannot stop until she hits something or runs off the edge.
- Up special, Lid's Not On: shakes a coffee pot until it blows, and rides the geyser up. It scalds whoever is below.
- Down special, Smoke Break: sits down on a milk crate and heals slowly for as long as the button is held, without any
  defence.
- Jab and forward tilt: handbag. Forward and up smash: a tray of donuts. Grab: pinches a cheek.
- Everything else: John's attacks on her body.

**In the game.** She takes the third tile of the select screen. Bots can be her. 20XX stays John against John.

**Not now.** Taunts and voice lines.

## Approaches

1. **General rules that any character can use (chosen):** puddles, charges and resting become fields of the move data,
   as bouncing and slamming did for Meatball.
2. Code that checks for Anne. Quicker once, but the next character with a puddle would need it again.

## Calls made while building

- One puddle at a time. A new coffee dries up the old puddle. The puddle does not burn Anne.
- Only people standing on the ground get burned, and not again for two thirds of a second, so they can always leave.
- In the air, Walker Charge flies straight for a moment instead. Smoke Break only works on the ground.
