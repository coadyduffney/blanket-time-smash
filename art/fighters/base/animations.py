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
HANG = pose(-4, -4, -14, ((158, 14, 2), (166, 10, 2)), ((-10, 30, 4), (8, 42, 4)), toes=-35, along=9)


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


def create(moves):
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
        "hurt": once(12, 3, (0, HURT), (12, {**HURT, "chest": -30, "arms": both(80, 14, 52)})),
        "tumble": loop(32, 2, *[(4 * i, {**HURT, "flip": -45 * i, "chest": -8}) for i in range(8)]),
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
    }


# The close-up for the damage panels: the pose, then the middle of the picture and its size in units.
PORTRAIT = pose(2, 4, -2, look=-22)
PORTRAIT_VIEW = (2, 46, 36)

# The soles touch the ground in these. In the others, the body stays at its normal height.
GROUNDED = {
    "idle", "walk", "run", "dash", "skid", "crouch", "squat", "land", "jab", "dashAttack", "forwardTilt", "upTilt",
    "downTilt", "forwardSmash", "upSmash", "downSmash", "shield", "shieldDrop", "dodgeRoll", "spotDodge", "dizzy",
}

# While somersaulting in these, whatever is lowest touches the ground.
ROLLING = {"roll", "dodgeRoll"}
