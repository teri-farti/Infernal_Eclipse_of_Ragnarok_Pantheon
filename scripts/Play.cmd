@echo off
setlocal
powershell.exe -NoProfile -Command "if (Get-CimInstance Win32_Process | Where-Object {($_.Name -eq 'dotnet.exe' -or $_.Name -eq 'tModLoader.exe') -and $_.CommandLine -match 'tModLoader\.dll|tModLoader\.exe'}) {exit 1}"
if errorlevel 1 (
  echo Close the other tModLoader session before launching.
  pause
  exit /b 1
)
python "%~dp0start_pack.py" %*
if errorlevel 1 (
  pause
  exit /b 1
)
