#!/usr/bin/env python3
"""Build the editable Pixelorama/OpenRaster recording-desk redraw package."""

from __future__ import annotations

import argparse
import colorsys
import shutil
import xml.etree.ElementTree as ET
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZIP_STORED, ZipFile

from PIL import Image, ImageChops, ImageDraw


CANVAS_SIZE = (558, 305)
PALETTE_SIZE = 48
ACCENT_COLORS = [
    (25, 180, 220),
    (15, 110, 145),
    (225, 40, 115),
    (160, 20, 80),
    (155, 220, 35),
    (85, 140, 20),
    (238, 145, 25),
    (205, 100, 115),
]


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--generated", required=True, type=Path)
    parser.add_argument("--reference", required=True, type=Path)
    parser.add_argument("--out-dir", required=True, type=Path)
    return parser.parse_args()


def resize_and_quantize(source: Image.Image) -> Image.Image:
    resized = source.convert("RGB").resize(CANVAS_SIZE, Image.Resampling.LANCZOS)
    base_color_count = PALETTE_SIZE - len(ACCENT_COLORS)
    base = resized.quantize(
        colors=base_color_count,
        method=Image.Quantize.MEDIANCUT,
        dither=Image.Dither.NONE,
    )
    palette_values = base.getpalette()[: base_color_count * 3]
    palette_values.extend(channel for color in ACCENT_COLORS for channel in color)
    palette_values.extend([0] * (768 - len(palette_values)))
    palette = Image.new("P", (1, 1))
    palette.putpalette(palette_values)
    return resized.quantize(palette=palette, dither=Image.Dither.NONE).convert("RGBA")


def make_masks() -> list[tuple[str, Image.Image]]:
    masks: list[tuple[str, Image.Image]] = []

    def rect(name: str, box: tuple[int, int, int, int]) -> None:
        mask = Image.new("L", CANVAS_SIZE, 0)
        ImageDraw.Draw(mask).rectangle(box, fill=255)
        masks.append((name, mask))

    def polygon(name: str, points: list[tuple[int, int]]) -> None:
        mask = Image.new("L", CANVAS_SIZE, 0)
        ImageDraw.Draw(mask).polygon(points, fill=255)
        masks.append((name, mask))

    # Priority is top-to-bottom. Overlap is assigned to the first matching layer.
    rect("Notebook and Pen", (452, 176, 557, 269))
    rect("Microphone", (0, 68, 67, 219))
    rect("Right Speaker and Cables", (478, 62, 557, 211))
    rect("Wall Devices", (452, 18, 545, 82))
    polygon("Lamp and Web", [(55, 0), (126, 0), (145, 67), (48, 67)])
    polygon("Upper Console", [(72, 54), (463, 54), (491, 158), (59, 158)])
    polygon("Fader Bank", [(16, 155), (491, 155), (545, 289), (4, 289)])
    return masks


def partition_layers(final_image: Image.Image) -> list[tuple[str, Image.Image]]:
    remaining = Image.new("L", CANVAS_SIZE, 255)
    layers: list[tuple[str, Image.Image]] = []
    for name, mask in make_masks():
        effective = Image.composite(mask, Image.new("L", CANVAS_SIZE, 0), remaining)
        layer = Image.new("RGBA", CANVAS_SIZE, (0, 0, 0, 0))
        layer.paste(final_image, (0, 0), effective)
        layers.append((name, layer))
        remaining = ImageChops.subtract(remaining, effective)

    background = Image.new("RGBA", CANVAS_SIZE, (0, 0, 0, 0))
    background.paste(final_image, (0, 0), remaining)
    layers.append(("Background and Chassis", background))
    return layers


def compose(layers: list[tuple[str, Image.Image]]) -> Image.Image:
    merged = Image.new("RGBA", CANVAS_SIZE, (0, 0, 0, 0))
    for _, layer in reversed(layers):
        merged.alpha_composite(layer)
    return merged


def write_palette(image: Image.Image, path: Path) -> None:
    colors = image.convert("RGB").getcolors(maxcolors=CANVAS_SIZE[0] * CANVAS_SIZE[1])
    assert colors is not None

    def sort_key(item: tuple[int, tuple[int, int, int]]) -> tuple[float, float, float]:
        _, (red, green, blue) = item
        hue, saturation, value = colorsys.rgb_to_hsv(red / 255, green / 255, blue / 255)
        return value, saturation, hue

    lines = ["GIMP Palette", "Name: Recording Desk 48", "Columns: 8", "#"]
    for _, (red, green, blue) in sorted(colors, key=sort_key):
        lines.append(f"{red:3d} {green:3d} {blue:3d}\t#{red:02X}{green:02X}{blue:02X}")
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def write_openraster(
    output_path: Path,
    layers: list[tuple[str, Image.Image]],
    reference: Image.Image,
    merged: Image.Image,
    staging: Path,
) -> None:
    data_dir = staging / "data"
    thumbs_dir = staging / "Thumbnails"
    data_dir.mkdir(parents=True, exist_ok=True)
    thumbs_dir.mkdir(parents=True, exist_ok=True)

    root = ET.Element(
        "image",
        {
            "version": "0.0.1",
            "w": str(CANVAS_SIZE[0]),
            "h": str(CANVAS_SIZE[1]),
            "name": "Recording Desk Redraw",
        },
    )
    stack = ET.SubElement(root, "stack", {"name": "Recording Desk Redraw"})

    for index, (name, layer) in enumerate(layers):
        filename = f"data/layer{index:02d}.png"
        layer.save(staging / filename)
        ET.SubElement(
            stack,
            "layer",
            {
                "name": name,
                "src": filename,
                "visibility": "visible",
                "opacity": "1.0",
                "composite-op": "svg:src-over",
            },
        )

    reference_name = f"data/layer{len(layers):02d}.png"
    reference.save(staging / reference_name)
    ET.SubElement(
        stack,
        "layer",
        {
            "name": "REFERENCE - Original (hidden)",
            "src": reference_name,
            "visibility": "hidden",
            "opacity": "0.35",
            "composite-op": "svg:src-over",
        },
    )

    ET.ElementTree(root).write(staging / "stack.xml", encoding="utf-8", xml_declaration=True)
    merged.save(staging / "mergedimage.png")
    thumbnail = merged.convert("RGB")
    thumbnail.thumbnail((256, 256), Image.Resampling.NEAREST)
    thumbnail.save(thumbs_dir / "thumbnail.png")

    with ZipFile(output_path, "w") as archive:
        archive.writestr("mimetype", "image/openraster", compress_type=ZIP_STORED)
        for relative in ["stack.xml", "mergedimage.png", "Thumbnails/thumbnail.png"]:
            archive.write(staging / relative, relative, compress_type=ZIP_DEFLATED)
        for layer_path in sorted(data_dir.glob("*.png")):
            archive.write(layer_path, f"data/{layer_path.name}", compress_type=ZIP_DEFLATED)


def main() -> None:
    args = parse_args()
    args.out_dir.mkdir(parents=True, exist_ok=True)
    staging = args.out_dir / ".ora-staging"
    if staging.exists():
        shutil.rmtree(staging)
    staging.mkdir()

    generated = Image.open(args.generated)
    final_image = resize_and_quantize(generated)
    reference = Image.open(args.reference).convert("RGB").resize(CANVAS_SIZE, Image.Resampling.LANCZOS).convert("RGBA")
    layers = partition_layers(final_image)
    merged = compose(layers)
    if merged.tobytes() != final_image.tobytes():
        raise RuntimeError("Layer partition did not reconstruct the final image exactly")

    shutil.copy2(args.generated, args.out_dir / "recording_desk_imagegen_source.png")
    shutil.copy2(args.reference, args.out_dir / "recording_desk_reference_original.png")
    final_image.save(args.out_dir / "recording_desk_redraw_558x305.png")
    final_image.resize((2232, 1220), Image.Resampling.NEAREST).save(
        args.out_dir / "recording_desk_redraw_4x.png"
    )
    reference.save(args.out_dir / "recording_desk_reference_558x305.png")
    write_palette(final_image, args.out_dir / "recording_desk_48.gpl")
    write_openraster(
        args.out_dir / "recording_desk_redraw.ora",
        layers,
        reference,
        merged,
        staging,
    )
    shutil.rmtree(staging)


if __name__ == "__main__":
    main()
