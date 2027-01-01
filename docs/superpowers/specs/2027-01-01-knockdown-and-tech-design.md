# Knockdown, teching and L-cancelling: design

Approved in conversation on 2027-01-01 ("Looks right, we want to mimic what melee does as much as possible").

**Why:** a strong hit ends with the victim landing on their feet and carrying on, so nobody has to react and the
attacker gets no follow-up. This is the biggest gap between our fighting and Melee's.

**When this leaves a choice open, do what Melee does.** The numbers are from memory of Melee and are starting points,
to be tuned by playing.

## Rules

**Tumbling.** A launch of speed 14 or more, which already shows the tumbling picture, makes the victim tumble. They keep
tumbling after the stun until they land, grab a ledge, jump, attack, use a special or flick the stick sideways. Shield
does not air dodge while tumbling, because it is the tech button. Weaker launches work as they do today.

**Teching.** A new press of shield at most 20 ticks before a tumbling fighter lands is a tech. Any press of shield
starts a 40-tick lockout, and a press during the lockout is no tech and starts it again, so mashing fails.

| | Ticks | Safe during | Moves |
|---|---|---|---|
| Tech on the spot | 26 | 1 to 20 | no |
| Tech roll, with the stick held left or right | 40 | 1 to 20 | 150 units |

**Knockdown.** Landing from a tumble without a tech leaves the fighter on their back. For 26 ticks they can do nothing.
After that they choose, and after 60 more ticks they get up by themselves.

| Choice | Input | Ticks | Safe during | Moves |
|---|---|---|---|---|
| Get up | Stick up, jump or shield | 30 | 1 to 22 | no |
| Roll | Stick left or right | 35 | 1 to 20 | 130 units |
| Get-up attack | Attack, smash or special | 50 | 1 to 16 | no |

The get-up attack hits behind first and then in front, for 6 damage, and always launches away from the one getting up.
Someone lying down can be hit but not grabbed, and is so low that high attacks miss. Rolls and techs stop at the edge
of a platform.

**Weak hits on someone lying down.** The first hit of less than 7 damage does not launch them: it keeps them down for 13
ticks and then they get up on the spot, with no other choice. Any further hit before they are up launches as usual, so
this cannot go on for ever.

**L-cancelling.** A press of shield at most 7 ticks before an air attack lands halves its landing delay, rounded down
but at least 1. The press is used up. It does not work for specials, and it does not turn into an air dodge if the
attack ends first. Today's delays stay, so nobody gets slower. A small ring and a click show that it worked.

## Everything else

- **Bots.** The 20XX bot techs and L-cancels every time. Practice bots tech about one time in three.
- **Pictures.** Six new animations for all five fighters: lying down, getting up, get-up roll, get-up attack, tech and
  tech roll. Tumbling exists.
- **Sounds.** A thud for a knockdown, and a click shared by techs and L-cancels.
- **How to play** and the guide in the packages explain it.
- **Online.** Everyone needs the same new build. The game already keeps different builds apart.

## Approaches

1. **Melee's rules (chosen).** Timing and guessing decide. New players get knocked down more, but can get up safely.
2. Teching by holding a direction. Easier, but it removes the skill.
3. Knockdown without teching. Quickest to build, but good players cannot avoid it.

## Not now

Teching off walls and ceilings, which belongs with wall jumps. Clashing attacks, perfect shields, weaker repeated moves,
and longer landing delays like Melee's for whoever misses the L-cancel.
