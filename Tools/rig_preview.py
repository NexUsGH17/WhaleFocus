"""Composite the extracted PSD layers, and optionally render a small rig preview.

Usage:
    python Tools/rig_preview.py still          # one composited PNG
    python Tools/rig_preview.py anim           # breathing / blink / tail GIF
"""
import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "Assets", "Art", "Character", "whale_layers")
PREVIEW = os.path.join(ROOT, "docs", "preview")
os.makedirs(PREVIEW, exist_ok=True)

MAGIC = (255, 0, 254)


def cut_white(img):
    """The flattened body layer keeps a pure-white backdrop; flood it out."""
    rgb = img.convert("RGB")
    w, h = rgb.size
    padded = Image.new("RGB", (w + 2, h + 2), (255, 255, 255))
    padded.paste(rgb, (1, 1))
    seeds = [(x, 0) for x in range(0, w + 2, 12)] + [(x, h + 1) for x in range(0, w + 2, 12)]
    seeds += [(0, y) for y in range(0, h + 2, 12)] + [(w + 1, y) for y in range(0, h + 2, 12)]
    for sx, sy in seeds:
        if padded.getpixel((sx, sy)) != MAGIC:
            ImageDraw.floodfill(padded, (sx, sy), MAGIC, thresh=24)
    arr = np.asarray(padded)[1:h + 1, 1:w + 1].astype(np.uint8)
    bg = (arr[:, :, 0] == 255) & (arr[:, :, 1] == 0) & (arr[:, :, 2] == 254)
    a = np.where(bg, 0, 255).astype(np.uint8)
    m = Image.fromarray((bg * 255).astype(np.uint8))
    band = (np.asarray(m.filter(ImageFilter.MaxFilter(3))) > 0) & \
           (np.asarray(m.filter(ImageFilter.MinFilter(3))) == 0)
    lum = arr.mean(axis=2)
    a = np.where(band, np.minimum(a, np.clip(255 - lum * 0.85, 0, 255).astype(np.uint8)), a)

    # pockets of white enclosed by legs / chair cannot be reached by the flood
    # fill above, so let the transparent area creep into flat near-white pixels
    ds = 4
    hh, ww = h, w
    gh, gw = hh // ds, ww // ds
    clear = (a == 0)
    pale = arr.min(axis=2) > 244
    cs = clear[:gh * ds, :gw * ds].reshape(gh, ds, gw, ds).min(axis=(1, 3))
    psm = pale[:gh * ds, :gw * ds].reshape(gh, ds, gw, ds).min(axis=(1, 3))
    for _ in range(600):
        d = np.zeros_like(cs)
        d[1:, :] |= cs[:-1, :]
        d[:-1, :] |= cs[1:, :]
        d[:, 1:] |= cs[:, :-1]
        d[:, :-1] |= cs[:, 1:]
        nb = cs | (d & psm)
        if (nb == cs).all():
            break
        cs = nb
    up = np.zeros((hh, ww), bool)
    rep = np.repeat(np.repeat(cs, ds, axis=0), ds, axis=1)
    up[:rep.shape[0], :rep.shape[1]] = rep
    a[up & pale] = 0

    return Image.fromarray(np.dstack([arr, a]), "RGBA")


def load():
    with open(os.path.join(SRC, "layers.json"), encoding="utf-8") as f:
        m = json.load(f)
    for lay in m["layers"]:
        img = Image.open(os.path.join(SRC, lay["file"])).convert("RGBA")
        if lay["index"] == 1:
            img = cut_white(img)
        lay["img"] = img
    return m


def composite(manifest, scale=1.0, skip=(0,), bg=(18, 18, 24, 255)):
    w = int(manifest["canvas"][0] * scale)
    h = int(manifest["canvas"][1] * scale)
    canvas = Image.new("RGBA", (w, h), bg)
    for lay in manifest["layers"]:
        if lay["index"] in skip:
            continue
        img = lay["img"]
        if scale != 1.0:
            nw = max(1, int(round(img.width * scale)))
            nh = max(1, int(round(img.height * scale)))
            img = img.resize((nw, nh), Image.LANCZOS)
        ox = int(round(lay["offset"][0] * scale))
        oy = int(round(lay["offset"][1] * scale))
        canvas.alpha_composite(img, (ox, oy))
    return canvas


# ---------------------------------------------------------------- animation

def affine_about(cx, cy, angle_deg, sx=1.0, sy=1.0, tx=0.0, ty=0.0):
    """Inverse affine for PIL: rotate+scale about a pivot, then translate."""
    a = math.radians(angle_deg)
    ca, sa = math.cos(a), math.sin(a)
    # forward: p' = R*S*(p - P) + P + T
    # inverse: p = S^-1*R^-1*(p' - P - T) + P
    m00, m01 = ca / sx, sa / sx
    m10, m11 = -sa / sy, ca / sy
    px, py = cx + tx, cy + ty
    c = -(m00 * px + m01 * py) + cx
    f = -(m10 * px + m11 * py) + cy
    return (m00, m01, c, m10, m11, f)


def warped(img, size, pivot, angle=0.0, sx=1.0, sy=1.0, tx=0.0, ty=0.0, offset=(0, 0)):
    """Transform a layer into a canvas-sized image positioned at the canvas origin.

    `offset` is where the layer's own (0,0) sits on the canvas; the affine is
    built in canvas coordinates, so the translation has to be rebased into the
    layer's local space or every layer draws shifted by its own offset.
    """
    m = affine_about(pivot[0], pivot[1], angle, sx, sy, tx, ty)
    ox, oy = offset
    if angle == 0.0 and sx == 1.0 and sy == 1.0 and tx == 0.0 and ty == 0.0:
        out = Image.new("RGBA", size, (0, 0, 0, 0))
        out.alpha_composite(img, (int(round(ox)), int(round(oy))))
        return out
    local = (m[0], m[1], m[2] - ox, m[3], m[4], m[5] - oy)
    return img.transform(size, Image.AFFINE, local, resample=Image.BICUBIC,
                         fillcolor=(0, 0, 0, 0))


def render_frame(manifest, t, scale, layers=None):
    """t in [0,1) over the loop."""
    w = int(manifest["canvas"][0] * scale)
    h = int(manifest["canvas"][1] * scale)
    canvas = Image.new("RGBA", (w, h), (18, 18, 24, 255))

    tau = t * 2 * math.pi
    breath = math.sin(tau)
    sway = math.sin(tau + 0.6)
    tail = math.sin(tau * 1.4 + 1.1)
    gaze = math.sin(tau * 0.5)

    eyes = {"眼白", "眼瞳", "瞳孔", "高光", "眼眶睫毛", "眉毛", "发箍", "发箍2"}

    for lay in manifest["layers"]:
        if lay["index"] in (0,):
            continue
        img = lay["img"]
        nw = max(1, int(round(img.width * scale)))
        nh = max(1, int(round(img.height * scale)))
        base = img.resize((nw, nh), Image.LANCZOS)
        ox = lay["offset"][0] * scale
        oy = lay["offset"][1] * scale
        name = lay["name"]

        pivot = (ox + nw / 2.0, oy + nh)
        angle, sx, sy, tx, ty = 0.0, 1.0, 1.0, 0.0, 0.0

        if name == "整体":
            pivot = (688 * scale, 1400 * scale)
            sx = 1.0 + 0.008 * breath
            sy = 1.0 + 0.013 * breath
            ty = -1.6 * scale * breath
        elif name == "尾巴":
            pivot = (700 * scale, 800 * scale)
            angle = 3.2 * tail
            tx = 4.0 * scale * tail
        elif name == "后发":
            pivot = (700 * scale, 720 * scale)
            angle = 0.6 * sway
            tx = 2.4 * scale * sway
        elif name in ("侧发", "前发"):
            pivot = (700 * scale, 640 * scale)
            angle = 1.0 * sway
            tx = 1.6 * scale * sway
        elif name in ("发箍", "发箍2"):
            pivot = (700 * scale, 640 * scale)
            angle = 0.9 * sway
        elif name in ("眼白",):
            ty = 0.4 * scale * breath
        elif name in ("眼瞳", "瞳孔", "高光"):
            pivot = (ox + nw / 2.0, oy + nh / 2.0)
            tx = 3.2 * scale * gaze
            ty = -0.8 * scale * breath
        elif name in ("眼眶睫毛",):
            tx = 1.2 * scale * gaze
            ty = -0.8 * scale * breath
        elif name == "面部":
            ty = -0.7 * scale * breath
        elif name == "左手":
            ty = -0.5 * scale * breath

        transformed = warped(base, (w, h), pivot, angle, sx, sy, tx, ty, offset=(ox, oy))
        canvas.alpha_composite(transformed, (0, 0))
    return canvas


def do_still():
    m = load()
    img = composite(m, 1.0)
    out = os.path.join(PREVIEW, "whale_composite.png")
    img.save(out)
    print(out)
    small = composite(m, 0.45)
    small.save(os.path.join(PREVIEW, "whale_composite_small.png"))


def do_anim():
    m = load()
    scale = 0.34
    frames = []
    n = 60
    for i in range(n):
        f = render_frame(m, i / n, scale, None)
        frames.append(f.convert("RGB").resize((int(f.width * 0.9), int(f.height * 0.9)),
                                              Image.LANCZOS))
        if i % 10 == 0:
            print("frame", i)
    out = os.path.join(PREVIEW, "whale_rig.gif")
    frames[0].save(out, save_all=True, append_images=frames[1:], duration=4000 / n,
                   loop=0, optimize=True)
    print(out, os.path.getsize(out) // 1024, "KB")


if __name__ == "__main__":
    mode = sys.argv[1] if len(sys.argv) > 1 else "still"
    if mode == "still":
        do_still()
    else:
        do_anim()
