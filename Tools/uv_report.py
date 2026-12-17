import bpy

OUT = r"D:\AI\DSHWS\WhaleFocus\docs\uv_report.txt"
lines = []
def w(s=""):
    lines.append(str(s))

w("== MESH UV LAYERS ==")
for o in bpy.data.objects:
    if o.type != "MESH":
        continue
    uvs = [uv.name for uv in o.data.uv_layers]
    w("  %-38s uv_sets=%d  %s" % (o.name, len(uvs), uvs))

w("\n== MATERIALS: which UV set does the image node use? ==")
for mat in bpy.data.materials:
    if not mat.use_nodes:
        continue
    tex_nodes = [n for n in mat.node_tree.nodes if n.type == "TEX_IMAGE" and n.image]
    if not tex_nodes:
        continue
    for n in tex_nodes:
        uvm = [l.from_node.name for l in n.inputs["Vector"].links] if n.inputs["Vector"].is_linked else []
        uv_name = ""
        if uvm:
            src = n.inputs["Vector"].links[0].from_node
            if src.type == "UVMAP":
                uv_name = src.uv_map
        w("  %-34s tex=%-34s uv_node=%-20s uv_map=%s"
          % (mat.name, n.image.name, ",".join(uvm) or "-", uv_name or "(default/active)"))

with open(OUT, "w", encoding="utf-8") as f:
    f.write("\n".join(lines))
print("UV REPORT:", OUT)
