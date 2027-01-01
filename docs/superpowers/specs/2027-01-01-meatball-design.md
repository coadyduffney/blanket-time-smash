# Meatball with Glasses: design

Approved in conversation on 2027-01-01 ("Build Meatball").

**Why:** every fighter was John with another name. The second character has to feel different to play, and making
him should leave behind a way to add the next ten friends quickly.

**Look.** A big meatball with thick black glasses, stubby legs and floating hands. The player's colour shows on the
glasses and the shoes, so that he still looks like meat.

**Feel.** Heavy, so he is hard to launch. He runs slower, falls faster and is a bigger target.

**Moves.**
- Neutral special: throws a small meatball that bounces along the ground.
- Side special, Binoclard Bash: a lunging headbutt, glasses first. It hits hard and leaves him open if it misses.
- Up special: squashes down, then springs up high. It hits on the way up, and he cannot act until he lands.
- Down special: a belly slam. In the air he drops straight down, and the landing knocks away whoever is near.
- Everything else: John's attacks, grabs and throws, redrawn for his body and adjusted for his size.

**In the game.** He takes the second tile of the select screen. Bots can be him and use his moves. 20XX stays John
against John.

**Not now.** Glasses that fall off when he is hit hard.

## Approaches

1. **Data for each character, on top of John's (chosen).** A character has body size, weight and speeds, and a move
   file that lists only what differs from the base moves. Little to write for each new friend.
2. A complete copy of John's data for each character. Simpler to read, but every later fix to a base move would have
   to be repeated for everyone.
3. Separate code for each character. The most freedom, but it is the riskiest for online play, where every PC has to
   calculate exactly the same match.

## Calls made while building

- The rules gain two general pieces that any character can use: shots that bounce, and slams that hold until landing.
- He uses John's skeleton with other proportions, so most of John's animations carry over. Kicks become punches and
  headbutts, because his legs are too short to kick with.
