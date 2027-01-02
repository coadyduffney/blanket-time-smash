"""Every animation of the Dank Gnome. Whatever suits him as it is comes from the base fighter."""
import importlib.util
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[3]
_spec = importlib.util.spec_from_file_location(
    "base_animations", ROOT / "art" / "fighters" / "base" / "animations.py")
john = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(john)
pose, both, loop, once, special = john.pose, john.both, john.loop, john.once, john.special

GROUNDED = john.GROUNDED | {"stare"}
ROLLING = john.ROLLING

# His sword and his hat need more room than he does.
VIEW = (-100, -75, 110, 125)

# He moves like an old game: every picture stays for this many ticks. What matters still comes at its own tick.
STEP = 4

FEET = ((-8, 8, 10), (12, 10, 10))
STAND = pose(0, 2, -2, ((6, 14, 14), (4, 16, 14)), FEET, twist=-4)
BREATHE = pose(0, 5, -4, ((8, 18, 16), (6, 20, 16)), FEET, twist=-4)
# Right into the camera.
STARE = pose(0, 0, 0, ((2, 4, 10), (2, 4, 10)), ((0, 0, 8), (0, 0, 8)), look=-38)


def attack(move, *poses, **rest):
    return john.attack(move, *poses, **{"recover": STAND, **rest})


def create(moves):
    throw = moves["neutralSpecial"]["shot"]["at"]
    stab, slash = moves["sideSpecial"]["hits"]
    back = moves["sideSpecial"]["recall"]["at"]
    swoop = moves["upSpecial"]["rush"][1]
    spell = moves["downSpecial"]["counter"]["at"]
    smash = moves["forwardSmash"]
    spike = moves["upSmash"]["hits"][0]

    flat = pose(30, 16, -34, ((100, 0, 0), (-50, 10, 14)), ((-52, 14, 6), (52, 56, 6)), twist=30)
    thrust = {**flat, "hips": 38, "arms": ((116, 0, 0), (-60, 10, 14)), "twist": 46, "along": 4}
    drawn = {**flat, "arms": ((60, 90, 6), (-40, 20, 14)), "twist": 6}
    prone = pose(46, 6, -42, both(150, 12, 26), ((-4, 6, 8), (10, 10, 8)), toes=-50)
    swing = ((-34, 20, 10), (36, 34, 10))
    offer = pose(4, 2, -4, ((88, 2, 4), (4, 10, 12)), FEET, twist=18, look=-16)
    decline = pose(-2, 0, 0, ((92, 4, 34), (4, 10, 12)), FEET, twist=-16, look=-20)
    hold = pose(0, 0, 0, ((70, 20, 6), (4, 10, 12)), FEET, look=-20)
    cast = pose(-4, -4, 2, both(60, 0, 104), FEET, look=-14)

    # Vengeance: up with both arms, a bow over crossed arms, and then he flings them wide.
    bowed = pose(30, 22, 8, both(20, 20, 16), FEET, turn=20)
    raised = pose(-4, -2, -4, both(12, 0, 142), FEET, turn=42)
    crossed = pose(20, 20, 10, both(62, 96, -22), FEET, turn=30)
    flung = pose(-6, -4, -6, both(10, 0, 106), ((-8, 8, 14), (8, 8, 14)), turn=42)

    def lash(move):
        """The whip, walking or running."""
        hit = move["hits"][0]
        return dict(attack(
            move, pose(-6, -4, 2, ((190, 40, 14), (10, 20, 14)), FEET, twist=-26),
            (pose(10, 6, -10, ((108, 0, 0), (-20, 16, 16)), swing, twist=34), pose(12, 8, -12, ((106, 0, -2), (-24, 16, 16)), swing, twist=38))),
            props=[("coil", 3, hit["from"] - 1), ("whip", hit["from"], hit["to"] + 3), ("coil", hit["to"] + 4, move["ticks"] - 5)])

    def deal(move, turn=0):
        """He lets go of them by taking his hand away."""
        at, end = move["throw"]["at"], move["ticks"]
        return dict(length=end, loop=False, ticks=list(range(end)), keys=[
            (0, hold), (at - 3, {**offer, "turn": turn}), (at, {**decline, "turn": turn}), (at + 8, {**decline, "turn": turn}),
            (end - 1, {**STAND, "turn": turn})])

    # John's specials are made for his own moves, and all of them are replaced here.
    base = json.loads((ROOT / "src" / "Bts.Sim" / "Content" / "base-moves.json").read_text("utf-8"))
    usual = john.create(moves | {name: base[name] for name in base if name.endswith("Special")})
    own = {
        "idle": loop(64, 4, (0, STAND), (32, BREATHE)),
        "walk": john.cycle(36, 3, john.stride(0, 30, 20, 26, 10, 0.4)),
        "run": john.cycle(20, 2, john.stride(8, 54, 60, 60, 30, 1.4)),
        "stare": once(70, 4, (0, STAND), (64, STARE), (70, STARE)),
        "dizzy": loop(64, 4, (0, {**STAND, "hips": -8}), (32, {**STAND, "hips": 10})),
        "hold": loop(40, 5, (0, hold), (20, {**hold, "chest": 3})),
        "grab": john.reach(moves["grab"], STAND, offer, hold),
        "dashGrab": john.reach(moves["dashGrab"], STAND, {**offer, "hips": 16, "legs": swing}, hold),
        "pummel": dict(length=moves["pummel"]["ticks"], loop=False, ticks=list(range(moves["pummel"]["ticks"])), keys=[
            (0, hold), (moves["pummel"]["pummel"]["at"] - 2, {**hold, "arms": ((70, 20, 6), (60, 90, 20))}),
            (moves["pummel"]["pummel"]["at"], {**hold, "arms": ((70, 20, 6), (94, 0, -6)), "twist": -20}),
            (moves["pummel"]["ticks"] - 1, hold)]),
        "forwardThrow": deal(moves["forwardThrow"]),
        "backThrow": deal(moves["backThrow"], 180),
        "upThrow": deal(moves["upThrow"]),
        "downThrow": deal(moves["downThrow"]),
        "jab": attack(moves["jab"], pose(0, 0, 0, ((40, 60, 24), (4, 16, 14)), FEET, twist=-14),
                      (pose(2, 2, -2, ((88, 0, 2), (4, 16, 14)), FEET, twist=24), pose(2, 2, -2, ((84, 4, -10), (4, 16, 14)), FEET, twist=30))),
        "forwardTilt": lash(moves["forwardTilt"]),
        "dashAttack": lash(moves["dashAttack"]),
        "forwardSmash": dict(attack(
            smash, pose(-14, -10, 8, ((222, 6, 6), (190, 30, -10)), ((-30, 24, 10), (30, 14, 10)), twist=-30),
            (pose(14, 10, -14, ((112, 0, 2), (100, 20, -20)), swing, twist=22, along=3),
             pose(18, 12, -22, ((104, 0, -2), (96, 20, -20)), swing, twist=30, along=4))),
            props=[("sword", 4, smash["ticks"] - 10)]),
        "upSmash": dict(attack(
            moves["upSmash"], pose(14, 16, 0, both(-20, 20, 20), ((50, 92, 10), (60, 96, 10))),
            (pose(0, 0, 0, both(-10, 0, 30), ((-6, 2, 8), (6, 2, 8)), up=1, toes=-20), pose(0, 0, 0, both(-10, 0, 30), ((-6, 2, 8), (6, 2, 8)), up=1))),
            props=[("spike", spike["from"], spike["to"] + 4)]),
        "downSmash": attack(moves["downSmash"], pose(0, 0, 0, both(70, 60, 10), FEET, look=-14), (cast, {**cast, "arms": both(60, 0, 118)}),
                            (cast, {**cast, "arms": both(60, 0, 118)})),
        "neutralSpecial": dict(special(
            moves["neutralSpecial"], (throw * 0.6, pose(-10, -8, 4, ((-70, 30, 14), (40, 20, 14)), FEET, twist=-30)),
            (throw - 2, pose(-10, -8, 4, ((-70, 30, 14), (40, 20, 14)), FEET, twist=-30)),
            (throw, pose(10, 8, -10, ((92, 0, 2), (-20, 16, 16)), swing, twist=34)),
            (throw + 6, pose(10, 8, -10, ((98, 0, 2), (-20, 16, 16)), swing, twist=36)), settle=STAND),
            props=[("ball", 1, throw - 1)]),
        "sideSpecial": dict(special(
            moves["sideSpecial"], (stab["from"] - 3, pose(10, 8, -10, ((-40, 80, 14), (30, 30, 14)), swing, twist=-34)),
            (stab["from"], flat), (stab["from"] + 3, thrust), (slash["from"] - 2, drawn), (slash["from"], thrust), (slash["to"] + 2, thrust),
            (back - 1, {**flat, "hips": 20}), (back, STAND), (back + 1, STAND), settle=STAND),
            props=[("dagger", 1, moves["sideSpecial"]["ticks"] - 8)]),
        "upSpecial": dict(special(
            moves["upSpecial"], (swoop["from"] - 2, john.SQUAT), (swoop["from"], {**prone, "hips": 34}), (swoop["from"] + 5, prone),
            (swoop["to"], prone), (swoop["to"] + 6, {**prone, "hips": 58}), settle=john.LIMP),
            props=[("glider", swoop["from"], swoop["to"] + 8)]),
        "downSpecial": special(
            moves["downSpecial"], (4, bowed), (8, raised), (14, raised), (18, crossed), (spell - 4, {**crossed, "hips": 4, "chest": 2}),
            (spell, flung), (spell + 10, flung), settle=STAND),
    }
    animations = usual | own
    for animation in animations.values():
        kept = {round(tick) for tick, _ in animation["keys"] if round(tick) < animation["length"]}
        animation["ticks"] = sorted(kept | set(range(0, animation["length"], STEP)))
        props = animation.get("props", [])
        spikes = [prop for prop in props if prop[0] == "spike"]
        hats = [("hat", 0, spikes[0][1] - 1), ("hat", spikes[0][2] + 1, 9999)] if spikes else ["hat"]
        animation["props"] = [*props, *hats]
    return animations


PORTRAIT = pose(0, 0, 0, look=-12)
PORTRAIT_VIEW = (0, 43, 58)
PORTRAIT_PROPS = ["hat"]

WINNER = STARE
WINNER_VIEW = (2, 42, 112)
WINNER_PROPS = ["hat", "fireworks"]

# Things without him, for the game to draw by itself: the pose, the view and the prop.
PICTURES = {
    "skull": (pose(0, 0, 0, turn=26), (0, 26, 84), "skull"),
    "skull-open": (pose(0, 0, 0, turn=8), (0, 26, 84), "open skull"),
}
