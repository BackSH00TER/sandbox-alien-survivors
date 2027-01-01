"""Recolors the suburb palettes, enemy textures, gun palettes and grass.

Run from the project folder. Source colors are read from git so repeated runs give the same result:
blender -b --factory-startup -P Tools/generate_color_pass.py [-- part ...]
"""

import os
import subprocess
import sys
import tempfile

import bpy
import numpy as np

SOURCE_COMMIT = "99a87f7"
TEXTURES = "Assets/textures"
MODELS = "Assets/models"


def rgb(value):
    return np.array([int(value[i:i + 2], 16) / 255 for i in (1, 3, 5)])


def load_source(path):
    data = subprocess.run(["git", "show", f"{SOURCE_COMMIT}:{path}"], capture_output=True, check=True).stdout
    handle, name = tempfile.mkstemp(suffix=".png")
    with os.fdopen(handle, "wb") as file:
        file.write(data)
    image = bpy.data.images.load(name)
    width, height = image.size
    pixels = np.array(image.pixels[:], dtype=np.float32).reshape(height, width, 4)
    bpy.data.images.remove(image)
    os.remove(name)
    return pixels


def save(path, pixels):
    height, width = pixels.shape[:2]
    if pixels.shape[2] == 3:
        pixels = np.dstack([pixels, np.ones((height, width))])
    image = bpy.data.images.new("out", width, height, alpha=True)
    image.pixels = np.clip(pixels, 0, 1).astype(np.float32).ravel()
    image.filepath_raw = os.path.abspath(path)
    image.file_format = "PNG"
    image.save()
    bpy.data.images.remove(image)


def recolor_cells(path, rows, columns, targets):
    """Gives each palette cell a new average color and keeps its light to dark gradient. Row 0 is the bottom."""
    pixels = load_source(path)
    height, width = pixels.shape[:2]
    for (row, column), color in targets.items():
        cell = pixels[row * height // rows:(row + 1) * height // rows, column * width // columns:(column + 1) * width // columns]
        luminance = cell[..., :3] @ np.array([0.3, 0.59, 0.11])
        cell[..., :3] = rgb(color) * (luminance / luminance.mean())[..., None]
    save(path, pixels)


def recolor_suburbs():
    shared = {(0, 3): "#5fa548", (1, 9): "#9a6a48", (1, 3): "#565266", (2, 11): "#ffdc8c"}
    houses = {
        "a": {(1, 7): "#ecd2a0", (2, 1): "#3f7580", (1, 1): "#8a8594"},
        "b": {(1, 7): "#a9bfc0", (2, 1): "#64506e", (1, 1): "#77788a"},
        "c": {(1, 7): "#bd6a55", (2, 1): "#57505f", (1, 1): "#a3988f"},
    }
    for name, targets in houses.items():
        recolor_cells(f"{TEXTURES}/suburbs/variation-{name}.png", 4, 16, {**shared, **targets})
    recolor_cells(f"{TEXTURES}/suburbs/tex_props.png", 4, 4, {
        (0, 0): "#e9e2cf", (0, 1): "#c9402f", (0, 2): "#2f8792", (0, 3): "#f0b23c",
        (1, 0): "#47705a", (1, 1): "#3f8540", (1, 2): "#6cad4b", (1, 3): "#3aa7a0",
        (2, 0): "#4a6b80", (2, 1): "#1c1b24", (2, 2): "#8f93a0", (2, 3): "#34333f",
        (3, 0): "#8a5233", (3, 1): "#55c0e6", (3, 2): "#ea6f93", (3, 3): "#4b3022",
    })
    recolor_cells(f"{TEXTURES}/suburbs/tex_street.png", 32, 32, {
        (1, 0): "#4b4d5e", (1, 1): "#d8cdb9", (1, 2): "#4b4d5e", (18, 1): "#d13b2d",
    })


def paint_grass():
    size = 512
    random = np.random.default_rng(7)
    ys, xs = np.mgrid[0:size, 0:size]
    patches = np.zeros((size, size))
    for frequency, strength in ((1, 1.0), (2, 0.8), (3, 0.6), (5, 0.35)):
        for _ in range(4):
            fx, fy = random.integers(-frequency, frequency + 1, 2)
            patches += strength * np.sin(2 * np.pi * (fx * xs + fy * ys) / size + random.uniform(0, 6.28))
    patches = np.clip(patches / 3.0, -1, 1)
    steps = (np.tanh(patches * 5) + 1) / 2
    color = rgb("#2f5a3c") * (1 - steps[..., None]) + rgb("#386641") * steps[..., None]
    for _ in range(150):
        cx, cy = random.integers(0, size, 2)
        for lean in (-0.45, 0.0, 0.45):
            length = random.integers(9, 15)
            for t in range(length):
                half = 1 if t < length * 0.6 else 0
                for w in range(-half, half + 1):
                    color[(cy + t) % size, int(cx + lean * t + w) % size] = rgb("#47753f")
    save(f"{TEXTURES}/suburbs/tex_grass_painted.png", color)


def ramp(value, low, high):
    return np.clip((value - low) / (high - low), 0, 1)[..., None]


def mix(base, color, weight):
    return base * (1 - weight) + rgb(color) * weight


# The bodies use one front projection for both sides, so colors depend on height and reach, never on facing.
def paint_basic(p):
    x = np.abs(p[:, 0])
    color = mix(np.tile(rgb("#5fc43a"), (len(p), 1)), "#c4f04a", ramp(p[:, 2], 1.1, 2.5))
    color = mix(color, "#12907a", ramp(x, 1.35, 1.9))
    return mix(color, "#12907a", 1 - ramp(p[:, 2], 0.15, 0.6))


def paint_ranged(p):
    x = np.abs(p[:, 0])
    color = mix(np.tile(rgb("#7f3fd0"), (len(p), 1)), "#c86af5", ramp(p[:, 2], 0.9, 2.2))
    color = mix(color, "#ffc94a", ramp(x, 1.6, 2.3))
    return mix(color, "#ff8ac8", ramp(p[:, 2], 2.3, 2.7))


def paint_exploding(p):
    center = (p.max(0) + p.min(0)) / 2
    distance = np.linalg.norm((p - center) / ((p.max(0) - p.min(0)) / 2), axis=1)
    low, middle, high = np.percentile(distance, (10, 75, 98))
    color = mix(np.tile(rgb("#d23a1c"), (len(p), 1)), "#ff6a1f", ramp(distance, low, middle))
    return mix(color, "#ffd23f", ramp(distance, middle, high))


def paint_boss(p):
    x = np.abs(p[:, 0])
    color = mix(np.tile(rgb("#3454d8"), (len(p), 1)), "#4f8cff", ramp(p[:, 2], 0.8, 2.4))
    color = mix(color, "#27d3de", ramp(x, 1.4, 1.95))
    color = mix(color, "#2b2f9e", 1 - ramp(p[:, 2], 0.1, 0.5))
    return mix(color, "#ffb52e", ramp(p[:, 2], 2.84, 3.0))


def bake(name, paint, detail_strength):
    """Paints by position on the body, so the model and its UVs stay untouched."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.abspath(f"{MODELS}/enemies/model_enemy_{name}.fbx"))
    path = f"{TEXTURES}/tex_enemy_{name}.png"
    source = load_source(path)[..., :3]
    size = source.shape[0]
    total = np.zeros((size, size, 3))
    weight = np.zeros((size, size))
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    positions = np.concatenate([[o.matrix_world @ v.co for v in o.data.vertices] for o in meshes])
    colors = paint(positions)
    offset = 0
    for o in meshes:
        mesh = o.data
        mesh.calc_loop_triangles()
        uvs = mesh.uv_layers.active.data
        for triangle in mesh.loop_triangles:
            if not mesh.materials[triangle.material_index].name.startswith("body"):
                continue
            uv = np.array([uvs[i].uv for i in triangle.loops])
            uv = (uv - np.floor(uv.mean(0))) * size
            a, b, c = uv
            area = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
            if abs(area) < 1e-9:
                continue
            low = np.floor(uv.min(0)).astype(int) - 1
            high = np.ceil(uv.max(0)).astype(int) + 2
            gx, gy = np.meshgrid(np.arange(low[0], high[0]), np.arange(low[1], high[1]))
            px, py = gx + 0.5, gy + 0.5
            w1 = ((px - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (py - a[1])) / area
            w2 = ((b[0] - a[0]) * (py - a[1]) - (px - a[0]) * (b[1] - a[1])) / area
            w0 = 1 - w1 - w2
            inside = (w0 >= -0.02) & (w1 >= -0.02) & (w2 >= -0.02)
            corner = colors[[offset + v for v in triangle.vertices]]
            value = w0[inside][:, None] * corner[0] + w1[inside][:, None] * corner[1] + w2[inside][:, None] * corner[2]
            iy, ix = gy[inside] % size, gx[inside] % size
            np.add.at(total, (iy, ix), value)
            np.add.at(weight, (iy, ix), 1)
        offset += len(mesh.vertices)
    covered = weight > 0
    total[covered] /= weight[covered][:, None]
    for _ in range(12):  # spread past the UV edges so seams do not show
        grown, count = np.zeros_like(total), np.zeros((size, size))
        for axis, step in ((0, 1), (0, -1), (1, 1), (1, -1)):
            near = np.roll(covered, step, axis)
            grown += np.roll(total, step, axis) * near[..., None]
            count += near
        new = ~covered & (count > 0)
        total[new] = grown[new] / count[new][:, None]
        covered |= new
    total[~covered] = total[covered].mean(0)
    luminance = source @ np.array([0.3, 0.59, 0.11])
    local = luminance / np.maximum(luminance.mean(1, keepdims=True), 0.05)
    save(path, total * (1 + (np.clip(local, 0.6, 1.5) - 1) * detail_strength)[..., None])


def paint_guns():
    # Columns are the color zones the gun UVs already use.
    guns = {
        "pistol": {3: "#f2c14a", 5: "#f2c14a", 9: "#d5dae0", 11: "#5a6a8c"},
        "rifle": {1: "#3f7cc4", 3: "#e8edf0", 5: "#35d0e6", 9: "#2f3a5c"},
        "shotgun": {3: "#f2b441", 5: "#f2b441", 9: "#b06a3a", 11: "#c9402f"},
    }
    for name, columns in guns.items():
        pixels = np.tile(rgb("#4c566b"), (256, 256, 1))
        for column, color in columns.items():
            pixels[:, column * 16 - 16:column * 16 + 16] = rgb(color)
        save(f"{TEXTURES}/weapons/tex_weapon_{name}.png", pixels)


PARTS = {
    "suburbs": recolor_suburbs,
    "grass": paint_grass,
    "guns": paint_guns,
    "basic": lambda: bake("basic", paint_basic, 0.35),
    "ranged": lambda: bake("ranged", paint_ranged, 0.35),
    "exploding": lambda: bake("exploding", paint_exploding, 0.5),
    "boss": lambda: bake("boss", paint_boss, 0.35),
}

os.makedirs(f"{TEXTURES}/weapons", exist_ok=True)
requested = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else PARTS
for part in requested:
    PARTS[part]()
