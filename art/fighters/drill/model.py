"""Drill Bit: a stocky carpenter with a hard hat, a big beard and too many tools.

Pure green is where the game puts the player's colour: on the plaid shirt and the band of the hat. Parts of a prop are
only drawn in the animations that name it.
"""
import math

import bmesh
from mathutils import Matrix, Vector

from rig import add_part, box, capsule, ellipsoid, outline_material, toon_material, tube

FACE = Vector((4, 0, 45))
RADII = Vector((9.4, 9.8, 9.2))

# Broad, with short legs and heavy arms.
BONES = {
    "hips": ((0, 0, 18), (0, 0, 22)),
    "chest": ((0, 0, 22), (1, 0, 36)),
    "head": ((2, 0, 37), (2, 0, 60)),
    "prop": ((0, 0, 0), (0, 0, 10)),  # For what stands on the ground.
}
for _side, _y in (("R", -1), ("L", 1)):
    BONES |= {
        f"arm.{_side}": ((0, 11 * _y, 34), (0, 12.5 * _y, 23.5)),
        f"forearm.{_side}": ((0, 12.5 * _y, 23.5), (0, 12.5 * _y, 13)),
        f"thigh.{_side}": ((0, 5 * _y, 18), (0, 5.6 * _y, 10.5)),
        f"shin.{_side}": ((0, 5.6 * _y, 10.5), (0, 5.6 * _y, 3)),
        f"foot.{_side}": ((0, 5.6 * _y, 3), (7, 5.6 * _y, 3)),
    }

# The tip of the pencil, which glows once they have measured.
SPOT = ("head", (14.5, -11.6, 50.4))


def build(armature):
    shirt = toon_material("Shirt", "00ff00", shade=0.62)
    check = toon_material("Check", "009400", shade=0.62)
    thread = toon_material("Thread", "f6eeda", shade=0.75)
    skin = toon_material("Skin", "e0a679", shade=0.76)
    nose = toon_material("Nose", "d98d68", shade=0.85)
    beard = toon_material("Beard", "8a4522", shade=0.62)
    hat = toon_material("Hat", "f3bb2b", shade=0.72)
    scuff = toon_material("Scuffs", "b98418", shade=0.9)
    jeans = toon_material("Jeans", "3d5573", shade=0.6)
    boot = toon_material("Boots", "a9733d", shade=0.64)
    sole = toon_material("Soles", "3b2c26", shade=0.8)
    leather = toon_material("Leather", "7a4727", shade=0.64)
    pouch = toon_material("Pouch", "9a6236", shade=0.66)
    dark = toon_material("Dark", "15181b", shade=1)
    rubber = toon_material("Rubber", "2b3034", shade=0.7)
    lens = toon_material("Lens", "cfeef2", shade=0.92)
    steel = toon_material("Steel", "b9c2c8", shade=0.62)
    wood = toon_material("Wood", "dcae6c", shade=0.72)
    grain = toon_material("Grain", "b9854a", shade=0.9)
    red = toon_material("Red", "cf3b2c", shade=0.66)
    yellow = toon_material("Yellow", "ffd23c", shade=0.8)
    orange = toon_material("Orange", "ee7a24", shade=0.66)
    pink = toon_material("Rubber end", "f09aa8", shade=0.85)
    line = (outline_material(), 1.15)

    def part(name, bone, material, shape, outlined=True, prop=None):
        add_part(armature, name, bone, material, line if outlined else None, shape, prop)

    # The body, in a plaid shirt.
    part("Hips", "hips", jeans, capsule((0, 0, 17), (0, 0, 20), 8.6, 8.8, width=1.22))
    part("Belly", "chest", shirt, capsule((0.8, 0, 23), (0.4, 0, 32), 10, 8.8, width=1.25))
    for z, radius in ((23.5, 10.05), (29, 9.45), (34, 8.85)):
        part(f"Check {z}", "chest", check, hoop(0.7, z, radius, 1.25, 1.1), False)
        part(f"Thread {z}", "chest", thread, hoop(0.7, z + 2.5, radius - 0.2, 1.25, 0.35), False)
    for turn in (-82, -50, -18, 18, 50):
        angle = math.radians(turn)
        points = [(0.7 + r * math.cos(angle), 1.25 * r * math.sin(angle), z)
                  for z, r in ((19, 9.5), (22, 10.1), (26, 9.85), (30, 9.35), (34, 8.9), (37, 8))]
        part(f"Stripe {turn}", "chest", check, tube(points, 0.95), False)

    # Too many tools.
    part("Belt", "hips", leather, hoop(0, 18.2, 9, 1.24, 2.0))
    part("Buckle", "hips", yellow, box((10, 0, 18.4), (1.2, 2.6, 2), 0.5))
    for i, (turn, tools) in enumerate(((-62, (red, yellow)), (-106, (steel, orange)), (62, (red, steel)))):
        out = Vector((math.cos(math.radians(turn)), 1.24 * math.sin(math.radians(turn)), 0))
        middle = out * 10.4 + Vector((0, 0, 14.6))
        for j, color in enumerate(tools):
            side = Vector((-out.y, out.x, 0)).normalized() * (j * 3.6 - 1.8)
            part(f"Tool {i}{j}", "hips", color, capsule(middle + side + Vector((0, 0, 3)), middle + side + Vector((0, 0, 8.2 - j)), 1.3, 1.5))
        part(f"Pouch {i}", "hips", pouch, ellipsoid(middle, (3.6, 4, 4.4)))

    # The head: mostly a beard and a hat.
    part("Head", "head", skin, ellipsoid(FACE, RADII))
    lumps = [(6, 0, 34.5, 7.4), (9.6, 0, 36.6, 5.6), (7.4, -5.2, 36.8, 5), (7.4, 5.2, 36.8, 5), (9, 0, 31, 4.6),
             (4, -8, 40, 3.9), (4, 8, 40, 3.9), (1.6, -8.8, 43.8, 2.8), (1.6, 8.8, 43.8, 2.8)]
    part("Beard", "head", beard, heap(lumps))
    for y in (-1, 1):
        part(f"Moustache {y}", "head", beard, capsule((13.4, 1.2 * y, 40.6), (11.6, 6.4 * y, 39.2), 2.1, 1.3))
    part("Mouth", "head", dark, ellipsoid((14.6, 0, 37.8), (0.8, 2.2, 0.9)), False)
    part("Nose", "head", nose, ellipsoid((14.6, 0, 43), (2.9, 2.7, 2.5)))
    for y in (-10, 10):
        part(f"Ear {y}", "head", skin, ellipsoid((3, y, 45), (2, 1.6, 2.8)))

    # Goggles, which make the eyes look large.
    part("Strap", "head", rubber, hoop(4, 47, 9.5, 1.04, 1.3), False)
    for y in (-4.4, 4.4):
        middle = on_face(y, 47, 0.7)
        part(f"Goggle {y}", "head", rubber, ellipsoid(middle, (1.7, 4.4, 3.9)))
        part(f"Lens {y}", "head", lens, ellipsoid(middle + Vector((0.9, 0, 0)), (1.3, 3.4, 2.9)), False)
        part(f"Pupil {y}", "head", dark, ellipsoid(middle + Vector((1.9, 0.3, -0.2)), (0.7, 1.2, 1.5)), False)
        part(f"Brow {y}", "head", beard, tube([middle + Vector((1.2, -3.6 * y / 4.4, 3.3)), middle + Vector((1.2, 3 * y / 4.4, 4.4))], 1.1), False)

    part("Hat", "head", hat, dome(Vector((2.6, 0, 50)), (11.4, 11.6, 10.4)))
    part("Brim", "head", hat, capsule((3.4, 0, 50.4), (5.6, 0, 50.2), 1.5, 1.5))
    part("Hat edge", "head", hat, disc(Vector((4.6, 0, 50.3)), 13.6, 12.4, 1.0))
    part("Hat band", "head", shirt, hoop(2.6, 52.6, 11.3, 1.02, 1.0), False)
    for y in (-4, 0, 4):
        ridge = [(2.6 + 11.6 * math.sin(a), y * 0.9, 50 + 10.7 * math.cos(a) - abs(y) * 0.16)
                 for a in [math.radians(d) for d in range(-60, 61, 20)]]
        part(f"Ridge {y}", "head", hat, tube(ridge, 1.05), False)
    for i, points in enumerate((((6.5, -9.6, 55.5), (8.8, -8.4, 56.6)), ((3, -10.4, 56.4), (4.6, -10, 57.6)), ((11, -6.6, 54.6), (11.6, -4.4, 55.8)))):
        part(f"Scuff {i}", "head", scuff, tube(points, 0.6), False)

    part("Pencil", "head", yellow, capsule((-3.5, -11, 47), (10.5, -11.5, 49.7), 1.15, 1.15))
    part("Pencil wood", "head", wood, capsule((10.5, -11.5, 49.7), (13, -11.6, 50.2), 1.1, 0.7), False)
    part("Pencil tip", "head", dark, ellipsoid((13.6, -11.6, 50.3), (1.1, 0.7, 0.7)), False)
    part("Pencil end", "head", pink, capsule((-5, -11, 46.7), (-3.9, -11, 46.9), 1.2, 1.2), False)

    for side, y in (("R", -1), ("L", 1)):
        part(f"Sleeve {side}", f"arm.{side}", shirt, capsule((0, 11 * y, 33.5), (0, 12.5 * y, 24), 5.2, 4.9))
        part(f"Sleeve check {side}", f"arm.{side}", check, hoop(0, 28.5, 5.05, 1, 1.0, 11.8 * y), False)
        part(f"Rolled sleeve {side}", f"forearm.{side}", check, hoop(0, 22.6, 4.2, 1, 1.5, 12.5 * y))
        part(f"Forearm {side}", f"forearm.{side}", skin, capsule((0, 12.5 * y, 23), (0, 12.5 * y, 16), 4.1, 3.5))
        part(f"Hand {side}", f"forearm.{side}", skin, ellipsoid((0.4, 12.5 * y, 11.6), (4.9, 4.4, 4.7)))
        part(f"Thigh {side}", f"thigh.{side}", jeans, capsule((0, 5 * y, 17), (0, 5.6 * y, 10.5), 5.6, 4.9))
        part(f"Shin {side}", f"shin.{side}", jeans, capsule((0, 5.6 * y, 10.5), (0, 5.6 * y, 5.5), 4.9, 4.8))
        part(f"Sole {side}", f"foot.{side}", sole, capsule((-2, 5.6 * y, 1.9), (7, 5.6 * y, 1.9), 2.3, 2.3, width=2.1))
        part(f"Boot {side}", f"foot.{side}", boot, capsule((-0.8, 5.6 * y, 4.8), (6.2, 5.6 * y, 4.3), 4.7, 4.4, width=1.1))

    def prop(name, *parts):
        for i, (bone, material, shape, *flat) in enumerate(parts):
            part(f"{name} {i}", bone, material, shape, not flat, name)

    # Whatever is in the right hand continues the arm, which hangs down here. So up in the picture is along X for
    # what points forward, and the front of it is at the bottom.
    hand = "forearm.R"
    prop("hammer",
         (hand, wood, capsule((0.5, -12.5, 15), (0.5, -12.5, -5), 1.5, 1.3)),
         (hand, steel, box((-1, -12.5, -6.5), (5.6, 2.6, 2.6), 0.9)),
         (hand, steel, tube([(4.5, -12.5, -6.5), (8, -12.5, -5.4), (10, -12.5, -2.6)], 1.3)))
    prop("plank",
         (hand, wood, box((0.5, -12.5, -19), (4, 2.2, 34), 0.5)),
         (hand, grain, tube([(1.8, -14.9, 10), (1.2, -14.9, -18), (2, -14.9, -50)], 0.4), True),
         (hand, grain, tube([(-1.4, -14.9, 6), (-0.8, -14.9, -22), (-1.6, -14.9, -49)], 0.4), True),
         (hand, grain, ring(Vector((0.4, -14.8, -32)), 1.6, 0.45), True))
    blade = Vector((3, -11.5, -11))
    prop("saw",
         (hand, steel, blade_shape(blade, 13, 20)),
         (hand, dark, ellipsoid(blade + Vector((0, -1.1, 0)), (2.2, 0.8, 2.2)), True),
         (hand, orange, guard(blade, 10.4, 3.2)),
         (hand, rubber, capsule((0.5, -12.5, 14), (0.5, -12.5, 8), 2.4, 2.4)))
    prop("toolbox",
         (hand, red, box((1, 0, -1), (12, 11, 7.4), 1.4)),
         (hand, steel, box((-5.4, 0, -1), (0.9, 11.4, 7.7), 0.4)),
         (hand, steel, box((-9, -11, -1), (2.4, 0.9, 1.9), 0.4)),
         (hand, rubber, tube([(-11, -5, -1), (-15, -5, -1), (-15, 5, -1), (-11, 5, -1)], 1.3)))
    prop("nailgun",
         (hand, orange, box((4, -12.5, 5), (4, 3, 9), 1.4)),
         (hand, rubber, capsule((-1.5, -12.5, 11), (3, -12.5, 10), 2.3, 2.3)),
         (hand, steel, box((4, -12.5, -6.5), (1.8, 1.6, 3.4), 0.5)),
         (hand, steel, box((-5, -12.5, -1), (7, 1.4, 1.9), 0.5)))
    prop("drill",
         (hand, orange, box((3, -9, 2), (6.4, 5.4, 11), 2.4)),
         (hand, rubber, box((3, -9, 2), (3.4, 5.7, 7), 1.2), True),
         (hand, rubber, box((-9, -9, 9), (4, 4.6, 5.4), 1)),
         (hand, steel, capsule((3, -9, -10), (3, -9, -15), 5, 3.8)))
    # Three pictures of the turning bit, which take turns.
    for turn in range(3):
        prop(f"bit{turn}",
             (hand, steel, cone(Vector((3, -9, -15)), 6.4, 30)),
             (hand, rubber, spiral(Vector((3, -9, -16)), 6.6, 27, math.tau * turn / 3), True))
    prop("tape",
         (hand, yellow, box((3, -12.5, 7), (5, 3.2, 5), 1.6)),
         (hand, dark, ellipsoid((3, -15.6, 7), (2.6, 0.7, 2.6)), True))
    prop("blade",
         (hand, yellow, box((-1.4, -12.5, -17), (0.7, 2.4, 20), 0.3)),
         *[(hand, dark, box((-1.4, -14.9, -z), (0.9, 0.3, 0.5), 0.1), True) for z in range(0, 37, 6)],
         (hand, steel, box((-3, -12.5, -37.4), (2.4, 2.4, 0.7), 0.3)))
    # A spirit level, which lies on the ground.
    prop("level",
         ("prop", red, box((24, -4, 2.2), (15, 1.9, 2.4), 0.6)),
         ("prop", yellow, capsule((21.5, -5.6, 2.6), (26.5, -5.6, 2.6), 1.5, 1.5), True),
         ("prop", dark, ellipsoid((26, -7, 3), (0.9, 0.5, 0.8)), True))

    # The pride of their life. Nothing about it is straight.
    lean = Matrix.Rotation(math.radians(11), 3, "Y")
    def crooked(shape, angle, at):
        turn = Matrix.Rotation(math.radians(angle), 3, "Y")

        def fill(bm):
            shape(bm)
            for vert in bm.verts:
                vert.co = lean @ (turn @ vert.co + Vector(at))
        return fill
    prop("birdhouse",
         ("prop", grain, crooked(capsule((0, 0, 0), (0, 0, 27), 2.4, 2.1), 0, (25, 0, 0))),
         ("prop", wood, crooked(box((0, 0, 0), (10, 9, 10), 0.6), -7, (25, 0, 37))),
         ("prop", dark, crooked(ellipsoid((0, -9, 1), (4, 0.7, 4.4)), -7, (26, 0, 37)), True),
         ("prop", grain, crooked(capsule((0, -9, -6), (0, -14, -6), 1, 1), -7, (26, 0, 37))),
         ("prop", red, crooked(box((0, 0, 0), (11, 11.5, 1.5), 0.4), -48, (18, 0, 51))),
         ("prop", red, crooked(box((0, 0, 0), (9.5, 11.5, 1.5), 0.4), 35, (33, 0, 49))),
         ("prop", steel, crooked(capsule((0, -10, 0), (1.5, -12, 4), 0.7, 0.9), 0, (17, 0, 41))),
         ("prop", steel, crooked(capsule((0, -10, 0), (-1.5, -12, 4), 0.7, 0.9), 0, (33, 0, 31))),
         ("prop", grain, crooked(box((0, -9.6, 0), (6, 0.7, 1.6), 0.3), 24, (31, 0, 43))))


def on_face(y, z, above):
    """A place on the front of the face, or a little above its surface."""
    left = 1 - (y / RADII.y) ** 2 - ((z - FACE.z) / RADII.z) ** 2
    return Vector((FACE.x + RADII.x * math.sqrt(max(0, left)) + above, y, z))


def hoop(x, z, radius, width, thickness, y=0):
    """A band around a body or a limb. Width stretches it along Y."""
    return tube([(x + radius * math.cos(a), y + radius * width * math.sin(a), z)
                 for a in [math.tau * i / 28 for i in range(29)]], thickness)


def ring(middle, radius, thickness):
    """A circle that faces the camera."""
    return tube([middle + Vector((radius * math.cos(a), 0, radius * math.sin(a)))
                 for a in [math.tau * i / 14 for i in range(15)]], thickness)


def heap(balls):
    """Several balls as one part, so that the outline goes around all of them. Each is x, y, z and its radius."""
    def fill(bm):
        for x, y, z, radius in balls:
            made = bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=radius)
            bmesh.ops.translate(bm, verts=made["verts"], vec=(x, y, z))
    return fill


def dome(middle, radii):
    """The upper half of an ellipsoid."""
    def fill(bm):
        bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=18, radius=1)
        for vert in bm.verts:
            vert.co = middle + Vector((vert.co.x * radii[0], vert.co.y * radii[1], max(vert.co.z, -0.08) * radii[2]))
    return fill


def disc(middle, depth, width, height):
    """A flat, round plate."""
    return ellipsoid(middle, (depth, width, height))


def cylinder(middle, radius, half, teeth=0):
    """A wheel that faces the camera, with or without teeth."""
    def fill(bm):
        count = teeth * 2 or 32
        rims = []
        for y in (-half, half):
            rims.append([bm.verts.new(middle + Vector((
                radius * (0.86 if teeth and i % 2 else 1) * math.cos(math.tau * i / count), y,
                radius * (0.86 if teeth and i % 2 else 1) * math.sin(math.tau * i / count)))) for i in range(count)])
        front, back = rims
        for i in range(count):
            j = (i + 1) % count
            bm.faces.new((front[i], front[j], back[j], back[i]))
        bm.faces.new(front)
        bm.faces.new(back)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return fill


def blade_shape(middle, radius, teeth):
    return cylinder(middle, radius, 0.7, teeth)


def guard(middle, radius, half):
    """The half of a saw that covers its blade, on the side of the hand."""
    def fill(bm):
        cylinder(middle, radius, half)(bm)
        for vert in bm.verts:
            vert.co.z = max(vert.co.z, middle.z + 1.5)
    return fill


def cone(base, radius, length):
    """A bit that points down and ends in a tip."""
    def fill(bm):
        bmesh.ops.create_cone(bm, cap_ends=True, segments=24, radius1=0.3, radius2=radius, depth=length)
        for vert in bm.verts:
            vert.co = base + Vector((vert.co.x, vert.co.y, vert.co.z - length / 2))
    return fill


def spiral(base, radius, length, start, turns=3.2, steps=72):
    """The groove around a bit."""
    points = []
    for i in range(steps + 1):
        part = i / steps
        angle = start + math.tau * turns * part
        out = radius * (1 - part)
        points.append(base + Vector((out * math.cos(angle), out * math.sin(angle), -length * part)))
    return tube(points, 1.15, segments=6)
