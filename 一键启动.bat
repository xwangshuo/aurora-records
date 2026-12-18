@echo off
setlocal
cd /d "%~dp0"

set "PS_EXE=powershell.exe"
where pwsh.exe >nul 2>nul && set "PS_EXE=pwsh.exe"

echo Starting Student Score Management System...
echo.

%PS_EXE% -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\start-dev.ps1" %*
set "EXIT_CODE=%ERRORLEVEL%"

echo.
if "%EXIT_CODE%"=="0" (
    echo Launcher completed. The backend and frontend remain running in separate windows.
) else (
    echo Startup failed with exit code %EXIT_CODE%. Please check the error message above.
)

pause
endlocal & exit /b %EXIT_CODE%
