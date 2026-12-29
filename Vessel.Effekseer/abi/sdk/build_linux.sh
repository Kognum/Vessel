mkdir build_linux 
cd build_linux
cmake -DCMAKE_BUILD_TYPE=Release \
  -DBUILD_GL=OFF \
  -DBUILD_VULKAN=OFF \
  -DBUILD_DX9=OFF \
  -DBUILD_DX11=OFF \
  -DBUILD_DX12=OFF \
  -DBUILD_METAL=OFF \
  -DBUILD_EXAMPLES=OFF \
  -DCMAKE_POSITION_INDEPENDENT_CODE=ON \
  -DUSE_OPENAL=OFF \
  -DCMAKE_INSTALL_PREFIX=../install_linux \
  ..
cmake --build . -j$(nproc)
cmake --install .
