@echo off
setlocal

set "APP=%~dp0dist\opencode-session.exe"

if not exist "%APP%" (
    echo The launcher has not been built yet.
    echo Run build.ps1 first.
    pause
    exit /b 1
)

echo Creating a safe workspace copy of the OpenCode database...
start "" /wait "%APP%" --refresh-snapshot

if errorlevel 1 (
    echo.
    echo Snapshot refresh failed.
    echo Details: %~dp0data\last-refresh-error.txt
    pause
    exit /b 1
)

echo.
echo Snapshot refreshed successfully.
echo Copy: %~dp0data\opencode-snapshot.db
pause
exit /b 0
