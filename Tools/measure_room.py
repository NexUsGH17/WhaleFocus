"""Measure the reference room image: where the strong horizontal / vertical lines are.

Those lines are the desk edge, the window frame, the shelf boards, the wall corner.
They are what lets us put a camera and a box room behind the picture instead of
guessing.

Usage: python Tools/measure_room.py <image>
"""
import sys

import numpy as np
from PIL import Image


def profiles(path):
    im = Image.open(path).convert("L")
    a = np.asarray(im, np.float32)
    # smooth a little so texture does not dominate
    k = np.ones(3, np.float32) / 3.0
    a = np.apply_along_axis(lambda r: np.convolve(r, k, mode="same"), 1, a)
    a = np.apply_along_axis(lambda c: np.convolve(c, k, mode="same"), 0, a)

    gy = np.abs(np.diff(a, axis=0))          # horizontal edges -> rows
    gx = np.abs(np.diff(a, axis=1))          # vertical edges -> cols
    row = gy.mean(axis=1)
    col = gx.mean(axis=0)
    return a.shape, row, col


def peaks(sig, n=14, min_gap=8, ignore_frac=0.02):
    idx = []
    s = sig.copy()
    cut = np.percentile(s, 99.0)
    for _ in range(n):
        i = int(np.argmax(s))
        if s[i] <= 0:
            break
        idx.append((i, float(s[i])))
        lo = max(0, i - min_gap)
        hi = min(len(s), i + min_gap + 1)
        s[lo:hi] = 0
    idx.sort()
    return idx, cut


def main():
    if len(sys.argv) < 2:
        raise SystemExit("usage: measure_room.py <image>")
    path = sys.argv[1]
    shape, row, col = profiles(path)
    im = Image.open(path)
    w, h = im.size
    print("image %dx%d" % (w, h))

    rp, rcut = peaks(row)
    cp, ccut = peaks(col)

    print("\n-- horizontal lines (y, strength) --")
    for i, v in rp:
        print("  y=%4d  (%.1f%% of height)  %.2f" % (i, i / h * 100, v))

    print("\n-- vertical lines (x, strength) --")
    for i, v in cp:
        print("  x=%4d  (%.1f%% of width )  %.2f" % (i, i / w * 100, v))

    print("\nmedian row energy %.2f, col energy %.2f" % (float(np.median(row)), float(np.median(col))))


if __name__ == "__main__":
    main()
