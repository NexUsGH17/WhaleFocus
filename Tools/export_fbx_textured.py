import bpy
import os

OUT = r"D:\AI\DSHWS\WhaleFocus\UnityApp\Assets\Models\deepseek.fbx"
TEX_DIR = r"D:\AI\DSHWS\WhaleFocus\UnityApp\Assets\Models\Textures"
os.makedirs(TEX_DIR, exist_ok=True)


def first_image(mat):
    if not mat or not mat.use_nodes:
        return None
    for n in mat.node_tree.nodes:
        if n.type == "TEX_IMAGE" and n.image:
            return n.image
    return None


flattened = 0
skipped = 0
for mat in bpy.data.materials:
    img = first_image(mat)
    if img is None:
        skipped += 1
        continue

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

    ntree = mat.node_tree
    ntree.nodes.clear()
    out = ntree.nodes.new("ShaderNodeOutputMaterial")
    out.location = (300, 0)
    bsdf = ntree.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (0, 0)
    tex = ntree.nodes.new("ShaderNodeTexImage")
    tex.location = (-320, 0)
    tex.image = img
    ntree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    ntree.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    bsdf.inputs["Roughness"].default_value = 0.9
    bsdf.inputs["Metallic"].default_value = 0.0
    flattened += 1

print("FLATTENED:", flattened, "SKIPPED:", skipped)

bpy.ops.object.select_all(action="DESELECT")
for o in bpy.data.objects:
    if o.type in {"MESH", "ARMATURE"}:
        o.select_set(True)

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
    path_mode="COPY",
    embed_textures=False,
)
print("FBX WRITTEN:", OUT, os.path.getsize(OUT) // 1024, "KB")

# 输出 材质 -> 贴图 的确定映射，供 Unity 侧使用
MAP = r"D:\AI\DSHWS\WhaleFocus\UnityApp\Assets\Models\material_map.txt"
rows = []
for mat in bpy.data.materials:
    img = first_image(mat)
    if img is not None:
        rows.append("%s\t%s" % (mat.name, os.path.basename(img.name)))
with open(MAP, "w", encoding="utf-8") as f:
    f.write("\n".join(rows))
print("MAP WRITTEN:", MAP, len(rows))