@echo off
rem The entitleforge command. The same commands as on Linux: deployment/linux/entitleforge.
setlocal
set "app=%~dp0.."
set "data=%ProgramData%\EntitleForge"

if /i "%~1"=="setup-code" goto setup_code
if /i "%~1"=="reset-admin" goto reset_admin
echo Usage: entitleforge ^<command^>
echo.
echo   setup-code            Show the code that first-run setup asks for
echo   reset-admin ^<user^>    Create or reset an Administrator (asks for a new password)
echo.
echo Run it from a prompt opened with "Run as administrator".
if "%~1"=="" exit /b 2
if /i "%~1"=="help" exit /b 0
if /i "%~1"=="--help" exit /b 0
exit /b 2

:setup_code
rem Only administrators can open the data folder. Asks Windows for that, in a window of its own.
fltmc >nul 2>&1
if errorlevel 1 (
    powershell.exe -NoProfile -Command "Start-Process -FilePath '%~f0' -ArgumentList 'setup-code --wait' -Verb RunAs"
    exit /b
)
set result=0
if exist "%data%\entitleforge-setup.txt" (
    echo The setup code is:
    echo.
    type "%data%\entitleforge-setup.txt"
    echo.
) else if exist "%data%\licenses.db" (
    echo There is no setup code: an account already exists.
    echo If you can't sign in, use: entitleforge reset-admin ^<user^>
    set result=1
) else (
    echo There is no setup code yet. Is the EntitleForge service running?
    set result=1
)
if /i "%~2"=="--wait" pause
exit /b %result%

:reset_admin
if "%~2"=="" (
    echo Give the user name: entitleforge reset-admin ^<user^>
    exit /b 2
)
fltmc >nul 2>&1
if errorlevel 1 (
    echo Run this from a prompt opened with "Run as administrator".
    exit /b 1
)
rem From here the app finds its own settings, not those of another app in the current folder.
cd /d "%app%"
EntitleForge.Admin.exe "--reset-admin=%~2"
exit /b
