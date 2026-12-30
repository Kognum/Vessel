@echo off
setlocal

set "SCRIPT_DIR=%~dp0"
set "BUILD_DIR=%SCRIPT_DIR%.build_win"

cmake -S "%SCRIPT_DIR%." -B "%BUILD_DIR%" -A x64 -DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded
if errorlevel 1 goto ERROR
cmake --build "%BUILD_DIR%" --config Release
if errorlevel 1 goto ERROR

rmdir /s /q "%BUILD_DIR%"
exit /b 0

:ERROR
echo Build failed.
if exist "%BUILD_DIR%" rmdir /s /q "%BUILD_DIR%"
exit /b 1
