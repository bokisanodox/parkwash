# Parking Wash – pregled prije prodaje: spojeni nalazi (5 recenzenata)

Recenzenti: **Marko** (streamer), **Ana** (QA), **Dragan** (Unity inženjer), **Lena** (izdavač), **Luka** (gledalac, 13).
Detalji, reprodukcija i obrazloženja: `1_marko_streamer.md` … `5_luka_viewer.md`.
Kompajliranje (mono `mcs` protiv stubova): 0 grešaka. Unity nije pokretan, pa su vremena (freeze) procjene + mjerenje petlji u mono.

**P0** = kvari igru ili iznos nije tačan · **P1** = vidi se na streamu / obavezno prije prodaje · **P2** = polish

---

## P0 (7)

1. **Lajkovi preko pravila umjesto eventa** – `tikkit-game.json:587` `"events": []`, akcija `like_bar` `:80-83`, default pravilo `:579-585`, `ParkingGame.cs:392-394`. Nigdje nema `Tikkit.OnEvent`. Isti način je već puknuo uživo.
   Popravak: `"events": ["likes"]`, `Tikkit.OnEvent += e => { if (e.type == "likes") AddLikes(e.delta); }`, obrisati `like_bar` i pravilo. *(Marko, Lena)*
2. **Giftovi tokom pobjede/rezultata nestanu** – `ParkingGame.Act` `:351` radi i dok `WinHold` slavi; `WinHold.cs:215` `DayFill()` sve obriše; ljestvica je očišćena u `WinHold.cs:266`, pa gift završi u "MOST DIRT" sljedeće runde. Meteor krene i tokom rezultata (`SaveEvent.cs:70`).
   Popravak: dok je `winHold.Busy`, akcije u red i pustiti ih poslije `DayFill`; `SaveEvent.Begin` čeka `!Busy`. *(Ana, Marko, Luka)*
3. **Plaćeni giftovi se tiho bacaju** – `ParkingGame.cs:353` (amount ≤ 300), `:360` (300 vreća), `:363` (50 robota), `:372,375,409` (20 vozila), `SaveEvent.cs:54`, `MudMonster.cs:24`, `Rain.cs:36`, lajkovi `ParkingGame.cs:705-711` (max 20 punjenja, ostatak `%=`).
   Popravak: brojači na čekanju umjesto ograničenih redova; lajkovi `fills = LikesNow / goal`, jedan poziv s `units * fills`. *(Ana, Lena)*
4. **`amount` akcije = broj ponavljanja** – `ParkingGame.cs:353`; iznosi su u postavkama (`tikkit-game.json:173-243`). Po pravilu vlasnika iznos se bira kod akcije: upisano 250000 kod kamiona = 20 kamiona (5.000.000).
   Popravak: ugovor s Tikkitom: `amount` = tačne jedinice za tu akciju (opisati u `desc`), izbaciti `bag_dirt/truck_dirt/heli_dirt/robot_clean/fire_clean/rain_clean/monster_rate` iz postavki, `GiftLegend.Value` čita `r.amount`. *(Ana, Lena)*
5. **Default pravila se poništavaju** – `tikkit-game.json:547-555` i `:571-578`: isti raspon 99–999 → kamion +250K i vatrogasci −250K na isti gift. Meteor/SAVE/zatvor/kiša/čudovište nisu spojeni.
   Popravak: rasponi bez preklapanja + posebni giftovi za METEOR i SAVE. *(Marko, Lena, Luka)*
6. **Robot ne očisti obećani iznos** – `HelperBot.cs:137,149`: poslije 90 s nestane s neiskorištenim budžetom; traži samo 16 m oko igrača (`:160`).
   Popravak: na isteku `FinishNow` po cijelom parkingu/autima/overflowu (kao `FireTruck.cs:246`); šire traženje. *(Ana, Lena)*
7. **Prvi dan ignoriše postavke streamera** – `ParkingGame.cs:269` puni parking defaultima prije nego što Tikkit pošalje postavke (`:170`, WebSocket je asinhron).
   Popravak: na prvom `OnSettings` ponoviti `DayFill()` ako runda još nije dirnuta (ili sačekati postavke ≤3 s). *(Ana, Lena)*

## P1 (21)

1. **Tikkit postavke krše pravila vlasnika** – `tikkit-game.json:90-530`: 45 postavki, sekcije su emoji u imenu (nema `group`), stvari igre (početni iznosi, naslov/veličina/pozicija/boja brojača, ljestvica, legenda, zvuk, muzika, FPS, cutscene, profilne, kontrole) u Tikkitu, nema EXPERTS; akcije `like_bar`, `reset_wins` (`:80-88`) ne trebaju gledaocima.
   Popravak: ≤ ~9 postavki u `group` ROUND / METEOR & JAIL / LIKES / EXPERTS; ostalo u pauza meni SETTINGS. *(Lena, Marko)*
2. **Ekran rezultata nije portretni** – `RoundResults.cs:19,87-92`: dizajn 1920×1080 smanjen na 0,5625 u 9:16. Popravak: poseban portretni raspored. *(Marko, Lena, Luka)*
3. **Tekst preko teksta** – SAVE?/RESET! (`SaveEvent.cs:189,244-250`) preko feeda (`DirtCounter.cs:361-379`, isti "+N" dvaput); zatvor (`Jail.cs:351-362`) preko turbo trake (`DirtCounter.cs:385-391`); banner (`DirtCounter.cs:394`) preko HOLD prstena (`WinHold.cs:325-339`); ljestvica (12%) preko legende (40%) u 16:9; ljestvica preko feeda/lajkova u 9:16.
   Popravak: zone za HUD; centralni događaji sakriju ili pomjere feed. *(Marko, Ana, Luka)*
4. **Freeze na meteoru/novom danu i drugdje** – `DirtMap.FillExact` `DirtMap.cs:104-182` (52 prolaza `Total()` + 2,46M Perlin; samo petlje ~300 ms u mono); `FireTruck.cs:249-255` bez `break`; `ParkingGame.cs:730-736`; `AddDirtExact` `:595-614`.
   Popravak: FillExact u niti/korutini; brojač promašaja + `break`; `Topup` preko `cellSum`. *(Dragan, Marko)*
5. **OnGUI skup + font rebuild svaki frame** – `fontSize` se animira (`DirtCounter.cs:309,368`, `WinHold.cs:324,338,357,365`, `SaveEvent.cs:188`, `PauseMenu.cs:473`, `DirtCounter.cs:53-56`); `Hud.Outlined` crta 9× (`DirtCounter.cs:29-41`), ViewerTags 9× po oznaci (`Viewers.cs:401-412`).
   Popravak: fiksne veličine + `GUI.matrix` za pop; 4 offseta ili TextMeshPro. *(Dragan)*
6. **"click to play" i nišan na streamu** – `PlayerWasher.cs:411-415` (svaki alt-tab), `:407-410` (nišan preko cutscene/rezultata/pauze). Popravak: mali tekst u uglu 3 s; nišan sakriti. *(Marko, Lena)*
7. **Nema indikatora "Tikkit nije spojen" ni first-run** – `Tikkit.Connected` se ne koristi. Popravak: "Waiting for Tikkit…" ekran + mala oznaka; prvi start 3 koraka. *(Marko, Lena, Ana)*
8. **CLEAN ALL ne ubije čudovište** – `ParkingGame.cs:750-767`, `AllClean` `:73` → brojač 0, HOLD ne krene, suprotno opisu `tikkit-game.json:32`. Popravak: `SettleOwed` + `Die` u CleanAll. *(Marko, Ana)*
9. **Meteor / DIRTY ALL mogu dodati 0** – `ParkingGame.cs:784-793`. Popravak: uvijek dodati bar X (ili jasno "ALREADY MAX DIRTY") i to opisati. *(Luka, Marko, Lena)*
10. **Meteor tokom HOLD-a** – HOLD 30 s < SAVE 60 s: pobjeda dok meteor lebdi, udar pada u rezultate ili novi dan (`WinHold.cs:222-235`). Popravak: HOLD čeka dok `saveEvent.Busy`. *(Ana)*
11. **SAVE / FREE izvan prozora propadnu bez poruke** – `SaveEvent.cs:57-61`, `Jail.cs:263`. Popravak: kredit za sljedeći meteor/zatvor ili poruka. *(Ana, Luka)*
12. **StallShine briše debelo blato gledalaca** – `StallShine.cs:384-391` broji samo piksele (<2%), `ClearRect` skine do 65.535 B/piksel (~18K jedinica) i upiše streameru. Popravak: uslov i na zbroj bajtova. *(Ana)*
13. **Cutscene: lanac zamrzne streamera, tekst duplo, HOLD/WIN nevidljiv** – `ParkingGame.cs:476-493` (do 20 zaredom), banner `GarbageTruck.cs:362`/`FireTruck.cs:106`/`Helicopter.cs:82` + `Cutscene.cs:202-203`; `WinHold.cs:312` sakrije HOLD/YOU WIN tokom cutscene. Popravak: skraćene/grupisane cutscene, bez `Show` tokom cutscene, cutscene ne kreće dok traje HOLD. *(Marko, Luka)*
14. **Duga imena se odsijeku u 9:16** – `DirtCounter.cs:394` (96 px, bez prelamanja) s `ParkingGame.cs:764,778`, `Rain.cs:46`, `MudMonster.cs:117`. Popravak: auto-smanjivanje da stane u `vw`. *(Marko, Luka)*
15. **SOUNDS iz pauze pregazi Tikkit** – `ParkingGame.cs:200` vs `PauseMenu.cs:298,406`; `BackgroundMusic.cs:200` dijeli s `AudioListener.volume`. Popravak: AudioMixer (SFX/Music), samo meni igre. *(Marko, Dragan)*
16. **Licence asseta** – `Tools/blender/heli_process.py:1` "preuzeti helikopter" (nepoznat izvor) → `Models/Helicopter.fbx`; `helicopternew.fbx` + `blend 32.png` neiskorišteni ali idu u build; `Icons/*.png` bez porijekla; Lilita One (OFL 1.1) bez teksta licence. Kenney (CC0) i proceduralni zvuk su OK.
    Popravak: dokumentovati/zamijeniti helikopter, obrisati izvore, dodati `licenses/` + Credits. *(Lena)*
17. **Ljestvica po nicku** – `Viewers.cs:216-238`, `Leaderboard.cs:51-56`: isti nick = isti red i ista profilna. Popravak: ključ `TkUser.id`. *(Ana)*
18. **Čudovište bez gornje granice** – `MudMonster.cs:248`: iznos zavisi od streamera, gledalac ne zna šta je kupio. Popravak: max trajanje/iznos, prikaz "do X". *(Ana, Lena, Luka)*
19. **Nema `icon.png`, `companyName` je DefaultCompany** – `tikkit-game.json:7`, `TikkitBuild.cs:44`, `ProjectSettings.asset:15` (PlayerPrefs/WINS idu pod tu firmu – mijenjati prije prve prodaje). *(Lena, Dragan)*
20. **Legenda giftova** – nazivi 17 px (`GiftLegend.cs:153`), redovi se smanje (`:134`), slika gifta se ne osvježi kad se skine (`:59,116-118`). Popravak: min. veličina + dvije kolone/rotacija; rebuild kad `GiftPicture` prestane biti null. *(Marko, Luka)*
21. **Zatvor bez limita** – `Jail.cs:247` (300 × 20 s = 100 min). Popravak: max u EXPERTS (npr. 120 s). *(Ana, Marko, Luka)*

## P2 (21)

1. Materijali se ne uništavaju: `MudMonster.cs:83,98,99,110`, `SaveEvent.cs:328`, `StallShine.cs:437` (po svakom CLEAN!). *(Dragan)*
2. AudioClip bez keša: `Fx.WasherLoop` `Fx.cs:168` (svaki `FireTruck.cs:102`), `Fx.Splat` `Fx.cs:632` (`MudMonster.cs:198`); lijeno generisani klipovi bez prewarma. *(Dragan)*
3. Profilne/slova bez granice (`Viewers.cs:207-208`, LRU); TikTok WebP avatari možda se ne dekodiraju (`Viewers.cs:256-266`). *(Dragan)*
4. GC u OnGUI: `new GUIContent` (`DirtCounter.cs:181,333,372`, `Jail.cs:354`, `SaveEvent.cs:263`), stringovi po frameu, `DirtMap.cs:241` `new bool[]`. *(Dragan)*
5. SSAO (DepthNormals, `Settings/PC_Renderer.asset`) a shaderi bez DepthNormals passa; CG shaderi nisu SRP-Batcher; `Fx.cs:62` instancing bez `multi_compile_instancing`. *(Dragan)*
6. Čudovište: hardkodirano svjetlo, bez sjene (`PeracinaMonster.shader:49`), slaba smrt (`MudMonster.cs:228`). *(Dragan, Luka)*
7. Cijeli parking zasja "mokro" ~1 h 44 min poslije novog dana (16-bitni sat `DirtMap.cs:72-73`, `PeracinaGround.shader:92`). *(Dragan)*
8. `float` iznad 16,7M (`ParkingGame.cs:72`, `DirtCounter.cs:153,161`) → long/double. *(Ana)*
9. Sitne razlike: igrač <1 po 0,4 s se gubi (`PlayerWasher.cs:316-320`), ostatak kamiona (`GarbageTruck.cs:444-445`), banner LIKES CLEAN pokazuje traženo a ne očišćeno (`ParkingGame.cs:743`), DIRT ADDED bez lajkova (`DirtCounter.cs:155`). *(Ana)*
10. Opisi vs kod: `wall_share/car_share` ne važe za lajkove/čudovište; kiša/vatrogasci ne peru zid i smeće (`tikkit-game.json:17,22,156,165`). *(Ana)*
11. NEW DAY/FULL RESET tokom rezultata tiho ne radi; FULL RESET ne gasi zatvor/meteor/čudovište/kišu/redove (`ParkingGame.cs:85-93`, `PauseMenu.cs:424-427`). *(Ana)*
12. SAVE? skriven tokom meteor cutscene, gubi se ~2,3 s (`SaveEvent.cs:81,172,300`). *(Ana)*
13. Smeće pod parkiranim autima i uz zid teško naći (`ParkingGame.cs:643,862`, `Trash.cs:79-80`). *(Ana)*
14. Editor test tipke 7–0 mrtve (`Controls.cs:236-249`). *(Ana, Dragan)*
15. Nekorišteni asseti u `Resources` (38 FBX u `Cars`, `helicopternew.fbx`, `blend 32.png`) povećavaju build. *(Dragan, Lena)*
16. Muzika je petlja ~49 s (`LoFi.cs`). *(Marko)*
17. Zabava: vreća 5K je 0,3% dana (`tikkit-game.json:215`); blato po "kameri"; pruge kod brzog pranja (`PlayerWasher.cs:233-235`); ljuskice/pjena (`:280-281`); kiša bez vidljivog efekta; veliki natpis za TURBO; COMBO xN; kruna uživo. *(Luka)*
18. Verzija u meniju, Quick start (EN), Credits, EULA/podrška, changelog, prodajni `desc`, trailer mod. *(Lena)*
19. Struktura: `ParkingGame.cs` god-klasa, statičko stanje (`PauseMenu.IsOpen` bez reseta), mrtvi kod (`car_dirt`, `ParkedCar.Leave`, `MaxViewerCars`), pogrešni komentari `ParkingGame.cs:14,42,43`. *(Dragan)*
20. `SaveEvent.cs:197` traži sliku gifta svaki frame; `Tikkit.GiftPicture` ne pamti neuspjeh → keš u igri. *(Dragan)*
21. `vSyncCount = 1` forsiran (`ParkingGame.cs:207`); dodati "FPS LIMIT 60" u meni igre da OBS ima GPU. *(Dragan)*

---

### Redoslijed rada (prijedlog)
1. P0 1–7 (lajkovi, rezultati, redovi, amount ugovor, default pravila, robot, prvi dan).
2. P1 1–2 (postavke po pravilima, portretni rezultati), pa 3–7 (preklapanja, freeze, OnGUI, "click to play", Tikkit indikator).
3. Ostatak P1 (posebno 16: licenca helikoptera prije bilo kakve prodaje), pa P2 po potrebi.
