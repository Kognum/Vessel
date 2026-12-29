cmake_minimum_required(VERSION 3.16)
project(rmlui_c LANGUAGES CXX)
set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)
add_library(rmlui_c SHARED rmlui_c.cpp rmlui_c.h)
target_compile_definitions(rmlui_c PRIVATE RMLUI_C_EXPORTS)
target_include_directories(rmlui_c PRIVATE "${CMAKE_CURRENT_SOURCE_DIR}/inc")
if(WIN32)
    set(RMLUI_LIB_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../runtimes/win-x64/native" CACHE PATH "Directory containing rmlui.lib and rmlui_debugger.lib")
    set(RMLUI_CORE_LIB "${RMLUI_LIB_DIR}/rmlui.lib")
    set(RMLUI_DEBUGGER_LIB "${RMLUI_LIB_DIR}/rmlui_debugger.lib")
    if(NOT EXISTS "${RMLUI_CORE_LIB}" OR NOT EXISTS "${RMLUI_DEBUGGER_LIB}")
        message(FATAL_ERROR
            "Missing MSVC import libraries in '${RMLUI_LIB_DIR}'. "
            "Building rmlui_c.dll on Windows requires rmlui.lib and rmlui_debugger.lib "
            "matching rmlui.dll and rmlui_debugger.dll. Pass -DRMLUI_LIB_DIR=<path> to specify their location.")
    endif()
    target_link_libraries(rmlui_c PRIVATE "${RMLUI_CORE_LIB}" "${RMLUI_DEBUGGER_LIB}")
    set_target_properties(rmlui_c PROPERTIES
        RUNTIME_OUTPUT_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/../runtimes/win-x64/native"
        RUNTIME_OUTPUT_DIRECTORY_RELEASE "${CMAKE_CURRENT_SOURCE_DIR}/../runtimes/win-x64/native"
        RUNTIME_OUTPUT_DIRECTORY_DEBUG "${CMAKE_CURRENT_SOURCE_DIR}/../runtimes/win-x64/native"
    )
elseif(UNIX AND NOT APPLE)
    set(RMLUI_LIB_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../runtimes/linux-x64/native" CACHE PATH "Directory containing librmlui.so and librmlui_debugger.so")
    set(RMLUI_CORE_LIB "${RMLUI_LIB_DIR}/librmlui.so")
    set(RMLUI_DEBUGGER_LIB "${RMLUI_LIB_DIR}/librmlui_debugger.so")
    target_link_options(rmlui_c PRIVATE "-Wl,--no-as-needed")
    target_link_libraries(rmlui_c PRIVATE "${RMLUI_CORE_LIB}" "${RMLUI_DEBUGGER_LIB}")
    set_target_properties(rmlui_c PROPERTIES
        BUILD_RPATH "$ORIGIN"
        INSTALL_RPATH "$ORIGIN"
        BUILD_WITH_INSTALL_RPATH ON
        LIBRARY_OUTPUT_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/../runtimes/linux-x64/native"
        LIBRARY_OUTPUT_DIRECTORY_RELEASE "${CMAKE_CURRENT_SOURCE_DIR}/../runtimes/linux-x64/native"
        LIBRARY_OUTPUT_DIRECTORY_DEBUG "${CMAKE_CURRENT_SOURCE_DIR}/../runtimes/linux-x64/native"
    )
endif()
