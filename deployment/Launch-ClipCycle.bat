@echo off
setlocal

rem Prefer the portable executable next to this launcher.
set "APP_EXE=%~dp0ClipCycle.exe"
if exist "%APP_EXE%" (
    start "" "%APP_EXE%"
    exit /b 0
)

rem Fall back to the per-user installation folder.
if defined LOCALAPPDATA set "APP_EXE=%LOCALAPPDATA%\Programs\ClipCycle\ClipCycle.exe"
if defined APP_EXE if exist "%APP_EXE%" (
    start "" "%APP_EXE%"
    exit /b 0
)

echo ClipCycle.exe was not found.
echo Extract the Windows release ZIP or run Install-ClipCycle.bat first.
echo.
pause
