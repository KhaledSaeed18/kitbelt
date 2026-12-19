"""Draws the app icon, a belt buckle, in every size Windows asks for.

Needs Pillow. Run it from the repository folder: python design/render-icon.py
"""

from PIL import Image, ImageDraw

SCALE = 4
SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]
ORANGE = (234, 88, 12, 255)
WHITE = (255, 255, 255, 255)


def draw(size):
    big = size * SCALE
    unit = big / 32
    image = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    canvas = ImageDraw.Draw(image)

    def box(left, top, right, bottom, radius, color):
        edges = [left * unit, top * unit, right * unit - 1, bottom * unit - 1]
        canvas.rounded_rectangle(edges, radius * unit, fill=color)

    box(1, 1, 31, 31, 7, ORANGE)
    box(7, 8, 25, 24, 4, WHITE)
    box(10.5, 11.5, 21.5, 20.5, 1.5, ORANGE)
    box(4, 14.5, 18, 17.5, 1.5, WHITE)

    return image.resize((size, size), Image.Resampling.LANCZOS)


images = [draw(size) for size in SIZES]
images[-1].save(
    "src/Kitbelt.App/Assets/Kitbelt.ico",
    sizes=[(size, size) for size in SIZES],
    append_images=images[:-1],
)
