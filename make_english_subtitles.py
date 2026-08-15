from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


WIDTH, HEIGHT = 1080, 1920
FONT_PATH = "/System/Library/Fonts/Supplemental/Arial Black.ttf"
OUT_DIR = Path("subtitle_assets")
OUT_DIR.mkdir(exist_ok=True)


def make_card(filename, lines, sizes, colors, center_y=1430):
    image = Image.new("RGBA", (WIDTH, HEIGHT), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    fonts = [ImageFont.truetype(FONT_PATH, size) for size in sizes]
    spacing = 18
    boxes = [draw.textbbox((0, 0), line, font=font, stroke_width=0) for line, font in zip(lines, fonts)]
    heights = [box[3] - box[1] for box in boxes]
    total_height = sum(heights) + spacing * (len(lines) - 1)
    y = center_y - total_height / 2

    for line, font, color, box, line_height in zip(lines, fonts, colors, boxes, heights):
        line_width = box[2] - box[0]
        x = (WIDTH - line_width) / 2
        draw.text(
            (x, y),
            line,
            font=font,
            fill=color,
            stroke_width=12,
            stroke_fill=(0, 0, 0, 245),
        )
        y += line_height + spacing

    image.save(OUT_DIR / filename)


make_card(
    "subtitle_00.png",
    ["POV:", "WHEN AN UNEMPLOYED", "PROGRAMMER DECIDES TO", "BECOME A RAPPER."],
    [92, 70, 62, 72],
    [
        (255, 220, 35, 255),
        (255, 255, 255, 255),
        (255, 255, 255, 255),
        (255, 255, 255, 255),
    ],
    center_y=380,
)

make_card(
    "subtitle_01.png",
    ["AS A HIP-HOP FAN,"],
    [78],
    [(255, 255, 255, 255)],
)

make_card(
    "subtitle_02.png",
    ["I'VE ALWAYS DREAMED OF", "BECOMING A RAPPER."],
    [64, 76],
    [(255, 255, 255, 255), (255, 220, 35, 255)],
)

make_card(
    "subtitle_03.png",
    ["SO I MADE THAT DREAM", "COME TRUE IN MY GAME."],
    [68, 72],
    [(255, 255, 255, 255), (255, 220, 35, 255)],
)
