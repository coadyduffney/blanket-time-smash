"""Every animation of Bert BaldBeard. Whatever suits him as it is comes from the base fighter."""
import importlib.util
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[3]
_spec = importlib.util.spec_from_file_location(
    "base_animations", ROOT / "art" / "fighters" / "base" / "animations.py")
john = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(john)
pose, both, loop, once, special = john.pose, john.both, john.loop, john.once, john.special

GROUNDED = john.GROUNDED
ROLLING = john.ROLLING

# A raised blade needs more room than most.
VIEW = (-110, -60, 110, 135)

# The blade in the near hand, and the shield in front of the far one.
FEET = ((-14, 14, 10), (18, 16, 10))
STAND = pose(3, 3, -4, ((4, 50, 16), (22, 62, 2)), FEET, twist=-6)
BREATHE = pose(4, 6, -6, ((2, 56, 18), (18, 68, 2)), ((-16, 20, 10), (20, 24, 10)), twist=-6)
STRIDE = ((-34, 10, 10), (38, 40, 10))
# Behind the shield.
BRACE = pose(16, 12, -14, ((20, 128, 22), (52, 42, -14)), ((-34, 40, 12), (42, 62, 12)), twist=-14)

# With both hands free.
EMPTY = {"grab", "dashGrab", "hold", "pummel", "forwardThrow", "backThrow", "upThrow", "downThrow"}


# John's animations in which the near arm would push the blade through the floor.
RAISED = ["dash", "crouch", "squat", "land", "downTilt", "dizzy", "getUpAttack"]


def attack(move, *poses, **rest):
    return john.attack(move, *poses, **{"recover": STAND, **rest})


def create(moves):
    slam = moves["neutralSpecial"]["hits"][0]
    run = moves["sideSpecial"]["hits"][0]
    stop = moves["sideSpecial"]["charge"]["stop"]
    leap, slam_down = moves["upSpecial"]["rush"], moves["upSpecial"]["slam"]
    guard = moves["downSpecial"]["guard"]

    coil = pose(-8, -6, 4, ((0, 110, 18), (-34, 96, 6)), ((-26, 40, 10), (26, 14, 10)), twist=34)
    shove = pose(22, 14, -24, ((-36, 120, 24), (92, 0, -6)), ((-46, 8, 8), (50, 50, 8)), twist=-34, along=4)
    # Head down behind the shield, with pounding legs.
    rush = [{**step, "hips": 26, "chest": 16, "head": -28, "arms": ((-20, 130, 22), (66, 22, -8)), "twist": -20}
            for step in john.stride(18, 46, 96, 0, 0, 1.4)]
    bump = pose(2, 2, -4, ((-10, 110, 20), (78, 14, -8)), ((-30, 14, 10), (34, 30, 10)), twist=-26)
    soar = pose(-8, -6, -10, ((168, 20, 10), (70, 40, 0)), ((-30, 50, 6), (48, 96, 6)), twist=-18, toes=-35)
    plunge = pose(20, 12, -26, ((196, 30, 8), (96, 20, -4)), ((24, 76, 12), (58, 100, 10)), twist=-12, toes=-20)
    crash = pose(36, 24, -34, ((84, 6, 6), (40, 50, 30)), ((62, 108, 20), (68, 112, 20)), twist=10)
    shaken = {**BRACE, "hips": 8, "chest": 8, "along": -3}

    # John's specials are made for his own moves, and all of them are replaced here.
    base = json.loads((ROOT / "src" / "Bts.Sim" / "Content" / "base-moves.json").read_text("utf-8"))
    animations = john.create(moves | {name: base[name] for name in base if name.endswith("Special")}) | {
        "idle": loop(60, 4, (0, STAND), (30, BREATHE)),
        "walk": john.cycle(40, 3, [{**step, "arms": ((step["arms"][0][0] * 0.4, 72, 14), STAND["arms"][1])} for step in john.stride(4, 24, 46, 18, 44, 1.0)]),
        "run": john.cycle(24, 2, [{**step, "arms": ((step["arms"][0][0] * 0.4, 100, 14), (30, 60, 0))} for step in john.stride(16, 44, 92, 40, 60, 2.0)]),
        "shield": loop(40, 5, (0, BRACE), (20, {**BRACE, "chest": 15, "head": -17})),
        "shieldDrop": once(7, 2, (0, BRACE), (7, STAND)),
        "jab": attack(
            moves["jab"], pose(-2, -2, 0, ((10, 50, 14), (-20, 100, 4)), FEET, twist=22),
            (pose(10, 8, -10, ((-10, 100, 18), (88, 2, -4)), ((-26, 12, 10), (34, 28, 10)), twist=-26),
             pose(10, 8, -10, ((-10, 100, 18), (86, 4, -4)), ((-26, 12, 10), (34, 28, 10)), twist=-26))),
        "forwardTilt": attack(
            moves["forwardTilt"], pose(-4, -4, 2, ((-50, 110, 30), (40, 70, 6)), FEET, twist=-44),
            (pose(10, 6, -10, ((70, 4, 20), (-10, 80, 8)), STRIDE, twist=14), pose(12, 8, -12, ((98, 2, -14), (-20, 80, 8)), STRIDE, twist=46))),
        "upTilt": attack(
            moves["upTilt"], pose(14, 14, -8, ((10, 60, 16), (30, 80, 4)), ((34, 66, 10), (48, 70, 10)), twist=-20),
            (pose(-2, -4, -12, ((110, 6, 8), (10, 70, 8)), ((-12, 6, 10), (16, 8, 10)), twist=20),
             pose(-8, -10, -14, ((206, 6, 8), (0, 70, 8)), ((-12, 6, 10), (16, 8, 10)), twist=6))),
        "forwardSmash": attack(
            moves["forwardSmash"], pose(-14, -12, 8, ((206, 40, 8), (70, 30, 4)), ((-32, 36, 12), (34, 16, 12)), twist=-36, toes=6),
            (pose(16, 12, -18, ((128, 2, 2), (-10, 70, 10)), STRIDE, twist=26, along=4),
             pose(34, 22, -36, ((96, 2, -2), (-30, 70, 12)), ((-44, 10, 10), (52, 58, 10)), twist=38, along=5))),
        "upSmash": attack(
            moves["upSmash"], pose(20, 20, -12, ((10, 105, 18), (20, 90, 4)), ((56, 100, 12), (66, 104, 12))),
            (pose(-4, -4, -16, ((10, 95, 24), (174, 2, -6)), ((-14, 4, 8), (12, 4, 8)), up=3, toes=-25, twist=-14),
             pose(-6, -6, -18, ((10, 95, 26), (180, 2, -6)), ((-14, 4, 8), (12, 4, 8)), up=3, toes=-25, twist=-14))),
        # Thunder Clap: a stomp, with the blade driven into the ground.
        "downSmash": attack(
            moves["downSmash"], pose(-10, -8, 0, ((178, 30, 8), (130, 40, 10)), ((70, 100, 12), (-4, 8, 10)), up=2),
            (pose(34, 24, -34, ((92, 4, 2), (20, 60, 40)), ((58, 100, 18), (62, 104, 18))),
             pose(38, 26, -38, ((88, 4, 2), (10, 60, 44)), ((62, 106, 18), (66, 108, 18)))),
            (pose(38, 26, -38, ((88, 4, 2), (10, 60, 44)), ((62, 106, 18), (66, 108, 18))),
             pose(38, 26, -38, ((88, 4, 2), (10, 60, 44)), ((62, 106, 18), (66, 108, 18)))), recover=STAND),
        "neutralSpecial": special(
            moves["neutralSpecial"], (slam["from"] - 5, coil), (slam["from"] - 2, coil), (slam["from"], shove),
            (slam["to"] + 3, {**shove, "hips": 26, "along": 5}), settle=STAND),
        "sideSpecial": special(
            moves["sideSpecial"], (run["from"] - 3, {**BRACE, "hips": 4, "along": -3}), (run["from"] - 1, {**BRACE, "hips": 6, "along": -3}),
            *[(tick, rush[i % 8]) for i, tick in enumerate(range(run["from"], run["to"] + 1, 2))],
            (run["to"] + 5, pose(-12, -6, 4, ((30, 40, 30), (50, 40, 10)), ((48, 14, 8), (10, 54, 10)), toes=12)), (stop - 1, STAND),
            (stop, bump), (stop + 3, bump), settle=STAND),
        "upSpecial": special(
            moves["upSpecial"], (leap[1]["from"] - 3, {**john.SQUAT, "arms": ((60, 90, 20), (20, 80, 4))}), (leap[1]["from"], soar), (leap[2]["to"], soar),
            (slam_down["from"], plunge), (slam_down["land"], crash), (slam_down["land"] + 9, crash), settle=STAND),
        "downSpecial": special(
            moves["downSpecial"], (guard["from"], BRACE), (guard["to"] - 2, {**BRACE, "chest": 15}), (guard["to"] + 6, {**STAND, "hips": 12, "head": 8}),
            (guard["done"] - 1, STAND), (guard["done"], shaken), (guard["done"] + 3, shaken), settle=STAND),
    }
    for name in RAISED:
        animations[name]["keys"] = [(tick, {**key, "arms": ((key["arms"][0][0] * 0.3, 105, 16), key["arms"][1])})
                                    for tick, key in animations[name]["keys"]]
    for name, animation in animations.items():
        animation["props"] = ["shield"] if name in EMPTY else ["shield", "blade"]
    return animations


PORTRAIT = pose(0, 2, 0, look=-16)
PORTRAIT_VIEW = (3, 41, 48)
PORTRAIT_PROPS = []

WINNER = pose(-4, -4, 0, ((150, 30, 34), (64, 30, 10)), ((-10, 6, 12), (18, 12, 12)), twist=-6, look=-14)
WINNER_VIEW = (4, 36, 104)
WINNER_PROPS = ["planted", "mug"]
