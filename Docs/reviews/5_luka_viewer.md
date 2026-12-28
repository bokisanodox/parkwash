# Luka (13, gledalac u chatu) – "je l' fora slat giftove?"

ej ovo je kul igra, kad sam poslao kamion i on istresao smeće pravo na streamera umro sam od smijeha, ali neke stvari su mi bile dosadne ili nisam kontao šta se desilo. brat mi je pomogao da nađemo u kodu ZAŠTO je tako.

---

## Šta je BAŠ dobro (nemojte ovo dirati)
- **Kamion za smeće** – unatrag piiip piiip (`GarbageTruck.cs:376`), istrese eksploziju smeća i vreća prema streameru (`GarbageTruck.cs:415-421`), kamera leti (cutscene). TOP.
- **Helikopter** – lebdi i baca vreće 4,5 s, kamera se trese (`Helicopter.cs:146`). top.
- **Meteor + SAVE?** – gori, lebdi, sat odbrojava, zadnjih 10 s pišti i crveni se (`SaveEvent.cs:94-98,194-209`). Svi u chatu viču SAVE. najbolji dio igre.
- **CLEAN! ding** – kad streamer opere mjesto, iskoči CLEAN! i svaki sljedeći ding je viši ton (`StallShine.cs:443-448`). to je satisfying.
- Moja slika iznad vreće koju sam poslao (`ParkingGame.cs:472`) – volim to.

## Šta mi je bilo dosadno ili nisam skontao

### 1. Ruža (vreća) se skoro ne vidi na brojaču
- Vreća je 5.000 (`tikkit-game.json:215`), a parking ima 1.000.000 + zid 500.000 + auti 100.000. To je 0,3%. Brojač se pomakne a ja ne vidim razliku. Gledaj, na 1.600.000 ti "+5,000" ništa ne znači.
- Ideja: kad vreća padne blizu, **blato prsne po ekranu streamera** (mrlje na "kameri" 2 s) – to bi bilo smiješno i svi bi slali ruže. Sad je samo mali `Fx.Burst` (`ParkingGame.cs:555`) i mali shake (`:558`).

### 2. Poslao sam METEOR i ništa se nije desilo??
- Pisalo je "RESET!" ali broj se nije promijenio. Brat kaže: `ParkingGame.cs:784-793` meteor samo vrati parking na početnu prljavštinu, a ako je već bio prljaviji – doda 0. Isto DIRTY ALL.
- To je baš bezveze kad platiš. Neka meteor UVIJEK nešto doda (npr. bar onoliko koliko je početak dana), ili da piše "ALREADY MAX DIRTY".

### 3. Poslao sam helikopter dok je bio ekran "NEW DAY IN 10" i nestalo je
- Pisalo je +1,000,000 pa novi dan i opet obično. `WinHold.cs:215` novi dan sve obriše. a moje ime je onda bilo gore "MOST DIRT" iako ništa nisam uradio. bruh.

### 4. Ružni "dupli" brojevi kad meteor udari
- "RESET!" + "+broj" u sredini, a gore ispod brojača ISTI "+broj" s mojim imenom (`SaveEvent.cs:160,244-248` i `DirtCounter.cs:361-379`). Na telefonu se slijepi u jednu mrlju od teksta.

### 5. Na telefonu ne mogu pročitati pola stvari
- **Ekran s rezultatima** (TOP HELPERS / TOP DIRTY) je napravljen za kompjuter (`RoundResults.cs:19`), na portret streamu je sitna traka u sredini. A to je ekran gdje JA hoću da vidim svoje ime!!
- Imena iznad robota/vreća: `Viewers.cs:396` font je 26% veličine slike, a slika je min 46 px → oko 12 px. Ne vidi se.
- Legenda giftova: imena giftova su 17 px (`GiftLegend.cs:153`) i ako streamer ima puno pravila sve se smanji (`GiftLegend.cs:134`).
- Velika imena se odsijeku: "CLEAN ALL BY XXXXXXXXXXXXXXXXXXXX" je preširoko za portret (`DirtCounter.cs:394`, font 96, bez prelamanja).

### 6. Blatno čudovište je fora, ali izgleda kao da je zalijepljeno
- Nema sjenu i svijetli isto kad pada kiša (`PeracinaMonster.shader:49` ima svoje "sunce", nema ShadowCaster). Oči samo malo klize lijevo-desno (`MudMonster.cs:265`).
- Kad umre samo se smanji za 0,6 s (`MudMonster.cs:228-229`). Hoću da EKSPLODIRA u blato po cijelom ekranu!
- Ako ga streamer ne pere, živi zauvijek (`MudMonster.cs:248`) – mi to volimo, ali onda niko ne zna koliko je "jak" gift.

### 7. Gift koji ne radi ništa
- **SAVE kad nema meteora** – samo nestane (`SaveEvent.cs:57-61`). Ni poruka.
- **FREE kad streamer nije u zatvoru** – ništa (`Jail.cs:263`).
- **TURBO** – zlatni mlaz je kul ali traje 15 s i vidi se samo kad streamer pere. Neka bar piše veliko "TURBO BY LUKA".
- **KIŠA** – kapi se vide samo oko kamere (`Rain.cs:156-161`) i pere polako. Nekad se čini kao da ništa ne radi. Treba munja i grom kad počne, i da se vidi brojač koji pada.

### 8. Pranje – skoro satisfying, fali malo
- Mlaz je super (`PlayerWasher.cs:59-78`, kapljice, prskanje, trzaj pištolja `:218-221`).
- ALI kad streamer brzo maše, ostanu pruge blata jer perač ima limit brzine (`PlayerWasher.cs:233-235`, `wash_rate` 1100/s). Izgleda kao da voda prolazi kroz blato a blato ostane. To je čudno za gledati.
- Fali: blato koje se ljušti u komadima kad ga pogodi (sad su samo sitne čestice `chunks`, max 10, `PlayerWasher.cs:280-281`), pjena, i "šššš" koji se mijenja kad pere prljavo vs čisto (sad je isti zvuk `hiss` `:228-230`).

### 9. Zatvor je smiješan, ali kad ga 20 ljudi pošalje...
- Nema limita (`Jail.cs:247`). Jednom sam vidio da streamer stoji u kavezu 5 min i samo gleda. Bilo je smiješno 30 sekundi, poslije dosadno. Neka bude max npr. 2 min.

### 10. Cutscene za cutscenom
- Kad 10 ljudi pošalje kamion, gledamo 10 cutscena jednu za drugom (`ParkingGame.cs:476-493`), streamer ne može ništa. Prvih par je fora, onda je dosadno. Bolje da dođu 3 kamiona ODJEDNOM u jednoj cutsceni!

## Šta bi me natjeralo da pošaljem VIŠE giftova
1. Moje ime + slika VELIKO u sredini 2 s kad pošaljem nešto veliko (sad je malo ispod brojača, `DirtCounter.cs:361-379`).
2. Blato po ekranu streamera (vreće, čudovište, kamion).
3. "COMBO x5" kad šaljem ruže zaredom.
4. Kruna za #1 TOP DIRTY uživo na ljestvici (ne samo na rezultatima, `RoundResults.cs:192`).
5. Da meteor i DIRTY ALL UVIJEK nešto urade.
6. Rezultati koji se vide na telefonu.

ocjena: 7/10, sa ovim popravkama 10/10!
