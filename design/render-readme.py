"""Puts pictures of the app together for the README.

Needs Pillow. Run it from the repository folder, with the folder that has the pictures:
python design/render-readme.py <folder>
"""

import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

SCALE = 4
ORANGE = (234, 88, 12, 255)
STITCH = (253, 186, 140, 255)
STEEL = (139, 147, 161, 255)
NOTHING = (0, 0, 0, 0)
EDGE = (128, 128, 128, 120)

SOURCE = Path(sys.argv[1])
TARGET = Path("design/readme")


def read(name):
    image = Image.open(SOURCE / f"p-{name}.png").convert("RGBA")

    # Windows counts a border that nobody sees as a part of each window with a frame.
    border = 0 if name.startswith("panel") else 8
    return image.crop((border, 0, image.width - border, image.height - border))


def rounded(image, radius, edge):
    """Round corners as Windows cuts them, with a thin edge."""
    size = (image.width * SCALE, image.height * SCALE)
    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, size[0] - 1, size[1] - 1], radius * SCALE, fill=255)
    line = Image.new("RGBA", size, NOTHING)
    ImageDraw.Draw(line).rounded_rectangle(
        [0, 0, size[0] - 1, size[1] - 1], radius * SCALE, outline=edge, width=SCALE
    )
    result = Image.alpha_composite(image, line.resize(image.size, Image.Resampling.LANCZOS))
    result.putalpha(mask.resize(image.size, Image.Resampling.LANCZOS))
    return result


def place(canvas, image, left, top, shadow):
    """With a soft shadow, a little below."""
    alpha = Image.new("L", canvas.size, 0)
    alpha.paste(image.getchannel("A"), (left, top + 10))
    alpha = alpha.filter(ImageFilter.GaussianBlur(18)).point(lambda value: int(value * shadow))
    dark = Image.new("RGBA", canvas.size, (0, 0, 0, 255))
    dark.putalpha(alpha)
    canvas.alpha_composite(dark)
    canvas.alpha_composite(image, (left, top))


def belt(size, top, height):
    """A belt from one side to the other, with the buckle of the icon."""
    image = Image.new("RGBA", (size[0] * SCALE, size[1] * SCALE), NOTHING)
    canvas = ImageDraw.Draw(image)
    middle = top + (height / 2)

    def box(left, upper, right, lower, radius, color):
        canvas.rounded_rectangle([value * SCALE for value in (left, upper, right, lower)], radius * SCALE, fill=color)

    box(40, top, size[0] - 2, top + height, height / 2, ORANGE)
    box(40, top, size[0] // 2, top + height, 6, ORANGE)

    for left in range(120, size[0] - 60, 20):
        box(left, top + 9, left + 11, top + 12, 1.5, STITCH)
        box(left, top + height - 12, left + 11, top + height - 9, 1.5, STITCH)

    for left in (size[0] - 100, size[0] - 60):
        box(left, middle - 6, left + 12, middle + 6, 6, NOTHING)

    box(8, top - 16, 112, top + height + 16, 24, STEEL)
    box(26, top + 2, 94, top + height - 2, 9, ORANGE)
    box(0, middle - 8, 76, middle + 8, 8, STEEL)

    return image.resize(size, Image.Resampling.LANCZOS)


def hero(mode):
    edge = (255, 255, 255, 46) if mode == "dark" else (0, 0, 0, 40)
    shadow = 0.75 if mode == "dark" else 0.32
    window = rounded(read(f"json-{mode}"), 8, edge)
    search = rounded(read(f"panel-{mode}"), 8, edge)
    canvas = Image.new("RGBA", (1280, 784), NOTHING)
    canvas.alpha_composite(belt(canvas.size, 292, 92))
    place(canvas, window, 142, 24, shadow)
    place(canvas, search, 52, 440, shadow)
    canvas.save(TARGET / f"hero-{mode}.png", optimize=True)


def themes():
    """The same page in light and in dark, cut along a slanted line."""
    light, dark = read("look-light"), read("look-dark")
    size = (light.width * SCALE, light.height * SCALE)
    mask = Image.new("L", size, 0)
    middle, slant = size[0] // 2, size[1] // 6
    ImageDraw.Draw(mask).polygon([(0, 0), (middle + slant, 0), (middle - slant, size[1]), (0, size[1])], fill=255)
    return Image.composite(light, dark, mask.resize(light.size, Image.Resampling.LANCZOS))


TARGET.mkdir(exist_ok=True)

for mode in ("light", "dark"):
    hero(mode)

# Only the part that matters, because GitHub shows them small.
PARTS = {
    "search": (190, 46, 830, 458),
    "regex": (270, 64, 1010, 540),
    "ports": (270, 64, 1010, 540),
    "compare": (270, 64, 1010, 656),
}

for name, part in PARTS.items():
    rounded(read(name).crop(part), 8, EDGE).save(TARGET / f"{name}.png", optimize=True)

rounded(themes().crop((258, 50, 998, 526)), 8, EDGE).save(TARGET / "themes.png", optimize=True)

icon = Image.open("src/Kitbelt.App/Assets/Kitbelt.ico")
icon.size = (256, 256)
icon.convert("RGBA").save(TARGET / "icon.png", optimize=True)
