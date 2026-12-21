@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>nul || (echo Install .NET 8 SDK on the BUILD computer only: https://dotnet.microsoft.com/download/dotnet/8.0 & pause & exit /b 1)
powershell -NoProfile -ExecutionPolicy Bypass -File ".\Get-PresentMon.ps1"
if errorlevel 1 (echo Could not download PresentMon. & pause & exit /b 1)
dotnet publish AphroditePremium.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
if errorlevel 1 (echo Build failed. & pause & exit /b 1)
echo.
echo EXE: %CD%\bin\Release\net8.0-windows\win-x64\publish\AphroditePremium.exe
pause
