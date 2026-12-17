import bpy
import json
import sys

out = r"D:\AI\DSHWS\WhaleFocus\docs\blend_report.txt"
lines = []


def w(s=""):
    lines.append(str(s))


w("BLENDER: " + bpy.app.version_string)
w("FILE: " + bpy.data.filepath)

w("\n== OBJECTS ==")
for o in bpy.data.objects:
    extra = ""
    if o.type == "MESH":
        extra = " verts=%d shapes=%d mats=%d" % (
            len(o.data.vertices), len(o.data.shape_keys.key_blocks) if o.data.shape_keys else 0,
            len(o.data.materials))
    elif o.type == "ARMATURE":
        extra = " bones=%d" % len(o.data.bones)
    w("  %-28s %-10s%s" % (o.name, o.type, extra))

w("\n== ARMATURES ==")
for arm in bpy.data.armatures:
    w("  armature: %s  bones=%d" % (arm.name, len(arm.bones)))
    roots = [b for b in arm.bones if b.parent is None]
    w("  roots: " + ", ".join(b.name for b in roots))

    def dump(b, depth=1):
        w("    " + "  " * depth + b.name)
        for c in b.children:
            if depth < 3:
                dump(c, depth + 1)
    for r in roots:
        dump(r)

w("\n== SHAPE KEYS (first mesh with keys) ==")
for o in bpy.data.objects:
    if o.type == "MESH" and o.data.shape_keys:
        kb = o.data.shape_keys.key_blocks
        w("  object: %s  keys=%d" % (o.name, len(kb)))
        names = [k.name for k in kb]
        for i in range(0, min(len(names), 60)):
            w("    - " + names[i])
        if len(names) > 60:
            w("    ... %d more" % (len(names) - 60))
        break

w("\n== CUSTOM PROPERTIES (controllers) ==")
for o in bpy.data.objects:
    if o.keys() and len(o.keys()) > 0:
        keys = [k for k in o.keys() if k != "_RNA_UI"]
        if keys:
            w("  %s: %d props" % (o.name, len(keys)))
            for k in keys[:40]:
                w("      %s = %s" % (k, o[k]))

w("\n== MATERIALS ==")
for m in bpy.data.materials:
    w("  " + m.name)

w("\n== IMAGES ==")
for img in bpy.data.images:
    w("  %-40s %sx%s packed=%s" % (img.name, img.size[0], img.size[1], bool(img.packed_file)))

with open(out, "w", encoding="utf-8") as f:
    f.write("\n".join(lines))
print("REPORT WRITTEN:", out)
print("OBJECTS:", len(bpy.data.objects), "MATERIALS:", len(bpy.data.materials))
