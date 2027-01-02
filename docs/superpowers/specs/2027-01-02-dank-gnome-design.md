# Dank Gnome: design

The move set and the approach were approved in conversation on 2027-01-02 ("Write it up"), from a picture of the Dank
Gnome Child meme from Old School RuneScape. This document still needs the owner's approval. What the owner has not
seen yet is under "Calls made while writing".

**Why:** a laugh with friends who know the meme. He looks like a level 1 kid and fights like a maxed-out player-killer.
He is also the first fighter who is small, light and fast.

**Goals.** Friends recognise the meme at once on the select screen, and RuneScape within one fight. He plays unlike the
other five.

**Not goals.** Food or healing (two fighters heal already), prayers that do anything, a special attack bar, combat
levels, freezing people, voice lines.

**A failure even if it works:** a generic cute gnome, or a face that reacts to things.

## Look

As close to the picture as our sprites allow:

- A tall, pointed, olive green hat. Long ears that stick out sideways, a big hooked nose, thick brows, half-shut eyes
  that look sideways, and a small flat mouth. Tan skin, a big head and a tiny body in a simple tunic.
- Flat polygons that can be seen, as in an old 3D game, inside the same thick outline as everyone else.
- The player's colour shows on the tunic and the shoes. The hat stays olive.
- He moves stiffly: each picture is held longer than for others. Hits still land on the exact ticks of the move.
- **His face never changes,** not when he is hit, launched or winning.

Left alone, he turns his head to the player and a chat box opens above him: "There is now!", what the gnome child
answers when asked if there is a god. When he wins, he stares into the camera in front of level-up fireworks. That
picture is also the large one on the select screen.

## Feel

Small, quick and easy to launch. Up close he has short arms, so reach comes from his weapons.

Starting numbers, to be tuned: width 34, height 50, crouching 34, weight 76, hold distance 30, dash 9, run 8. The rest
is as for John. That makes him lighter than Anne, whose text in the move sets says she is the lightest, so it changes.

## Specials

| | Move | What happens |
|---|---|---|
| Neutral | **Gnomeball** | Flies straight out, turns round and comes back to him, wherever he is by then. It goes through people and can hit each of them once on the way out and once on the way back, about 5% each. One ball at a time |
| Side | **Dragon Dagger Spec** | Dashes through people with two quick stabs, about 5% and 7%, and then snaps back to where he started. If he is hit on the way, he does not snap back |
| Up | **Gnome Glider** | Swoops up and forward on a glider and hits whoever is in the way, about 8%. Then he is helpless until he lands |
| Down | **Vengeance** | Stares for about half a second. Whoever hits him meanwhile gets the damage back with interest and is launched, he takes nothing, and "Taste vengeance!" appears above him. If nobody hits him, he is wide open for about as long again |

## Other moves

- Forward tilt: an abyssal whip, his one long poke. Its tip is the furthest he reaches without a special or a smash.
- Forward smash: a godsword much too big for him. Slow, strong, and bad to miss with.
- Up smash: the hat shoots up as a spike.
- Down smash: Ice Barrage. Ice bursts from the ground on both sides at once. It launches like any smash.
- Grab: sends a trade request, shown as a small window. He throws people by declining it.
- Jab: limp slaps.
- Everything else: John's attacks on his body, a little smaller.

## What sells it

These show only when he is in the match, and change nothing about the rules:

- **Hitsplats:** a red splat with the damage on whoever he hits, and a blue 0 on a shield he hits.
- **Prayer:** an icon above his head while he shields.
- **Overhead text:** yellow with a black edge, in a font we may share.

All pictures and sounds are our own versions. No files or recordings from the game go into the repository.

## Approaches

1. **General rules (chosen):** a thrown thing can return, a move can snap back, and a move can answer a hit. They are
   fields of the move data, so any later fighter can use them.
2. Code that checks for the gnome. Quicker once, but nobody else could use it.

## How it fits the game

Three new pieces of move data, next to those in `src/Bts.Sim/Moves.cs`:

- **Return**, on a shot: the tick at which it turns round. From then on it heads for its owner, ignores the ground, can
  hit everyone again, and launches the way it is flying. It is gone when it reaches them, when its time is up, or when
  they lose a life. A shot with this is not used up by a hit or a shield.
- **Recall**, on a move: the tick at which the fighter is put back where the move started. That place is new state of
  the fighter.
- **Counter**, on a move: the ticks during which it answers, the tick at which the answer starts, the part of the damage
  that goes back, the least it does, and how it launches.

The glider, the two stabs and all other moves need only the data that exists. New state has to go into the checksum. The
rules use only `Fix` and whole numbers.

Hitsplats, the vengeance text and its sound start from events, so that a rollback does not repeat them. An event for an
answered hit is new, and the fighter has to remember how much damage the last hit or block did.

For the art, `tools/sprites/rig.py` gains parts with flat faces. The other fighters' pictures must not change.

## Calls made while writing

- **The hat keeps its olive green for every player.** In conversation the hat took the player's colour. The game's green
  is much brighter than the meme's, so no choice would have matched the picture. Moss Guy's skin and Meatball's meat
  stay as they are for the same reason.
- Vengeance sends back 130% of the damage, but at least 8%. In RuneScape he would also be hurt himself. Here he is not,
  because otherwise nobody would use it.
- Vengeance also answers things that are thrown, and hits whoever threw them, however far away they are. It does not
  answer grabs or burning puddles. An answer cannot be answered. If several people hit him at once, each gets their own
  back. An answer cannot hit someone who is safe at that moment, and a shield blocks it.
- He cannot be hit between answering and the end of that move.
- Dragon Dagger Spec works once per time in the air, like other rushes. It snaps back in the air too, so it never helps
  him back to the stage. Running off the edge with it does not kill him either. It also snaps back after a blocked hit.
  During the rush he cannot take hold of a ledge.
- The pause after the snap is at the place where he started. That is where to punish him.

## In the game

The sixth tile of the select screen, called "Dank Gnome". His folder is `gnome`. Bots can be him. 20XX stays John
against John. He needs an entry in the move sets, the README's table and its count of fighters, and in
`packaging/HOW TO PLAY.txt` if that lists them.

## Done when

- Tests cover the returning ball (both hits, catching it, its owner losing a life), the snap-back (ground, air, over the
  edge, interrupted) and Vengeance (a hit, a shot, a grab, two attackers at once, two gnomes at once, no hit).
- The tests for identical results on every PC and for sprites that match the timing pass.
- In bot matches against John he wins and loses about as often as the other fighters do.
- The owner has seen the model next to the picture before all animations are rendered.

## Left to the builder

Exact ticks, hit areas and damage, the shapes of the props, the sounds, and how long he waits before the chat box opens.
