#!/usr/bin/env python3
"""Regenerate Optimizer/optimizer.ico from the LogoArt mask drawing.

The in-app logo is drawn in code by Optimizer/Theme/LogoArt.cs (original
stylized white mask with red accents on a dark rounded square). This script
replicates that exact geometry/colours with Pillow at 4x supersampling and
packs a multi-size Windows ICO:

  sizes: 16, 20, 24, 32, 40, 48, 64, 128, 256
  <=64 px: classic BMP/DIB entries (BGRA XOR bitmap + 1bpp AND mask)
  128/256 px: PNG-compressed entries (Windows Vista+ ICO form)

Usage:
  python3 scripts/generate-optimizer-ico.py [output.ico]

Default output: Optimizer/optimizer.ico relative to the repo root (the
parent of scripts/). Requires Pillow (pip install pillow). The generated
file is verified by re-parsing its ICONDIR header before writing.
"""
import io
import struct
import sys
from pathlib import Path

from PIL import Image, ImageDraw

SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]
SS = 4  # supersampling factor for antialiasing

BADGE_BG = (24, 24, 32, 255)
RED = (220, 38, 38, 255)
MASK_WHITE = (245, 245, 248, 255)
DARK = (28, 28, 36, 255)
NOSE = (190, 190, 200, 255)


def cubic(p0, p1, p2, p3, steps=48):
    pts = []
    for i in range(steps + 1):
        t = i / steps
        u = 1 - t
        x = u**3 * p0[0] + 3 * u * u * t * p1[0] + 3 * u * t * t * p2[0] + t**3 * p3[0]
        y = u**3 * p0[1] + 3 * u * u * t * p1[1] + 3 * u * t * t * p2[1] + t**3 * p3[1]
        pts.append((x, y))
    return pts


def draw_logo(size):
    """Replicates LogoArt.Create(size) proportions exactly."""
    s = size * SS
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    def pt(x, y):
        return (x * s, y * s)

    # Dark rounded-square badge with red rim.
    d.rounded_rectangle(
        [pt(0.03, 0.03), pt(0.97, 0.97)],
        radius=0.20 * s,
        fill=BADGE_BG,
        outline=RED,
        width=max(1, round(0.022 * s)),
    )
    # White mask outline (four cubic beziers, same control points as LogoArt).
    mask = []
    mask += cubic(pt(0.50, 0.14), pt(0.72, 0.16), pt(0.80, 0.30), pt(0.78, 0.48))
    mask += cubic(pt(0.78, 0.48), pt(0.76, 0.68), pt(0.64, 0.84), pt(0.50, 0.88))
    mask += cubic(pt(0.50, 0.88), pt(0.36, 0.84), pt(0.24, 0.68), pt(0.22, 0.48))
    mask += cubic(pt(0.22, 0.48), pt(0.20, 0.30), pt(0.28, 0.16), pt(0.50, 0.14))
    d.polygon(mask, fill=MASK_WHITE)

    # Eyes.
    for x in (0.32, 0.55):
        d.ellipse([pt(x, 0.40), pt(x + 0.13, 0.455)], fill=DARK)
    red_w = max(1, round(0.030 * s))
    # Brows: GDI+ DrawArc(rect, 200, 140) -> PIL arc angles share the
    # clockwise-from-3-o'clock convention.
    for x in (0.30, 0.53):
        d.arc([pt(x, 0.33), pt(x + 0.17, 0.43)], start=200, end=340,
              fill=RED, width=red_w)
    # Nose.
    d.line([pt(0.50, 0.47), pt(0.47, 0.60)], fill=NOSE,
           width=max(1, round(0.018 * s)))
    # Smile: DrawArc(rect, 15, 150).
    d.arc([pt(0.34, 0.56), pt(0.66, 0.76)], start=15, end=165,
          fill=RED, width=red_w)
    # Cheek marks.
    d.line([pt(0.28, 0.58), pt(0.33, 0.66)], fill=RED, width=red_w)
    d.line([pt(0.72, 0.58), pt(0.67, 0.66)], fill=RED, width=red_w)

    return img.resize((size, size), Image.LANCZOS)


def dib_entry(img):
    """32bpp BMP/DIB ICO entry: BITMAPINFOHEADER + BGRA rows + AND mask."""
    w, h = img.size
    header = struct.pack("<IiiHHIIiiII", 40, w, h * 2, 1, 32, 0, 0, 0, 0, 0, 0)
    px = img.load()
    xor = bytearray()
    for y in range(h - 1, -1, -1):  # bottom-up
        for x in range(w):
            r, g, b, a = px[x, y]
            xor += bytes((b, g, r, a))
    # AND mask: 1bpp, rows padded to 32 bits; 1 = transparent.
    row_bytes = ((w + 31) // 32) * 4
    and_mask = bytearray()
    for y in range(h - 1, -1, -1):
        row = bytearray(row_bytes)
        for x in range(w):
            if px[x, y][3] < 128:
                row[x // 8] |= 0x80 >> (x % 8)
        and_mask += row
    return header + bytes(xor) + bytes(and_mask)


def png_entry(img):
    buf = io.BytesIO()
    img.save(buf, format="PNG")
    return buf.getvalue()


def build_ico():
    entries = []
    for size in SIZES:
        img = draw_logo(size)
        data = png_entry(img) if size >= 128 else dib_entry(img)
        entries.append((size, data))
    out = bytearray()
    out += struct.pack("<HHH", 0, 1, len(entries))  # ICONDIR
    offset = 6 + 16 * len(entries)
    for size, data in entries:
        dim = 0 if size >= 256 else size  # 0 means 256 in ICONDIRENTRY
        out += struct.pack("<BBBBHHII", dim, dim, 0, 0, 1, 32, len(data), offset)
        offset += len(data)
    for _, data in entries:
        out += data
    return bytes(out)


def verify(data):
    reserved, kind, count = struct.unpack_from("<HHH", data, 0)
    assert (reserved, kind) == (0, 1), "bad ICONDIR header"
    assert count == len(SIZES), "entry count mismatch"
    seen = []
    for i in range(count):
        w, h, _colors, _res, planes, bpp, size, offset = struct.unpack_from(
            "<BBBBHHII", data, 6 + 16 * i)
        assert planes == 1 and bpp == 32, "bad planes/bpp"
        assert offset + size <= len(data), "entry overruns file"
        seen.append(256 if w == 0 else w)
        assert w == h
    assert seen == SIZES, f"sizes {seen} != {SIZES}"
    return seen


def main():
    if len(sys.argv) > 1:
        target = Path(sys.argv[1])
    else:
        target = Path(__file__).resolve().parent.parent / "Optimizer" / "optimizer.ico"
    data = build_ico()
    sizes = verify(data)
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_bytes(data)
    print(f"wrote {target} ({len(data)} bytes, sizes {sizes})")


if __name__ == "__main__":
    main()
