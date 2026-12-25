@echo off
rem Builds dist\PacketsPlease.exe. Needs the .NET SDK 8 or newer.
cd /d "%~dp0"
dotnet build src\PacketsPlease -c Release -nologo -v q || exit /b 1
if not exist dist mkdir dist
copy /y src\PacketsPlease\bin\Release\net48\PacketsPlease.exe dist\ >nul || exit /b 1
echo dist\PacketsPlease.exe
