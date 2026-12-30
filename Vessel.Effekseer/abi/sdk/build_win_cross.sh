#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BUILD_DIR="${SCRIPT_DIR}/.build_win_cross"
INSTALL_DIR="${SCRIPT_DIR}/install_win"
trap 'rm -rf "${BUILD_DIR}"' EXIT

export XWIN_DIR="${XWIN_DIR:-$HOME/.xwin}"
if [ ! -d "${XWIN_DIR}" ]; then
  echo "Missing xwin sysroot at '${XWIN_DIR}'. Run: xwin --accept-license splat --output ${XWIN_DIR}" >&2
  exit 1
fi

cmake -S "${SCRIPT_DIR}" -B "${BUILD_DIR}" -G Ninja \
  -DCMAKE_TOOLCHAIN_FILE="${SCRIPT_DIR}/xwin-toolchain.cmake" \
  -DCMAKE_BUILD_TYPE=Release \
  -DBUILD_GL=OFF \
  -DBUILD_VULKAN=OFF \
  -DBUILD_DX9=OFF \
  -DBUILD_DX11=OFF \
  -DBUILD_DX12=OFF \
  -DBUILD_METAL=OFF \
  -DBUILD_EXAMPLES=OFF \
  -DUSE_OPENAL=OFF \
  -DUSE_XAUDIO2=OFF \
  -DUSE_DSOUND=OFF \
  -DUSE_MSVC_RUNTIME_LIBRARY_DLL=OFF \
  -DCMAKE_INSTALL_PREFIX="${INSTALL_DIR}"
cmake --build "${BUILD_DIR}" -j"$(nproc)"
cmake --install "${BUILD_DIR}"
