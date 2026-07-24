# Signalsmith Unity bridge

This directory contains the native DSP bridge used by the prototype's
formant-preserving AUTO TUNE effect.

- Signalsmith Stretch source revision:
  `57b93f4e9206a089a45387eaa39bdc9f310d3308`
- Signalsmith Linear source revision:
  `7f53cdd1ccd52b409dacf2af24e7ff838c5580cd`
- Both dependencies are distributed under the MIT license. Their license
  texts are included in this directory.

Run `./build_macos.sh` from this directory to rebuild
`Assets/Plugins/macOS/libSignalsmithUnity.dylib`.

The checked-in binary currently targets Apple Silicon (`arm64`). Additional
native builds will be required before shipping the game on Intel macOS or
Windows.
