@echo off
setlocal
cd /d "%~dp0"
set "GODOT=%~1"
if not defined GODOT set "GODOT=godot"
set "LEFT=%~2"
set "RIGHT=%~3"
if not defined LEFT set "LEFT=3"
if not defined RIGHT set "RIGHT=0"
dotnet build ImportedRoundLab.csproj --nologo
if errorlevel 1 (echo Build failed. Please install .NET 8 SDK and Godot .NET 4.7.2. & pause & exit /b 1)
"%GODOT%" --path "." -- --left %LEFT% --right %RIGHT% %4 %5 %6 %7 %8 %9
if errorlevel 1 pause
