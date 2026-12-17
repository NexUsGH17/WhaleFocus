"""Cut white backgrounds out of the 8 character sheets, drop the stray ground
shadow ellipses, normalise height, and build a contact sheet for verification.

Run:  python Tools/prep_characters.py
"""
import os
import sys
import glob
from collections import deque

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RAW = os.path.join(ROOT, "Assets", "Art", "Character", "_raw")
OUT = os.path.join(ROOT, "Assets", "Art", "Character")
PREVIEW = os.path.join(ROOT, "docs", "preview")
os.makedirs(OUT, exist_ok=True)
os.makedirs(PREVIEW, exist_ok=True)

MAGIC = (255, 0, 254)
TARGET_H = 1600
THRESH = 26


def real_alpha(im):
    if im.mode not in ("RGBA", "LA"):
        return False
    a = np.asarray(im.getchannel("A"))
    return (a < 250).mean() > 0.02


def cut_white(im):
    rgb = im.convert("RGB")
    w, h = rgb.size
    padded = Image.new("RGB", (w + 2, h + 2), (255, 255, 255))
    padded.paste(rgb, (1, 1))

    fill = ImageDraw.floodfill
    seeds = [(x, 0) for x in range(0, w + 2, 16)] + [(x, h + 1) for x in range(0, w + 2, 16)]
    seeds += [(0, y) for y in range(0, h + 2, 16)] + [(w + 1, y) for y in range(0, h + 2, 16)]
    for sx, sy in seeds:
        if padded.getpixel((sx, sy)) != MAGIC:
            fill(padded, (sx, sy), MAGIC, thresh=THRESH)

    arr = np.asarray(padded)[1:h + 1, 1:w + 1].astype(np.uint8)
    bg = (arr[:, :, 0] == 255) & (arr[:, :, 1] == 0) & (arr[:, :, 2] == 254)

    alpha = np.where(bg, 0, 255).astype(np.uint8)

    # feather the boundary: a 1px white halo reads as a rim on a dark scene
    m = Image.fromarray((bg * 255).astype(np.uint8))
    dilated = np.asarray(m.filter(ImageFilter.MaxFilter(5))) > 0
    eroded = np.asarray(m.filter(ImageFilter.MinFilter(5))) > 0
    band = dilated & (~eroded)
    lum = arr.mean(axis=2)
    soft = np.clip(255 - lum * 0.85, 0, 255).astype(np.uint8)
    alpha = np.where(band, np.minimum(alpha, soft), alpha)

    out = np.dstack([arr, alpha])
    return Image.fromarray(out, "RGBA")


def strip_ground_shadow(rgba, ds=4, iters=600):
    """Eat the baked-in ground shadow by growing the background into it.

    The source sheets carry a soft grey ellipse under the feet. It is not pure
    white so the flood fill keeps it, and it shows up as a white blob on a dark
    scene. It is however smooth and low saturation, unlike the line art, so we
    let the transparent region creep into "smooth + pale" pixels only. The dark
    outline around every garment stops the creep, so dresses are not eaten.
    """
    arr = np.asarray(rgba)
    alpha = arr[:, :, 3].copy()
    rgb = arr[:, :, :3].astype(np.float32)
    h, w = alpha.shape

    lum = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    mx = rgb.max(axis=2)
    mn = rgb.min(axis=2)
    sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1.0), 0.0)

    gx = np.zeros_like(lum)
    gx[:, 1:] = np.abs(lum[:, 1:] - lum[:, :-1])
    gy = np.zeros_like(lum)
    gy[1:, :] = np.abs(lum[1:, :] - lum[:-1, :])
    grad = gx + gy

    pale = (lum > 168) & (sat < 0.16) & (grad < 26)

    gh, gw = h // ds, w // ds
    bgs = (alpha[:gh * ds, :gw * ds] < 32).reshape(gh, ds, gw, ds).min(axis=(1, 3))
    ps = pale[:gh * ds, :gw * ds].reshape(gh, ds, gw, ds).max(axis=(1, 3))
    gs = grad[:gh * ds, :gw * ds].reshape(gh, ds, gw, ds).max(axis=(1, 3))
    ps = ps & (gs < 30)

    start = int(bgs.sum())
    for _ in range(iters):
        d = np.zeros_like(bgs)
        d[1:, :] |= bgs[:-1, :]
        d[:-1, :] |= bgs[1:, :]
        d[:, 1:] |= bgs[:, :-1]
        d[:, :-1] |= bgs[:, 1:]
        nb = bgs | (d & ps)
        if (nb == bgs).all():
            break
        bgs = nb
    grown = int(bgs.sum()) - start

    up = np.zeros((h, w), bool)
    rep = np.repeat(np.repeat(bgs, ds, axis=0), ds, axis=1)
    up[:rep.shape[0], :rep.shape[1]] = rep

    kill = up & pale
    alpha[kill] = 0
    return Image.fromarray(np.dstack([arr[:, :, :3], alpha]), "RGBA"), grown


def main():
    files = sorted(glob.glob(os.path.join(RAW, "*")))
    if not files:
        print("no input files")
        return 1

    rows = []
    for path in files:
        name = os.path.splitext(os.path.basename(path))[0]
        im = Image.open(path)
        info = {"name": name, "src_mode": im.mode, "src_size": im.size}

        if real_alpha(im.convert("RGBA")):
            rgba = im.convert("RGBA")
            src = "existing"
        else:
            rgba = cut_white(im)
            src = "removed"

        rgba, ndrop = strip_ground_shadow(rgba)
        bbox = rgba.getbbox()
        if bbox:
            rgba = rgba.crop(bbox)

        w, h = rgba.size
        a = np.asarray(rgba.getchannel("A"))
        info.update({
            "alpha": src + ("/shadow-cut%d" % ndrop if ndrop else ""),
            "out_size": (w, h),
            "opaque_pct": round(float((a > 200).mean() * 100), 1),
        })
        rows.append((name, rgba, info))

        rgba.save(os.path.join(OUT, name + ".png"))
        if h != TARGET_H:
            nw = max(1, int(round(w * TARGET_H / h)))
            rgba.resize((nw, TARGET_H), Image.LANCZOS).save(
                os.path.join(OUT, name + "_h%d.png" % TARGET_H))

        print("{name:14s} {src_mode:5s} {src_size!s:14s} -> {out_size!s:14s} "
              "opaque={opaque_pct:5.1f}%  {alpha}".format(**info))

    cell_w, cell_h = 300, 460
    cols = 4
    lines = (len(rows) + cols - 1) // cols
    sheet = Image.new("RGB", (cell_w * cols, cell_h * lines), (22, 22, 28))
    dr = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.load_default(size=20)
    except Exception:
        font = ImageFont.load_default()

    for i, (name, rgba, info) in enumerate(rows):
        cx = (i % cols) * cell_w
        cy = (i // cols) * cell_h
        th = cell_h - 60
        tw = max(1, int(rgba.width * th / rgba.height))
        thumb = rgba.resize((tw, th), Image.LANCZOS)
        sheet.paste(thumb, (cx + (cell_w - tw) // 2, cy + 10), thumb)
        dr.text((cx + 10, cy + cell_h - 44), name, fill=(230, 230, 240), font=font)
        dr.text((cx + 10, cy + cell_h - 22), "%dx%d" % info["out_size"],
                fill=(140, 140, 160), font=font)

    out_path = os.path.join(PREVIEW, "contact_sheet.png")
    sheet.save(out_path)
    print("\ncontact sheet:", out_path)
    return 0


if __name__ == "__main__":
    sys.exit(main())
