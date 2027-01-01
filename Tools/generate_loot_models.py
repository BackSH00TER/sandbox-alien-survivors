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
from mathutils import Matrix

OUTPUT = os.path.abspath("Assets/models/loot")


class Model:
    def __init__(self, name):
        self.name = name
        self.mesh = bmesh.new()
        self.colors = []

    def material_index(self, color):
        if color not in self.colors:
            self.colors.append(color)
        return self.colors.index(color)

    def box(self, color, center, size, bevel=1.0, segments=1):
        part = bmesh.new()
        bmesh.ops.create_cube(part, size=1, matrix=Matrix.Diagonal((*size, 1)))
        bmesh.ops.bevel(
            part, geom=part.edges[:], offset=bevel, segments=segments, profile=0.5, affect="EDGES", clamp_overlap=True
        )
        self.add(part, color, center)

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
        mesh.shade_smooth()
        mesh.uv_layers.new(name="UVMap")

        result = bpy.data.objects.new(self.name, mesh)
        bpy.context.scene.collection.objects.link(result)
        # Large faces stay flat while the bevels between them shade as soft, rounded edges.
        result.modifiers.new("Soft Edges", "WEIGHTED_NORMAL")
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


def supply_crate():
    """A wooden crate: pale frame, inset planks, and two steel straps with yellow buckles."""
    crate = Model("crate_supply")
    crate.box("wood_dark", center=(0, 0, 0), size=(35, 35, 39), bevel=0.5)

    # Three planks per side, set back from the frame.
    for side in (-1, 1):
        for offset in (-10, 0, 10):
            crate.box("wood", center=(offset, 0, side * 19), size=(9, 34, 3), bevel=0.8)
            crate.box("wood", center=(side * 17, 0, offset * 1.1), size=(3, 34, 10), bevel=0.8)
            crate.box("wood", center=(0, side * 17, offset * 1.1), size=(34, 3, 10), bevel=0.8)

    # The frame follows all twelve edges, with the corner posts standing slightly proud.
    for first in (-1, 1):
        for second in (-1, 1):
            crate.box("wood_light", center=(first * 17.3, second * 17.3, 0), size=(7, 7, 44.5), bevel=1.4)
            crate.box("wood_light", center=(0, first * 17, second * 18.8), size=(36, 6.4, 6.4), bevel=1.2)
            crate.box("wood_light", center=(first * 17, 0, second * 18.8), size=(6.4, 36, 6.4), bevel=1.2)

    for side in (-1, 1):
        crate.box("metal_dark", center=(0, side * 8.5, 0), size=(41, 4.5, 46), bevel=1)
        for end in (-1, 1):
            crate.box("yellow", center=(end * 19, side * 8.5, 9), size=(4, 7.5, 7.5), bevel=1.2)
    crate.export()


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    supply_crate()


main()
