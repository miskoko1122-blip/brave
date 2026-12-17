@echo off
setlocal
cd /d "%~dp0"
title Brave Opacity - setup

where node >nul 2>nul
if errorlevel 1 (
    echo Node.js was not found.
    echo Install the LTS version from https://nodejs.org and run Setup.bat again.
    pause
    exit /b 1
)

echo.
echo [1/4] Installing the interface packages ...
pushd ui
call npm install
if errorlevel 1 goto :fail

echo.
echo [2/4] Installing Liquid Glass UI with the shadcn CLI ...
call npx --yes shadcn@4.24.1 add https://liquidglass.onemorethink.dev/r/liquid-glass.json --yes --overwrite
if errorlevel 1 goto :fail
if not exist "src\components\liquid-glass" (
    echo The Liquid Glass UI files were not installed into src\components\liquid-glass.
    goto :fail
)

echo.
echo [3/4] Building the interface ...
call npm run build
if errorlevel 1 goto :fail
popd

echo.
echo [4/4] Building the app ...
call app\Build-Exe.bat nopause
if errorlevel 1 goto :fail_app

echo.
echo All done. Start:  release\BraveOpacity.exe
pause
exit /b 0

:fail
popd
:fail_app
echo.
echo Setup stopped because of the error above.
pause
exit /b 1
