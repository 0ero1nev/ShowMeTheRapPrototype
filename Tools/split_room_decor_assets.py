#!/usr/bin/env python3
"""Split the supplied transparent decor sheet into individual lossless PNGs."""

from __future__ import annotations

import csv
import shutil
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont


# Coordinates are intentionally generous. Each crop is subsequently trimmed using
# the source alpha channel, so the original anti-aliased edges remain untouched.
ASSETS = [
    # Large posters: top row
    ("posters", "poster-01-rap-or-die", (12, 8, 260, 330)),
    ("posters", "poster-02-same-shit-different-day", (252, 10, 475, 330)),
    ("posters", "poster-03-you-will-be-okay", (472, 32, 678, 330)),
    ("posters", "poster-04-bad-ideas-good-music", (676, 32, 873, 327)),
    ("posters", "poster-05-i-just-want-to-make-music", (872, 32, 1080, 330)),
    ("posters", "poster-06-underground", (1082, 12, 1324, 340)),
    ("posters", "poster-07-music-to-live", (1318, 18, 1524, 330)),
    # Large posters: second row
    ("posters", "poster-08-good-beats-bad-days", (16, 320, 252, 635)),
    ("posters", "poster-09-real-recognize-real", (242, 324, 475, 635)),
    ("posters", "poster-10-its-not-over-yet", (470, 326, 682, 628)),
    ("posters", "poster-11-music-saves-me", (684, 330, 902, 635)),
    ("posters", "poster-12-place-somewhere", (894, 328, 1104, 625)),
    ("posters", "poster-13-just-one-more-track", (1096, 328, 1308, 620)),
    ("posters", "poster-14-pink-bunny", (1305, 322, 1514, 618)),
    # Polaroids
    ("polaroids", "polaroid-01-cat", (30, 620, 156, 782)),
    ("polaroids", "polaroid-02-city", (146, 622, 281, 786)),
    ("polaroids", "polaroid-03-anime-girl", (276, 622, 410, 788)),
    ("polaroids", "polaroid-04-portrait", (410, 620, 560, 786)),
    ("polaroids", "polaroid-05-night-street", (554, 620, 680, 787)),
    ("polaroids", "polaroid-06-cat", (670, 620, 810, 790)),
    # Paper notes
    ("notes", "note-01-dont-quit", (808, 612, 948, 782)),
    ("notes", "note-02-smiley", (940, 630, 1038, 778)),
    ("notes", "note-03-better-beats-better-me", (1028, 622, 1158, 778)),
    ("notes", "note-04-ideas-checklist", (1142, 604, 1286, 784)),
    ("notes", "note-05-doodle", (1266, 620, 1378, 780)),
    ("notes", "note-06-same-shit-different-day", (1372, 612, 1536, 782)),
    # Stickers: upper sticker row
    ("stickers", "sticker-01-dripping-smiley", (20, 772, 136, 906)),
    ("stickers", "sticker-02-rap", (124, 768, 252, 904)),
    ("stickers", "sticker-03-crown", (260, 770, 400, 900)),
    ("stickers", "sticker-04-anarchy", (380, 766, 510, 904)),
    ("stickers", "sticker-05-cat-face", (506, 770, 654, 906)),
    ("stickers", "sticker-06-blue-graffiti", (636, 772, 808, 894)),
    ("stickers", "sticker-07-dripping-heart", (810, 764, 942, 914)),
    ("stickers", "sticker-08-underground", (916, 770, 1126, 902)),
    ("stickers", "sticker-09-sparkle", (1106, 764, 1220, 902)),
    ("stickers", "sticker-10-cassette", (1204, 764, 1392, 904)),
    ("stickers", "sticker-11-still-here", (1372, 818, 1536, 982)),
    # Stickers: lower sticker row
    ("stickers", "sticker-12-parental-advisory", (18, 896, 164, 1024)),
    ("stickers", "sticker-13-globe", (154, 896, 284, 1024)),
    ("stickers", "sticker-14-alien", (266, 898, 396, 1024)),
    ("stickers", "sticker-15-make-music-not-friends", (372, 880, 522, 1024)),
    ("stickers", "sticker-16-butterfly", (500, 890, 666, 1024)),
    ("stickers", "sticker-17-no-sleep", (644, 874, 810, 1024)),
    ("stickers", "sticker-18-dog", (792, 880, 950, 1024)),
    ("stickers", "sticker-19-underground-cn", (950, 886, 1082, 1024)),
    ("stickers", "sticker-20-404", (1082, 896, 1198, 1024)),
    ("stickers", "sticker-21-rose", (1198, 886, 1301, 1024)),
    ("stickers", "sticker-22-rose", (1301, 886, 1384, 1024)),
]


def alpha_trim(image: Image.Image, pad: int = 4) -> Image.Image:
    alpha = np.asarray(image.getchannel("A"))
    ys, xs = np.nonzero(alpha)
    if not len(xs):
        raise ValueError("Crop contains no visible pixels")
    left = max(0, int(xs.min()) - pad)
    top = max(0, int(ys.min()) - pad)
    right = min(image.width, int(xs.max()) + 1 + pad)
    bottom = min(image.height, int(ys.max()) + 1 + pad)
    return image.crop((left, top, right, bottom))


def checkerboard(width: int, height: int, cell: int = 12) -> Image.Image:
    y, x = np.indices((height, width))
    pattern = ((x // cell + y // cell) % 2).astype(np.uint8)
    values = np.where(pattern[..., None] == 0, 40, 57).astype(np.uint8)
    rgb = np.repeat(values, 3, axis=2)
    return Image.fromarray(rgb, "RGB").convert("RGBA")


def make_contact_sheet(records: list[dict[str, object]], destination: Path) -> None:
    cell_w, cell_h, cols = 260, 230, 6
    rows = (len(records) + cols - 1) // cols
    canvas = Image.new("RGB", (cols * cell_w, rows * cell_h), "#121212")
    draw = ImageDraw.Draw(canvas)
    font = ImageFont.load_default(size=14)
    for index, record in enumerate(records):
        x0 = (index % cols) * cell_w
        y0 = (index // cols) * cell_h
        tile = checkerboard(cell_w - 16, cell_h - 42)
        asset = Image.open(record["path"]).convert("RGBA")
        asset.thumbnail((cell_w - 28, cell_h - 54), Image.Resampling.LANCZOS)
        px = (tile.width - asset.width) // 2
        py = (tile.height - asset.height) // 2
        tile.alpha_composite(asset, (px, py))
        canvas.paste(tile.convert("RGB"), (x0 + 8, y0 + 8))
        label = f"{index + 1:02d}  {record['name']}"
        if len(label) > 31:
            label = label[:30] + "…"
        draw.text((x0 + 8, y0 + cell_h - 28), label, fill="#f4f4f4", font=font)
    canvas.save(destination, quality=95)


def main() -> None:
    if len(sys.argv) != 3:
        raise SystemExit("usage: split_room_decor_assets.py SOURCE.png OUTPUT_DIR")
    source_path = Path(sys.argv[1]).resolve()
    output_dir = Path(sys.argv[2]).resolve()
    source = Image.open(source_path).convert("RGBA")
    if source.size != (1536, 1024):
        raise SystemExit(f"expected 1536x1024 source; got {source.width}x{source.height}")

    output_dir.mkdir(parents=True, exist_ok=False)
    shutil.copy2(source_path, output_dir / "source-sheet.png")
    records: list[dict[str, object]] = []
    for category, name, box in ASSETS:
        category_dir = output_dir / category
        category_dir.mkdir(exist_ok=True)
        crop = alpha_trim(source.crop(box))
        destination = category_dir / f"{name}.png"
        crop.save(destination, optimize=True)
        records.append(
            {
                "category": category,
                "name": name,
                "width": crop.width,
                "height": crop.height,
                "path": destination,
                "relative_path": destination.relative_to(output_dir),
            }
        )

    with (output_dir / "manifest.csv").open("w", newline="", encoding="utf-8") as handle:
        writer = csv.DictWriter(
            handle, fieldnames=["category", "name", "width", "height", "relative_path"]
        )
        writer.writeheader()
        for record in records:
            writer.writerow({key: record[key] for key in writer.fieldnames})

    make_contact_sheet(records, output_dir / "preview-numbered.jpg")
    print(f"Created {len(records)} transparent PNG assets in {output_dir}")


if __name__ == "__main__":
    main()
