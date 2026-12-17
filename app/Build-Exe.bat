@echo off
setlocal
cd /d "%~dp0"
title Brave Opacity - build the app

rem Uses the C# compiler that is already part of Windows (.NET Framework 4).
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo Could not find the .NET Framework 4 compiler on this PC.
    goto :fail
)

rem The WebView2 SDK (a NuGet package) is downloaded once into app\lib.
set "SDK=%~dp0lib\webview2"
if not exist "%SDK%\Microsoft.Web.WebView2.nuspec" (
    echo Downloading the WebView2 SDK from nuget.org ...
    if not exist "%~dp0lib" mkdir "%~dp0lib"
    powershell -NoProfile -ExecutionPolicy Bypass -Command "[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12; Invoke-WebRequest -UseBasicParsing -Uri 'https://www.nuget.org/api/v2/package/Microsoft.Web.WebView2' -OutFile '%~dp0lib\webview2.zip'; Expand-Archive -Force -Path '%~dp0lib\webview2.zip' -DestinationPath '%SDK%'"
    if errorlevel 1 (
        echo Could not download the WebView2 SDK. Check the internet connection and try again.
        goto :fail
    )
)

set "WV_CORE="
set "WV_WF="
set "WV_LOADER="
set "ARCH=win-x64"
if /i "%PROCESSOR_ARCHITECTURE%"=="x86" if not defined PROCESSOR_ARCHITEW6432 set "ARCH=win-x86"

for /f "delims=" %%F in ('dir /s /b "%SDK%\Microsoft.Web.WebView2.Core.dll" ^| findstr /i "net462"') do set "WV_CORE=%%F"
for /f "delims=" %%F in ('dir /s /b "%SDK%\Microsoft.Web.WebView2.WinForms.dll" ^| findstr /i "net462"') do set "WV_WF=%%F"
for /f "delims=" %%F in ('dir /s /b "%SDK%\WebView2Loader.dll" ^| findstr /i "\\%ARCH%\\"') do set "WV_LOADER=%%F"

if not defined WV_CORE echo Microsoft.Web.WebView2.Core.dll was not found in the SDK.
if not defined WV_WF echo Microsoft.Web.WebView2.WinForms.dll was not found in the SDK.
if not defined WV_LOADER echo WebView2Loader.dll was not found in the SDK.
if not defined WV_CORE goto :fail
if not defined WV_WF goto :fail
if not defined WV_LOADER goto :fail

set "OUT=%~dp0..\release"
if not exist "%OUT%" mkdir "%OUT%"

echo Building BraveOpacity.exe ...
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /out:"%OUT%\BraveOpacity.exe" /win32icon:BraveOpacity.ico /win32manifest:app.manifest /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /reference:"%WV_CORE%" /reference:"%WV_WF%" BraveOpacity.cs
if errorlevel 1 (
    echo.
    echo The build failed. Please send the error messages above.
    goto :fail
)

copy /y "%WV_CORE%" "%OUT%\" >nul
copy /y "%WV_WF%" "%OUT%\" >nul
copy /y "%WV_LOADER%" "%OUT%\" >nul

if exist "%~dp0..\ui\dist\index.html" (
    xcopy /e /i /y "%~dp0..\ui\dist" "%OUT%\ui" >nul
) else (
    echo The interface has not been built yet. Run Setup.bat first.
    goto :fail
)

echo.
echo Done: %OUT%\BraveOpacity.exe
if /i not "%~1"=="nopause" pause
exit /b 0

:fail
if /i not "%~1"=="nopause" pause
exit /b 1
