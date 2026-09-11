#!/usr/bin/env python3
"""Convert ImageGen's baked grayscale checkerboard into a real alpha channel.

The mask is deliberately conservative: only large, near-neutral light regions
are removed. This preserves isolated light details such as keyboard keys and
metal highlights inside each furniture sprite.
"""

from __future__ import annotations

import argparse
from collections import deque
from pathlib import Path

from PIL import Image


def is_background_candidate(pixel: tuple[int, int, int]) -> bool:
    low = min(pixel)
    high = max(pixel)
    return low >= 140 and high - low <= 24


def extract(source: Path, destination: Path, padding: int = 12) -> None:
    image = Image.open(source).convert("RGB")
    width, height = image.size
    pixels = image.load()
    candidate = bytearray(width * height)
    for y in range(height):
        row = y * width
        for x in range(width):
            candidate[row + x] = is_background_candidate(pixels[x, y])

    transparent = bytearray(width * height)
    visited = bytearray(width * height)
    for start in range(width * height):
        if visited[start] or not candidate[start]:
            continue
        queue = deque([start])
        visited[start] = 1
        component: list[int] = []
        touches_edge = False
        while queue:
            index = queue.popleft()
            component.append(index)
            x = index % width
            y = index // width
            if x == 0 or y == 0 or x == width - 1 or y == height - 1:
                touches_edge = True
            for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                if nx < 0 or ny < 0 or nx >= width or ny >= height:
                    continue
                neighbor = ny * width + nx
                if not visited[neighbor] and candidate[neighbor]:
                    visited[neighbor] = 1
                    queue.append(neighbor)
        if touches_edge or len(component) >= 512:
            for index in component:
                transparent[index] = 1

    rgba = image.convert("RGBA")
    rgba_pixels = rgba.load()
    for y in range(height):
        row = y * width
        for x in range(width):
            if transparent[row + x]:
                rgba_pixels[x, y] = (*pixels[x, y], 0)

    alpha = rgba.getchannel("A")
    bounds = alpha.getbbox()
    if bounds is None:
        raise RuntimeError(f"No foreground remained in {source}")
    left = max(0, bounds[0] - padding)
    top = max(0, bounds[1] - padding)
    right = min(width, bounds[2] + padding)
    bottom = min(height, bounds[3] + padding)
    destination.parent.mkdir(parents=True, exist_ok=True)
    rgba.crop((left, top, right, bottom)).save(destination, optimize=True)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path)
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    extract(args.source, args.destination)


if __name__ == "__main__":
    main()
