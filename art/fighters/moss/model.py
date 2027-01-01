"""Moss Guy: a mossy goblin in a shaggy fur coat, with his iced coffee, his bong and what grows on him.

Pure green is where the game puts the player's colour: on the stripes of his shirt and straw, and on his boots. His
skin is a dull green, which the game leaves alone. Parts of a prop are only drawn in the animations that name it. What
he usually wears is a prop too, so that he can take it off.
"""
import math

import bmesh
from mathutils import Vector

from rig import add_part, box, capsule, ellipsoid, outline_material, toon_material, tube

FACE = Vector((3, 0, 54))
RADII = Vector((9.4, 9.6, 9.8))

# Tall and lanky, with ears that move.
BONES = {
    "hips": ((0, 0, 24), (0, 0, 29)),
    "chest": ((0, 0, 28), (1, 0, 42)),
    "head": ((1, 0, 43), (1, 0, 66)),
    "ear.R": ((2, -8, 55), (0, -22, 54), "head"),
    "ear.L": ((2, 8, 55), (0, 22, 54), "head"),
}
for _side, _y in (("R", -1), ("L", 1)):
    BONES |= {
        f"arm.{_side}": ((0, 8.5 * _y, 39), (0, 10 * _y, 27)),
        f"forearm.{_side}": ((0, 10 * _y, 27), (0, 10 * _y, 15)),
        f"thigh.{_side}": ((0, 4.5 * _y, 24), (0, 5 * _y, 14)),
        f"shin.{_side}": ((0, 5 * _y, 14), (0, 5 * _y, 3)),
        f"foot.{_side}": ((0, 5 * _y, 3), (7, 5 * _y, 3)),
    }


def build(armature):
    skin = toon_material("Skin", "86b36a", shade=0.66)
    inner = toon_material("Inner ear", "b9a882", shade=0.75)
    moss = toon_material("Moss", "6b8c48", shade=0.6)
    fur = toon_material("Fur", "5c3728", shade=0.6)
    color = toon_material("Colour", "00ff00", shade=0.55)
    cream = toon_material("Cream", "f6eeda", shade=0.72)
    trousers = toon_material("Trousers", "5b4d52", shade=0.6)
    boot = toon_material("Boots", "b07a45", shade=0.66)
    sole = toon_material("Soles", "3b2c26", shade=0.8)
    dark = toon_material("Dark", "15181b", shade=1)
    eye = toon_material("Eyes", "f3c9c0", shade=0.95)
    iris = toon_material("Iris", "c23b3b", shade=1)
    cap = toon_material("Mushroom", "d8432f", shade=0.7)
    glass = toon_material("Glass", "a9dcd9", shade=0.75)
    water = toon_material("Water", "5fa7b8", shade=0.8)
    coffee = toon_material("Coffee", "c79a6b", shade=0.78)
    ember = toon_material("Ember", "ff7a1f", shade=1)
    line = (outline_material(), 1.15)

    def part(name, bone, material, shape, outlined=True, prop=None):
        add_part(armature, name, bone, material, line if outlined else None, shape, prop)

    # A striped shirt, on a body without any muscles.
    part("Hips", "hips", trousers, capsule((0, 0, 22), (0, 0, 27), 6.6, 6.6, width=1.15))
    part("Shirt", "chest", cream, capsule((0.4, 0, 28.5), (1, 0, 38), 7, 6.6, width=1.15))
    for z in (26, 31, 36, 41):
        part(f"Stripe {z}", "chest", color, hoop(0.4 + (z - 28) * 0.05, z, 7.25 if z < 40 else 6.3, 1.15, 1.25), False)
    part("Neck", "chest", skin, capsule((1, 0, 42), (1.4, 0, 46), 3.6, 3.6))

    part("Head", "head", skin, ellipsoid(FACE, RADII))
    part("Jaw", "head", skin, capsule((5.4, 0, 48.4), (6.6, 0, 47.4), 6, 5.2, width=1.2), False)
    part("Nose", "head", skin, ellipsoid((13.2, 0, 52), (2.7, 2, 2)))
    part("Mouth", "head", dark, tube([(11.2, -4.4, 47.6), (12.3, -2, 46.9), (12.5, 0.8, 47), (11.6, 3.8, 48.6)], 0.6),
         False, "calm")
    part("Yawn", "head", dark, ellipsoid((11, 0, 46.6), (2, 2.9, 3.3)), False, "yawn")
    for i, (x, y, z, size) in enumerate(((0, -3, 63, 3.6), (3.6, 1, 63.4, 3.2), (-3, 2.5, 62.6, 3.8), (-5, -4, 60, 3))):
        part(f"Head moss {i}", "head", moss, ellipsoid((x, y, z), (size, size, size * 0.62)))

    for y in (-4.3, 4.3):
        middle = on_face(y, 55.4, 0.2)
        part(f"Eye {y}", "head", eye, ellipsoid(middle, (1.3, 3.3, 3.0)), False)
        for name, size, prop, down in (("Sleepy", 1, "calm", 0.9), ("Wide", 0.75, "wide", 0)):
            at = middle + Vector((0.9, 0.3, -down))
            part(f"{name} iris {y}", "head", iris, ellipsoid(at, (0.8, 2.0 * size, 2.0 * size)), False, prop)
            part(f"{name} pupil {y}", "head", dark, ellipsoid(at + Vector((0.5, 0.1, 0)), (0.6, 1.0 * size, 1.1 * size)),
                 False, prop)
        part(f"Lid {y}", "head", skin, lid(middle + Vector((0.3, 0, 0)), (2.2, 3.9, 3.6), 0.12), False, "calm")
        part(f"Lash {y}", "head", dark,
             tube([middle + Vector((2.35 - 0.1 * d * d, d, 0.35)) for d in (-3.5, -1.8, 0, 1.8, 3.5)], 0.5), False, "calm")
        part(f"Brow {y}", "head", moss,
             tube([on_face(y - 2.8, 60.2, 0.6), on_face(y, 61, 0.6), on_face(y + 2.8, 60.2, 0.6)], 1.0), False)

    for side, y in (("R", -1), ("L", 1)):
        part(f"Ear {side}", f"ear.{side}", skin, leaf((1.5, 7 * y, 55), (-1, 25 * y, 51.5), 6.2, 1.7))
        part(f"Inner ear {side}", f"ear.{side}", inner, leaf((2.9, 9 * y, 54.8), (0.9, 21.5 * y, 52.2), 3.6, 1.3), False)

    for side, y in (("R", -1), ("L", 1)):
        part(f"Arm {side}", f"arm.{side}", skin, capsule((0, 8.5 * y, 38.5), (0, 10 * y, 27), 3.1, 2.7))
        part(f"Forearm {side}", f"forearm.{side}", skin, capsule((0, 10 * y, 27), (0, 10 * y, 17), 2.7, 2.4))
        part(f"Hand {side}", f"forearm.{side}", skin, ellipsoid((0.4, 10 * y, 13), (3.7, 3.2, 4.2)))
        part(f"Thumb {side}", f"forearm.{side}", skin, capsule((2.6, 10 * y, 14.5), (4.6, 10 * y, 11.6), 1.3, 1.1))
        part(f"Thigh {side}", f"thigh.{side}", trousers, capsule((0, 4.5 * y, 23), (0, 5 * y, 14), 4.4, 3.7))
        part(f"Shin {side}", f"shin.{side}", trousers, capsule((0, 5 * y, 14), (0, 5 * y, 7), 3.7, 3.5))
        part(f"Boot leg {side}", f"shin.{side}", boot, tufted(
            capsule((0, 5 * y, 9), (0, 5 * y, 5), 4.3, 4.3), fringe((0, 5 * y, 10.4), 3.6, 3.6, 7, -3, 1.5)))
        part(f"Cuff {side}", f"shin.{side}", color, hoop(0, 11.4, 3.9, 1, 1.2, 5 * y))
        part(f"Sole {side}", f"foot.{side}", sole, capsule((-2, 5 * y, 1.8), (7, 5 * y, 1.8), 2.1, 2.1, width=2.1))
        part(f"Boot {side}", f"foot.{side}", boot, capsule((-0.8, 5 * y, 4.8), (6.4, 5 * y, 4.3), 4.6, 4.2, width=1.08))

    # The coat hangs open. Tufts make its edges shaggy.
    part("Coat", "chest", fur, tufted(
        capsule((-4.8, 0, 27), (-3.6, 0, 38.5), 9.2, 8.2, width=1.24),
        fringe((-4.8, 0, 30), 8.6, 10.6, 11, -6, 2.8, 72), fringe((-4.4, 0, 37), 8, 9.8, 9, -5, 2.6, 80)), prop="worn")
    part("Coat skirt", "hips", fur, tufted(
        capsule((-3.8, 0, 26), (-5.2, 0, 15), 8.8, 9.2, width=1.22),
        fringe((-5, 0, 19), 8.6, 10.6, 12, -6, 2.9, 66), fringe((-5.2, 0, 11.5), 7.4, 9.4, 12, -6, 2.9, 60)), prop="worn")
    lapels = [(x, y * s, z, r) for s in (-1, 1) for x, y, z, r in (
        (3.4, 9.4, 29, 2.5), (3.8, 9.2, 33.5, 2.8), (3.6, 8.6, 38, 3.3), (0.6, 8.6, 42.2, 4.1), (-4, 6.4, 43.6, 4.4))]
    part("Collar", "chest", fur, heap([*lapels, (-6.5, 0, 44, 4.6)]), prop="worn")
    for side, y in (("R", -1), ("L", 1)):
        part(f"Sleeve {side}", f"arm.{side}", fur, tufted(
            capsule((0, 9 * y, 38), (0, 10.3 * y, 27), 5.3, 4.9), fringe((0, 9.8 * y, 32), 4.6, 4.6, 7, -4.5, 2)), prop="worn")
        part(f"Lower sleeve {side}", f"forearm.{side}", fur, tufted(
            capsule((0, 10.3 * y, 27), (0, 10.3 * y, 21), 4.9, 4.9), fringe((0, 10.3 * y, 20), 4.6, 4.6, 8, -4, 2)), prop="worn")
    for i, (x, y, z, r) in enumerate(((-1, -9.5, 43.4, 3), (-4.5, -9, 42.6, 2.6), (2, -10.2, 41.6, 2.3),
                                      (-8.6, -9.4, 27, 2.8), (-2, 9.5, 43.4, 3))):
        part(f"Coat moss {i}", "chest", moss, ellipsoid((x, y, z), (r, r, r * 0.66)), prop="worn")
    part("Stem", "chest", cream, capsule((-2.5, -9.6, 44), (-3, -10, 48), 1.3, 1.1), prop="worn")
    part("Cap", "chest", cap, lid(Vector((-3, -10, 47.6)), (4, 4, 3.6), 0), prop="worn")
    for i, (x, y, z) in enumerate(((-4.4, -12.4, 49.4), (-1.2, -12.2, 49.2), (-3, -10.6, 51))):
        part(f"Dot {i}", "chest", cream, ellipsoid((x, y, z), (0.9, 0.9, 0.9)), False, "worn")

    def prop(name, *parts):
        for i, (bone, material, shape, *outlined) in enumerate(parts):
            part(f"{name} {i}", bone, material, shape, not outlined, name)

    # What he holds upright points along X here, because his lower arm points forward while he holds it.
    hand = "forearm.R"
    prop("glass",
         (hand, glass, capsule((-4, -12.5, 13), (8, -12.5, 13), 3.2, 4)),
         (hand, coffee, capsule((-3.6, -13.2, 13), (4.6, -13.2, 13), 3.1, 3.5), False),
         (hand, cream, tube([(6, -12.5, 13), (12.5, -12.3, 15), (17, -11.6, 19)], 0.9)),
         *[(hand, color, tube([a, b], 1.05), False) for a, b in (
             ((9.6, -12.4, 14.1), (11, -12.35, 14.5)), ((13, -12.2, 15.4), (14, -12.05, 16.3)),
             ((15.3, -11.9, 17.5), (16.2, -11.7, 18.3)))])
    prop("bong",
         (hand, glass, ellipsoid((-5, -12, 13), (5.6, 5.6, 5.6))),
         (hand, water, ellipsoid((-6, -13.4, 13), (3.4, 4.6, 4.6)), False),
         (hand, glass, capsule((-1, -12, 13), (15, -12, 13), 2.5, 2.7)),
         (hand, color, hoop_x(5, -12, 13, 2.7, 0.8)),
         (hand, glass, tube([(-4, -12, 9), (1, -12, 3.5)], 1.1)),
         (hand, sole, capsule((1.2, -12, 3.2), (3, -12, 1.4), 1.6, 2.4)),
         (hand, ember, ellipsoid((3.8, -12, 0.8), (1.5, 1.8, 1.8)), False))
    prop("clump", (hand, moss, heap([(0, -10, 8, 3.6), (3, -11, 7, 3), (-3, -11, 7, 3), (0, -12, 5, 3.2)])),
         (hand, color, ellipsoid((1, -14.6, 6.6), (1.6, 1.2, 1.6))))
    prop("swung",
         (hand, fur, tufted(
             capsule((0, -10, 9), (1, -10, -17), 5, 11, width=0.5),
             [(Vector((x, -10, z)), Vector((x * 1.35, -10, z - 6)), 3.2) for x, z in (
                 (-9.5, -20), (-5, -25), (0, -27), (5, -25), (10, -20), (-9, -12), (10.5, -12), (-6.5, -3), (7, -3))])),
         (hand, moss, heap([(3, -14, -8, 2.8), (6, -13.6, -10, 2.3)])),
         (hand, cap, ellipsoid((-3.5, -14.6, -15), (3, 1.8, 2.6))))


def on_face(y, z, above):
    """A place on the front of the face, or a little above its surface."""
    left = 1 - (y / RADII.y) ** 2 - ((z - FACE.z) / RADII.z) ** 2
    return Vector((FACE.x + RADII.x * math.sqrt(max(0, left)) + above, y, z))


def hoop(x, z, radius, width, thickness, y=0.0):
    """A stripe around the body."""
    return tube([(x + radius * math.cos(a), y + radius * width * math.sin(a), z)
                 for a in [math.tau * i / 24 for i in range(25)]], thickness)


def hoop_x(x, y, z, radius, thickness):
    return tube([(x, y + radius * math.cos(a), z + radius * math.sin(a))
                 for a in [math.tau * i / 14 for i in range(15)]], thickness)


def heap(balls):
    """Balls that look like one thing, because an outline is only drawn around all of them."""
    def fill(bm):
        for x, y, z, radius in balls:
            ellipsoid((x, y, z), (radius, radius, radius))(ball := bmesh.new())
            merge(bm, ball)
    return fill


def fringe(middle, depth, width, count, drop, size, open_=0):
    """Tufts that hang down all around, apart from so many degrees to each side of the front."""
    tufts = []
    for i in range(count):
        a = math.radians(open_ + (360 - 2 * open_) * (i + 0.5) / count)
        out = Vector((math.cos(a) * depth, math.sin(a) * width, 0))
        tufts.append((Vector(middle) + out * 0.92, Vector(middle) + out * 1.2 + Vector((0, 0, drop)), size))
    return tufts


def tufted(shape, *fringes):
    """Adds pointed tufts to a shape. They come as lists of start, end and size."""
    tufts = [tuft for tufts in fringes for tuft in (tufts if isinstance(tufts, list) else [tufts])]

    def fill(bm):
        shape(bm)
        for start, end, size in tufts:
            capsule(start, end, size, 0.4, segments=12, rings=4)(tuft := bmesh.new())
            merge(bm, tuft)
    return fill


def merge(bm, other):
    import bpy
    mesh = bpy.data.meshes.new("piece")
    other.to_mesh(mesh)
    other.free()
    bm.from_mesh(mesh)
    bpy.data.meshes.remove(mesh)


def leaf(start, end, height, thickness):
    """A flat ear, broad near its start and pointed at its end."""
    start, end = Vector(start), Vector(end)

    def fill(bm):
        bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=14, radius=1)
        for vert in bm.verts:
            along = (vert.co.y + 1) / 2
            narrow = (1 - along) ** 0.55 * 1.25 if along > 0.33 else 1
            vert.co = start.lerp(end, along) + Vector((vert.co.x * thickness, 0, vert.co.z * height * min(1, narrow)))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return fill


def lid(middle, radii, cut):
    """The part of an ellipsoid above a height, which is given as a part of its radius."""
    def fill(bm):
        bmesh.ops.create_uvsphere(bm, u_segments=28, v_segments=16, radius=1)
        for vert in bm.verts:
            vert.co = Vector(middle) + Vector((vert.co.x * radii[0], vert.co.y * radii[1], max(vert.co.z, cut) * radii[2]))
    return fill
