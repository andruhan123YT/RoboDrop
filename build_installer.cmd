@echo off
setlocal enabledelayedexpansion

echo ========================================
echo RoboDrop Installer Builder
echo ========================================
echo.

REM Check if we have the binaries from backup
if not exist "RoboDropShell.dll" (
    echo [1/4] Copying DLL from backup...
    copy /Y "D:\RoboDrop-Backup\RoboDrop-portable\RoboDropShell.dll" .
    if errorlevel 1 (
        echo ERROR: Failed to copy RoboDropShell.dll
        pause
        exit /b 1
    )
) else (
    echo [1/4] RoboDropShell.dll already present
)

if not exist "RoboMove.exe" (
    echo [2/4] Copying EXE from backup...
    copy /Y "D:\RoboDrop-Backup\RoboDrop-old\RoboMove.exe" .
    if errorlevel 1 (
        echo ERROR: Failed to copy RoboMove.exe
        pause
        exit /b 1
    )
) else (
    echo [2/4] RoboMove.exe already present
)

echo [3/4] Verifying files...
if not exist "RoboDropShell.dll" (
    echo ERROR: RoboDropShell.dll not found
    pause
    exit /b 1
)
if not exist "RoboMove.exe" (
    echo ERROR: RoboMove.exe not found
    pause
    exit /b 1
)
if not exist "LICENSE" (
    echo ERROR: LICENSE not found
    pause
    exit /b 1
)
if not exist "installer.iss" (
    echo ERROR: installer.iss not found
    pause
    exit /b 1
)

echo [4/4] Building installer with Inno Setup...
"C:\Program Files\Inno Setup 7\ISCC.exe" installer.iss
if errorlevel 1 (
    echo ERROR: Installer build failed
    pause
    exit /b 1
)

echo.
echo ========================================
echo SUCCESS! Installer created:
echo RoboDrop-Setup.exe
echo ========================================
pause
