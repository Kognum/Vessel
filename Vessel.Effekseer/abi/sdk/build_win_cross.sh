mkdir build_win_cross
cd build_win_cross
cmake -G Ninja \
  -DCMAKE_TOOLCHAIN_FILE=../xwin-toolchain.cmake \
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
  -DCMAKE_INSTALL_PREFIX=../install_win \
  ..
cmake --build . -j$(nproc)
cmake --install .
