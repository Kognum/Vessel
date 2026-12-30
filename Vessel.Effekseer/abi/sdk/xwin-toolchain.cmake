set(CMAKE_SYSTEM_NAME Windows)
set(CMAKE_SYSTEM_PROCESSOR AMD64)

if(DEFINED ENV{XWIN_DIR} AND NOT "$ENV{XWIN_DIR}" STREQUAL "")
  set(XWIN_DIR "$ENV{XWIN_DIR}")
else()
  set(XWIN_DIR "$ENV{HOME}/.xwin")
endif()

set(CMAKE_C_COMPILER clang-cl)
set(CMAKE_CXX_COMPILER clang-cl)
set(CMAKE_LINKER lld-link)

set(CMAKE_RC_COMPILER llvm-rc)
set(CMAKE_MT llvm-mt)

set(XWIN_FLAGS
  "/imsvc${XWIN_DIR}/crt/include"
  "/imsvc${XWIN_DIR}/sdk/include/ucrt"
  "/imsvc${XWIN_DIR}/sdk/include/shared"
  "/imsvc${XWIN_DIR}/sdk/include/um"
  "/imsvc${XWIN_DIR}/sdk/include/winrt"
)

string(JOIN " " XWIN_FLAGS_STR ${XWIN_FLAGS})
set(CMAKE_C_FLAGS_INIT   "${XWIN_FLAGS_STR}")
set(CMAKE_CXX_FLAGS_INIT "${XWIN_FLAGS_STR}")

set(XWIN_LIB_FLAGS
  "/libpath:${XWIN_DIR}/crt/lib/x86_64"
  "/libpath:${XWIN_DIR}/sdk/lib/ucrt/x86_64"
  "/libpath:${XWIN_DIR}/sdk/lib/um/x86_64"
)

string(JOIN " " XWIN_LIB_FLAGS_STR ${XWIN_LIB_FLAGS})
set(CMAKE_EXE_LINKER_FLAGS_INIT    "${XWIN_LIB_FLAGS_STR}")
set(CMAKE_SHARED_LINKER_FLAGS_INIT "${XWIN_LIB_FLAGS_STR}")
set(CMAKE_STATIC_LINKER_FLAGS_INIT "")

set(CMAKE_TRY_COMPILE_TARGET_TYPE STATIC_LIBRARY)
