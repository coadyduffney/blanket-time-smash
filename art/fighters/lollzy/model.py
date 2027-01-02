"""Lollzy: a lanky line technician in a hard hat and overalls, with a coil of cable over his shoulder.

Pure green is where the game puts the player's colour: on the overalls. His T-shirt and his can are dull greens, which
the game leaves alone. Parts of a prop are only drawn in the animations that name it.
"""
import math

import bmesh
from mathutils import Vector

from rig import add_part, box, capsule, ellipsoid, outline_material, toon_material, tube

FACE = Vector((3, 0, 51))
RADII = Vector((8.8, 8.8, 9.8))
HAT = Vector((1.8, 0, 58.6))
HAT_RADII = Vector((11, 10.8, 10.6))

# Taller and thinner than John.
BONES = {
    "hips": ((0, 0, 23), (0, 0, 27)),
    "chest": ((0, 0, 27), (0.6, 0, 40)),
    "head": ((1, 0, 41), (1, 0, 66)),
    "prop": ((0, 0, 0), (0, 0, 10)),  # For what stands on the ground.
}
for _side, _y in (("R", -1), ("L", 1)):
    BONES |= {
        f"arm.{_side}": ((0, 8.8 * _y, 37.5), (0, 10.2 * _y, 26.5)),
        f"forearm.{_side}": ((0, 10.2 * _y, 26.5), (0, 10.2 * _y, 15)),
        f"thigh.{_side}": ((0, 4.4 * _y, 23), (0, 4.9 * _y, 13)),
        f"shin.{_side}": ((0, 4.9 * _y, 13), (0, 4.9 * _y, 3)),
        f"foot.{_side}": ((0, 4.9 * _y, 3), (7, 4.9 * _y, 3)),
    }


def build(armature):
    overalls = toon_material("Overalls", "00ff00", shade=0.6)
    seam = toon_material("Seams", "009400", shade=0.7)
    tee = toon_material("T-shirt", "c3cfa6", shade=0.72)
    skin = toon_material("Skin", "e8b48e", shade=0.78)
    nose = toon_material("Nose", "dd9f7c", shade=0.86)
    stubble = toon_material("Stubble", "b98868", shade=0.8)
    hair = toon_material("Hair", "3a2720", shade=0.6)
    hat = toon_material("Hat", "ffd91f", shade=0.76)
    dark = toon_material("Dark", "15181b", shade=1)
    white = toon_material("White", "fbf7ec", shade=0.86)
    boot = toon_material("Boots", "a9733d", shade=0.64)
    sole = toon_material("Soles", "3b2c26", shade=0.8)
    leather = toon_material("Leather", "7a4727", shade=0.64)
    cable = toon_material("Cable", "353b42", shade=0.6)
    steel = toon_material("Steel", "b9c2c8", shade=0.62)
    brass = toon_material("Brass", "e0a93a", shade=0.7)
    red = toon_material("Red", "cf3b2c", shade=0.66)
    wood = toon_material("Wood", "96694a", shade=0.66)
    grain = toon_material("Grain", "6f4a33", shade=0.8)
    glass = toon_material("Insulators", "7fb7c4", shade=0.7)
    can = toon_material("Can", "4a8f68", shade=0.66)
    copper = toon_material("Copper", "d9813f", shade=0.75)
    spark = toon_material("Spark", "ffe45c", shade=1)
    bag = toon_material("Bag", "cfdfe6", shade=0.86)
    line = (outline_material(), 1.15)

    def part(name, bone, material, shape, outlined=True, prop=None):
        add_part(armature, name, bone, material, line if outlined else None, shape, prop)

    # Overalls over a T-shirt.
    part("Hips", "hips", overalls, capsule((0, 0, 21.5), (0, 0, 26), 6.9, 6.9, width=1.18))
    part("T-shirt", "chest", tee, capsule((0.3, 0, 28), (0.6, 0, 36), 7.1, 6.7, width=1.2))
    part("Waist", "chest", overalls, capsule((0.3, 0, 26.5), (0.4, 0, 28.5), 7.4, 7.3, width=1.2))
    part("Bib", "chest", overalls, box((6.2, 0, 32.6), (1.9, 5.2, 4.6), 1.1))
    part("Bib pocket", "chest", seam, box((8.2, 0, 32.2), (0.5, 3, 2.4), 0.3), False)
    part("Pouch tin", "chest", white, ellipsoid((8.7, -1.2, 34.8), (0.8, 2, 2)))
    for y in (-4.1, 4.1):
        strap = [(7.6, y, 36.4), (5.6, y, 40.4), (1, y * 1.05, 42.8), (-4, y, 40.6), (-6.9, y * 0.7, 34), (-7.2, y * 0.5, 29)]
        part(f"Strap {y}", "chest", overalls, tube(strap, 1.15))
        part(f"Button {y}", "chest", brass, ellipsoid((8.4, y, 36.3), (0.8, 1.15, 1.15)), False)
    part("Neck", "chest", skin, capsule((1, 0, 40), (1.4, 0, 44), 3.6, 3.6))

    # A climbing belt with what he needs up there.
    part("Belt", "hips", leather, hoop(0, 23.6, 7.4, 1.2, 1.5))
    part("Ring", "hips", steel, ring(Vector((1.5, -9.9, 21)), 2, 0.7))
    part("Pliers", "hips", red, capsule((-4, -9, 24.5), (-4.6, -9.6, 18.5), 1.2, 1.5))
    part("Pouch", "hips", leather, ellipsoid((-3.8, -9, 19.4), (2.8, 2.3, 3.2)))

    # Cable from the far shoulder to the near hip.
    for i, (wide, drop) in enumerate(((0, 0), (0.9, -2.4))):
        part(f"Coil {i}", "chest", cable, sling(9.6 + wide, 12.4 + wide * 0.4, drop), True)

    # A long face with a moustache.
    part("Head", "head", skin, ellipsoid(FACE, RADII))
    part("Jaw", "head", stubble, ellipsoid(FACE + Vector((0.45, 0, -3.2)), (8.5, 8.3, 7.3)), False)
    part("Cheeks", "head", skin, ellipsoid(FACE + Vector((0.9, 0, 1.9)), (8.7, 8.75, 5.9)), False)
    for y in (-3.5, 3.5):
        white_at = on_face(y, 51.6, -0.3)
        part(f"Eye rim {y}", "head", dark, ellipsoid(white_at - Vector((0.3, 0, 0)), (1.4, 2.75, 2.75)), False)
        part(f"Eye {y}", "head", white, ellipsoid(white_at, (1.4, 2.3, 2.3)), False)
        part(f"Pupil {y}", "head", dark, ellipsoid(white_at + Vector((1.3, 0.1, -0.2)), (0.6, 1.15, 1.35)), False)
        part(f"Lid {y}", "head", skin, ellipsoid(white_at + Vector((0.3, 0, 2.1)), (1.5, 2.8, 1.1)), False)
        brow = [on_face(y * 0.35, 55.6, 0.8), on_face(y, 56, 0.9), on_face(y * 1.75, 54.6, 0.8)]
        part(f"Brow {y}", "head", hair, strand(brow, (1.2, 1.5, 0.9)), False)
    part("Nose", "head", nose, ellipsoid((12.3, 0, 49), (2.5, 2, 2.1)))
    # A wide grin, whose corners go up.
    grin = [on_face(y, 43.1 + y * y * 0.085, 0.3) for y in (-4.4, -2.9, -1.4, 0, 1.4, 2.9, 4.4)]
    part("Mouth", "head", dark, strand(grin, (0.5, 1.2, 1.6, 1.7, 1.6, 1.2, 0.5)), False)
    teeth = [point + Vector((1.1, 0, 0.35)) for point in grin[1:-1]]
    part("Teeth", "head", white, strand(teeth, (0.5, 0.8, 0.85, 0.8, 0.5)), False)
    for y in (-1, 1):
        points = [on_face(0.4 * y, 47, 0.6), on_face(2.6 * y, 46.9, 0.6), on_face(4.8 * y, 46, 0.4), on_face(5.9 * y, 45, 0.1)]
        part(f"Moustache {y}", "head", hair, strand(points, (1.2, 1.35, 1.1, 0.7)), False)
    part("Chin beard", "head", hair, ellipsoid(on_face(0, 40.9, 0), (1.2, 1.8, 0.9)), False)
    for y in (-9, 9):
        part(f"Ear {y}", "head", skin, ellipsoid((3, y, 50.4), (1.9, 1.5, 2.6)))

    # Hair that comes out from under the hat and flicks outwards.
    part("Hair", "head", hair, ellipsoid((-2.2, 0, 50), (7.6, 9.4, 9.4)))
    for y in (-1, 1):
        for i, points in enumerate((
                ((0.8, 8.6, 53), (0.2, 10.2, 48), (0, 10.6, 44), (1.2, 12.8, 41.2), (2.6, 15.4, 41.8)),
                ((-3.4, 8, 52), (-4.4, 9.6, 46), (-4.6, 10, 42), (-5, 12.2, 39.2), (-5.2, 14.8, 39.4)),
                ((-7.4, 4, 51), (-9.4, 4.6, 45), (-10, 4.8, 41.4), (-12, 5.4, 39), (-14.2, 5.8, 39.8)))):
            part(f"Lock {y}{i}", "head", hair, strand([Vector((a, b * y, c)) for a, b, c in points], (2.6, 2.9, 2.6, 1.9, 0.7)))

    # A hard hat with a brim all round.
    part("Hat", "head", hat, dome(HAT, HAT_RADII))
    part("Brim", "head", hat, brim(HAT + Vector((0.9, 0, -0.2)), 15.6, 14.6))
    part("Hat lining", "head", dark, hoop(HAT.x, HAT.z - 1.5, 9.2, 1, 0.8), False)
    part("Ridge", "head", hat, dome(HAT + Vector((-0.6, 0, 0.4)), (HAT_RADII.x - 0.6, 2.6, HAT_RADII.z + 1)))
    for i, stroke in enumerate(lettering("Bell")):
        part(f"Letter {i}", "head", dark, tube([on_hat(u, v) for u, v in stroke], 0.62, segments=6), False)

    for side, y in (("R", -1), ("L", 1)):
        part(f"Sleeve {side}", f"arm.{side}", tee, capsule((0, 8.8 * y, 37), (0, 9.7 * y, 30.4), 4.3, 4.5))
        part(f"Upper arm {side}", f"arm.{side}", skin, capsule((0, 9.6 * y, 31), (0, 10.2 * y, 26.5), 3, 2.9))
        part(f"Forearm {side}", f"forearm.{side}", skin, capsule((0, 10.2 * y, 26.5), (0, 10.2 * y, 17.5), 2.9, 2.7))
        part(f"Hand {side}", f"forearm.{side}", skin, ellipsoid((0.3, 10.2 * y, 13.8), (4, 3.6, 4)))
        part(f"Thigh {side}", f"thigh.{side}", overalls, capsule((0, 4.4 * y, 22), (0, 4.9 * y, 13), 4.9, 4.2))
        part(f"Shin {side}", f"shin.{side}", overalls, capsule((0, 4.9 * y, 13), (0, 4.9 * y, 6.4), 4.2, 4.4))
        part(f"Knee {side}", f"shin.{side}", seam, ellipsoid((3.4, 4.9 * y, 12.6), (1.2, 2.5, 2.6)), False)
        part(f"Sole {side}", f"foot.{side}", sole, capsule((-2, 4.9 * y, 1.8), (6.8, 4.9 * y, 1.8), 2.1, 2.1, width=2))
        part(f"Boot {side}", f"foot.{side}", boot, capsule((-0.8, 4.9 * y, 4.7), (5.8, 4.9 * y, 4.1), 4.4, 4, width=1.05))

    def prop(name, *parts):
        for i, (bone, material, shape, *flat) in enumerate(parts):
            part(f"{name} {i}", bone, material, shape, not flat, name)

    # What is in the right hand continues the arm, which hangs down here.
    hand = "forearm.R"
    prop("can",
         (hand, can, along_arm(4.6, -11, 17, 4.5, 3.3)),
         (hand, white, along_arm(4.6, -11, 12.6, 8.8, 3.42), True),
         (hand, steel, along_arm(4.6, -11, 4.5, 3.6, 2.7)),
         (hand, skin, tube([(1.6, -14.2, 11), (4.4, -15, 10.8), (7, -13.8, 10.8)], 1.3)))
    # The live cable: trailing behind him, cracked at full length, and falling down after that.
    grip = Vector((0.5, -11.4, 12))
    def whip(name, points, flash=0):
        places = [grip + Vector((x, 0, -z)) for x, z in points]
        prop(name, (hand, cable, tube(places, 1.7)),
             (hand, copper, capsule(places[-1], places[-1] + (places[-1] - places[-2]).normalized() * 3, 1.5, 1.1)),
             *([(hand, spark, star(places[-1] + Vector((0, -2, -3)), flash, flash * 0.45))] if flash else []))
    whip("whipBack", [(0, -4), (1, 6), (6, 16), (15, 22), (26, 22), (34, 15)])
    whip("whip", [(0, -4), (1.5, 8), (3.5, 20), (3, 32), (0.5, 44), (0, 56), (1, 62)], 9)
    whip("whipDown", [(0, -4), (1, 6), (-3, 17), (-11, 26), (-19, 34), (-22, 43)])
    whip("live", [(0, -4), (1, 4), (5, 9), (4, 14)], 5.5)
    # A loop at the end of a cable, thrown out and pulled back in.
    for name, length, size in (("lasso", 24, 10), ("noose", 8, 6)):
        end = grip + Vector((0, 0, -length))
        prop(name,
             (hand, cable, tube([grip + Vector((0, 0, 4)), grip + Vector((1.4, 0, -length / 2)), end], 1.3)),
             (hand, cable, tube([end + Vector((size * 0.62 * math.sin(a), 0, -size + size * math.cos(a)))
                                 for a in [math.tau * i / 18 for i in range(19)]], 1.4)))
    for side, y in (("R", -1), ("L", 1)):
        prop("wires",
             (f"forearm.{side}", cable, tube([(-2, 11.4 * y, 17), (0, 11.4 * y, 12), (0.5, 11.4 * y, 5)], 1.6)),
             (f"forearm.{side}", copper, capsule((0.5, 11.4 * y, 4), (0.5, 11.4 * y, 0), 1.3, 1)))
    prop("pouch", (hand, white, box((1, -11.4, 8.6), (2.6, 1.5, 1.9), 0.9)))
    # A small bag in the left hand, and a key in the right one.
    prop("baggie",
         ("forearm.L", bag, box((2.5, 10.8, 7), (3.6, 1.3, 4.4), 1)),
         ("forearm.L", white, ellipsoid((3.4, 9.3, 5.4), (2.4, 0.8, 2.2)), True))
    key = Vector((1, -11.4, 9))
    prop("key",
         (hand, brass, ring(key + Vector((0, 0, 1)), 2.1, 0.8)),
         (hand, brass, box(key + Vector((0, 0, -5)), (0.8, 0.7, 4.4), 0.3)),
         (hand, brass, box(key + Vector((1.3, 0, -6.4)), (1, 0.6, 0.7), 0.2)))
    prop("bump", (hand, white, ellipsoid(key + Vector((1, 0, -9.6)), (1.7, 1.3, 1.3))))
    prop("pole",
         ("prop", wood, capsule((-17, 9, 2), (-17, 9, 88), 4.4, 3.8)),
         ("prop", grain, tube([(-15.5, 5, 8), (-16, 5, 40), (-15.3, 5.2, 72)], 0.45), True),
         ("prop", grain, tube([(-18.6, 5, 20), (-18.2, 5, 62)], 0.45), True),
         ("prop", wood, box((-17, 4.4, 78), (22, 1.9, 2.2), 0.6)),
         *[("prop", glass, ellipsoid((x - 17, 4.4, 82.6), (2.4, 2.4, 2.9))) for x in (-18, -10, 10, 18)])


def on_face(y, z, above):
    """A place on the front of the face, or a little above its surface."""
    left = 1 - (y / RADII.y) ** 2 - ((z - FACE.z) / RADII.z) ** 2
    return Vector((FACE.x + RADII.x * math.sqrt(max(0, left)) + above, y, z))


def on_hat(u, v):
    """A place on the front of the hat, from units to the side and up."""
    flat = math.sqrt(1 - (v / HAT_RADII.z) ** 2)
    turn = u / HAT_RADII.x / flat - math.radians(9)  # A little towards the camera.
    return HAT + Vector(((HAT_RADII.x + 0.25) * flat * math.cos(turn), (HAT_RADII.y + 0.25) * flat * math.sin(turn), v))


def lettering(word, low=2.1, high=7.3):
    """The strokes of plain letters, centred, as places for on_hat."""
    def bow(x, bottom, top, width):
        middle, half = (bottom + top) / 2, (top - bottom) / 2
        return [(x, top)] + [(x + width * (0.45 + 0.55 * math.cos(a)), middle + half * math.sin(a))
                             for a in [math.radians(d) for d in range(90, -91, -30)]] + [(x, bottom)]

    def round_e(x, top, width):
        middle, half = (low + top) / 2, (top - low) / 2
        return [(x, middle), (x + width, middle)] + [
            (x + width / 2 + width / 2 * math.cos(a), middle + half * math.sin(a))
            for a in [math.radians(d) for d in range(30, 316, 32)]]

    middle = low + (high - low) * 0.53
    shapes = {
        "B": (3, lambda x: [[(x, low), (x, high)], bow(x, middle, high, 2.5), bow(x, low, middle, 2.9)]),
        "e": (2.9, lambda x: [round_e(x, low + 3.5, 2.9)]),
        "l": (0, lambda x: [[(x, low), (x, high)]]),
    }
    gap = 1.75
    x = -(sum(shapes[letter][0] for letter in word) + gap * (len(word) - 1)) / 2
    strokes = []
    for letter in word:
        width, draw = shapes[letter]
        strokes += draw(x)
        x += width + gap
    return strokes


def hoop(x, z, radius, width, thickness, y=0):
    """A band around a body or a limb. Width stretches it along Y."""
    return tube([(x + radius * math.cos(a), y + radius * width * math.sin(a), z)
                 for a in [math.tau * i / 28 for i in range(29)]], thickness)


def ring(middle, radius, thickness):
    """A circle that faces the camera."""
    return tube([middle + Vector((radius * math.cos(a), 0, radius * math.sin(a)))
                 for a in [math.tau * i / 14 for i in range(15)]], thickness)


def sling(depth, length, drop):
    """A loop around the chest, from the far shoulder to the near hip."""
    middle, down = Vector((0.6, -0.4, 32.6 + drop * 0.4)), Vector((0, -0.78, -0.63))
    return tube([middle + down * (length * math.cos(a) - drop * 0.35) + Vector((depth * math.sin(a), 0, 0))
                 for a in [math.tau * i / 30 for i in range(31)]], 1.15)


def strand(points, radii):
    """A lock of hair through the points, with a radius at each of them."""
    def fill(bm):
        for start, end, first, second in zip(points, points[1:], radii, radii[1:]):
            capsule(start, end, first, second, segments=14, rings=5)(bm)
    return fill


def dome(middle, radii):
    """The upper half of an ellipsoid."""
    def fill(bm):
        bmesh.ops.create_uvsphere(bm, u_segments=36, v_segments=20, radius=1)
        for vert in bm.verts:
            vert.co = middle + Vector((vert.co.x * radii[0], vert.co.y * radii[1], max(vert.co.z, -0.08) * radii[2]))
    return fill


def brim(middle, depth, width):
    """A round plate that slopes down towards its edge."""
    def fill(bm):
        bmesh.ops.create_uvsphere(bm, u_segments=36, v_segments=16, radius=1)
        for vert in bm.verts:
            out = vert.co.x ** 2 + vert.co.y ** 2
            vert.co = middle + Vector((vert.co.x * depth, vert.co.y * width, vert.co.z * 1.2 - out * 1.5))
    return fill


def star(middle, out, dent, points=6):
    """A flat spark that faces the camera."""
    def fill(bm):
        rims = [[bm.verts.new(middle + Vector((r * math.cos(a), y, r * math.sin(a))))
                 for a, r in [(math.pi * i / points, dent if i % 2 else out) for i in range(points * 2)]] for y in (-0.5, 0.5)]
        front, back = rims
        for i in range(points * 2):
            j = (i + 1) % (points * 2)
            bm.faces.new((front[i], front[j], back[j], back[i]))
        bm.faces.new(front)
        bm.faces.new(back)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return fill


def along_arm(x, y, top, bottom, radius):
    """A can that stands upright once the arm is raised above the head."""
    def fill(bm):
        bmesh.ops.create_cone(bm, cap_ends=True, segments=24, radius1=radius, radius2=radius, depth=top - bottom)
        for vert in bm.verts:
            vert.co += Vector((x, y, (top + bottom) / 2))
    return fill
