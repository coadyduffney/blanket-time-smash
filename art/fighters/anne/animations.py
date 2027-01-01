"""Every animation of Anne. Whatever suits her as it is comes from the base fighter."""
import importlib.util
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[3]
_spec = importlib.util.spec_from_file_location(
    "base_animations", ROOT / "art" / "fighters" / "base" / "animations.py")
john = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(john)
pose, both, loop, once, special = john.pose, john.both, john.loop, john.once, john.special

GROUNDED = john.GROUNDED | {"sideSpecialHold", "downSpecialHold"}
ROLLING = john.ROLLING

FEET = ((-6, 10, 6), (14, 12, 6))
STAND = pose(4, 4, -4, ((38, 78, -4), (30, 84, -4)), FEET, twist=-6)
BREATHE = pose(6, 8, -6, ((34, 84, -2), (26, 88, -2)), ((-8, 16, 6), (16, 20, 6)), twist=-6)
SIT = pose(-4, 4, 0, ((30, 70, 6), (26, 50, 10)), ((62, 50, 8), (74, 74, 8)), up=7)
PUFF = {**SIT, "arms": ((62, 118, -14), (26, 50, 10)), "head": -6}


def attack(move, *poses, **rest):
    return john.attack(move, *poses, **{"recover": STAND, **rest})


def create(moves):
    throw = moves["neutralSpecial"]["shot"]["at"]
    charge = moves["sideSpecial"]["charge"]
    blast = moves["upSpecial"]["rush"][1]
    sit = moves["downSpecial"]["rest"]["from"]

    push = pose(20, 8, -20, both(76, 26, 4), ((-30, 30, 4), (34, 40, 4)))
    bump = pose(-14, -10, 8, both(74, 8, 6), ((30, 20, 6), (-4, 40, 6)))
    shuffle = [{**step, "arms": push["arms"], "twist": 0} for step in john.stride(20, 40, 80, 0, 0, 1)]
    ride = pose(-6, -4, -10, both(2, 12, -16), ((58, 84, 12), (34, 70, 12)), toes=-20)
    shake = [pose(6, 8, -6, both(angle, 60, -8), FEET, twist=twist) for angle, twist in ((96, -8), (54, 8))]
    pinch = pose(14, 12, -14, ((100, 2, -2), (30, 90, 6)), FEET, twist=20)
    hug = pose(6, 6, -6, ((88, 20, -4), (70, 34, -2)), FEET, twist=6)

    # John's specials are made for his own moves, and all of them are replaced here.
    base = json.loads((ROOT / "src" / "Bts.Sim" / "Content" / "base-moves.json").read_text("utf-8"))
    return john.create(moves | {name: base[name] for name in base if name.endswith("Special")}) | {
        "idle": loop(56, 4, (0, STAND), (28, BREATHE)),
        "walk": john.cycle(40, 3, john.stride(8, 18, 36, 14, 70, 0.4)),
        "run": john.cycle(20, 2, john.stride(16, 34, 76, 40, 92, 1.4)),
        "grab": john.reach(moves["grab"], pose(2, 2, -2, ((-20, 90, 10), (30, 90, 6)), FEET, twist=-20), pinch, hug),
        "dashGrab": john.reach(moves["dashGrab"], pose(16, 10, -12, ((-20, 90, 10), (30, 90, 6)), FEET, twist=-20),
                               {**pinch, "hips": 26, "legs": ((-36, 10, 6), (40, 40, 6))}, hug),
        "jab": dict(attack(
            moves["jab"], pose(0, 0, 0, ((-40, 50, 12), (30, 90, 4)), FEET, twist=-30),
            (pose(10, 8, -10, ((106, 2, 0), (20, 100, 6)), FEET, twist=34),
             pose(12, 8, -10, ((112, 2, -4), (18, 100, 6)), FEET, twist=42))), props=["bag"]),
        "forwardTilt": dict(attack(
            moves["forwardTilt"], pose(-8, -4, 6, ((-80, 30, 24), (40, 80, 8)), FEET, twist=-54),
            (pose(12, 8, -12, ((96, 0, 14), (-10, 60, 14)), ((-26, 10, 8), (34, 32, 8)), twist=20),
             pose(16, 10, -14, ((122, 0, -12), (-24, 60, 14)), ((-28, 10, 8), (36, 34, 8)), twist=56))), props=["bag"]),
        "forwardSmash": dict(attack(
            moves["forwardSmash"], pose(-14, -10, 8, ((-110, 30, 20), (50, 70, 10)), ((-28, 36, 10), (28, 18, 10)), twist=-52),
            (pose(22, 14, -20, ((130, 0, 0), (-40, 50, 20)), ((-42, 8, 8), (46, 48, 8)), twist=46, along=6),
             pose(28, 18, -26, ((126, 0, -4), (-50, 50, 20)), ((-44, 8, 8), (48, 52, 8)), twist=56, along=6))),
            props=["tray"]),
        "upSmash": dict(attack(
            moves["upSmash"], pose(20, 20, -12, ((-30, 50, 14), (20, 70, 14)), ((56, 100, 10), (66, 104, 10))),
            (pose(-4, -4, -14, ((140, 2, 6), (30, 60, 20)), ((-12, 4, 6), (10, 4, 6)), up=2, toes=-25),
             pose(-8, -8, -18, ((204, 2, 6), (20, 60, 24)), ((-12, 4, 6), (10, 4, 6)), up=2, toes=-25))), props=["tray"]),
        "forwardAir": dict(attack(
            moves["forwardAir"], pose(-14, -14, 4, ((200, 20, 8), (60, 60, 20)), ((-24, 60, 6), (-6, 70, 6)), toes=-40),
            (pose(14, 12, -12, ((142, 0, 2), (30, 60, 20)), ((30, 40, 6), (44, 50, 6)), toes=-20),
             pose(26, 20, -18, ((88, 0, 2), (10, 60, 24)), ((26, 40, 6), (40, 50, 6)), toes=-20)), recover=john.FALL),
            props=["bag"]),
        "neutralSpecial": dict(special(
            moves["neutralSpecial"],
            (throw * 0.55, pose(8, 2, -6, ((-62, 16, 8), (50, 70, 8)), ((-24, 24, 8), (32, 26, 8)), twist=-34)),
            (throw - 3, pose(8, 2, -6, ((-66, 16, 8), (50, 70, 8)), ((-24, 24, 8), (32, 26, 8)), twist=-36)),
            (throw, pose(4, 4, -12, ((96, 6, 0), (-10, 50, 14)), ((-28, 10, 8), (36, 30, 8)), twist=26)),
            (throw + 5, pose(-4, -2, -10, ((122, 6, 2), (-20, 50, 16)), ((-28, 10, 8), (32, 22, 8)), twist=32)),
            settle=STAND), props=[("cup", 0, throw - 1)]),
        "sideSpecial": dict(special(
            moves["sideSpecial"],
            (6, {**push, "hips": 8, "legs": FEET}), (charge["from"] - 3, {**push, "hips": -6, "legs": ((-30, 50, 6), (16, 10, 6))}),
            (charge["from"], push), (charge["stop"] - 2, {**push, "hips": 24}), (charge["stop"] + 1, bump),
            (charge["stop"] + 8, bump), settle=STAND), props=[("walker", 2, charge["stop"] + 16)]),
        "sideSpecialHold": dict(john.cycle(14, 1, shuffle), props=["walker"]),
        "upSpecial": dict(special(
            moves["upSpecial"],
            (2, shake[0]), (4, shake[1]), (6, shake[0]), (8, shake[1]), (blast["from"], ride),
            (blast["from"] + 6, {**ride, "legs": ((34, 70, 12), (58, 84, 12))}), (blast["to"], ride),
            (blast["to"] + 6, john.RISE), settle=john.LIMP), props=[("pot", 1, blast["to"] + 3)]),
        "downSpecial": dict(special(
            moves["downSpecial"],
            (sit * 0.4, pose(20, 14, -14, both(20, 40, 14), ((40, 80, 10), (50, 84, 10)))), (sit - 4, SIT), (sit + 6, SIT),
            settle=STAND), props=[("crate", 8, moves["downSpecial"]["ticks"] - 7)]),
        "downSpecialHold": dict(loop(
            150, 5, (0, SIT), (30, {**SIT, "legs": ((74, 74, 8), (62, 50, 8))}), (55, PUFF),
            (80, {**PUFF, "legs": ((74, 74, 8), (62, 50, 8))}), (105, {**SIT, "head": -12, "chest": 0})), props=["crate"]),
    }


PORTRAIT = pose(0, 2, 2, look=-16)
PORTRAIT_VIEW = (5, 41, 42)

WINNER = pose(-4, -4, 0, ((128, 30, 20), (50, 90, 24)), ((-12, 8, 10), (20, 18, 10)), twist=-10, look=-10)
WINNER_VIEW = (2, 34, 92)
WINNER_PROPS = ["tray"]
