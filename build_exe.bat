@echo off
setlocal
cd /d %~dp0
if not exist .venv\Scripts\activate.bat (
  echo Prvo pokrenite install_and_run.bat.
  pause
  exit /b 1
)
call .venv\Scripts\activate
python -m pip install --upgrade pyinstaller
pyinstaller --noconfirm --clean --windowed --onedir --name ASNesting --collect-all ezdxf --collect-all shapely --collect-all reportlab --collect-all matplotlib main.py
if errorlevel 1 (
  echo GRESKA: PyInstaller nije uspio napraviti aplikaciju.
  pause
  exit /b 1
)
echo.
echo Aplikacija je napravljena u dist\ASNesting\ASNesting.exe
echo Sada instalirajte Inno Setup 6 i pokrenite make_installer.bat.
pause
