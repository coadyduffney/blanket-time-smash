"""Anne: an elderly lady in a coffee shop uniform, and everything she hits people with.

Pure green is where the game puts the player's colour: on the visor, the apron and the band of her cups.
Parts of a prop are only drawn in the animations that name it.
"""
import math

import bmesh
from mathutils import Vector

from rig import add_part, box, capsule, ellipsoid, outline_material, toon_material, tube

FACE = Vector((8, 0, 42))
RADII = Vector((9.6, 9.6, 9.6))

# Shorter than John, and hunched.
BONES = {
    "hips": ((0, 0, 17), (0, 0, 21)),
    "chest": ((0, 0, 21), (5, 0, 32)),
    "head": ((6, 0, 34), (6, 0, 54)),
    "prop": ((0, 0, 0), (0, 0, 10)),  # For what stands on the ground. Nothing she does moves it.
}
for _side, _y in (("R", -1), ("L", 1)):
    BONES |= {
        f"arm.{_side}": ((3, 8 * _y, 30), (3, 9 * _y, 21)),
        f"forearm.{_side}": ((3, 9 * _y, 21), (3, 9 * _y, 12)),
        f"thigh.{_side}": ((0, 4.3 * _y, 17), (0, 4.6 * _y, 10)),
        f"shin.{_side}": ((0, 4.6 * _y, 10), (0, 4.6 * _y, 3)),
        f"foot.{_side}": ((0, 4.6 * _y, 3), (7, 4.6 * _y, 3)),
    }

# She only smokes on her break.
SMOKE = ("head", (25, -4.2, 38.6), "crate")


def build(armature):
    shirt = toon_material("Shirt", "7a4b32", shade=0.66)
    apron = toon_material("Apron", "00ff00", shade=0.55)
    skin = toon_material("Skin", "f2c9a6", shade=0.8)
    blush = toon_material("Blush", "e89a84", shade=0.95)
    hair = toon_material("Hair", "d5d6de", shade=0.72)
    trousers = toon_material("Trousers", "2f333d", shade=0.6)
    shoe = toon_material("Shoes", "f3ead2")
    sole = toon_material("Soles", "8b8f96")
    dark = toon_material("Dark", "15181b", shade=1)
    white = toon_material("White", "fffaf0", shade=0.9)
    frame = toon_material("Frame", "8c2f52", shade=0.8)
    lips = toon_material("Lips", "b23a3a", shade=1)
    metal = toon_material("Metal", "b9bec6", shade=0.68)
    ball = toon_material("Tennis balls", "f0e02c", shade=0.8)
    bag = toon_material("Bag", "8a3c6b", shade=0.66)
    gold = toon_material("Gold", "f2bf45", shade=0.8)
    coffee = toon_material("Coffee", "5b3219", shade=0.7)
    crate = toon_material("Crate", "3f6fb5", shade=0.62)
    pink = toon_material("Icing", "f28bb0", shade=0.85)
    dough = toon_material("Dough", "d79a55", shade=0.75)
    ember = toon_material("Ember", "ff5a1f", shade=1)
    line = (outline_material(), 1.15)

    def part(name, bone, material, shape, outlined=True, prop=None):
        add_part(armature, name, bone, material, line if outlined else None, shape, prop)

    part("Belly", "hips", shirt, capsule((0, 0, 18.5), (0.6, 0, 22), 8, 8, width=1.1))
    part("Chest", "chest", shirt, capsule((1, 0, 22.5), (4, 0, 28.5), 7.9, 7, width=1.16))
    part("Hump", "chest", shirt, ellipsoid((-0.5, 0, 28), (7, 7.6, 6.2)))
    part("Apron skirt", "hips", apron, capsule((3.4, 0, 12.4), (3.2, 0, 20.5), 6.6, 6.4, width=1.34))
    part("Apron", "chest", apron, capsule((3.6, 0, 21), (6.8, 0, 27), 6.0, 5.0, width=1.16), False)
    for y in (-1, 1):
        part(f"Strap {y}", "chest", apron, tube([(10, 3.6 * y, 29.4), (7.6, 5.6 * y, 33), (2, 5.6 * y, 35)], 1.1), False)
    part("Badge", "chest", pink, ring(Vector((11.9, 0, 27)), 1.9, 1.0), False)

    part("Head", "head", skin, ellipsoid(FACE, RADII))
    part("Nose", "head", skin, ellipsoid((18.2, 0, 40.2), (2.1, 1.9, 1.9)))
    for y in (-5.8, 5.8):
        part(f"Cheek {y}", "head", blush, ellipsoid(on_face(y, 37.6, -0.3), (0.9, 1.9, 1.5)), False)
    part("Mouth", "head", lips, tube([on_face(y, 35.1 + 0.07 * y * y, 0.1) for y in (-3, -1.5, 0, 1.5, 3)], 0.7), False)

    # A perm is a heap of curls. They leave the face free.
    curls = [Vector((0, 0, 1))]
    for level, count in ((58, 6), (28, 10), (0, 10), (-28, 9)):
        for i in range(count):
            turn = math.tau * (i + 0.5 * (level == 28 or level == -28)) / count
            curls.append(Vector((math.cos(math.radians(level)) * math.cos(turn),
                                 math.cos(math.radians(level)) * math.sin(turn), math.sin(math.radians(level)))))
    for i, out in enumerate(curls):
        if out.x > 0.35 and out.z < 0.75:
            continue
        middle = Vector((5, 0, 44.5)) + Vector((out.x * 8.6, out.y * 9.4, out.z * 9))
        part(f"Curl {i}", "head", hair, ellipsoid(middle, (4.3, 4.3, 4.1)))

    part("Visor band", "head", apron, band(Vector((7, 0, 48.6)), 10, 10.4, 1.9))
    part("Visor", "head", apron, brim(Vector((13.5, 0, 48.4)), (9.5, 9.6, 1.5), 12))
    for y in (-4.5, 4.5):
        middle = on_face(y, 42.4, 0.9)
        part(f"Lens {y}", "head", white, ellipsoid(middle, (1.1, 3.9, 3.7)), False)
        part(f"Pupil {y}", "head", dark, ellipsoid(middle + Vector((1.0, 0.2, -0.3)), (0.8, 1.3, 1.7)), False)
        part(f"Rim {y}", "head", frame,
             tube([middle + Vector((0.3, 4 * math.cos(a), 3.8 * math.sin(a)))
                   for a in [math.tau * i / 18 for i in range(19)]], 0.75), False)
    part("Bridge", "head", frame, tube([on_face(-0.9, 42.8, 1.6), on_face(0.9, 42.8, 1.6)], 0.9), False)
    for y, side in ((-8.3, -1), (8.3, 1)):
        part(f"Temple {y}", "head", frame,
             tube([on_face(y, 42.8, 0.9), (8, 10.2 * side, 43)], 0.8), False)

    part("Ear cup", "head", dark, ellipsoid((6.5, -10.4, 41.5), (3.1, 1.9, 3.5)))
    part("Microphone", "head", dark, tube([(7.5, -11, 39.5), (12, -10.2, 35.8), (16.4, -6, 34.4)], 0.65), False)
    part("Foam", "head", dark, ellipsoid((17, -5.2, 34.4), (1.5, 1.5, 1.3)), False)

    for side, y in (("R", -1), ("L", 1)):
        part(f"Sleeve {side}", f"arm.{side}", shirt, capsule((3, 8 * y, 29.5), (3, 9 * y, 23), 4.2, 4.3))
        part(f"Arm {side}", f"forearm.{side}", skin, capsule((3, 9 * y, 21.5), (3, 9 * y, 15), 2.9, 2.6))
        part(f"Hand {side}", f"forearm.{side}", skin, ellipsoid((3.3, 9 * y, 11), (3.9, 3.6, 4)))
        part(f"Thigh {side}", f"thigh.{side}", trousers, capsule((0, 4.3 * y, 16.5), (0, 4.6 * y, 10), 4.7, 4.1))
        part(f"Shin {side}", f"shin.{side}", trousers, capsule((0, 4.6 * y, 10), (0, 4.6 * y, 5), 4.1, 3.9))
        part(f"Sole {side}", f"foot.{side}", sole, capsule((-2, 4.6 * y, 1.9), (6.5, 4.6 * y, 1.9), 2.3, 2.3, width=2))
        part(f"Shoe {side}", f"foot.{side}", shoe, capsule((-1, 4.6 * y, 4.8), (5.8, 4.6 * y, 4.2), 4.4, 3.8, width=1.1))

    def prop(name, *parts):
        for i, (bone, material, shape) in enumerate(parts):
            part(f"{name} {i}", bone, material, shape, prop=name)

    # Whatever is in her right hand continues her arm, which hangs down here.
    hand = "forearm.R"
    prop("bag",
         (hand, dark, tube([(3, -9, 11), (-1.5, -9, 4.5), (-2.6, -9, 0)], 0.9)),
         (hand, dark, tube([(3, -9, 11), (7.5, -9, 4.5), (8.6, -9, 0)], 0.9)),
         (hand, bag, box((3, -9, -6), (9, 4.2, 6.4), 2.4)),
         (hand, gold, ellipsoid((3, -13.4, -2), (1.9, 1.2, 1.6))))
    prop("tray",
         (hand, metal, ellipsoid((3, -9, -1), (12.5, 1.3, 11))),
         (hand, pink, ring(Vector((-1.8, -11, 3)), 2.5, 1.7, "y")),
         (hand, coffee, ring(Vector((8, -11, 1)), 2.5, 1.7, "y")),
         (hand, dough, ring(Vector((1.5, -11, -6)), 2.5, 1.7, "y")))
    prop("cup",
         (hand, white, capsule((3, -9, 9.5), (3, -9, 3), 2.6, 3.5)),
         (hand, apron, capsule((3, -9, 7.4), (3, -9, 5.4), 3.3, 3.6)),
         (hand, coffee, capsule((3, -9, 1.8), (3, -9, 0.6), 3.9, 3.2)))
    prop("pot",
         (hand, dark, tube([(3, -9, 11), (-3, -8, 8), (-4, -7, 3), (0, -6, 0)], 1.3)),
         (hand, coffee, ellipsoid((4, -5, 2), (7.2, 7.2, 6.4))),
         (hand, metal, capsule((4, -5, -3.6), (4, -5, -5.6), 4.4, 4)),
         (hand, dark, capsule((4, -5, 8), (4, -5, 9), 3.6, 3)))

    rails = []
    for y in (-10.5, 10.5):
        rails += [("prop", metal, tube([(24, y, 3), (21, y, 24.5), (11.5, y, 25.5), (8.5, y, 3)], 1.15)),
                  ("prop", dark, tube([(18.5, y, 25.2), (11.5, y, 25.8)], 1.75)),
                  ("prop", ball, ellipsoid((24, y, 2.9), (2.9, 2.9, 2.9))),
                  ("prop", ball, ellipsoid((8.5, y, 2.9), (2.9, 2.9, 2.9)))]
    prop("walker", *rails,
         ("prop", metal, tube([(21.8, -10.5, 19), (21.8, 10.5, 19)], 1.0)),
         ("prop", metal, tube([(23, -10.5, 11), (23, 10.5, 11)], 1.0)))

    holes = [("prop", dark, box((x, -10.4, z), (2, 0.4, 0.9), 0.2)) for x in (-5.5, 0, 5.5) for z in (3.6, 7)]
    holes += [("prop", dark, box((10.4, y, z), (0.4, 2, 0.9), 0.2)) for y in (-5.5, 0, 5.5) for z in (3.6, 7)]
    prop("crate", ("prop", crate, box((0, 0, 5.2), (10, 10, 5.2), 0.9)))
    for i, (bone, material, shape) in enumerate(holes):
        part(f"Hole {i}", bone, material, shape, False, "crate")
    part("Cigarette", "head", white, tube([(17.4, -1.8, 35.8), (23.4, -3.7, 38)], 0.95), prop="crate")
    part("Ember", "head", ember, ellipsoid((24, -3.9, 38.2), (1.3, 1.3, 1.3)), False, "crate")


def on_face(y, z, above):
    """A place on the front of the face, or a little above its surface."""
    left = 1 - (y / RADII.y) ** 2 - ((z - FACE.z) / RADII.z) ** 2
    return Vector((FACE.x + RADII.x * math.sqrt(max(0, left)) + above, y, z))


def ring(middle, radius, thickness, facing="x"):
    """A donut. It faces along X, or sideways along Y."""
    def point(a):
        side, up = radius * math.cos(a), radius * math.sin(a)
        return middle + Vector((0, side, up) if facing == "x" else (side, 0, up))
    return tube([point(math.tau * i / 14) for i in range(15)], thickness)


def band(middle, depth, width, height):
    """A flat strip around the head."""
    def fill(bm):
        bmesh.ops.create_cone(bm, cap_ends=True, segments=36, radius1=1, radius2=1, depth=2)
        for vert in bm.verts:
            vert.co = middle + Vector((vert.co.x * depth, vert.co.y * width, vert.co.z * height))
    return fill


def brim(middle, radii, down):
    """The front half of a flat ellipse, which slopes downwards."""
    slope = math.tan(math.radians(down))

    def fill(bm):
        bmesh.ops.create_uvsphere(bm, u_segments=28, v_segments=12, radius=1)
        for vert in bm.verts:
            x = max(vert.co.x, -0.1) * radii[0]
            vert.co = middle + Vector((x, vert.co.y * radii[1], vert.co.z * radii[2] - x * slope))
    return fill
