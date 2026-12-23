# Kako napraviti ASNesting_Setup.exe na Windows računaru

Ovaj paket sadrži pripremu za izradu pravog Windows instalera. Izvršni Windows `.exe` installer nije moguće pouzdano kompajlirati iz ovog Linux okruženja; zato se završna izrada radi na Windows 10/11 računaru.

1. Raspakujte cijeli folder `ASNesting`.
2. Instalirajte Python 3.11 (64-bit) i označite **Add Python to PATH**.
3. Pokrenite `install_and_run.bat` da instalirate biblioteke i provjerite aplikaciju.
4. Pokrenite `build_exe.bat`. Time se pravi `dist\\ASNesting\\ASNesting.exe`.
5. Instalirajte **Inno Setup 6**: https://jrsoftware.org/isinfo.php
6. Pokrenite `make_installer.bat`.
7. Gotov instalacijski fajl je `installer\\ASNesting_Setup.exe`.

Napomena: Ovo je razvojna/prototipna aplikacija. Prije korištenja u proizvodnji obavezno provjeriti uvoz stvarnih DXF fajlova, konture, razmake, kerf i rezultate na testnim limovima. Nije zamjena za provjeru CNC programa na kontroleru.
