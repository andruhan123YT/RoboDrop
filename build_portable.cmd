@echo off
setlocal enabledelayedexpansion

echo ========================================
echo RoboDrop Portable Archive Builder
echo ========================================
echo.

REM Create temp folder for portable package
set PORTABLE_DIR=RoboDrop-portable
if exist "%PORTABLE_DIR%" rmdir /S /Q "%PORTABLE_DIR%"
mkdir "%PORTABLE_DIR%"

echo [1/5] Copying binaries...
copy /Y "D:\RoboDrop-Backup\RoboDrop-portable\RoboDropShell.dll" "%PORTABLE_DIR%\"
copy /Y "D:\RoboDrop-Backup\RoboDrop-old\RoboMove.exe" "%PORTABLE_DIR%\"

echo [2/5] Copying LICENSE...
copy /Y "LICENSE" "%PORTABLE_DIR%\"

echo [3/5] Copying README...
copy /Y "README.md" "%PORTABLE_DIR%\"

echo [4/5] Creating install/uninstall scripts...
(
echo @echo off
echo echo Registering RoboDrop shell extension...
echo regsvr32 /s "%%~dp0RoboDropShell.dll"
echo if errorlevel 1 ^(
echo     echo ERROR: Registration failed. Run as Administrator.
echo     pause
echo     exit /b 1
echo ^)
echo echo SUCCESS! RoboDrop installed. Restart Explorer if needed.
echo pause
) > "%PORTABLE_DIR%\INSTALL.cmd"

(
echo @echo off
echo echo Unregistering RoboDrop shell extension...
echo regsvr32 /u /s "%%~dp0RoboDropShell.dll"
echo echo Done. RoboDrop uninstalled.
echo pause
) > "%PORTABLE_DIR%\UNINSTALL.cmd"

echo [5/5] Creating ZIP archive...
if exist "RoboDrop-portable.zip" del /F /Q "RoboDrop-portable.zip"
powershell -Command "Compress-Archive -Path '%PORTABLE_DIR%\*' -DestinationPath 'RoboDrop-portable.zip'"

if errorlevel 1 (
    echo ERROR: Failed to create ZIP
    pause
    exit /b 1
)

echo.
echo ========================================
echo SUCCESS! Portable archive created:
echo RoboDrop-portable.zip
echo ========================================
echo.
echo Contents:
dir "%PORTABLE_DIR%"
echo.

rmdir /S /Q "%PORTABLE_DIR%"
pause
