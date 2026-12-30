#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BUILD_DIR="${SCRIPT_DIR}/.build_win_cross"
trap 'rm -rf "${BUILD_DIR}"' EXIT

XWIN_DIR="${XWIN_DIR:-$HOME/.xwin}"
if [ ! -d "${XWIN_DIR}" ]; then
  echo "Missing xwin sysroot at '${XWIN_DIR}'. Run: xwin --accept-license splat --output ${XWIN_DIR}" >&2
  exit 1
fi

cmake -S "${SCRIPT_DIR}" -B "${BUILD_DIR}" -G Ninja \
  -DCMAKE_SYSTEM_NAME=Windows \
  -DCMAKE_SYSTEM_PROCESSOR=x86_64 \
  -DCMAKE_BUILD_TYPE=Release \
  -DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded \
  -DCMAKE_CXX_COMPILER=clang-cl \
  -DCMAKE_LINKER=lld-link \
  -DCMAKE_CXX_COMPILER_TARGET=x86_64-pc-windows-msvc \
  -DCMAKE_CXX_FLAGS="/EHsc /MT /imsvc ${XWIN_DIR}/crt/include /imsvc ${XWIN_DIR}/sdk/include/ucrt /imsvc ${XWIN_DIR}/sdk/include/um /imsvc ${XWIN_DIR}/sdk/include/shared" \
  -DCMAKE_EXE_LINKER_FLAGS="/libpath:${XWIN_DIR}/crt/lib/x86_64 /libpath:${XWIN_DIR}/sdk/lib/um/x86_64 /libpath:${XWIN_DIR}/sdk/lib/ucrt/x86_64" \
  -DCMAKE_SHARED_LINKER_FLAGS="/libpath:${XWIN_DIR}/crt/lib/x86_64 /libpath:${XWIN_DIR}/sdk/lib/um/x86_64 /libpath:${XWIN_DIR}/sdk/lib/ucrt/x86_64"
cmake --build "${BUILD_DIR}"
