"""John Blanket Time, the base fighter: the hooded figure from the logo. Other human-shaped fighters can start from a copy of this.

The hoodie is pure green because the game replaces green with the player's colour. Use green for nothing else.
"""
import math

from rig import add_part, capsule, ellipsoid, outline_material, toon_material, tube


# Where the lit end of the joint is in the rest pose. The game lets smoke rise from there.
SMOKE = ("head", (24.5, 6.5, 44.6))


def build(armature):
    hoodie = toon_material("Hoodie", "00ff00", shade=0.5)
    skin = toon_material("Hands", "efe3c4")
    trousers = toon_material("Trousers", "3b4450", shade=0.5)
    shoes = toon_material("Shoes", "f3ead2")
    sole = toon_material("Soles", "d96a28")
    face = toon_material("Face", "14181b", shade=1)
    eyes = toon_material("Eyes", "ff9a3c", shade=1)
    paper = toon_material("Paper", "f6eeda", shade=0.8)
    ember = toon_material("Ember", "ff5a1f", shade=1)
    glow = toon_material("Glow", "ffd23c", shade=1)
    line = (outline_material(), 1.15)

    def part(name, bone, material, shape, outlined=True):
        add_part(armature, name, bone, material, line if outlined else None, shape)

    part("Belly", "hips", hoodie, capsule((0, 0, 21), (0, 0, 27), 8.2, 8.6, width=1.12))
    part("Chest", "chest", hoodie, capsule((0, 0, 27), (0, 0, 34), 8.6, 8.2, width=1.2))
    part("Pocket", "hips", hoodie, ellipsoid((5.2, 0, 23.5), (4.6, 6.2, 3.6)))
    for y in (-2.6, 2.6):
        part(f"String {y}", "chest", shoes, tube([(7.6, y, 37), (9.3, y * 1.1, 33), (9.2, y * 1.2, 29.5)], 0.75), False)

    part("Hood", "head", hoodie, ellipsoid((0, 0, 50), (13.6, 13.8, 14)))
    part("Hood tip", "head", hoodie, capsule((-4, 0, 55), (-13, 0, 60), 9, 2.6))
    part("Face", "head", face, ellipsoid((5.6, 0, 49), (9.6, 10.4, 10.2)), False)
    for y in (-4.1, 4.1):
        arc = []
        for i in range(7):
            angle = math.pi * i / 6
            side = y + 2.5 * math.cos(angle)
            up = 48.6 + 2.9 * math.sin(angle)
            arc.append((face_depth(side, up) + 0.3, side, up))
        part(f"Eye {y}", "head", eyes, tube(arc, 1.0), False)

    # Thin at the mouth and thick at the lit end, as in the logo.
    part("Joint", "head", paper, capsule((14, 1, 43), (22.5, 5.5, 44.4), 0.7, 1.9))
    part("Ember", "head", ember, ellipsoid((23.6, 6.1, 44.5), (2.1, 2.1, 2.1)))
    part("Glow", "head", glow, ellipsoid((24.2, 5.2, 44.9), (1.7, 1.7, 1.5)), False)

    for side, y in (("R", -1), ("L", 1)):
        part(f"Sleeve {side}", f"arm.{side}", hoodie, capsule((0, 9 * y, 34.5), (0, 10 * y, 25), 4.6, 4.3))
        part(f"Cuff {side}", f"forearm.{side}", hoodie, capsule((0, 10 * y, 25), (0, 10 * y, 18), 4.3, 4.5))
        part(f"Hand {side}", f"forearm.{side}", skin, ellipsoid((0.4, 10 * y, 12.6), (5, 4.6, 5)))
        part(f"Thigh {side}", f"thigh.{side}", trousers, capsule((0, 4.5 * y, 19.5), (0, 5 * y, 11.5), 5, 4.2))
        part(f"Shin {side}", f"shin.{side}", trousers, capsule((0, 5 * y, 11.5), (0, 5 * y, 5), 4.2, 3.9))
        part(f"Sole {side}", f"foot.{side}", sole, capsule((-1.5, 5 * y, 1.9), (6, 5 * y, 1.9), 2.2, 2.2, width=1.9))
        part(f"Shoe {side}", f"foot.{side}", shoes, capsule((-0.5, 5 * y, 4.1), (5.6, 5 * y, 3.5), 3.8, 3.2, width=1.15))


def face_depth(y, z):
    """Where the front of the face is, for putting the eyes on it."""
    return 5.6 + 9.6 * math.sqrt(max(0, 1 - (y / 10.4) ** 2 - ((z - 49) / 10.2) ** 2))
