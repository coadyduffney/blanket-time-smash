"""Every animation of Drill Bit. Whatever suits them as it is comes from the base fighter."""
import importlib.util
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[3]
_spec = importlib.util.spec_from_file_location(
    "base_animations", ROOT / "art" / "fighters" / "base" / "animations.py")
john = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(john)
pose, both, loop, once, special = john.pose, john.both, john.loop, john.once, john.special

GROUNDED = john.GROUNDED | {"check"}
ROLLING = john.ROLLING

# A plank needs more room than most.
VIEW = (-125, -60, 125, 160)

FEET = ((-12, 12, 12), (18, 14, 12))
STAND = pose(2, 4, -4, ((18, 52, 18), (8, 58, 18)), FEET, twist=-8)
BREATHE = pose(3, 7, -6, ((14, 58, 20), (4, 64, 20)), ((-14, 18, 12), (20, 22, 12)), twist=-8)
KNEEL = pose(34, 26, -18, ((44, 40, 8), (20, 90, 12)), ((-28, 104, 8), (76, 92, 10)))


def attack(move, *poses, **rest):
    return john.attack(move, *poses, **{"recover": STAND, **rest})


def create(moves):
    nail = moves["neutralSpecial"]["shot"]["at"]
    lunge, launch = moves["sideSpecial"]["hits"]
    climb = moves["upSpecial"]["rush"][1]
    measured = moves["downSpecial"]["measure"]["at"]

    aim = pose(4, 4, -8, ((88, 4, -4), (72, 44, -30)), ((-26, 14, 10), (32, 28, 10)), twist=20)
    kick = pose(-6, -4, -4, ((104, 18, -2), (76, 54, -28)), ((-26, 12, 10), (26, 18, 10)), twist=14)
    brace = pose(-8, 2, 0, ((20, 84, 8), (40, 70, -18)), ((-22, 40, 10), (30, 20, 10)), twist=-30)
    bore = pose(28, 12, -28, ((124, 4, -6), (112, 40, -34)), ((-46, 14, 6), (54, 58, 6)), twist=22)
    shake = {**bore, "chest": 15, "up": 1}
    thrust = {**bore, "hips": 34, "along": 4, "arms": ((132, 2, -6), (118, 40, -34))}
    spent = pose(14, 10, 2, ((84, 30, 4), (34, 50, -14)), ((-20, 24, 10), (30, 34, 10)), twist=6)
    rungs = pose(0, -4, -18, ((164, 26, 4), (150, 50, 4)), ((40, 78, 6), (-6, 20, 6)), toes=-20)
    step = {**rungs, "arms": ((150, 50, 4), (164, 26, 4)), "legs": ((-6, 20, 6), (40, 78, 6))}
    stretch_out = pose(10, 8, -6, ((106, 4, -4), (88, 30, -24)), ((-24, 20, 10), (34, 38, 10)), twist=16)
    squint = {**stretch_out, "arms": ((120, 4, -4), (100, 30, -24)), "hips": 18, "chest": 14, "head": -18, "look": -14}
    proud = pose(-6, -8, -6, ((40, 124, 20), (20, 60, 24)), FEET, twist=-10)
    hook = pose(6, 6, -8, ((90, 2, 0), (10, 60, 18)), ((-24, 12, 10), (32, 28, 10)), twist=26)
    reel = pose(-6, -2, 0, ((72, 34, 2), (66, 56, -12)), ((-18, 24, 10), (30, 18, 10)), twist=6)

    # John's specials are made for his own moves, and all of them are replaced here.
    base = json.loads((ROOT / "src" / "Bts.Sim" / "Content" / "base-moves.json").read_text("utf-8"))
    jab = moves["jab"]
    raised = pose(0, 0, -2, ((96, 96, 8), (14, 64, 18)), FEET, twist=-20)
    spin = [(f"bit{tick // 2 % 3}", tick, tick) for tick in range(6, launch["to"] + 14)]
    return john.create(moves | {name: base[name] for name in base if name.endswith("Special")}) | {
        "idle": loop(60, 4, (0, STAND), (30, BREATHE)),
        "walk": john.cycle(40, 3, john.stride(4, 22, 44, 20, 40, 1.0)),
        "run": john.cycle(24, 2, john.stride(16, 44, 92, 48, 84, 2.0)),
        # Is this stage level? It is not.
        "check": dict(once(
            200, 4, (0, STAND), (16, KNEEL), (30, {**KNEEL, "hips": 40, "look": -16}), (64, {**KNEEL, "hips": 40, "look": -16}),
            (72, {**KNEEL, "look": -44}), (82, {**KNEEL, "look": 16}), (92, {**KNEEL, "look": -44}), (102, {**KNEEL, "look": 16}),
            (112, {**KNEEL, "look": -30}), (136, STAND), (148, {**STAND, "look": -34}), (160, {**STAND, "look": 20}),
            (172, {**STAND, "look": -34}), (199, STAND)), props=[("level", 14, 122)]),
        "grab": dict(john.reach(moves["grab"], pose(0, 0, 0, ((-30, 70, 12), (20, 60, 18)), FEET, twist=-28), hook, reel), props=["tape"]),
        "dashGrab": dict(john.reach(
            moves["dashGrab"], pose(14, 8, -12, ((-30, 70, 12), (20, 60, 18)), FEET, twist=-28),
            {**hook, "hips": 18, "legs": ((-38, 12, 8), (44, 42, 8))}, reel), props=["tape"]),
        "jab": dict(length=jab["ticks"], loop=False, ticks=list(range(jab["ticks"])), keys=[
            (0, STAND), (2, raised), (jab["hits"][0]["from"], pose(8, 8, -8, ((78, 6, 0), (10, 66, 18)), FEET, twist=24)),
            (jab["hits"][1]["from"] - 3, raised), (jab["hits"][1]["from"], pose(14, 12, -14, ((106, 2, 0), (4, 66, 18)), FEET, twist=32)),
            (jab["hits"][1]["to"] + 2, pose(16, 14, -16, ((88, 2, 0), (4, 66, 18)), FEET, twist=34)), (jab["ticks"] - 1, STAND)],
            props=["hammer"]),
        "forwardSmash": dict(attack(
            moves["forwardSmash"],
            pose(-12, -8, 8, ((40, 150, 30), (60, 120, -26)), ((-32, 36, 12), (34, 18, 12)), twist=-62),
            (pose(14, 8, -14, ((114, 0, 4), (92, 40, -26)), ((-38, 10, 10), (44, 40, 10)), twist=30, along=3),
             pose(20, 12, -20, ((122, 0, -12), (84, 60, -20)), ((-42, 10, 10), (48, 48, 10)), twist=50, along=4))),
            props=[("plank", 5, moves["forwardSmash"]["ticks"] - 12)]),
        "upSmash": dict(attack(
            moves["upSmash"], pose(20, 22, -10, ((30, 70, 14), (30, 70, 6)), ((56, 100, 12), (66, 104, 12))),
            (pose(-4, -4, -14, ((168, 4, 2), (160, 30, -8)), ((-14, 4, 8), (12, 4, 8)), up=2, toes=-20),
             pose(-2, -2, -16, ((174, 4, 2), (164, 30, -8)), ((-12, 8, 8), (12, 8, 8)), up=1, toes=-15)),
            (pose(-8, -6, -18, ((180, 2, 2), (168, 28, -8)), ((-14, 4, 8), (12, 4, 8)), up=3, toes=-28),
             pose(-10, -8, -20, ((186, 2, 2), (172, 28, -8)), ((-14, 4, 8), (12, 4, 8)), up=3, toes=-28))), props=[("saw", 3, moves["upSmash"]["ticks"] - 8)]),
        "downSmash": dict(attack(
            moves["downSmash"], pose(-12, -12, 0, ((166, 24, 0), (160, 28, 0)), ((-14, 14, 12), (16, 14, 12)), toes=10),
            (pose(40, 30, -40, ((140, 2, 0), (138, 4, 0)), ((52, 96, 16), (62, 100, 16))),
             pose(44, 32, -44, ((138, 2, 0), (136, 4, 0)), ((56, 102, 16), (66, 106, 16))))), props=[("toolbox", 3, moves["downSmash"]["ticks"] - 10)]),
        "neutralSpecial": dict(special(
            moves["neutralSpecial"], (nail * 0.6, aim), (nail - 1, aim), (nail, kick), (nail + 3, kick), (nail + 9, aim),
            settle=STAND), props=["nailgun"]),
        "sideSpecial": dict(special(
            moves["sideSpecial"],
            (8, brace), (lunge["from"] - 2, {**brace, "hips": -12}),
            *[(tick, shake if i % 2 else bore) for i, tick in enumerate(range(lunge["from"], lunge["to"] + 1, 2))],
            (launch["from"], thrust), (launch["to"], thrust),
            (launch["to"] + 10, spent), settle=STAND),
            props=[("drill", 1, spin[-1][2]), *spin]),
        "upSpecial": special(
            moves["upSpecial"],
            (climb["from"] - 2, john.SQUAT), (climb["from"], rungs), (climb["from"] + 4, step), (climb["from"] + 8, rungs),
            (climb["to"], step), (climb["to"] + 7, john.RISE), settle=john.LIMP),
        "downSpecial": dict(special(
            moves["downSpecial"],
            (8, pose(4, 6, -6, ((70, 60, 0), (64, 64, -16)), FEET, twist=6)), (14, stretch_out), (22, squint),
            (measured - 2, squint), (measured + 2, proud), (measured + 7, proud), settle=STAND),
            props=[("tape", 2, measured + 6), ("blade", 10, measured)]),
    }


PORTRAIT = pose(0, 2, 2, look=-18)
PORTRAIT_VIEW = (5, 46, 44)

WINNER = pose(-4, -4, 0, ((68, 20, 14), (-20, 96, 40)), ((-14, 8, 10), (40, 24, -14)), twist=-6, look=-10)
WINNER_VIEW = (14, 34, 98)
WINNER_PROPS = ["birdhouse"]
