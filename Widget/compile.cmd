@echo off
cd /d "%~dp0"
call S:\CPP\VC\Auxiliary\Build\vcvars64.bat
cl /nologo /std:c++20 /bigobj /EHsc /MD /Igen /DWINAPI_FAMILY=WINAPI_FAMILY_APP main.cpp /Fe:App\HexPartyWidget.exe /link /APPCONTAINER /SUBSYSTEM:WINDOWS /LIBPATH:"%VCToolsInstallDir%lib\x64\store" windowsapp.lib
