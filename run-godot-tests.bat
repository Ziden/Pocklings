@echo off
:: ──────────────────────────────────────────────────────────────────────────────
:: run-godot-tests.bat
:: Runs the GdUnit4 scene-level tests (GodotClient/Tests/) using the Godot
:: headless runner driven by the gdUnit4 test adapter.
::
:: Godot binary is located two levels above this solution folder:
::   Pocklings\  ← this file
::   Pockling\
::   godot\           ← Godot exe lives here
:: ──────────────────────────────────────────────────────────────────────────────

setlocal

:: Resolve Godot binary relative to this batch file's directory
set "SCRIPT_DIR=%~dp0"
set "GODOT_BIN=%SCRIPT_DIR%..\..\Godot_v4.6.1-stable_mono_win64.exe"

:: Verify the binary exists before proceeding
if not exist "%GODOT_BIN%" (
    echo [ERROR] Godot binary not found at: %GODOT_BIN%
    echo         Update the GODOT_BIN path in this script.
    exit /b 1
)

echo [INFO] Using Godot: %GODOT_BIN%
echo [INFO] Running GdUnit4 scene tests...
echo.

:: Export for the test adapter
set GODOT_BIN=%GODOT_BIN%

:: Suppress the harmless 3D renderer RID leak warnings Godot emits on
:: headless shutdown (SubViewport / DirectionalLight cleanup noise).
set GODOT_ARGS=--rendering-driver opengl3

dotnet test "%SCRIPT_DIR%GodotClient\Pocklings.csproj" ^
    --logger "console;verbosity=normal" ^
    %*

endlocal
