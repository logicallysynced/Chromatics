@echo off
REM Builds the full Chromatics solution from the repo root.
REM Usage:
REM   build.cmd           -- Release build
REM   build.cmd Debug     -- Debug build
REM   build.cmd Release   -- explicit Release build
REM
REM Packaging (dotnet publish + vpk pack) is handled by publish.py.
setlocal

set CONFIG=%~1
if "%CONFIG%"=="" set CONFIG=Release

pushd "%~dp0"
dotnet build Chromatics.sln --configuration %CONFIG% --nologo
set EXITCODE=%ERRORLEVEL%

popd
exit /b %EXITCODE%
