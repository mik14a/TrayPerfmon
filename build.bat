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

set "SRC=%~dp0bin\Release\net10.0-windows"
set "STAGE=%~dp0bin\Release\portable\TrayPerfmon"
if exist "%~dp0bin\Release\portable" rmdir /s /q "%~dp0bin\Release\portable"
mkdir "%STAGE%"
if errorlevel 1 exit /b 1

for %%F in (
  TrayPerfmon.exe
  TrayPerfmon.dll
  TrayPerfmon.deps.json
  TrayPerfmon.runtimeconfig.json
  TrayPerfmon.Plugin.dll
  TrayPerfmon.Plugin.CpuGraph.dll
  TrayPerfmon.Plugin.CpuGrid.dll
  TrayPerfmon.Plugin.DiskQueueMonitor.dll
  TrayPerfmon.Plugin.MemoryMeter.dll
  TrayPerfmon.Plugin.NetworkGraph.dll
  TrayPerfmon.Plugin.GpuMemory.dll
  TrayPerfmon.Plugin.GpuUsage.dll
) do (
  copy /y "%SRC%\%%F" "%STAGE%\" >nul
  if errorlevel 1 exit /b 1
)

if exist "%~dp0TrayPerfmon.7z" del /f /q "%~dp0TrayPerfmon.7z"

set "ZIP="
where 7za >nul 2>&1 && set "ZIP=7za"
if not defined ZIP where 7z >nul 2>&1 && set "ZIP=7z"
if not defined ZIP if exist "%ProgramFiles%\7-Zip\7z.exe" set "ZIP=%ProgramFiles%\7-Zip\7z.exe"
if not defined ZIP (
  echo 7za/7z was not found.
  exit /b 1
)

"%ZIP%" a -t7z -m0=lzma -mx=9 -mfb=64 -md=32m -ms=on -mmt=%NUMBER_OF_PROCESSORS% "%~dp0TrayPerfmon.7z" "%STAGE%"
if errorlevel 1 exit /b 1

echo Created "%~dp0TrayPerfmon.msi"
echo Created "%~dp0TrayPerfmon.7z"
exit /b 0
