import bpy
import os

OUT = r"D:\AI\DSHWS\WhaleFocus\UnityApp\Assets\Models\deepseek.fbx"
TEX_DIR = r"D:\AI\DSHWS\WhaleFocus\UnityApp\Assets\Models\Textures"
MAP = r"D:\AI\DSHWS\WhaleFocus\UnityApp\Assets\Models\material_map.txt"

arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
print("ARMATURE:", arm.name if arm else None)

# 统计父级情况
no_parent = [o.name for o in bpy.data.objects if o.type == "MESH" and o.parent is None]
not_arm = [o.name for o in bpy.data.objects if o.type == "MESH" and o.parent is not None and o.parent != arm]
print("MESH without parent:", len(no_parent))
print("MESH parented elsewhere:", len(not_arm))

# 把所有网格父级到骨架，保持世界变换
if arm:
    done = 0
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        if o.parent == arm:
            continue
        mw = o.matrix_world.copy()
        o.parent = arm
        o.parent_type = "OBJECT"
        o.matrix_world = mw
        done += 1
    print("REPARENTED:", done)

def first_image(mat):
    if not mat or not mat.use_nodes:
        return None
    for n in mat.node_tree.nodes:
        if n.type == "TEX_IMAGE" and n.image:
            return n.image
    return None

flattened = 0
rows = []
for mat in bpy.data.materials:
    img = first_image(mat)
    if img is None:
        continue
    rows.append("%s\t%s" % (mat.name, os.path.basename(img.name)))
    if img.packed_file:
        name = os.path.basename(img.name)
        if not name.lower().endswith(".png"):
            name += ".png"
        target = os.path.join(TEX_DIR, name)
        if not os.path.exists(target):
            img.filepath_raw = target
            img.file_format = "PNG"
            try:
                img.save()
            except Exception as e:
                print("SAVE FAIL", img.name, e)
                continue
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (300, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    bsdf.inputs["Roughness"].default_value = 0.9
    bsdf.inputs["Metallic"].default_value = 0.0
    flattened += 1

with open(MAP, "w", encoding="utf-8") as f:
    f.write("\n".join(rows))

bpy.ops.object.select_all(action="DESELECT")
if arm:
    arm.select_set(True)
for o in bpy.data.objects:
    if o.type == "MESH":
        o.select_set(True)

bpy.ops.export_scene.fbx(
    filepath=OUT,
    use_selection=True,
    object_types={"ARMATURE", "MESH"},
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_ALL",
    axis_forward="-Z", axis_up="Y",
    use_mesh_modifiers=False,
    mesh_smooth_type="FACE",
    add_leaf_bones=False,
    bake_anim=False,
    path_mode="COPY",
    embed_textures=False,
    bake_space_transform=False,
)
print("FLATTENED:", flattened, "MAP:", len(rows))
print("FBX WRITTEN:", os.path.getsize(OUT) // 1024, "KB")
