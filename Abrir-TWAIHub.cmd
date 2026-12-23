@echo off
setlocal
set ROOT=%~dp0
set BIN=%ROOT%src\TWAIHub.Studio\bin\Release\net10.0-windows
set DOTNET=%TWAIHUB_DOTNET%
if "%DOTNET%"=="" if exist "%ROOT%sdk\dotnet.exe" set DOTNET=%ROOT%sdk\dotnet.exe
if not "%DOTNET%"=="" (
  for %%I in ("%DOTNET%") do set DOTNET_ROOT=%%~dpI
)
if exist "%BIN%\TWAIHub.Studio.exe" (
  start "" "%BIN%\TWAIHub.Studio.exe"
) else (
  if "%DOTNET%"=="" set DOTNET=dotnet
  start "" "%DOTNET%" "%BIN%\TWAIHub.Studio.dll"
)
