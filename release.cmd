@echo off
setlocal
title HexBB Release - Review changes before publishing
set "GIT_PAGER=cat"
cd /d "%~dp0" || exit /b 1
if exist ".venv\Scripts\python.exe" (
  ".venv\Scripts\python.exe" -X utf8 Packaging\release.py
) else (
  python -X utf8 Packaging\release.py
)
set "result=%errorlevel%"
pause
exit /b %result%
