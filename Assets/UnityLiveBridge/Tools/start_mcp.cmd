@echo off
setlocal
where py >nul 2>nul
if errorlevel 1 (
  python "%~dp0bridge_server.py" --project "%~dp0..\..\.." %*
) else (
  py -3 "%~dp0bridge_server.py" --project "%~dp0..\..\.." %*
)
pause
