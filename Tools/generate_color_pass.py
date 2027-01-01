"""Recolors the suburb palettes, basic enemy, gun palettes and grass.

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
    shared = {(0, 3): "#5fa548", (1, 9): "#9a6a48", (1, 3): "#565266", (2, 11): "#b4e2f2"}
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
        (1, 0): "#525566", (1, 1): "#d8cdb9", (1, 2): "#525566", (18, 1): "#d13b2d",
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
    color = rgb("#2f6b3a") * (1 - steps[..., None]) + rgb("#397843") * steps[..., None]
    for _ in range(150):
        cx, cy = random.integers(0, size, 2)
        for lean in (-0.45, 0.0, 0.45):
            length = random.integers(9, 15)
            for t in range(length):
                half = 1 if t < length * 0.6 else 0
                for w in range(-half, half + 1):
                    color[(cy + t) % size, int(cx + lean * t + w) % size] = rgb("#4e8f50")
    save(f"{TEXTURES}/suburbs/tex_grass_painted.png", color)


def mix_basic_enemy():
    """Meets halfway between the original green and a brighter lime, keeping the original shading."""
    path = f"{TEXTURES}/tex_enemy_basic.png"
    pixels = load_source(path)
    original = pixels[..., :3]
    luminance = original @ np.array([0.3, 0.59, 0.11])
    lime = rgb("#a8ea3c") * (luminance / luminance.max())[..., None]
    pixels[..., :3] = (original + lime) / 2
    save(path, pixels)


def paint_guns():
    # Columns are the color zones the gun UVs already use.
    guns = {
        "pistol": {3: "#f2c14a", 5: "#f2c14a", 9: "#d5dae0", 11: "#5a6a8c"},
        "rifle": {1: "#3f7cc4", 3: "#e8edf0", 5: "#35d0e6", 9: "#2f3a5c"},
        "shotgun": {3: "#2f3a5c", 5: "#2f3a5c", 9: "#eef0ec", 11: "#ee7f2d"},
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
    "basic": mix_basic_enemy,
}

os.makedirs(f"{TEXTURES}/weapons", exist_ok=True)
requested = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else PARTS
for part in requested:
    PARTS[part]()
