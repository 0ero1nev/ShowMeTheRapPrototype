from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


WIDTH = 1920
HEIGHT = 1080
FONT_PATH = "/System/Library/Fonts/Supplemental/Arial Bold.ttf"
OUT_DIR = Path(__file__).resolve().parents[1] / "caption_cards"

CAPTIONS = [
    ("As the only rapper signed to a label\non the verge of bankruptcy,", "white", "top"),
    ("every day is a fight for survival.", "white", "top"),
    ("I use my impeccable taste in music...", "white", "top"),
    ("This beat...", "white", "top"),
    ("Perfect.", "cyan", "top"),
    ("Then I hit the store", "white", "bottom"),
    ("and dig for a few hidden gems.", "white", "bottom"),
    ("Writing bars?", "white", "bottom"),
    ("Recording vocals?", "white", "bottom"),
    ("Child's play.", "pink", "bottom"),
    ("Now comes the most important step.", "white", "top"),
    ("Dun, dun, duuun...", "pink", "top"),
    ("A masterpiece greater than\nTo Pimp a Butterfly is born.", "cyan", "top"),
    ("Time to upload it to SoundRain.", "white", "top"),
    ("Looks like my art is still\nway ahead of its time.", "pink", "bottom"),
    ("But that's okay.", "white", "top"),
    ("I've still got plenty of ways\nto prove myself.", "white", "top"),
    ("Underground shows.", "pink", "top"),
    ("Radio invitations.", "cyan", "top"),
    ("And if I keep grinding...", "white", "top"),
    ("I might finally be able to afford\na second microphone.", "pink", "top"),
]


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    font = ImageFont.truetype(FONT_PATH, 62)

    for index, (caption, color_name, position) in enumerate(CAPTIONS, start=1):
        image = Image.new("RGBA", (WIDTH, HEIGHT), (0, 0, 0, 0))
        draw = ImageDraw.Draw(image)
        fill = {
            "white": (248, 248, 252, 255),
            "cyan": (61, 241, 232, 255),
            "pink": (255, 64, 171, 255),
        }[color_name]

        bbox = draw.multiline_textbbox(
            (0, 0), caption, font=font, spacing=12, align="center", stroke_width=2
        )
        text_width = bbox[2] - bbox[0]
        text_height = bbox[3] - bbox[1]
        pad_x = 46
        pad_y = 24
        box_width = text_width + pad_x * 2
        box_height = text_height + pad_y * 2
        left = (WIDTH - box_width) // 2
        top = 92 if position == "top" else HEIGHT - 116 - box_height
        right = left + box_width
        bottom = top + box_height

        draw.rounded_rectangle(
            (left + 5, top + 7, right + 5, bottom + 7),
            radius=18,
            fill=(0, 0, 0, 105),
        )
        draw.rounded_rectangle(
            (left, top, right, bottom),
            radius=18,
            fill=(5, 7, 13, 205),
            outline=(61, 241, 232, 150),
            width=2,
        )
        draw.rounded_rectangle(
            (left, top, left + 9, bottom),
            radius=4,
            fill=(255, 64, 171, 255),
        )

        text_x = WIDTH // 2
        text_y = top + pad_y - bbox[1]
        draw.multiline_text(
            (text_x, text_y),
            caption,
            font=font,
            fill=fill,
            anchor="ma",
            spacing=12,
            align="center",
            stroke_width=2,
            stroke_fill=(0, 0, 0, 230),
        )
        image.save(OUT_DIR / f"caption_{index:02d}.png")


if __name__ == "__main__":
    main()
