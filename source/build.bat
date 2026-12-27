@echo off
rem Double-click me to build the app. "build.bat mods" builds the game mods as well.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\build.ps1" %*
set result=%errorlevel%
if not defined CI pause
exit /b %result%
