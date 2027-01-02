@echo off
REM Runs the Chromatics unit test suite from the repo root.
REM Usage:
REM   test.cmd            -- Release, minimal output
REM   test.cmd Debug      -- Debug configuration
REM   test.cmd Release    -- explicit Release configuration
REM A run that hangs is stopped after 15 minutes.
setlocal
set TESTINGPLATFORM_TELEMETRY_OPTOUT=1

set CONFIG=%~1
if "%CONFIG%"=="" set CONFIG=Release

pushd "%~dp0"
dotnet test --project Chromatics.Tests\Chromatics.Tests.csproj --configuration %CONFIG% --timeout 15m
set EXITCODE=%ERRORLEVEL%
popd
exit /b %EXITCODE%
