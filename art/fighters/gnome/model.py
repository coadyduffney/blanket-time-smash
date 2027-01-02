"""The Dank Gnome: a small gnome from an old online game, made of few flat faces, and the weapons he should not have.

Pure green is where the game puts the player's colour: on his tunic and his shoes. The hat is a dull green, which the
game leaves alone. His face has no other expression. Parts of a prop are only drawn in the animations that name it, and
his hat is a prop too, because it can stretch.
"""
import math

import bmesh
from mathutils import Vector

from rig import add_part, facet_material, outline_material, toon_material

# A big head on a tiny body.
BONES = {
    "hips": ((0, 0, 12), (0, 0, 15)),
    "chest": ((0, 0, 14), (0, 0, 23)),
    "head": ((0, 0, 24), (0, 0, 44)),
    "prop": ((0, 0, 0), (0, 0, 10)),  # For what does not move along with him.
}
for _side, _y in (("R", -1), ("L", 1)):
    BONES |= {
        f"arm.{_side}": ((0, 6.4 * _y, 21.5), (0, 7.6 * _y, 15)),
        f"forearm.{_side}": ((0, 7.6 * _y, 15), (0, 7.6 * _y, 8)),
        f"thigh.{_side}": ((0, 3.4 * _y, 12), (0, 3.8 * _y, 7.5)),
        f"shin.{_side}": ((0, 3.8 * _y, 7.5), (0, 3.8 * _y, 3)),
        f"foot.{_side}": ((0, 3.8 * _y, 3), (6, 3.8 * _y, 3)),
    }


def build(armature):
    skin = facet_material("Skin", "c9925f", (0.5, 0.7, 0.86, 1))
    ear_inside = facet_material("Inner ear", "9c6540", (0.7, 0.85, 1))
    hat = facet_material("Hat", "b3ba74", (0.46, 0.64, 0.82, 1))
    color = facet_material("Colour", "00ff00", (0.4, 0.55, 0.76, 1))
    trousers = facet_material("Trousers", "6d5637", (0.5, 0.7, 1))
    belt = facet_material("Belt", "4a3220", (0.6, 0.8, 1))
    white = toon_material("Eyes", "f4efe2", shade=1)
    iris = toon_material("Iris", "4a2d18", shade=1)
    dark = toon_material("Dark", "15100c", shade=1)
    brow = toon_material("Brows", "5d3a20", shade=1)
    lid_skin = toon_material("Lids", "a06d43", shade=1)
    lips = toon_material("Mouth", "6b3a26", shade=1)
    steel = facet_material("Steel", "d5dce4", (0.5, 0.7, 0.86, 1))
    gold = facet_material("Gold", "f0b93a", (0.5, 0.7, 0.86, 1))
    red = facet_material("Dragon metal", "c02a22", (0.45, 0.65, 0.85, 1))
    whip = facet_material("Whip", "7d3a4f", (0.5, 0.75, 1))
    leather = facet_material("Leather", "b5713a", (0.5, 0.7, 0.86, 1))
    wood = facet_material("Wood", "8a5a30", (0.5, 0.75, 1))
    cloth = facet_material("Cloth", "e4d3a0", (0.55, 0.72, 0.88, 1))
    line = (outline_material(), 1.1)

    def part(name, bone, material, shape, outlined=True, prop=None):
        add_part(armature, name, bone, material, line if outlined else None, shape, prop, smooth=False)

    part("Hips", "hips", trousers, loft([(9.5, 0, 4.6, 5.4), (15, 0, 5.2, 6)]))
    part("Tunic", "chest", color, loft([(10.5, 0, 6.8, 7.8), (15, 0, 5.6, 6.6), (21, 0, 5, 6.4), (24.5, 0, 3, 4)]))
    part("Belt", "chest", belt, loft([(14, 0, 6, 7.1), (16, 0, 5.9, 7)]), False)
    part("Buckle", "chest", gold, block((6, 0, 15), (0.7, 1.5, 1.5)), False)
    part("Collar", "chest", hat, loft([(22, 0.3, 4.8, 6), (25, 0.5, 3.6, 4.4)]))
    for side, y in (("R", -1), ("L", 1)):
        part(f"Arm {side}", f"arm.{side}", color, limb((0, 6.4 * y, 22), (0, 7.6 * y, 14.5), 2.7, 2.9))
        part(f"Forearm {side}", f"forearm.{side}", skin, limb((0, 7.6 * y, 15), (0, 7.6 * y, 10), 1.9, 1.8))
        part(f"Hand {side}", f"forearm.{side}", skin, rock((0.3, 7.6 * y, 8), (2.7, 2.3, 2.9)))
        part(f"Thigh {side}", f"thigh.{side}", trousers, limb((0, 3.4 * y, 12), (0, 3.8 * y, 7), 3, 2.7))
        part(f"Shin {side}", f"shin.{side}", trousers, limb((0, 3.8 * y, 8), (0, 3.8 * y, 3), 2.7, 2.5))
        part(f"Shoe {side}", f"foot.{side}", color, wedge(3.8 * y))

    # The face: broad at the brow, narrow at the chin, and far too calm.
    part("Head", "head", skin, loft([
        (23, 3, 2.6, 3), (25, 2.6, 5.6, 5.4), (29.5, 1.6, 8, 7.9), (35, 0.8, 9, 9.4), (40, 0.2, 9, 9.6), (44, -0.4, 7.6, 8.2)]))
    part("Nose", "head", skin, points(
        [(8.4, -1.5, 37.6), (8.4, 1.5, 37.6), (15.6, -1.7, 32.6), (15.6, 1.7, 32.6), (17.6, 0, 30.4), (14.6, -2.5, 29.4),
         (14.6, 2.5, 29.4), (9, -3.1, 29.6), (9, 3.1, 29.6)]))
    for side, y in (("R", -1), ("L", 1)):
        part(f"Ear {side}", "head", skin, points(
            [(2.6, 8.2 * y, 38.4), (2.2, 8.2 * y, 30.6), (-1.6, 8.4 * y, 35), (0.4, 15 * y, 41), (0.2, 15 * y, 34.4),
             (-2.2, 15 * y, 38), (-2.4, 25 * y, 43.6)]))
        part(f"Inner ear {side}", "head", ear_inside, points(
            [(3, 9.6 * y, 37), (2.8, 9.6 * y, 33), (1.4, 15 * y, 39.6), (1.3, 15 * y, 36.2), (-0.6, 20.5 * y, 41.2), (0.6, 12 * y, 36)]),
             False)
        eye(part, y, white, iris, dark, lid_skin, brow)
    part("Mouth", "head", lips, strip([(9.75, -3.6, 26.9), (10.5, -1.4, 26.6), (10.5, 1.4, 26.6), (9.75, 3.6, 26.9)], 0.9), False)

    def prop(name, *parts):
        for i, (bone, material, shape, *outlined) in enumerate(parts):
            part(f"{name} {i}", bone, material, shape, not outlined, name)

    brim = (40.4, -0.2, 10.6, 11.4)
    prop("hat", ("head", hat, loft([
        brim, (43, -0.4, 10.2, 10.8), (51, -1.4, 7.8, 8.2), (60, -3, 4.9, 5.1), (69, -5.4, 2.1, 2.2), (74, -7.6, 0.2, 0.2)], 9)))
    prop("spike", ("head", hat, loft([
        brim, (43, -0.2, 10.2, 10.8), (56, 0, 7.4, 7.8), (74, 0, 4.6, 4.8), (94, 0, 2, 2), (110, 0, 0.2, 0.2)], 9)))

    # What he holds points down here, which is forward once he raises his arm.
    hand, y = "forearm.R", -7.8
    prop("dagger",
         (hand, belt, limb((0, y, 10.5), (0, y, 5), 1.1, 1.1)),
         (hand, gold, block((0, y, 4.6), (4.2, 1.4, 0.9))),
         (hand, red, points([(-2.6, y, 4), (2.6, y, 4), (0, y - 0.9, 4), (0, y + 0.9, 4), (-3.6, y, -4), (2.2, y, -6),
                             (0, y - 0.9, -6), (0, y + 0.9, -6), (1.6, y, -15)])))
    prop("sword",
         (hand, belt, limb((0, y, 15), (0, y, 1), 1.4, 1.4)),
         (hand, gold, rock((0, y, 16.5), (2.6, 2.2, 2.6))),
         (hand, gold, points([(-11, y, 3.5), (11, y, 3.5), (-8, y, -2.5), (8, y, -2.5), (0, y - 2.4, -1), (0, y + 2.4, -1), (0, y, 4)])),
         (hand, red, rock((0, y - 2.3, -0.5), (1.8, 1.2, 1.8)), False),
         (hand, steel, points([(-4.6, y, -2), (4.6, y, -2), (0, y - 1.5, -2), (0, y + 1.5, -2), (-6.6, y, -44), (6.6, y, -44),
                               (0, y - 1.5, -46), (0, y + 1.5, -46), (0, y, -60)])),
         (hand, gold, points([(-1.1, y - 1.7, -4), (1.1, y - 1.7, -4), (0, y - 2.1, -4), (0, y - 1.9, -40), (-0.9, y - 1.6, -36), (0.9, y - 1.6, -36)]), False))
    prop("whip", (hand, belt, limb((0, y, 11), (0, y, 2), 1.5, 1.2)),
         (hand, whip, snake([(0, y, 2), (1.6, y, -10), (-1.6, y, -22), (1.4, y, -34), (-1, y, -46), (0.6, y, -57)], 1.9, 0.7)),
         (hand, red, points([(-2.2, y, -56), (2.6, y, -56), (0.4, y - 1.8, -57), (0.4, y + 1.8, -57), (0.4, y, -66)])))
    prop("coil", (hand, belt, limb((0, y, 11), (0, y, 2), 1.5, 1.2)),
         (hand, whip, snake([(0, y, 2), (4, y, -3), (7, y - 1, -10), (3, y - 2, -16), (-4, y - 2, -14), (-5, y - 1, -7), (1, y, -5), (4, y + 1, -11),
                             (0, y + 1, -18)], 1.7, 0.8)))
    prop("ball", (hand, leather, rock((1, y, 2.6), (5.6, 5.6, 5.6), 9, 6)))

    # A wing of cloth on his back. He lies under it while he flies.
    frame = [((-9, 0, 46), (-9, 0, -4)), ((-9, 0, 44), (-22, -50, 12)), ((-9, 0, 44), (-22, 50, 12))]
    prop("glider",
         *[("chest", cloth, points([(-9, 0, 46), (-9, 0, 0), (-22, 50 * s, 13), (-21, 46 * s, 0), (-10.4, 0, 46), (-10.4, 0, 0),
                                    (-15, 22 * s, -5)])) for s in (-1, 1)],
         *[("chest", wood, limb(a, b, 1.3, 1.1)) for a, b in frame])

    # What appears above him when he casts Vengeance. The game draws it from its own pictures.
    bone = facet_material("Bone", "e0696a", (0.45, 0.62, 0.8, 1))
    teeth = facet_material("Teeth", "f0dcae", (0.6, 0.8, 1))
    for name, drop in (("skull", 0), ("open skull", 6)):
        prop(name,
             ("prop", bone, loft([(25, -1, 11, 10), (31, -2, 16, 14.5), (41, -4, 20, 17.5), (51, -5, 18, 15.5), (58, -6, 10, 9)])),
             ("prop", bone, loft([(13, 5, 6, 6.5), (19, 5, 8.5, 9.5), (24, 4.5, 10.5, 12), (30, 3, 12, 13)])),
             *[("prop", dark, points([(12, 2 * s, 23), (11, 9.5 * s, 27.5), (9.5, 10 * s, 23), (12, 4 * s, 19.5), (15.8, 2 * s, 23.5),
                                      (14.4, 9 * s, 27), (13.8, 9 * s, 23), (14.6, 4 * s, 20)]), False) for s in (-1, 1)],
             ("prop", dark, points([(12, -2, 15.5), (12, 2, 15.5), (13.5, -1.9, 15.5), (13.5, 1.9, 15.5), (14.6, 0, 20), (12, 0, 20)]), False),
             *[("prop", teeth, block((9.6, y, 11.8), (1.6, 1, 1.9))) for y in (-3.6, -1.2, 1.2, 3.6)],
             ("prop", dark, block((5, 0, 9 - drop / 2), (4, 4.2, 3 + drop / 2)), False),
             *[("prop", teeth, block((9 - drop / 4, y, 7.6 - drop), (1.4, 1, 1.7))) for y in (-2.4, 0, 2.4)],
             *[("prop", bone, points([(-3, 8 * s, 20), (1, 8.6 * s, 20), (-3, 7.6 * s, 7 - drop), (2, 7.8 * s, 7 - drop), (-2, 6 * s, 20),
                                      (-1, 5.6 * s, 7 - drop)])) for s in (-1, 1)],
             ("prop", bone, points([(-3, -7.6, 7 - drop), (-3, 7.6, 7 - drop), (9.6 - drop / 4, -4.4, 6.4 - drop), (9.6 - drop / 4, 4.4, 6.4 - drop),
                                    (-2, -6, 2 - drop), (-2, 6, 2 - drop), (9 - drop / 4, -3.2, 0.6 - drop), (9 - drop / 4, 3.2, 0.6 - drop)])))

    # Level up!
    sparks = []
    for at, material, size in (((-62, 30, 72), gold, 15), ((26, 30, 72), red, 15), ((32, 30, 30), cloth, 10), ((-58, 30, 26), color, 10)):
        for i in range(10):
            a = math.tau * i / 10
            out = Vector((math.cos(a), 0, math.sin(a)))
            sparks.append(("prop", material, limb(Vector(at) + out * size * 0.38, Vector(at) + out * size, 0.7, 1.7)))
        sparks.append(("prop", material, rock(at, (2.6, 2.6, 2.6))))
    prop("fireworks", *sparks)


def eye(part, side, white, iris, dark, lid, brow):
    """Half shut, and looking sideways at whoever plays."""
    def on(y, z, above):
        # The face is flat between the edges of its rings. This follows it closely enough.
        bend = (abs(y) / 9.2) ** 2.4
        return 0.9 + 8.5 * (1 - bend) ** 0.5 + above, y, z

    middle = 4.6 * side
    outline = [(-3.1, 0), (-2.2, 1), (2.2, 1), (3.1, 0), (1.9, -1.9), (-1.9, -1.9)]
    part(f"Eye {side}", "head", white, sheet([on(middle + y, 36 + z, 0.35) for y, z in outline]), False)
    look = middle - 1.0
    part(f"Iris {side}", "head", iris, sheet([on(look + y, 35.8 + z, 0.6) for y, z in
                                              ((-1.5, 1.1), (1.5, 1.1), (1.5, -0.7), (0.7, -1.6), (-0.7, -1.6), (-1.5, -0.7))]), False)
    part(f"Pupil {side}", "head", dark, sheet([on(look + y, 35.8 + z, 0.8) for y, z in
                                               ((-0.75, 1.1), (0.75, 1.1), (0.75, -0.6), (-0.75, -0.6))]), False)
    part(f"Lid {side}", "head", lid, sheet([on(middle + y, 36 + z, 0.7) for y, z in
                                            ((-3.4, 0.2), (-2.4, 2.7), (2.4, 2.7), (3.4, 0.2), (2.2, 0.75), (-2.2, 0.75))]), False)
    part(f"Lash {side}", "head", dark, strip([on(middle + y, 36 + z, 0.8) for y, z in ((-3.4, 0.1), (-2.2, 0.8), (2.2, 0.8), (3.4, 0.1))], 0.65), False)
    part(f"Brow {side}", "head", brow, strip([on(middle + y, 39.4 + z, 0.7) for y, z in ((-3.4, 0), (0, 0.5), (3.2, 0))], 1.3), False)


def loft(rings, sides=8):
    """A shape through rings of (height, x of the middle, radius along x, radius along y), closed at both ends."""
    def fill(bm):
        loops = [[bm.verts.new((x + rx * math.cos(a), ry * math.sin(a), z))
                  for a in (math.tau * (i + 0.5) / sides for i in range(sides))] for z, x, rx, ry in rings]
        for lower, upper in zip(loops, loops[1:]):
            for i in range(sides):
                j = (i + 1) % sides
                bm.faces.new((lower[i], lower[j], upper[j], upper[i]))
        bm.faces.new(list(reversed(loops[0])))
        bm.faces.new(loops[-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return fill


def points(corners):
    """The smallest shape without dents around some points."""
    def fill(bm):
        for corner in corners:
            bm.verts.new(corner)
        found = bmesh.ops.convex_hull(bm, input=bm.verts[:])
        bmesh.ops.delete(bm, geom=list({v for v in found["geom_interior"] + found["geom_unused"] if isinstance(v, bmesh.types.BMVert)}),
                         context="VERTS")
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return fill


def block(middle, half):
    return points([(middle[0] + a * half[0], middle[1] + b * half[1], middle[2] + c * half[2])
                   for a in (-1, 1) for b in (-1, 1) for c in (-1, 1)])


def rock(middle, radii, sides=7, rows=5):
    def fill(bm):
        bmesh.ops.create_uvsphere(bm, u_segments=sides, v_segments=rows, radius=1)
        for vert in bm.verts:
            vert.co = Vector(middle) + Vector(a * b for a, b in zip(vert.co, radii))
    return fill


def limb(start, end, start_radius, end_radius, sides=6):
    return snake([start, end], start_radius, end_radius, sides)


def snake(path, start_radius, end_radius, sides=6):
    """A thing with flat sides along a path that gets thinner."""
    path = [Vector(p) for p in path]

    def fill(bm):
        loops = []
        for i, at in enumerate(path):
            along = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
            side = along.cross(Vector((0, 1, 0)))
            side = (side if side.length > 0.1 else Vector((1, 0, 0))).normalized()
            other = along.cross(side)
            radius = start_radius + (end_radius - start_radius) * i / (len(path) - 1)
            loops.append([bm.verts.new(at + (side * math.cos(a) + other * math.sin(a)) * radius)
                          for a in (math.tau * k / sides for k in range(sides))])
        for lower, upper in zip(loops, loops[1:]):
            for i in range(sides):
                j = (i + 1) % sides
                bm.faces.new((lower[i], lower[j], upper[j], upper[i]))
        bm.faces.new(list(reversed(loops[0])))
        bm.faces.new(loops[-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return fill


def wedge(y):
    """A shoe with a pointed toe that turns up."""
    return points([(-3.2, y - 2.4, 0), (-3.2, y + 2.4, 0), (-3, y - 2.2, 5), (-3, y + 2.2, 5), (2.4, y - 2.4, 5), (2.4, y + 2.4, 5),
                   (6, y - 2.4, 0), (6, y + 2.4, 0), (10.4, y, 4.6), (9, y, 1)])


def sheet(corners):
    """A flat piece of the face."""
    def fill(bm):
        bm.faces.new([bm.verts.new(corner) for corner in corners])
    return fill


def strip(path, height):
    """A flat line across the face."""
    def fill(bm):
        rows = [(bm.verts.new((x, y, z - height / 2)), bm.verts.new((x, y, z + height / 2))) for x, y, z in path]
        for (a, b), (c, d) in zip(rows, rows[1:]):
            bm.faces.new((a, c, d, b))
    return fill
