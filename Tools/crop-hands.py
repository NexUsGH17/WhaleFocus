"""
把手部区域裁出来放大，供 agent 自检（不依赖 Unity 渲染额外相机）。
用法：python Tools/crop-hands.py [源图] [输出图]
默认：docs/preview/L_focus.png -> docs/preview/L_hands_crop.png
"""
import sys, os
from PIL import Image

src = sys.argv[1] if len(sys.argv) > 1 else r"D:\AI\DSHWS\WhaleFocus\docs\preview\L_focus.png"
dst = sys.argv[2] if len(sys.argv) > 2 else r"D:\AI\DSHWS\WhaleFocus\docs\preview\L_hands_crop.png"

im = Image.open(src)
w, h = im.size
box = (int(w * 0.40), int(h * 0.50), int(w * 0.72), int(h * 0.92))
crop = im.crop(box)
crop = crop.resize((crop.width * 3, crop.height * 3), Image.LANCZOS)
crop.save(dst)
print("HANDS CROP", dst, crop.size)
