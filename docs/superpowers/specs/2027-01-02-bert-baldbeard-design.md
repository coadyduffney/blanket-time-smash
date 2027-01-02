# Bert BaldBeard: design

Approved in conversation on 2027-01-02 ("Design sounds good"), with a screenshot of the owner's character. He is a dwarf
protection warrior from World of Warcraft: Forever. Afterwards the owner asked for his helmet to be hidden, so that his
bald head shows, and for his head and beard to look like those of the friend he is made for.

**Why:** the fighter for people who stand their ground. Everyone else avoids hits; he wants to be hit at the right moment.

**Look.** Short and very wide. A smooth, shiny bald head, thick dark brows, and a full, round, dark brown beard. From the screenshot: grey and bronze
plate, big shoulders with horns and fur, a white tabard with gold edges and two dark horse heads, a belt of thick links,
brown boots, and a one-handed blade. The owner then asked for
that to be Thunderfury from Classic: two silver and blue prongs, a glowing orb, and lightning along it. He wears no helmet. The screenshot shows no shield, so the big
round one is ours. The player's colour shows on the shield and the belt. When he wins, he plants the shield and raises a mug of ale.

**Feel.** Heavy and slow, with short reach and nothing to throw. He has to get in close, and struggles to get back to
the stage. Starting numbers: width 46, height 52, crouching 38, weight 122.

## Moves

| | Move | What happens |
|---|---|---|
| Neutral | **Shield Slam** | A short, hard shove. Much stronger with Rage, which it uses up even if it misses |
| Side | **Charge** | Rushes ahead and stops at the first person he hits, leaving them close enough to follow up |
| Up | **Heroic Leap** | Leaps high and forward, hits on the way up, can steer while he falls, and hits everyone beside him where he lands. He can take hold of the ledge, but do nothing else until then |
| Down | **Shield Block** | Braces for about half a second. A hit does nothing to him and gives him Rage. Grabs beat it, and a miss leaves him open |

- The shield glows while he has Rage, so that opponents can see it coming. Being launched loses it.
- Down smash: Thunder Clap, on both sides. Forward smash: Heroic Strike, a big overhead blow. Forward tilt: Revenge, a
  quick swipe. Everything else: John's attacks on his body.

## Approaches

1. **General rules (chosen):** a move can guard, a special can spend what makes the next attack stronger, and a charge
   can have an end. They are fields of the move data, so any later fighter can use them.
2. Code that checks for Bert. Quicker once, but nobody else could use it.

## How it fits the game

- **Guard**, on a special: during some ticks, hits and thrown things do no damage and launch nobody. The first one skips
  the move to its end, protects him until then, and gives the bonus. It counts as a block for sounds and effects.
- **Spends**, on a special: this special uses the bonus instead of his smashes.
- **Slam** can have a speed of 0: he falls as usual until there is ground, can drift, and can take hold of the ledge.
- **Charge** gains **ends**: it does not wait for a hit, but a hit or a shield still stops it.

The bonus that Measure Twice uses is also Rage, so there is no new state and the checksum stays as it is.

## Calls made while writing

- He guards on all sides. Burning puddles go under the shield: they hurt him and give no Rage.
- What Vengeance gives back can be blocked as well.
- Charge has an end, unlike Anne's Walker Charge, which runs until it hits someone or reaches an edge.
- Heroic Leap is not in the guides to Forever that we found. He recovered with Intercept at first, until the owner asked
  for Heroic Leap.
- A shield shows over his head for exactly as long as Shield Block protects him, which the owner asked for as well.

## Done when

- Tests cover the guard (a hit, a thrown thing, a burst, a grab, several hits, too early, too late), Rage (stronger,
  used up by a miss, lost by a launch, not used by smashes) and the charge (hit, shield, miss).
- The tests for identical results on every PC and for sprites that match the timing pass.
- In bot matches against John he wins and loses about as often as the other fighters do.

## Steps

1. Guard, spends and ends in `src/Bts.Sim`, with tests. 2. Body and moves. 3. Model, then animations, then the render.
4. Rage glow, Thunder Clap, sounds, select screen and move sets. 5. Docs. 6. Balance, then every check.
