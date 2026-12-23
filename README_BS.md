# ASNesting – Plasma Edition (početna verzija)

ASNesting je početna Windows desktop aplikacija za DXF nesting limova, namijenjena plazma rezanju.

## Funkcije
- Uvoz DXF fajlova i čitanje zatvorenih kontura (LWPOLYLINE, POLYLINE, CIRCLE, ARC/SPLINE kroz ezdxf path gdje je moguće).
- Unos količine za svaku poziciju.
- Unos više formata limova, količina, debljine i materijala.
- Automatsko traženje rasporeda uz rotacije 0/90/180/270 stepeni.
- Parametri kerf-a, razmaka i margine lima.
- PDF izvještaj sa obojenim pozicijama, iskorištenjem, otpadom i procjenom težine.
- Čuvanje projekta u JSON formatu.

## Instalacija na Windows 10/11
1. Instalirati Python 3.11 (64-bit) sa python.org i označiti "Add Python to PATH".
2. Raspakovati ZIP.
3. Pokrenuti `install_and_run.bat`.
4. Za izradu instalacione EXE aplikacije pokrenuti `build_exe.bat`.
   Rezultat će biti u `dist\ASNesting\ASNesting.exe`.

## Važna ograničenja ove početne verzije
- Nesting algoritam je heuristički i koristi mrežu kandidatskih položaja; nije garancija matematički globalnog optimuma.
- DXF treba sadržavati zatvorene, ravne konture u model space-u. Otvorene linije, gravure i složene unutrašnje konture treba provjeriti prije rezanja.
- Težina je procjena iz bruto/neto površine i gustine: čelik 7850, inox 8000, aluminij 2700 kg/m³.
- Ovo nije direktni postprocesor za CNC plazmu i ne generiše G-code. Prije proizvodnje obavezna je provjera rasporeda i tehnologije rezanja.

## Preporučene početne postavke za plazmu
- Kerf: unijeti prema tabeli proizvođača plazme i struji rezanja.
- Razmak: najmanje kerf + tehnološki dodatak koji preporučuje proizvođač.
- Margina: prema stezanju i stanju ivice lima.

## Nadogradnja: nepravilne konture i automatska rotacija
- Nesting koristi stvarne Shapely poligone, uključujući konkavne/nepravilne konture.
- Rotacija se automatski ispituje u koracima koje korisnik bira (npr. 15°, 5° ili 1°).
- Kandidatske pozicije uključuju mrežu i poravnanja uz granice već postavljenih kontura.
- Manji ugaoni korak i manji prostorni korak daju detaljniju pretragu, ali mogu znatno usporiti rad.
