# Izrada ASNesting_Setup.exe bez instaliranja Pythona na Vašem računaru

Ovaj projekat sada sadrži GitHub Actions konfiguraciju koja pravi Windows 64-bit instalaciju na Microsoft-hostovanom Windows build računaru. Python se koristi samo na tom udaljenom build računaru, ne na računaru na kojem će ASNesting biti instaliran.

## Potrebno
- GitHub nalog (besplatan je dovoljan za javni repozitorij).
- ZIP paket ASNesting.
- Nije potrebno instalirati Python na računaru za koji pravite ASNesting.

## Koraci
1. Na GitHubu napravite novi repozitorij (repository), npr. `ASNesting`.
2. Raspakujte ovaj ZIP na svom računaru.
3. Učitajte sve fajlove i foldere iz raspakovanog foldera u taj GitHub repozitorij, uključujući skriveni folder `.github`.
4. Otvorite karticu **Actions** u repozitoriju.
5. Izaberite workflow **Build ASNesting Windows installer**.
6. Kliknite **Run workflow** i potvrdite.
7. Sačekajte da se završi uspješno (zeleno).
8. Otvorite završeni workflow run i u dijelu **Artifacts** preuzmite `ASNesting-Windows-Setup`.
9. Raspakujte preuzeti artifact ZIP. Unutra je `ASNesting_Setup.exe`.
10. Pokrenite `ASNesting_Setup.exe` na Windows 10/11 64-bit računaru.

## Napomena
Ovo je postupak za automatsko pravljenje instalacijskog fajla, a ne već kompajlirani EXE. U ovom radnom okruženju nema Windows build okruženja, pa gotov Windows EXE nije moguće direktno kompajlirati ovdje. Prije upotrebe na proizvodnoj plazma mašini obavezno testirati DXF geometriju, kerf, razmake i CNC putanje. Ova verzija ne generiše validiran G-code.
