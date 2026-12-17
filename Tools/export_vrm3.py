import bpy
import json
import os
import re
import struct

OUT = r"D:\AI\DSHWS\WhaleFocus\UnityApp\Assets\Models\deepseek_v3.vrm"

arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True)
bpy.context.view_layer.objects.active = arm
for o in bpy.data.objects:
    if o.type == "MESH":
        o.select_set(True)

ext = arm.data.vrm_addon_extension

# 1) 材质降级为 Principled（去掉 MToon 扩展）
converted = 0
for mat in bpy.data.materials:
    try:
        with bpy.context.temp_override(material=mat, active_object=arm):
            bpy.ops.vrm.convert_mtoon1_to_bsdf_principled()
        converted += 1
    except Exception as e:
        pass
print("CONVERTED:", converted)

# 2) meta
try:
    m = ext.vrm1.meta
    m.vrm_name = "DeepSeek娘"
    m.version = "2.0"
    if len(m.authors) == 0:
        m.authors.add()
    m.authors[0].value = "sdn1111 / 上善无形 / ZipZipPipe"
    m.copyright_information = "Character CC BY-NC-SA 4.0 (上善无形, ZipZipPipe). Model: sdn1111."
    print("META OK")
except Exception as e:
    print("META FAIL:", repr(e))

# 3) 骨骼映射（之前已知 VRM0 有 55 根，蛇形抄到 VRM1）
hb = ext.vrm1.humanoid.human_bones
hb.initial_automatic_bone_assignment = True


def snake(n):
    return re.sub(r"(?<!^)(?=[A-Z])", "_", n).lower()


for b in ext.vrm0.humanoid.human_bones:
    if not b.bone:
        continue
    try:
        getattr(hb, snake(b.bone)).node.bone_name = b.node.bone_name
    except Exception:
        pass

bpy.ops.export_scene.vrm(filepath=OUT)
print("VRM WRITTEN:", os.path.getsize(OUT) // 1024, "KB")

with open(OUT, "rb") as f:
    f.read(12)
    clen, _ = struct.unpack("<I4s", f.read(8))
    js = json.loads(f.read(clen).decode("utf-8"))
vrm = js.get("extensions", {}).get("VRMC_vrm", {})
print("humanBones:", len(vrm.get("humanoid", {}).get("humanBones", {})))
mats = js.get("materials", [])
print("MATERIALS:", len(mats))
exts = set()
for m in mats:
    exts.update(m.get("extensions", {}).keys())
print("MATERIAL EXTENSIONS:", exts)
