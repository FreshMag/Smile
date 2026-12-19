@echo off
setlocal
rem Da PowerShell 7 si erediterebbero i suoi moduli, che Windows PowerShell non sa caricare.
set "PSModulePath="
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\smile.ps1" %*
exit /b %ERRORLEVEL%
