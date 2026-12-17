"""Run with Python and Pillow to regenerate the StationRefund icon."""
from math import cos, sin, radians
from pathlib import Path

from PIL import Image, ImageDraw

scale = 4
image = Image.new("RGB", (256 * scale,) * 2, "#101c28")
draw = ImageDraw.Draw(image)


def polygon(points, color):
    draw.polygon([(round(x * scale), round(y * scale)) for x, y in points], color)


def arc(radius, start, end):
    return [(128 + radius * cos(radians(a)), 143 + radius * sin(radians(a)))
            for a in range(start, end + 1)]


def block(x, y, w, h, color):
    draw.rounded_rectangle(tuple(v * scale for v in (x, y, x + w, y + h)), 4 * scale, color)


# Stone arch and firebox
block(7, 7, 242, 242, "#44626a")
block(11, 11, 234, 234, "#142832")
polygon(arc(88, 180, 360) + [(216, 204), (40, 204)], "#281720")
for i in range(9):
    a = 181 + i * 20
    polygon(arc(94, a, a + 18) + arc(63, a, a + 18)[::-1],
            ("#ac8371", "#d8a679", "#bd8870")[i % 3])
    polygon(arc(94, a, a + 18) + arc(89, a, a + 18)[::-1], "#ffcf91")
for x in (34, 191):
    block(x, 145, 31, 25, "#a97765")
    block(x, 174, 31, 24, "#86595a")
block(25, 202, 206, 20, "#885454")
block(25, 202, 206, 6, "#e49867")
polygon([(99, 196), (82, 174), (87, 144), (103, 155), (127, 98),
         (148, 134), (153, 155), (171, 135), (174, 171), (157, 196)], "#fa5728")
polygon([(114, 196), (101, 175), (118, 153), (120, 164), (136, 134),
         (154, 175), (144, 196)], "#ffce44")
polygon([(122, 196), (130, 172), (139, 196)], "#fff5ae")

# Return arrow with a dark edge over the masonry
for pad, color in ((5, "#101c28"), (0, "#65f5ce")):
    polygon([(57 - pad, 56), (113 + pad, 17 - pad), (113 + pad, 42 - pad),
             (168, 42 - pad), (195, 49 - pad), (217 + pad, 67),
             (229 + pad, 93), (228 + pad, 117), (215 + pad, 139 + pad),
             (195, 151 + pad), (205 - pad, 123), (204 - pad, 100),
             (191, 81 + pad), (167, 71 + pad), (113 + pad, 71 + pad),
             (113 + pad, 96 + pad)], color)

output = Path(__file__).resolve().parents[2] / "package" / "icon.png"
image.resize((256, 256), Image.Resampling.LANCZOS).save(output, optimize=True)
