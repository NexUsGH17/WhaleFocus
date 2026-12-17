import bpy
import os

OUT = r"D:\AI\DSHWS\WhaleFocus\UnityApp\Assets\Models\deepseek.fbx"
os.makedirs(os.path.dirname(OUT), exist_ok=True)

bpy.ops.object.select_all(action="DESELECT")
n_mesh = 0
n_arm = 0
for o in bpy.data.objects:
    if o.type == "MESH":
        o.select_set(True)
        n_mesh += 1
    elif o.type == "ARMATURE":
        o.select_set(True)
        n_arm += 1

print("selected meshes=%d armatures=%d" % (n_mesh, n_arm))

bpy.ops.export_scene.fbx(
    filepath=OUT,
    use_selection=True,
    object_types={"ARMATURE", "MESH"},
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_ALL",
    axis_forward="-Z",
    axis_up="Y",
    use_mesh_modifiers=False,
    mesh_smooth_type="FACE",
    add_leaf_bones=False,
    bake_anim=False,
)

print("FBX WRITTEN:", OUT, os.path.getsize(OUT) // 1024, "KB")
