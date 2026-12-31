"""Generates the stylized bullet model.

Run from the repository root:
    blender --background --factory-startup --python Tools/generate_bullet_model.py

The bullet points along +X, is centred on the origin, and is sized in game units. s&box imports it a quarter turn off,
which the import rotation in mod_bullet.vmdl corrects.
"""

import math
import os

import bpy

OUTPUT = os.path.abspath("Assets/models/weapons/mod_bullet.fbx")
SEGMENTS = 24

# Each section is a material and its (x, radius) outline, from the back of the bullet to the front.
# Sections do not share vertices, so the edges between them stay crisp.
CASING = [(-15, 0), (-15, 4.7), (-14.5, 5.3), (-12.9, 5.3), (-12.4, 4.7), (-12.4, 4.1), (-11, 4.1), (-10.2, 5.2), (1.2, 5.2), (2, 4.7)]
BAND = [(2, 4.7), (2, 5.5), (2.4, 5.8), (4, 5.8), (4.4, 5.5), (4.4, 4.9)]
TIP_START = 4.4
TIP_LENGTH = 10.6
TIP_RADIUS = 5.0
TIP_STEPS = 9


def tip_outline():
    points = []
    for step in range(TIP_STEPS + 1):
        angle = step / TIP_STEPS * math.pi / 2
        points.append((TIP_START + TIP_LENGTH * math.sin(angle), TIP_RADIUS * math.cos(angle) ** 0.85 if step < TIP_STEPS else 0))
    return points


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
    sections = [("bullet_casing", CASING), ("bullet_band", BAND), ("bullet_tip", tip_outline())]
    mesh = bpy.data.meshes.new("bullet")
    for index, (material, outline) in enumerate(sections):
        mesh.materials.append(bpy.data.materials.new(material))
        add_section(vertices, faces, face_materials, outline, index)

    mesh.from_pydata(vertices, [], faces)
    mesh.polygons.foreach_set("material_index", face_materials)
    mesh.validate()
    mesh.shade_smooth()
    mesh.set_sharp_from_angle(angle=math.radians(50))
    mesh.uv_layers.new(name="UVMap")

    bullet = bpy.data.objects.new("bullet", mesh)
    bpy.context.scene.collection.objects.link(bullet)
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
