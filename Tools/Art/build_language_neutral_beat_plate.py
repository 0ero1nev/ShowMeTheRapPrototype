#!/usr/bin/env python3
"""Remove baked English control captions from the beat hardware plate.

The game draws these labels at runtime for every language. Keeping a second
English copy in the raster forces opaque caption patches over the hardware,
so this script creates a language-neutral plate instead.
"""

from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter


ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "Assets/Resources/UI/BeatHardwarePlateBakedV4.png"
OUTPUT = ROOT / "Assets/Resources/UI/BeatHardwarePlateBakedV5.png"


def neutral_mask(pixels: np.ndarray) -> np.ndarray:
    red, green, blue = np.moveaxis(pixels, -1, 0)
    return (red > 78) & (green > 70) & (blue > 62)


def cyan_mask(pixels: np.ndarray) -> np.ndarray:
    red, green, blue = np.moveaxis(pixels, -1, 0)
    return (green > 68) & (blue > 82) & (green - red > 30) & (blue - red > 40)


def red_mask(pixels: np.ndarray) -> np.ndarray:
    red, green, blue = np.moveaxis(pixels, -1, 0)
    saturated = ((red > 132) & (green > 28) &
                 (red - green > 42) & (red - blue > 22))
    pale_antialias = (red > 118) & (green > 66) & (blue > 66)
    return saturated | pale_antialias


def inpaint_caption(image: np.ndarray, bounds: tuple[int, int, int, int],
                    predicate) -> None:
    left, top, right, bottom = bounds
    crop = image[top:bottom, left:right]
    seed = predicate(crop).astype(np.uint8) * 255
    # Include antialiasing and the faint glow immediately around each glyph.
    mask = np.asarray(Image.fromarray(seed).filter(ImageFilter.MaxFilter(5))) > 0
    original = crop.copy()
    height, width = mask.shape

    for y, x in np.argwhere(mask):
        replacement = None
        for radius in range(3, 19):
            y0 = max(0, y - radius)
            y1 = min(height, y + radius + 1)
            x0 = max(0, x - radius)
            x1 = min(width, x + radius + 1)
            valid = ~mask[y0:y1, x0:x1]
            if np.count_nonzero(valid) < 8:
                continue

            yy, xx = np.mgrid[y0:y1, x0:x1]
            distance = np.sqrt((yy - y) ** 2 + (xx - x) ** 2)
            weights = np.where(valid, 1.0 / np.maximum(distance, 1.0), 0.0)
            samples = original[y0:y1, x0:x1].astype(np.float64)
            replacement = (
                np.sum(samples * weights[..., None], axis=(0, 1)) /
                np.sum(weights)
            )
            break

        if replacement is not None:
            crop[y, x] = np.clip(replacement, 0, 255).astype(np.uint8)


def main() -> None:
    image = np.asarray(Image.open(SOURCE).convert("RGB")).copy()
    captions = (
        ((73, 816, 163, 854), neutral_mask),      # BACK
        ((260, 798, 354, 864), red_mask),         # RECORD DRUMS
        ((438, 816, 530, 854), cyan_mask),        # PLAY
        ((606, 816, 701, 854), cyan_mask),        # PAUSE
        ((766, 807, 944, 861), red_mask),         # RECORD MELODY
        ((1039, 774, 1117, 801), neutral_mask),   # KIT
        ((1210, 774, 1328, 801), neutral_mask),   # MELODY
        ((1411, 806, 1605, 869), red_mask),       # SAVE BEAT / RECORD
    )
    for bounds, predicate in captions:
        inpaint_caption(image, bounds, predicate)

    Image.fromarray(image, "RGB").save(OUTPUT, optimize=True)
    print(OUTPUT)


if __name__ == "__main__":
    main()
