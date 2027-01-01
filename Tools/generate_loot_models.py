"""Generates the stylized crate, pickup and sentry models.

Run from the repository root:
    blender --background --factory-startup --python Tools/generate_loot_models.py

Every model is sized in game units, centred on the origin like the game object that shows it, and built from chunky
bevelled shapes. Each colour is a material named after a shared flat colour, Assets/materials/mat_flat_<colour>.vmat.
The sentry base rests on the ground instead, and its head turns around the point where shots start.
s&box imports the models a quarter turn off, which the import rotation in each .vmdl corrects.
"""

import math
import os

import bmesh
import bpy
import numpy
from mathutils import Matrix

OUTPUT = os.path.abspath("Assets/models/loot")
SENTRY_OUTPUT = os.path.abspath("Assets/models/sentry")
GRAIN_TEXTURE = os.path.abspath("Assets/textures/loot/tex_wood_grain.png")
# Game units covered by one repeat of the grain texture, along and across the grain.
GRAIN_LENGTH = 36
GRAIN_WIDTH = 18


class Model:
    def __init__(self, name, folder=OUTPUT):
        self.name = name
        self.folder = folder
        self.mesh = bmesh.new()
        self.mesh.loops.layers.uv.new("UVMap")
        self.colors = []

    def material_index(self, color):
        if color not in self.colors:
            self.colors.append(color)
        return self.colors.index(color)

    def box(self, color, center, size, bevel=0.6):
        part = bmesh.new()
        bmesh.ops.create_cube(part, size=1, matrix=Matrix.Diagonal((*size, 1)))
        bmesh.ops.bevel(
            part, geom=part.edges[:], offset=bevel, segments=1, profile=0.5, affect="EDGES", clamp_overlap=True
        )
        self.map_grain(part, size, center)
        self.add(part, color, center)

    def prism(self, color, center, outline, axis, depth, bevel=0.6, turn=0):
        """Extrudes a 2D outline along x, y or z. Outlines are (y, z), (x, z) and (x, y) points respectively.

        A turn, in degrees, spins the finished shape around the model's vertical axis.
        """
        part = bmesh.new()
        ends = []
        for side in (-depth / 2, depth / 2):
            corners = []
            for first, second in outline:
                position = [first, second]
                position.insert("xyz".index(axis), side)
                corners.append(part.verts.new(position))
            ends.append(corners)
        caps = [part.faces.new(corners) for corners in ends]
        for index in range(len(outline)):
            following = (index + 1) % len(outline)
            part.faces.new((ends[0][index], ends[0][following], ends[1][following], ends[1][index]))
        bmesh.ops.recalc_face_normals(part, faces=part.faces[:])
        if bevel:
            rims = list({edge for cap in caps for edge in cap.edges})
            bmesh.ops.bevel(
                part, geom=rims, offset=bevel, segments=1, profile=0.5, affect="EDGES", clamp_overlap=True
            )
        self.add(part, color, center, turn)

    @staticmethod
    def map_grain(part, size, center):
        """Runs the wood grain along the longest side, shifted by position so neighbouring pieces differ."""
        layer = part.loops.layers.uv.new("UVMap")
        grain = max(range(3), key=lambda axis: size[axis])
        shift = center[0] * 0.37 + center[1] * 0.61 + center[2] * 0.83
        for face in part.faces:
            facing = max(range(3), key=lambda axis: abs(face.normal[axis]))
            across = [axis for axis in range(3) if axis not in (facing, grain)]
            along = across[1] if facing == grain else grain
            for loop in face.loops:
                position = loop.vert.co
                loop[layer].uv = (position[along] / GRAIN_LENGTH + shift, position[across[0]] / GRAIN_WIDTH + shift * 1.7)

    def add(self, part, color, center, turn=0):
        """Moves a finished part into place and merges it into the model."""
        if "UVMap" not in part.loops.layers.uv:
            part.loops.layers.uv.new("UVMap")
        bmesh.ops.translate(part, vec=center, verts=part.verts[:])
        if turn:
            bmesh.ops.rotate(part, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(turn), 3, "Z"), verts=part.verts[:])
        index = self.material_index(color)
        for face in part.faces:
            face.material_index = index
        merged = bpy.data.meshes.new("part")
        part.to_mesh(merged)
        part.free()
        self.mesh.from_mesh(merged)
        bpy.data.meshes.remove(merged)

    def export(self):
        mesh = bpy.data.meshes.new(self.name)
        for color in self.colors:
            # Reuse materials between models: Blender renames duplicates, which would break the .vmdl remaps.
            mesh.materials.append(bpy.data.materials.get(color) or bpy.data.materials.new(color))
        bmesh.ops.recalc_face_normals(self.mesh, faces=self.mesh.faces[:])
        self.mesh.to_mesh(mesh)
        self.mesh.free()
        # Flat shading keeps the bevels as crisp cuts instead of rounded edges.
        mesh.shade_flat()

        result = bpy.data.objects.new(self.name, mesh)
        bpy.context.scene.collection.objects.link(result)
        bpy.ops.object.select_all(action="DESELECT")
        bpy.context.view_layer.objects.active = result
        result.select_set(True)
        bpy.ops.export_scene.fbx(
            filepath=os.path.join(self.folder, f"mod_{self.name}.fbx"),
            use_selection=True,
            object_types={"MESH"},
            axis_forward="Y",
            axis_up="Z",
            global_scale=0.01,
            mesh_smooth_type="FACE",
            add_leaf_bones=False,
            bake_anim=False,
        )
        triangles = sum(len(polygon.vertices) - 2 for polygon in mesh.polygons)
        print(f"{self.name}: {triangles} triangles, size {tuple(round(value, 1) for value in result.dimensions)}")


def wood_grain():
    """A tiling, near-white texture of painted streaks. The wood materials tint it with their own flat colour."""
    width, height = 512, 256
    across, along = numpy.mgrid[0:height, 0:width]
    across = across / height
    along = along / width
    random = numpy.random.default_rng(7)
    shade = numpy.ones((height, width))
    for streak in range(9):
        phase, start = random.random(2)
        wave = 0.018 * numpy.sin(math.tau * (along + phase)) + 0.006 * numpy.sin(math.tau * (3 * along + start))
        distance = numpy.abs((across - (streak + 0.5 * phase) / 9 - wave + 0.5) % 1 - 0.5)
        # Each streak swells in the middle and tapers to nothing before it repeats.
        taper = numpy.clip(numpy.sin(math.pi * ((along - start) % 1)) * 1.6 - 0.5, 0, 1)
        thickness = (0.012 + 0.014 * random.random()) * taper
        edge = numpy.clip((thickness - distance) / 0.006 + 0.5, 0, 1) * (taper > 0)
        shade = numpy.minimum(shade, 1 - 0.12 * edge)

    pixels = numpy.ones((height, width, 4), dtype=numpy.float32)
    pixels[:, :, :3] = shade[:, :, None]
    image = bpy.data.images.new("wood_grain", width, height)
    image.pixels.foreach_set(pixels.ravel())
    image.filepath_raw = GRAIN_TEXTURE
    image.file_format = "PNG"
    image.save()


def supply_crate():
    """A wooden crate: pale frame, inset planks, and two steel straps with yellow buckles."""
    crate = Model("crate_supply")
    crate.box("wood_dark", center=(0, 0, 0), size=(35, 35, 39), bevel=0.5)

    # Three planks per side, set back from the frame.
    for side in (-1, 1):
        for offset in (-10, 0, 10):
            crate.box("wood", center=(offset, 0, side * 19), size=(9, 34, 3), bevel=0.4)
            crate.box("wood", center=(side * 17, 0, offset * 1.1), size=(3, 34, 10), bevel=0.4)
            crate.box("wood", center=(0, side * 17, offset * 1.1), size=(34, 3, 10), bevel=0.4)

    # The frame follows all twelve edges, with the corner posts standing slightly proud.
    for first in (-1, 1):
        for second in (-1, 1):
            crate.box("wood_light", center=(first * 17.3, second * 17.3, 0), size=(7, 7, 44.5), bevel=0.8)
            crate.box("wood_light", center=(0, first * 17, second * 18.8), size=(36, 6.4, 6.4), bevel=0.7)
            crate.box("wood_light", center=(first * 17, 0, second * 18.8), size=(6.4, 36, 6.4), bevel=0.7)

    for side in (-1, 1):
        crate.box("metal_dark", center=(0, side * 8.5, 0), size=(41, 4.5, 46), bevel=0.6)
        for end in (-1, 1):
            crate.box("yellow", center=(end * 19, side * 8.5, 9), size=(4, 7.5, 7.5), bevel=0.8)
    crate.export()


def circle(radius, sides):
    """A polygon resting on a flat side."""
    angles = [(index + 0.5) / sides * math.tau for index in range(sides)]
    return [(radius * math.cos(angle), radius * math.sin(angle)) for angle in angles]


def corner_bracket(model, corner, height, capped):
    """Thin steel straps wrapped around a crate corner, meeting at the given outermost point."""
    thickness, length, width = 1.2, 9, 2.6
    signs = [math.copysign(1, value) for value in corner]

    def strap(axis, reach):
        """An L-shaped plate facing along one axis, with arms running back from the corner."""
        first, second = [index for index in range(3) if index != axis]
        shape = [(0, 0), (length, 0), (length, width), (width, width), (width, reach), (0, reach)]
        outline = [(corner[first] - signs[first] * x, corner[second] - signs[second] * y) for x, y in shape]
        center = [0, 0, 0]
        center[axis] = corner[axis] - signs[axis] * thickness / 2
        model.prism("metal_dark", center=center, outline=outline, axis="xyz"[axis], depth=thickness, bevel=0.25)

    strap(axis=0, reach=height)
    strap(axis=1, reach=height)
    if capped:
        strap(axis=2, reach=length)


def weapon_crate():
    """An army green ammo crate: overhanging lid, heavy base, steel brackets, and a large yellow bullet on every side."""
    crate = Model("crate_weapon")
    crate.box("army_green_dark", center=(0, 0, 0), size=(35, 34, 40), bevel=0.5)

    for side in (-1, 1):
        for height in (-9.8, 0, 9.8):
            crate.box("army_green", center=(side * 17, 0, height), size=(4, 38, 9.4), bevel=0.4)
            crate.box("army_green", center=(0, side * 17, height), size=(38, 4, 9.4), bevel=0.4)

    # Wide boards along the top and bottom make the crate read as a lidded box instead of a framed one.
    for offset in (-13.6, 0, 13.6):
        crate.box("army_green_light", center=(0, offset, 18.6), size=(41, 13.2, 7.6), bevel=0.6)
        crate.box("army_green_light", center=(0, offset, -19), size=(40, 13, 7), bevel=0.6)
    for first in (-1, 1):
        for second in (-1, 1):
            corner_bracket(crate, corner=(first * 21, second * 20.7, 22.9), height=7.6, capped=True)
            corner_bracket(crate, corner=(first * 20.5, second * 20.6, -23), height=7, capped=False)

    casing = [(-4.5, -12), (4.5, -12), (4.5, 2), (-4.5, 2)]
    tip = [(-4.5, 3.5), (4.5, 3.5), (4.5, 6), (2.6, 10.2), (0, 12), (-2.6, 10.2), (-4.5, 6)]
    for shape in (casing, tip):
        # The top bullet points away from the gameplay camera, so it stands upright on screen.
        lid = [(second, first) for first, second in shape]
        crate.prism("yellow", center=(0, 0, 22.2), outline=lid, axis="z", depth=1.8, bevel=0.4)
        small = [(first * 0.95, second * 0.95) for first, second in shape]
        for side in (-1, 1):
            crate.prism("yellow", center=(side * 19.6, 0, 0), outline=small, axis="x", depth=1.8, bevel=0.4)
            crate.prism("yellow", center=(0, side * 19.2, 0), outline=small, axis="y", depth=1.8, bevel=0.4)
    crate.export()


def health():
    """A red medkit with a white cross on the lid and a dark carrying handle."""
    kit = Model("pickup_health")
    kit.box("red", center=(-1, 0, -2.6), size=(16, 24, 6.8), bevel=1)
    kit.box("red", center=(-1, 0, 3.6), size=(16, 24, 6), bevel=1)
    kit.box("metal_dark", center=(-1, 0, 0.7), size=(15.2, 23.2, 2), bevel=0.3)
    kit.box("white", center=(-1, 0, 6.8), size=(12.5, 4.8, 2.4), bevel=0.4)
    kit.box("white", center=(-1, 0, 6.8), size=(4.8, 14, 2.4), bevel=0.4)
    for side in (-1, 1):
        kit.box("metal_dark", center=(7.4, side * 4.5, 0.7), size=(3.2, 2.2, 2.4), bevel=0.4)
    kit.box("metal_dark", center=(8, 0, 0.7), size=(2, 11.2, 2.4), bevel=0.4)
    kit.export()


def armor():
    """A dark vest with bright blue plates and a white chevron on the chest and back."""
    vest = Model("pickup_armor")
    body = [
        (-8, -20), (8, -20), (9, -8), (11, -2), (11, 3), (8.5, 6), (9, 13), (4, 13), (3, 8), (-3, 8), (-4, 13), (-9, 13),
        (-8.5, 6), (-11, 3), (-11, -2), (-9, -8),
    ]
    chest = [(-8.3, -6), (8.3, -6), (9, -1), (9, 2.5), (6.5, 5.5), (-6.5, 5.5), (-9, 2.5), (-9, -1)]
    chevron = [(-5.5, 3.2), (0, -1), (5.5, 3.2), (5.5, 0), (0, -4.4), (-5.5, 0)]
    vest.prism("navy", center=(1, 0, 0), outline=body, axis="x", depth=6.6, bevel=0.8)
    for side in (-1, 1):
        vest.prism("cyan", center=(1 + side * 3.5, 0, 0), outline=chest, axis="x", depth=2, bevel=0.6)
        vest.prism("white", center=(1 + side * 4.3, 0, 0), outline=chevron, axis="x", depth=1.4, bevel=0.3)
        vest.box("cyan", center=(1 + side * 3.5, 0, -13), size=(2, 13.5, 9), bevel=0.6)
        vest.box("cyan", center=(1, side * 6.4, 12), size=(8, 5, 2.4), bevel=0.6)
    vest.export()


def flare():
    """An orange flare gun with a wide dark barrel and a bright flare in its muzzle."""
    gun = Model("pickup_flare")
    frame = [
        (-10, 0), (-7.5, 4), (8, 4), (8, -4), (0, -4), (-3.2, -13), (-9.4, -13), (-7.4, -4), (-9, -2),
    ]
    guard = [(-1.6, -3.6), (5.2, -3.6), (5.2, -8), (3.8, -9.4), (-3, -9.4), (-2.6, -8), (3.2, -8), (3.8, -7.4), (3.8, -4.6), (-1.6, -4.6)]
    gun.prism("orange", center=(0, 0, 0), outline=frame, axis="y", depth=6.6, bevel=0.7)
    gun.prism("metal_dark", center=(0, 0, 0), outline=guard, axis="y", depth=2.6, bevel=0.2)
    gun.prism("metal_dark", center=(12.5, 0, 0), outline=circle(4, 8), axis="x", depth=11, bevel=0.5)
    gun.prism("orange", center=(17.6, 0, 0), outline=circle(4.33, 8), axis="x", depth=3.2, bevel=0.5)
    gun.prism("yellow", center=(18.9, 0, 0), outline=circle(2.9, 8), axis="x", depth=2.2, bevel=0.4)
    gun.box("metal_dark", center=(-7.2, 0, 3.2), size=(3.6, 2.6, 2.6), bevel=0.4)
    gun.export()


def reroll_die():
    """A cream die with dark pips and one large red pip. Opposite faces add to seven."""
    die = Model("pickup_reroll_die")
    die.box("cream", center=(0, 0, 0), size=(23.5, 23.5, 23.5), bevel=1.8)
    faces = [("z", 1, 1), ("z", -1, 6), ("x", 1, 2), ("x", -1, 5), ("y", 1, 3), ("y", -1, 4)]
    for axis, side, value in faces:
        pips = []
        if value % 2 == 1:
            pips.append((0, 0))
        if value >= 2:
            pips.extend([(-1, -1), (1, 1)])
        if value >= 4:
            pips.extend([(-1, 1), (1, -1)])
        if value == 6:
            pips.extend([(-1, 0), (1, 0)])
        for first, second in pips:
            center = [first * 5.8, second * 5.8]
            center.insert("xyz".index(axis), side * 11.75)
            color = "red" if value == 1 else "navy"
            radius = 4.6 if value == 1 else 2.6
            die.prism(color, center=center, outline=circle(radius, 8), axis=axis, depth=2, bevel=0.4)
    die.export()


def sentry_body(model, height=0):
    """The turret's cyan shell, shared by the working sentry and its packed kit. The barrel axis is at the given height."""
    shell = [(-17, -5), (-13, -9), (9, -9), (15, -4), (15, 3), (8, 9), (-12, 9), (-17, 5)]
    plate = [(-10, -5.5), (6, -5.5), (10, -2), (10, 1), (5, 5.5), (-10, 5.5)]
    arrow = [(-11, -5), (-2, -5), (6, 0), (-2, 5), (-11, 5), (-5, 0)]
    model.prism("cyan", center=(0, 0, height), outline=shell, axis="y", depth=20, bevel=1.2)
    # The arrow points along the barrel, so the aim direction is clear from above.
    model.prism("white", center=(0, 0, height + 9), outline=arrow, axis="z", depth=2, bevel=0.4)
    for side in (-1, 1):
        model.prism("metal_dark", center=(-1, side * 10.5, height), outline=plate, axis="y", depth=4, bevel=0.7)
    model.box("metal_dark", center=(-17, 0, height), size=(3, 12, 7), bevel=0.6)


def sentry_base():
    """A planted tripod, one leg back and two forward, under a dark swivel with a cyan collar."""
    base = Model("sentry_base", folder=SENTRY_OUTPUT)
    leg = [(3, 23), (3, 15), (11.5, 2), (18, 2), (18, 4.5), (8, 21)]
    for turn in (60, 180, 300):
        base.prism("white", center=(0, 0, 0), outline=leg, axis="y", depth=6.4, bevel=0.9, turn=turn)
        foot = [(10.5, 0), (19.5, 0), (19.5, 2.4), (17.5, 4), (10.5, 4)]
        base.prism("metal_dark", center=(0, 0, 0), outline=foot, axis="y", depth=9, bevel=0.7, turn=turn)
    base.prism("metal_dark", center=(0, 0, 17), outline=circle(6, 8), axis="z", depth=14, bevel=0.8)
    base.prism("cyan", center=(0, 0, 23.5), outline=circle(8.6, 8), axis="z", depth=3.6, bevel=0.8)
    base.prism("metal_dark", center=(0, 0, 26.5), outline=circle(6, 8), axis="z", depth=4, bevel=0.4)
    base.export()


def sentry_head():
    """The turret itself: origin on the barrel axis, with a long chunky barrel pointing forward."""
    head = Model("sentry_head", folder=SENTRY_OUTPUT)
    sentry_body(head)
    head.prism("metal_dark", center=(18, 0, 0), outline=circle(5.8, 8), axis="x", depth=8, bevel=0.7)
    head.prism("white", center=(27, 0, 0), outline=circle(3.6, 8), axis="x", depth=14, bevel=0.4)
    head.prism("metal_dark", center=(36.5, 0, 0), outline=circle(5, 8), axis="x", depth=9, bevel=0.8)
    head.export()


def sentry_kit():
    """The same turret packed up: barrel pushed in, and the tripod legs folded flat and strapped around the shell."""
    kit = Model("pickup_sentry_kit")
    sentry_body(kit, height=1)
    kit.prism("metal_dark", center=(16.5, 0, 1), outline=circle(5, 8), axis="x", depth=6, bevel=0.7)
    for offset, height in ((-14.5, 1), (0, -11), (14.5, 1)):
        kit.box("white", center=(-2, offset, height), size=(32, 5.6, 6.4), bevel=0.9)
        kit.box("metal_dark", center=(16, offset, height), size=(6, 6.8, 8.4), bevel=0.7)
    # The straps hug the shell and all three legs.
    strap = [(-10, 11), (10, 11), (18, 5), (18, -3), (4, -15), (-4, -15), (-18, -3), (-18, 5)]
    for offset in (-12.5, 8):
        kit.prism("metal_dark", center=(offset, 0, 0), outline=strap, axis="x", depth=3, bevel=0.6)
    kit.export()


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    wood_grain()
    supply_crate()
    weapon_crate()
    health()
    armor()
    flare()
    reroll_die()
    sentry_base()
    sentry_head()
    sentry_kit()


main()
