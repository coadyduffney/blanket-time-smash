"""Every animation of the base fighter, as key poses at game ticks (60 a second).

Attacks take their timing from the move data that the game itself uses, so a retuned move only needs a re-render.
Angles are in degrees and point forward when positive. R is the arm or leg nearest to the camera.
"""


def pose(hips=0, chest=0, head=0, arms=None, legs=None, *, twist=0, turn=0, flip=0, up=0, along=0, toes=0, look=0):
    """One key pose.

    arms: for R then L, (shoulder forward, elbow bend, shoulder outward).
    legs: for R then L, (hip forward, knee bend, hip outward). Feet stay level, and toes tilts them.
    twist turns the chest away from the camera, turn the whole body, and flip somersaults forward.
    up and along move the whole body.
    """
    return dict(hips=hips, chest=chest, head=head, arms=arms or ((8, 20, 10), (8, 20, 10)),
                legs=legs or ((0, 0, 4), (0, 0, 4)), twist=twist, turn=turn, flip=flip, up=up, along=along,
                toes=toes, look=look)


def both(*limb):
    return limb, limb


STAND = pose(4, 6, -6, ((35, 75, 14), (20, 85, 14)), ((-10, 14, 8), (22, 16, 8)), twist=-8)
BREATHE = pose(5, 9, -8, ((30, 80, 16), (15, 90, 16)), ((-12, 20, 8), (24, 24, 8)), twist=-8)
SQUAT = pose(22, 24, -24, ((-35, 30, 22), (-25, 30, 22)), ((48, 92, 10), (62, 96, 10)))
CROUCH = pose(24, 30, -34, ((45, 95, 18), (35, 100, 18)), ((62, 112, 14), (78, 116, 14)))
RISE = pose(-4, -6, 2, ((-30, 35, 38), (-25, 35, 38)), ((-18, 40, 4), (42, 78, 4)), toes=-30)
FALL = pose(4, 4, 8, ((70, 30, 55), (70, 30, 55)), ((-8, 32, 10), (26, 48, 10)), toes=-25)
LIMP = pose(14, 22, 26, ((20, 8, 30), (20, 8, 30)), ((4, 26, 12), (14, 30, 12)), toes=-40)
HURT = pose(-14, -24, -18, ((62, 18, 40), (70, 18, 40)), ((34, 26, 12), (52, 22, 12)), toes=20)
TUCK = pose(40, 42, 24, ((60, 100, 10), (60, 100, 10)), ((92, 118, 6), (98, 122, 6)))
GUARD = pose(16, 20, -14, ((72, 118, -6), (78, 112, -6)), ((-14, 52, 12), (44, 58, 12)), twist=-6)
DIZZY = pose(6, 12, 20, ((6, 14, 16), (6, 14, 16)), ((-8, 20, 12), (18, 26, 12)))
HOLD = pose(8, 8, -8, ((84, 14, 2), (78, 18, 2)), ((-18, 16, 8), (26, 20, 8)), twist=4)
HELD = pose(-8, -6, 14, ((52, 96, 26), (60, 90, 26)), ((10, 34, 8), (-6, 42, 8)), toes=-30, up=2)
HANG = pose(-4, -4, -14, ((158, 14, 2), (166, 10, 2)), ((-10, 30, 4), (8, 42, 4)), toes=-35, along=9)

# Flat on the back, thrown down and then at rest.
FLOP = pose(-4, -8, -6, both(92, 4, 70), both(38, 8, 26), flip=-84)
LYING = pose(0, 6, 8, ((26, 20, 50), (40, 30, 56)), ((10, 10, 14), (44, 70, 12)), flip=-84)
SWEEP = pose(-6, 20, -16, ((-52, 14, 20), (30, 90, 16)), ((88, 6, 2), (66, 116, 12)), toes=-20)


def loop(length, step, *keys):
    return dict(length=length, loop=True, ticks=list(range(0, length, step)), keys=[*keys, (length, keys[0][1])])


def once(length, step, *keys):
    return dict(length=length, loop=False, ticks=list(range(0, length, step)), keys=list(keys))


def stride(lean, swing, knee, arm, elbow, bob):
    """A walk or run cycle, as eight poses over one unit of time."""
    poses = []
    cycle = [(1.0, 0.15, 0), (0.55, 0.35, -1), (0.0, 0.2, 0), (-0.6, 0.15, 1),
             (-1.0, 0.45, 0), (-0.55, 1.0, -1), (0.1, 1.0, 0), (0.8, 0.55, 1)]
    for i in range(8):
        near, far = cycle[i], cycle[(i + 4) % 8]
        poses.append(pose(
            lean, lean * 0.8, -lean,
            ((-near[0] * arm, elbow, 8), (-far[0] * arm, elbow, 8)),
            ((near[0] * swing + lean * 0.4, near[1] * knee, 2), (far[0] * swing + lean * 0.4, far[1] * knee, 2)),
            twist=near[0] * 14, up=near[2] * bob, toes=-near[0] * 4))
    return poses


def cycle(length, step, poses):
    return loop(length, step, *[(length * i / len(poses), p) for i, p in enumerate(poses)])


def attack(move, windup, *strikes, recover=STAND, settle=None):
    """Wind up, hold, strike when the hit area appears, and come back.

    Each strike is (pose at first contact, pose that it carries through to), one for each hit area in turn.
    """
    hits = move["hits"]
    first, last = hits[0]["from"], hits[-1]["to"]
    ready = move.get("chargeAt") or max(1, round(first * 0.55))
    keys = [(0, recover), (ready, windup), (max(ready, first - 2), windup)]
    for hit, (contact, carry) in zip(hits, strikes):
        keys += [(hit["from"], contact), (hit["to"], carry)]
    end = move["ticks"]
    keys += [(last + (end - last) * 0.35, settle or strikes[-1][1]), (end - 1, recover)]
    ticks = list(range(0, last + 2)) + list(range(last + 2, end, 3))
    return dict(length=end, loop=False, ticks=ticks, keys=keys)


def reach(move, windup, out, closed):
    """Snatch forward while the grab can catch someone, and then pull back empty hands."""
    first, last, end = move["grab"]["from"], move["grab"]["to"], move["ticks"]
    keys = [(0, STAND), (first * 0.5, windup), (first, out), (last, closed),
            (last + (end - last) * 0.4, closed), (end - 1, STAND)]
    return dict(length=end, loop=False, ticks=[*range(0, last + 2), *range(last + 2, end, 3)], keys=keys)


def let_go(move, windup, release, carry):
    """Take the victim along, and let go of them at the tick of the throw."""
    at, end = move["throw"]["at"], move["ticks"]
    done = {**STAND, "turn": carry["turn"] if carry["turn"] % 360 == 0 else 360}
    keys = [(0, HOLD), (at * 0.55, windup), (at, release), (at + 4, carry), (at + (end - at) * 0.5, carry), (end - 1, done)]
    return dict(length=end, loop=False, ticks=[*range(0, at + 5), *range(at + 5, end, 3)], keys=keys)


def special(move, *keys, settle=STAND):
    """Every tick is drawn up to the last action, and every third one while getting back to normal."""
    end, last = move["ticks"], keys[-1][0]
    return dict(length=end, loop=False, ticks=[*range(0, last + 1), *range(last + 1, end, 3)],
                keys=[(0, STAND), *keys, (end - 1, settle)])


def create(moves):
    throw = moves["neutralSpecial"]["shot"]["at"]
    drop = moves["downSpecial"]["shot"]["at"]
    bash = moves["sideSpecial"]["hits"][0]
    leap = moves["upSpecial"]["rush"][1]
    back_kick, front_kick = moves["getUpAttack"]["hits"]
    ledge_attack = moves["ledgeAttack"]
    ledge_hit = ledge_attack["hits"][0]
    charge = pose(38, 22, -42, ((76, 124, 12), (64, 120, 14)), ((-58, 14, 4), (62, 78, 4)), twist=36)
    soar = pose(-4, -8, -14, ((176, 6, 8), (30, 40, 34)), ((-10, 10, 4), (46, 92, 4)), toes=-45)
    snatch = pose(14, 14, -14, ((40, 70, 24), (40, 70, 24)), ((-20, 20, 8), (34, 34, 8)))
    grasp = pose(22, 18, -24, ((120, 4, 12), (114, 6, 12)), ((-34, 10, 8), (42, 40, 8)))
    lunge = pose(30, 20, -32, ((130, 4, 12), (124, 6, 12)), ((-46, 10, 6), (54, 52, 6)), along=4)
    spin = [pose(8, 6, 0, both(88, 4, 78), ((-6, 14, 12), (16, 50, 12)), turn=angle, toes=-20)
            for angle in (-60, 120, 300, 480)]
    return {
        "idle": loop(48, 4, (0, STAND), (24, BREATHE)),
        "walk": cycle(36, 3, stride(5, 26, 48, 22, 30, 0.6)),
        "run": cycle(22, 2, stride(20, 50, 100, 62, 88, 1.8)),
        "dash": once(12, 2, (0, STAND),
                     (3, pose(34, 24, -32, ((-62, 40, 14), (52, 80, 8)), ((-48, 30, 2), (62, 58, 2)))),
                     (12, pose(24, 18, -24, ((50, 88, 8), (-50, 88, 8)), ((44, 40, 2), (-38, 60, 2))))),
        "skid": once(7, 2, (0, pose(-16, -10, 6, ((50, 40, 30), (-40, 30, 34)), ((52, 12, 4), (20, 62, 6)), toes=14)),
                     (7, pose(-10, -4, 4, ((40, 50, 24), (-30, 40, 30)), ((46, 22, 4), (10, 50, 6)), toes=8))),
        "crouch": once(6, 2, (0, SQUAT), (3, CROUCH), (6, CROUCH)),
        "squat": once(3, 1, (0, STAND), (2, SQUAT), (3, SQUAT)),
        "land": once(12, 2, (0, SQUAT), (4, CROUCH), (12, STAND)),
        "jump": once(20, 3, (0, pose(0, -4, 0, ((130, 20, 20), (120, 20, 20)), ((-22, 10, 2), (-4, 16, 2)), toes=-50)),
                     (8, RISE), (20, RISE)),
        "airJump": once(20, 2, (0, RISE), (5, {**TUCK, "flip": 90}), (13, {**TUCK, "flip": 290}), (18, {**RISE, "flip": 360}),
                        (20, {**RISE, "flip": 360})),
        "fall": loop(24, 4, (0, FALL), (12, pose(6, 4, 8, ((84, 24, 60), (84, 24, 60)), ((-4, 38, 10), (22, 54, 10)), toes=-25))),
        "airDodge": once(28, 3, (0, RISE), (3, pose(10, 16, 10, both(50, 130, -4), ((40, 84, 2), (58, 92, 2)), turn=40)),
                         (14, pose(14, 20, 14, both(54, 134, -6), ((48, 92, 2), (62, 98, 2)), turn=360)),
                         (28, {**FALL, "turn": 360})),
        "helpless": loop(32, 4, (0, LIMP), (16, {**LIMP, "chest": 28, "arms": both(32, 10, 42)})),
        "hang": loop(48, 6, (0, HANG), (24, {**HANG, "legs": ((6, 36, 4), (-8, 30, 4))})),
        "climb": once(20, 2, (0, HANG), (6, pose(18, 14, -10, both(60, 20, 10), ((50, 96, 6), (-6, 40, 6)))), (12, CROUCH), (20, STAND)),
        "roll": once(30, 2, (0, HANG), (9, TUCK), (10, {**TUCK, "flip": 20}), (25, {**TUCK, "flip": 360}), (30, {**STAND, "flip": 360})),
        "shield": loop(40, 5, (0, GUARD), (20, {**GUARD, "chest": 24, "head": -18})),
        "shieldDrop": once(7, 2, (0, GUARD), (7, STAND)),
        "dodgeRoll": once(30, 1, (0, GUARD), (4, TUCK), (23, {**TUCK, "flip": -360}), (30, {**STAND, "flip": -360})),
        "spotDodge": once(24, 2, (0, GUARD),
                          (5, pose(-16, -14, 8, ((-30, 60, 30), (40, 70, 30)), ((20, 40, 8), (-8, 30, 8)), turn=75)),
                          (16, pose(-20, -16, 8, ((-36, 60, 34), (46, 70, 34)), ((24, 44, 8), (-10, 34, 8)), turn=85)),
                          (24, STAND)),
        "dizzy": loop(64, 4, (0, {**DIZZY, "hips": -6, "twist": -14}), (16, {**DIZZY, "head": 30}),
                      (32, {**DIZZY, "hips": 14, "twist": 14}), (48, {**DIZZY, "head": 6, "chest": 2})),
        "down": once(26, 1, (0, FLOP), (4, {**FLOP, "legs": both(66, 20, 24), "arms": both(120, 10, 60)}), (9, FLOP),
                     (13, {**FLOP, "legs": both(30, 12, 22)}), (18, LYING), (26, LYING)),
        "getUp": once(30, 2, (0, LYING), (8, pose(4, 30, 20, both(-34, 20, 24), ((52, 70, 12), (66, 92, 12)), flip=-52)),
                      (16, {**CROUCH, "flip": -10}), (20, {**CROUCH, "flip": 0}), (30, STAND)),
        "getUpRoll": once(35, 1, (0, LYING), (5, {**TUCK, "flip": -100}), (26, {**TUCK, "flip": -340}),
                          (29, {**CROUCH, "flip": -360}), (35, {**STAND, "flip": -360})),
        "getUpAttack": dict(
            length=moves["getUpAttack"]["ticks"], loop=False,
            ticks=[*range(0, front_kick["to"] + 2), *range(front_kick["to"] + 2, moves["getUpAttack"]["ticks"], 3)],
            keys=[
                (0, LYING), (8, pose(10, 30, 10, both(-34, 20, 24), ((60, 90, 12), (74, 110, 12)), flip=-40)),
                (14, {**SWEEP, "legs": ((70, 110, 8), (66, 116, 12)), "turn": 110}),
                (back_kick["from"], {**SWEEP, "turn": 180}), (back_kick["to"], {**SWEEP, "turn": 200}),
                (front_kick["from"], {**SWEEP, "turn": 350}), (front_kick["to"], {**SWEEP, "turn": 368}),
                (front_kick["to"] + 9, {**CROUCH, "turn": 360}), (moves["getUpAttack"]["ticks"] - 1, {**STAND, "turn": 360}),
            ]),
        "tech": once(26, 1, (0, {**FLOP, "flip": -66}), (3, {**TUCK, "flip": -70}), (11, {**TUCK, "flip": -10}),
                     (13, {**CROUCH, "flip": 0}), (26, STAND)),
        "techRoll": once(40, 1, (0, {**FLOP, "flip": -66}), (3, {**TUCK, "flip": -90}), (29, {**TUCK, "flip": -340}),
                         (32, {**CROUCH, "flip": -360}), (40, {**STAND, "flip": -360})),
        "hurt": once(12, 3, (0, HURT), (12, {**HURT, "chest": -30, "arms": both(80, 14, 52)})),
        "tumble": loop(32, 2, *[(4 * i, {**HURT, "flip": -45 * i, "chest": -8}) for i in range(8)]),
        "hold": loop(40, 5, (0, HOLD), (20, {**HOLD, "chest": 11, "head": -11})),
        "held": loop(16, 2, (0, HELD), (8, {**HELD, "legs": ((-8, 44, 8), (14, 32, 8)), "head": 6})),
        "release": once(20, 2, (0, pose(-18, -14, 8, both(64, 20, 34), ((44, 20, 6), (-14, 20, 8)), toes=12)), (20, STAND)),
        "grab": reach(moves["grab"], snatch, grasp, {**grasp, "arms": both(104, 40, -6)}),
        "dashGrab": reach(moves["dashGrab"], {**snatch, "hips": 24}, lunge, {**lunge, "arms": both(112, 40, -6)}),
        "pummel": dict(length=moves["pummel"]["ticks"], loop=False, ticks=list(range(moves["pummel"]["ticks"])), keys=[
            (0, HOLD), (moves["pummel"]["pummel"]["at"] - 2, {**HOLD, "hips": -4, "legs": ((-44, 70, 4), (20, 16, 8))}),
            (moves["pummel"]["pummel"]["at"], {**HOLD, "hips": -10, "chest": 16, "legs": ((84, 104, 2), (8, 10, 8))}),
            (moves["pummel"]["pummel"]["at"] + 3, {**HOLD, "hips": -8, "chest": 14, "legs": ((78, 104, 2), (8, 10, 8))}),
            (moves["pummel"]["ticks"] - 1, HOLD)]),
        "forwardThrow": let_go(
            moves["forwardThrow"],
            pose(-14, -8, 8, ((70, 60, 4), (66, 60, 4)), ((-20, 34, 8), (30, 14, 8)), twist=-24),
            pose(20, 18, -22, both(128, 2, 6), ((-36, 10, 8), (44, 42, 8)), twist=10),
            pose(28, 22, -28, both(122, 2, 14), ((-40, 10, 8), (48, 50, 8)), twist=14)),
        "backThrow": let_go(
            moves["backThrow"],
            {**HOLD, "hips": -6, "turn": 60},
            pose(18, 16, -18, both(122, 2, 6), ((-30, 10, 8), (40, 40, 8)), turn=180),
            pose(28, 22, -26, both(114, 2, 14), ((-38, 10, 8), (46, 48, 8)), turn=200)),
        "upThrow": let_go(
            moves["upThrow"],
            pose(24, 24, -16, both(50, 40, 6), ((50, 92, 10), (60, 96, 10))),
            pose(-6, -6, -14, both(170, 4, 8), ((-14, 4, 6), (12, 4, 6)), up=2, toes=-25),
            pose(-10, -12, -18, both(186, 4, 20), ((-14, 4, 6), (12, 4, 6)), toes=-10)),
        "downThrow": let_go(
            moves["downThrow"],
            pose(-10, -14, 4, both(140, 20, 8), ((-14, 10, 8), (16, 10, 8))),
            pose(40, 34, -40, both(50, 4, 8), ((40, 96, 10), (66, 100, 10))),
            pose(36, 30, -36, both(44, 10, 14), ((42, 96, 10), (68, 100, 10)))),
        "jab": attack(moves["jab"],
                      pose(2, 2, -2, ((-30, 110, 12), (40, 90, 10)), ((-14, 16, 8), (26, 20, 8)), twist=-26),
                      (pose(12, 12, -12, ((88, 4, 0), (20, 110, 10)), ((-26, 12, 8), (34, 30, 8)), twist=34),
                       pose(12, 12, -12, ((86, 6, 0), (18, 110, 10)), ((-26, 12, 8), (34, 30, 8)), twist=34))),
        "dashAttack": attack(moves["dashAttack"],
                             pose(26, 20, -20, ((-20, 110, 16), (-10, 110, 16)), ((40, 80, 4), (-30, 50, 4))),
                             (pose(44, 26, -44, ((66, 120, 20), (-50, 20, 18)), ((-44, 18, 4), (48, 74, 4)), twist=40),
                              pose(44, 26, -44, ((64, 120, 20), (-56, 20, 18)), ((-52, 14, 4), (54, 70, 4)), twist=40))),
        "forwardTilt": attack(moves["forwardTilt"],
                              pose(-10, -4, 6, ((40, 90, 14), (-20, 60, 20)), ((70, 112, 4), (-6, 14, 6)), twist=-14),
                              (pose(-26, -12, 24, ((-40, 40, 26), (40, 70, 20)), ((98, 2, 2), (4, 10, 8)), twist=10, toes=-10),
                               pose(-26, -12, 24, ((-44, 40, 26), (40, 70, 20)), ((94, 6, 2), (4, 10, 8)), twist=10, toes=-10))),
        "upTilt": attack(moves["upTilt"],
                         pose(20, 20, -14, ((20, 40, 16), (30, 90, 12)), ((34, 66, 10), (48, 70, 10)), twist=-20),
                         (pose(-2, -6, -12, ((130, 12, 6), (-20, 50, 20)), ((-12, 6, 8), (16, 8, 8)), twist=24),
                          pose(-8, -12, -14, ((215, 10, 6), (-28, 50, 20)), ((-12, 6, 8), (16, 8, 8)), twist=6))),
        "downTilt": attack(moves["downTilt"],
                           pose(18, 24, -30, ((-30, 50, 20), (40, 90, 16)), ((88, 130, 8), (70, 112, 12))),
                           (pose(-6, 20, -16, ((-52, 14, 20), (30, 90, 16)), ((88, 6, 2), (66, 116, 12)), toes=-20),
                            pose(-6, 20, -16, ((-52, 14, 20), (30, 90, 16)), ((84, 8, 2), (66, 116, 12)), toes=-20)),
                           recover=CROUCH),
        "forwardSmash": attack(moves["forwardSmash"],
                               pose(-12, -14, 10, ((-96, 62, 20), (60, 60, 14)), ((-34, 44, 10), (34, 22, 10)), twist=-46),
                               (pose(26, 22, -28, ((92, 0, -2), (-50, 50, 22)), ((-46, 8, 8), (50, 54, 8)), twist=52, along=6),
                                pose(30, 26, -32, ((84, 2, -2), (-56, 50, 22)), ((-48, 8, 8), (52, 58, 8)), twist=56, along=6))),
        "upSmash": attack(moves["upSmash"],
                          pose(26, 30, -12, ((-40, 50, 20), (-30, 50, 20)), ((62, 110, 12), (74, 112, 12))),
                          (pose(-4, -4, -16, ((172, 4, 8), (178, 4, 8)), ((-16, 4, 6), (12, 4, 6)), up=3, toes=-25),
                           pose(-8, -10, -20, ((196, 6, 10), (200, 6, 10)), ((-16, 4, 6), (12, 4, 6)), up=2, toes=-25))),
        "downSmash": attack(moves["downSmash"],
                            pose(16, 20, -20, ((60, 110, 14), (50, 110, 14)), ((64, 116, 14), (72, 116, 14)), twist=-20),
                            (pose(4, 10, -10, ((-50, 10, 40), (30, 30, 50)), ((84, 4, 2), (60, 110, 14)), toes=-10),
                             pose(4, 10, -10, ((-50, 10, 40), (30, 30, 50)), ((80, 6, 2), (60, 110, 14)), toes=-10)),
                            (pose(16, 10, -18, ((60, 20, 40), (-20, 30, 50)), ((-82, 4, 2), (66, 112, 14)), toes=-10),
                             pose(16, 10, -18, ((60, 20, 40), (-20, 30, 50)), ((-78, 6, 2), (66, 112, 14)), toes=-10)),
                            recover=CROUCH),
        "neutralAir": attack(moves["neutralAir"], pose(20, 20, 0, both(40, 120, 10), ((60, 100, 4), (70, 104, 4))),
                             (spin[0], spin[1]), (spin[1], spin[3]), recover=FALL, settle={**FALL, "turn": 360}),
        "forwardAir": attack(moves["forwardAir"],
                             pose(-16, -20, 4, ((190, 30, 10), (196, 30, 10)), ((-30, 70, 6), (-10, 80, 6)), toes=-40),
                             (pose(18, 20, -14, ((104, 4, 2), (108, 4, 2)), ((34, 40, 6), (50, 50, 6)), toes=-20),
                              pose(30, 30, -18, ((46, 6, 2), (50, 6, 2)), ((30, 40, 6), (44, 50, 6)), toes=-20)),
                             recover=FALL),
        "backAir": attack(moves["backAir"],
                          pose(20, 20, -10, ((40, 90, 14), (40, 90, 14)), ((70, 112, 4), (50, 90, 4))),
                          (pose(44, 14, -40, ((40, 40, 30), (70, 30, 30)), ((-58, 2, 2), (50, 90, 4)), toes=-30),
                           pose(44, 14, -40, ((40, 40, 30), (70, 30, 30)), ((-56, 4, 2), (50, 90, 4)), toes=-30)),
                          recover=FALL),
        "upAir": attack(moves["upAir"],
                        pose(10, 10, -10, ((-20, 40, 30), (-10, 40, 30)), ((40, 90, 4), (20, 60, 4))),
                        (pose(-46, -14, 26, ((-40, 20, 40), (-40, 20, 40)), ((92, 4, 2), (10, 60, 6)), toes=-30),
                         pose(-64, -16, 26, ((-46, 20, 44), (-46, 20, 44)), ((150, 6, 2), (20, 60, 6)), toes=-30)),
                        recover=FALL),
        "downAir": attack(moves["downAir"],
                          pose(10, 14, 10, both(120, 40, 30), ((86, 128, 6), (90, 130, 6)), up=4),
                          (pose(-2, 2, 18, both(150, 20, 36), ((2, 0, 2), (6, 0, 2)), toes=-30),
                           pose(-2, 2, 18, both(156, 20, 36), ((2, 2, 2), (6, 2, 2)), toes=-30)),
                          recover=FALL),
        "neutralSpecial": special(
            moves["neutralSpecial"],
            (throw * 0.6, pose(-16, -18, 8, ((205, 40, 12), (70, 40, 16)), ((-26, 24, 8), (36, 16, 8)), twist=-34)),
            (throw - 2, pose(-16, -18, 8, ((205, 40, 12), (70, 40, 16)), ((-26, 24, 8), (36, 16, 8)), twist=-34)),
            (throw, pose(16, 16, -18, ((104, 4, 2), (-20, 50, 20)), ((-34, 10, 8), (44, 44, 8)), twist=32)),
            (throw + 5, pose(26, 24, -26, ((46, 12, 4), (-36, 50, 22)), ((-40, 10, 8), (48, 50, 8)), twist=44))),
        "sideSpecial": special(
            moves["sideSpecial"],
            (bash["from"] - 4, pose(12, 18, -20, ((-34, 90, 18), (-20, 90, 18)), ((-34, 84, 10), (54, 62, 10)), twist=-30)),
            (bash["from"] - 1, pose(12, 18, -20, ((-34, 90, 18), (-20, 90, 18)), ((-34, 84, 10), (54, 62, 10)), twist=-30)),
            (bash["from"], charge), (bash["to"], {**charge, "hips": 42, "along": 3}),
            (bash["to"] + 8, pose(-10, -4, 2, both(50, 50, 28), ((50, 20, 6), (4, 50, 6)), toes=8))),
        "upSpecial": special(
            moves["upSpecial"],
            (leap["from"] - 2, SQUAT), (leap["from"], {**soar, "turn": 0}), (leap["to"], {**soar, "turn": 720}),
            (leap["to"] + 6, {**RISE, "turn": 720}), settle={**LIMP, "turn": 720}),
        "downSpecial": special(
            moves["downSpecial"],
            (drop * 0.5, pose(12, 14, -14, both(70, 70, 4), ((20, 50, 10), (36, 54, 10)))),
            (drop, pose(40, 34, -36, both(62, 8, 4), ((44, 92, 10), (60, 98, 10)))),
            (drop + 6, pose(40, 34, -36, both(56, 14, 12), ((44, 92, 10), (60, 98, 10))))),
        "ledgeAttack": dict(
            length=ledge_attack["ticks"], loop=False,
            ticks=[*range(0, ledge_hit["to"] + 2), *range(ledge_hit["to"] + 2, ledge_attack["ticks"], 3)],
            keys=[
                (0, HANG),
                (5, pose(18, 14, -10, both(60, 20, 10), ((50, 96, 6), (-6, 40, 6)))),
                (ledge_hit["from"] - 3, pose(22, 20, -18, ((-50, 80, 16), (55, 80, 14)), ((44, 86, 8), (62, 92, 8)), twist=-34)),
                (ledge_hit["from"], pose(24, 20, -24, ((96, 4, 0), (-40, 60, 20)), ((-38, 12, 8), (48, 52, 8)), twist=46, along=5)),
                (ledge_hit["to"], pose(28, 24, -28, ((88, 6, 0), (-46, 60, 20)), ((-40, 12, 8), (50, 56, 8)), twist=50, along=5)),
                (ledge_hit["to"] + (ledge_attack["ticks"] - ledge_hit["to"]) * 0.35,
                 pose(20, 18, -20, ((72, 24, 6), (-30, 60, 18)), ((-28, 16, 8), (38, 42, 8)), twist=32, along=2)),
                (ledge_attack["ticks"] - 1, STAND),
            ]),
    }


# The close-up for the damage panels: the pose, then the middle of the picture and its size in units.
PORTRAIT = pose(2, 4, -2, look=-22)
PORTRAIT_VIEW = (5, 46, 40)

# The large picture for the results, in the same way.
WINNER = pose(-4, -6, -4, ((158, 24, 26), (70, 110, 34)), ((-16, 8, 12), (30, 22, 12)), twist=-10, look=-14)
WINNER_VIEW = (4, 36, 92)

# The soles touch the ground in these. In the others, the body stays at its normal height.
GROUNDED = {
    "idle", "walk", "run", "dash", "skid", "crouch", "squat", "land", "jab", "dashAttack", "forwardTilt", "upTilt",
    "downTilt", "forwardSmash", "upSmash", "downSmash", "shield", "shieldDrop", "dodgeRoll", "spotDodge", "dizzy",
    "hold", "release", "grab", "dashGrab", "pummel", "forwardThrow", "backThrow", "upThrow", "downThrow",
    "neutralSpecial", "sideSpecial", "downSpecial", "down", "getUp", "getUpRoll", "getUpAttack", "tech", "techRoll",
}

# While somersaulting in these, whatever is lowest touches the ground.
ROLLING = {"roll", "dodgeRoll", "down", "getUp", "getUpRoll", "getUpAttack", "tech", "techRoll"}
