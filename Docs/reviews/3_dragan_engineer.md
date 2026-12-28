# Dragan (45, senior Unity/C#) – tehnički pregled

Kratko: kod je čitljiv i namjerno jednostavan (sve u kodu, bez prefaba), i ima par pametnih stvari: upload samo promijenjenih 64×64 komada (`DirtMap.cs:412-425`), MeshBake (jedan mesh po modelu), keširanje proceduralnog zvuka. Ali za igru koja se prodaje i vrti 3–5 sati na streamu, ovo su problemi. Poredano po tome koliko boli.

Kompajlira se čisto (mono `mcs` protiv stubova). Napomena: `mcs` pada na `Tikkit.cs:183` (`out var` u async petlji) – to je bug mcs-a, ne koda; Roslyn u Unityju to prevodi bez problema.

---

## 1. Sinhroni CPU skokovi (freeze 0,1–0,5 s) – P1
| Gdje | Zašto | Kada |
|---|---|---|
| `DirtMap.FillExact` `DirtMap.cs:104-182` | `new float[1.228.800]` (4,9 MB GC) + 2,46M `Mathf.PerlinNoise` + bisekcija: 22 (ili 22+30 s default 1M blata, jer 255M bajtova > 0,75 × 313M) prolaza `Total()` po 410k piksela + 3 prolaza dotjerivanja s `%`. Izmjerio sam samo `Total()` petlje i dotjerivanje u mono (-optimize): ~300 ms za 52 prolaza. Plus `Upload(true)` 4,9 MB. | novi dan, meteor, DIRTY ALL, Restart |
| `FireTruck.FinishNow` `FireTruck.cs:249-255` | do 3000 × `DirtiestNear` (60 uzoraka) + `Wash` r=4,5 m = 145×145 = 21k piksela; nema `break` kad `got == 0` | kad je blato raštrkano |
| `ParkingGame.LikesCleanNow` `:730-736` | do 4000 iteracija, `break` tek za k ≥ 2000 | puna traka u "clean" modu na skoro čistom parkingu |
| `ParkingGame.AddDirtExact` `:595-614` | do 120+200+400 `Splat` s Perlinom po pikselu (r=4 m → 128×128), pa `Topup` koji može skenirati cijelu mapu | kraj helikoptera (`Helicopter.cs:183`), puna traka lajkova, punjenje kad je parking pun |
| `DirtMap.Topup` `:214-221` | linearni sken 1,2M piksela u najgorem slučaju | ostatak blata |

**Popravak:** FillExact računati u pozadinskoj niti (čisti nizovi, `System.Random` umjesto `Random`/`Mathf.PerlinNoise` – ili unaprijed izračunata noise tekstura iz `Fx.NoiseTexture`), pa samo kopirati rezultat na glavnoj niti; ili rasporediti preko 5–10 frameova u korutini (counter ionako animira). Sve "FinishNow" petlje: brojač promašaja + `break`. `Topup` pamtiti listu ćelija s blatom (`cellSum` već postoji – koristi ga da preskočiš prazne 64×64 ćelije).

## 2. OnGUI je preskup i pravi GC svaki frame – P1
- `Hud.Outlined` (`DirtCounter.cs:29-41`) crta svaki tekst 9 puta (8 obrisa + fill). Brojač + feed + lajkovi ≈ 10 tekstova = 90 `GUI.Label`; ljestvica 8 redova = 72; `ViewerTags` (`Viewers.cs:397,401-412`) 9 po oznaci × do ~40 oznaka (30 vreća u letu + roboti + vozila) = 360; legenda još ~100. IMGUI ne batcha tekst kako treba → stotine draw callova i tekst layouta po frameu, samo za HUD.
- **Dinamički font mijenja veličinu svaki frame:** `DirtCounter.cs:309` (`number.fontSize = 160*k*z`, `k` animira punch), `:368` (feed pop), `WinHold.cs:324,338,352-365`, `SaveEvent.cs:188,201`, `PauseMenu.cs:473`, `Hud.Pic` (`DirtCounter.cs:53-56`) mijenja `st.fontSize` po pozivu. Svaka nova veličina = rasterizacija glifova u atlas fonta (Lilita One na 160–200 px) → "Font texture rebuilt", GC i trzaji baš kad se nešto desi.
- Alokacije po frameu: `new GUIContent(...)` u `CalcSize` (`DirtCounter.cs:181,333,372`; `Jail.cs:354`; `SaveEvent.cs:263`), konkatenacija stringova (`"WINS " + WinsText` `:319`, `Fmt(LikesNow) + " / " + …` `:339`, redovi ljestvice `Leaderboard.cs:117,125` s `N0` formatiranjem 2×/red/frame, `RoundResults` sve), `DirtMap.DirtySpots` `new bool[]` (`DirtMap.cs:241`), `Leaderboard.TopList` liste.
- **Popravak:** fiksne veličine fonta + skaliranje preko `GUI.matrix` za pop animacije; obris kao 4 offseta (ne 8) ili još bolje prelazak na uGUI/TextMeshPro (SDF obris u shaderu, jedan draw). Keširati stringove (kao `ShownText()` već radi za broj) i `GUIContent` objekte.

## 3. Curenje memorije (stream od 4 sata) – P2, ali se skuplja
- **Materijali koji se nikad ne uništavaju:** `MudMonster.cs:83,98,99,110` (4 po čudovištu); `Meteor.Create` `SaveEvent.cs:328` (1 po meteoru); `StallShine.cs:437` `new Material(flashMat)` za SVAKI "CLEAN!" bljesak (144 mjesta × svaki dan → hiljade materijala). `Destroy(gameObject)` ne uništava materijal. **Popravak:** jedan dijeljeni materijal + `MaterialPropertyBlock`, ili `Destroy(mat)` u `OnDestroy`.
- **AudioClip po pozivu:** `Fx.WasherLoop()` (`Fx.cs:168-195`) nije keširan, a zove ga svaki `FireTruck.Create` (`FireTruck.cs:102`) → 88.200 uzoraka generisanih na glavnoj niti + ~350 KB po vatrogascima. `Fx.Splat()` (`Fx.cs:632`) nije keširan, zove ga `MudMonster.Die` (`MudMonster.cs:198`). **Popravak:** keš kao ostali klipovi.
- **Profilne:** `Viewers.cs:207-208` – `pics` i `letters` (128×128 RGBA = 64 KB svaka) rastu bez granice; svako ime koje se ikad nacrta bez slike dobije svoju teksturu. 5000 gledalaca → ~600 MB. **Popravak:** LRU (npr. 300) + `Destroy` izbačenih.
- **Prvi meteor/fanfara:** `Fx.MeteorRoar/Rumble/Fanfare/Music/Siren…` se generišu lijeno na glavnoj niti (150k+ uzoraka) → mali trzaj prvi put. Prewarm u `Start` (kao `Models.Prewarm`) ili u niti kao `BackgroundMusic`.
- `AudioSource.PlayClipAtPoint` (vreće ~7/s, beep kamiona svakih 0,6 s, tick, pop vatrometa…) pravi GameObject po zvuku; nije katastrofa, ali sa 300 vreća u redu prelazite 32 real voice-a i zvukovi se gube. Pool od 16 AudioSource-a.

## 4. Shaderi i URP – P2
- `Assets/Settings/PC_Renderer.asset` ima **SSAO s `Source: 1` (DepthNormals)**. Ni jedan custom shader nema `DepthNormals` pass: `PeracinaGround.shader` i `PeracinaWall.shader` imaju samo `DepthOnly`/`ShadowCaster`, a `PeracinaMonster`/`PeracinaNeon`/`PeracinaCarMud` (CG, bez LightMode) nemaju ništa. Parking (najveća površina) i zid ne postoje u depth-normals teksturi → SSAO je pogrešan oko auta na tlu, a plaćate ga punom cijenom. **Popravak:** dodati `DepthNormals` pass (kopija DepthOnly + normala) ili ugasiti SSAO.
- CG shaderi bez `CBUFFER_START(UnityPerMaterial)` (`PeracinaBlob/CarMud/Jet/Monster/Neon/Particle/Unlit`) nisu SRP-Batcher kompatibilni; rade kao `SRPDefaultUnlit`. `Fx.Blob` stavlja `enableInstancing = true` (`Fx.cs:62`), ali `PeracinaBlob.shader` nema `#pragma multi_compile_instancing` → instancing ne radi, 400+ sjena = 400+ draw callova.
- `PeracinaMonster.shader:49` hardkodiran smjer svjetla `(0.35, 1, 0.25)` (sunce je postavljeno na `Euler(52,-35,0)`, `ParkingGame.cs:318`), nema ShadowCaster, nema fog, ne reaguje na kišu (`Rain.cs:147` zatamni sunce). Čudovište izgleda zalijepljeno. Prebaciti na URP HLSL s `GetMainLight()` + ShadowCaster.
- **Mokro nakon ~1 h 44 min:** `DirtMap.cs:72-73` 16-bitni sat (×10/s → krug 6553,6 s), `Old16 = now − 3000`. `PeracinaGround.shader:92` računa starost `fmod(now − stamp + 65536, 65536)`. Sve blato napravljeno u `FillExact` dobije isti stamp → tačno 6253,6 s poslije novog dana CIJELI neoprani parking zasja mokro 3,5 s. Popravak: 32-bitni stamp (RG16 → RGBAHalf) ili periodično "osvježiti" stare stampove.

## 5. Arhitektura / rizici – P2
- `ParkingGame.cs` (984 linije) je god-objekat: akcije, redovi, smeće, likes, zid, auti, overflow, materijali. `Cfg` (`:11-60`) ima mrtve komentare zalijepljene na pogrešne linije (`:14,42,43`) i mrtvo polje `car_dirt` (nema ga u JSON-u; `ParkedCar.Leave` se nikad ne poziva, `MaxViewerCars` neiskorišten).
- Statičko stanje svuda (`PauseMenu.MusicPref/SoundPref/MouseSens/IsOpen`, `ViewerTags.ShowPictures`, `Viewers`, `Fx` keševi, `Cutscene.ActiveCam`). Neki imaju `SubsystemRegistration` reset, `PauseMenu.IsOpen` nema → u editoru s isključenim domain reloadom ostane `true`.
- Dva izvora istine za iste stvari: `AudioListener.volume` postavljaju i `ParkingGame.LoadSettings` (`:200`) i `PauseMenu` (`:298,406`); `BackgroundMusic.cs:200` dijeli s `AudioListener.volume` da "poništi" (SOUNDS=0 → `Max(0.05)` → muzika i dalje utišana jer listener=0). Jedna `AudioMixer` grupa za SFX i jedna za muziku riješi sve.
- Gift slika: `SaveEvent.cs:197` zove `SaveGiftPicture()` u svakom OnGUI frameu; `Tikkit.GiftPicture` (`Tikkit.cs:74-88`) ne kešira neuspjeh → ako je fajl oštećen, `File.ReadAllBytes` + `new Texture2D` + `Destroy` SVAKI frame za vrijeme SAVE odbrojavanja. Keširati rezultat (i `null`) u igri.
- `Viewers.Load` (`Viewers.cs:256-266`): TikTok avatari su često WebP; `UnityWebRequestTexture` dekodira samo PNG/JPG. Provjeriti na pravim URL-ovima (ili tražiti od Tikkita PNG iz keša kao za giftove).
- `Walls.Update` (`Walls.cs:353-357`) zove `game.Vehicles()` 8× po frameu (lista se ponovo puni) – sitno, ali besmisleno.
- `ParkingWorld.Bake` → `StaticBatchingUtility.Combine` radi samo jer su korišteni FBX-ovi `isReadable: 1`. 38 nekorištenih FBX-ova u `Resources/Cars` (karts, debris-*, tractor-*, wheel-*) i `Models/helicopternew.fbx` + `Models/blend 32.png` imaju `isReadable: 0` – ne smetaju runtimeu, ali sve iz `Resources` ide u build. Očistiti.
- `Controls.cs:236-249` u Input System grani nema cifre 7–0 → editor testovi meteora/SAVE/zatvora mrtvi.

## 6. Build / platforma
- `ProjectSettings.asset:15` `companyName: DefaultCompany` → PlayerPrefs (`parkwash_wins`, `pw_*`) i zapamćena veličina prozora idu u `HKCU\Software\DefaultCompany\parkwash`. Promijeniti PRIJE prve prodaje (kasnija promjena briše WINS i postavke kupcima).
- Mono backend: `ClientWebSocket` i `DllImport user32` (`WindowFix.cs`) rade. Ako se prelazi na IL2CPP: `JsonUtility` na `[Serializable]` klasama je OK, `Cfg` je public nested – OK; `Thread` u `BackgroundMusic` OK.
- `TikkitBuild.cs:12` hardkodiran `C:\Tikkit\games\parkwash` (samo za vlasnika – OK), ali ne kopira `icon.png` i nema verzije u imenu/zipu. `PlayerSettings.bundleVersion` (0.1.0) i `tikkit-game.json:4` ručno sinhronizovati – bolje da build skripta upiše jedno u drugo.
- `QualitySettings.vSyncCount = 1` u kodu (`ParkingGame.cs:207`) gazi kvalitet; za streamere s 144 Hz monitorom igra ide 144 FPS i troši GPU koji treba OBS-u. Ponuditi "FPS LIMIT 60" u meniju igre.

## Šta bih uradio prvo
1. FillExact van glavne niti + `break` u FinishNow petljama.
2. Fiksne veličine fonta (matrix scale) – riješi najveći dio GC/font rebuilda.
3. Keš za `WasherLoop`/`Splat`, uništavanje materijala, LRU za profilne.
4. DepthNormals pass ili gašenje SSAO.
