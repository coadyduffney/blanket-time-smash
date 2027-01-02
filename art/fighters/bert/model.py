"""Bert BaldBeard: a dwarf warrior with a smooth bald head, a full dark beard, and armour with horns.

Pure green is where the game puts the player's colour: on the shield and the belt. His blade and his shield are props,
because he puts the blade away to grab. Parts of a prop are only drawn in the animations that name it.
"""
import math

import bmesh
from mathutils import Vector

from rig import add_part, box, capsule, ellipsoid, outline_material, toon_material, tube

FACE = Vector((2.6, 0, 42))
RADII = Vector((9.6, 9.3, 10.8))

# Short legs, a big head, and arms that start far out.
BONES = {
    "hips": ((0, 0, 14), (0, 0, 18)),
    "chest": ((0, 0, 18), (0, 0, 31)),
    "head": ((1, 0, 31), (1, 0, 53)),
    "prop": ((0, 0, 0), (0, 0, 10)),  # For what stands on the ground.
}
for _side, _y in (("R", -1), ("L", 1)):
    BONES |= {
        f"arm.{_side}": ((0, 12 * _y, 29), (0, 14 * _y, 20.5)),
        f"forearm.{_side}": ((0, 14 * _y, 20.5), (0, 14 * _y, 11)),
        f"thigh.{_side}": ((0, 5.4 * _y, 14), (0, 6.2 * _y, 8.5)),
        f"shin.{_side}": ((0, 6.2 * _y, 8.5), (0, 6.2 * _y, 3)),
        f"foot.{_side}": ((0, 6.2 * _y, 3), (7, 6.2 * _y, 3)),
    }

# The boss of the shield, which glows while he has Rage.
SPOT = ("forearm.L", (0, 14, 1), "shield")

# A blade in the hand: the directions of its tip and its back, and the hand itself.
ALONG, BACK = Vector((0.5, 0, -0.866)), Vector((0.866, 0, 0.5))
GRIP = Vector((0.6, -14.4, 9.4))

# From the orb of the sword to its tip, where lightning runs.
LINE = ("forearm.R", GRIP + ALONG * 9.5 + BACK * 0.5, GRIP + ALONG * 39 + BACK * 2, "blade")


def build(armature):
    color = toon_material("Colour", "00ff00", shade=0.6)
    skin = toon_material("Skin", "ecb994", shade=0.8)
    shine = toon_material("Shine", "fbe0c8", shade=1)
    nose = toon_material("Nose", "e3a582", shade=0.86)
    beard = toon_material("Beard", "47291b", shade=0.62)
    lips = toon_material("Lips", "c9786a", shade=1)
    white = toon_material("Eyes", "fbf7ec", shade=1)
    iris = toon_material("Iris", "4b2c18", shade=1)
    dark = toon_material("Dark", "15181b", shade=1)
    plate = toon_material("Plate", "858891", shade=0.62)
    under = toon_material("Mail", "3f4047", shade=0.66)
    bronze = toon_material("Bronze", "b9792f", shade=0.66)
    gold = toon_material("Gold", "dfae45", shade=0.75)
    cloth = toon_material("Tabard", "f2f0ea", shade=0.8)
    horse = toon_material("Horses", "34343a", shade=1)
    horn = toon_material("Horn", "d8c6a4", shade=0.66)
    tip = toon_material("Horn tips", "5b4a3c", shade=0.7)
    fur = toon_material("Fur", "ded8cb", shade=0.74)
    boot = toon_material("Boots", "8a5529", shade=0.64)
    sole = toon_material("Soles", "3b2c26", shade=0.8)
    steel = toon_material("Steel", "dbe6f0", shade=0.72)
    blue = toon_material("Blade edge", "2f66b5", shade=0.66)
    glow = toon_material("Orb", "8fe3ff", shade=1)
    wood = toon_material("Wood", "a8703a", shade=0.7)
    foam = toon_material("Foam", "fff8e6", shade=0.86)
    line = (outline_material(), 1.15)

    def part(name, bone, material, shape, outlined=True, prop=None):
        add_part(armature, name, bone, material, line if outlined else None, shape, prop)

    # The body, with the tabard over the plate.
    part("Hips", "hips", under, capsule((0, 0, 13), (0, 0, 15), 8.4, 9, width=1.26))
    part("Torso", "chest", under, capsule((0, 0, 20), (0, 0, 27), 10, 9.4, width=1.25))
    part("Tabard", "chest", cloth, sheet(7.4, 15, 31, 0.5), False)
    for y in (-7.4, 7.4):
        part(f"Edge {y}", "chest", gold, tube([on_body(y, z, 0.7) for z in (15, 19, 23, 27, 30)], 0.75), False)
    for side in (-1, 1):
        part(f"Horse {side}", "chest", horse, emblem(side), False)
    part("Skirt", "hips", cloth, box((9.4, 0, 9.2), (0.8, 6, 5.6), 0.5))
    part("Skirt hem", "hips", gold, tube([(10.4, -5.3, 13.5), (10.4, -5.3, 4.5), (10.4, 5.3, 4.5), (10.4, 5.3, 13.5)], 0.65), False)
    part("Belt", "hips", color, hoop(0, 15.6, 10.5, 1.22, 1.9))
    for turn in range(-100, 101, 25):
        angle = math.radians(turn)
        middle = Vector((12 * math.cos(angle), 14.6 * math.sin(angle), 15.6))
        part(f"Link {turn}", "hips", under, ellipsoid(middle, (1.3, 2, 1.25)), False)
    part("Collar", "chest", plate, hoop(0.4, 30.4, 7.6, 1.18, 1.8))

    # Shoulders that are wider than he is tall, nearly.
    for side, y in (("R", -1), ("L", 1)):
        middle = Vector((0, 14.6 * y, 30))
        part(f"Fur {side}", "chest", fur, tuft(middle + Vector((0, 0.6 * y, -3.4)), 7.6))
        part(f"Shoulder {side}", "chest", plate, dome(middle + Vector((0, 0, -2.4)), (8, 8.4, 7.8)))
        part(f"Shoulder panel {side}", "chest", bronze, dome(middle + Vector((0.6, 2.2 * y, -2)), (5.2, 7.2, 6.6)), False)
        part(f"Shoulder rim {side}", "chest", plate, hoop(0, 27.6, 8, 1.04, 1.5, 14.6 * y))
        for i, (x, z, out, rise) in enumerate(((3.4, 31.6, 11, 4.6), (-2.6, 33.4, 9.5, 7.6))):
            root = Vector((x, 18.6 * y, z))
            bend, end = root + Vector((1.2 * y, out * 0.7 * y, 0.4)), root + Vector((3.4 * y, out * y, rise))
            part(f"Horn {side}{i}", "chest", horn, taper([root, bend, end], (2.5, 1.9, 0.5)))
            part(f"Horn tip {side}{i}", "chest", tip, taper([bend.lerp(end, 0.55), end], (1.4, 0.6)), False)

        part(f"Arm {side}", f"arm.{side}", under, capsule((0, 12.4 * y, 28), (0, 14 * y, 21), 4.6, 4.4))
        part(f"Bracer {side}", f"forearm.{side}", plate, capsule((0, 14 * y, 20), (0, 14 * y, 14.6), 4.6, 5))
        part(f"Bracer panel {side}", f"forearm.{side}", bronze, hoop(0, 17.6, 4.9, 1, 1.3, 14 * y), False)
        part(f"Glove {side}", f"forearm.{side}", boot, ellipsoid((0.4, 14 * y, 10.4), (4.7, 4.3, 4.6)))
        part(f"Thigh {side}", f"thigh.{side}", under, capsule((0, 5.4 * y, 13.5), (0, 6.2 * y, 8.5), 5.6, 5))
        part(f"Shin {side}", f"shin.{side}", plate, capsule((0, 6.2 * y, 8.5), (0, 6.2 * y, 5.5), 4.9, 5))
        part(f"Knee {side}", f"shin.{side}", bronze, ellipsoid((3.8, 6.2 * y, 8.6), (2.2, 3, 2.6)), False)
        part(f"Sole {side}", f"foot.{side}", sole, capsule((-2, 6.2 * y, 1.9), (7.4, 6.2 * y, 1.9), 2.3, 2.3, width=2.2))
        part(f"Boot {side}", f"foot.{side}", boot, capsule((-0.8, 6.2 * y, 4.8), (6.6, 6.2 * y, 4.2), 4.9, 4.5, width=1.1))

    # The head: a smooth egg above, and a full, round beard below that joins the moustache.
    part("Head", "head", skin, egg(FACE, RADII))
    part("Shine", "head", shine, ellipsoid(on_face(-3.6, 49.4, -0.5), (1.3, 2.5, 1.5)), False)
    part("Shine dot", "head", shine, ellipsoid(on_face(-6.2, 46.9, -0.3), (0.7, 0.9, 0.9)), False)
    for y in (-1, 1):
        part(f"Ear {y}", "head", skin, ellipsoid((1.8, 9.9 * y, 41.4), (2.2, 1.9, 3.3)))
        part(f"Inner ear {y}", "head", nose, ellipsoid((2.9, 10.9 * y, 41.4), (1.4, 1.1, 2)), False)
    part("Beard", "head", beard, heap([
        (8, 0, 32.4, 6.3), (7.4, 0, 30.4, 5.6), (6.8, -4.6, 33, 5.4), (6.8, 4.6, 33, 5.4), (5, -7, 36, 4.2), (5, 7, 36, 4.2),
        (3.6, -8.3, 39, 2.9), (3.6, 8.3, 39, 2.9), (3.2, -8.9, 41.8, 1.9), (3.2, 8.9, 41.8, 1.9), (3, -9, 43.8, 1.3), (3, 9, 43.8, 1.3)]))
    for y in (-1, 1):
        part(f"Moustache {y}", "head", beard, capsule((12.5, 1.2 * y, 37.6), (11, 5.4 * y, 35.4), 1.7, 1.6), False)
    smile = [(13.6, -3.9, 36.2), (14.3, -2.3, 35), (14.7, 0, 34.5), (14.3, 2.3, 35), (13.6, 3.9, 36.4)]
    part("Mouth", "head", dark, tube(smile, 0.6), False)
    part("Lip", "head", lips, tube([(14.5, -1.3, 33.9), (14.7, 0, 33.7), (14.5, 1.3, 33.9)], 0.45), False)
    part("Nose", "head", nose, capsule((11.9, 0, 42.6), (13.5, 0, 39.9), 1.1, 1.7, width=1.15))
    for y in (-3.9, 3.9):
        middle = on_face(y, 42.6, -0.1)
        side = y / 3.9
        part(f"Eye {y}", "head", white, ellipsoid(middle, (0.9, 2.1, 1.5)), False)
        part(f"Pupil {y}", "head", iris, ellipsoid(middle + Vector((0.7, 0.2, 0)), (0.6, 1.1, 1.3)), False)
        part(f"Glint {y}", "head", white, ellipsoid(middle + Vector((1.25, -0.25, 0.5)), (0.25, 0.4, 0.4)), False)
        brow = [on_face(side * w, z, 0.5) for w, z in ((1.7, 45.4), (4, 46.2), (6.6, 45.1))]
        part(f"Brow {y}", "head", beard, tube(brow, 1.05), False)

    def prop(name, *parts):
        for i, (bone, material, shape, *flat) in enumerate(parts):
            part(f"{name} {i}", bone, material, shape, not flat, name)

    # Whatever is in a hand hangs down with the arm here. Up in the picture is along X for an arm that points forward.
    hand = "forearm.R"
    grip = GRIP
    # Thunderfury: two prongs, a glowing orb where they join, and a dark grip with pale spikes.
    at = lambda a, b, y=0: grip + ALONG * a + BACK * b + Vector((0, y, 0))
    upper = [(7, 0.6), (13, 2.6), (21, 1.9), (40, 2.6), (26, 6.2), (14, 7.4), (9, 8.6), (5, 11), (6, 6)]
    lower = [(7, 0.4), (13, -1.6), (21, -0.9), (35, -1.9), (24, -5), (14, -6.2), (9, -7.4), (5, -9.8), (6, -5)]
    prop("blade",
         (hand, steel, blade(grip, upper, 0.9)),
         (hand, steel, blade(grip, lower, 0.9)),
         (hand, blue, blade(grip, [(38, 2.8), (26, 5.9), (14, 7), (9, 8), (6, 10), (9, 5.8), (14, 4.9), (25, 4)], 1.3), True),
         (hand, blue, blade(grip, [(33, -2.1), (24, -4.7), (14, -5.8), (9, -6.8), (6, -8.8), (9, -4.6), (14, -3.7), (23, -2.9)], 1.3), True),
         (hand, blue, ellipsoid(at(9.5, 0.5), (4.1, 1.7, 4.1))),
         (hand, glow, ellipsoid(at(9.5, 0.5, -1.2), (3, 1.5, 3)), True),
         (hand, white, ellipsoid(at(9.5, 0.5, -2.2), (1.6, 1.1, 1.6)), True),
         (hand, under, blade(grip, [(3, 2.6), (6.6, 3.4), (6.6, -2.4), (3, -1.6)], 1.9)),
         (hand, under, blade(grip, [(3, 1.5), (-9, 1.5), (-9, -0.5), (3, -0.5)], 1.2)),
         (hand, horn, blade(grip, [(3.4, 2.4), (6.4, 3), (3.2, 6.6)], 0.9)),
         (hand, horn, blade(grip, [(3.4, -1.4), (6.4, -2), (3.2, -5.6)], 0.9)),
         (hand, horn, blade(grip, [(-8, 2.2), (-8, -1.2), (-14, 0.5)], 1)),
         (hand, plate, box(grip + Vector((1.1, 0, -0.8)), (3, 2.6, 3), 0.7)),
         (hand, bronze, ellipsoid(grip + Vector((1.1, -2.6, -0.8)), (1.7, 0.8, 1.7)), True))

    # The shield is in front of the fist, so it faces whoever he points at.
    shield(prop, "shield", "forearm.L", lambda x, y, out: Vector((x, 14 + y, 4.4 - out)), color, plate, bronze, gold)
    shield(prop, "planted", "prop", lambda x, y, out: Vector((15 + out, 13 + y, 14.5 + x)), color, plate, bronze, gold)
    prop("mug",
         (hand, wood, barrel(grip, 9, -5, 5.6)),
         (hand, gold, barrel(grip, 7.4, 5.6, 5.9), True),
         (hand, gold, barrel(grip, -2, -3.8, 5.9), True),
         (hand, wood, tube([grip + Vector(v) for v in ((4, 0, -5), (0, 0, -5), (0, 0, 2.6), (4, 0, 2.6))], 1.2)),
         (hand, foam, heap([(*(grip + Vector(v)), r) for *v, r in (
             (8.4, 0, -9.6, 3.6), (11, 2, -9, 3.2), (10.6, -2.6, -9, 3.2), (5.8, 1.6, -9, 3), (6, -2.6, -9.2, 2.8), (12, -4.6, -6, 1.8))])))


def shield(prop, name, bone, place, color, plate, bronze, gold):
    """A round shield. Place turns two directions along it and one out of it into a point."""
    prop(name,
         (bone, plate, lid(place, 14, 0, 2.4)),
         (bone, color, lid(place, 11.6, 1.2, 3.6), True),
         (bone, gold, rim(place, 11.6, 3, 0.7), True),
         *[(bone, gold, tube([place(11 * math.cos(a), 11 * math.sin(a), 3.3), place(4 * math.cos(a), 4 * math.sin(a), 5)], 0.8), True)
           for a in [math.tau * (i + 0.5) / 4 for i in range(4)]],
         *[(bone, bronze, ball(place(12.9 * math.cos(a), 12.9 * math.sin(a), 2.2), 1.1), True)
           for a in [math.tau * i / 8 for i in range(8)]],
         (bone, bronze, lid(place, 4.8, 3.6, 7.6), True))


def body_radius(z):
    return 10.1 - 0.06 * max(0, z - 20) + 0.02 * (20 - min(20, z))


def on_body(y, z, above):
    """A place on the front of the chest, or a little above it."""
    radius = body_radius(z)
    if z > 27:  # It rounds off towards the neck.
        radius *= math.sqrt(max(0.2, 1 - ((z - 27) / 9.4) ** 2))
    return Vector((radius * math.sqrt(max(0, 1 - (y / (radius * 1.25)) ** 2)) + above, y, z))


def on_face(y, z, above):
    left = 1 - (y / RADII.y) ** 2 - ((z - FACE.z) / RADII.z) ** 2
    return Vector((FACE.x + RADII.x * math.sqrt(max(0, left)) + above, y, z))


def sheet(half, bottom, top, above, across=12, steps=10):
    """Cloth that lies on the front of the chest."""
    def fill(bm):
        rows = [[bm.verts.new(on_body(half * (2 * i / across - 1), bottom + (top - bottom) * j / steps, above))
                 for i in range(across + 1)] for j in range(steps + 1)]
        for lower, upper in zip(rows, rows[1:]):
            for i in range(across):
                bm.faces.new((lower[i], lower[i + 1], upper[i + 1], upper[i]))
    return fill


# The outline of a horse's head that looks towards the middle: how far from the middle, and how high.
HORSE = [(0.7, 21), (0.9, 19.9), (1.9, 19.6), (3, 20.7), (3.3, 19), (2.7, 17.9), (6, 17.9), (6.4, 20.4), (5.8, 22.8), (4.6, 24.3),
         (4, 25.6), (3.5, 24.3), (2.4, 23.1)]


def emblem(side):
    def fill(bm):
        bm.faces.new([bm.verts.new(on_body(side * y, z, 1.1)) for y, z in (HORSE if side > 0 else HORSE[::-1])])
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
    return fill


def egg(middle, radii):
    """A head that is a little wider at the top than at the jaw."""
    def fill(bm):
        bmesh.ops.create_uvsphere(bm, u_segments=36, v_segments=20, radius=1)
        for vert in bm.verts:
            wide = 1 + 0.05 * vert.co.z
            vert.co = middle + Vector((vert.co.x * radii.x * wide, vert.co.y * radii.y * wide, vert.co.z * radii.z))
    return fill


def hoop(x, z, radius, width, thickness, y=0):
    """A band around a body or a limb. Width stretches it along Y."""
    return tube([(x + radius * math.cos(a), y + radius * width * math.sin(a), z)
                 for a in [math.tau * i / 28 for i in range(29)]], thickness)


def heap(balls):
    """Several balls as one part, so that the outline goes around all of them. Each is x, y, z and its radius."""
    def fill(bm):
        for x, y, z, radius in balls:
            ball((x, y, z), radius)(bm)
    return fill


def ball(middle, radius):
    def fill(bm):
        made = bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=radius)
        bmesh.ops.translate(bm, verts=made["verts"], vec=middle)
    return fill


def tuft(middle, radius, count=11):
    """A ring of pointed fur that hangs down."""
    def fill(bm):
        for i in range(count):
            angle = math.tau * i / count
            out = Vector((math.cos(angle), math.sin(angle), 0))
            taper([middle + out * radius * 0.8 + Vector((0, 0, 1.6)), middle + out * radius * 1.12 + Vector((0, 0, -3.4))], (2.9, 0.6))(bm)
    return fill


def taper(points, radii):
    """A line through the points that gets thinner."""
    def fill(bm):
        import bpy
        for i, (start, end) in enumerate(zip(points, points[1:])):
            part = bmesh.new()
            capsule(start, end, radii[i], radii[i + 1], segments=12, rings=4)(part)
            mesh = bpy.data.meshes.new("segment")
            part.to_mesh(mesh)
            part.free()
            bm.from_mesh(mesh)
            bpy.data.meshes.remove(mesh)
    return fill


def dome(middle, radii):
    """The upper half of an ellipsoid."""
    def fill(bm):
        bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=18, radius=1)
        for vert in bm.verts:
            vert.co = middle + Vector((vert.co.x * radii[0], vert.co.y * radii[1], max(vert.co.z, -0.08) * radii[2]))
    return fill


def blade(grip, outline, half):
    """A flat piece of metal in the hand. Each point is how far along the blade it is, and how far to its back."""
    def fill(bm):
        sides = [[bm.verts.new(grip + ALONG * a + BACK * b + Vector((0, y, 0))) for a, b in outline] for y in (-half, half)]
        for i in range(len(outline)):
            j = (i + 1) % len(outline)
            bm.faces.new((sides[0][i], sides[0][j], sides[1][j], sides[1][i]))
        for side in sides:
            bm.faces.new(side)
        bmesh.ops.triangulate(bm, faces=[face for face in bm.faces if len(face.verts) > 4])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return fill


def lid(place, radius, low, high, rings=6, count=36):
    """A round plate that bulges outwards from low at its edge to high in the middle."""
    def fill(bm):
        loops = []
        for i in range(rings):
            part = 1 - i / rings
            out = low + (high - low) * (1 - part * part)
            loops.append([bm.verts.new(place(radius * part * math.cos(a), radius * part * math.sin(a), out))
                          for a in [math.tau * k / count for k in range(count)]])
        under = [bm.verts.new(place(radius * math.cos(a), radius * math.sin(a), low - 1.4))
                 for a in [math.tau * k / count for k in range(count)]]
        for lower, upper in zip([under, *loops], loops):
            for k in range(count):
                m = (k + 1) % count
                bm.faces.new((lower[k], lower[m], upper[m], upper[k]))
        bm.faces.new(loops[-1])
        bm.faces.new(under)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return fill


def rim(place, radius, out, thickness):
    return tube([place(radius * math.cos(a), radius * math.sin(a), out) for a in [math.tau * i / 32 for i in range(33)]], thickness)


def barrel(grip, top, bottom, radius, count=24):
    """A mug beside the hand that stands up when the arm points up."""
    def fill(bm):
        ends = [[bm.verts.new(grip + Vector((8.4 + radius * math.cos(a), radius * math.sin(a), -z)))
                 for a in [math.tau * k / count for k in range(count)]] for z in (top, bottom)]
        for k in range(count):
            m = (k + 1) % count
            bm.faces.new((ends[0][k], ends[0][m], ends[1][m], ends[1][k]))
        for end in ends:
            bm.faces.new(end)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return fill
