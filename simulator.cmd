@echo off
cd /d "%~dp0"
tasklist /fi "imagename eq HEXGangUp.exe" | find /i "HEXGangUp.exe" >nul || start "" "Client/HEXGangUp.exe" --scan
start "" ".venv/Scripts/pythonw.exe" "Simulator/select_ui.py"
