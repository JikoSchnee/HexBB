@echo off
cd /d "%~dp0"
if not exist .venv\Scripts\python.exe (
 python -m venv .venv || exit /b 1
)
.venv\Scripts\python -c "import aiohttp,aiortc,dxcam,psutil,rapidocr_onnxruntime" || .venv\Scripts\python -m pip install -r Client\requirements.txt || exit /b 1
start "HexParty Local" .venv\Scripts\python Server\main.py
start "" Client\HexBB.exe
