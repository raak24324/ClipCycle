@echo off
setlocal
cd /d "%~dp0"
title ClipCycle Installer

echo ========================================
echo           ClipCycle Installer
echo ========================================
echo.

where.exe dotnet >nul 2>nul
if errorlevel 1 (
    echo ERROR: .NET 10 SDK was not found.
    echo Download the .NET 10 SDK from:
    echo https://dotnet.microsoft.com/download/dotnet/10.0
    echo Choose the Windows x64 SDK installer, then run this file again.
    echo.
    pause
    exit /b 1
)

dotnet --list-sdks | findstr /r /c:"^10\." >nul
if errorlevel 1 (
    echo ERROR: .NET 10 SDK is not installed.
    echo Download the .NET 10 SDK from:
    echo https://dotnet.microsoft.com/download/dotnet/10.0
    echo Choose the Windows x64 SDK installer, then run this file again.
    echo.
    pause
    exit /b 1
)

echo Building ClipCycle...
dotnet publish "%~dp0src\ClipCycle.csproj" -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true
if errorlevel 1 (
    echo.
    echo ERROR: Build failed. No shortcut was created.
    pause
    exit /b 1
)

echo.
echo Creating the desktop shortcut...
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\CreateShortcut.ps1"
if errorlevel 1 (
    echo.
    echo ERROR: The build succeeded, but the desktop shortcut could not be created.
    pause
    exit /b 1
)

echo.
echo Done! ClipCycle is ready on your desktop.
echo Launch it from the shortcut. It starts minimized to the system tray.
echo.
pause
