@echo off
setlocal
cd /d "%~dp0"
title ClipCycle Setup

set "SOURCE_EXE=%~dp0ClipCycle.exe"
if not exist "%SOURCE_EXE%" (
    echo ClipCycle.exe was not found.
    echo Download and extract the complete ClipCycle Windows release ZIP first.
    echo.
    pause
    exit /b 1
)

if not defined LOCALAPPDATA (
    echo The Windows local application data folder could not be located.
    pause
    exit /b 1
)

powershell.exe -NoLogo -NoProfile -Command "if (Get-Process -Name 'ClipCycle' -ErrorAction SilentlyContinue) { exit 1 } else { exit 0 }"
if errorlevel 1 (
    echo Please close ClipCycle from the notification area before installing or updating it.
    pause
    exit /b 1
)

set "INSTALL_DIR=%LOCALAPPDATA%\Programs\ClipCycle"
if not exist "%INSTALL_DIR%" mkdir "%INSTALL_DIR%"
if errorlevel 1 (
    echo Could not create the installation folder:
    echo %INSTALL_DIR%
    pause
    exit /b 1
)

copy /y "%SOURCE_EXE%" "%INSTALL_DIR%\ClipCycle.exe" >nul
if errorlevel 1 (
    echo Could not copy ClipCycle.exe to the installation folder.
    pause
    exit /b 1
)

if exist "%~dp0README.md" copy /y "%~dp0README.md" "%INSTALL_DIR%\README.md" >nul
if exist "%~dp0LICENSE" copy /y "%~dp0LICENSE" "%INSTALL_DIR%\LICENSE" >nul

powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0CreateShortcuts.ps1" -ExePath "%INSTALL_DIR%\ClipCycle.exe"
if errorlevel 1 (
    echo The application was installed, but shortcut creation failed.
    echo You can still run:
    echo %INSTALL_DIR%\ClipCycle.exe
    pause
    exit /b 1
)

echo.
echo ClipCycle was installed successfully.
echo No .NET SDK or .NET Runtime installation is required.
echo Your clipboard history and settings were left untouched.
echo.
start "" "%INSTALL_DIR%\ClipCycle.exe"
pause
