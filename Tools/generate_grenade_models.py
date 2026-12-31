"""Generates the stylized frag and sticky grenade models.

Run from the repository root:
    blender --background --factory-startup --python Tools/generate_grenade_models.py

Both stand along +Z, are centred on the origin, and are sized in game units, deliberately larger than life so they
read from the game's high camera.
"""

import math
import os

import bpy

OUTPUT = os.path.abspath("Assets/models/weapons")
SEGMENTS = 24


def arc(radius, height, start, end, steps, center=0.0):
    """(z, radius) points along an ellipse, with angles in degrees from the bottom pole to the top."""
    points = []
    for step in range(steps + 1):
        angle = math.radians(start + (end - start) * step / steps)
        ring = max(0.0, radius * math.cos(angle))
        points.append((center + height * math.sin(angle), 0 if ring < 1e-6 else ring))
    return points


# Raised rows separated by grooves, like a segmented frag body.
FRAG_BODY = [
    (-8.5, 0), (-8.5, 3.6), (-7.2, 5.4), (-4.9, 6.4), (-4.5, 5.6), (-3.9, 5.6), (-3.5, 6.9), (-0.4, 7.0),
    (0.0, 6.1), (0.6, 6.1), (1.0, 6.9), (3.8, 5.7), (5.0, 3.6),
]
FRAG_CAP = [(5.0, 3.6), (5.0, 2.6), (7.2, 2.6), (7.2, 3.3), (8.8, 3.3), (9.2, 2.8), (9.2, 0)]

# Two dark shells around a glowing core, leaving a bright band and bright poles.
STICKY_CORE = arc(radius=6.6, height=6.6, start=-90, end=90, steps=14)
STICKY_LOWER = arc(radius=7.4, height=7.4, start=-62, end=-14, steps=6)
STICKY_UPPER = arc(radius=7.4, height=7.4, start=14, end=62, steps=6)


def add_section(vertices, faces, face_materials, outline, material_index):
    rings = []
    for z, radius in outline:
        start = len(vertices)
        if radius == 0:
            vertices.append((0, 0, z))
            rings.append([start] * SEGMENTS)
            continue
        for segment in range(SEGMENTS):
            angle = segment / SEGMENTS * math.tau
            vertices.append((radius * math.cos(angle), radius * math.sin(angle), z))
        rings.append(list(range(start, start + SEGMENTS)))

    for lower, upper in zip(rings, rings[1:]):
        for segment in range(SEGMENTS):
            following = (segment + 1) % SEGMENTS
            corners = [lower[segment], lower[following], upper[following], upper[segment]]
            faces.append(list(dict.fromkeys(corners)))
            face_materials.append(material_index)


def add_strip(vertices, faces, face_materials, path, width, thickness, material_index):
    """A flat bar following (x, z) points, used for the safety lever."""
    start = len(vertices)
    for x, z in path:
        for dx, y in ((0, -width / 2), (thickness, -width / 2), (thickness, width / 2), (0, width / 2)):
            vertices.append((x + dx, y, z))
    for step in range(len(path) - 1):
        lower, upper = start + step * 4, start + step * 4 + 4
        for corner in range(4):
            following = (corner + 1) % 4
            faces.append([lower + corner, lower + following, upper + following, upper + corner])
            face_materials.append(material_index)
    last = start + (len(path) - 1) * 4
    faces.extend([[start + 3, start + 2, start + 1, start], [last, last + 1, last + 2, last + 3]])
    face_materials.extend([material_index] * 2)


def export(name, materials, vertices, faces, face_materials):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mesh = bpy.data.meshes.new(name)
    for material in materials:
        mesh.materials.append(bpy.data.materials.new(material))
    mesh.from_pydata(vertices, [], faces)
    mesh.polygons.foreach_set("material_index", face_materials)
    mesh.validate()
    mesh.shade_smooth()
    mesh.set_sharp_from_angle(angle=math.radians(40))
    mesh.uv_layers.new(name="UVMap")

    grenade = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(grenade)
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = grenade
    grenade.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUTPUT, f"mod_{name}.fbx"),
        object_types={"MESH"},
        axis_forward="Y",
        axis_up="Z",
        global_scale=0.01,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
    )


def main():
    frag = ([], [], [])
    add_section(*frag, FRAG_BODY, 0)
    add_section(*frag, FRAG_CAP, 1)
    add_strip(*frag, path=[(0, 9.3), (4.2, 9.3), (7.4, 5.5), (8.0, -2.5)], width=2.6, thickness=0.8, material_index=1)
    export("grenade_frag", ["grenade_frag_body", "grenade_metal"], *frag)

    sticky = ([], [], [])
    add_section(*sticky, STICKY_CORE, 0)
    add_section(*sticky, STICKY_LOWER, 1)
    add_section(*sticky, STICKY_UPPER, 1)
    export("grenade_sticky", ["grenade_sticky_glow", "grenade_metal"], *sticky)


main()
