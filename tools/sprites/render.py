"""Runs inside Blender. Use tools/render_sprites.py, which finds Blender and starts this."""
import argparse
import importlib.util
import json
import math
import pathlib
import sys
import tempfile

sys.dont_write_bytecode = True
import bpy  # noqa: E402
import numpy as np
from mathutils import Matrix, Vector

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import rig  # noqa: E402

PIXELS_PER_UNIT = 2.5
VIEW = (-80, -45, 80, 115)  # Left, bottom, right and top of what the camera sees, in units from the feet.
BODY_TURN = -32  # Turns the front of the fighter towards the camera.
HEAD_TURN = -20
PIVOT = 28  # The height around which a fighter somersaults.
STICKER = (0xF6 / 255, 0xEE / 255, 0xDA / 255)
STICKER_WIDTH = 2.6  # In pixels.
SHEET_WIDTH = 4096
GAP = 8  # Smaller copies of the sheet, for zooming out, must not blend neighbours.


def load(path):
    spec = importlib.util.spec_from_file_location(path.stem, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def blend(a, b, part):
    if isinstance(a, tuple):
        return tuple(blend(x, y, part) for x, y in zip(a, b))
    return a + (b - a) * part


def pose_at(keys, tick):
    """The pose between two keys, easing in and out. Two keys at the same tick switch at once."""
    before = max((k for k in keys if k[0] <= tick), key=lambda k: k[0])
    after = [k for k in keys if k[0] > tick]
    if not after:
        return before[1]
    after = after[0]
    part = (tick - before[0]) / (after[0] - before[0])
    part = part * part * (3 - 2 * part)
    return {name: blend(before[1][name], after[1][name], part) for name in before[1]}


def apply(armature, p, grounded, rolling):
    """A pose can also have squash, the part of the height to lose, stretch, units to add to the R and L arm, and ears,
    how far to raise them in degrees."""
    angles = {"hips": (p["hips"], 0, 0), "chest": (p["chest"], 0, p["twist"]),
              "head": (p["head"], 0, HEAD_TURN - p["twist"] * 0.8 + p["look"])}
    for side, arm, leg in zip("RL", p["arms"], p["legs"]):
        angles[f"arm.{side}"] = (arm[0], arm[2], 0)
        angles[f"forearm.{side}"] = (arm[1], 0, 0)
        # Legs are turned against the hips, so that leaning does not move them.
        angles[f"thigh.{side}"] = (leg[0] + p["hips"], leg[2], 0)
        angles[f"shin.{side}"] = (-leg[1], 0, 0)
        angles[f"foot.{side}"] = (leg[1] - leg[0] + p["toes"], 0, 0)
    for side in "RL":
        angles[f"ear.{side}"] = (0, p.get("ears", 0), 0)
    rig.pose(armature, angles, dict(zip(("forearm.R", "forearm.L"), p.get("stretch", (0, 0)))))
    bpy.context.view_layer.update()
    lift = p["up"] - (rig.lowest_foot(armature) if grounded else 0)
    if "prop" in armature.pose.bones:
        # What stands on the ground stays there, however far the body goes up or down.
        bone = armature.pose.bones["prop"]
        bone.matrix_basis = Matrix.Translation(bone.bone.matrix_local.to_3x3().inverted() @ Vector((0, 0, -lift)))
    armature.matrix_world = (
        Matrix.Translation((p["along"], 0, 0)) @ squashed(p.get("squash", 0)) @ Matrix.Translation((0, 0, lift))
        @ Matrix.Rotation(math.radians(BODY_TURN - p["turn"]), 4, "Z")
        @ Matrix.Translation((0, 0, PIVOT)) @ Matrix.Rotation(math.radians(p["flip"]), 4, "Y")
        @ Matrix.Translation((0, 0, -PIVOT)))
    if rolling and p["flip"] % 360:
        bpy.context.view_layer.update()
        armature.matrix_world = Matrix.Translation((0, 0, -lowest_point())) @ armature.matrix_world


def squashed(part):
    """Flatter and wider, or the other way round if the part is negative."""
    return Matrix.Diagonal((1 + part * 0.6, 1 + part * 0.6, 1 - part, 1))


def show_props(names):
    """Hides the parts of every prop but these."""
    for item in bpy.context.scene.objects:
        if "prop" in item:
            item.hide_render = item["prop"] not in names


def props_at(animation, tick):
    """An animation names its props, or says from which to which tick each of them is there."""
    return [prop if isinstance(prop, str) else prop[0] for prop in animation.get("props", [])
            if isinstance(prop, str) or prop[1] <= tick <= prop[2]]


def spot_place(armature, model, props):
    """Where smoke rises from, or a pencil glows, in the current pose. In pixels from the feet, or nothing."""
    if not hasattr(model, "SPOT"):
        return []
    name, place, *only_with = model.SPOT
    if only_with and only_with[0] not in props:
        return []
    spot = place_on(armature, name, place)
    if hasattr(model, "LINE"):
        # Both ends of a line that the game draws along, for who has one besides the spot.
        name, start, end, prop = model.LINE
        if prop in props:
            spot += place_on(armature, name, start) + place_on(armature, name, end)
    return spot


def place_on(armature, name, place):
    bone = armature.pose.bones[name]
    bpy.context.view_layer.update()
    place = armature.matrix_world @ bone.matrix @ bone.bone.matrix_local.inverted() @ Vector(place)
    return [round(place.x * PIXELS_PER_UNIT), round(-place.z * PIXELS_PER_UNIT)]


def lowest_point():
    lowest = math.inf
    graph = bpy.context.evaluated_depsgraph_get()
    for item in bpy.context.scene.objects:
        if item.type == "MESH" and not item.hide_render:
            posed = item.evaluated_get(graph)
            lowest = min(lowest, min((posed.matrix_world @ vert.co).z for vert in posed.data.vertices))
    return lowest


def set_up_scene():
    scene = bpy.context.scene
    scene.world = scene.world or bpy.data.worlds.new("World")
    left, bottom, right, top = VIEW
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = max(right - left, top - bottom)
    camera.location = ((left + right) / 2, -300, (bottom + top) / 2)
    camera.data.clip_end = 1000
    camera.rotation_euler = (math.radians(90), 0, 0)
    scene.render.resolution_x = round((right - left) * PIXELS_PER_UNIT)
    scene.render.resolution_y = round((top - bottom) * PIXELS_PER_UNIT)
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Standard"
    scene.eevee.taa_render_samples = 16
    return scene


def active_ticks(move):
    """When a move hits, catches someone or lets go of them, as pairs of first and last tick."""
    if "hits" in move or "shot" in move:
        shot = [[move["shot"]["at"]] * 2] if "shot" in move else []
        return [[hit["from"], hit["to"]] for hit in move.get("hits", [])] + shot
    if "grab" in move:
        return [[move["grab"]["from"], move["grab"]["to"]]]
    if "pummel" not in move and "throw" not in move:
        return []
    at = (move.get("pummel") or move["throw"])["at"]
    return [[at, at]]


def render_picture(armature, scene, p, view, pixels, path, rolling=False):
    """A square picture of one pose. The view is its middle and its size, in units."""
    apply(armature, p, True, rolling)
    centre_x, centre_z, size = view
    scene.camera.location = (centre_x, -300, centre_z)
    scene.camera.data.ortho_scale = size
    scene.render.resolution_x = scene.render.resolution_y = pixels
    scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


def render_props(armature, scene, module, target):
    """Pictures of things without the fighter, if there are any. They are not trimmed, so that they fit on each other."""
    for name, (p, view, prop) in getattr(module, "PICTURES", {}).items():
        meshes = [item for item in bpy.context.scene.objects if item.type == "MESH"]
        hidden = {item: item.hide_render for item in meshes}
        for item in meshes:
            item.hide_render = item.get("prop") != prop
        path = target / f"{name}.png"
        render_picture(armature, scene, p, view, 256, path)
        save(add_sticker_edge(read_pixels(path), 4), path)
        for item, was_hidden in hidden.items():
            item.hide_render = was_hidden


def read_pixels(path):
    """Rows from top to bottom, with red, green, blue and alpha from 0 to 1."""
    image = bpy.data.images.load(str(path))
    image.colorspace_settings.name = "Non-Color"
    image.alpha_mode = "STRAIGHT"
    pixels = np.empty(len(image.pixels), np.float32)
    image.pixels.foreach_get(pixels)
    pixels = pixels.reshape(image.size[1], image.size[0], 4)[::-1].copy()
    bpy.data.images.remove(image)
    return pixels


def add_sticker_edge(pixels, width=STICKER_WIDTH):
    """Puts a cream edge around the fighter, like a cut-out sticker."""
    alpha = pixels[..., 3]
    edge = np.zeros_like(alpha)
    reach = math.ceil(width) + 1
    for dy in range(-reach, reach + 1):
        for dx in range(-reach, reach + 1):
            strength = min(1, max(0, width + 0.5 - math.hypot(dx, dy)))
            if strength:
                edge = np.maximum(edge, np.roll(alpha, (dy, dx), (0, 1)) * strength)
    total = alpha + edge * (1 - alpha)
    shown = np.maximum(total, 1e-6)[..., None]
    color = (pixels[..., :3] * alpha[..., None] + np.array(STICKER) * (edge * (1 - alpha))[..., None]) / shown
    return np.dstack([color, total])


def trim(pixels):
    rows, columns = np.where(pixels[..., 3] > 0.01)
    if rows.min() == 0 or columns.min() == 0 or rows.max() == pixels.shape[0] - 1 or columns.max() == pixels.shape[1] - 1:
        raise SystemExit("A pose reaches outside the picture. Make VIEW larger.")
    return pixels[rows.min():rows.max() + 1, columns.min():columns.max() + 1], columns.min(), rows.min()


def pack(images):
    """Places the images in rows, tallest first. Returns the sheet and where each one went."""
    places = [None] * len(images)
    x = y = row = 0
    for i in sorted(range(len(images)), key=lambda i: -images[i].shape[0]):
        height, width = images[i].shape[:2]
        if x + width > SHEET_WIDTH:
            x, y, row = 0, y + row + GAP, 0
        places[i] = (x, y)
        x += width + GAP
        row = max(row, height)
    sheet = np.zeros((y + row, SHEET_WIDTH, 4), np.float32)
    for image, (x, y) in zip(images, places):
        sheet[y:y + image.shape[0], x:x + image.shape[1]] = image
    return sheet, places


def draw_preview(images, offsets, frames, columns=10):
    """One row for each animation, with up to ten of its frames at half size."""
    width = round((VIEW[2] - VIEW[0]) * PIXELS_PER_UNIT)
    height = round((VIEW[3] - VIEW[1]) * PIXELS_PER_UNIT)
    rows = []
    for animation in frames.values():
        listed = animation["frames"]
        chosen = [listed[round(i * (len(listed) - 1) / (columns - 1))] for i in range(columns)]
        row = np.zeros((height, width * columns, 4), np.float32)
        row[:] = (0.3, 0.33, 0.36, 1)
        ground = round(VIEW[3] * PIXELS_PER_UNIT)
        row[ground:ground + 2] = (0.5, 0.53, 0.56, 1)
        for column, (_, i) in enumerate(chosen):
            x = offsets[i][0] - round(VIEW[0] * PIXELS_PER_UNIT) + column * width
            y = offsets[i][1] + ground
            part = row[y:y + images[i].shape[0], x:x + images[i].shape[1]]
            alpha = images[i][..., 3:]
            part[..., :3] = part[..., :3] * (1 - alpha) + images[i][..., :3] * alpha
        rows.append(row[::2, ::2])
    return np.vstack(rows)


def save(pixels, path):
    image = bpy.data.images.new("Sheet", pixels.shape[1], pixels.shape[0], alpha=True)
    image.colorspace_settings.name = "Non-Color"
    image.pixels.foreach_set(pixels[::-1].astype(np.float32).ravel())
    image.filepath_raw = str(path)
    image.file_format = "PNG"
    image.save()


def read_moves(fighter):
    return json.loads((ROOT / "src" / "Bts.Sim" / "Content" / f"{fighter}-moves.json").read_text("utf-8"))


def main():
    global VIEW
    parser = argparse.ArgumentParser()
    parser.add_argument("fighter")
    parser.add_argument("--only", nargs="*", help="Render just these animations, as a preview sheet.")
    parser.add_argument("--preview", help="Where to save the preview sheet.")
    arguments = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    source = ROOT / "art" / "fighters" / arguments.fighter

    bpy.ops.wm.read_factory_settings(use_empty=True)
    model = load(source / "model.py")
    armature = rig.create_armature(getattr(model, "BONES", None))
    model.build(armature)
    module = load(source / "animations.py")
    VIEW = getattr(module, "VIEW", VIEW)
    scene = set_up_scene()
    moves = read_moves("base") | read_moves(arguments.fighter)  # A file only has what differs from the base.
    animations = module.create(moves)
    missing = set(moves) - set(animations)
    if missing:
        raise SystemExit(f"These moves have no animation: {', '.join(sorted(missing))}")
    if arguments.only:
        animations = {name: animations[name] for name in arguments.only}

    images, offsets, spots, frames = [], [], [], {}
    with tempfile.TemporaryDirectory() as folder:
        path = pathlib.Path(folder) / "frame.png"
        scene.render.filepath = str(path)
        for name, animation in animations.items():
            frames[name] = {"length": animation["length"], "loop": animation["loop"], "frames": []}
            for tick in animation["ticks"]:
                props = props_at(animation, tick)
                show_props(props)
                apply(armature, pose_at(animation["keys"], tick), name in module.GROUNDED, name in module.ROLLING)
                bpy.ops.render.render(write_still=True)
                image, x, y = trim(add_sticker_edge(read_pixels(path)))
                if images and images[-1].shape == image.shape and np.array_equal(images[-1], image):
                    continue  # Held poses need only one picture, which stays until the next one.
                frames[name]["frames"].append([tick, len(images)])
                images.append(image)
                spots.append(spot_place(armature, model, props))
                offsets.append((int(x + VIEW[0] * PIXELS_PER_UNIT), int(y - VIEW[3] * PIXELS_PER_UNIT)))
            print(f"rendered {name}: {len(animation['ticks'])} frames", flush=True)

    if arguments.preview:
        save(draw_preview(images, offsets, frames), str(pathlib.Path(arguments.preview).resolve()))
        return
    sheet, places = pack(images)

    # Each frame: tick, place in the sheet, size, and where its top left corner goes as seen from the feet.
    # The spot where smoke rises or a pencil glows follows, for who has one.
    for name, animation in frames.items():
        if name in moves:
            # Lets a test notice that a move was retuned without a new render.
            animation["chargeAt"] = moves[name].get("chargeAt", 0)
            animation["hits"] = active_ticks(moves[name])
        animation["frames"] = [
            [tick, *places[i], images[i].shape[1], images[i].shape[0], *offsets[i], *spots[i]]
            for tick, i in animation["frames"]]
    target = ROOT / "game" / "fighters" / arguments.fighter
    target.mkdir(parents=True, exist_ok=True)
    save(sheet, target / "sheet.png")
    (target / "frames.json").write_text(
        json.dumps({"pixelsPerUnit": PIXELS_PER_UNIT, "animations": frames}, separators=(",", ":")), "utf-8", newline="\n")
    show_props(getattr(module, "PORTRAIT_PROPS", []))
    render_picture(armature, scene, module.PORTRAIT, module.PORTRAIT_VIEW, 256, target / "portrait.png")
    winner = target / "winner.png"
    show_props(getattr(module, "WINNER_PROPS", []))
    render_picture(armature, scene, module.WINNER, module.WINNER_VIEW, 720, winner, getattr(module, "WINNER_ROLLING", False))
    save(trim(add_sticker_edge(read_pixels(winner), 7))[0], winner)
    render_props(armature, scene, module, target)

    # Only for looking at the model. The next render makes a new one.
    scene_file = ROOT / "build" / "fighters" / f"{arguments.fighter}.blend"
    scene_file.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(scene_file), compress=True)
    print(f"{len(images)} frames, sheet {sheet.shape[1]} x {sheet.shape[0]}")


main()
