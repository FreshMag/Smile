"""Crea la corona della mod di esempio e la salva come corona.blend e assets/corona.obj.

    blender --background --factory-startup --python mods/Esempi/sorgenti/corona.py
"""
import math
import os
import sys

import bmesh
import bpy

here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(here, "..", "..", "..", "tools"))
from esporta_da_blender import export

POINTS = 6
STEPS = POINTS * 4
OUTER, THICKNESS = 0.62, 0.09
LOW, HIGH = 0.34, 0.74

bpy.ops.wm.read_factory_settings(use_empty=True)
mesh = bpy.data.meshes.new("Corona")
bm = bmesh.new()


def ring(radius, height):
    """Anello di vertici; l'altezza può dipendere dalla posizione lungo il giro."""
    verts = []
    for i in range(STEPS):
        a = 2 * math.pi * i / STEPS
        z = height(i)
        r = radius * (1 + 0.12 * z)  # leggermente svasata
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

# Una pallina su ogni punta.
for p in range(POINTS):
    a = 2 * math.pi * (p * 4 + 2) / STEPS
    r = (OUTER - THICKNESS / 2) * (1 + 0.12 * HIGH)
    ball = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.1)
    bmesh.ops.translate(bm, verts=ball["verts"], vec=(r * math.cos(a), r * math.sin(a), HIGH + 0.04))

bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(mesh)
bm.free()
obj = bpy.data.objects.new("Corona", mesh)
bpy.context.scene.collection.objects.link(obj)
bpy.context.view_layer.objects.active = obj
obj.select_set(True)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(here, "corona.blend"))
export(os.path.normpath(os.path.join(here, "..", "assets", "corona.obj")))
