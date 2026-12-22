$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$version=(Get-Content Client/version.txt -Raw).Trim()
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid version'}
# Velopack requires >= 0.0.1. Reserve patch + 1 for the 0.0.x series.
$packageVersion=$version
if($version -match '^0[.]0[.]([0-9]+)$') { $packageVersion='0.0.'+([int]$Matches[1]+1) }
dotnet tool install vpk --tool-path .tools --version 1.2.161
if($LASTEXITCODE){throw 'vpk installation failed'}
nuget install Velopack -Framework net472 -Version 1.2.161 -OutputDirectory build/packages -Source https://api.nuget.org/v3/index.json -NonInteractive
if($LASTEXITCODE){throw 'NuGet restore failed'}
Copy-Item build/packages/Velopack.1.2.161/lib/net472/Velopack.dll Client
Copy-Item build/packages/Newtonsoft.Json.13.0.4/lib/net45/Newtonsoft.Json.dll Client
python -m venv .venv
& .venv/Scripts/python.exe -m pip install -r Client/requirements.txt pyinstaller==6.22.3
if($LASTEXITCODE){throw 'Python dependencies failed'}
& .venv/Scripts/python.exe -c "import sqlite3; sqlite3.connect('Client/aram.db').execute('create table if not exists cn(k text primary key,v text)')"
& ./Packaging/freeze.ps1
& ./build.ps1 -OutputFile dist/HexBB.exe
& "$env:windir/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /win32icon:Client\Atlas.ico /r:System.Windows.Forms.dll /out:dist\Uninstall.exe Packaging\Uninstall.cs
if($LASTEXITCODE){throw 'Uninstall launcher compilation failed'}
Copy-Item Client/Velopack.dll,Client/Newtonsoft.Json.dll,Client/icons.LICENSE,LICENSE dist
& .tools/vpk.exe pack --packId HexBB --packVersion $packageVersion --packDir dist --mainExe HexBB.exe --packTitle HexBB --icon Client/Atlas.ico --outputDir Releases
if($LASTEXITCODE){throw 'Velopack packaging failed'}
if(!(Test-Path Releases/releases.win.json) -or !(Test-Path Releases/*Setup.exe)){throw 'Missing release files'}
Rename-Item -LiteralPath Releases/HexBB-win-Setup.exe -NewName "HexBB-$version-windows-setup.exe"
