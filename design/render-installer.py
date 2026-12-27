"""Draws the pictures of the installer in every size Windows asks for.

Needs Pillow and the fonts of Windows. Run it from the repository folder: python design/render-installer.py
"""

from PIL import Image, ImageDraw, ImageFont

ORANGE = (234, 88, 12, 255)
DEEP = (190, 62, 6, 255)
WHITE = (255, 255, 255, 255)
SOFT = (255, 237, 222, 255)
SCALE = 4


def buckle(canvas, left, top, size, belt, hole):
    unit = size / 32

    def box(x1, y1, x2, y2, radius, color):
        edges = [left + x1 * unit, top + y1 * unit, left + x2 * unit - 1, top + y2 * unit - 1]
        canvas.rounded_rectangle(edges, radius * unit, fill=color)

    box(7, 8, 25, 24, 4, belt)
    box(10.5, 11.5, 21.5, 20.5, 1.5, hole)
    box(4, 14.5, 18, 17.5, 1.5, belt)


def small(size):
    """The app icon, for the corner of each page, with some room around it."""
    big = size * SCALE
    image = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    canvas = ImageDraw.Draw(image)
    icon, edge = big * 0.76, big * 0.12
    canvas.rounded_rectangle([edge, edge, edge + icon - 1, edge + icon - 1], icon * 7 / 32, fill=ORANGE)
    buckle(canvas, edge, edge, icon, WHITE, ORANGE)
    return image.resize((size, size), Image.Resampling.LANCZOS)


def large(width, height):
    """The panel next to the last page: a belt from edge to edge, with the buckle of the icon."""
    wide, high = width * 2, height * 2
    image = Image.new("RGBA", (wide, high), ORANGE)
    canvas = ImageDraw.Draw(image)

    size = wide * 0.86
    left, top = (wide - size) / 2, high * 0.40 - size / 2
    middle, half = top + size / 2, size * 0.135
    canvas.rectangle([0, middle - half, wide, middle + half], fill=DEEP)
    stitch, gap, thick = wide / 26, wide / 40, max(2, wide / 150)
    for line in (middle - half * 0.78, middle + half * 0.78):
        x = gap / 2
        while x < wide:
            canvas.rounded_rectangle([x, line - thick / 2, x + stitch, line + thick / 2], thick / 2, fill=ORANGE)
            x += stitch + gap
    buckle(canvas, left, top, size, WHITE, DEEP)

    name = ImageFont.truetype("C:/Windows/Fonts/seguisb.ttf", round(wide * 0.15))
    line = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", round(wide * 0.066))
    canvas.text((wide / 2, high * 0.70), "Kitbelt", WHITE, name, anchor="mm")
    canvas.text((wide / 2, high * 0.772), "Every tool within reach.", SOFT, line, anchor="mm")
    return image.resize((width, height), Image.Resampling.LANCZOS).convert("RGB")


for size in (58, 97, 159):
    small(size).save(f"installer/images/corner-{size}.png", optimize=True)

for width, height in ((202, 386), (336, 643), (534, 1022)):
    large(width, height).save(f"installer/images/side-{width}.png", optimize=True)
