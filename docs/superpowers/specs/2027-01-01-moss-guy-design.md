# Moss Guy: design

Approved in conversation on 2027-01-01 ("Build Moss Guy"), from one picture and the words "a chill mossy guy who loves
coffee and weed". Quick Smack was asked for by name.

**Why:** the most relaxed fighter in the game. He never hurries, is hard to get rid of, and slows everyone else down.

**Look.** Mossy green skin, big droopy ears, half-shut red eyes, a huge shaggy brown fur coat with tufts of moss and a
mushroom, a striped shirt, fuzzy boots, and a glass with a striped straw. The player's colour shows on the stripes, and
the skin stays green. Left alone, he lies down. When he wins, he lies on his side and raises his glass.

**Feel.** Tall and lanky, average weight, slow on the ground, very floaty. Long reach, slow attacks.

**Moves.**
- Neutral special, Spore Puff: flicks a clump of moss. Where it lands it grows a patch that slows whoever walks in it.
- Side special, Caffeine Kick: chugs his coffee, dashes through people and hits them, then crashes, wide open.
- Up special, Vine Swing: a vine shoots up at an angle. It pulls him to a ledge or up onto a platform, or
  an opponent to him.
- Down special, Quick Smack: one bong rip heals 8%, and the cough pushes people away. A hit before that stops it. The
  bowl takes ten seconds to repack, and until then he only coughs.
- Jab: limp backhand. Forward smash: swings the coat. Up smash: claps his ears. Down smash: flops on his back. Grab: an
  arm around the shoulder. Everything else: John's attacks on his body.

**In the game.** The fourth tile of the select screen. Bots can be him. 20XX stays John against John.

## Approaches

1. **General rules (chosen):** puddles can slow as well as burn, and moves can have a smack or a vine.
2. Code that checks for Moss Guy. Quicker once, but nobody else could use it.

## Calls made while building

- The vine only takes hold of a ledge while he is in the air outside the stage, and once per time in the air.
- Platforms were added after the owner tried him. An opponent in the way comes first, and he lands with a short pause.
- He does not slow himself. People in the air are not slowed.
- The recolouring now leaves dull greens alone, which the other fighters do not notice.
