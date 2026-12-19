"""Builds the example mod's crown and saves it as crown.blend and assets/crown.obj.

    blender --background --factory-startup --python mods/Examples/sources/crown.py
"""
import math
import os
import sys

import bmesh
import bpy

here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(here, "..", "..", "..", "tools"))
from export_from_blender import export

POINTS = 6
STEPS = POINTS * 4
OUTER, THICKNESS = 0.62, 0.09
LOW, HIGH = 0.34, 0.74

bpy.ops.wm.read_factory_settings(use_empty=True)
mesh = bpy.data.meshes.new("Crown")
bm = bmesh.new()


def ring(radius, height):
    """Ring of vertices; the height may depend on the position around it."""
    verts = []
    for i in range(STEPS):
        a = 2 * math.pi * i / STEPS
        z = height(i)
        r = radius * (1 + 0.12 * z)  # slightly flared
        verts.append(bm.verts.new((r * math.cos(a), r * math.sin(a), z)))
    return verts


def top(i):
    return LOW + (HIGH - LOW) * (1 - abs((i % 4) - 2) / 2)


rings = [
    ring(OUTER, lambda i: 0.0),
    ring(OUTER, top),
    ring(OUTER - THICKNESS, top),
    ring(OUTER - THICKNESS, lambda i: 0.0),
]
for a in range(4):
    lower, upper = rings[a], rings[(a + 1) % 4]
    for i in range(STEPS):
        j = (i + 1) % STEPS
        bm.faces.new((lower[i], lower[j], upper[j], upper[i]))

# A small ball on every point.
for p in range(POINTS):
    a = 2 * math.pi * (p * 4 + 2) / STEPS
    r = (OUTER - THICKNESS / 2) * (1 + 0.12 * HIGH)
    ball = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.1)
    bmesh.ops.translate(bm, verts=ball["verts"], vec=(r * math.cos(a), r * math.sin(a), HIGH + 0.04))

bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(mesh)
bm.free()
obj = bpy.data.objects.new("Crown", mesh)
bpy.context.scene.collection.objects.link(obj)
bpy.context.view_layer.objects.active = obj
obj.select_set(True)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(here, "crown.blend"))
export(os.path.normpath(os.path.join(here, "..", "assets", "crown.obj")))
