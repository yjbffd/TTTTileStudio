@echo off
setlocal
rem Portable .NET SDK lives next to this script, so no system install is needed.
rem Fallback: per-user SDK (%LOCALAPPDATA%\Microsoft\dotnet), then system dotnet.
set "DOTNET=%~dp0_sdk\dotnet\dotnet.exe"
if not exist "%DOTNET%" set "DOTNET=%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe"
if not exist "%DOTNET%" set "DOTNET=%ProgramFiles%\dotnet\dotnet.exe"
if not exist "%DOTNET%" (
  echo [ERROR] dotnet not found. Looked for:
  echo   %~dp0_sdk\dotnet\dotnet.exe
  echo   %LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe
  echo   %ProgramFiles%\dotnet\dotnet.exe
  exit /b 1
)
echo Using dotnet: %DOTNET%
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_NOLOGO=1"

if "%~1"=="publish" goto publish

echo === build (Debug) ===
"%DOTNET%" build "%~dp0src\TTTTileStudio.csproj" -c Debug -p:Platform=x64 -r win-x64
exit /b %ERRORLEVEL%

:publish
echo === publish (Release, framework-dependent: .NET runtime comes from the system) ===
rem NOTE: do NOT set UseXamlCompilerExecutable=false (in-proc XAML compiler breaks with WMC9999)
rem self-contained false = no .NET runtime in the package; apphost shows the official
rem "install .NET Desktop Runtime 8" dialog with a download link when it is missing.
rem WindowsAppSDKSelfContained stays true (WinAppSDK files still ship with the package).
"%DOTNET%" publish "%~dp0src\TTTTileStudio.csproj" -c Release -p:Platform=x64 -r win-x64 --self-contained false
exit /b %ERRORLEVEL%
