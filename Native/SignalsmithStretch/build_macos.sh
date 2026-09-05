#!/bin/zsh
set -euo pipefail

SCRIPT_DIR=${0:A:h}
PROJECT_DIR=${SCRIPT_DIR:h:h}
BUILD_DIR=${SCRIPT_DIR}/build
OUTPUT_DIR=${PROJECT_DIR}/Assets/Plugins/macOS
SOURCE=${SCRIPT_DIR}/signalsmith_unity.cpp
STRETCH_INCLUDE=${SCRIPT_DIR}/vendor/signalsmith-stretch
LINEAR_INCLUDE=${SCRIPT_DIR}/vendor/signalsmith-linear/include

mkdir -p "${BUILD_DIR}" "${OUTPUT_DIR}"

COMMON_FLAGS=(
  -std=c++17 -O3 -DNDEBUG -fPIC -fvisibility=hidden
  -DSIGNALSMITH_USE_ACCELERATE -DACCELERATE_NEW_LAPACK
  -I"${STRETCH_INCLUDE}" -I"${LINEAR_INCLUDE}"
  -framework Accelerate
)

xcrun clang++ "${COMMON_FLAGS[@]}" -arch arm64 -dynamiclib "${SOURCE}" \
  -o "${BUILD_DIR}/libSignalsmithStretchUnityV2-arm64.dylib"
xcrun clang++ "${COMMON_FLAGS[@]}" -arch x86_64 -dynamiclib "${SOURCE}" \
  -o "${BUILD_DIR}/libSignalsmithStretchUnityV2-x86_64.dylib"
xcrun lipo -create \
  "${BUILD_DIR}/libSignalsmithStretchUnityV2-arm64.dylib" \
  "${BUILD_DIR}/libSignalsmithStretchUnityV2-x86_64.dylib" \
  -output "${OUTPUT_DIR}/libSignalsmithStretchUnityV2.dylib"

echo "Built ${OUTPUT_DIR}/libSignalsmithStretchUnityV2.dylib"
