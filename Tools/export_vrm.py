import bpy
import json
import os
import re
import struct

OUT = r"D:\AI\DSHWS\WhaleFocus\UnityApp\Assets\Models\deepseek.vrm"

arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True)
bpy.context.view_layer.objects.active = arm
for o in bpy.data.objects:
    if o.type == "MESH":
        o.select_set(True)

ext = arm.data.vrm_addon_extension

try:
    m = ext.vrm1.meta
    m.vrm_name = "DeepSeek娘"
    m.version = "2.0"
    if len(m.authors) == 0:
        m.authors.add()
    m.authors[0].value = "sdn1111 / 上善无形 / ZipZipPipe"
    m.copyright_information = "Character CC BY-NC-SA 4.0 (上善无形, ZipZipPipe). Model: sdn1111."
except Exception as e:
    print("META FAIL:", repr(e))

hb = ext.vrm1.humanoid.human_bones

# 1) 先试内置自动分配
hb.initial_automatic_bone_assignment = True
print("AUTO ASSIGN flag set")


def snake(name):
    s = re.sub(r"(?<!^)(?=[A-Z])", "_", name)
    return s.lower()


# 2) 再用 VRM0 映射做蛇形拷贝，补上缺的
copied, failed = 0, []
for b in ext.vrm0.humanoid.human_bones:
    if not b.bone:
        continue
    attr = snake(b.bone)
    try:
        target = getattr(hb, attr)
        if target.node.bone_name != b.node.bone_name:
            target.node.bone_name = b.node.bone_name
            copied += 1
    except Exception as e:
        failed.append((b.bone, attr, repr(e)))

print("COPIED:", copied)
if failed:
    print("FAILED:", failed[:5])

bpy.ops.export_scene.vrm(filepath=OUT)
print("VRM WRITTEN:", os.path.getsize(OUT) // 1024, "KB")

with open(OUT, "rb") as f:
    f.read(12)
    clen, _ = struct.unpack("<I4s", f.read(8))
    js = json.loads(f.read(clen).decode("utf-8"))
vrm = js.get("extensions", {}).get("VRMC_vrm", {})
hbj = vrm.get("humanoid", {}).get("humanBones", {})
print("GLB humanBones:", len(hbj))
print("GLB meta:", json.dumps(vrm.get("meta", {}), ensure_ascii=False)[:200])
