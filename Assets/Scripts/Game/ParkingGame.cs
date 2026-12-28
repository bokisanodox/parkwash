using System.Collections.Generic;
using UnityEngine;

// glavna skripta igre. sama se stvori kad se scena upali, ne treba je stavljat na objekt.
// ti peres ogroman parking ispred prodavnice, chat baca blato, salje robote i parkira aute.
// jedan level: kad je sve cisto slavi se, pa nakon malo dodje novi dan i novo blato
public class ParkingGame : MonoBehaviour
{
    // postavke iz Tikkita (Customize). imena moraju biti ista kao "id" u tikkit-game.json
    [System.Serializable]
    public class Cfg
    {
        public float power = 5;
        public float wash_rate = 1100;     // koliko blata perac najvise opere u sekundi (tempo igre)            // jacina peraca
        public float day_dirt = 1000000;      // novi dan: TOCNO toliko na parkingu (blato + smece)
        public float wall_dirt = 500000;      // novi dan: TOCNO toliko na zidu
        public float wall_share = 25;         // % svakog gifta koji ide na zid
        public float cars_dirt = 100000;      // novi dan: TOCNO toliko na autima koji stalno stoje
        public float car_share = 10;          // % svakog gifta koji ide na aute
        public bool show_likes = true;        // traka lajkova ispod brojaca
        public float likes_goal = 5000;       // koliko lajkova napuni traku
        public float likes_dirt = 10000;      // TOCNO koliko blata doda/ocisti puna traka
        public string likes_mode = "add";     // add = doda blato, clean = ocisti
        public string legend_mode = "always"; // legenda giftova: always / cycle / off
        public float legend_size = 100;       // legenda: velicina %
        public float legend_y = -1;           // legenda: odakle pocinje, % visine ekrana (-1 = sama nadje mjesto)
        public float music_volume = 30;       // pozadinska glazba 0..100 (0 = ugaseno)
        public float monster_rate = 20000;    // blatno cudoviste: TOCNO toliko blata u sekundi dok je zivo
        public float monster_health = 15000;  // koliko pranja treba da ga ubijes (iste jedinice kao blato)
        public float rain_seconds = 30;       // koliko pada jedna kisa
        public float save_seconds = 60;       // koliko vremena gledatelji imaju za SAVE kad padne meteor
        public float jail_seconds = 20;       // zatvor: sekundi po giftu (zbraja se)
        public float hold_seconds = 30;       // koliko dugo parking mora ostati cist za pobjedu
        public float results_seconds = 15;
        public float win_goal = 5;            // WINS x/5; na cilju velika proslava pa ispocetka (0 = bez cilja)   // koliko stoji ekran s rezultatima nakon pobjede
        public bool show_wins = true;         // broj pobjeda ispod brojaca     // tocno koliko ocisti jedan vatrogasni kamion  // tocno koliko ocisti jedan robot
        public float counter_size = 60;    // brojac: velicina u %
        public float counter_x = 50;       // brojac: vodoravno, 0 = lijevo, 100 = desno
        public float counter_y = 1;        // brojac: okomito, 0 = gore, 100 = dolje
        public string counter_color = "cream";
        public string counter_title = "DIRT LEFT";
        public bool show_controls = false; // upute za tipke dolje lijevo
        public bool show_fps = false;
        public bool show_leaderboard = true;
        public bool cutscenes = true;         // filmska kamera za kamion i helikopter
        public float volume = 80;             // glasnoca svih zvukova igre, %
        public bool show_avatars = true;      // profilne iznad robota, vozila i vreca
        public float turbo_seconds = 15;      // turbo: sekundi po giftu (zbraja se)
        public float turbo_width = 200;       // turbo: sirina mlaza u %
        public float leaderboard_size = 100;  // ljestvica: velicina u %
        public float leaderboard_x = 1;       // ljestvica: vodoravno %
        public float leaderboard_y = -1;      // ljestvica: okomito % (-1 = sama nadje mjesto)
        public float jail_max = 120;          // najvise sekundi zatvora odjednom
        // meni igre (ESC > SETTINGS) i jednostavne postavke (SimpleSettings ih pretvori u ove gore)
        public float start_dirt = -1;         // novi dan: TOCNO toliko ukupno (parking + zid + auti). -1 = zadano za velicinu
        public string counter_place = "top", advanced = "";
    }

    const int MaxBots = 8, MaxBalls = 30, MaxQueue = 300;
    // auti koji stalno stoje: 22 na velikom parkingu, manje/vise po broju mjesta
    static int StartCars => Mathf.Max(4, Mathf.RoundToInt(22f * ParkingWorld.Stalls / 144f));
    const int StartTrash = 160, MaxTrash = 260;
    public const float TrashValue = 150f;
    const float TrashScale = 1.6f;
    const int SmallLayer = 6;          // smece i sjene: ne crtaju se dalje od 45 m

    public DirtMap Dirt { get; private set; }
    // ono sto pise na brojacu: blato + smece
    // tocno: blato na parkingu + smece + ono sto jos ceka mjesto (kad je parking pun)
    public double DirtLeft => (System.Math.Ceiling((Dirt.SumBytes + overflowBytes + (walls != null ? walls.Map.SumBytes : 0) + CarBytes) / (double)DirtMap.Unit) + liveTrash * (double)TrashValue);
    public bool AllClean => Dirt.SumBytes == 0 && overflowBytes == 0 && liveTrash == 0 && (walls == null || walls.Map.SumBytes == 0) && CarBytes == 0 && !MonsterAlive;
    readonly List<CarMud> carMuds = new List<CarMud>();
    public IReadOnlyList<CarMud> CarMudList => carMuds;
    // blato koje ceka da padne na parking: kisa ga smije pokupiti prije nego padne
    public long TakeOverflow(long max) { long t = System.Math.Min(System.Math.Max(0, max), overflowBytes); overflowBytes -= t; return t; }
    public long CarBytes { get { long t = 0; foreach (var c in carMuds) if (c != null) t += c.SumBytes; return t; } }
    public Walls WallsRef => walls;
    public Cutscene Cut => cutscene;
    public ParticleSystem MudFx => mudFx;
    // meni > VIDEO: najvise 60 slika u sekundi, da OBS dobije dovoljno graficke (monitori od 144 Hz i vise)
    public static bool Limit60
    {
        get => PlayerPrefs.GetInt("pw_limit60", 0) == 1;
        set { PlayerPrefs.SetInt("pw_limit60", value ? 1 : 0); PlayerPrefs.Save(); ApplyLimit(); }
    }
    static void ApplyLimit() { QualitySettings.vSyncCount = Limit60 ? 0 : 1; Application.targetFrameRate = Limit60 ? 60 : -1; }

    public bool FpsShown { get => fps != null && fps.show; set { if (fps != null) fps.show = value; } }

    // pauza meni: novi dan (parking prljav, ljestvica ispocetka), po zelji i WINS na 0
    public void Restart(bool resetWins)
    {
        if (winHold != null && winHold.Busy) winHold.Cancel();      // meni radi i dok traju rezultati
        if (resetWins)
        {
            // FULL RESET: i sve sto traje ili ceka
            saveEvent.Cancel(); jail.Cancel(); monsters.Cancel(); rain.Cancel();
            mudQueue.Clear(); botQueue.Clear(); bigQueue.Clear(); held.Clear();
            pendingLikes = 0; LikesNow = 0; turboUntil = 0f;
            foreach (var f in balls) { if (f.t != null) Destroy(f.t.gameObject); if (f.blob != null) Destroy(f.blob.gameObject); }
            balls.Clear();
            foreach (var r in bots) if (r != null) Destroy(r.gameObject);
            bots.Clear();
        }
        DayFill();
        Counter.Board.Clear();
        Counter.Board.RoundStart = Time.time;
        if (resetWins) Wins = 0;
        Show(resetWins ? "FULL RESET" : "NEW DAY", 2.5f);
    }
    public PlayerWasher Player => player;
    public int Shields => saveEvent != null ? saveEvent.Shields : 0;
    public int Keys => jail != null ? jail.Keys : 0;

    // filmska kamera: ne za svaki gift u nizu (streamer bi stalno stajao) i ne dok traje HOLD FOR THE WIN
    float lastCine = -100f;
    public bool CineAllowed(bool important)
    {
        if (!cfg.cutscenes || cutscene == null || cutscene.Playing || (winHold != null && (winHold.Holding || winHold.Busy))) return false;
        if (!important && Time.time - lastCine < 45f) return false;
        lastCine = Time.time;
        return true;
    }

    public Transform PlayerEye => player.transform;
    public void SetJailed(bool on) => player.Jailed = on;
    public bool PlayerJailed => player != null && player.Jailed;
    // pobjede se pamte i kad se igra ugasi
    public int Wins { get => PlayerPrefs.GetInt("parkwash_wins", 0); set { PlayerPrefs.SetInt("parkwash_wins", value); PlayerPrefs.Save(); } }
    Walls walls;
    SaveEvent saveEvent;
    Jail jail;
    WinHold winHold;
    StallShine shine;
    Rain rain;
    MudMonster.Manager monsters;
    public bool MonsterAlive => monsters != null && monsters.Alive;
    public Cfg Settings => cfg;
    // turbo perac: koliko jos traje, tko ga je poslao, koliko je ukupno bilo (za traku)
    public float TurboLeft => Mathf.Max(0f, turboUntil - Time.time);
    public float TurboTotal { get; private set; }
    public string TurboBy { get; private set; } = "";
    float turboUntil;
    long overflowBytes;
    float nextOverflow;
    public DirtCounter Counter { get; private set; }
    public Material JetMat { get; private set; }
    public float Power => Mathf.Clamp(cfg.power, 1f, 10f);
    public Vector3 PlayerPos { get { var p = player.transform.position; p.y = 0; return p; } }
    public Vector3 PlayerForward { get { var f = player.transform.forward; f.y = 0; return f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward; } }
    public void ShakePlayer(float amount)
    {
        if (cutscene != null && cutscene.Playing) cutscene.Shake(amount);
        else player.Shake(amount);
    }
    public void SetPlayerFrozen(bool on) => player.Frozen = on;
    public string Banner => Time.time < bannerUntil ? banner : "";
    public IReadOnlyList<ParkedCar> Cars => cars;
    public IReadOnlyList<HelperBot> Bots => bots;

    Cfg cfg = new Cfg();
    PlayerWasher player;

    // svaki posao nosi TOCAN iznos koji je gledalac kupio. redovi nemaju gornju granicu koja baca giftove:
    // kad je red dug, novi iznos se doda zadnjem poslu istog gledaoca (ili zadnjem uopce), nista se ne gubi
    class Job { public string who; public long units; }
    readonly List<Job> mudQueue = new List<Job>(), botQueue = new List<Job>();
    // akcije koje stignu dok traje pobjeda / rezultati: cekaju novi dan, pa se odigraju
    readonly Queue<TkAction> held = new Queue<TkAction>();
    // na sredini ekrana je veliki natpis (SAVE, HOLD, YOU WIN): ostali tekstovi idu u redove pri dnu
    public bool CenterBusy => WinBusy || (winHold != null && winHold.Showing) || (saveEvent != null && saveEvent.Showing);
    public bool ResultsUp => winHold != null && winHold.ResultsUp;
    public bool WinBusy => winHold != null && winHold.Busy;
    public bool MeteorBusy => saveEvent != null && saveEvent.Busy;

    // nova velicina parkinga ponovo ucita scenu: placeni giftovi koji jos cekaju prelaze u novu scenu
    static readonly List<TkAction> carry = new List<TkAction>();
    static long carryLikes, carryLikesNow;

    static TkAction Carry(string action, string who, long units) => new TkAction { action = action, amount = units, user = new TkUser { nick = who } };

    public void PrepareReload()
    {
        carry.Clear();
        foreach (var j in mudQueue) carry.Add(Carry("add_mud", j.who, j.units));
        foreach (var b in balls) carry.Add(Carry("add_mud", b.who, b.units));
        foreach (var j in botQueue) carry.Add(Carry("helper", j.who, j.units));
        foreach (var b in bots) if (b != null && b.UnitsLeft > 0) carry.Add(Carry("helper", b.nick, b.UnitsLeft));
        foreach (var b in bigQueue) carry.Add(Carry(b.kind == 1 ? "helicopter" : b.kind == 2 ? "fire_truck" : "garbage_truck", b.who, b.units));
        if (truck != null && truck.UnitsLeft > 0) carry.Add(Carry("garbage_truck", truck.Who, truck.UnitsLeft));
        if (heli != null && heli.UnitsLeft > 0) carry.Add(Carry("helicopter", heli.Who, heli.UnitsLeft));
        if (fire != null && fire.UnitsLeft > 0) carry.Add(Carry("fire_truck", fire.Who, fire.UnitsLeft));
        monsters.CarryTo(carry);
        rain.CarryTo(carry);
        saveEvent.CarryTo(carry);
        jail.CarryTo(carry);
        carry.AddRange(held);
        carryLikes = pendingLikes;
        carryLikesNow = LikesNow;
    }

    static void Put(List<Job> q, string who, long units, int cap)
    {
        if (units <= 0) return;
        if (q.Count >= cap)
        {
            for (int i = q.Count - 1; i >= 0; i--) if (q[i].who == who) { q[i].units += units; return; }
            q[q.Count - 1].units += units;
            return;
        }
        q.Add(new Job { who = who, units = units });
    }
    GarbageTruck truck;
    Helicopter heli;
    class BigEvent { public int kind; public string who; public long units; }   // 0 kamion, 1 helikopter, 2 vatrogasci
    FireTruck fire;
    readonly List<BigEvent> bigQueue = new List<BigEvent>();

    void PutBig(int kind, string who, long units)
    {
        if (units <= 0) return;
        if (bigQueue.Count >= 20)
            for (int i = bigQueue.Count - 1; i >= 0; i--)
                if (bigQueue[i].kind == kind) { bigQueue[i].units += units; return; }
        bigQueue.Add(new BigEvent { kind = kind, who = who, units = units });
    }
    Cutscene cutscene;
    ParticleSystem paperFx;
    readonly List<ParkedCar> cars = new List<ParkedCar>();
    readonly List<HelperBot> bots = new List<HelperBot>();
    // vreca koja pada: sjena na tlu raste dok se priblizava
    class Falling { public Transform t, blob; public Vector3 to, spinAxis; public string who; public float speed, spin; public long units; }
    readonly List<Falling> balls = new List<Falling>();
    const float DropHeight = 16f;
    readonly List<Vector3> fixedCarSpots = new List<Vector3>();
    readonly List<Trash> trash = new List<Trash>();
    int liveTrash;
    float nextCleanup;

    ParticleSystem mudFx;
    Material groundMat;
    FpsCounter fps;
    AudioClip splatSound;
    float nextMud, nextProgress;
    string banner = "";
    float bannerUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        // RuntimeInitializeOnLoad se zove samo jednom: kad se scena ponovo ucita (nova velicina parkinga), igru napravi ovo
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= SceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += SceneLoaded;
        Make();
    }

    static void SceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => Make();

    static void Make()
    {
        if (FindAnyObjectByType<ParkingGame>() == null)
            new GameObject("ParkingGame").AddComponent<ParkingGame>();
    }

    // Unity izmedju dva Play-a ne resetira static polja
    static Tikkit keepTikkit;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { keepTikkit = null; gotSettings = false; carry.Clear(); partMats.Clear(); partBase = null; }

    void OnEnable() { Tikkit.OnAction += Act; Tikkit.OnSettings += SettingsArrived; Tikkit.OnEvent += OnTikkitEvent; }
    void OnDisable() { Tikkit.OnAction -= Act; Tikkit.OnSettings -= SettingsArrived; Tikkit.OnEvent -= OnTikkitEvent; }

    // prvi dan: postavke iz Tikkita stignu malo poslije pocetka (WebSocket). ako jos niko nista nije poslao,
    // dan se napuni ponovo s TVOJIM pocetnim blatom
    bool started, touched;
    static bool gotSettings;       // Settings<Cfg>() nikad nije null, pa se zna samo po dogadaju OnSettings

    void SettingsArrived()
    {
        bool first = !gotSettings;
        gotSettings = true;
        LoadSettings();
        if (first && started && !touched && !WinBusy) DayFill();
    }

    public void LoadSettings()
    {
        var c = Tikkit.Settings<Cfg>();
        if (c != null) cfg = c;
        SimpleSettings.Apply(cfg);
        cfg = FixCfg(cfg);
        ApplyVolume();
        ViewerTags.ShowPictures = cfg.show_avatars;
        if (Counter != null) Counter.Activity();
    }

    // sredi vrijednosti (nema negativnih, iznosi cijeli brojevi)
    Cfg FixCfg(Cfg cfg)
    {
        if (cfg.power <= 0) cfg.power = 5;
        if (cfg.wash_rate <= 0) cfg.wash_rate = 1100;
        cfg.day_dirt = Mathf.Max(0, Mathf.Round(cfg.day_dirt));
        cfg.wall_dirt = Mathf.Max(0, Mathf.Round(cfg.wall_dirt));
        cfg.wall_share = Mathf.Clamp(cfg.wall_share, 0f, 100f);
        cfg.cars_dirt = Mathf.Max(0, Mathf.Round(cfg.cars_dirt));
        cfg.likes_goal = Mathf.Max(1, Mathf.Round(cfg.likes_goal));
        cfg.likes_dirt = Mathf.Max(0, Mathf.Round(cfg.likes_dirt));
        cfg.monster_rate = Mathf.Max(0, Mathf.Round(cfg.monster_rate));
        if (cfg.monster_health < 1) cfg.monster_health = 15000;
        if (cfg.rain_seconds < 1) cfg.rain_seconds = 30;
        cfg.car_share = Mathf.Clamp(cfg.car_share, 0f, 100f - cfg.wall_share);
        if (cfg.save_seconds <= 0) cfg.save_seconds = 60;
        if (cfg.jail_seconds < 0) cfg.jail_seconds = 0;
        if (cfg.hold_seconds <= 0) cfg.hold_seconds = 30;
        if (cfg.results_seconds < 3) cfg.results_seconds = 15;
        if (cfg.counter_size <= 0) cfg.counter_size = 60;
        if (cfg.counter_title == null) cfg.counter_title = "";
        return cfg;
    }

    // glasnoca = Tikkit/ADVANCED (volume) x pauza meni (SOUNDS), nijedno ne pregazi drugo
    public void ApplyVolume() => AudioListener.volume = Mathf.Clamp01(cfg.volume / 100f) * Mathf.Clamp01(PauseMenu.SoundPref);

    // velicina parkinga (meni igre > SETTINGS) i samo jedan Tikkit kad se scena ponovo ucita
    void Awake()
    {
        ParkingWorld.Configure(PlayerPrefs.GetInt("pw_size", 2));
        // samo jedna veza s Tikkitom: scena donese novi Tikkit objekt, a stari prezivi (DontDestroyOnLoad).
        // dvije veze = svaki gift bi se brojao dva puta
        var tk = FindObjectsByType<Tikkit>(FindObjectsSortMode.None);
        if (keepTikkit == null && tk.Length > 0) keepTikkit = tk[0];
        foreach (var t in tk) if (t != keepTikkit) DestroyImmediate(t.gameObject);
    }

    // pocetno blato prilagodeno velicini parkinga (zid po duzini zida). postavke vrijede za veliki parking
    // pocetno blato: SimpleSettings ga vec podijeli na parking / zid / aute (zbroj TOCNO START DIRT iz menija igre)
    long DayLot => (long)cfg.day_dirt;
    long DayWall => (long)cfg.wall_dirt;
    long DayCars => (long)cfg.cars_dirt;

    void Start()
    {
        // V-Sync daje ravnomjerne frameove (targetFrameRate bez V-Synca trza)
        ApplyLimit();

        // sjene: samo do 45 m i 2 kaskade (svaka kaskada ponovo crta sve sto baca sjenu)
        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
        {
            urp.shadowDistance = 45f;
            urp.shadowCascadeCount = 2;
            urp.shadowDepthBias = 0.2f;
            urp.shadowNormalBias = 0.25f;
        }

        SetupLighting();
        Dirt = new DirtMap(ParkingWorld.Lot, 16);
        var gs = Resources.Load<Shader>("PeracinaGround");
        if (gs == null) Debug.LogError("nema Assets/Resources/PeracinaGround.shader");
        var gm = groundMat = new Material(gs);
        gm.SetTexture("_Mask", Dirt.tex);
        gm.SetVector("_Lot", ParkingWorld.Lot);
        gm.SetFloat("_Blocks", ParkingWorld.Blocks);
        gm.SetTexture("_Noise", Fx.NoiseTexture());
        var world = ParkingWorld.Build(gm);
        JetMat = new Material(Resources.Load<Shader>("PeracinaUnlit"));
        mudFx = Fx.System("mud", new Color(0.38f, 0.26f, 0.12f), new Color(0.2f, 0.13f, 0.06f), 0.35f, 1.1f, 2.5f, 1500);
        paperFx = Fx.System("paper", new Color(0.95f, 0.95f, 0.9f), new Color(0.9f, 0.6f, 0.2f), 0.18f, 1.8f, 0.6f, 600);
        splatSound = Fx.Splat();
        walls = gameObject.AddComponent<Walls>();
        walls.Init(this, world, mudFx);

        // auti koji vec stoje na parkingu
        var free = new List<int>();
        for (int i = 0; i < ParkingWorld.Stalls; i++) free.Add(i);
        for (int n = 0; n < StartCars; n++)
        {
            int k = Random.Range(0, free.Count);
            int stall = free[k];
            free.RemoveAt(k);
            var car = ParkedCar.Create(this, "", stall, float.PositiveInfinity, true);
            car.transform.SetParent(world, true);
            cars.Add(car);
            fixedCarSpots.Add(ParkingWorld.StallPos(stall));
            Dirt.Block(ParkingWorld.StallPos(stall), 2.6f);
            var cm = car.gameObject.AddComponent<CarMud>();
            cm.Init();
            carMuds.Add(cm);
        }
        ParkingWorld.Bake();   // sve sto stoji spoji u par velikih meshova

        var cam = Camera.main;
        if (cam == null)
        {
            cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
        }
        cam.farClipPlane = 300f;
        // sitne stvari (smece, sjene ispod njega) se ne crtaju daleko, ionako se ne vide
        var cull = new float[32];
        cull[SmallLayer] = 45f;
        cam.layerCullDistances = cull;
        cam.layerCullSpherical = true;
        player = cam.gameObject.AddComponent<PlayerWasher>();
        player.Init(this);

        Fx.Prewarm();
        Models.Prewarm();   // pripremi sve modele odmah, da se igra ne zakoci kad se prvi put pojave
        LoadSettings();     // ako je Tikkit vec poslao postavke, prvi dan ih koristi
        DayFill();
        started = true;
        Viewers.host = this;
        gameObject.AddComponent<ViewerTags>();
        cutscene = gameObject.AddComponent<Cutscene>();
        cutscene.Init(this, cam);
        ApplyVolume();
        ViewerTags.ShowPictures = cfg.show_avatars;
        gameObject.AddComponent<WindowFix>();
        fps = gameObject.AddComponent<FpsCounter>();
        fps.Extra = () =>
        {
            float m = player.CleanedLastMinute;
            if (m < 1f) return "wash for a minute to measure your speed";
            return "you clean " + DirtCounter.Fmt(m) + " / min  ->  full lot (" + DirtCounter.Fmt(DayLot) + ") ~ " + (DayLot / m).ToString("0") + " min";
        };
#if !UNITY_EDITOR
        fps.show = cfg.show_fps;
#endif
        Counter = gameObject.AddComponent<DirtCounter>();
        Counter.Init(this);
        saveEvent = gameObject.AddComponent<SaveEvent>();
        saveEvent.Init(this);
        jail = gameObject.AddComponent<Jail>();
        jail.Init(this);
        winHold = gameObject.AddComponent<WinHold>();
        winHold.Init(this);
        shine = gameObject.AddComponent<StallShine>();
        shine.Init(this);
        rain = gameObject.AddComponent<Rain>();
        rain.Init(this);
        gameObject.AddComponent<BackgroundMusic>().Init(this);
        gameObject.AddComponent<PauseMenu>().Init(this);
        gameObject.AddComponent<GiftLegend>().Init(this);
        monsters = new MudMonster.Manager(this);
        LikesNow = carryLikesNow; carryLikesNow = 0;
        pendingLikes += carryLikes; carryLikes = 0;
        foreach (var a in carry) held.Enqueue(a);
        carry.Clear();
    }

    // sunce i ambijent: svijetlo, toplo podnevno svjetlo
    static void SetupLighting()
    {
        Light sun = RenderSettings.sun;
        if (sun == null)
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
        if (sun != null)
        {
            sun.intensity = 2.3f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.8f;
            sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
        }

        var sky = new Color(0.75f, 0.82f, 0.95f);
        var horizon = new Color(0.68f, 0.7f, 0.72f);
        var groundC = new Color(0.45f, 0.42f, 0.38f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = sky;
        RenderSettings.ambientEquatorColor = horizon;
        RenderSettings.ambientGroundColor = groundC;
        // ambijent u probe (to cita shader), da radi odmah i u buildu
        var probe = new UnityEngine.Rendering.SphericalHarmonicsL2();
        probe.AddAmbientLight(horizon);
        probe.AddDirectionalLight(Vector3.up, (sky - horizon) * 2f, 1f);
        probe.AddDirectionalLight(Vector3.down, (groundC - horizon) * 2f, 1f);
        RenderSettings.ambientProbe = probe;

        // post-processing: malo svjetlija slika, slabija vinjeta (radi na kopiji profila, ne dira datoteku)
        foreach (var v in FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
        {
            if (!v.isGlobal || v.sharedProfile == null) continue;
            var prof = v.profile;   // kopija
            if (!prof.TryGet<UnityEngine.Rendering.Universal.ColorAdjustments>(out var ca))
                ca = prof.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            ca.postExposure.Override(0.4f);
            ca.contrast.Override(8f);
            ca.saturation.Override(8f);
            if (prof.TryGet<UnityEngine.Rendering.Universal.Vignette>(out var vg)) vg.intensity.Override(0.1f);
        }
    }

    // ---------- akcije iz tikkita ----------

    // iznosi kad akcija nema izabran iznos (stara pravila): toliko po giftu
    public static long DefaultUnits(string action)
    {
        switch (action)
        {
            case "add_mud": return 5000;
            case "garbage_truck": return 250000;
            case "helicopter": return 1000000;
            case "helper": return 20000;
            case "fire_truck": return 250000;
            case "rain": return 100000;
            case "mud_monster": return 500000;
            default: return 0;
        }
    }

    // akcije s iznosom: amount = TOCNO toliko blata (Tikkit vec pomnozi s combom). bez iznosa: zadano x broj giftova
    static long UnitsOf(TkAction a, long gifts, out bool picked)
    {
        long def = DefaultUnits(a.action);
        picked = a.amount > gifts && a.amount >= 100;
        if (picked) return a.amount;
        long n = a.amount > 0 ? a.amount : gifts;
        return def * System.Math.Max(1L, System.Math.Min(n, 100000L));
    }

    void Act(TkAction a)
    {
        if (a == null) return;
        if (WinBusy) { Viewers.Remember(a.user); held.Enqueue(a); return; }   // pobjeda/rezultati: odigra se na novom danu
        touched = true;
        long gifts = a.gift != null && a.gift.count > 1 ? a.gift.count : 1;
        long times = a.amount > 0 ? a.amount : gifts;
        int n = (int)System.Math.Max(1L, System.Math.Min(times, 100000L));
        long units = UnitsOf(a, gifts, out _);
        Viewers.Remember(a.user);
        if (Counter != null) Counter.Activity();
        string who = NickOf(a.user);
        switch (a.action)
        {
            case "add_mud":     // vrece: do 10 vreca po giftu, iznos tocno podijeljen
            {
                int bags = (int)System.Math.Max(1L, System.Math.Min(10L, units / 5000L));
                long each = units / bags, rest = units - each * bags;
                for (int i = 0; i < bags; i++) Put(mudQueue, who, each + (i == 0 ? rest : 0), MaxQueue);
                break;
            }
            case "helper":   // robot
                Put(botQueue, who, units, 50);
                break;
            case "turbo":
                float add = Mathf.Max(0f, cfg.turbo_seconds) * n;
                turboUntil = Mathf.Max(Time.time, turboUntil) + add;
                TurboTotal = TurboLeft;
                TurboBy = who;
                break;
            case "helicopter":
                PutBig(1, who, units);
                break;
            case "garbage_truck":
                PutBig(0, who, units);
                break;
            case "reset":      // meteor: SAVE ili sve opet prljavo
                for (int i = 0; i < n && i < 1000; i++) saveEvent.Queue(who);
                break;
            case "save":
                for (int i = 0; i < n && i < 1000; i++) saveEvent.Save(who);
                break;
            case "jail":
                jail.Add(who, Mathf.Max(0f, cfg.jail_seconds) * n);
                break;
            case "free":
                for (int i = 0; i < n && i < 1000; i++) jail.Free(who);
                break;
            case "mud_monster": // blatno cudoviste: pljuje TOCNO units blata (ili manje, ako ga ubijes prije)
                monsters.Add(who, units);
                break;
            case "like_bar":    // stara pravila: i dalje rade, ali lajkovi idu sami (events: likes)
                if (!likeEvents) AddLikes(a.amount <= 0 ? 1 : a.amount);
                break;
            case "rain":        // kisa: polako pere cijeli parking
                rain.Add(who, units);
                break;
            case "clean_all":   // sve odmah cisto (pa HOLD FOR THE WIN kao inace)
                CleanAll(who);
                break;
            case "dirty_all":   // sve prljavo kao na pocetku dana
                DirtyAll(who);
                break;
            case "reset_wins":
                Wins = 0;
                Show("WINS RESET", 3f);
                break;
            case "fire_truck":
                PutBig(2, who, units);
                break;
        }
    }

    // lajkovi direktno s TikToka (events: likes, delta = novi lajkovi), bez pravila u Tikkitu
    bool likeEvents;
    void OnTikkitEvent(TkEvent e)
    {
        if (e == null || e.type != "likes" || e.delta <= 0) return;
        likeEvents = true;
        if (WinBusy) { pendingLikes += e.delta; return; }
        AddLikes(e.delta);
    }
    long pendingLikes;

    // ostatak placenog ciscenja odmah: parking, smece, auti, zid, pa blato koje ceka. vraca bajtove.
    // vrati manje od "budget" samo kad je SVE cisto
    public long CleanAnywhere(long budget)
    {
        long left = budget;
        if (left <= 0) return 0;
        left -= CleanMap(Dirt, left, true);
        // smece: komad vrijedi TrashValue. ako ostane manje od jednog komada, komad nestane a razlika ostane kao blato
        long piece = (long)TrashValue * DirtMap.Unit;
        foreach (var t in trash)
        {
            if (left < DirtMap.Unit) break;
            if (t == null || t.Gone) continue;
            t.Blast(Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward);
            liveTrash--;
            if (left >= piece) left -= piece;
            else { overflowBytes += piece - left; left = 0; }
        }
        foreach (var c in carMuds)
        {
            if (left >= c.SumBytes) { left -= c.SumBytes; c.Clear(); continue; }
            while (left > 0 && c.SumBytes > 0 && c.DirtiestPoint(out var cp))
            {
                long got = c.Wash(cp, 0.8f, left);
                if (got <= 0) break;
                left -= got;
            }
        }
        if (walls != null) left -= CleanMap(walls.Map, left, false);
        left -= TakeOverflow(left);
        return budget - left;
    }

    static long CleanMap(DirtMap m, long budget, bool spread)
    {
        if (budget <= 0 || m.SumBytes == 0) return 0;
        if (budget >= m.SumBytes) { long all = m.SumBytes; m.Clear(); return all; }
        long done = 0;
        for (int k = 0; k < 20000 && done < budget && m.SumBytes > 0; k++)
        {
            long got = spread && k < 300 ? m.Wash(m.DirtiestNear(Vector3.zero, ParkingWorld.Reach), 1.3f, 1f, budget - done) : 0;
            if (got <= 0 && m.DirtiestAnywhere(out var p)) got = m.Wash(p, 1.3f, 1f, budget - done);
            if (got <= 0) break;
            done += got;
        }
        return done;
    }

    public int LiveTrash => liveTrash;

    // sve sto je stiglo za vrijeme proslave ili ucitavanja, po redu. zove se svaki frame, nista ne ostane u redu
    public void ReleaseHeld()
    {
        for (int k = 0; k < 500 && held.Count > 0 && !WinBusy; k++) Act(held.Dequeue());
        if (held.Count == 0 && pendingLikes > 0 && !WinBusy) { long l = pendingLikes; pendingLikes = 0; AddLikes(l); }
    }

    static string NickOf(TkUser u) => Viewers.Name(u);

    readonly List<Transform> vehicles = new List<Transform>();
    public List<Transform> Vehicles()
    {
        vehicles.Clear();
        if (truck != null) vehicles.Add(truck.transform);
        if (fire != null) vehicles.Add(fire.transform);
        return vehicles;
    }

    // ---------- petlja ----------

    void Update()
    {
        EditorKeys();
        ReleaseHeld();
        Spawn();
        MoveBalls();
        if (Time.time > nextCleanup)
        {
            nextCleanup = Time.time + 0.5f;
            cars.RemoveAll(c => c == null);
            bots.RemoveAll(b => b == null);
            trash.RemoveAll(t => t == null || t.Gone);
        }
        // ako je parking bio pun, ostatak se vraca cim se nesto ocisti (brojac je cijelo vrijeme tocan)
        if (overflowBytes > 0 && Time.time > nextOverflow)
        {
            nextOverflow = Time.time + 0.25f;
            for (int k = 0; k < 4 && overflowBytes > 0; k++)
                overflowBytes -= Dirt.Splat(Dirt.RandomPoint(1f), 4f, 2000f, 0.4f, overflowBytes, DirtMap.MaxPerPixel);
            if (overflowBytes > 0 && overflowBytes < DirtMap.MinVisible) overflowBytes -= Dirt.Topup(PlayerPos, 1f, overflowBytes);
        }
        Dirt.Upload();
        groundMat.SetFloat("_WetNow", Dirt.WetNow);

        if (Time.time > nextProgress)
        {
            nextProgress = Time.time + 0.25f;
            float day = Mathf.Max(1f, DayLot + DayWall + DayCars);
            Tikkit.Progress(1f - (float)(DirtLeft / day), "dirt left " + DirtCounter.Fmt(DirtLeft));
        }
    }

    void Spawn()
    {
        if (mudQueue.Count > 0 && Time.time >= nextMud && balls.Count < MaxBalls)
        {
            nextMud = Time.time + 0.15f;
            var to = BagTarget();
            var b = Models.Bag(to + Vector3.up * DropHeight, 1f)
                    ?? Part(PrimitiveType.Sphere, null, to + Vector3.up * DropHeight, Vector3.one * 0.6f, new Color(0.05f, 0.05f, 0.05f), false);
            b.transform.rotation = Random.rotation;
            var blob = Fx.Blob(null, 1f, 1f, 0.5f);
            blob.position = to + Vector3.up * 0.01f;
            blob.localScale = Vector3.one * 0.2f;
            var job = mudQueue[0]; mudQueue.RemoveAt(0);
            var bagWho = job.who;
            balls.Add(new Falling { t = b.transform, blob = blob, to = to, who = bagWho, units = job.units, speed = 3f, spinAxis = Random.onUnitSphere, spin = Random.Range(180f, 400f) });
            ViewerTags.Add(b.transform, bagWho, 1.1f, 4.5f);
        }

        // kamioni i helikopteri redom. s cutscenama: jedno po jedno, svako sa svojom cutscenom
        if (bigQueue.Count > 0)
        {
            var next = bigQueue[0];
            bool same = next.kind == 0 ? truck != null : next.kind == 1 ? heli != null : fire != null;
            bool busy = same || cutscene.Playing;
            if (!busy)
            {
                bigQueue.RemoveAt(0);
                MonoBehaviour v;
                string title;
                Color col;
                float h;
                if (next.kind == 1) { v = heli = Helicopter.Create(this, next.who, next.units); title = "HELICOPTER!"; col = new Color(0.4f, 1f, 0.4f); h = 4.5f; }
                else if (next.kind == 2) { v = fire = FireTruck.Create(this, next.who, next.units); title = "FIRE TRUCK!"; col = new Color(1f, 0.32f, 0.25f); h = 6.4f; }
                else { v = truck = GarbageTruck.Create(this, next.who, next.units); title = "GARBAGE TRUCK!"; col = new Color(1f, 0.6f, 0.2f); h = 5.2f; }
                ViewerTags.Add(v.transform, next.who, h);
                if (CineAllowed(false)) { cutscene.Play(v, next.who, title, col); Show("", 0f); }   // u filmu vec pise ko je poslao
            }
        }

        if (botQueue.Count > 0 && bots.Count < MaxBots)
        {
            var bj = botQueue[0]; botQueue.RemoveAt(0);
            var bot = HelperBot.Create(this, bj.who, 90f, bj.units);
            bots.Add(bot);
            ViewerTags.Add(bot.transform, bot.nick, 0.9f, 9999f, 0.42f);   // roboti: manja oznaka
        }

    }

    // vreca pada blizu tebe, ispred tebe da je vidis: ne na tebe, ne na auto, ne na drugu vrecu
    Vector3 BagTarget()
    {
        var f = player.transform.forward;
        f.y = 0;
        f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
        for (int k = 0; k < 24; k++)
        {
            float spread = k < 14 ? 65f : 180f;   // prvo ispred, ako nema mjesta onda bilo gdje oko tebe
            var p = PlayerPos + Quaternion.Euler(0, Random.Range(-spread, spread), 0) * f * Random.Range(3.5f, 11f);
            p = Dirt.Clamp(p, 1.5f);
            if (Free(p)) return p;
        }
        return Dirt.Clamp(PlayerPos + f * 6f, 1.5f);
    }

    bool Free(Vector3 p)
    {
        if (Flat(p - PlayerPos) < 3f * 3f) return false;
        foreach (var c in cars) if (c != null && Flat(c.transform.position - p) < 2.8f * 2.8f) return false;
        foreach (var b in balls) if (Flat(b.to - p) < 1.3f * 1.3f) return false;
        return true;
    }

    static float Flat(Vector3 d) => d.x * d.x + d.z * d.z;

    void MoveBalls()
    {
        float dt = Time.deltaTime;
        for (int i = balls.Count - 1; i >= 0; i--)
        {
            var f = balls[i];
            if (f.t == null) { if (f.blob != null) Destroy(f.blob.gameObject); balls.RemoveAt(i); continue; }
            f.speed += 22f * dt;
            var pos = f.t.position;
            pos.y -= f.speed * dt;
            f.t.position = pos;
            f.t.Rotate(f.spinAxis, f.spin * dt, Space.World);
            float k = 1f - Mathf.Clamp01(pos.y / DropHeight);
            if (f.blob != null) f.blob.localScale = Vector3.one * Mathf.Lerp(0.25f, 1.1f, k * k);
            if (pos.y > 0f) continue;
            Land(f);
            balls.RemoveAt(i);
        }
    }

    void Land(Falling f)
    {
        if (f.blob != null) Destroy(f.blob.gameObject);
        var to = f.to;
        Fx.Burst(mudFx, to, 30, 6f, 4f);
        float dist = Vector3.Distance(to, PlayerPos);
        AudioSource.PlayClipAtPoint(splatSound, to + Vector3.up, Mathf.Clamp01(1.2f - dist / 40f));
        if (dist < 12f) player.Shake(Mathf.Lerp(1.2f, 0.2f, dist / 12f));

        // tocno kupljeni iznos: vreca i smece iz nje (po TrashValue) + ostatak kao blato
        long total = f.units;
        int pieces = 0;   // ukljucujuci samu vrecu
        if (total >= (long)TrashValue && Models.HasBags)
            pieces = 1 + (Models.HasTrash ? Mathf.Min(Random.Range(2, 5), (int)(total / (long)TrashValue) - 1) : 0);
        for (int n = 1; n < pieces; n++)
        {
            var off = Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward * Random.Range(0.6f, 1.6f);
            SpawnTrash(Dirt.Clamp(to + off, 0.5f), true);
        }
        long wallU = WallPart(total, total - pieces * (long)TrashValue);
        PutOnWall(to, wallU);
        AddDirtExact(to, 2.5f, total - pieces * (long)TrashValue - wallU, 2f);
        Counter.Added(f.who, total);

        // vreca ostane lezati, uspravno, dok je ne otpuhnes
        if (pieces > 0)
        {
            f.t.SetPositionAndRotation(to, Quaternion.Euler(Random.Range(-12f, 12f), Random.Range(0f, 360f), Random.Range(-12f, 12f)));
            MakeTrash(f.t.gameObject, to, 1.0f);
        }
        else Destroy(f.t.gameObject);
    }

    // stavi TOCNO "units" prljavstine oko tocke (do "spread" m), ostatak bilo gdje na parkingu,
    // a ako je cijeli parking pun, ceka i vrati se cim se nesto ocisti. brojac skoci tocno za units
    // brzo i TOCNO: par mrlja oko tocke, sto ne stane ide u blato koje ceka (pada polako po parkingu)
    public void AddDirtFast(Vector3 center, long units, float radius)
    {
        if (units <= 0) return;
        long bytes = units * DirtMap.Unit;
        bytes -= Dirt.SplatFast(Dirt.Clamp(center, 0.5f), radius, bytes);
        overflowBytes += bytes;
    }

    public void AddDirtExact(Vector3 center, float spread, long units, float splatRadius)
    {
        if (units <= 0) return;
        long budget = units * DirtMap.Unit;
        // "miss": kad je tu vec sve puno, ne pokusavaj jos stotinu puta (to je kocilo igru)
        int miss = 0;
        for (int k = 0; k < 120 && budget > 0 && miss < 12; k++)
        {
            var off = Random.insideUnitCircle * spread * Mathf.Min(1f, 0.3f + k / 30f);
            long got = Dirt.Splat(Dirt.Clamp(center + new Vector3(off.x, 0, off.y), 0.5f), splatRadius, 520f, 0.55f, budget);
            miss = got < 20 * DirtMap.Unit ? miss + 1 : 0;
            budget -= got;
        }
        miss = 0;
        for (int k = 0; k < 200 && budget > 0 && miss < 12; k++)
        {
            long got = Dirt.Splat(Dirt.RandomPoint(1f), 4f, 520f, 0.55f, budget);
            miss = got < 20 * DirtMap.Unit ? miss + 1 : 0;
            budget -= got;
        }
        // parking je pun jednog sloja: blato se slaze u deblje slojeve oko tocke
        for (int k = 0; k < 400 && budget > 0; k++)
        {
            var off = Random.insideUnitCircle * Mathf.Max(spread, 6f);
            budget -= Dirt.Splat(Dirt.Clamp(center + new Vector3(off.x, 0, off.y), 0.5f), 4f, 2000f, 0.4f, budget, DirtMap.MaxPerPixel);
        }
        budget -= Dirt.Topup(center, Mathf.Max(spread, 6f), budget);
        overflowBytes += budget;
    }

    public void AddOverflow(long bytes) => overflowBytes += bytes;

    // ---------- cisto / novi dan ----------

    // novi dan: TOCNO day_dirt na parkingu (blato + smece) i wall_dirt na zidu
    public void DayFill()
    {
        foreach (var t in trash) if (t != null && !t.Gone) Destroy(t.gameObject);
        trash.Clear();
        liveTrash = 0;
        overflowBytes = 0;
        if (shine != null) shine.Rearm();     // inace bi mjesta koja su sad slucajno cista "zazvonila" i skinula blato
        long lot = DayLot;
        int pieces = (int)System.Math.Min(StartTrash, lot / ((long)TrashValue * 6));   // smece najvise ~1/6 iznosa
        int made = 0;
        for (int n = 0; n < pieces; n++) { int before = liveTrash; SpawnTrash(Dirt.RandomPoint(1f)); if (liveTrash > before) made++; }
        FillLot((lot - made * (long)TrashValue) * DirtMap.Unit);
        if (walls != null) overflowBytes += walls.Fill(DayWall);
        FillCars(DayCars);
    }

    // TOCNO "units" po svim autima koji stalno stoje (podjednako, ostatak na prve). sto ne stane ide na parking
    void FillCars(long units)
    {
        foreach (var c in carMuds) c.Clear();
        if (carMuds.Count == 0) { overflowBytes += units * DirtMap.Unit; return; }
        long bytes = units * DirtMap.Unit;
        long each = bytes / carMuds.Count, extra = bytes % carMuds.Count;
        for (int i = 0; i < carMuds.Count; i++)
            overflowBytes += carMuds[i].AddExact(each + (i < extra ? 1 : 0));
    }

    // TOCNO "units" na aute blizu tocke: najblizi auto, sto ne stane ide na parking
    public void PutOnCars(Vector3 near, long units)
    {
        if (units <= 0) return;
        if (carMuds.Count == 0) { overflowBytes += units * DirtMap.Unit; return; }
        CarMud best = carMuds[0];
        float bd = float.MaxValue;
        foreach (var c in carMuds)
        {
            float d = (c.transform.position - near).sqrMagnitude * Random.Range(0.8f, 1.2f);
            if (d < bd) { bd = d; best = c; }
        }
        overflowBytes += best.AddExact(units * DirtMap.Unit);
        if (mudFx != null) Fx.Burst(mudFx, best.transform.position + Vector3.up * 1.2f, 25, 4f, 3f);
    }

    // parking TOCNO na "bytes", ispod auta koji stalno stoje je cisto (tamo se ne vidi)
    void FillLot(long bytes)
    {
        overflowBytes += Dirt.FillExact(bytes, 0.75f);
    }

    // ---------- traka lajkova ispod brojaca ----------
    public long LikesNow { get; private set; }
    public long LikesGoal => (long)Mathf.Max(1f, cfg.likes_goal);
    public long LikesDirt => (long)cfg.likes_dirt;
    public bool LikesClean => cfg.likes_mode == "clean";
    public bool ShowLikes => cfg.show_likes;

    void AddLikes(long likes)
    {
        if (likes <= 0) return;
        LikesNow += likes;
        // svako punjenje trake se racuna: 3 punjenja odjednom = jedan efekt x3 (nista se ne baca)
        long fills = LikesNow / LikesGoal;
        if (fills <= 0) return;
        LikesNow -= fills * LikesGoal;
        long u = LikesDirt * System.Math.Min(fills, 1000000000L / System.Math.Max(1L, LikesDirt));
        if (LikesClean) LikesCleanNow(u); else LikesAddNow(u);
    }

    // puna traka: TOCNO units blata ispred tebe
    void LikesAddNow(long units)
    {
        if (units <= 0) return;
        var p = PlayerPos + PlayerForward * 8f;
        AddDirtExact(p, 6f, units, 1.6f);
        if (mudFx != null) Fx.Burst(mudFx, new Vector3(p.x, 0.3f, p.z), 60, 8f, 8f);
        AudioSource.PlayClipAtPoint(splatSound, PlayerEye.position, 1f);
        Counter.Added(DirtCounter.LikesName, units);
        Show("LIKES +" + DirtCounter.Short(units), 2.5f);
    }

    // puna traka: TOCNO units (ili sve sto ima) ocisti, najprije oko tebe
    void LikesCleanNow(long units)
    {
        long budget = units * DirtMap.Unit, done = 0;
        for (int k = 0; k < 400 && done < budget && Dirt.SumBytes > 0; k++)
        {
            long got = Dirt.Wash(Dirt.DirtiestNear(PlayerPos, 15f), 1.4f, 1f, budget - done);
            if (got <= 0) break;
            done += got;
        }
        done += CleanAnywhere(budget - done);
        AudioSource.PlayClipAtPoint(Fx.Chime(), PlayerEye.position, 0.8f);
        long u = done / DirtMap.Unit;
        if (u > 0) Counter.Cleaned(DirtCounter.LikesName, u);
        Show(u > 0 ? "LIKES CLEAN " + DirtCounter.Short(u) : "LIKES: ALREADY CLEAN", 2.5f);
    }

    public string WinsText => cfg.win_goal >= 1 ? Wins + "/" + Mathf.RoundToInt(cfg.win_goal) : Wins.ToString();
    public int WinGoal => cfg.win_goal >= 1 ? Mathf.RoundToInt(cfg.win_goal) : 0;

    // akcija clean_all: TOCNO sve sto je ostalo (parking, zid, smece) nestane i ide na ime tko je poslao
    void CleanAll(string who)
    {
        monsters.KillNow();     // i cudoviste nestane (njegovo blato padne pa se odmah ocisti)
        long before = (long)System.Math.Round(DirtLeft);
        foreach (var t in trash) if (t != null && !t.Gone) Destroy(t.gameObject);
        trash.Clear();
        liveTrash = 0;
        overflowBytes = 0;
        Dirt.Clear();
        if (walls != null) walls.Map.Clear();
        foreach (var c in carMuds) c.Clear();
        if (shine != null) shine.Rearm();
        var eye = PlayerEye.position;
        AudioSource.PlayClipAtPoint(Fx.Whoosh(), eye, 1f);
        AudioSource.PlayClipAtPoint(Fx.Chime(), eye, 1f);
        Show("CLEAN ALL BY " + who.ToUpperInvariant(), 3f);
        if (before > 0) Counter.Cleaned(who, before);
        Tikkit.Say(who + " cleaned the whole parking lot!");
    }

    // akcija dirty_all: parking i zid na pocetni iznos (kao meteor bez SAVE), tocno koliko je dodano ide na ime
    void DirtyAll(string who)
    {
        long added = ResetDirt();
        var p = PlayerPos + PlayerForward * 8f;
        if (mudFx != null) for (int i = 0; i < 4; i++) Fx.Burst(mudFx, new Vector3(p.x, 0.2f, p.z), 80, 10f, 14f);
        AudioSource.PlayClipAtPoint(splatSound, PlayerEye.position, 1f);
        AudioSource.PlayClipAtPoint(Fx.Boom(), PlayerEye.position, 0.8f);
        ShakePlayer(1.2f);
        Show("DIRTY ALL BY " + who.ToUpperInvariant(), 3f);
        if (added > 0) Counter.Added(who, added);
        Tikkit.Say(who + " made the whole parking lot dirty!");
    }

    // meteor nije spasen: parking i zid barem na pocetnom iznosu. vraca koliko je dodano (tocno)
    public long ResetDirt()
    {
        double before = DirtLeft;
        long lotNow = Dirt.SumBytes + overflowBytes;
        long lotDay = System.Math.Max(0, DayLot - liveTrash * (long)TrashValue) * DirtMap.Unit;
        if (lotNow < lotDay) { overflowBytes = 0; FillLot(lotDay); }
        if (walls != null && walls.Map.SumBytes < DayWall * DirtMap.Unit) overflowBytes += walls.Fill(DayWall);
        if (CarBytes < DayCars * DirtMap.Unit) FillCars(DayCars);
        return (long)System.Math.Round(DirtLeft - before);
    }

    // dio gifta za zid I aute (u jedinicama), najvise "max". PutOnWall ga onda podijeli
    float WallPct => walls != null ? cfg.wall_share : 0f;
    float CarPct => carMuds.Count > 0 ? cfg.car_share : 0f;
    public long WallPart(long total, long max)
    {
        if (total <= 0 || WallPct + CarPct <= 0f) return 0;
        long u = (long)System.Math.Round(total * (double)(WallPct + CarPct) / 100.0);
        return System.Math.Max(0, System.Math.Min(u, max));
    }

    // TOCNO "units": dio na aute (car_share), ostatak na zid blizu tocke (sto ne stane ceka i vrati se kao i na parkingu)
    public void PutOnWall(Vector3 near, long units)
    {
        if (units <= 0) return;
        float all = WallPct + CarPct;
        if (all <= 0f) { overflowBytes += units * DirtMap.Unit; return; }
        long carU = (long)System.Math.Round(units * (double)CarPct / all);
        long wallU = units - carU;
        PutOnCars(near, carU);
        if (wallU > 0)
        {
            if (walls != null) overflowBytes += walls.AddExact(near, wallU);
            else overflowBytes += wallU * DirtMap.Unit;
        }
    }

    // zadnja prljava mjesta (parking, zid, smece) za strelice
    readonly List<Vector3> tmpSpots = new List<Vector3>();
    public void DirtySpots(List<Vector3> into, int max)
    {
        into.Clear();
        Dirt.DirtySpots(tmpSpots, max, 4f);
        into.AddRange(tmpSpots);
        if (walls != null) { walls.DirtySpots(tmpSpots, 3); into.AddRange(tmpSpots); }
        int carSpots = 0;
        foreach (var c in carMuds) { if (carSpots >= 4) break; if (c.DirtiestPoint(out var cp)) { into.Add(cp); carSpots++; } }
        foreach (var t in trash) { if (into.Count >= max + 3) break; if (t != null && !t.Gone) into.Add(t.transform.position); }
    }

    // ---------- smece ----------

    bool UnderCar(Vector3 p)
    {
        foreach (var c in fixedCarSpots) if ((c - p).sqrMagnitude < 2.6f * 2.6f) return true;
        return false;
    }

    void SpawnTrash(Vector3 pos, bool force = false)
    {
        if (!force && liveTrash >= MaxTrash) return;
        for (int k = 0; k < 12 && UnderCar(pos); k++) pos = Dirt.RandomPoint(1f);    // ispod auta se ne vidi
        var go = Models.Trash(pos, TrashScale);
        if (go != null) MakeTrash(go, pos, 0.2f);
    }

    // od objekta napravi smece koje se moze otpuhati, sa sjenom ispod
    Trash MakeTrash(GameObject go, Vector3 pos, float shadow)
    {
        var blob = Fx.Blob(go.transform, 1f, 1f, 0.45f);
        blob.SetPositionAndRotation(new Vector3(pos.x, 0.008f, pos.z), Quaternion.Euler(90, 0, 0));
        float ls = Mathf.Max(go.transform.lossyScale.x, 0.001f);
        blob.localScale = Vector3.one * (shadow / ls);
        foreach (var tr in go.GetComponentsInChildren<Transform>()) tr.gameObject.layer = SmallLayer;
        var t = go.AddComponent<Trash>();
        t.blob = blob;
        t.Init();
        trash.Add(t);
        liveTrash++;
        return t;
    }

    // smece koje leti (iz kamiona): sleti i ostane lezati
    public bool FlingTrash(Vector3 pos, Vector3 vel, bool bag)
    {
        var go = bag ? Models.Bag(pos, 1f) : Models.Trash(pos, TrashScale);
        if (go == null) return false;
        go.transform.rotation = Random.rotation;
        var t = MakeTrash(go, pos, bag ? 1f : 0.2f);
        t.Fling(vel);
        return true;
    }

    // velika eksplozija smeca: cestice, zvuk, tresenje kamere
    public void Explosion(Vector3 pos, float strength)
    {
        Fx.Burst(mudFx, pos, 120, 9f, 8f);
        Fx.Burst(paperFx, pos + Vector3.up, 90, 8f, 7f);
        float dist = Vector3.Distance(new Vector3(pos.x, 0, pos.z), PlayerPos);
        AudioSource.PlayClipAtPoint(splatSound, pos, 1f);
        AudioSource.PlayClipAtPoint(splatSound, pos + Vector3.up, 0.8f);
        AudioSource.PlayClipAtPoint(Fx.Boom(), pos, 1f);
        if (dist < 25f) player.Shake(Mathf.Lerp(strength, 0.3f, dist / 25f));
    }

    // mlaz pogodio tlo: sve smece blizu odleti od igraca. vraca koliko je "prljavstine" time ocisceno
    public float BlastTrash(Vector3 hit, Vector3 from)
    {
        float got = 0;
        foreach (var t in trash)
        {
            if (t == null || t.Gone) continue;
            var d = t.transform.position - hit;
            d.y = 0;
            if (d.sqrMagnitude > 1.4f * 1.4f) continue;
            var dir = t.transform.position - from;
            dir.y = 0;
            t.Blast(dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward);
            liveTrash--;
            got += TrashValue;
        }
        return got;
    }

    // robot usisava smece oko sebe
    // vraca koliko je komada usisano (najvise maxPieces)
    public int SuckTrash(Vector3 pos, float radius, Transform into, int maxPieces)
    {
        int got = 0;
        foreach (var t in trash)
        {
            if (t == null || t.Gone) continue;
            var d = t.transform.position - pos;
            d.y = 0;
            if (d.sqrMagnitude > radius * radius) continue;
            if (got >= maxPieces) break;
            t.Suck(into);
            liveTrash--;
            got++;
        }
        return got;
    }

    public void Show(string text, float seconds)
    {
        banner = text;
        bannerUntil = Time.time + seconds;
    }

    // ---------- pomocno ----------

    // kocka/valjak/kugla bez collidera, u zadanoj boji. materijal se dijeli izmedu svih istih boja (manje draw callova)
    static readonly Dictionary<Color, Material> partMats = new Dictionary<Color, Material>();
    static Material partBase;

    // osnovni materijal za kocke: URP Lit koji sigurno ide u build (stari default materijal je u buildu ljubicast)
    static Material PartBaseMaterial(Material primitiveDefault)
    {
        var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        if (rp != null && rp.defaultMaterial != null) return rp.defaultMaterial;
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit != null) return new Material(lit);
        return primitiveDefault;
    }

    public static GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color color, bool shadows = true)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        if (partBase == null) partBase = PartBaseMaterial(r.sharedMaterial);
        if (!partMats.TryGetValue(color, out var mat) || mat == null)
        {
            mat = new Material(partBase) { enableInstancing = true };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            mat.color = color;
            partMats[color] = mat;
        }
        r.sharedMaterial = mat;
        r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        return go;
    }

    void EditorKeys()
    {
#if UNITY_EDITOR
        if (Controls.Digit(1)) Act(new TkAction { action = "add_mud", amount = 5, user = new TkUser { nick = "test_mud" } });
        if (Controls.Digit(2)) Act(new TkAction { action = "helper", amount = 1, user = new TkUser { nick = "test_bot" } });
        if (Controls.Digit(6)) Act(new TkAction { action = "helicopter", amount = 1, user = new TkUser { nick = "whale" } });
        if (Controls.Digit(5)) Act(new TkAction { action = "turbo", amount = 1, user = new TkUser { nick = "helper_fan" } });
        if (Controls.Digit(3)) Act(new TkAction { action = "fire_truck", amount = 1, user = new TkUser { nick = "firefighter" } });
        if (Controls.Digit(4)) Act(new TkAction { action = "garbage_truck", amount = 1, user = new TkUser { nick = "big_gifter" } });
        if (Controls.Digit(7)) Act(new TkAction { action = "reset", amount = 1, user = new TkUser { nick = "froge" } });
        if (Controls.Digit(8)) Act(new TkAction { action = "save", amount = 1, user = new TkUser { nick = "heartbreak_joey" } });
        if (Controls.Digit(9)) Act(new TkAction { action = "jail", amount = 1, user = new TkUser { nick = "copper" } });
        if (Controls.Digit(0)) Act(new TkAction { action = "free", amount = 1, user = new TkUser { nick = "lawyer" } });
        if (Controls.TestWin) winHold.TestWin();   // F5: odmah pobjeda + ekran s rezultatima

#endif
    }
}
