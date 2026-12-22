param([string]$OutputFile="Client/HexBB.exe")
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /codepage:65001 /nologo /target:winexe /platform:x64 /out:$OutputFile /win32icon:Client\Atlas.ico /resource:Client/preview-tab.jpg,preview-tab.jpg /resource:Client/preview-select.jpg,preview-select.jpg /resource:Client/icons.frames,icons.frames /resource:Client/icons.LICENSE,icons.LICENSE /resource:Client/version.txt,version.txt /resource:Client/update.config,update.config /resource:Client\Atlas.ico,Atlas.ico /resource:Client\Atlas.xaml,Atlas.xaml /lib:"$fx\WPF" /r:Client/Velopack.dll,Client/Newtonsoft.Json.dll,System.Net.Http.dll,System.Windows.Forms.dll,System.Drawing.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.Runtime.Serialization.dll Client\App.cs Client\Records.cs Client\Dashboard.cs Client\Room.cs Client\Indicators.cs Client\Release.cs
if ($LASTEXITCODE) { throw 'compile failed' }
