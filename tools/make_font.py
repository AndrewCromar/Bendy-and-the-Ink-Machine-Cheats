#!/usr/bin/env python3
"""Bakes a font into Resources/font.bin, the mod's own text font.

The game's build can't load system fonts, and its own fonts draw some letters wrong in our menu, so the mod carries
its letters as plain pictures and draws text itself (see Ui.Label in src/Ui.cs).

Run:  python3 tools/make_font.py [font.ttf]        (needs Pillow; default font is Noto Sans Medium, OFL licence)

File format, all single bytes:
  height of every letter in pixels, first character code, number of characters,
  then one width per character,
  then each character's pixels: width x height bytes, top row first, 0 = empty .. 255 = solid.
"""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

FONT = sys.argv[1] if len(sys.argv) > 1 else "/usr/share/fonts/noto/NotoSans-Medium.ttf"
SIZE = 30                      # drawn large, shown smaller: keeps it smooth when the menu is scaled
FIRST, LAST = 32, 126          # space to ~: plain ASCII

font = ImageFont.truetype(FONT, SIZE)
ascent, descent = font.getmetrics()
height = ascent + descent
widths, pixels = [], bytearray()
for code in range(FIRST, LAST + 1):
    ch = chr(code)
    width = max(1, math.ceil(font.getlength(ch)))
    cell = Image.new("L", (width, height), 0)
    ImageDraw.Draw(cell).text((0, 0), ch, font=font, fill=255)
    widths.append(width)
    pixels += cell.tobytes()

out = Path(__file__).resolve().parent.parent / "Resources" / "font.bin"
out.write_bytes(bytes([height, FIRST, len(widths)]) + bytes(widths) + bytes(pixels))
print(f"{out}: {len(widths)} characters, {height} px high, {out.stat().st_size} bytes")
