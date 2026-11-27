@echo off
setlocal enabledelayedexpansion

echo ========================================
echo RoboDrop Build Script
echo ========================================
echo.

REM Check for Visual Studio Build Tools
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if not exist "%VSWHERE%" (
    echo ERROR: Visual Studio not found.
    echo Install Visual Studio 2019+ or Build Tools from:
    echo https://visualstudio.microsoft.com/downloads/
    pause
    exit /b 1
)

REM Find VS installation
for /f "usebackq tokens=*" %%i in (`"%VSWHERE%" -latest -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do (
    set "VSINSTALL=%%i"
)

if not defined VSINSTALL (
    echo ERROR: Visual C++ Build Tools not found.
    echo Install "Desktop development with C++" workload.
    pause
    exit /b 1
)

REM Setup build environment
call "%VSINSTALL%\VC\Auxiliary\Build\vcvars64.bat" >nul 2>&1

echo [1/2] Compiling C# executable...
csc /nologo /out:RoboMove.exe /win32icon:src\icon.ico /optimize+ src\RoboMove.cs
if errorlevel 1 (
    echo ERROR: C# compilation failed
    pause
    exit /b 1
)
echo     RoboMove.exe created

echo [2/2] Compiling C++ shell extension...
cl /nologo /LD /O2 /EHsc src\RoboDropShell.cpp shell32.lib ole32.lib advapi32.lib user32.lib /link /DEF:src\RoboDropShell.def /OUT:RoboDropShell.dll
if errorlevel 1 (
    echo ERROR: C++ compilation failed
    pause
    exit /b 1
)
echo     RoboDropShell.dll created

REM Cleanup intermediate files
del *.obj *.exp *.lib 2>nul

echo.
echo ========================================
echo BUILD SUCCESS!
echo ========================================
echo.
echo Binaries created:
echo   RoboMove.exe
echo   RoboDropShell.dll
echo.
echo To install, run as Administrator:
echo   regsvr32 RoboDropShell.dll
echo.
pause
