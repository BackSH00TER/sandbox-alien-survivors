"""Generates the stylized baseball bat model.

Run from the repository root:
    blender --background --factory-startup --python Tools/generate_bat_model.py

The bat points along +X with the middle of its grip on the origin, and is sized in game units. s&box imports it a
quarter turn off, which the import rotation in mod_weapon_bat.vmdl corrects.
"""

import math
import os

import bpy

OUTPUT = os.path.abspath("Assets/models/weapons/mod_weapon_bat.fbx")
SEGMENTS = 20

# Each section is a material and its (x, radius) outline, from the knob to the tip.
# Sections do not share vertices, so the edges between them stay crisp.
KNOB = [(-7, 0), (-7, 1.4), (-6.6, 2.0), (-5.6, 2.0), (-5.2, 1.3)]
GRIP = [(-5.2, 1.3), (-5.2, 1.45), (6, 1.45), (6, 1.25)]
BARREL = [(6, 1.25), (12, 1.5), (18, 2.2), (24, 2.8), (34, 3.1), (37, 3.0), (38.4, 2.4), (39, 1.4), (39.1, 0)]


def add_section(vertices, faces, face_materials, outline, material_index):
    rings = []
    for x, radius in outline:
        start = len(vertices)
        if radius == 0:
            vertices.append((x, 0, 0))
            rings.append([start] * SEGMENTS)
            continue
        for segment in range(SEGMENTS):
            angle = segment / SEGMENTS * math.tau
            vertices.append((x, radius * math.cos(angle), radius * math.sin(angle)))
        rings.append(list(range(start, start + SEGMENTS)))

    for back, front in zip(rings, rings[1:]):
        for segment in range(SEGMENTS):
            following = (segment + 1) % SEGMENTS
            corners = [back[segment], back[following], front[following], front[segment]]
            faces.append(list(dict.fromkeys(corners)))
            face_materials.append(material_index)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    vertices, faces, face_materials = [], [], []
    sections = [("bat_wood", KNOB), ("bat_grip", GRIP), ("bat_wood", BARREL)]
    mesh = bpy.data.meshes.new("bat")
    materials = ["bat_wood", "bat_grip"]
    for material in materials:
        mesh.materials.append(bpy.data.materials.new(material))
    for material, outline in sections:
        add_section(vertices, faces, face_materials, outline, materials.index(material))

    mesh.from_pydata(vertices, [], faces)
    mesh.polygons.foreach_set("material_index", face_materials)
    mesh.validate()
    mesh.shade_smooth()
    mesh.set_sharp_from_angle(angle=math.radians(50))
    mesh.uv_layers.new(name="UVMap")

    bat = bpy.data.objects.new("bat", mesh)
    bpy.context.scene.collection.objects.link(bat)
    bpy.ops.export_scene.fbx(
        filepath=OUTPUT,
        object_types={"MESH"},
        axis_forward="Y",
        axis_up="Z",
        global_scale=0.01,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
    )


main()
