import bpy
import json
import os
import struct

OUT = r"D:\AI\DSHWS\WhaleFocus\UnityApp\Assets\Models\deepseek_vrm0.vrm"

arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True)
bpy.context.view_layer.objects.active = arm
for o in bpy.data.objects:
    if o.type == "MESH":
        o.select_set(True)

ext = arm.data.vrm_addon_extension

# 导 VRM 0.x
try:
    ext.spec_version = "0"
    print("SPEC VERSION:", ext.spec_version)
except Exception as e:
    print("SPEC FAIL:", repr(e))

# VRM0 meta（必填）
try:
    m = ext.vrm0.meta
    m.title = "DeepSeek娘"
    m.author = "sdn1111"
    m.version = "2.0"
    m.contact_information = "via 模之屋 sdn1111"
    m.reference = ""
    m.other_permission_url = ""
    m.license_name = "CC_BY_NC_SA_4_0"
    m.allowed_user_name = "Everyone"
    m.violent_usage_name = "Allow"
    m.sexual_usage_name = "Allow"
    m.commercial_usage_name = "PersonalNonProfit"
    m.allow_redistribution = False
    m.modification = "AllowModification"
    print("VRM0 META OK:", m.title, m.author, m.license_name)
except Exception as e:
    print("VRM0 META FAIL:", repr(e))

mapped = sum(1 for b in ext.vrm0.humanoid.human_bones if b.bone)
print("VRM0 BONES MAPPED:", mapped)

bpy.ops.export_scene.vrm(filepath=OUT)
print("VRM WRITTEN:", os.path.getsize(OUT) // 1024, "KB")

with open(OUT, "rb") as f:
    f.read(12)
    clen, _ = struct.unpack("<I4s", f.read(8))
    js = json.loads(f.read(clen).decode("utf-8"))
print("GLB EXTENSIONS:", list(js.get("extensions", {}).keys()))
print("GLB humanBones:", len(js.get("extensions", {}).get("VRM", {}).get("humanoid", {}).get("humanBones", [])))
