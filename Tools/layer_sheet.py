"""Render every extracted layer as a thumbnail contact sheet, for inspection."""
import json
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "Assets", "Art", "Character", "whale_layers")
PREVIEW = os.path.join(ROOT, "docs", "preview")
os.makedirs(PREVIEW, exist_ok=True)

with open(os.path.join(SRC, "layers.json"), encoding="utf-8") as f:
    m = json.load(f)

cell_w, cell_h = 260, 300
cols = 5
layers = m["layers"]
rows = (len(layers) + cols - 1) // cols
sheet = Image.new("RGB", (cell_w * cols, cell_h * rows), (28, 28, 34))
dr = ImageDraw.Draw(sheet)
try:
    font = ImageFont.load_default(size=18)
except Exception:
    font = ImageFont.load_default()

for i, lay in enumerate(layers):
    img = Image.open(os.path.join(SRC, lay["file"])).convert("RGBA")
    box_w, box_h = cell_w - 20, cell_h - 56
    sc = min(box_w / max(img.width, 1), box_h / max(img.height, 1), 1.0)
    th = img.resize((max(1, int(img.width * sc)), max(1, int(img.height * sc))), Image.LANCZOS)
    cx = (i % cols) * cell_w
    cy = (i // cols) * cell_h
    # checkerboard so alpha is visible
    for by in range(0, box_h, 12):
        for bx in range(0, box_w, 12):
            if (bx // 12 + by // 12) % 2 == 0:
                dr.rectangle([cx + 10 + bx, cy + 8 + by, cx + 10 + bx + 11, cy + 8 + by + 11],
                             fill=(70, 70, 80))
    sheet.paste(th, (cx + 10 + (box_w - th.width) // 2, cy + 8 + (box_h - th.height) // 2), th)
    dr.text((cx + 8, cy + cell_h - 44), "%02d %s" % (lay["index"], lay["name"]),
            fill=(235, 235, 245), font=font)
    dr.text((cx + 8, cy + cell_h - 22), "%dx%d @ %d,%d" % (lay["size"][0], lay["size"][1],
                                                          lay["offset"][0], lay["offset"][1]),
            fill=(150, 150, 170), font=font)

out = os.path.join(PREVIEW, "layer_sheet.png")
sheet.save(out)
print(out, sheet.size)
