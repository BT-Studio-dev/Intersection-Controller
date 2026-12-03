@echo off
setlocal
cd /d "%~dp0"

where javac >nul 2>&1
if errorlevel 1 (
    echo A JDK ^(Java 8 or newer^) is required to build this project.
    if not "%CI%"=="true" pause
    exit /b 1
)

if exist build\classes rmdir /s /q build\classes
mkdir build\classes
if not exist release mkdir release
(for /r src\main\java %%f in (*.java) do @echo "%%f") > build\sources.txt
javac -encoding UTF-8 -source 1.8 -target 1.8 -Xlint:-options -d build\classes @build\sources.txt
if errorlevel 1 goto :error
xcopy /E /I /Y /Q src\main\resources\* build\classes\ >nul
jar cfe release\IntersectionController.jar intersection.controller.IntersectionController -C build\classes .
if errorlevel 1 goto :error

echo.
echo Built release\IntersectionController.jar
echo Run checks with: java -jar release\IntersectionController.jar --verify
if not "%CI%"=="true" pause
exit /b 0

:error
echo Build failed.
if not "%CI%"=="true" pause
exit /b 1
