using UnityEngine;
using UnityEngine.Rendering.Universal;

// ti si covjek s peracem. kamera u visini ociju, vidi se samo pistolj
// WASD / strelice hodas, Shift trcis, mis gledas, lijevi klik peres. ESC pusti mis, klik ga opet uhvati
public class PlayerWasher : MonoBehaviour
{
    public float walk = 6f, run = 11f, lookSpeed = 0.1f, reach = 14f, eye = 1.7f;

    ParkingGame game;
    Transform body, gun, tip;
    CharacterController cc;
    Vector3 gunRest;
    LineRenderer core, outer;
    ParticleSystem splash, mist, chunks, sparks, drops, sheet;
    Material jetMat;
    bool turboLook;
    AudioSource hiss, grit;
    ParticleSystem flakes, foam;
    float mudLevel;          // 0..1: koliko upravo skidas blato (zvuk, trzaj)
    bool mudThisFrame;
    double cleaned;
    // sitni ostatak koji se sam pocisti (StallShine) ide istim putem kao pranje
    public void AddCleaned(double units) => cleaned += units;
    float yaw, pitch = 12f, nextReport, shake, recoil;
    bool wasOnGround;
    Vector3 lastHit;

    public void Init(ParkingGame g)
    {
        game = g;
        var cam = view = GetComponent<Camera>();
        cam.fieldOfView = 70;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 300;
        // ostri rubovi i post-processing (bloom, boje iz Global Volume)
        var urp = cam.GetUniversalAdditionalCameraData();
        if (urp != null)
        {
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urp.antialiasingQuality = AntialiasingQuality.Medium;
            urp.renderPostProcessing = true;
        }
        // tijelo s CharacterControllerom (ne prolazi kroz aute, lampe ni rub parkinga), kamera mu je u glavi
        body = new GameObject("Player").transform;
        body.position = new Vector3(0, 0.05f, -ParkingWorld.Lot.y / 2f + 6f);   // juzni dio parkinga, gleda prema prodavnici
        cc = body.gameObject.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.35f;
        cc.center = new Vector3(0, 0.9f, 0);
        cc.stepOffset = 0.2f;
        cc.skinWidth = 0.03f;
        transform.SetParent(body, false);
        transform.localPosition = new Vector3(0, eye, 0);

        // perac u rukama: pravi model ako postoji (Assets/Resources/Models/WasherGun.fbx), inace kocke
        gun = new GameObject("Washer gun").transform;
        gun.SetParent(transform, false);
        if (!LoadGunModel()) BuildCubeGun();
        gun.localPosition = gunRest;
        gun.localRotation = Quaternion.LookRotation(new Vector3(0, 0, 9f) - gunRest);
        foreach (var r in gun.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // mlaz: tanka jaka jezgra + siri proziran omotac
        // mlaz: tanka jaka jezgra s prugama koje jure + tanak proziran omotac (bez bijelog oblaka)
        var js = Resources.Load<Shader>("PeracinaJet");
        jetMat = js != null ? new Material(js) : game.JetMat;
        core = Line("Jet core", 0.035f, 0.12f, new Color(0.92f, 0.97f, 1f, 1f), new Color(0.75f, 0.9f, 1f, 0.9f));
        outer = Line("Jet sheath", 0.07f, 0.28f, new Color(0.7f, 0.86f, 1f, 0.28f), new Color(0.75f, 0.9f, 1f, 0.08f));
        core.positionCount = outer.positionCount = 14;

        sparks = Fx.System("turbo sparks", new Color(1f, 0.85f, 0.2f, 1f), new Color(1f, 0.55f, 0.1f, 1f), 0.09f, 0.5f, 1.2f, 500);
        // prskanje: tanke izduzene kapljice koje lete u lepezu (ne kugle)
        splash = Fx.System("splash", new Color(0.78f, 0.9f, 1f, 0.85f), new Color(0.95f, 0.98f, 1f, 0.6f), 0.045f, 0.45f, 2.6f, 1400);
        Fx.Stretch(splash, 0.06f, 1.5f);
        // kapljice koje lete duz mlaza
        drops = Fx.System("jet drops", new Color(0.85f, 0.95f, 1f, 0.7f), new Color(1f, 1f, 1f, 0.45f), 0.03f, 0.22f, 0.6f, 800);
        Fx.Stretch(drops, 0.035f, 1.2f);
        // niska vodena "lepeza" koja klizi po tlu od mjesta udarca
        sheet = Fx.System("water sheet", new Color(0.75f, 0.88f, 1f, 0.35f), new Color(0.9f, 0.96f, 1f, 0.2f), 0.18f, 0.35f, 0.4f, 400, 1.8f);
        // samo malo izmaglice, jedva vidljivo, da ne zaklanja pogled
        mist = Fx.System("mist", new Color(1f, 1f, 1f, 0.04f), new Color(0.85f, 0.93f, 1f, 0.02f), 0.35f, 0.7f, -0.05f, 120, 1.5f);
        chunks = Fx.System("chunks", new Color(0.36f, 0.25f, 0.12f), new Color(0.22f, 0.15f, 0.07f), 0.13f, 0.8f, 2.2f, 800);

        // komadi blata koji se ljuste i lete (vrte se), i pjena koja ostane na mjestu udarca
        flakes = Fx.System("mud flakes", new Color(0.3f, 0.2f, 0.09f), new Color(0.2f, 0.13f, 0.06f), 0.1f, 0.9f, 3.4f, 900);
        foam = Fx.System("foam", new Color(1f, 1f, 1f, 0.55f), new Color(0.92f, 0.96f, 1f, 0f), 0.3f, 1.3f, -0.02f, 500, 1.7f);
        grit = gameObject.AddComponent<AudioSource>();
        grit.clip = Fx.MudGrit();
        grit.loop = true;
        grit.volume = 0;
        grit.Play();

        hiss = gameObject.AddComponent<AudioSource>();
        hiss.clip = Fx.WasherLoop();
        hiss.loop = true;
        hiss.volume = 0;
        hiss.Play();

        Lock(true);
    }

    bool LoadGunModel()
    {
        // novi perac (ParkModels.bytes): mlaznica gleda +z, vrh na (0, .04, 1.05)
        var kg = ParkKit.Spawn("washer_gun", gun, Vector3.zero, Quaternion.identity, 1f, false, Color.white);
        if (kg != null)
        {
            tip = new GameObject("Tip").transform;
            tip.SetParent(kg.transform, false);
            tip.localPosition = new Vector3(0, 0.04f, 1.05f);
            gunRest = new Vector3(0.22f, -0.27f, 0.36f);
            return true;
        }
        var prefab = Resources.Load<GameObject>("Models/WasherGun");
        if (prefab == null) return false;
        var b = MeshBake.Get(prefab);
        if (!b.markers.TryGetValue("Tip", out var tipP)) return false;

        // okreni model da mlaznica gleda naprijed (+z), a baterija dolje
        var rot = Quaternion.FromToRotation(tipP.normalized, Vector3.forward);
        if (b.markers.TryGetValue("Battery", out var bat) && (rot * bat).y > (rot * tipP).y)
            rot = Quaternion.AngleAxis(180, Vector3.forward) * rot;
        // ako je Unity krivo procitao jedinice, vrati na ~1 m
        float len = tipP.magnitude;
        float s = len < 0.5f || len > 2f ? 1.05f / Mathf.Max(len, 0.001f) : 1f;

        var m = MeshBake.Spawn(b, "Model", gun, Vector3.zero, rot, s, false);
        tip = new GameObject("Tip").transform;
        tip.SetParent(m.transform, false);
        tip.localPosition = tipP;
        gunRest = new Vector3(0.2f, -0.34f, 0.22f);
        return true;
    }

    void BuildCubeGun()
    {
        gunRest = new Vector3(0.3f, -0.3f, 0.55f);
        var yellow = new Color(1f, 0.78f, 0.1f);
        var black = new Color(0.1f, 0.1f, 0.1f);
        ParkingGame.Part(PrimitiveType.Cube, gun, Vector3.zero, new Vector3(0.1f, 0.13f, 0.34f), yellow);
        var lance = ParkingGame.Part(PrimitiveType.Cylinder, gun, new Vector3(0, 0.02f, 0.45f), new Vector3(0.028f, 0.28f, 0.028f), new Color(0.7f, 0.7f, 0.72f));
        lance.transform.localRotation = Quaternion.Euler(90, 0, 0);
        tip = new GameObject("Tip").transform;
        tip.SetParent(gun, false);
        tip.localPosition = new Vector3(0, 0.02f, 0.76f);
    }

    static Transform Find(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            var f = Find(c, name);
            if (f != null) return f;
        }
        return null;
    }

    // turbo: zlatni, siri mlaz
    void SetTurboLook(bool on)
    {
        turboLook = on;
        float w = on ? Mathf.Clamp(game.Settings.turbo_width, 100f, 500f) / 100f : 1f;
        core.startWidth = 0.035f * (on ? 1.5f : 1f);
        core.endWidth = 0.12f * Mathf.Sqrt(w) * (on ? 1.3f : 1f);
        outer.startWidth = 0.07f * (on ? 1.5f : 1f);
        outer.endWidth = 0.28f * w;
        core.startColor = on ? new Color(1f, 0.95f, 0.6f, 1f) : new Color(0.92f, 0.97f, 1f, 1f);
        core.endColor = on ? new Color(1f, 0.75f, 0.2f, 0.95f) : new Color(0.75f, 0.9f, 1f, 0.9f);
        outer.startColor = on ? new Color(1f, 0.8f, 0.3f, 0.4f) : new Color(0.7f, 0.86f, 1f, 0.28f);
        outer.endColor = on ? new Color(1f, 0.6f, 0.1f, 0.15f) : new Color(0.75f, 0.9f, 1f, 0.08f);
    }

    LineRenderer Line(string name, float w0, float w1, Color c0, Color c1)
    {
        var l = new GameObject(name).AddComponent<LineRenderer>();
        l.material = jetMat;
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        l.positionCount = 8;
        l.startWidth = w0;
        l.endWidth = w1;
        l.startColor = c0;
        l.endColor = c1;
        l.enabled = false;
        return l;
    }

    public void Shake(float amount) => shake = Mathf.Max(shake, amount);

    // tijekom cutscene: ne hoda, ne gleda, ne pere
    public bool Frozen { get; set; }
    // zatvor: ne hoda, ne pere, ali moze gledati okolo
    public bool Jailed { get; set; }
    Camera view;

    // polozeno: 70 okomito. uspravno: sirina ostane oko 75 stupnjeva, da se vidi parking
    public static float FovFor(float aspect, float landscapeV, float portraitH)
    {
        if (aspect >= 1f) return landscapeV;
        float v = 2f * Mathf.Atan(Mathf.Tan(portraitH * 0.5f * Mathf.Deg2Rad) / aspect) * Mathf.Rad2Deg;
        return Mathf.Clamp(v, landscapeV, 100f);
    }
    bool wasOnWall;
    float bank;                                   // koliko bajtova perac jos smije oprati (puni se wash_rate u sekundi)
    long WashBudget => (long)Mathf.Max(0f, bank);
    Vector3 lastWallHit;
    // koliko si ocistio u zadnjoj minuti (za procjenu "koliko treba za cijeli parking", F3)
    readonly float[] perSecond = new float[60];
    int secIndex = -1;
    public float CleanedLastMinute { get { float t = 0; foreach (var v in perSecond) t += v; return t; } }

    void Update()
    {
        if (view != null) view.fieldOfView = FovFor(view.aspect, 70f, 75f);
        if (Frozen || PauseMenu.IsOpen) { Spray(false); return; }
        if (Controls.FireDown && Cursor.lockState != CursorLockMode.Locked) { Lock(true); return; }
        bool locked = Cursor.lockState == CursorLockMode.Locked;

        if (locked)
        {
            var d = Controls.Look * lookSpeed * PauseMenu.MouseSens;
            yaw += d.x;
            pitch = Mathf.Clamp(pitch - d.y, -80f, 85f);
        }

        var mv = Jailed ? Vector2.zero : Controls.Move;
        body.rotation = Quaternion.Euler(0, yaw, 0);
        var step = body.rotation * new Vector3(mv.x, 0, mv.y).normalized * (Controls.Sprint ? run : walk);
        cc.Move((step + Vector3.down * 5f) * Time.deltaTime);
        // lagano ljuljanje kad hodas
        float bob = mv.sqrMagnitude > 0.01f ? Mathf.Sin(Time.time * (Controls.Sprint ? 14f : 10f)) * 0.04f : 0f;
        transform.localPosition = new Vector3(0, eye + bob, 0);

        bool on = locked && Controls.Fire && !Jailed;
        shake = Mathf.MoveTowards(shake, on ? 0.15f : 0f, Time.deltaTime * 3f);
        // glatko tresenje (sum), ne nasumicno svaki frame jer to izgleda kao trzanje
        float tt = Time.time * 18f;
        var jitter = new Vector3(Mathf.PerlinNoise(tt, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, tt) - 0.5f, 0) * (2f * shake);
        transform.localRotation = Quaternion.Euler(pitch + jitter.x, jitter.y, 0);

        recoil = Mathf.Lerp(recoil, on ? 1f : 0f, Time.deltaTime * 12f);
        // trzaj: pistolj se odgurne kad krene mlaz i drhti, jace kad skida blato (i na turbu)
        float shakeK = 0.008f + 0.012f * mudLevel + (game.TurboLeft > 0f ? 0.006f : 0f);
        float buzz = Mathf.Sin(tt * 61f) * 0.0025f * recoil * (0.5f + mudLevel);
        gun.localPosition = gunRest + new Vector3(0, 0.01f, -0.04f - 0.015f * mudLevel) * recoil
                            + new Vector3(Mathf.PerlinNoise(tt * 2.3f, 5f) - 0.5f, Mathf.PerlinNoise(9f, tt * 2.3f) - 0.5f, 0) * shakeK * recoil
                            + new Vector3(0, buzz, 0);
        gun.localRotation = Quaternion.LookRotation(new Vector3(0, 0, 9f) - gunRest) * Quaternion.Euler(-4f * recoil - 2.5f * mudLevel * recoil + buzz * 120f, 0, 0);

        Spray(on);
    }

    void Spray(bool on)
    {
        hiss.volume = Mathf.MoveTowards(hiss.volume, on ? 0.55f : 0f, Time.deltaTime * 4f);
        bool turbo = game.TurboLeft > 0f;
        // na blatu mlaz zvuci dublje i "pjeskovito", na cistom svjetlije
        mudLevel = Mathf.MoveTowards(mudLevel, on && mudThisFrame ? 1f : 0f, Time.deltaTime * (mudThisFrame ? 8f : 3f));
        mudThisFrame = false;
        hiss.pitch = (turbo ? 1.15f : 1f) * Mathf.Lerp(1.05f, 0.9f, mudLevel) + Random.Range(-0.01f, 0.01f);
        grit.volume = Mathf.MoveTowards(grit.volume, on ? mudLevel * 0.55f : 0f, Time.deltaTime * 6f);
        grit.pitch = (turbo ? 1.1f : 1f) + Random.Range(-0.02f, 0.02f);
        if (turbo != turboLook) SetTurboLook(turbo);
        core.enabled = outer.enabled = on;
        // perac ima brzinu: svake sekunde smije skinuti najvise wash_rate (turbo brze). kad mases prebrzo, ostaju trake
        float rate = Mathf.Max(1f, game.Settings.wash_rate) * DirtMap.Unit * (turbo ? Mathf.Clamp(game.Settings.turbo_width, 100f, 500f) / 100f : 1f);
        bank = Mathf.Min(bank + rate * Time.deltaTime, rate * 0.25f);

        if (on)
        {
            var ray = new Ray(transform.position, transform.forward);
            bool ground = new Plane(Vector3.up, 0).Raycast(ray, out float d) && d <= reach;
            // zid je ispred tla?
            bool wall = Physics.Raycast(ray, out var wh, reach, 1 << Walls.Layer) && (!ground || wh.distance < d) && game.WallsRef != null;
            if (wall) { ground = false; d = wh.distance; }
            // auto ispred svega?
            CarMud carHit = null;
            if (Physics.Raycast(ray, out var ch, reach, 1 << CarMud.Layer) && (!(ground || wall) || ch.distance < d))
            {
                carHit = ch.collider.GetComponentInParent<CarMud>();
                if (carHit != null) { ground = false; wall = false; d = ch.distance; }
            }
            // cudoviste ispred svega?
            MudMonster monster = null;
            if (Physics.Raycast(ray, out var mh, reach, 1 << MudMonster.Layer) && (!(ground || wall || carHit != null) || mh.distance < d))
            {
                monster = MudMonster.Hit(mh.collider);
                if (monster != null) { ground = false; wall = false; carHit = null; d = mh.distance; }
            }
            bool car = carHit != null;
            bool mon = monster != null;
            var end = ground || wall || car || mon ? ray.GetPoint(d) : ray.GetPoint(reach);
            DrawJet(core, tip.position, end, 0.004f);
            DrawJet(outer, tip.position, end, 0.02f);
            JetDrops(tip.position, end, turbo);

            if (ground)
            {
                float r = 0.45f + game.Power * 0.05f;
                if (turbo) r *= Mathf.Clamp(game.Settings.turbo_width, 100f, 500f) / 100f;
                long bytes = wasOnGround ? game.Dirt.WashLine(lastHit, end, r, WashBudget) : game.Dirt.Wash(end, r, 1f, WashBudget);
                bank -= bytes;
                float trashGot = game.BlastTrash(end, transform.position);
                float got = bytes / (float)DirtMap.Unit + trashGot;
                cleaned += bytes / (double)DirtMap.Unit + trashGot;
                lastHit = end;

                var back = (transform.position - end);
                back.y = 0;
                back = back.normalized;
                Impact(end, Vector3.up, back, turbo, got > 0.5f);
                int bits = Mathf.Clamp(Mathf.RoundToInt(got / 25f), 0, 10);
                if (bits > 0) Fx.Burst(chunks, end, bits, 4f, 2.5f, back * 0.8f);
                if (got > 0.5f) Flakes(end, Vector3.up, back, got);
                Foam(end, Vector3.up);
            }
            if (wall)
            {
                float r = 0.45f + game.Power * 0.05f;
                if (turbo) r *= Mathf.Clamp(game.Settings.turbo_width, 100f, 500f) / 100f;
                long wb = game.WallsRef.Wash(end, r, lastWallHit, wasOnWall, WashBudget);
                bank -= wb;
                cleaned += wb / (double)DirtMap.Unit;
                lastWallHit = end;
                Impact(end, wh.normal, wh.normal, turbo, wb > 0);
                if (wb > 0) Flakes(end, wh.normal, wh.normal, wb / (float)DirtMap.Unit);
            }
            if (mon)
            {
                long mb = monster.Wash(WashBudget, end);
                bank -= mb;
                Impact(end, mh.normal, mh.normal, turbo, mb > 0);
                if (mb > 0) Flakes(end, mh.normal, mh.normal, mb / (float)DirtMap.Unit);
            }
            if (car)
            {
                float r = 0.45f + game.Power * 0.05f;
                if (turbo) r *= Mathf.Clamp(game.Settings.turbo_width, 100f, 500f) / 100f;
                long cb = carHit.Wash(end, r, WashBudget);
                bank -= cb;
                cleaned += cb / (double)DirtMap.Unit;
                Impact(end, ch.normal, ch.normal, turbo, cb > 0);
                if (cb > 0) Flakes(end, ch.normal, ch.normal, cb / (float)DirtMap.Unit);
                Foam(end, ch.normal);
            }
            wasOnGround = ground;
            wasOnWall = wall;
        }
        else { wasOnGround = false; wasOnWall = false; }

        if (Time.time > nextReport)
        {
            nextReport = Time.time + 0.4f;
            long whole = (long)cleaned;      // ostatak ispod 1 se prenosi, nista se ne gubi
            if (whole > 0) game.Counter.Cleaned("", whole);
            int sec = (int)Time.time % 60;
            if (sec != secIndex) { secIndex = sec; perSecond[sec] = 0; }
            perSecond[sec] += whole;
            cleaned -= whole;
        }
    }

    // udarac mlaza: kapljice se razlete u lepezu oko tocke, odbijaju se od podloge
    // komadi blata: odlijecu od mjesta pranja, vrte se i padaju. vise skinutog blata = vise komada
    void Flakes(Vector3 p, Vector3 n, Vector3 back, float units)
    {
        mudThisFrame = true;
        int count = Mathf.Clamp(Mathf.RoundToInt(units / 6f), 1, 7);
        var e = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        var t1 = Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
        var t2 = Vector3.Cross(n, t1);
        for (int k = 0; k < count; k++)
        {
            float a = Random.value * Mathf.PI * 2f;
            var side = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
            e.position = p + n * 0.04f + side * Random.Range(0f, 0.15f);
            e.velocity = side * Random.Range(1.2f, 3.2f) + n * Random.Range(1.5f, 4.2f) + back * Random.Range(0.4f, 1.6f);
            e.startSize = Random.Range(0.05f, 0.13f);
            e.startLifetime = Random.Range(0.6f, 1.0f);
            e.rotation = Random.Range(0f, 360f);
            e.angularVelocity = Random.Range(-720f, 720f);
            float sh = Random.Range(0.75f, 1.15f);
            e.startColor = new Color(0.34f * sh, 0.23f * sh, 0.1f * sh, 1f);
            flakes.Emit(e, 1);
        }
    }

    // pjena na mjestu udarca: meke bijele mrlje koje kratko stoje pa nestanu
    void Foam(Vector3 p, Vector3 n)
    {
        if (Random.value > 0.55f) return;
        var e = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        var off = Random.insideUnitCircle * 0.35f;
        var t1 = Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
        var t2 = Vector3.Cross(n, t1);
        e.position = p + n * 0.05f + t1 * off.x + t2 * off.y;
        e.velocity = (t1 * off.x + t2 * off.y) * 0.6f;
        e.startSize = Random.Range(0.18f, 0.38f);
        e.startLifetime = Random.Range(0.9f, 1.5f);
        foam.Emit(e, 1);
    }

    void Impact(Vector3 p, Vector3 n, Vector3 back, bool turbo, bool dirty)
    {
        var e = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        var t1 = Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
        var t2 = Vector3.Cross(n, t1);
        var into = (p - transform.position).normalized;
        // dio mlaza koji klizi po podlozi dalje od tebe
        var slide = (into - n * Vector3.Dot(into, n)).normalized;
        var dirtyCol = new Color(0.62f, 0.52f, 0.38f, 0.8f);
        for (int k = 0; k < 4; k++)
        {
            float a = Random.value * Mathf.PI * 2f;
            var side = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
            float sp = Random.Range(2.5f, 6.5f);
            var v = side * sp + n * Random.Range(1f, 3.8f) + slide * Random.Range(0.5f, 3.5f) + back * 0.6f;
            e.position = p + n * 0.03f + side * Random.Range(0f, 0.12f);
            e.velocity = v;
            e.startSize = Random.Range(0.025f, 0.055f);
            e.startLifetime = Random.Range(0.25f, 0.5f);
            // kad skida blato, kapljice su malo smedje
            e.startColor = dirty && Random.value < 0.35f ? dirtyCol : new Color(0.82f, 0.93f, 1f, 0.85f);
            splash.Emit(e, 1);
        }
        var s = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int k = 0; k < 1; k++)
        {
            float a = Random.Range(-0.9f, 0.9f);
            var dir = Quaternion.AngleAxis(a * Mathf.Rad2Deg, n) * (slide.sqrMagnitude > 0.01f ? slide : t1);
            s.position = p + n * 0.02f;
            s.velocity = dir * Random.Range(2f, 4f) + n * 0.3f;
            sheet.Emit(s, 1);
        }
        if (turbo) Fx.Burst(sparks, p, 3, 4f, 3f, back);
        if (Random.value < 0.04f) Fx.Burst(mist, p, 1, 0.5f, 0.4f);
    }

    // kapljice koje lete duz mlaza, tik uz njega
    void JetDrops(Vector3 a, Vector3 b, bool turbo)
    {
        var e = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        var dir = (b - a);
        float len = dir.magnitude;
        if (len < 0.1f) return;
        dir /= len;
        int n = turbo ? 2 : 1;
        for (int k = 0; k < n; k++)
        {
            float t = Random.Range(0.15f, 0.95f);
            var p = Vector3.Lerp(a, b, t);
            p.y -= Mathf.Sin(t * Mathf.PI) * 0.15f * t;
            e.position = p + Random.insideUnitSphere * (0.02f + 0.08f * t);
            e.velocity = dir * Random.Range(14f, 22f) + Random.insideUnitSphere * 1.2f;
            drops.Emit(e, 1);
        }
    }

    // malo savijen, drhtav mlaz
    static void DrawJet(LineRenderer l, Vector3 a, Vector3 b, float wobble)
    {
        int n = l.positionCount;
        for (int k = 0; k < n; k++)
        {
            float t = k / (float)(n - 1);
            var p = Vector3.Lerp(a, b, t);
            p.y -= Mathf.Sin(t * Mathf.PI) * 0.15f * t;
            p += Random.insideUnitSphere * wobble * t;
            l.SetPosition(k, p);
        }
    }

    static void Lock(bool on)
    {
        Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !on;
    }

    void Awake() => useGUILayout = false;

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        // nisan samo dok stvarno peres ("click to play" pise u kutu, vidi DirtCounter)
        if (Frozen || PauseMenu.IsOpen || game.WinBusy || Cursor.lockState != CursorLockMode.Locked) return;
        GUI.matrix = Matrix4x4.identity;
        var c = new Vector2(Screen.width / 2f, Screen.height / 2f);
        GUI.color = new Color(0, 0, 0, 0.5f);
        GUI.DrawTexture(new Rect(c.x - 4, c.y - 4, 8, 8), Texture2D.whiteTexture);
        GUI.color = new Color(1, 1, 1, 0.9f);
        GUI.DrawTexture(new Rect(c.x - 3, c.y - 3, 6, 6), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }
}
