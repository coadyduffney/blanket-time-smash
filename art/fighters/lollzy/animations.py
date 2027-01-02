"""Every animation of Lollzy. Whatever suits him as it is comes from the base fighter."""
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

# His cable needs more room than most.
VIEW = (-125, -60, 135, 160)

FEET = ((-10, 12, 9), (20, 14, 9))
STAND = pose(0, 4, -2, ((24, 46, 14), (12, 52, 14)), FEET, twist=-8)
BREATHE = pose(1, 7, -4, ((20, 52, 16), (8, 58, 16)), ((-12, 18, 9), (22, 20, 9)), twist=-8)


def attack(move, *poses, **rest):
    return john.attack(move, *poses, **{"recover": STAND, **rest})


def create(moves):
    flick = moves["neutralSpecial"]["shot"]["at"]
    throw = moves["sideSpecial"]["shot"]["at"]
    climb = moves["upSpecial"]["rush"][1]
    zap = moves["upSpecial"]["hits"][1]
    sniff = moves["downSpecial"]["boost"]["at"]
    crack = moves["forwardSmash"]["hits"][0]
    clash = moves["downSmash"]["hits"][0]

    # Chin up, and the pouch goes under the lip.
    tuck = pose(-4, -2, -8, ((42, 112, -20), (8, 50, 14)), FEET, twist=-4, look=-8)
    tucked = {**tuck, "head": -12, "arms": ((47, 117, -22), (8, 50, 14))}
    thumb = pose(2, 2, -4, ((62, 96, -4), (10, 50, 14)), ((-18, 12, 9), (26, 20, 9)), twist=-16)
    flung = pose(4, 2, -8, ((98, 8, 2), (2, 50, 16)), ((-22, 10, 9), (30, 24, 9)), twist=20)
    swing = pose(-10, -8, 6, ((-70, 30, 14), (50, 40, 12)), ((-26, 30, 10), (32, 18, 10)), twist=-44)
    hurl = pose(14, 8, -14, ((112, 2, 0), (-30, 40, 20)), ((-34, 10, 8), (42, 38, 8)), twist=28, along=3)
    rungs = pose(0, -4, -18, ((164, 26, 4), (150, 50, 4)), ((40, 78, 6), (-6, 20, 6)), toes=-20)
    step = {**rungs, "arms": ((150, 50, 4), (164, 26, 4)), "legs": ((-6, 20, 6), (40, 78, 6))}
    shocked = pose(-10, -12, -12, both(150, 6, 48), both(4, 8, 40), toes=-30)
    shaking = pose(-4, -6, -4, both(136, 24, 54), both(10, 24, 34), toes=-10)
    # The key goes into the bag, and then up to the nose.
    dip = pose(8, 14, 14, ((40, 78, -30), (54, 74, -18)), FEET, twist=2, look=-6)
    dipped = {**dip, "arms": ((36, 70, -32), (56, 78, -18)), "head": 18}
    raised = pose(6, 10, 10, ((34, 112, -20), (40, 66, -6)), FEET, twist=0, look=-10)
    sniffed = pose(-6, -8, -22, ((52, 112, -20), (36, 60, 0)), FEET, twist=0, look=-10)
    wired = pose(-4, -6, -10, both(30, 110, 34), ((-16, 24, 14), (26, 24, 14)), up=0, look=-12)
    lasso = pose(8, 6, -8, ((92, 2, 0), (8, 56, 16)), ((-26, 12, 9), (34, 28, 9)), twist=26)
    reel = pose(-6, -2, 0, ((72, 34, 2), (66, 56, -12)), ((-18, 24, 9), (30, 18, 9)), twist=6)
    whirl = pose(-4, 0, -2, ((150, 30, 20), (14, 50, 14)), FEET, twist=-20)

    def grab(move, out):
        first, last = move["grab"]["from"], move["grab"]["to"]
        return dict(john.reach(move, whirl, out, reel),
                    props=[("noose", 2, first - 2), ("lasso", first - 1, last + 2), ("noose", last + 3, last + 14)])

    # John's specials are made for his own moves, and all of them are replaced here.
    base = json.loads((ROOT / "src" / "Bts.Sim" / "Content" / "base-moves.json").read_text("utf-8"))
    return john.create(moves | {name: base[name] for name in base if name.endswith("Special")}) | {
        # Left alone for a while, he has another pouch.
        "idle": dict(loop(
            420, 4, (0, STAND), (30, BREATHE), (60, STAND), (90, BREATHE), (120, STAND), (150, BREATHE), (180, STAND),
            (210, BREATHE), (240, STAND), (258, tuck), (266, tucked), (274, tuck), (282, tucked), (300, STAND),
            (330, BREATHE), (360, STAND), (390, BREATHE)), props=[("pouch", 246, 266)]),
        "walk": john.cycle(36, 3, john.stride(2, 26, 48, 24, 30, 1.0)),
        "run": john.cycle(22, 2, john.stride(16, 50, 96, 54, 80, 2.2)),
        "grab": grab(moves["grab"], lasso),
        "dashGrab": grab(moves["dashGrab"], {**lasso, "hips": 18, "legs": ((-40, 12, 8), (46, 42, 8))}),
        "forwardSmash": dict(attack(
            moves["forwardSmash"],
            pose(-14, -10, 8, ((206, 24, 18), (60, 50, 4)), ((-32, 34, 10), (34, 18, 10)), twist=-46),
            (pose(14, 8, -14, ((98, 0, 2), (-30, 40, 22)), ((-38, 10, 8), (46, 42, 8)), twist=32, along=3),
             pose(18, 10, -18, ((90, 0, 0), (-38, 40, 22)), ((-42, 10, 8), (48, 46, 8)), twist=38, along=4))),
            props=[("whipBack", 3, crack["from"] - 1), ("whip", crack["from"], crack["to"] + 2),
                   ("whipDown", crack["to"] + 3, moves["forwardSmash"]["ticks"] - 10)]),
        # The hat is there for a reason.
        "upSmash": attack(
            moves["upSmash"], pose(26, 28, 20, both(-34, 30, 20), ((54, 96, 10), (64, 100, 10))),
            (pose(-4, -6, -6, both(-46, 14, 26), ((-10, 4, 6), (12, 4, 6)), up=9, toes=-34),
             pose(-6, -8, -10, both(-52, 10, 30), ((-12, 6, 6), (10, 6, 6)), up=12, toes=-38))),
        "downSmash": dict(attack(
            moves["downSmash"], pose(-8, -8, -6, both(70, 20, 70), ((-12, 14, 14), (16, 14, 14))),
            (pose(28, 24, -26, both(58, 24, -14), ((36, 76, 20), (46, 80, 20))),
             pose(26, 22, -30, both(62, 26, -12), ((34, 72, 22), (44, 76, 22)))),
            (pose(28, 24, -26, both(58, 24, -14), ((36, 76, 20), (46, 80, 20))),
             pose(26, 22, -30, both(62, 26, -12), ((34, 72, 22), (44, 76, 22))))),
            props=[("wires", 3, clash["to"] + 14)]),
        "neutralSpecial": dict(special(
            moves["neutralSpecial"], (flick * 0.5, thumb), (flick - 2, {**thumb, "twist": -22}), (flick, flung),
            (flick + 5, flung), settle=STAND), props=[("pouch", 2, flick - 1)]),
        "sideSpecial": dict(special(
            moves["sideSpecial"], (throw * 0.55, swing), (throw - 3, {**swing, "twist": -50}), (throw, hurl),
            (throw + 8, hurl), settle=STAND), props=[("live", 2, throw - 1)]),
        "upSpecial": special(
            moves["upSpecial"],
            (climb["from"] - 2, john.SQUAT), (climb["from"], rungs), (climb["from"] + 4, step), (zap["from"] - 1, rungs),
            (zap["from"], shocked), (zap["from"] + 2, shaking), (zap["to"], shocked), (zap["to"] + 6, john.RISE),
            settle=john.LIMP),
        "downSpecial": dict(special(
            moves["downSpecial"],
            (7, dip), (11, dipped), (14, dip), (sniff - 4, raised), (sniff - 1, raised), (sniff + 1, sniffed),
            (sniff + 5, sniffed), (sniff + 10, wired), (sniff + 13, {**wired, "look": 24}), (sniff + 16, {**wired, "look": -34}),
            settle=STAND),
            props=[("baggie", 3, sniff + 6), ("key", 3, sniff + 6), ("bump", 12, sniff)]),
    }


PORTRAIT = pose(0, 2, 2, look=-18)
PORTRAIT_VIEW = (5, 52, 48)

WINNER = pose(-3, -2, 2, ((150, 16, 26), (-16, 14, 40)), ((-6, 6, 8), (26, 16, 4)), twist=-8, look=-8)
WINNER_VIEW = (-4, 46, 108)
WINNER_PROPS = ["can", "pole"]
