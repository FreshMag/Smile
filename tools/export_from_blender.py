"""Exports a model from Blender ready for Boomerang Fu (OBJ read by ModAssets.LoadMesh and assets/replace/models).

In Blender: Scripting tab, open this file, select the objects, run it. The file is saved next to the .blend.
From the command line:
    blender --background model.blend --python tools/export_from_blender.py -- output.obj [ObjectName ...]

Game conventions: 1 Blender unit = 1 game unit; Blender's Z axis points "up" in the game.
A character is about 2 units tall; a hat is about 1.3 wide, with its base at the origin.
"""
import os
import sys

import bpy


def export(path, names=()):
    if names:
        bpy.ops.object.select_all(action="DESELECT")
        for name in names:
            bpy.data.objects[name].select_set(True)
    bpy.ops.wm.obj_export(
        filepath=path,
        export_selected_objects=True,
        apply_modifiers=True,
        export_triangulated_mesh=True,
        export_normals=True,
        export_uv=True,
        # Materials become separate submeshes; the game doesn't need the .mtl file.
        export_materials=False,
        export_material_groups=True,
        forward_axis="NEGATIVE_Z",
        up_axis="Y",
    )
    print("Exported:", path)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    target = args[0] if args else os.path.splitext(bpy.data.filepath or "model.blend")[0] + ".obj"
    export(os.path.abspath(target), args[1:])
