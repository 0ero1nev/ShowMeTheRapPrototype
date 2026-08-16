# Pixelorama 录音台重绘工程

## 直接导入

1. 使用 Pixelorama 1.1.1 或更新版本。
2. 将 `recording_desk_redraw.ora` 拖入窗口，或使用 `File > Open` 打开。
3. 打开后使用 `Save As` 保存为 Pixelorama 原生 `.pxo` 工程。
4. 将 `recording_desk_48.gpl` 拖入 Pixelorama，可导入配套限色调色板。

`.ora` 中包含 8 个可见重绘图层，以及底部一个透明度为 35%、默认隐藏的原图参考层：

- Notebook and Pen
- Microphone
- Right Speaker and Cables
- Wall Devices
- Lamp and Web
- Upper Console
- Fader Bank
- Background and Chassis
- REFERENCE - Original (hidden)

建议在 400%–800% 缩放下使用 1px 铅笔继续修图，关闭抗锯齿并开启 Pixel Perfect。最终导出时按 4 倍整数缩放，避免产生模糊边缘。

## 文件说明

- `recording_desk_redraw.ora`：Pixelorama 可直接打开的分层工程。
- `recording_desk_redraw_558x305.png`：低分辨率、限色后的实际绘制画布。
- `recording_desk_redraw_4x.png`：2232×1220 最近邻放大预览。
- `recording_desk_48.gpl`：配套调色板，最多 48 色。
- `recording_desk_reference_558x305.png`：与工作画布同尺寸的参考图。
- `recording_desk_reference_original.png`：用户提供的原图备份。
- `recording_desk_imagegen_source.png`：AI 辅助重绘的高分辨率底稿。

## 重绘提示词

```text
Use case: style-transfer
Asset type: editable Pixelorama pixel-art background for a Unity rhythm/rap game
Primary request: Faithfully redraw the provided image as deliberate, hand-crafted pixel art. Preserve the exact scene and layout: a huge vintage audio mixing console viewed slightly from above, centered and filling the lower two thirds; studio condenser microphone on the far left; hanging violet lamp and spiderwebs at upper left; dark acoustic foam wall; dual VU meters and cassette deck in the console; colorful faders and buttons; speaker on the far right; small recorder/phone units upper right; open handwritten notebook and pen at lower right. Keep the same wide landscape framing and object placement.
Input images: Image 1 is the visual reference and composition target.
Style/medium: crisp retro game pixel art, intentional pixel clusters, hard 1-pixel edges at a conceptual 558x305 base canvas, sparse controlled dithering, no smooth gradients, no painterly strokes, no vector look, no antialiasing.
Lighting/mood: moody underground studio; deep navy and near-black shadows; violet/magenta glow; small cyan, hot-pink, amber and acid-lime indicator lights.
Color palette: cohesive limited palette of about 32-48 colors.
Constraints: keep every major object and their relative positions; keep the console geometry straight and readable; preserve the empty dark wall area across the top; no people; no brands; no logos; no watermark; no readable UI text; do not crop the microphone, speaker, notebook, or console; avoid duplicating controls or inventing new objects.
```

## 重新构建

构建脚本位于 `Tools/Art/build_pixelorama_recording_desk.py`。脚本会重新生成限色 PNG、4 倍预览、GPL 调色板和 OpenRaster 工程；需要 Python 与 Pillow。
