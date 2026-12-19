@echo off
setlocal
rem PowerShell 7 would pass on its own modules, which Windows PowerShell can't load.
set "PSModulePath="
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\smile.ps1" %*
exit /b %ERRORLEVEL%
