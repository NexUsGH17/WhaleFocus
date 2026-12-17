import bpy
import addon_utils

CANDIDATES = [
    r"D:\AI\DSHWS\WhaleFocus\third_party\blender_addons\mmd_tools.zip",
    r"D:\AI\DSHWS\WhaleFocus\third_party\blender_addons\VRM_Addon-4.10.5.zip",
]

for path in CANDIDATES:
    try:
        bpy.ops.preferences.addon_install(filepath=path)
        print("INSTALL OK:", path)
    except Exception as e:  # noqa
        print("INSTALL FAIL:", path, repr(e))

bpy.ops.wm.save_userpref()

names = [m.__name__ for m in addon_utils.modules()]
print("ALL MODULES:", len(names))

hits = [n for n in names if "mmd" in n.lower() or "vrm" in n.lower()]
print("MATCHING:", hits)

for n in hits:
    try:
        addon_utils.enable(n, default_set=True, persistent=True)
        print("ENABLE OK:", n)
    except Exception as e:  # noqa
        print("ENABLE FAIL:", n, repr(e))

bpy.ops.wm.save_userpref()
print("DONE")
