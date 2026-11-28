@echo off
setlocal EnableExtensions

cd /d "%~dp0"

set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if not exist "%VSWHERE%" (
  echo vswhere.exe not found: "%VSWHERE%"
  exit /b 1
)

set "MSBUILD="
for /f "usebackq delims=" %%I in (`"%VSWHERE%" -products * -latest -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe`) do (
  if not defined MSBUILD set "MSBUILD=%%I"
)

if not defined MSBUILD (
  echo MSBuild.exe was not found.
  exit /b 1
)

echo MSBuild: "%MSBUILD%"

"%MSBUILD%" "%~dp0TrayPerfmon.slnx" /restore /t:Build /p:Configuration=Release /m /v:m
if errorlevel 1 exit /b 1

copy /y "%~dp0bin\Release\TrayPerfmon.msi" "%~dp0TrayPerfmon.msi" >nul
if errorlevel 1 exit /b 1

echo Created "%~dp0TrayPerfmon.msi"
exit /b 0
