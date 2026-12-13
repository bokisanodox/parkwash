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
    ParticleSystem splash, mist, chunks, sparks;
    bool turboLook;
    AudioSource hiss;
    float yaw, pitch = 12f, cleaned, nextReport, shake, recoil;
    bool wasOnGround;
    Vector3 lastHit;
    GUIStyle hint;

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
        body.position = new Vector3(0, 0.05f, -24);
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
        core = Line("Jet core", 0.018f, 0.12f, new Color(1f, 1f, 1f, 0.95f), new Color(0.85f, 0.95f, 1f, 0.8f));
        outer = Line("Jet mist", 0.05f, 0.7f, new Color(0.8f, 0.92f, 1f, 0.35f), new Color(0.8f, 0.92f, 1f, 0.12f));

        sparks = Fx.System("turbo sparks", new Color(1f, 0.85f, 0.2f, 1f), new Color(1f, 0.55f, 0.1f, 1f), 0.09f, 0.5f, 1.2f, 500);
        splash = Fx.System("splash", new Color(0.85f, 0.95f, 1f, 0.9f), new Color(1f, 1f, 1f, 0.7f), 0.12f, 0.6f, 1.6f, 600);
        mist = Fx.System("mist", new Color(1f, 1f, 1f, 0.22f), new Color(0.85f, 0.93f, 1f, 0.12f), 1.2f, 0.9f, -0.05f, 300, 2.2f);
        chunks = Fx.System("chunks", new Color(0.36f, 0.25f, 0.12f), new Color(0.22f, 0.15f, 0.07f), 0.13f, 0.8f, 2.2f, 800);

        hiss = gameObject.AddComponent<AudioSource>();
        hiss.clip = Fx.WasherLoop();
        hiss.loop = true;
        hiss.volume = 0;
        hiss.Play();

        Lock(true);
    }

    bool LoadGunModel()
    {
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
        core.startWidth = 0.018f * (on ? 1.6f : 1f);
        core.endWidth = 0.12f * w;
        outer.startWidth = 0.05f * (on ? 1.6f : 1f);
        outer.endWidth = 0.7f * w;
        core.startColor = on ? new Color(1f, 0.95f, 0.6f, 1f) : new Color(1f, 1f, 1f, 0.95f);
        core.endColor = on ? new Color(1f, 0.75f, 0.2f, 0.9f) : new Color(0.85f, 0.95f, 1f, 0.8f);
        outer.startColor = on ? new Color(1f, 0.8f, 0.3f, 0.45f) : new Color(0.8f, 0.92f, 1f, 0.35f);
        outer.endColor = on ? new Color(1f, 0.6f, 0.1f, 0.2f) : new Color(0.8f, 0.92f, 1f, 0.12f);
    }

    LineRenderer Line(string name, float w0, float w1, Color c0, Color c1)
    {
        var l = new GameObject(name).AddComponent<LineRenderer>();
        l.material = game.JetMat;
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
        if (Frozen) { Spray(false); return; }
        if (Controls.Escape) Lock(false);
        else if (Controls.FireDown && Cursor.lockState != CursorLockMode.Locked) { Lock(true); return; }
        bool locked = Cursor.lockState == CursorLockMode.Locked;

        if (locked)
        {
            var d = Controls.Look * lookSpeed;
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
        gun.localPosition = gunRest + new Vector3(0, 0.01f, -0.035f) * recoil
                            + new Vector3(Mathf.PerlinNoise(tt * 1.7f, 5f) - 0.5f, Mathf.PerlinNoise(9f, tt * 1.7f) - 0.5f, 0) * 0.008f * recoil;
        gun.localRotation = Quaternion.LookRotation(new Vector3(0, 0, 9f) - gunRest) * Quaternion.Euler(-4f * recoil, 0, 0);

        Spray(on);
    }

    void Spray(bool on)
    {
        hiss.volume = Mathf.MoveTowards(hiss.volume, on ? 0.55f : 0f, Time.deltaTime * 4f);
        bool turbo = game.TurboLeft > 0f;
        hiss.pitch = (turbo ? 1.15f : 1f) + Random.Range(-0.01f, 0.01f);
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
            var end = ground || wall ? ray.GetPoint(d) : ray.GetPoint(reach);
            DrawJet(core, tip.position, end, 0.01f);
            DrawJet(outer, tip.position, end, 0.06f);

            if (ground)
            {
                float r = 0.45f + game.Power * 0.05f;
                if (turbo) r *= Mathf.Clamp(game.Settings.turbo_width, 100f, 500f) / 100f;
                long bytes = wasOnGround ? game.Dirt.WashLine(lastHit, end, r, WashBudget) : game.Dirt.Wash(end, r, 1f, WashBudget);
                bank -= bytes;
                float got = bytes / (float)DirtMap.Unit;
                got += game.BlastTrash(end, transform.position);
                cleaned += got;
                lastHit = end;

                var back = (transform.position - end);
                back.y = 0;
                back = back.normalized;
                Fx.Burst(splash, end, 4, 3.5f, 1.8f, back * 1.2f);
                if (turbo) Fx.Burst(sparks, end, 3, 4f, 3f, back);
                if (Random.value < 0.5f) Fx.Burst(mist, end, 1, 0.8f, 0.6f);
                int bits = Mathf.Clamp(Mathf.RoundToInt(got / 25f), 0, 10);
                if (bits > 0) Fx.Burst(chunks, end, bits, 4f, 2.5f, back * 0.8f);
            }
            if (wall)
            {
                float r = 0.45f + game.Power * 0.05f;
                if (turbo) r *= Mathf.Clamp(game.Settings.turbo_width, 100f, 500f) / 100f;
                long wb = game.WallsRef.Wash(end, r, lastWallHit, wasOnWall, WashBudget);
                bank -= wb;
                cleaned += wb / (float)DirtMap.Unit;
                lastWallHit = end;
                Fx.Burst(splash, end, 4, 2.5f, 1.5f, wh.normal * 2.5f);
                if (Random.value < 0.5f) Fx.Burst(mist, end, 1, 0.8f, 0.6f);
            }
            wasOnGround = ground;
            wasOnWall = wall;
        }
        else { wasOnGround = false; wasOnWall = false; }

        if (Time.time > nextReport)
        {
            nextReport = Time.time + 0.4f;
            if (cleaned >= 1f) game.Counter.Cleaned("", cleaned);
            int sec = (int)Time.time % 60;
            if (sec != secIndex) { secIndex = sec; perSecond[sec] = 0; }
            perSecond[sec] += cleaned;
            cleaned = 0;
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
        GUI.matrix = Matrix4x4.identity;
        var c = new Vector2(Screen.width / 2f, Screen.height / 2f);
        GUI.color = new Color(1, 1, 1, 0.85f);
        GUI.DrawTexture(new Rect(c.x - 3, c.y - 3, 6, 6), Texture2D.whiteTexture);
        GUI.color = Color.white;
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (hint == null) hint = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(c.x - 200, c.y + 30, 400, 40), "click to play", hint);
        }
    }
}
