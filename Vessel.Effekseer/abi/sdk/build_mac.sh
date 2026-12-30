#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BUILD_DIR="${SCRIPT_DIR}/.build_macOS"
INSTALL_DIR="${SCRIPT_DIR}/install_macOS"
trap 'rm -rf "${BUILD_DIR}"' EXIT

cmake -S "${SCRIPT_DIR}" -B "${BUILD_DIR}" -G "Xcode" \
  -DCMAKE_BUILD_TYPE=Release \
  -DBUILD_GL=OFF \
  -DBUILD_VULKAN=OFF \
  -DBUILD_DX9=OFF \
  -DBUILD_DX11=OFF \
  -DBUILD_DX12=OFF \
  -DBUILD_METAL=OFF \
  -DBUILD_EXAMPLES=OFF \
  -DUSE_OPENAL=OFF \
  -DCMAKE_INSTALL_PREFIX="${INSTALL_DIR}"
cmake --build "${BUILD_DIR}" --config Release --target install
