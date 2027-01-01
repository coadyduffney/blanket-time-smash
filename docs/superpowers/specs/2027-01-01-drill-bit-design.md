# Drill Bit: design

Approved in conversation on 2027-01-01 ("Build Drill Bit"), from the words "a new character named Drill Bit who is a
carpenter".

**Why:** the fighter for people who like a plan. They win through reach and preparation: nobody else gets stronger by
setting something up, and nobody else shoots fast and straight.

**Look.** Stocky, with a scuffed hard hat, a big beard, safety goggles, a pencil behind the ear and an overloaded tool
belt. The player's colour shows on the plaid shirt. Left alone, they check whether the stage is level, and shake their
head. When they win, they lean proudly on a terrible, crooked birdhouse.

**Feel.** A bit heavier than John and slower on the ground. Long reach, but a big swing that misses leaves them open.

**Moves.**
- Neutral special, Nail Gun: a fast, straight nail. Low damage, good for interrupting.
- Side special, Drill Bit: lunges forward behind a giant drill, which hits several times and then launches.
- Up special, Extension Ladder: a ladder shoots up, carries them and hits whoever is above. Then they are helpless
  until they land.
- Down special, Measure Twice: lines something up with a tape measure. The next smash attack is Cut Once, which is much
  stronger. The pencil glows until then, so that opponents can see it coming. Being launched loses it.
- Jab: two quick taps with a hammer. Forward smash: swings a two-by-four like a bat. Up smash: a circular saw overhead.
  Down smash: slams the toolbox down, and tools fly out on both sides. Grab: hooks people with the tape measure and
  reels them in, from further away than anyone else. Everything else: John's attacks on their body.

**In the game.** The fifth tile of the select screen. Bots can be them. 20XX stays John against John.

## Approaches

1. **General rules (chosen):** a move can prepare the next smash, and a move can hit the same opponent again at set
   ticks. Any later fighter can use both.
2. Code that checks for Drill Bit. Quicker once, but nobody else could use it.

## Calls made while building

- Cut Once does 40% more damage and starts its launch 40% faster. A smash that misses uses it up too: cut once.
- Measure Twice also works in the air, and a hit before the end of it stops it.
- Whoever is caught from further away is now reeled in over a few ticks instead of jumping into the hands. This holds
  for every fighter, but only the tape reaches far enough for it to show.
- The level check when left alone repeats about every ten seconds.
- In bot matches they first lost about three to one against John, so the ladder climbs higher and the drill launches
  harder than first written. After that they lost 12 lives and took 8 in 12 matches, which is within the range of the
  other fighters.
- The select screen now goes from the first row of fighters to the second with the keyboard and the controller.
