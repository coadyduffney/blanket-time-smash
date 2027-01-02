"""The skeleton that all fighters share, and helpers for building a model on it.

One Blender unit is one game unit. The fighter stands on z = 0, faces +X, and the camera looks along +Y, so the
right arm and leg (.R) are the ones nearest to the camera. In the rest pose, the arms and legs hang straight down.
"""
import math

import bmesh
import bpy
from mathutils import Matrix, Vector

# name: (parent, start, end)
BONES = {
    "hips": (None, (0, 0, 20), (0, 0, 25)),
    "chest": ("hips", (0, 0, 25), (0, 0, 38)),
    "head": ("chest", (0, 0, 38), (0, 0, 62)),
}
for _side, _y in (("R", -1), ("L", 1)):
    BONES |= {
        f"arm.{_side}": ("chest", (0, 9 * _y, 35), (0, 10 * _y, 25)),
        f"forearm.{_side}": (f"arm.{_side}", (0, 10 * _y, 25), (0, 10 * _y, 15)),
        f"thigh.{_side}": ("hips", (0, 4.5 * _y, 20), (0, 5 * _y, 11.5)),
        f"shin.{_side}": (f"thigh.{_side}", (0, 5 * _y, 11.5), (0, 5 * _y, 3)),
        f"foot.{_side}": (f"shin.{_side}", (0, 5 * _y, 3), (7, 5 * _y, 3)),
    }

UPRIGHT = {"hips", "chest", "head"}


def create_armature(changes=None):
    """A model with another shape can move bones, and add some of its own.

    The changes are like BONES, without the parent. A new bone can name one after its start and end.
    """
    armature = bpy.data.objects.new("Skeleton", bpy.data.armatures.new("Skeleton"))
    bpy.context.collection.objects.link(armature)
    bpy.context.view_layer.objects.active = armature
    bpy.ops.object.mode_set(mode="EDIT")
    for name, (parent, start, end) in BONES.items():
        start, end = (changes or {}).get(name, (start, end))
        bone = armature.data.edit_bones.new(name)
        bone.head, bone.tail = start, end
        if parent:
            bone.parent = armature.data.edit_bones[parent]
    for name in set(changes or {}) - set(BONES):
        bone = armature.data.edit_bones.new(name)
        bone.head, bone.tail, *parent = changes[name]
        if parent:
            bone.parent = armature.data.edit_bones[parent[0]]
    bpy.ops.object.mode_set(mode="OBJECT")
    return armature


def pose(armature, angles, longer=None):
    """Turns each bone relative to its parent. Angles are (forward, outward, twist) in degrees.

    Forward is towards +X for every bone: the back leans forward, and an arm or leg swings forward.
    Longer moves the part on a bone outwards along it, which only looks right if nothing joins it to the next.
    """
    for bone in armature.pose.bones:
        forward, outward, twist = angles.get(bone.name, (0, 0, 0))
        if bone.name not in UPRIGHT:
            forward = -forward
        if bone.name.endswith(".R"):
            outward, twist = -outward, -twist
        turn = (Matrix.Rotation(math.radians(twist), 3, "Z")
                @ Matrix.Rotation(math.radians(forward), 3, "Y")
                @ Matrix.Rotation(math.radians(outward), 3, "X"))
        rest = bone.bone.matrix_local.to_3x3()
        out = Matrix.Translation((0, (longer or {}).get(bone.name, 0), 0))
        bone.matrix_basis = (rest.inverted() @ turn @ rest).to_4x4() @ out


def lowest_foot(armature):
    """The height of the lowest sole in the current pose, before the fighter is moved."""
    soles = []
    for side in "RL":
        foot = armature.pose.bones[f"foot.{side}"]
        moved = foot.matrix @ foot.bone.matrix_local.inverted()
        rest = foot.bone.head_local
        soles += [(moved @ (rest + Vector(offset))).z for offset in ((-3, 0, -3), (8, 0, -3))]
    return min(soles)


def add_part(armature, name, bone, material, outline, shape, prop=None, smooth=True):
    """Adds a mesh that follows one bone. The shape function fills a bmesh, in rest pose coordinates.

    A part of a prop is only there in the animations that name the prop. Without smooth, every flat face shows.
    """
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    shape(bm)
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    for polygon in mesh.polygons:
        polygon.use_smooth = smooth
    part = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(part)
    mesh.materials.append(material)
    part.parent = armature
    if prop:
        part["prop"] = prop
    group = part.vertex_groups.new(name=bone)
    group.add(range(len(mesh.vertices)), 1, "REPLACE")
    part.modifiers.new("Skeleton", "ARMATURE").object = armature
    if outline:
        # A slightly larger copy, turned inside out, shows only around the edges.
        mesh.materials.append(outline[0])
        shell = part.modifiers.new("Outline", "SOLIDIFY")
        shell.thickness = outline[1]
        shell.offset = 1
        shell.use_flip_normals = True
        shell.use_rim = False
        shell.material_offset = 1
    return part


def capsule(start, end, start_radius, end_radius, width=1.0, segments=20, rings=7):
    """A rounded, tapered limb. Width stretches it sideways (along Y)."""
    start, end = Vector(start), Vector(end)
    axis = (end - start).normalized() if (end - start).length > 1e-6 else Vector((0, 0, 1))
    side = axis.orthogonal().normalized()
    other = axis.cross(side)
    middle = (start.y + end.y) / 2

    def fill(bm):
        profile = [(start, start_radius, -math.pi / 2 * (1 - i / rings)) for i in range(rings + 1)]
        profile += [(end, end_radius, math.pi / 2 * i / rings) for i in range(rings + 1)]
        loops = []
        for centre, radius, angle in profile:
            loop = []
            for i in range(segments):
                turn = 2 * math.pi * i / segments
                out = side * math.cos(turn) + other * math.sin(turn)
                point = centre + axis * radius * math.sin(angle) + out * max(radius * math.cos(angle), 0.01)
                point.y = middle + (point.y - middle) * width
                loop.append(bm.verts.new(point))
            loops.append(loop)
        for lower, upper in zip(loops, loops[1:]):
            for i in range(segments):
                j = (i + 1) % segments
                bm.faces.new((lower[i], lower[j], upper[j], upper[i]))
        bm.faces.new(list(reversed(loops[0])))
        bm.faces.new(loops[-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return fill


def ellipsoid(centre, radii):
    def fill(bm):
        bmesh.ops.create_uvsphere(bm, u_segments=28, v_segments=16, radius=1)
        for vert in bm.verts:
            vert.co = Vector(centre) + Vector(a * b for a, b in zip(vert.co, radii))
    return fill


def box(centre, half, corner):
    """A box with rounded edges. Half is half of its size along each axis."""
    def fill(bm):
        bmesh.ops.create_cube(bm, size=2)
        for vert in bm.verts:
            vert.co = Vector(centre) + Vector(a * b for a, b in zip(vert.co, half))
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=corner, segments=3, profile=0.5, affect="EDGES", clamp_overlap=True)
    return fill


def tube(points, radius, segments=8):
    """A rounded line through the points."""
    points = [Vector(p) for p in points]

    def fill(bm):
        for start, end in zip(points, points[1:]):
            part = bmesh.new()
            capsule(start, end, radius, radius, segments=segments, rings=3)(part)
            mesh = bpy.data.meshes.new("segment")
            part.to_mesh(mesh)
            part.free()
            bm.from_mesh(mesh)
            bpy.data.meshes.remove(mesh)
    return fill


def toon_material(name, color, shade=0.68, light=None):
    """Two flat tones, worked out from the direction of the surface, so no lamps are needed."""
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    nodes.clear()
    geometry = nodes.new("ShaderNodeNewGeometry")
    dot = nodes.new("ShaderNodeVectorMath")
    dot.operation = "DOT_PRODUCT"
    dot.inputs[1].default_value = Vector(light or (-0.35, -0.55, 0.75)).normalized()
    step = nodes.new("ShaderNodeMath")
    step.operation = "GREATER_THAN"
    step.inputs[1].default_value = 0.12
    mix = nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    colors = [socket for socket in mix.inputs if socket.type == "RGBA"]
    colors[0].default_value = (*[c * shade for c in linear(color)], 1)
    colors[1].default_value = (*linear(color), 1)
    emission = nodes.new("ShaderNodeEmission")
    output = nodes.new("ShaderNodeOutputMaterial")
    links.new(geometry.outputs["Normal"], dot.inputs[0])
    links.new(dot.outputs["Value"], step.inputs[0])
    links.new(step.outputs[0], mix.inputs[0])
    links.new([s for s in mix.outputs if s.type == "RGBA"][0], emission.inputs["Color"])
    links.new(emission.outputs[0], output.inputs["Surface"])
    return material


def facet_material(name, color, tones=(0.5, 0.68, 0.84, 1)):
    """Several flat tones from dark to light, so that the faces of a shape that is not smooth stand apart."""
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    nodes.clear()
    geometry = nodes.new("ShaderNodeNewGeometry")
    dot = nodes.new("ShaderNodeVectorMath")
    dot.operation = "DOT_PRODUCT"
    dot.inputs[1].default_value = Vector((-0.1, -0.62, 0.78)).normalized()
    half = nodes.new("ShaderNodeMath")
    half.operation = "MULTIPLY_ADD"
    half.inputs[1].default_value = half.inputs[2].default_value = 0.5
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.interpolation = "CONSTANT"
    elements = ramp.color_ramp.elements
    while len(elements) < len(tones):
        elements.new(1)
    for i, tone in enumerate(tones):
        elements[i].position = 0 if i == 0 else 0.42 + 0.44 * (i - 1) / max(1, len(tones) - 2)
        elements[i].color = (*[c * tone for c in linear(color)], 1)
    emission = nodes.new("ShaderNodeEmission")
    output = nodes.new("ShaderNodeOutputMaterial")
    links.new(geometry.outputs["Normal"], dot.inputs[0])
    links.new(dot.outputs["Value"], half.inputs[0])
    links.new(half.outputs[0], ramp.inputs[0])
    links.new(ramp.outputs[0], emission.inputs["Color"])
    links.new(emission.outputs[0], output.inputs["Surface"])
    return material


def outline_material(color="101416"):
    material = toon_material("Outline", color, shade=1)
    material.use_backface_culling = True
    return material


def linear(hex_color):
    values = [int(hex_color[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in values]
