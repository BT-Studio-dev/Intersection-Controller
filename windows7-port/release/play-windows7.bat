@echo off
setlocal
cd /d "%~dp0"
where javaw >nul 2>&1
if errorlevel 1 (
    echo Intersection Controller needs a Windows 7-compatible Java 8 runtime.
    echo Install Java 8, then double-click this file again.
    echo.
    pause
    exit /b 1
)
start "Intersection Controller" javaw -Xmx512m -Dfile.encoding=UTF-8 -jar "%~dp0IntersectionController.jar"
