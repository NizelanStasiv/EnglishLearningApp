@echo off
rem Builds the changed code and starts the app. Double-click this file.
setlocal
cd /d "%~dp0"

where dotnet >nul 2>nul
if errorlevel 1 (
    echo The .NET 10 SDK is not installed. Get it from https://dotnet.microsoft.com/download
    pause
    exit /b 1
)

echo Building the app...
dotnet build src\EnglishLearningApp.Desktop -p:Platform=x64 -v quiet -nologo
if errorlevel 1 (
    echo.
    echo The build failed. If the app is already open, close it and try again.
    pause
    exit /b 1
)

start "" "src\EnglishLearningApp.Desktop\bin\x64\Debug\net10.0-windows10.0.22621.0\EnglishLearningApp.Desktop.exe"
