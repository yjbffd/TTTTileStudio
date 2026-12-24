@echo off
cd /d "%~dp0"
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /win32icon:"%~dp0..\assets\app.ico" ^
  /out:"%~dp0..\assets\Tile.exe" /r:System.dll "%~dp0TileLauncher.cs"
if errorlevel 1 (
  echo COMPILE_FAIL
  exit /b 1
)
echo COMPILE_OK
