@echo off
setlocal
cd /d "%~dp0"
where msbuild >nul 2>nul
if not errorlevel 1 (
  set "BUILDER=msbuild"
  goto compile
)
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if not exist "%VSWHERE%" goto missing
for /f "usebackq tokens=*" %%i in (`"%VSWHERE%" -latest -products * -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe`) do set "BUILDER=%%i"
if not defined BUILDER goto missing
:compile
"%BUILDER%" DoHConfigurator.csproj /t:Rebuild /p:Configuration=Release /v:minimal
if errorlevel 1 exit /b 1
echo Built: bin\Release\DoHConfigurator.exe
exit /b 0
:missing
echo Install MSBuild and .NET Framework 4.8 Developer Pack.
exit /b 1
