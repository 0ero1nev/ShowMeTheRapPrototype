#!/bin/sh
set -eu

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
PROJECT_DIR="$(cd "$SCRIPT_DIR/../.." && pwd)"
OUTPUT_DIR="$PROJECT_DIR/Assets/Plugins/macOS"

mkdir -p "$OUTPUT_DIR"
xcrun clang++ \
  -std=c++17 \
  -O3 \
  -fPIC \
  -dynamiclib \
  -arch arm64 \
  -I"$SCRIPT_DIR" \
  -I"$SCRIPT_DIR/linear/include" \
  -I"$SCRIPT_DIR/linear" \
  "$SCRIPT_DIR/signalsmith_unity.cpp" \
  -o "$OUTPUT_DIR/libSignalsmithUnity.dylib"
