"""从 VRM(glTF) 里摘掉 Unity 端不认识的材质扩展，保留骨骼与几何。

做法：解析 GLB = header + JSON chunk + BIN chunk，改 JSON 再按 4 字节对齐写回。
"""
import json
import struct
import sys

SRC = r"D:\AI\DSHWS\WhaleFocus\UnityApp\Assets\Models\deepseek_v3.vrm"
DST = r"D:\AI\DSHWS\WhaleFocus\UnityApp\Assets\Models\deepseek_clean.vrm"

DROP = {"VRMC_materials_mtoon", "KHR_materials_unlit", "KHR_materials_emissive_strength"}

with open(SRC, "rb") as f:
    magic, version, total = struct.unpack("<4sII", f.read(12))
    assert magic == b"glTF", magic
    chunks = []
    while f.tell() < total:
        clen, ctype = struct.unpack("<I4s", f.read(8))
        data = f.read(clen)
        chunks.append([ctype, data])

json_chunk = next(c for c in chunks if c[0] == b"JSON")
gltf = json.loads(json_chunk[1].decode("utf-8"))

removed = 0
for mat in gltf.get("materials", []):
    exts = mat.get("extensions", {})
    for key in list(exts):
        if key in DROP:
            del exts[key]
            removed += 1
    if not exts:
        mat.pop("extensions", None)

for field in ("extensionsUsed", "extensionsRequired"):
    if field in gltf:
        before = len(gltf[field])
        gltf[field] = [e for e in gltf[field] if e not in DROP]
        removed += before - len(gltf[field])

print("REMOVED ENTRIES:", removed)
print("extensionsUsed:", gltf.get("extensionsUsed"))
print("extensionsRequired:", gltf.get("extensionsRequired"))

new_json = json.dumps(gltf, separators=(",", ":")).encode("utf-8")
pad = (4 - len(new_json) % 4) % 4
new_json += b" " * pad

out_chunks = [[b"JSON", new_json]]
for ctype, data in chunks:
    if ctype == b"JSON":
        continue
    out_chunks.append([ctype, data])

body = b""
for ctype, data in out_chunks:
    body += struct.pack("<I4s", len(data), ctype) + data

with open(DST, "wb") as f:
    f.write(struct.pack("<4sII", b"glTF", 2, 12 + len(body)))
    f.write(body)

print("WROTE:", DST, len(open(DST, "rb").read()) // 1024, "KB")
