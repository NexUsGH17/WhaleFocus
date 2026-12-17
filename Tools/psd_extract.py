"""Self-contained PSD layer extractor (PSD v1, 8-bit, RGB, RLE or raw).

Avoids any third-party dependency. Writes cropped layer PNGs plus a manifest
that keeps each layer's canvas offset, so the engine can rebuild the exact
composition.

Usage:
    python Tools/psd_extract.py <file.psd>
"""
import json
import os
import re
import struct
import sys

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Art", "Character", "whale_layers")


def safe(name):
    cleaned = re.sub(r"[^\w\u4e00-\u9fff\-]+", "_", name).strip("_")
    return cleaned or "layer"


def unpack_packbits(buf, out_len):
    """Decode one PackBits row."""
    out = bytearray()
    i = 0
    n = len(buf)
    while i < n and len(out) < out_len:
        h = buf[i]
        i += 1
        if h < 128:                      # literal run of h+1 bytes
            cnt = h + 1
            out += buf[i:i + cnt]
            i += cnt
        elif h > 128:                    # repeat next byte 257-h times
            if i >= n:
                break
            out += bytes((buf[i],)) * (257 - h)
            i += 1
        # h == 128 -> no-op
    if len(out) < out_len:
        out += bytes(out_len - len(out))
    return bytes(out[:out_len])


class PsdReader:
    def __init__(self, path):
        self.d = open(path, "rb").read()
        self.pos = 0

    def take(self, n):
        b = self.d[self.pos:self.pos + n]
        self.pos += n
        return b

    def u16(self):
        return struct.unpack(">H", self.take(2))[0]

    def i16(self):
        return struct.unpack(">h", self.take(2))[0]

    def u32(self):
        return struct.unpack(">I", self.take(4))[0]

    def i32(self):
        return struct.unpack(">i", self.take(4))[0]

    def header(self):
        if self.take(4) != b"8BPS":
            raise SystemExit("not a PSD")
        self.version = self.u16()
        self.take(6)
        self.channels = self.u16()
        self.height = self.u32()
        self.width = self.u32()
        self.depth = self.u16()
        self.mode = self.u16()
        if self.version != 1:
            raise SystemExit("only PSD v1 supported (got v%d)" % self.version)
        if self.depth != 8 or self.mode != 3:
            raise SystemExit("only 8-bit RGB supported (depth=%d mode=%d)"
                             % (self.depth, self.mode))

    def layer_records(self):
        self.take(self.u32())            # colour mode data
        self.take(self.u32())            # image resources
        lm_len = self.u32()
        lm_end = self.pos + lm_len
        layer_info_len = self.u32()
        layer_info_end = self.pos + layer_info_len
        count = abs(self.i16())

        layers = []
        for _ in range(count):
            top, left, bottom, right = (self.i32(), self.i32(), self.i32(), self.i32())
            nch = self.u16()
            chans = []
            for _ in range(nch):
                cid = self.i16()
                clen = self.u32()
                chans.append([cid, clen])
            if self.take(4) != b"8BIM":
                raise SystemExit("bad blend signature")
            self.take(4)                 # blend key
            opacity = self.take(1)[0]
            self.take(2)                 # clipping + flags
            self.take(1)                 # filler
            extra_len = self.u32()
            extra_end = self.pos + extra_len
            if extra_len:
                self.take(self.u32())    # layer mask data length
                self.take(self.u32())    # blending ranges length
                n = self.take(1)[0]
                raw = self.take(n)
                name = raw.decode("macroman", "replace")
                pad = (4 - ((n + 1) % 4)) % 4
                self.take(pad)
                # additional info: pick up the UTF-16 name if present
                while self.pos + 12 <= extra_end:
                    sig = self.take(4)
                    if sig not in (b"8BIM", b"8B64"):
                        self.pos = extra_end
                        break
                    key = self.take(4)
                    length = self.u32()
                    body = self.take(length)
                    if length % 2:
                        self.take(1)     # blocks are padded to even length
                    if key == b"luni" and len(body) >= 4:
                        chars = struct.unpack(">I", body[:4])[0]
                        name = body[4:4 + chars * 2].decode("utf-16-be", "replace")
            self.pos = extra_end
            layers.append({
                "name": name,
                "bounds": [left, top, right, bottom],
                "channels": chans,
                "opacity": opacity,
            })

        for lay in layers:
            left, top, right, bottom = lay["bounds"]
            w = max(0, right - left)
            h = max(0, bottom - top)
            planes = {}
            for cid, _clen in lay["channels"]:
                comp = self.u16()
                if comp == 1:
                    counts = [self.u16() for _ in range(h)]
                    rows = []
                    for rc in counts:
                        packed = self.take(rc)
                        rows.append(unpack_packbits(packed, w))
                    plane = np.frombuffer(b"".join(rows), dtype=np.uint8).reshape(h, w)
                elif comp == 0:
                    plane = np.frombuffer(self.take(w * h), dtype=np.uint8).reshape(h, w)
                else:
                    raise SystemExit("unsupported compression %d" % comp)
                planes[cid] = plane
            lay["planes"] = planes
            lay["size"] = [w, h]

        self.pos = layer_info_end
        self.pos = lm_end
        return layers


def build_rgba(lay):
    w, h = lay["size"]
    if w == 0 or h == 0:
        return None
    p = lay["planes"]
    rgb = np.zeros((h, w, 3), np.uint8)
    for i, cid in enumerate((0, 1, 2)):
        if cid in p:
            rgb[:, :, i] = p[cid]
    a = p.get(3)
    if a is None:
        a = np.full((h, w), 255, np.uint8)
    # layer masks live in channel -2 (user mask) / -1 (transparency mask).
    # Without applying them every layer is the whole duplicated artwork.
    for mid in (-2, -1):
        if mid in p:
            m = p[mid].astype(np.uint16)
            a = (a.astype(np.uint16) * m // 255).astype(np.uint8)
    return Image.fromarray(np.dstack([rgb, a]), "RGBA")


def main():
    if len(sys.argv) < 2:
        raise SystemExit("usage: psd_extract.py <file.psd>")

    r = PsdReader(sys.argv[1])
    r.header()
    print("canvas %dx%d, %d channels, %d bit, rgb"
          % (r.width, r.height, r.channels, r.depth))
    layers = r.layer_records()

    os.makedirs(OUT, exist_ok=True)
    records = []
    for i, lay in enumerate(layers):
        img = build_rgba(lay)
        if img is None:
            continue
        fname = "%02d_%s.png" % (i, safe(lay["name"]))
        img.save(os.path.join(OUT, fname))
        records.append({
            "index": i,
            "name": lay["name"],
            "file": fname,
            "offset": lay["bounds"][:2],
            "size": [int(img.width), int(img.height)],
            "opacity": int(round(lay["opacity"] / 255.0 * 100)),
        })
        print("  %02d %-12s %4dx%-4d @ (%d,%d)  opacity=%d"
              % (i, lay["name"], img.width, img.height,
                 lay["bounds"][0], lay["bounds"][1], records[-1]["opacity"]))

    manifest = {"canvas": [r.width, r.height], "layers": records}
    with open(os.path.join(OUT, "layers.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=2)
    print("\nexported %d layers -> %s" % (len(records), OUT))


if __name__ == "__main__":
    main()
