@echo off
cd /d "%~dp0"


echo [1/2] Stopping sing-box...

set KILLED=0
taskkill /f /im sing-box.exe >nul 2>&1
if %errorlevel% equ 0 (
    echo       sing-box terminated
    set KILLED=1
) else (
    echo       no sing-box process found
)

if %KILLED% equ 1 (
    echo       waiting for file handles to release...
    ping -n 4 127.0.0.1 >nul
)

:: ============================================

echo.
echo [2/2] Removing bin and obj...

set FAILED=0

if exist bin (
    rd /s /q bin 2>nul
    if exist bin (
        echo       [FAIL] bin - files still locked
        set FAILED=1
    ) else (
        echo       [ OK ] bin removed
    )
) else (
    echo       [SKIP] bin not found
)

if exist obj (
    rd /s /q obj 2>nul
    if exist obj (
        echo       [FAIL] obj - files still locked
        set FAILED=1
    ) else (
        echo       [ OK ] obj removed
    )
) else (
    echo       [SKIP] obj not found
)

:: ============================================

echo.
if %FAILED% equ 1 (
    echo Cleanup completed with errors.
    echo Close any programs using the project files and retry.
) else (
    echo Cleanup completed successfully.
)
pause
