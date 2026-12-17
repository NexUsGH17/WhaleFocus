"""Minimal PSD header + layer-name reader (no external deps).

Usage: python Tools/psd_inspect.py <file.psd>
"""
import struct
import sys


def read_psd(path):
    with open(path, "rb") as f:
        data = f.read()

    if data[:4] != b"8BPS":
        raise SystemExit("not a PSD: %r" % data[:4])

    ver = struct.unpack(">H", data[4:6])[0]
    # 6..11 reserved, then channels/h/w/depth/mode
    channels, height, width, depth, mode = struct.unpack(">HIIHH", data[12:26])
    color_modes = {0: "Bitmap", 1: "Grayscale", 2: "Indexed", 3: "RGB",
                   4: "CMYK", 7: "Multichannel", 8: "Duotone", 9: "Lab"}
    info = {
        "version": ver,
        "size": (width, height),
        "channels": channels,
        "depth": depth,
        "mode": color_modes.get(mode, mode),
        "bytes": len(data),
    }

    # layer names live in "luni" blocks: tag + len + charcount + UTF-16BE
    names = []
    i = 0
    while True:
        i = data.find(b"luni", i)
        if i < 0:
            break
        try:
            block_len = struct.unpack(">I", data[i + 4:i + 8])[0]
            chars = struct.unpack(">I", data[i + 8:i + 12])[0]
            if 0 < chars < 400:
                raw = data[i + 12:i + 12 + chars * 2]
                if len(raw) == chars * 2:
                    names.append(raw.decode("utf-16-be", "replace"))
        except Exception:
            pass
        i += 4

    # dedupe, keep order
    seen = set()
    ordered = []
    for n in names:
        if n not in seen:
            seen.add(n)
            ordered.append(n)

    return info, ordered


def main():
    if len(sys.argv) < 2:
        raise SystemExit("usage: psd_inspect.py <file.psd>")
    info, names = read_psd(sys.argv[1])
    print("file      :", sys.argv[1])
    print("psd       : v%d  %dx%d  %s  %dbit  %dch  %.1f MB"
          % (info["version"], info["size"][0], info["size"][1], info["mode"],
             info["depth"], info["channels"], info["bytes"] / 1048576))
    print("layers    :", len(names))
    for n in names:
        print("   -", n)


if __name__ == "__main__":
    main()
