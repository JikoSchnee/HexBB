$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
& .venv/Scripts/python.exe -m PyInstaller --noconfirm --log-level WARN --noupx --onedir --name Engine --paths Client --paths Server --exclude-module lcu --collect-all rapidocr_onnxruntime --collect-all onnxruntime --add-data 'Client/names.json;.' --add-data 'Client/faces.npz;.' --add-data 'Client/aram.db;.' --specpath . Packaging/runtime.py
if ($LASTEXITCODE) { throw 'Freeze failed' }
& dist/Engine/Engine.exe --check
if ($LASTEXITCODE) { throw 'Runtime check failed' }
