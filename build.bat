@echo off
setlocal
set MSBUILD="C:\Program Files\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\MSBuild.exe"
if not exist %MSBUILD% set MSBUILD=msbuild
%MSBUILD% "%~dp0DoHConfigurator.csproj" /p:Configuration=Release /v:minimal
if errorlevel 1 exit /b 1
echo.
echo Built: %~dp0bin\Release\DoHConfigurator.exe
