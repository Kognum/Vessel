cmake_minimum_required(VERSION 3.16)
project(effekseer_c LANGUAGES CXX)
set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

add_library(effekseer_c SHARED effekseer_c.cpp effekseer_c.h)
target_compile_definitions(effekseer_c PRIVATE EFFEKSEER_C_EXPORTS)
target_include_directories(effekseer_c PRIVATE "${CMAKE_CURRENT_SOURCE_DIR}/inc")

if(WIN32)
    set(EFFEKSEER_LIB_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../runtimes/win-x64/native" CACHE PATH "Directory containing Effekseer.lib and EffekseerRendererCommon.lib")
    set(EFFEKSEER_CORE_LIB "${EFFEKSEER_LIB_DIR}/Effekseer.lib")
    set(EFFEKSEER_RENDERER_LIB "${EFFEKSEER_LIB_DIR}/EffekseerRendererCommon.lib")
    if(NOT EXISTS "${EFFEKSEER_CORE_LIB}" OR NOT EXISTS "${EFFEKSEER_RENDERER_LIB}")
        message(FATAL_ERROR
            "Missing MSVC static libraries in '${EFFEKSEER_LIB_DIR}'. "
            "Building effekseer_c.dll on Windows requires Effekseer.lib and EffekseerRendererCommon.lib. "
            "Pass -DEFFEKSEER_LIB_DIR=<path> to specify their location.")
    endif()
    # Both prebuilt Windows static libs use /MT (MT_StaticRelease).
    set_target_properties(effekseer_c PROPERTIES
        MSVC_RUNTIME_LIBRARY "MultiThreaded"
        RUNTIME_OUTPUT_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/../runtimes/win-x64/native"
        RUNTIME_OUTPUT_DIRECTORY_RELEASE "${CMAKE_CURRENT_SOURCE_DIR}/../runtimes/win-x64/native"
        RUNTIME_OUTPUT_DIRECTORY_DEBUG "${CMAKE_CURRENT_SOURCE_DIR}/../runtimes/win-x64/native"
        ARCHIVE_OUTPUT_DIRECTORY "${CMAKE_CURRENT_BINARY_DIR}"
        ARCHIVE_OUTPUT_DIRECTORY_RELEASE "${CMAKE_CURRENT_BINARY_DIR}"
        ARCHIVE_OUTPUT_DIRECTORY_DEBUG "${CMAKE_CURRENT_BINARY_DIR}"
    )
    target_link_libraries(effekseer_c PRIVATE "${EFFEKSEER_RENDERER_LIB}" "${EFFEKSEER_CORE_LIB}")
elseif(UNIX AND NOT APPLE)
    find_package(Threads REQUIRED)
    set(EFFEKSEER_LIB_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../runtimes/linux-x64/native" CACHE PATH "Directory containing libEffekseer.a and libEffekseerRendererCommon.a")
    set(EFFEKSEER_CORE_LIB "${EFFEKSEER_LIB_DIR}/libEffekseer.a")
    set(EFFEKSEER_RENDERER_LIB "${EFFEKSEER_LIB_DIR}/libEffekseerRendererCommon.a")
    if(NOT EXISTS "${EFFEKSEER_CORE_LIB}" OR NOT EXISTS "${EFFEKSEER_RENDERER_LIB}")
        message(FATAL_ERROR
            "Missing Linux static libraries in '${EFFEKSEER_LIB_DIR}'. "
            "Building libeffekseer_c.so requires PIC-compiled libEffekseer.a and libEffekseerRendererCommon.a. "
            "Pass -DEFFEKSEER_LIB_DIR=<path> to specify their location.")
    endif()
    # Order matters for GNU ld: EffekseerRendererCommon depends on Effekseer.
    target_link_libraries(effekseer_c PRIVATE "${EFFEKSEER_RENDERER_LIB}" "${EFFEKSEER_CORE_LIB}" Threads::Threads)
    target_link_options(effekseer_c PRIVATE "-Wl,--exclude-libs,ALL")
    set_target_properties(effekseer_c PROPERTIES
        CXX_VISIBILITY_PRESET hidden
        VISIBILITY_INLINES_HIDDEN ON
        POSITION_INDEPENDENT_CODE ON
        LIBRARY_OUTPUT_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/../runtimes/linux-x64/native"
        LIBRARY_OUTPUT_DIRECTORY_RELEASE "${CMAKE_CURRENT_SOURCE_DIR}/../runtimes/linux-x64/native"
        LIBRARY_OUTPUT_DIRECTORY_DEBUG "${CMAKE_CURRENT_SOURCE_DIR}/../runtimes/linux-x64/native"
    )
endif()
