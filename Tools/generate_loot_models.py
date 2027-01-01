"""Generates the stylized crate and pickup models.

Run from the repository root:
    blender --background --factory-startup --python Tools/generate_loot_models.py

Every model is sized in game units, centred on the origin like the game object that shows it, and built from chunky
bevelled shapes. Each colour is a material named after a shared flat colour, Assets/materials/mat_flat_<colour>.vmat.
s&box imports the models a quarter turn off, which the import rotation in each .vmdl corrects.
"""

import math
import os

import bmesh
import bpy
import numpy
from mathutils import Matrix

OUTPUT = os.path.abspath("Assets/models/loot")
GRAIN_TEXTURE = os.path.abspath("Assets/textures/loot/tex_wood_grain.png")
# Game units covered by one repeat of the grain texture, along and across the grain.
GRAIN_LENGTH = 36
GRAIN_WIDTH = 18


class Model:
    def __init__(self, name):
        self.name = name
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

    def add(self, part, color, center):
        """Moves a finished part into place and merges it into the model."""
        bmesh.ops.translate(part, vec=center, verts=part.verts[:])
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
            mesh.materials.append(bpy.data.materials.new(color))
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
            filepath=os.path.join(OUTPUT, f"mod_{self.name}.fbx"),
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


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    wood_grain()
    supply_crate()


main()
