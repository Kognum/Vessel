mkdir build_macOS
cd build_macOS
cmake -G "Xcode" \
  -DCMAKE_BUILD_TYPE=Release \
  -DBUILD_GL=OFF \
  -DBUILD_VULKAN=OFF \
  -DBUILD_DX9=OFF \
  -DBUILD_DX11=OFF \
  -DBUILD_DX12=OFF \
  -DBUILD_METAL=OFF \
  -DBUILD_EXAMPLES=OFF \
  -DUSE_OPENAL=OFF \
  -DCMAKE_INSTALL_PREFIX=../install_macOS \
  ..
cmake --build . --config Release --target install

