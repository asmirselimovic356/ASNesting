# ASNesting – specifikacija profesionalne verzije

## Cilj
ASNesting je desktop alat za pripremu DXF kontura i optimizaciju rasporeda za plazma rezanje. Izlazni DXF je neutralan i namijenjen daljoj obradi u korisnikovom CAM programu. Aplikacija ne generiše G-code.

## Više tipova limova i automatski izbor
Korisnik definiše biblioteku raspoloživih limova. Svaki tip lima sadrži naziv/oznaku, širinu i visinu u mm, materijal, debljinu, raspoloživu količinu i opcionalno cijenu. Margina, razmak i dozvoljene rotacije mogu biti zadani po projektu ili tipu lima.

Optimizer treba razmatrati različite kombinacije formata i količina limova, a ne samo puniti limove zadanim redoslijedom. Primarni cilj je smjestiti sve tražene dijelove uz najmanji broj/trošak limova i najmanji otpad; izbor prioriteta treba biti jasan i podesiv. U obzir uzeti stvarne geometrije, rupe, rotacije, razmake, margine, materijal i debljinu. Prikazati korištene limove po tipu, raspored svakog lima, iskorištenje po limu i ukupno, bruto/neto površinu, otpad i nesmještene dijelove. Po mogućnosti ponuditi alternativne planove. Rezultat je heuristička optimizacija, ne matematička garancija globalnog optimuma.

## PDF izvještaj – uzorak korisnika (3 stranice)
Vizuelni stil treba biti čist, bijela podloga, sive zaobljene trake naslova sekcija, tanke horizontalne linije u tabelama i tehnički crteži rasporeda. Izvještaj treba slijediti strukturu dostavljenog PDF-a:

### Stranica 1 – Summary i Material list
- Zaglavlje sa datumom i logotipom/nazivom ASNesting.
- Naslov „Nesting report“.
- Summary: Number of sheets, Number of parts, Efficiency (%), Cutting length (mm), Nested area (m²).
- Material list: Name, Length [mm], Height [mm], Quantity. Kod više formata prikazati svaki format i količinu.

### Stranica 2 – Layouts i Layout details
- Sekcija Layouts sa grafičkim prikazom svakog rasporeda, jedan prikaz po korištenom limu ili grupi identičnih limova.
- Dijelove označiti Part ID brojem, kao u uzorku.
- Layout details: Sheet dimensions, Quantity, Efficiency, Cutting length.
- Tabela pozicija: Part Id, Part name, Quantity.

### Stranica 3 – Parts list
- Tabela: Part Id, Part name, Quantity, Length [mm], Height [mm], Preview.
- Preview prikazuje malu srazmjernu konturu dijela, ne samo generički pravougaonik kada je dostupna stvarna DXF geometrija.

Dodatno, kada se koristi više limova, izvještaj mora imati detalje za svaki korišteni format i svaki layout. Zbirni podaci moraju biti matematički usklađeni sa pojedinačnim listovima. Koristiti iste nazive polja kao u uzorku ili jasne prevode na bosanski; jezik izvještaja treba biti podesiv.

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
5. DXF izvoz i PDF izvještaj prema dostavljenom uzorku.
6. Testiranje na stvarnim DXF fajlovima i provjera u korisnikovom CAM programu.
