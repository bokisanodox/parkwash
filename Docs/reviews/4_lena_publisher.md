# Lena (38, indie izdavač) – da li je "Parking Wash" spreman za prodaju?

**Kratak odgovor: ne još. Procjena: 1–2 sedmice rada do verzije koju bih stavila u prodaju.** Jezgro igre je dobro i diferencira se (gledaoci stvarno upravljaju igrom, iznosi su vidljivi, ima dramaturgiju: meteor → SAVE → HOLD → pobjeda → rezultati). Problem nije ideja nego "prvih 10 minuta" kupca i par stvari koje direktno kvare obećanje "ne varam ljude".

---

## 1. Prvi start kupca (onboarding)
- **Nema poruke kad Tikkit nije spojen.** `Tikkit.Connected` se ne koristi nigdje u `Assets/Scripts/Game/`. Kupac upali `parkwash.exe` direktno (ne iz Tikkita) → igra radi, giftovi ne stižu, kupac piše refund. **Treba:** ekran/traka "Waiting for Tikkit… (start the game from Tikkit)" dok `!Connected`, i mali indikator kasnije.
- **Prvi dan ignoriše postavke** (`ParkingGame.cs:269` puni parking prije nego stignu postavke iz Tikkita). Kupac namjesti 200.000, vidi 1.600.000 → "ne radi".
- **Default pravila su loša** (`tikkit-game.json:531-586`): dva pravila za isti raspon 99–999 coina (kamion +250K i vatrogasci −250K se poništavaju), nema meteora/SAVE/zatvora/kiše/čudovišta, a lajkovi su kao pravilo (vidi 3).
- **Nema tutorijala/legende kontrola na prvom startu:** `show_controls` je default `false` (`tikkit-game.json:519-523`), a "click to play" (`PlayerWasher.cs:414`) je jedina uputa.
- **Predlog first-run:** 1 ekran s 3 koraka (1. pokreni iz Tikkita, 2. pritisni "Load default rules", 3. WASD + lijevi klik), pamti se u PlayerPrefs.

## 2. Postavke – direktno krše vlasnikova pravila za Tikkit igre
Pravila (zadana za sve Tikkit igre): prave sekcije preko `group` polja, kratka imena, što manje postavki, iznosi giftova kod akcije a ne u postavkama, komplikovano u "experts" na dnu, a sve što je o samoj igri (početni iznos, tekst iznad brojača, osjetljivost…) u meniju igre.

Stanje u `tikkit-game.json`:
| Problem | Gdje |
|---|---|
| 45 postavki | `:90-530` |
| Sekcije glumljene emojijem u imenu ("[emoji] WASHER · …"), nema `group` | sve postavke i akcije `:11-86` |
| Iznosi giftova u postavkama (`bag_dirt`, `truck_dirt`, `heli_dirt`, `robot_clean`, `fire_clean`, `rain_clean`, `monster_rate`) | `:173-243` |
| Stvari igre u Tikkitu: početni iznosi (`day_dirt`, `wall_dirt`, `cars_dirt`), naslov/veličina/pozicija/boja brojača, ljestvica, legenda, zvuk, muzika, cutscene, profilne, FPS, kontrole | `:128-152`, `:293-529` |
| Duple postavke s pauza menijem (glasnoća, FPS) koje se međusobno gaze | `ParkingGame.cs:199-200` vs `PauseMenu.cs:294-298` |
| Duga tehnička imena ("Washer speed: max dirt cleaned per second (game pace)") | `:102` |
| Nema "experts" sekcije (`wash_rate`, `wall_share`, `car_share`, `turbo_width`, `monster_health` su "expert") | – |
| Akcije koje gledalac ne treba: `like_bar`, `reset_wins` (gift može resetovati WINS) | `:80-88` |

**Prijedlog strukture** (Tikkit, ~9 postavki):
- `group: "ROUND"` – Hold for the win (s), Results screen (s), Wins goal
- `group: "METEOR & JAIL"` – Time to SAVE (s), Jail seconds
- `group: "LIKES"` – Likes to fill, Full bar does (Add / Clean), Amount
- `group: "EXPERTS"` (na dnu) – Wash speed, Part on wall %, Part on cars %, Monster health
- Iznosi (vreća, kamion, helikopter, robot, vatrogasci, kiša, čudovište/s) → **kod akcije** (`TkRule.amount`), uz jasno pravilo u `desc` šta broj znači (vidi 4).
- U pauza meni → SETTINGS: početni iznosi (parking/zid/auti), naslov brojača, veličina/pozicija brojača i ljestvice, legenda, cutscene, profilne, FPS, osjetljivost, muzika/zvuk.

## 3. Lajkovi – ne rade kako moraju
- `tikkit-game.json:587` `"events": []`, akcija `like_bar` (`:80-83`) i default pravilo (`:579-585`). Kod nigdje ne koristi `Tikkit.OnEvent`. Ovo je način koji je već jednom pao uživo kod vlasnika (Bomb Run). **Mora:** `"events": ["likes"]` + `Tikkit.OnEvent` (`e.type == "likes"`, `e.delta`), izbaciti `like_bar`.
- Tekst ispod trake je dobar: "LIKES = ADD 10K" crveno za štetu / zeleno za pomoć, pa "now / goal" bijelo (`DirtCounter.cs:332-339`).

## 4. Obećanje "tačan iznos" – gdje se krši (to je USP igre)
1. Paketi giftova se tiho odbacuju kad je red pun (`ParkingGame.cs:353,360,363,372,375,409`; `SaveEvent.cs:54`; `MudMonster.cs:24`; `Rain.cs:36`; lajkovi `ParkingGame.cs:706`).
2. Robot ne očisti obećani iznos ako za 90 s ne nađe blato u 16 m (`HelperBot.cs:137,149,160`).
3. Sve što stigne za vrijeme ekrana s rezultatima obriše novi dan (`WinHold.cs:215`), a pojavi se na ljestvici sljedeće runde.
4. `amount` akcije = broj ponavljanja (`ParkingGame.cs:353`), a kupac (i vlasnik, po navici iz Ice Scrapea) očekuje da je to iznos. Upisivanje 250000 kod kamiona = 20 kamiona.
5. Čudovište nema gornju granicu (`MudMonster.cs:248`) – gledalac ne zna koliko je "kupio".
6. Meteor/DIRTY ALL mogu dodati 0 (`ParkingGame.cs:784-793`) – gledalac je platio i ništa se nije desilo.

Za proizvod čija prodajna rečenica glasi "every amount is exact" svaka od ovih je potencijalni javni komentar "scam" u chatu kupca.

## 5. Ekran pobjede i portret
- Vlasnikovo pravilo: pobjednički ekran u TikTok portretu. `RoundResults.cs:19,87-92` je landscape 1920×1080 smanjen na 56% u 9:16. Mora biti poseban portretni raspored.

## 6. Pravna strana i asseti (provjereno u `Assets/Resources`, `Models.cs`, `Tools/`)
| Asset | Izvor | Rizik |
|---|---|---|
| `Resources/Cars/*.fbx` + `Cars/Textures/colormap.png` | Kenney Car Kit (imena `sedan`, `debris-*`, `kart-oo*`, komentar `Models.cs:7`) | CC0 – OK. Preporuka: credit "Kenney.nl". |
| `Resources/CounterFont.ttf` | **Lilita One**, © 2011 Juan Montoreano, SIL OFL 1.1, Reserved Font Name "Lilita One" (pročitano iz `name` tabele fonta) | Dozvoljeno ugraditi i prodavati, ali **mora se isporučiti tekst OFL licence i copyright** (npr. `licenses/OFL-LilitaOne.txt` + Credits u meniju). Trenutno nema. |
| `Resources/Models/Helicopter.fbx`, `helicopternew.fbx`, `blend 32.png` | `Tools/blender/heli_process.py:1`: "preuzeti helikopter" (preuzet s interneta); `helicopternew.fbx` je izvezen iz Blendera 2.83.1, ne vlasnikovim skriptama | **Nepoznata licenca – najveći rizik.** Pronaći izvor i licencu (CC-BY traži credit, "editorial/personal" zabranjuje prodaju) ili zamijeniti modelom napravljenim po vlasnikovom Blender kitu. `helicopternew.fbx` i `blend 32.png` se nigdje ne koriste u kodu, a kao dio `Resources` se ipak isporučuju u buildu → izvorni tuđi model ide kupcima. Obrisati. |
| `Resources/Icons/*.png` (19 ikona za legendu) | nema skripte u `Tools/` koja ih pravi, nema metapodataka | Dokumentovati porijeklo (ako su iz ikonice paketa – provjeriti licencu). |
| `Shield.png` | C2PA oznaka "Claude provided this file" | Vlastito, OK. |
| `SaveGift.png`, `TikkitStore.fbx`, roboti, vreće, smeće, `WasherGun.fbx`, `Cart.fbx`, `FireTruck.fbx` | skripte u `Tools/blender/` (vatrogasci = Kenney firetruck + vlastiti top) | OK. |
| Zvuk i muzika | sve proceduralno (`Fx.cs`, `LoFi.cs` "nema tudje glazbe") | Odlično – nema problema s autorskim pravima na TikToku. |
| TikTok slike giftova i profilne | dolaze iz Tikkita/TikToka u runtimeu | Uobičajeno za stream alate; ne pakovati ih u build. |
| Nekorišteni asseti | 38 FBX u `Resources/Cars` (karts, debris, tractors, wheels…) | Build veći bez razloga; čistiti. |

## 7. Polish i "osjećaj premium proizvoda"
- Preklapanje teksta (SAVE?/RESET! preko brojača, zatvor preko turba, banner preko HOLD odbrojavanja, ljestvica preko legende) – detalji u izvještaju streamera.
- Freeze ~0,3 s na udaru meteora i novom danu (`DirtMap.FillExact`).
- "click to play" i nišan se vide na streamu (`PlayerWasher.cs:403-416`).
- Muzika je petlja od ~49 s.
- Nedostaje `icon.png` (Tikkit sada podržava cover + icon): `tikkit-game.json:7` ima samo `"cover"`, a `TikkitBuild.cs:44` kopira samo `tikkit-game.json` i `cover.png`. Treba `"icon": "icon.png"` + kopiranje.
- Nema trailer moda (u kodu nema ničeg za snimanje; za Bomb Run je trailer mod već napravljen, a 15–20 s trailer prodaje igru).
- `companyName: DefaultCompany` (`ProjectSettings/ProjectSettings.asset:15`) – u igri je firma Tikkit; promijeniti prije prve prodaje, jer kasnije kupci izgube spremljene WINS (PlayerPrefs ključ zavisi od firme).

## 8. Verzije, dokumentacija, podrška
- Verzija 0.1.0 (`tikkit-game.json:4`, `bundleVersion` 0.1.0) – nigdje se ne prikazuje u igri. Dodati u pauza meni (dolje, uz Tikkit logo) da podrška zna šta kupac ima.
- `README.md` je interni (bosanski, za developera). Kupcu treba: kratki "Quick start" (EN), opis svake akcije s tačnim iznosom, sistemski zahtjevi, kontakt za podršku, EULA/refund, Credits (Kenney, Lilita One OFL).
- Nema changeloga.
- `desc` u JSON-u: "while chat drops trash bags on you" – prodajni tekst bi trebao reći glavno: "Your TikTok LIVE controls the mess – every gift adds or cleans an EXACT amount".

## 9. "Must fix before selling" (moj redoslijed)
1. Lajkovi preko `events` (3).
2. Default pravila bez konflikta + meteor/SAVE spojeni (1).
3. Ugovor za `amount` kod akcije + iznosi iz postavki prebačeni na akcije (2, 4.4).
4. Nikad ne bacati plaćene giftove; giftovi tokom rezultata ne smiju nestati; robot uvijek tačan (4.1–4.3).
5. Postavke po pravilima vlasnika: ≤ ~9 u Tikkitu s `group`, ostalo u meniju igre (2).
6. Portretni ekran rezultata (5).
7. Indikator "Tikkit nije spojen" + prvi dan s pravim postavkama (1).
8. Licenca helikoptera razjašnjena ili model zamijenjen; OFL tekst i Credits; obrisati nekorištene assete (6).
9. Preklapanja teksta i freeze na meteoru (7).
10. `icon.png`, `companyName`, verzija u meniju, Quick start (7, 8).

Poslije toga: trailer, duža muzika, LRU profilnih, sitni bugovi.
