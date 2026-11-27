@echo off
setlocal
if not exist bin\TimePilot.exe (
    call build.bat
    if errorlevel 1 exit /b 1
)
start "" "bin\TimePilot.exe"
endlocal
