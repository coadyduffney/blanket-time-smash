# Lollzy: design

Settled in conversation on 2027-01-02; the owner's one change to the written design was the word on the hat. The owner asked for a fighter based on a friend who is a line technician: hard hat,
overalls, climbs power poles, likes nicotine pouches. Asked for by name: a key bump as the down special, like Moss Guy's
Quick Smack, and an up special like Drill Bit's extension ladder. The rest is proposed here.

**Why:** a laugh with friends who know him. He fills the floor with live wires, then has a few seconds to rush in.

**Not goals.** Healing (two fighters heal already), status effects such as stuns, voice lines.

**A failure even if it works:** he looks like Drill Bit in other clothes, or the bump is Quick Smack with other pictures.

## Look

- A yellow hard hat with a full brim all round and the word "Bell" in black on the front. Dark hair that flicks out
  below it at both sides, heavy dark brows, a moustache, stubble and a grin. Lanky, where Drill Bit is stocky and has a
  big beard.
- Overalls over a pale green T-shirt, work boots, and a coil of black cable over one shoulder.
- The player's colour shows on the overalls. The hat stays yellow.
- Left alone, he tucks a pouch into his lip. When he wins, he leans on a power pole and raises a tall green can.

## Feel

Average weight, a little quick, ordinary jumps. Starting numbers, to be tuned: width 38, height 62, crouching 40,
weight 98, hold distance 34, run 7. The rest is as for John.

## Specials

| | Move | What happens |
|---|---|---|
| Neutral | **Pouch Flick** | Flicks a used pouch. Small, fast and weak (about 3%), and it bounces along the ground |
| Side | **Downed Line** | Throws the end of a live cable ahead (about 6%). Where it lands it lies sparking for 4 seconds, and zaps whoever steps on it (about 3%) with a small hop |
| Up | **Extension Ladder** | Throws up a ladder and rides it, as high as Drill Bit. The ladder hits weakly on the way (about 4%), then its top touches a wire and the zap launches (about 10%). Then he is helpless until he lands |
| Down | **Key Bump** | Takes out a small baggie and does a quick bump off a key. For 5 seconds he walks, dashes and runs 35% faster, and for 2 seconds after that 25% slower. Ready again 10 seconds after the bump |

- Drill Bit's ladder is strongest at the bottom and Lollzy's at the top. So Drill Bit hits people beside him, and Lollzy
  has to judge the height.
- A hit before the sniff stops the bump. While it waits to be ready, he finds the baggie empty and nothing happens.
- Small lines of speed show behind him while it works, and a drop of sweat during the comedown, so that everyone can tell.

## Other moves

- Forward smash: cracks a live cable like a whip. Long and slow, and strongest at the tip.
- Up smash: a headbutt with the hard hat.
- Down smash: pushes two wires together, and sparks fly on both sides.
- Grab: a loop of cable. Long reach, and slow if it misses.
- Everything else: John's attacks on his body.

## Approaches

1. **General rules (proposed):** a move can change its user's speed for a while. It is a field of the move data, so any
   later fighter can use it. Everything else needs only data that exists.
2. Code that checks for Lollzy. Quicker once, but nobody else could use it.
3. Let the bump heal, which needs no new rule. It would be Moss Guy's move again.

## How it fits the game

- **Boost**, on a special: the tick at which it works, how long it lasts and how much faster, then how long the comedown
  lasts and how much slower, and the cooldown. It uses whole numbers and `Fix` only.
- How many ticks are left is new state of the fighter and goes into the checksum. Losing a life clears it.
- The cooldown uses the same counter as Quick Smack and Vengeance.
- It changes speed on the ground only. Jumps, falling, attacks and rushes stay the same, so recovering does too.
- Downed Line is a thrown thing with a puddle that burns, like Anne's coffee, drawn as a cable with sparks. It does not
  hurt its owner.

## Calls made while writing

- The hat says "Bell" in plain letters, as the owner asked, not the company's full name and not a copy of the logo. No real pouch
  or drink brands, and no photos in the repository, which is public.
- He is a cartoon, and his full name appears nowhere.
- All numbers are starting points for the bot matches.

## In the game

The eighth tile of the select screen, called "Lollzy". His folder is `lollzy`. Bots can be him. 20XX stays John against
John. He needs an entry in the move sets, in the README's table and its count of fighters, and in
`packaging/HOW TO PLAY.txt` if that lists them. The tiles have to fit eight fighters.

## Done when

- Tests cover the boost (faster, comedown, back to normal, stopped by a hit, not ready yet, lost with a life), the cable
  (lands, zaps, spares its owner, goes away) and the ladder (the weak hit, the zap at the top, helpless afterwards).
- The tests for identical results on every PC and for sprites that match the timing pass.
- In bot matches against John he wins and loses about as often as the other fighters do.
- The owner has seen the model before all animations are rendered.

## Left to the builder

Exact ticks and hit areas, the shapes of the props, and the sounds.
