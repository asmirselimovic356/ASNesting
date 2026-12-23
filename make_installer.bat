@echo off
setlocal
cd /d %~dp0
if not exist dist\ASNesting\ASNesting.exe (
  echo Prvo pokrenite build_exe.bat.
  pause
  exit /b 1
)
set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not exist "%ISCC%" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if not exist "%ISCC%" (
  echo Nije pronadjen Inno Setup 6.
  echo Instalirajte Inno Setup 6 sa https://jrsoftware.org/isinfo.php
  pause
  exit /b 1
)
"%ISCC%" ASNesting.iss
if errorlevel 1 (
  echo GRESKA pri pravljenju instalacije.
  pause
  exit /b 1
)
echo.
echo Instalacija je napravljena u installer\ASNesting_Setup.exe
pause
