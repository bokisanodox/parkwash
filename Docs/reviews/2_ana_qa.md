# Ana (31, QA) – izvještaj o greškama

Pristup: pročitala sam sav kod i za svaku putanju izračunala šta se dešava s bajtovima (`DirtMap.Unit` = 255 bajtova = 1 na brojaču). Kompajlirala sam sve skripte s mono `mcs` protiv stubova: **0 grešaka** (samo neiskorištene varijable: `GiftLegend.cs:120`, `RoundResults.cs:88`, `PlayerWasher.cs:116`, `FireTruck.cs:39`, `Helicopter.cs:24`, `Leaderboard.cs:19`). Unity nisam pokretala, pa su vremena procjene.

Oznake: **[TAČNOST]** = iznos nije onaj koji je obećan, **[ZAGLAVI]** = stanje iz kojeg se igra ne izvuče sama, **[UTRKA]** = dva događaja u isto vrijeme.

---

## A. Tačnost iznosa

### A1 [TAČNOST] Plaćeni giftovi se tiho bacaju (limiti redova)
- `ParkingGame.cs:353` `n = Clamp(amount, 1, 300)`; `:360` vreće samo dok `mudQueue.Count < 300`; `:363` roboti `< 50`; `:372/375/409` kamion/heli/vatrogasci `bigQueue.Count < 20`; `SaveEvent.cs:54` meteori `< 20`; `MudMonster.cs:24` čudovišta `< 20`; `Rain.cs:36` kiše `< 50`.
- **Repro:** pošalji 25 helikoptera u 10 s (ili jedan TkAction `helicopter` s amount 25). Odigra se 20, 5 nestane bez traga; ni brojač, ni ljestvica, ni poruka.
- **Popravak:** umjesto ograničenog reda držati brojač (`pendingHeli += n`, uz ime), nikad ne odbacivati. Ako baš mora limit, pokazati "+5 U REDU" i reći u chat.

### A2 [TAČNOST] Traka lajkova guta lajkove
- `ParkingGame.cs:705-711`: najviše 20 punjenja po pozivu, ostatak `LikesNow %= LikesGoal` se baci.
- **Repro:** `likes_goal = 1` (dozvoljeno, `tikkit-game.json:263`), stigne batch od 50 lajkova → 20 × `likes_dirt`, 30 nestane.
- **Popravak:** `long fills = LikesNow / LikesGoal; LikesNow -= fills * LikesGoal;` pa jedan poziv s `units * fills` (ne petlja).

### A3 [TAČNOST] Robot ne očisti "exactly" koliko piše
- `HelperBot.cs:137` `dieAt = now + 90`, `:149` kad istekne → `Destroy`, a ostatak `budget` propadne. Robot traži blato samo `DirtiestNear(PlayerPos, 16f)` (`:160`), 60 nasumičnih tačaka.
- **Repro:** očisti sve oko sebe u krugu 16 m, ostavi blato na drugom kraju parkinga, pošalji robota → 90 s se vrti oko tebe i nestane s ~0 očišćenog. Legenda (`GiftLegend.cs:90`) i opis (`tikkit-game.json:12`) kažu "−20K".
- **Popravak:** kao `FireTruck.FinishNow`: kad istekne vrijeme, ostatak skinuti s najprljavijih mjesta po cijelom parkingu (pa auti, pa overflow); traženje proširiti na cijeli parking kad je okolina čista.

### A4 [TAČNOST] Prvi dan ne poštuje postavke streamera
- `ParkingGame.cs:269` `DayFill()` u `Start()` se izvrši s ugrađenim defaultima (`Cfg`, `:21-25`), a postavke iz Tikkita stignu tek kad se WebSocket spoji (`Tikkit.cs:150`, asinhrono, uvijek poslije prvog framea). `LoadSettings` (`:170`) ne puni parking ponovo.
- **Repro:** u Tikkitu `day_dirt = 200000` → prva runda ima 1.000.000 + 500.000 + 100.000.
- **Popravak:** prvi `OnSettings` → ako se runda još nije "dirala" (niko nije prao ni giftao), ponovo `DayFill()`; ili sačekati postavke najviše 3 s prije prvog punjenja.

### A5 [TAČNOST] StallShine briše debelo blato gledalaca
- `StallShine.cs:384-391`: mjesto je "čisto" kad < 2% PIKSELA ima blata; tada `ClearRect` skine SVE, bez obzira na debljinu. Piksel može imati do 65.535 bajtova (`DirtMap.MaxPerPixel`).
- **Repro:** kamion/helikopter na skoro punom parkingu pravi debele slojeve (`SplatFast`/`AddDirtExact` s `MaxPerPixel`). Isperi mjesto dok ne ostane ~70 piksela (2% od 48×80) debelog blata → 70 × 65.535 / 255 ≈ 18.000 jedinica nestane odjednom i upiše se streameru kao "YOU CLEANED".
- **Popravak:** uz postotak piksela tražiti i da je zbroj bajtova na mjestu < npr. 2% jednog sloja (`3840 × 255 × 0.02`).

### A6 [TAČNOST] Iznos akcije vs. broj ponavljanja
- `ParkingGame.cs:353`: `TkAction.amount` se tretira kao BROJ PONAVLJANJA. Po pravilu vlasnika iznos se bira kod akcije (Ice Scrape). Ako streamer kod "GARBAGE TRUCK" upiše 250000 → `Clamp(…,300)` → 20 kamiona (red) = 5.000.000.
- **Popravak:** dogovoriti ugovor s developerom Tikkita i napisati ga u `desc` svake akcije; bolje: amount = tačne jedinice (truck: 250000), broj ponavljanja dolazi iz comboa.

### A7 [TAČNOST] Brojevi iznad 16.777.216 nisu tačni
- `ParkingGame.cs:72` `DirtLeft` je `float`; `DirtCounter.cs:153/161` primaju `float amount`. Postavke dozvoljavaju 5M + 5M + 10M = 20M samo na početku dana.
- **Repro:** `cars_dirt=10000000`, `day_dirt=5000000`, `wall_dirt=5000000`, DIRTY ALL → feed i brojač zaokruženi na parni broj (float ima 24 bita mantise).
- **Popravak:** `DirtLeft` kao `long`/`double`, `Added/Cleaned(long)`.

### A8 [TAČNOST] Sitni gubici
- Igrač: `PlayerWasher.cs:316-320` – ako je u 0,4 s očišćeno < 1, `cleaned = 0` se resetuje bez prijave → "YOU CLEANED" je malo manji od stvarnog.
- `GarbageTruck.cs:444-445`: ako `Topup` ne smjesti ostatak `budget % 255`, taj ostatak (<1 jedinica) se izgubi (`budget / Unit` reže).
- `LikesCleanNow` (`ParkingGame.cs:727-744`) ne pere zid ni smeće; banner kaže "LIKES CLEAN 10K" (`:743`) čak i kad je očišćeno manje. Banner treba pokazati `u`, ne `units`.
- Rezultati: `DirtCounter.cs:155` ne upisuje LIKES u ljestvicu → "DIRT ADDED" (`WinHold.cs:256`) ne uključuje blato od lajkova.

### A9 Opisi ne odgovaraju kodu
- `wall_share`/`car_share` ("every gift's dirt", `tikkit-game.json:156,165`) se ne primjenjuju na lajkove (`ParkingGame.cs:719`), čudovište (`MudMonster.cs:217`) ni meteor.
- Kiša i vatrogasci "or all dirt if there is less" (`tikkit-game.json:17,22`) ne peru zid ni smeće (`Rain.cs:79-100`, `FireTruck.cs:149,233`) – kad ostane samo zid, odu s manje.
- Čudovište (`MudMonster.cs:248`) nema maksimalno trajanje – iznos zavisi od toga koliko brzo streamer pere. To nije "tačan iznos" za gledaoca; prijedlog: `monster_rate × max_seconds` kao gornja granica i prikaz "do 600K".

---

## B. Utrke i zaglavljena stanja

### B1 [UTRKA] Sve što stigne za vrijeme pobjede/rezultata se obriše
- `WinHold.cs:179-219` dok `celebrating` (2,5 s + `results_seconds`), `ParkingGame.Act` (`:351`) normalno izvršava sve. Na kraju `WinHold.cs:215` `DayFill()` postavi parking TAČNO na početni iznos.
- Ljestvica je očišćena u `Win()` (`WinHold.cs:266`), pa ti giftovi završe u ljestvici SLJEDEĆE runde kao "MOST DIRT", iako nisu imali efekt.
- Isto: meteor (`SaveEvent.cs:70` ne gleda `winHold.Busy`), CLEAN ALL, čudovište (nastavi pljuvati preko rezultata), kiša, roboti.
- **Repro:** pobijedi, za vrijeme "NEW DAY IN …" pošalji helikopter → "+1.000.000" u feedu, novi dan krene s tačno 1.600.000.
- **Popravak:** dok je `winHold.Busy`, akcije stavljati u red i pustiti poslije `DayFill`; `SaveEvent.Begin` čeka `!Busy`.

### B2 [UTRKA] Meteor za vrijeme HOLD FOR THE WIN
- HOLD (`hold_seconds` 30) je kraći od SAVE (`save_seconds` 60). Meteor sleti dok je parking čist → HOLD teče dalje i pobijedi se dok meteor lebdi; udar se desi tokom rezultata (B1) ili poslije novog dana (`ResetDirt` doda 0, piše "RESET!").
- **Popravak:** dok meteor lebdi, HOLD pauzirati (ili ne dozvoliti pobjedu dok `saveEvent.Busy`).

### B3 [ZAGLAVI] CLEAN ALL + živo čudovište
- `ParkingGame.cs:750-767` ne dira `monsters`; `AllClean` (`:73`) zahtijeva `!MonsterAlive` → brojač 0, HOLD ne krene. Isto ako je red čudovišta pun: svako novo se pojavi poslije.
- **Popravak:** CLEAN ALL ubije trenutno čudovište (`SettleOwed` pa `Die`) i očisti i ono što je palo.

### B4 Smeće sakriveno pod autima (kraj runde se oduži)
- `ParkingGame.cs:643` `DayFill` stavlja smeće na `Dirt.RandomPoint` bez provjere parkiranih auta; `FlingTrash` (`:862`) također. Komad pod autom je unutar modela (nevidljiv), a strelica (`DirtCounter.cs:425`, +1 m iznad) je također u autu. Izračunala sam: s boka se može pogoditi (bočni rub je ≤1,05 m od komada, `BlastTrash` dozvoljava 1,4 m, `ParkingGame.cs:893`), ali streamer ne zna gdje. Svaki komad = 150, a `AllClean` traži `liveTrash == 0` → "150 DIRT LEFT" i lov po parkingu.
- `Trash.cs:79-80` klampa na x = ±40 / z = 29, a igrač dolazi samo do ~±39,65 / 29,15 – uz zid je teško naciljati.
- **Popravak:** smeće ne spawnati u krugu 3 m od `fixedCarSpots`; ako sleti pod auto ili uz sam zid, pomaknuti ga 1,5 m prema sredini.

### B5 [ZAGLAVI] Zatvor bez limita
- `Jail.cs:247` – vrijeme se zbraja beskonačno. 300 × 20 s (max combo) = 6000 s.
- **Popravak:** `jail_max_seconds` (npr. 120) u experts.

### B6 Uzaludni giftovi
- `SaveEvent.cs:57-61`: SAVE izvan Falling/Hover se ignoriše. Također: ako su 3 meteora u redu, samo trenutni se spašava; SAVE poslan između dva meteora propadne.
- `Jail.cs:263`: FREE dok nisi u zatvoru se ignoriše.
- **Popravak:** "SAVE kredit" (sljedeći meteor se odmah spasi) i "FREE kredit", ili bar poruka "NO METEOR – SAVE WASTED".

### B7 Pauza
- Pauza ne zaustavlja vrijeme (namjerno, `PauseMenu.cs:3-4`): zatvor, SAVE odbrojavanje i HOLD teku dok je meni otvoren. HOLD se može dobiti dok je streamer u meniju – OK, ali treba pisati u meniju "GAME IS STILL LIVE".
- `ParkingGame.cs:87` – NEW DAY / FULL RESET tokom rezultata ne uradi ništa, a meni se zatvori (`PauseMenu.cs:424,427`).
- FULL RESET ne gasi zatvor, meteor, čudovišta, kišu, redove, turbo (`ParkingGame.cs:85-93`).

### B8 Prozor / portret
- Testirala sam formule za 1280×720, 1920×1080 i 1080×1920:
  - Rezultati u portretu skalirani na 0,5625 (`RoundResults.cs:87`) – nečitljivo.
  - Preklapanja (detalji u izvještaju streamera): `SaveEvent.cs:189/244` vs `DirtCounter.cs:361-379`; `Jail.cs:351-362` vs `DirtCounter.cs:385-391`; `DirtCounter.cs:394` vs `WinHold.cs:325-339`.
  - `Hud.BeginCenter` (`DirtCounter.cs:73-83`) za uske prozore: OK, bez dijeljenja nulom (`Max(1, …)`).

### B9 Bez veze s Tikkitom
- `Tikkit.Connected` se ne koristi. `Tikkit.Say/Progress` se tiho bace kad nije spojeno (`Tikkit.cs:109`). Poslije ponovnog spajanja `LoadSettings` opet pregazi `AudioListener.volume` (`ParkingGame.cs:200`) – SOUNDS iz pauze se izgubi.

### B10 SAVE prozor se skraćuje cutscenom
- `SaveEvent.cs:81` tajmer krene kad meteor sleti (3,2 s), a `SaveEvent.cs:172` ne crta SAVE? dok cutscene igra (do `landedAt + 1,4 s` + 0,9 s povratka, `SaveEvent.cs:300`, `Cutscene.cs:17`). Gledaoci izgube ~2,3 s bez da vide SAVE?.

---

## C. NaN / dijeljenje nulom / negativno
Pregledano: `Tikkit.Progress` (`:453` `Max(1, …)`), turbo traka (`DirtCounter.cs:386`), zatvor (`Jail.cs:362`), kiša (`Rain.cs:58` provjera `timeLeft <= 0`), rezultati (`RoundResults.cs:115`), čudovište (`MudMonster.cs:58`), `LikesGoal >= 1`. Nisam našla NaN. Brojač ne može biti negativan (svi `Wash` su ograničeni budžetom, `ResetDirt` `Max(0, …)`, bag `pieces ≤ total/150`). Jedino moguće "negativno": ništa.

## D. Ljestvica i rezultati
- `Viewers.cs:216-231`: ključ je prikazno ime (nick bez emojija, max 20 znakova). Dva korisnika s istim nickom (TikTok nickovi nisu jedinstveni) se spoje u jedan red i dijele profilnu (`urls[n]` se pregazi, `:238`). **Popravak:** ključ `TkUser.id`, prikaz nick.
- Pomoć od robota/kiše/vatrogasaca koju StallShine "dovrši" (`StallShine.cs:391`) ide streameru, ne pomagaču → TOP HELPERS je potcijenjen.
- `RoundResults` "ROUND n" = `game.Wins` (`WinHold.cs:260`) → nakon RESET WINS piše "ROUND 1" iako je 10. runda tog streama.

## E. Dev
- `Controls.cs:236-249` (Input System grana) podržava samo cifre 1–6, pa test tipke 7, 8, 9, 0 u editoru (`ParkingGame.cs:976-979`, meteor/save/jail/free) ne rade. Baš one koje treba testirati.

## Prioritet (moj)
P0: A1, A3, A4, A6, B1. P1: A2, A5, B2, B3, B4, B6, B10, D (ime). P2: A7, A8, A9, B5, B7, E.
