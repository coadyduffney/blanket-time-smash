"""Every animation of Moss Guy. Whatever suits him as it is comes from the base fighter."""
import importlib.util
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[3]
_spec = importlib.util.spec_from_file_location(
    "base_animations", ROOT / "art" / "fighters" / "base" / "animations.py")
john = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(john)
both, loop, once, special = john.both, john.loop, john.once, john.special

GROUNDED = john.GROUNDED | {"lieDown", "lounge"}
ROLLING = john.ROLLING | {"lieDown", "lounge", "downSmash"}

# He needs more room than most, to lie down and to swing his coat.
VIEW = (-100, -55, 110, 130)

DROOP = -14
# How high his ears fly in what comes from the base fighter.
EARS = {"fall": 26, "helpless": 34, "jump": -34, "downAir": 40, "hurt": 20, "tumble": 24, "run": 6, "shield": -30,
        "land": -32, "crouch": -26}


def pose(*angles, ears=DROOP, **rest):
    return {**john.pose(*angles, **rest), "ears": ears}


FEET = ((-8, 12, 8), (20, 14, 8))
GLASS = (26, 82, 2)
STAND = pose(-6, 2, 4, (GLASS, (10, 24, 10)), FEET, twist=-8)
BREATHE = pose(-8, 4, 2, ((22, 86, 2), (6, 28, 10)), ((-10, 18, 8), (22, 20, 8)), twist=-8, ears=-20)
SIP = pose(-2, 8, 10, ((52, 62, -16), (8, 26, 10)), FEET, twist=-4, ears=-8)
LYING = pose(0, 30, 22, ((14, 36, 4), (-34, 20, 26)), ((8, 6, 6), (46, 76, 10)), flip=-74, ears=-20)
FLOP = pose(-4, -8, -6, ((92, 4, 70), (92, 4, 70)), ((34, 4, 30), (34, 4, 30)), flip=-84, ears=30)


def attack(move, *poses, **rest):
    return john.attack(move, *poses, **{"recover": STAND, **rest})


def create(moves):
    flick = moves["neutralSpecial"]["shot"]["at"]
    kick = moves["sideSpecial"]["hits"][0]
    vine = moves["upSpecial"]["vine"]
    rip = moves["downSpecial"]["smack"]["at"]
    cough = moves["downSpecial"]["hits"][0]["from"]

    stroll = [{**step, "arms": (GLASS, step["arms"][1]), "twist": step["twist"] * 0.6}
              for step in john.stride(-7, 24, 44, 20, 20, 0.6)]
    chug = pose(-12, -12, -18, ((84, 76, -18), (-10, 40, 16)), FEET, twist=-4)
    zoom = pose(34, 16, -34, ((-62, 16, 20), (-70, 16, 20)), ((-54, 20, 4), (64, 66, 4)), twist=10, ears=-46)
    zoom_on = {**zoom, "legs": ((58, 70, 4), (-50, 24, 4)), "twist": -10}
    yawn = pose(-10, -14, -14, ((160, 30, 62), (150, 40, 50)), FEET, ears=24)
    slump = pose(20, 26, 22, both(6, 8, 6), ((6, 30, 8), (24, 34, 8)), ears=-36)
    cast = pose(4, 4, -14, ((142, 2, 2), (20, 40, 20)), ((-20, 20, 8), (26, 30, 8)), twist=38, toes=-20, ears=10)
    pulled = pose(18, 8, -20, ((162, 0, 2), (70, 40, 10)), ((-30, 24, 6), (-12, 40, 6)), twist=14, toes=-40, ears=-40)
    bong = pose(4, 4, 0, ((34, 62, -6), (40, 70, -6)), FEET, twist=-4)
    hit = pose(2, 10, 12, ((58, 62, -18), (62, 70, -12)), FEET, twist=-2, ears=-4)
    hold_in = pose(-10, -14, -16, ((30, 60, 4), (40, 60, 10)), FEET, ears=22)
    hack = pose(28, 24, 0, ((20, 60, 12), (64, 112, -8)), ((-16, 30, 10), (34, 40, 10)), ears=34)
    buddy = pose(6, 4, -4, ((104, 6, 16), (20, 30, 10)), ((-18, 10, 8), (28, 22, 8)), twist=24)
    squeeze = pose(0, 4, -4, ((92, 50, -6), (64, 50, 0)), FEET, twist=8)

    # John's specials are made for his own moves, and all of them are replaced here.
    base = json.loads((ROOT / "src" / "Bts.Sim" / "Content" / "base-moves.json").read_text("utf-8"))
    usual = john.create(moves | {name: base[name] for name in base if name.endswith("Special")})
    own = {
        "idle": dict(loop(168, 4, (0, STAND), (28, BREATHE), (56, STAND), (84, SIP), (116, {**SIP, "ears": -20}), (140, STAND)),
                     props=["glass"]),
        "walk": dict(john.cycle(44, 3, stroll), props=["glass"]),
        "run": john.cycle(26, 2, john.stride(-4, 44, 88, 40, 36, 1.8)),
        "lieDown": dict(once(20, 1, (0, STAND), (8, pose(-10, 10, 10, (GLASS, (-30, 20, 20)), ((60, 90, 8), (70, 90, 10)), flip=-14)),
                             (20, LYING)), props=["glass"]),
        "lounge": dict(loop(168, 5, (0, LYING), (40, {**LYING, "chest": 33, "ears": -8}), (76, LYING),
                            (96, {**LYING, "arms": ((24, 70, -14), LYING["arms"][1]), "head": 28}),
                            (128, {**LYING, "arms": ((24, 70, -14), LYING["arms"][1]), "head": 28, "ears": -6})), props=["glass"]),
        "grab": john.reach(moves["grab"], pose(-4, 0, 0, ((-16, 30, 40), (10, 24, 10)), FEET, twist=-26), buddy, squeeze),
        "dashGrab": john.reach(moves["dashGrab"], pose(10, 8, -8, ((-16, 30, 40), (10, 24, 10)), FEET, twist=-26),
                               {**buddy, "hips": 22, "legs": ((-40, 10, 6), (46, 42, 6))}, squeeze),
        # He does not even look.
        "jab": attack(
            moves["jab"], pose(-4, 0, 4, ((44, 118, -24), (10, 24, 10)), FEET, twist=-16, look=-6),
            (pose(-2, 0, 0, ((92, 4, 2), (4, 24, 12)), FEET, twist=36, look=-26),
             pose(-4, 0, 0, ((98, 6, 8), (2, 24, 12)), FEET, twist=42, look=-34))),
        "forwardSmash": dict(attack(
            moves["forwardSmash"],
            pose(-16, -12, 10, ((236, 10, 20), (40, 50, 14)), ((-26, 30, 10), (32, 18, 10)), twist=-54, ears=0),
            (pose(14, 10, -14, ((138, 0, 6), (-40, 40, 24)), ((-38, 10, 8), (44, 42, 8)), twist=34, along=4, ears=-34),
             pose(24, 16, -22, ((116, 0, -6), (-54, 40, 24)), ((-42, 10, 8), (48, 50, 8)), twist=58, along=6, ears=-40))),
            props=["swung"]),
        "upSmash": attack(
            moves["upSmash"], pose(16, 20, 16, both(-20, 30, 16), ((46, 84, 10), (56, 88, 10)), ears=-52),
            (pose(-2, -4, -10, both(20, 20, 24), ((-10, 4, 6), (12, 4, 6)), up=2, toes=-20, ears=78),
             pose(-4, -6, -12, both(26, 20, 28), ((-10, 4, 6), (12, 4, 6)), up=2, toes=-20, ears=92))),
        "downSmash": dict(attack(
            moves["downSmash"], pose(-10, -6, -6, both(120, 20, 40), ((-10, 10, 10), (14, 10, 10)), toes=14, ears=24),
            (FLOP, {**FLOP, "arms": both(88, 4, 82)}), (FLOP, {**FLOP, "arms": both(88, 4, 82)}))),
        "neutralSpecial": dict(special(
            moves["neutralSpecial"],
            (flick * 0.55, pose(4, 6, 0, ((-46, 20, 10), (16, 30, 12)), FEET, twist=-34)),
            (flick - 3, pose(4, 6, 0, ((-52, 20, 10), (16, 30, 12)), FEET, twist=-36)),
            (flick, pose(0, 0, -8, ((84, 10, 0), (-6, 30, 14)), ((-22, 10, 8), (30, 24, 8)), twist=22)),
            (flick + 5, pose(-8, -4, -8, ((124, 20, 4), (-10, 30, 16)), ((-22, 10, 8), (26, 18, 8)), twist=28, ears=4)),
            settle=STAND), props=[("clump", 2, flick - 1)]),
        "sideSpecial": dict(special(
            moves["sideSpecial"],
            (6, chug), (kick["from"] - 5, {**chug, "chest": -18, "ears": 4}), (kick["from"] - 2, {**STAND, "ears": 50}),
            (kick["from"], zoom), (kick["from"] + 3, zoom_on), (kick["from"] + 6, zoom), (kick["from"] + 9, zoom_on),
            (kick["to"], zoom), (kick["to"] + 6, slump), (kick["to"] + 14, yawn), (kick["to"] + 25, yawn),
            settle=STAND), props=[("glass", 0, kick["from"] - 4), ("yawn", kick["to"] + 9, kick["to"] + 28),
                                  ("wide", kick["from"] - 4, kick["to"] + 2)]),
        "upSpecial": special(
            moves["upSpecial"],
            (vine["from"] * 0.6, pose(10, 14, -6, ((-40, 40, 16), (30, 40, 14)), ((40, 70, 8), (54, 76, 8)), twist=-30, ears=-34)),
            (vine["from"] - 2, pose(10, 14, -6, ((-44, 40, 16), (30, 40, 14)), ((40, 70, 8), (54, 76, 8)), twist=-30, ears=-34)),
            (vine["from"], cast), (vine["to"], cast), (vine["pull"], pulled), (vine["pull"] + 7, {**john.RISE, "ears": 10}),
            settle={**john.LIMP, "ears": EARS["helpless"]}),
        "downSpecial": dict(special(
            moves["downSpecial"],
            (10, bong), (16, hit), (rip - 2, {**hit, "chest": 4, "ears": 12}), (rip + 4, hold_in), (cough - 3, hold_in),
            (cough, hack), (cough + 6, {**hack, "hips": 14, "chest": 8, "ears": -10}),
            (cough + 11, {**hack, "hips": 24, "ears": 14}), (cough + 17, {**hack, "hips": 12, "chest": 6}),
            settle=STAND), props=[("bong", 5, cough - 4), ("yawn", cough - 1, cough + 12)]),
    }
    animations = usual | own
    for name, animation in animations.items():
        for _, key in animation["keys"]:
            key.setdefault("ears", EARS.get(name, DROOP))
        animation["props"] = with_usual(name, animation.get("props", []))
    return animations


def with_usual(name, props):
    """Adds his coat and his sleepy face to the props, unless the others take their place for a while."""
    named = [prop if isinstance(prop, str) else prop[0] for prop in props]
    face = [prop for prop in props if not isinstance(prop, str) and prop[0] in ("yawn", "wide")]
    props = list(props) + ([] if "swung" in named else ["worn"])
    if not face:
        return props + ["calm"]
    tick = 0
    for _, first, last in sorted(face, key=lambda prop: prop[1]):
        props.append(("calm", tick, first - 1))
        tick = last + 1
    return props + [("calm", tick, 9999)]


PORTRAIT = pose(0, 2, 4, look=-16, ears=-16)
PORTRAIT_VIEW = (4, 51, 47)
PORTRAIT_PROPS = ["worn", "calm"]

WINNER = {**LYING, "arms": ((56, 4, 6), LYING["arms"][1]), "head": 16, "look": -12, "ears": -4}
WINNER_VIEW = (4, 24, 104)
WINNER_PROPS = ["worn", "calm", "glass"]
WINNER_ROLLING = True
