"""Meatball with Glasses: one big ball with thick glasses, stubby legs and gloves that float beside him.

Pure green is where the game puts the player's colour: on the lenses and the shoes.
"""
import math

import bmesh
from mathutils import Vector, noise

from rig import add_part, capsule, ellipsoid, outline_material, toon_material, tube

CENTRE = Vector((0, 0, 36))
RADII = Vector((26, 26.5, 25))

BONES = {
    "hips": ((0, 0, 13), (0, 0, 18)),
    "chest": ((0, 0, 18), (0, 0, 32)),
    "head": ((0, 0, 36), (0, 0, 60)),  # It carries the whole ball, which so turns around its own middle.
}
for _side, _y in (("R", -1), ("L", 1)):
    BONES |= {
        f"arm.{_side}": ((5, 22 * _y, 38), (5, 23 * _y, 26)),
        f"forearm.{_side}": ((5, 23 * _y, 26), (5, 23 * _y, 12)),
        f"thigh.{_side}": ((0, 9.5 * _y, 15), (0, 9.5 * _y, 9)),
        f"shin.{_side}": ((0, 9.5 * _y, 9), (0, 9.5 * _y, 3)),
        f"foot.{_side}": ((0, 9.5 * _y, 3), (7, 9.5 * _y, 3)),
    }


def build(armature):
    meat = toon_material("Meat", "a05c34", shade=0.66)
    spots = toon_material("Spots", "70391e", shade=0.8)
    crumbs = toon_material("Crumbs", "cf9560", shade=0.85)
    frame = toon_material("Frame", "15181b", shade=1)
    lens = toon_material("Lens", "00ff00", shade=0.72)
    white = toon_material("White", "fffaf0", shade=1)
    mouth = toon_material("Mouth", "3a170c", shade=1)
    glove = toon_material("Gloves", "f3ead2")
    trousers = toon_material("Legs", "70391e", shade=0.7)
    shoe = toon_material("Shoes", "00ff00", shade=0.55)
    sole = toon_material("Soles", "f3ead2")
    line = (outline_material(), 1.3)

    def part(name, bone, material, shape, outlined=True):
        add_part(armature, name, bone, material, line if outlined else None, shape)

    part("Ball", "head", meat, lumpy_ball)
    for i, (turn, up, size) in enumerate([
            (-78, 10, 4.2), (-62, -30, 3.4), (-95, -12, 2.8), (-70, 46, 3.6), (-20, 62, 3.0), (-112, 30, 3.8),
            (-130, -20, 4.4), (40, 48, 3.4), (70, 5, 4.0), (62, -35, 3.2), (100, 30, 3.6), (150, 10, 4.5),
            (-165, 40, 4.0), (-34, -44, 2.8), (20, -50, 3.0), (-50, 24, 2.4)]):
        part(f"Spot {i}", "head", crumbs if i % 3 == 2 else spots, patch(turn, up, size), False)

    for y in (-9.6, 9.6):
        middle = on_ball(y, 42.5, 1.5)
        rim = [middle + Vector((-abs(math.cos(a)) * 0.9, 8.1 * math.cos(a), 7.6 * math.sin(a)))
               for a in [math.tau * i / 20 for i in range(21)]]
        part(f"Rim {y}", "head", frame, tube(rim, 2.0), False)
        part(f"Lens {y}", "head", lens, ellipsoid(middle, (1.4, 7.9, 7.4)), False)
        part(f"Pupil {y}", "head", frame, ellipsoid(middle + Vector((1.4, 0.4, -0.6)), (1.2, 2.7, 3.5)), False)
        part(f"Shine {y}", "head", white, ellipsoid(middle + Vector((2.0, -3.4, 3.4)), (0.9, 1.8, 1.8)), False)
        side = 1 if y > 0 else -1
        part(f"Temple {y}", "head", frame,
             tube([on_ball(16.5 * side, 43, 1.8), on_ball(22 * side, 43.4, 1.2), Vector((4, 27 * side, 43.6)),
                   Vector((-6, 26.5 * side, 41.5))], 1.6), False)
        part(f"Brow {y}", "head", mouth,
             tube([on_ball(4.5 * side, 53.2, 1), on_ball(10 * side, 55.2, 1), on_ball(15 * side, 54, 1)], 1.5), False)
    part("Bridge", "head", frame, tube([on_ball(-2.4, 44, 2.6), on_ball(0, 45, 2.9), on_ball(2.4, 44, 2.6)], 1.9), False)
    part("Mouth", "head", mouth,
         tube([on_ball(y, 25.6 + 0.028 * y * y, 0.3) for y in range(-9, 10, 2)], 1.25), False)

    for side, y in (("R", -1), ("L", 1)):
        part(f"Glove {side}", f"forearm.{side}", glove, ellipsoid((5.5, 23 * y, 12), (7.4, 6.8, 7.2)))
        part(f"Cuff {side}", f"forearm.{side}", glove, capsule((5, 23 * y, 16.5), (5, 23 * y, 17.5), 4.8, 4.8))
        part(f"Leg {side}", f"thigh.{side}", trousers, capsule((0, 9.5 * y, 16), (0, 9.5 * y, 9), 4.6, 4.2))
        part(f"Shin {side}", f"shin.{side}", trousers, capsule((0, 9.5 * y, 9), (0, 9.5 * y, 5), 4.2, 4))
        part(f"Sole {side}", f"foot.{side}", sole, capsule((-2, 9.5 * y, 1.9), (7.5, 9.5 * y, 1.9), 2.2, 2.2, width=2.4))
        part(f"Shoe {side}", f"foot.{side}", shoe, capsule((-1, 9.5 * y, 4.6), (7, 9.5 * y, 4), 4.8, 4.1, width=1.15))


def lumpy_ball(bm):
    bmesh.ops.create_uvsphere(bm, u_segments=72, v_segments=44, radius=1)
    for vert in bm.verts:
        out = vert.co.normalized()
        vert.co = CENTRE + Vector(a * b for a, b in zip(out, RADII)) * lump(out)


def lump(out):
    """How far the surface goes in a direction. The face is smooth, so that the glasses sit well."""
    rough = 1 - min(1, max(0, (out.x - 0.55) / 0.3))
    return 1 + rough * (0.05 * noise.noise(out * 3.1) + 0.035 * noise.noise(out * 6.5 + Vector((7, 0, 0))))


def on_ball(y, z, above):
    """A place on the front of the ball, or a little above its surface."""
    left = 1 - (y / RADII.y) ** 2 - ((z - CENTRE.z) / RADII.z) ** 2
    return Vector((RADII.x * math.sqrt(max(0, left)) + above, y, z))


def patch(turn, up, size):
    """A flat bump of another colour, at an angle around the ball from its front."""
    turn, up = math.radians(turn), math.radians(up)
    out = Vector((math.cos(up) * math.cos(turn), math.cos(up) * math.sin(turn), math.sin(up)))
    middle = CENTRE + Vector(a * b for a, b in zip(out, RADII)) * lump(out) * 0.985

    def fill(bm):
        bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=size)
        flat = out.to_track_quat("Z", "Y").to_matrix()
        for vert in bm.verts:
            vert.co = middle + flat @ Vector((vert.co.x * 1.2, vert.co.y * 0.85, vert.co.z * 0.3))
    return fill
