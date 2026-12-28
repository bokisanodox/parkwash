# Marko (24, TikTok streamer, 50k pratilaca) – "da li me ovo sramoti uživo?"

Iskreno: igra ima dobru ideju i par momenata koji su baš "clip-worthy" (kamion koji istrese smeće, helikopter, meteor sa SAVE odbrojavanjem, CLEAN! ding combo). Ali prije nego što ovo pustim pred 2000 ljudi, evo šta bi me osramotilo. Gledao sam kod da vidim ZAŠTO se dešava, ne nagađam.

---

## 1. Lajkovi neće raditi na streamu (ovo je već jednom puklo na Bomb Run-u)
- `tikkit-game.json:587` – `"events": []`. Igra ne traži lajkove od Tikkita.
- `tikkit-game.json:80-83` + `:579-585` – lajkovi idu preko akcije `like_bar` i pravila "Likes, every 1". To je baš ono što streamer mora ručno namjestiti i što je puklo uživo.
- Nigdje u `Assets/Scripts/Game/` nema `Tikkit.OnEvent` (grep: 0 rezultata).
- **Kako reproducirati:** obriši pravilo "Likes every 1 -> LIKES BAR" (ili ga zaboravi napraviti) → traka lajkova stoji na 0 cijeli stream.
- **Popravak:** `"events": ["likes"]`, u `ParkingGame.OnEnable` dodaj `Tikkit.OnEvent += e => { if (e.type == "likes") AddLikes(e.delta); }`, obriši akciju `like_bar` i default pravilo.

## 2. Setup u Tikkitu je noćna mora
- `tikkit-game.json:90-530` – **45 postavki**. Imena tipa "[emoji] DIRT · Part of every gift's dirt that goes on the wall (%)". Sekcije su glumljene emojijem u imenu umjesto pravog `group` polja.
- Iznosi giftova (`bag_dirt`, `truck_dirt`, `heli_dirt`, `robot_clean`, `fire_clean`, `rain_clean`) su u postavkama, a ja ih želim birati odmah kod akcije.
- Stvari koje su moje lično (veličina/pozicija brojača, boja, naslov, ljestvica, legenda, glasnoća, muzika, FPS, cutscene, profilne) su u Tikkitu umjesto u meniju igre.
- **Popravak:** u Tikkitu ostavi max ~8 postavki u 3–4 `group` sekcije (RUNDA, METEOR & ZATVOR, LAJKOVI, EXPERTS na dnu), sve vizuelno prebaci u pauza meni → SETTINGS.

## 3. Default pravila se sama poništavaju
- `tikkit-game.json:547-555` i `:571-578`: **oba** pravila su "gift 99–999 coina". Jedan gift od 99 coina pokrene i GARBAGE TRUCK (+250.000) i FIRE TRUCK (−250.000). Chat vidi dvije cutscene, a brojač ostane isti. Gledalac misli da je prevaren.
- Nema default pravila za METEOR, SAVE, JAIL, FREE, RAIN, MONSTER – baš ono što je najzabavnije nije spojeno na prvi start.
- **Popravak:** jasna ljestvica: Rose → vreća, 5–98 → robot, 99–498 → kamion, 499–998 → vatrogasci, 1000+ → helikopter, posebni gift → METEOR, drugi posebni → SAVE.

## 4. Ekran pobjede nije za TikTok (9:16)
- `RoundResults.cs:19` i `:87-92` – rezultati su dizajnirani 1920×1080 i samo se smanje (`s = Min(w/1920, h/1080)`). U 1080×1920 prozoru to je `s = 0.5625`: traka od 1080×607 px u sredini, gore i dolje prazno, imena 36 px postanu ~20 px. Na telefonu se ne čita.
- **Popravak:** poseban portretni raspored (TOP HELPERS iznad, TOP DIRTY ispod, statistike u 2×2 mreži) kad je `Screen.height > Screen.width`.

## 5. Tekst preko teksta (vidi se na svakom streamu)
Sve koordinate su u "virtualnim" pikselima (`Hud.Begin`, kraća strana = 1080). Provjereno za 1920×1080 i za default 1280×720 (isto, samo skalirano):
- **SAVE? / RESET! preko brojača:** `SaveEvent.cs:189` crta "SAVE?" na y 215–345, a feed ispod brojača (`DirtCounter.cs:361-379`) je na y ≈ 260–354. Kod udara meteora `SaveEvent.cs:160` pozove `Counter.Added` → isti "+1.234.567 ime" se crta i u feedu (260–354) i ispod "RESET!" (`SaveEvent.cs:244-248`, y 300–530). Dva ista broja jedan preko drugog.
- **Zatvor + turbo:** `Jail.cs:351-362` (y = vh−300 … vh−36) i turbo traka `DirtCounter.cs:385-391` (y = vh−212 … vh−124). Ako sam u zatvoru i neko pošalje turbo: "TURBO 15s thanks X" leži preko mog imena, a traka preko "20S LEFT".
- **Banner preko HOLD odbrojavanja:** `DirtCounter.cs:394` banner je na y 480–600, a HOLD prsten/broj (`WinHold.cs:326-339`) je na 430–810. "RAIN BY X" ili "MUD MONSTER DEFEATED!" (koji se uvijek desi baš kad počne HOLD) prekrije veliki broj.
- **Ljestvica preko legende (16:9):** ljestvica `leaderboard_y` 12% (y≈130) sa 3+3 reda ide do y≈460, legenda `legend_y` 40% počinje na y=432 na istoj lijevoj strani.
- **Ljestvica preko lajkova/feeda (9:16):** u portretu ljestvica je na x 11…~530, feed i LIKES traka su centrirani od x≈280/402 – duže ime se sudara.
- **Popravak:** jedan "layout" za HUD (zone: gore-centar brojač+feed, lijevo ljestvica, desno legenda, dolje statusne trake) i događaji koji se crtaju u sredini moraju sakriti feed ili ga pomaknuti.

## 6. Freeze baš u najvažnijem momentu
- Udar meteora / novi dan / DIRTY ALL zovu `DirtMap.FillExact` (`DirtMap.cs:104-182`): 1.228.800 piksela × 2 Perlin + s default 1.000.000 blata 52 prolaza `Total()` + 3 prolaza dotjerivanja. Izmjerio sam samo te petlje u mono: ~300 ms. Na streamu se vidi trzaj taman kad chat vrišti "RESET".
- Vatrogasci: `FireTruck.cs:249-255` `FinishNow` nema `break` kad `Wash` vrati 0 → do 3000 × krug od 4,5 m (~21.000 piksela) = desetine miliona iteracija u jednom frameu kad je ostalo malo raštrkanog blata.
- **Popravak:** FillExact u korutini / pozadinskoj niti (samo nizovi, bez Unity API-ja), ili unaprijed pripremljena maska; u `FinishNow` dodati `if (got <= 0) misses++; if (misses > 50) break;`.

## 7. "click to play" i bijela tačka na streamu
- `PlayerWasher.cs:411-415` – čim alt-tabnem u OBS / TikTok Live Studio, nasred ekrana piše "click to play" (24 px, bold). Gledaoci to vide.
- `PlayerWasher.cs:407-410` – nišan se crta UVIJEK: preko cutscene, preko ekrana s rezultatima, preko pauze.
- **Popravak:** "click to play" mali u donjem uglu i samo 3 s; nišan ne crtati kad `Cutscene.Playing`, `PauseMenu.IsOpen` ili su rezultati na ekranu.

## 8. Cutscene me zaključaju predugo, i tekst se duplira
- `ParkingGame.cs:476-493` – sa uključenim cutsceneama ide jedna po jedna, `bigQueue` do 20. 20 kamiona × ~8–20 s (`Cutscene.cs:17` MaxTrack 20) = i do par minuta da ne mogu ni hodati (`SetPlayerFrozen(true)`).
- Za vrijeme cutscene `DirtCounter` i dalje crta banner: `GarbageTruck.cs:362` "GARBAGE TRUCK FROM X!" u sredini + `Cutscene.cs:202-203` "GARBAGE TRUCK! from X" dolje. Isti tekst dva puta.
- **Popravak:** ako u redu čeka >2 vozila, cutscene samo za prvo (ili skraćena 3 s); `game.Show` ne zvati kad cutscene igra.

## 9. Stvari koje izgledaju kao bug pred chatom
- **CLEAN ALL dok je čudovište živo:** `ParkingGame.cs:750-767` ne ubije `MudMonster`, a `AllClean` (`:73`) traži `!MonsterAlive`. Brojač pokaže 0, ali HOLD FOR THE WIN ne krene. Opis akcije (`tikkit-game.json:32`) obećava da krene.
- **Meteor koji ne uradi ništa:** `ResetDirt` (`ParkingGame.cs:784-793`) samo dopuni do početnog iznosa. Ako je parking već prljaviji, piše "RESET!" bez broja. Isto DIRTY ALL.
- **Gift tokom ekrana s rezultatima:** sve se odigra, pa `WinHold.cs:215` `DayFill()` sve obriše. Neko pošalje helikopter dok traje "NEW DAY IN 12" → vidi "+1.000.000", pa nestane.
- **Ime se odsiječe:** banner je 96 px bez prelamanja (`DirtCounter.cs:394`); "CLEAN ALL BY " + 20 znakova velikim slovima je ~1700 px, u 9:16 prozoru (1080) se odreže s obje strane.

## 10. Nema indikatora da Tikkit nije spojen
- `Tikkit.Connected` se nigdje ne koristi. Ako upalim igru prije Tikkita ili se Tikkit restartuje, igra izgleda normalno a giftovi ne stižu. Saznam tek kad chat počne pisati "ne radi".
- **Popravak:** mala crvena tačka "TIKKIT OFFLINE" u uglu (samo kad nije spojeno), plus jednom poruka u pauza meniju.

## 11. Sitnice koje se primijete nakon sat vremena
- Pozadinska muzika je petlja od ~49 s (`LoFi.cs`, 16 taktova na 78 BPM) – nakon sat vremena me izludi.
- SOUNDS klizač u pauzi ne radi pouzdano: svaki put kad Tikkit pošalje postavke, `ParkingGame.cs:200` vrati `AudioListener.volume` na Tikkitov "volume".
- `Jail.cs:247` – zatvor se zbraja bez limita. Combo od 300 zatvora × 20 s = 100 minuta.
- Legenda giftova (`GiftLegend.cs:134`) smanji redove da stanu; s 12+ pravila ikone budu ~40 px, a nazivi 17×k px se na telefonu ne čitaju.

## Moja presuda
Ne bih ovo pustio uživo dok se ne riješe: lajkovi (1), default pravila (3), portretni rezultati (4), preklapanja (5), freeze na meteoru (6) i "click to play" (7). Ostalo može u sljedećem updateu.
