@echo off
setlocal
cd /d "%~dp0"
set "GODOT=%~1"
if not defined GODOT set "GODOT=godot"
set "LEFT=%~2"
set "RIGHT=%~3"
if not defined LEFT set "LEFT=3"
if not defined RIGHT set "RIGHT=0"
rem Use installed Godot 4.7.2 .NET (Mono) and .NET 8. This lab is independent.
"%GODOT%" --path "%~dp0" -- --data "%~dp0private-data" --left %LEFT% --right %RIGHT%
if errorlevel 1 pause
