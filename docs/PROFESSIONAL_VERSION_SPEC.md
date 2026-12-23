# ASNesting – specifikacija profesionalne verzije

## Cilj
ASNesting je desktop alat za pripremu DXF kontura i optimizaciju rasporeda za plazma rezanje. Izlazni DXF mora biti neutralan i pogodan za dalju obradu u korisnikovom CAM programu. Aplikacija ne generiše G-code.

## Više tipova limova i automatski izbor
Korisnik definiše biblioteku raspoloživih limova. Svaki tip lima sadrži:
- naziv/oznaku;
- širinu i visinu u mm;
- materijal i debljinu;
- raspoloživu količinu;
- cijenu po komadu ili cijenu po m² (opciono);
- marginu, minimalni razmak i dozvoljene rotacije (mogu se naslijediti iz projekta).

Optimizer treba da razmatra više kombinacija tipova i količina limova, ne samo da puni limove zadanim redoslijedom. Cilj je minimizirati ukupni trošak/otpad, uz prioritet da se svi traženi dijelovi smjeste. Poređenje mora uzeti u obzir stvarne geometrije kontura, rupe, rotacije, razmake, margine i kompatibilnost materijala/debljine.

Rezultat treba prikazati kao:
- broj korištenih limova po tipu;
- raspored dijelova po svakom limu;
- iskorištenje svakog lima i ukupno iskorištenje;
- bruto površinu, neto površinu dijelova i otpad;
- dijelove koji nisu mogli biti smješteni i razlog;
- alternativne planove, ako se značajno razlikuju po cijeni ili otpadu.

Optimizer mora biti deterministički za iste ulazne podatke i postavke gdje je moguće, te prikazati da je rezultat heuristički, a ne matematički garantovan globalni optimum.

## Geometrija i sigurnost proizvodnje
- Uvoz DXF entiteta iz Model Space-a uz provjeru jedinica i skale.
- Podrška za zatvorene polilinije, lukove, krugove i spline konture kroz pouzdanu aproksimaciju tolerancijom.
- Očuvanje unutrašnjih kontura/otvora.
- Odbijanje ili jasno označavanje otvorenih, samopresijecajućih i neispravnih kontura.
- Provjera sudara i minimalnog razmaka nakon konačnog pozicioniranja.
- Izvoz samo kontura za rezanje na sloju REZANJE; granica lima na posebnom sloju LIM koji se može isključiti u CAM-u.
- Ne prikazivati rezultat kao spreman za rezanje dok validacija geometrije ne prođe.

## PDF izvještaj
PDF treba imati naslovnu/sažetnu stranicu, datum i naziv projekta, materijal/debljinu, zbirne pokazatelje, tabelu korištenih limova, zaseban prikaz svakog lima sa numerisanim pozicijama, tabelu pozicija/količina, bruto/neto/otpad i procenat iskorištenja. Konačan raspored i polja izvještaja uskladiti sa PDF primjerom koji korisnik dostavi.

## Plan razvoja
1. Stabilan model projekta, dijelova i više tipova limova.
2. DXF geometrijska ekstrakcija i validacija.
3. Nesting engine sa višelimnom optimizacijom i testovima sudara.
4. Pregled rasporeda i ručna korekcija.
5. DXF izvoz i PDF izvještaj.
6. Testiranje na stvarnim DXF fajlovima i provjera u korisnikovom CAM programu.
