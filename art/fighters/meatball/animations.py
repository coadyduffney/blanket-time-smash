"""Every animation of Meatball with Glasses. Whatever suits him as it is comes from the base fighter.

His legs are too short to kick, so he punches instead, with gloves that fly further than an arm could reach.
"""
import importlib.util
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[3]
_spec = importlib.util.spec_from_file_location(
    "base_animations", ROOT / "art" / "fighters" / "base" / "animations.py")
john = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(john)
both, loop, once, attack, reach, special = john.both, john.loop, john.once, john.attack, john.reach, john.special

GROUNDED = john.GROUNDED - {"downSpecial"}
ROLLING = john.ROLLING
VIEW = (-100, -45, 100, 115)  # His gloves fly further than the usual picture shows.


def pose(*angles, squash=0, stretch=(0, 0), **rest):
    """As for the base fighter. Squash is the part of his height to lose, and stretch sends out the R and L glove."""
    return {**john.pose(*angles, **rest), "squash": squash, "stretch": stretch}


FEET = ((-10, 14, 8), (18, 16, 8))
STAND = pose(2, 4, -4, ((4, 50, 12), (30, 76, 8)), FEET, twist=-8)
BREATHE = pose(3, 5, -5, ((0, 54, 14), (25, 80, 10)), FEET, twist=-8, squash=0.05)
CROUCH = pose(8, 8, -8, ((6, 56, 20), (34, 84, 20)), ((20, 40, 14), (28, 44, 14)), squash=0.3)
FALL = pose(2, 2, 2, both(128, 16, 50), ((-10, 20, 12), (24, 30, 12)), toes=-20)


def create(moves):
    throw = moves["neutralSpecial"]["shot"]["at"]
    bash = moves["sideSpecial"]["hits"][0]
    spring = moves["upSpecial"]["rush"][1]
    slam = moves["downSpecial"]["slam"]
    hop = moves["downSpecial"]["rush"][1]
    nod = moves["pummel"]["pummel"]["at"]

    behind, ahead = moves["getUpAttack"]["hits"]
    punch_back = pose(2, 2, -2, ((-84, 0, 2), (20, 60, 16)), FEET, squash=0.2, twist=-14, stretch=(30, 0))
    punch_ahead = pose(6, 4, -6, ((-30, 50, 14), (84, 0, 2)), FEET, squash=0.2, twist=-10, stretch=(0, 30))

    hold = pose(6, 4, -6, ((76, 8, -4), (88, 8, -4)), FEET, stretch=(8, 8))
    ready = pose(-4, -4, 4, ((-40, 100, 14), (50, 80, 8)), FEET, twist=-34)
    sink = pose(4, 6, -6, both(-30, 30, 20), ((20, 40, 12), (30, 44, 12)), squash=0.34)
    dive = pose(44, 16, -42, both(-64, 20, 26), ((-50, 10, 6), (30, 40, 6)))
    soar = pose(-2, -4, -12, both(-22, 4, 14), ((-8, 6, 4), (6, 10, 4)), toes=-45, squash=-0.2, stretch=(4, 4))
    flop = pose(34, 22, 4, both(96, 8, 66), ((-40, 20, 20), (-34, 24, 20)), toes=-30, up=6)
    splat = pose(0, 0, -2, both(74, 4, 74), ((-4, 8, 24), (8, 8, 24)), squash=0.42, stretch=(10, 10))
    spin = [pose(4, 4, 0, both(88, 2, 76), ((-6, 14, 12), (10, 30, 12)), turn=angle, toes=-20, stretch=(14, 14))
            for angle in (-60, 120, 300, 480)]

    def strike(*angles, **rest):
        """A strike that stays out for as long as it hits."""
        return pose(*angles, **rest), pose(*angles, **rest)

    # John's specials are made for his own moves, and all of them are replaced here.
    base = json.loads((ROOT / "src" / "Bts.Sim" / "Content" / "base-moves.json").read_text("utf-8"))
    animations = john.create(moves | {name: base[name] for name in base if name.endswith("Special")}) | {
        "idle": loop(48, 4, (0, STAND), (24, BREATHE)),
        "crouch": once(6, 2, (0, STAND), (3, CROUCH), (6, CROUCH)),
        "squat": once(3, 1, (0, STAND), (2, sink), (3, sink)),
        "land": once(12, 2, (0, sink), (4, CROUCH), (12, STAND)),
        "jump": once(20, 3, (0, pose(0, -4, 0, both(120, 20, 20), ((-18, 10, 2), (-4, 12, 2)), toes=-50, squash=-0.14)),
                     (8, pose(-2, -4, 2, both(-20, 30, 34), ((-14, 30, 4), (26, 40, 4)), toes=-30)),
                     (20, pose(-2, -4, 2, both(-20, 30, 38), ((-14, 30, 4), (26, 40, 4)), toes=-30))),
        "fall": loop(24, 4, (0, FALL), (12, {**FALL, "arms": both(142, 14, 54)})),
        "shield": loop(40, 5, (0, pose(6, 8, -6, both(78, 96, -14), FEET, squash=0.08)),
                       (20, pose(6, 10, -8, both(76, 96, -14), FEET, squash=0.12))),
        "hold": loop(40, 5, (0, hold), (20, {**hold, "squash": 0.04})),
        "grab": reach(moves["grab"], pose(4, 4, -4, both(30, 80, 30), FEET, squash=0.06),
                      pose(12, 10, -12, both(108, 0, 4), FEET, stretch=(20, 20)), hold),
        "dashGrab": reach(moves["dashGrab"], pose(10, 8, -8, both(30, 80, 30), FEET),
                          pose(22, 12, -18, both(120, 0, 4), ((-40, 10, 6), (40, 40, 6)), stretch=(22, 22)), hold),
        "pummel": dict(length=moves["pummel"]["ticks"], loop=False, ticks=list(range(moves["pummel"]["ticks"])), keys=[
            (0, hold), (nod - 2, {**hold, "hips": -14, "head": -22}), (nod, {**hold, "hips": 24, "head": 22, "along": 4}),
            (nod + 3, {**hold, "hips": 22, "head": 20, "along": 4}), (moves["pummel"]["ticks"] - 1, hold)]),
        "jab": attack(moves["jab"], ready, strike(8, 6, -8, ((104, 0, -4), (40, 90, 8)), FEET, twist=40, stretch=(22, 0)),
                      recover=STAND),
        "dashAttack": attack(
            moves["dashAttack"], pose(20, 10, -10, both(-30, 50, 20), ((40, 60, 4), (-30, 50, 4))),
            strike(-20, -10, 0, both(-50, 20, 34), ((46, 20, 4), (-30, 40, 4)), along=8, squash=-0.06), recover=STAND),
        "forwardTilt": attack(
            moves["forwardTilt"], pose(-6, -4, 4, ((20, 90, 60), (40, 80, 8)), FEET, twist=-58),
            (pose(8, 6, -8, ((100, 4, 20), (-20, 50, 14)), FEET, twist=30, stretch=(26, 0)),
             pose(10, 6, -8, ((102, 4, -10), (-30, 50, 14)), FEET, twist=56, stretch=(28, 0))), recover=STAND),
        "upTilt": attack(
            moves["upTilt"], pose(8, 6, -6, ((20, 40, 16), (30, 90, 12)), FEET, twist=-20, squash=0.16),
            (pose(-2, -4, -8, ((126, 6, 4), (-20, 50, 14)), FEET, twist=24, squash=-0.06, stretch=(20, 0)),
             pose(-6, -8, -10, ((214, 6, 4), (-28, 50, 14)), FEET, twist=6, squash=-0.06, stretch=(20, 0))),
            recover=STAND),
        "downTilt": attack(
            moves["downTilt"], {**CROUCH, "twist": -30},
            strike(14, 8, -12, ((86, 0, -4), (30, 80, 16)), ((20, 40, 14), (28, 44, 14)), squash=0.3, twist=36,
                   stretch=(30, 0)), recover=CROUCH),
        "forwardSmash": attack(
            moves["forwardSmash"], pose(-14, -12, 8, both(-90, 40, 16), ((-24, 30, 10), (30, 14, 10)), squash=0.08),
            (pose(22, 14, -18, both(126, 0, -8), ((-40, 8, 8), (44, 44, 8)), along=6, stretch=(28, 28)),
             pose(24, 16, -20, both(126, 0, -8), ((-40, 8, 8), (44, 44, 8)), along=6, stretch=(28, 28))), recover=STAND),
        "upSmash": attack(
            moves["upSmash"], pose(8, 10, -4, both(-40, 40, 24), ((20, 40, 12), (30, 44, 12)), squash=0.32),
            (pose(-2, -4, -12, both(176, 0, 2), ((-10, 4, 6), (8, 4, 6)), toes=-25, squash=-0.16, stretch=(20, 20)),
             pose(-4, -8, -14, both(190, 0, 2), ((-10, 4, 6), (8, 4, 6)), toes=-25, squash=-0.12, stretch=(20, 20))),
            recover=STAND),
        "downSmash": attack(
            moves["downSmash"], pose(-4, -4, 0, both(150, 30, 10), FEET, squash=-0.1),
            strike(2, 2, -2, ((66, 0, 2), (-66, 0, 2)), ((-4, 8, 20), (8, 8, 20)), squash=0.3, twist=10, stretch=(30, 30)),
            strike(2, 2, -2, ((66, 0, 2), (-66, 0, 2)), ((-4, 8, 20), (8, 8, 20)), squash=0.3, twist=10, stretch=(30, 30)),
            recover=CROUCH, settle={**CROUCH, "arms": ((50, 60, 14), (-50, 20, 14))}),
        "getUpAttack": dict(
            length=moves["getUpAttack"]["ticks"], loop=False,
            ticks=[*range(0, ahead["to"] + 2), *range(ahead["to"] + 2, moves["getUpAttack"]["ticks"], 3)],
            keys=[
                (0, john.LYING), (10, pose(4, 10, 0, both(-30, 60, 20), ((40, 60, 12), (50, 70, 12)), flip=-30)), (14, CROUCH),
                (behind["from"], punch_back), (behind["to"], punch_back), (ahead["from"], punch_ahead),
                (ahead["to"], punch_ahead), (ahead["to"] + 9, CROUCH), (moves["getUpAttack"]["ticks"] - 1, STAND),
            ]),
        "neutralAir": attack(
            moves["neutralAir"], pose(6, 6, 0, both(40, 110, 10), ((30, 60, 4), (40, 64, 4)), squash=0.1),
            (spin[0], spin[1]), (spin[1], spin[3]), recover=FALL, settle={**FALL, "turn": 360}),
        "forwardAir": attack(
            moves["forwardAir"], pose(-14, -12, 4, both(196, 20, 8), ((-24, 40, 6), (-10, 50, 6)), toes=-40, stretch=(8, 8)),
            (pose(14, 10, -8, both(138, 0, -4), ((24, 30, 6), (36, 40, 6)), toes=-20, stretch=(26, 26)),
             pose(24, 16, -10, both(92, 0, -4), ((24, 30, 6), (36, 40, 6)), toes=-20, stretch=(26, 26))), recover=FALL),
        "backAir": attack(
            moves["backAir"], pose(4, 4, -4, ((70, 90, 10), (40, 90, 14)), ((30, 50, 4), (20, 40, 4)), twist=30),
            strike(14, 8, -12, ((-94, 0, 6), (60, 60, 20)), ((24, 30, 4), (-20, 30, 4)), twist=-30, toes=-20,
                   stretch=(34, 0)), recover=FALL),
        "upAir": attack(
            moves["upAir"], pose(10, 8, 10, both(-20, 40, 30), ((20, 50, 4), (10, 40, 4)), squash=0.2),
            strike(-10, -8, -30, both(168, 4, 20), ((-10, 10, 4), (10, 14, 4)), toes=-30, up=4, squash=-0.14,
                   stretch=(12, 12)), recover=FALL),
        "downAir": attack(
            moves["downAir"], pose(-4, -4, 6, both(120, 50, 20), ((20, 50, 10), (28, 54, 10)), up=4),
            strike(6, 6, 22, both(14, 0, -6), ((-20, 30, 16), (-14, 34, 16)), up=2, stretch=(30, 30)), recover=FALL),
        "neutralSpecial": special(
            moves["neutralSpecial"],
            (throw * 0.6, pose(-12, -12, 8, ((210, 30, 8), (70, 40, 12)), FEET, twist=-34)),
            (throw - 2, pose(-12, -12, 8, ((210, 30, 8), (70, 40, 12)), FEET, twist=-34)),
            (throw, pose(10, 10, -12, ((100, 0, 0), (-20, 50, 14)), FEET, twist=34, stretch=(14, 0))),
            (throw + 5, pose(16, 14, -16, ((40, 8, 0), (-30, 50, 14)), FEET, twist=44, stretch=(6, 0))), settle=STAND),
        "sideSpecial": special(
            moves["sideSpecial"],
            (bash["from"] - 6, pose(-20, -12, -10, both(-20, 90, 18), ((-20, 30, 8), (34, 20, 8)), squash=0.14)),
            (bash["from"] - 1, pose(-24, -14, -12, both(-20, 90, 18), ((-20, 30, 8), (34, 20, 8)), squash=0.16)),
            (bash["from"], dive), (bash["to"], {**dive, "hips": 50, "along": 4}),
            (bash["to"] + 8, pose(24, 20, 20, both(20, 10, 40), ((-20, 30, 10), (30, 40, 10)), squash=0.1)),
            (bash["to"] + 26, pose(-10, -8, -14, both(10, 20, 34), FEET)), settle=STAND),
        "upSpecial": special(
            moves["upSpecial"],
            (spring["from"] - 3, sink), (spring["from"] - 1, {**sink, "squash": 0.42}), (spring["from"] + 1, soar),
            (spring["to"], {**soar, "squash": -0.1}), (spring["to"] + 6, {**FALL, "squash": 0.06}), settle=FALL),
        "downSpecial": special(
            moves["downSpecial"],
            (hop["from"] - 1, sink), (hop["from"] + 2, {**soar, "arms": both(150, 10, 20)}), (hop["to"] + 1, flop),
            (slam["from"] - 3, {**flop, "up": 9, "squash": 0.12}), (slam["from"] - 1, {**flop, "up": 9, "squash": 0.12}),
            (slam["from"], {**flop, "arms": both(150, 6, 60), "squash": -0.12}),
            (slam["land"], splat), (slam["land"] + 4, splat), (slam["land"] + 10, {**CROUCH, "squash": 0.2}),
            settle=STAND),
    }
    for animation in animations.values():
        animation["keys"] = [(tick, {"squash": 0, "stretch": (0, 0), **key}) for tick, key in animation["keys"]]
    return animations


PORTRAIT = pose(0, 2, -4, look=-14)
PORTRAIT_VIEW = (1, 38, 62)

WINNER = pose(-4, -6, -4, ((166, 10, 16), (60, 100, 24)), ((-14, 8, 12), (22, 18, 12)), twist=-10, look=-8, stretch=(8, 0))
WINNER_VIEW = (2, 40, 106)
