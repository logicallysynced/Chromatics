@echo off
REM Runs the Chromatics unit test suite from the repo root.
REM Usage:
REM   test.cmd            -- Release, minimal output
REM   test.cmd Debug      -- Debug configuration
REM   test.cmd Release    -- explicit Release configuration
setlocal

set CONFIG=%~1
if "%CONFIG%"=="" set CONFIG=Release

pushd "%~dp0"
dotnet test --project Chromatics.Tests\Chromatics.Tests.csproj --configuration %CONFIG%
set EXITCODE=%ERRORLEVEL%
dotnet test --project Chromatics.RgbNet4\Chromatics.RgbNet4.csproj --configuration %CONFIG%
if not %ERRORLEVEL%==0 set EXITCODE=1
popd
exit /b %EXITCODE%
