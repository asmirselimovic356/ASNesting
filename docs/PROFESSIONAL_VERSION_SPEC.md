# ASNesting – specifikacija profesionalne verzije

## Cilj
ASNesting je desktop alat za pripremu DXF kontura i optimizaciju rasporeda za plazma rezanje. Izlazni DXF je neutralan i namijenjen daljoj obradi u korisnikovom CAM programu. Aplikacija ne generiše G-code.

## Više tipova limova i automatski izbor
Korisnik definiše biblioteku raspoloživih limova. Svaki tip lima sadrži naziv/oznaku, širinu i visinu u mm, materijal, debljinu, raspoloživu količinu i opcionalno cijenu. Margina, razmak i dozvoljene rotacije mogu biti zadani po projektu ili tipu lima.

Optimizer treba razmatrati različite kombinacije formata i količina limova, a ne samo puniti limove zadanim redoslijedom. Primarni cilj je smjestiti sve tražene dijelove uz najmanji broj/trošak limova i najmanji otpad; izbor prioriteta treba biti jasan i podesiv. U obzir uzeti stvarne geometrije, rupe, rotacije, razmake, margine, materijal i debljinu. Prikazati korištene limove po tipu, raspored svakog lima, iskorištenje po limu i ukupno, bruto/neto površinu, otpad i nesmještene dijelove. Po mogućnosti ponuditi alternativne planove. Rezultat je heuristička optimizacija, ne matematička garancija globalnog optimuma.

## PDF izvještaj – obavezni zahtjevi korisnika
PDF mora biti jednostavan, pregledan i praktičan za rad pored CNC mašine. Najvažniji dio izvještaja je **crtež svakog složenog lima sa jasno upisanim rednim brojevima pozicija i legendom ispod crteža**.

### Obavezno za svaki korišteni lim
1. Veliki, čitljiv tehnički prikaz lima sa svim složenim konturama u stvarnom međusobnom rasporedu.
2. Svaka pozicija na crtežu mora imati jasno vidljiv redni broj (Part ID), postavljen unutar konture kada ima mjesta; u malim dijelovima broj se postavlja uz konturu sa pokaznom linijom ili drugim čitljivim načinom.
3. Brojevi na crtežu moraju se jednoznačno poklapati sa legendom/tabelom odmah ispod tog crteža.
4. Legenda mora sadržavati najmanje: **Redni broj | Naziv pozicije (naziv DXF fajla ili naziv koji korisnik zada) | Količina**. Po potrebi dodati dimenzije.
5. Brojevi moraju biti stabilni i dosljedni kroz cijeli projekat i PDF; ista pozicija uvijek ima isti ID na svim limovima, osim ako korisnik izričito izabere ID po pojedinačnom komadu.
6. Kada se ista pozicija ponavlja više puta na jednom limu, svaki komad nosi isti ID pozicije; legenda prikazuje ukupan broj komada te pozicije na tom limu. Zbirna parts lista prikazuje ukupnu traženu i smještenu količinu.
7. U izvještaju jasno prikazati iskorištenost tog lima i ukupnu iskorištenost, kako bi operater mogao brzo procijeniti raspored.
8. Ako se koristi više limova, svaki lim mora imati vlastiti numerisani crtež i vlastitu legendu. Ne smije se izostaviti nijedan korišteni lim.


### Obavezni grafički prikaz svakog lima (prema PDF uzorku)
Za svaki layout PDF mora prikazati stvarni pravougaoni lim i **stvarne DXF konture svih pozicija nacrtane unutar lima na njihovim izračunatim mjestima i orijentacijama**. Ne koristiti simboličke blokove, apstraktne oznake, tekstualni prikaz ili samo tabelu. Crtež mora pokazivati granicu lima i kompletan raspored dijelova proporcionalno i dovoljno veliko za čitanje pri štampi.
- Svaka nacrtana instanca dijela mora imati redni broj pozicije upisan unutar konture kad god je moguće; za male konture broj se smješta uz konturu tankom pokaznom linijom, bez preklapanja.
- Ispod svakog crteža ide zasebna legenda za taj lim: redni broj, naziv/oznaka pozicije i broj komada te pozicije na tom konkretnom limu.
- Crtež i legenda moraju se generisati iz istih podataka stvarnog nesting rezultata.
- Ako se isti layout ponavlja na više identičnih limova, navesti koliko limova predstavlja; količina u legendi je količina na jednom takvom limu.

### Važno pravilo za količinu u legendi pojedinačnog lima
Količina u legendi ispod crteža **uvijek predstavlja broj komada te pozicije koji se fizički nalaze baš na tom prikazanom limu**, a ne ukupnu količinu iz cijelog projekta.

Primjer:
- Na limu 1: pozicija 1 = 5 komada; legenda ispod lima 1 mora pisati „1 | Naziv pozicije | 5“.
- Na limu 2: pozicija 1 = 7 komada; legenda ispod lima 2 mora pisati „1 | Naziv pozicije | 7“.
- Ako pozicije nema na određenom limu, ne prikazuje se u legendi tog lima.

Svaki crtež lima ima svoju zasebnu legendu i količine se računaju iz stvarno raspoređenih instanci na tom limu. Zbirna tabela projekta može dodatno prikazati ukupne količine, ali se ona ne smije koristiti umjesto lokalne legende svakog lima.

### Struktura izvještaja
- **Summary:** broj limova, broj dijelova/komada, iskorištenost, ukupna dužina rezanja, površina dijelova i otpad.
- **Material list:** format lima (dužina, visina), materijal/debljina i količina.
- **Layouts:** jedan ili više prikaza svakog korištenog lima, sa ID oznakama na konturama.
- **Layout details:** dimenzije lima, količina identičnih layouta, iskorištenost, dužina rezanja.
- **Legenda ispod svakog layouta:** Redni broj, naziv pozicije, broj komada na tom limu (i po potrebi dimenzije).
- **Parts list:** ukupni ID, naziv, tražena količina, smještena količina, dimenzije i mala srazmjerna slika stvarne DXF konture.

### Vizuelni stil
Bijela podloga, sive trake naslova sekcija, tanke horizontalne linije tabela, jasan tehnički crtež i font čitljiv pri štampanju. Ne zatrpavati izvještaj suvišnim ukrasima. Prioritet je da operater može bez zabune prepoznati svaku poziciju i označiti je kredom na stolu mašine.

## Geometrija i sigurnost proizvodnje
- Uvoz DXF entiteta iz Model Space-a uz provjeru jedinica i skale.
- Podrška za zatvorene polilinije, lukove, krugove i spline konture kroz kontrolisanu aproksimaciju.
- Očuvanje unutrašnjih kontura/otvora.
- Odbijanje ili jasno označavanje otvorenih, samopresijecajućih i neispravnih kontura.
- Provjera sudara i minimalnog razmaka nakon konačnog pozicioniranja.
- Izvoz kontura za rezanje na sloju REZANJE; granica lima na posebnom sloju LIM koji se može isključiti u CAM-u.
- Ne prikazivati rezultat kao spreman za rezanje dok validacija geometrije ne prođe.

## Plan razvoja
1. Stabilan model projekta, dijelova i više tipova limova.
2. DXF geometrijska ekstrakcija i validacija.
3. Nesting engine sa višelimnom optimizacijom i testovima sudara.
4. Pregled rasporeda i ručna korekcija.
5. DXF izvoz i PDF izvještaj prema obaveznim zahtjevima iznad.
6. Testiranje na stvarnim DXF fajlovima i provjera u korisnikovom CAM programu.
