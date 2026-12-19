"""Esporta da Blender un modello pronto per Boomerang Fu (OBJ letto da ModAssets.LoadMesh e da assets/replace/models).

In Blender: scheda Scripting, apri questo file, seleziona gli oggetti, esegui. Il file finisce accanto al .blend.
Da riga di comando:
    blender --background modello.blend --python tools/esporta_da_blender.py -- uscita.obj [NomeOggetto ...]

Convenzioni del gioco: 1 unità di Blender = 1 unità del gioco; l'asse Z di Blender è "verso l'alto" nel gioco.
Un personaggio è alto circa 2 unità; un cappello è largo circa 1,3 con la base nell'origine.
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
        # I materiali diventano sottomesh separate; il file .mtl non serve al gioco.
        export_materials=False,
        export_material_groups=True,
        forward_axis="NEGATIVE_Z",
        up_axis="Y",
    )
    print("Esportato:", path)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    target = args[0] if args else os.path.splitext(bpy.data.filepath or "modello.blend")[0] + ".obj"
    export(os.path.abspath(target), args[1:])
