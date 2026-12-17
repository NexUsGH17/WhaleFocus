import bpy
import math
import os

OUT = r"D:\AI\DSHWS\WhaleFocus\UnityApp\Assets\Models\deepseek_posed.fbx"

arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
print("ARMATURE:", arm.name)
arm.data.pose_position = "POSE"

# 摆姿势：手臂放下、微微低头
def rot(name_part, axis, deg):
    for pb in arm.pose.bones:
        if name_part.lower() in pb.name.lower():
            pb.rotation_mode = "XYZ"
            e = list(pb.rotation_euler)
            e[axis] += math.radians(deg)
            pb.rotation_euler = e
            print("POSED", pb.name, axis, deg)
            return True
    return False

rot("LeftArm", 2, -60)
rot("RightArm", 2, 60)
rot("LeftForeArm", 2, -15)
rot("RightForeArm", 2, 15)
rot("Head", 0, 6)

bpy.context.view_layer.update()

# 把骨架修改器应用掉，烘焙成静态网格
for o in list(bpy.data.objects):
    if o.type != "MESH":
        continue
    # 多用户网格无法应用修改器，先断开数据链接
    if o.data.users > 1:
        o.data = o.data.copy()
        print("SINGLE-USER", o.name)
    # 有形态键时修改器无法应用；静态展示先清掉
    if o.data.shape_keys:
        o.shape_key_clear()
        print("SHAPEKEYS CLEARED", o.name)
    for m in list(o.modifiers):
        if m.type == "ARMATURE":
            bpy.context.view_layer.objects.active = o
            try:
                bpy.ops.object.modifier_apply(modifier=m.name)
                print("APPLIED", o.name, m.name)
            except Exception as e:
                print("APPLY FAIL", o.name, repr(e))

# 删骨架，只留网格
bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True)
bpy.ops.object.delete()

meshes = [o for o in bpy.data.objects if o.type == "MESH"]
print("MESHES:", len(meshes))
for o in meshes:
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]

bpy.ops.export_scene.fbx(
    filepath=OUT,
    use_selection=True,
    object_types={"MESH"},
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_ALL",
    axis_forward="-Z", axis_up="Y",
    use_mesh_modifiers=True,
    mesh_smooth_type="FACE",
    add_leaf_bones=False,
    bake_anim=False,
    path_mode="COPY",
    embed_textures=False,
)
print("FBX WRITTEN:", os.path.getsize(OUT) // 1024, "KB")
