using System.Collections.Generic;
using UnityEngine;

// RESET (gift): s neba pada uzareni meteor i stane pola metra iznad tla ispred tebe. pise SAVE?, slika gifta i tajmer.
// ako netko posalje SAVE do kraja tajmera: SAVED! (stit s peracem), meteor se raspadne.
// ako ne: meteor udari i parking + zid su opet prljavi kao na pocetku dana (tocno, broji se onome tko je resetirao)
public class SaveEvent : MonoBehaviour
{
    enum Phase { Idle, Falling, Hover, Saved, Impact }

    ParkingGame game;
    readonly Queue<string> queue = new Queue<string>();
    Phase phase = Phase.Idle;
    float phaseAt, timer, timerTotal;
    string resetBy = "", savedBy = "";
    bool saveEarly;
    long resetAdded;

    Meteor meteor;
    Texture2D giftPic, shieldPic;
    AudioSource rumble;
    float flash, nextTick;
    ParticleSystem sparkle, rocks, embers;
    GUIStyle big, mid, small, timerSt, pin;

    public bool Busy => phase != Phase.Idle;
    public bool Showing => phase == Phase.Hover || phase == Phase.Saved || phase == Phase.Impact;
    float curVw = 1920f;

    // pravi gift za SAVE iz Tikkit pravila (prvi gift koji pokrece "save"), inace null pa ide SaveGift.png
    Texture2D rulePic;
    float nextPic;
    Texture2D SaveGiftPicture()
    {
        if (Time.time >= nextPic) { nextPic = Time.time + 1f; rulePic = FindGiftPicture(); }   // ne trazi datoteku svaki frame
        return rulePic;
    }

    static Texture2D FindGiftPicture()
    {
        foreach (var r in Tikkit.Rules)
            if (r != null && r.action == "save" && r.trigger == "gift" && r.gift != null && r.gift.id > 0)
                return Tikkit.GiftPicture(r.gift);
        return null;
    }

    public void Init(ParkingGame g)
    {
        game = g;
        giftPic = Resources.Load<Texture2D>("SaveGift");
        shieldPic = Resources.Load<Texture2D>("Shield");
        rumble = gameObject.AddComponent<AudioSource>();
        rumble.clip = Fx.Rumble();
        rumble.loop = true;
        rumble.volume = 0f;
        sparkle = Fx.System("save sparkle", new Color(0.7f, 0.95f, 1f, 1f), new Color(1f, 1f, 1f, 1f), 0.25f, 1.2f, 0.2f, 600);
        rocks = Fx.System("meteor rocks", new Color(0.25f, 0.15f, 0.1f), new Color(1f, 0.45f, 0.1f), 0.45f, 1.6f, 2.2f, 400);
        embers = Fx.System("meteor embers", new Color(1f, 0.75f, 0.2f, 1f), new Color(1f, 0.3f, 0.05f, 0.9f), 0.5f, 0.9f, -0.4f, 900, 0.3f);
    }

    public void Queue(string who)
    {
        queue.Enqueue(who ?? "");
    }

    // ako je ukljuceno "Keep early SAVE and UNJAIL": SAVE kad nema meteora postane STIT koji zaustavi sljedeci meteor (i pise ko ga je poslao)
    readonly Queue<string> shields = new Queue<string>();
    public int Shields => shields.Count;

    public void Save(string who)
    {
        who = who ?? "";
        if (phase == Phase.Hover) { DoSave(who); return; }
        if (phase == Phase.Falling && !saveEarly) { saveEarly = true; savedBy = who; return; }
        if (!game.Settings.keep_early) return;
        shields.Enqueue(who);
        AudioSource.PlayClipAtPoint(Fx.Ding(), game.PlayerEye.position, 0.9f);
        game.Show("SHIELD READY! THANKS " + who.ToUpperInvariant(), 3f);
    }

    // novi parking (scena se ucita ponovo): meteori koji cekaju i stitovi prelaze
    public void CarryTo(List<TkAction> into)
    {
        foreach (var s in shields) into.Add(new TkAction { action = "save", amount = 1, user = new TkUser { nick = s } });
        if (phase == Phase.Falling || phase == Phase.Hover) into.Add(new TkAction { action = "reset", amount = 1, user = new TkUser { nick = resetBy } });
        foreach (var q in queue) into.Add(new TkAction { action = "reset", amount = 1, user = new TkUser { nick = q } });
    }

    // FULL RESET iz menija
    public void Cancel()
    {
        queue.Clear(); shields.Clear();
        if (meteor != null) { meteor.Shatter(); meteor = null; }
        phase = Phase.Idle; saveEarly = false; rumble.volume = 0f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        flash = Mathf.MoveTowards(flash, 0f, dt * 2f);
        switch (phase)
        {
            case Phase.Idle:
                if (queue.Count > 0 && (game.Cut == null || !game.Cut.Playing) && !game.WinBusy) Begin(queue.Dequeue());
                rumble.volume = Mathf.MoveTowards(rumble.volume, 0f, dt);
                break;

            case Phase.Falling:
                if (meteor == null) { phase = Phase.Idle; break; }
                Fx.Burst(embers, meteor.transform.position, 6, 3f, 2.5f);
                if (meteor.Landed)
                {
                    phase = Phase.Hover;
                    phaseAt = Time.time;
                    timerTotal = timer = Mathf.Max(5f, game.Settings.save_seconds);
                    AudioSource.PlayClipAtPoint(Fx.Boom(), meteor.transform.position, 1f);
                    game.ShakePlayer(1.2f);
                    if (game.MudFx != null) Fx.Burst(game.MudFx, new Vector3(meteor.transform.position.x, 0.1f, meteor.transform.position.z), 60, 3f, 9f);
                    rumble.Play();
                    if (saveEarly) { saveEarly = false; DoSave(savedBy); }
                    else if (shields.Count > 0) DoSave(shields.Dequeue());
                }
                break;

            case Phase.Hover:
                rumble.volume = Mathf.MoveTowards(rumble.volume, 0.55f, dt);
                timer -= dt;
                if (meteor != null && Random.value < 0.6f) Fx.Burst(embers, meteor.transform.position + Random.insideUnitSphere * 1.2f, 1, 2.5f, 0.6f);
                if (timer <= 10f && Time.time > nextTick)
                {
                    nextTick = Time.time + 1f;
                    AudioSource.PlayClipAtPoint(Fx.Beep(), game.PlayerEye.position, 0.6f);
                }
                if (timer <= 0f) Impact();
                break;

            case Phase.Saved:
                rumble.volume = Mathf.MoveTowards(rumble.volume, 0f, dt * 2f);
                if (Time.time - phaseAt > 4.5f) phase = Phase.Idle;
                break;

            case Phase.Impact:
                rumble.volume = Mathf.MoveTowards(rumble.volume, 0f, dt * 2f);
                if (Time.time - phaseAt > 3.5f) phase = Phase.Idle;
                break;
        }
    }

    void Begin(string who)
    {
        resetBy = who;
        savedBy = "";
        saveEarly = false;
        phase = Phase.Falling;
        phaseAt = Time.time;
        var at = game.Dirt.Clamp(game.PlayerPos + game.PlayerForward * 9f, 3f);
        meteor = Meteor.Create(game, at, game.PlayerForward);
        Viewers.Avatar(who);
        if (game.CineAllowed(true)) game.Cut.Play(meteor, who, "METEOR!", new Color(1f, 0.55f, 0.15f));
        game.Show("", 0f);
    }

    void DoSave(string who)
    {
        savedBy = who ?? "";
        phase = Phase.Saved;
        phaseAt = Time.time;
        flash = 1f;
        AudioSource.PlayClipAtPoint(Fx.Chime(), game.PlayerEye.position, 1f);
        if (meteor != null)
        {
            var p = meteor.transform.position;
            Fx.Burst(rocks, p, 50, 8f, 7f);
            for (int i = 0; i < 4; i++) Fx.Burst(sparkle, p + Random.insideUnitSphere, 40, 6f, 7f);
            meteor.Shatter();
            meteor = null;
        }
        Viewers.Avatar(savedBy);
        Tikkit.Say(savedBy + " saved the parking lot!");
    }

    void Impact()
    {
        phase = Phase.Impact;
        phaseAt = Time.time;
        flash = 1f;
        Vector3 p = game.PlayerPos + game.PlayerForward * 9f;
        if (meteor != null) { p = meteor.transform.position; meteor.Slam(); meteor = null; }
        AudioSource.PlayClipAtPoint(Fx.Boom(), p, 1f);
        AudioSource.PlayClipAtPoint(Fx.Boom(), game.PlayerEye.position, 0.8f);
        game.ShakePlayer(2f);
        if (game.MudFx != null) for (int i = 0; i < 4; i++) Fx.Burst(game.MudFx, new Vector3(p.x, 0.2f, p.z), 80, 10f, 14f);
        Fx.Burst(rocks, p, 60, 12f, 10f);
        resetAdded = game.ResetDirt();
        if (resetAdded > 0) game.Counter.Added(resetBy, resetAdded);
        Tikkit.Say(resetBy + " reset the parking lot!");
    }

    // ---------- ekran ----------

    void Awake() => useGUILayout = false;

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (phase == Phase.Idle && flash <= 0f) return;
        if (game.Cut != null && game.Cut.Playing) return;   // za vrijeme cutscene pise banner cutscene
        if (big == null)
        {
            big = Hud.Make(130); mid = Hud.Make(56); small = Hud.Make(44); timerSt = Hud.Make(150); pin = Hud.Make(30);
        }
        float s = Hud.BeginZone(game, 200f, 870f, out float vw, out float vh, out float oy);
        curVw = vw;
        float cx = vw / 2f;
        float t = Time.time - phaseAt;
        var cyan = new Color(0.45f, 0.95f, 1f);

        if (flash > 0f) Hud.Box(new Rect(0, -oy, vw, vh), new Color(1f, 0.95f, 0.85f, flash * 0.6f));

        if (phase == Phase.Hover)
        {
            float pop = 1f + Mathf.Max(0f, 0.3f - t) * 1.5f + Mathf.Sin(Time.time * 4f) * 0.02f;
            big.fontSize = Mathf.RoundToInt(110 * pop);
            Hud.Outlined(new Rect(0, 215, vw, 130), "SAVE?", big, Color.white, 1f, 8f);

            // slika gifta, a krug oko nje odbrojava vrijeme
            var c = new Vector2(cx, 470);
            float r = 112f, left01 = Mathf.Clamp01(timer / timerTotal);
            bool hurry = timer <= 10f;
            Ring(c, 140f, 9f, new Color(1f, 1f, 1f, 0.18f), 1f);
            Ring(c, 140f, 9f, hurry ? new Color(1f, 0.4f, 0.35f) : cyan, left01);
            var pic = SaveGiftPicture() ?? giftPic;
            if (pic != null)
            {
                // gift iskoci (malo preveliko pa sjedne), pa lagano pluta gore-dolje i dise
                float gk = t < 0.25f ? Mathf.Lerp(0f, 1.25f, t / 0.25f) : t < 0.45f ? Mathf.Lerp(1.25f, 0.95f, (t - 0.25f) / 0.2f) : t < 0.6f ? Mathf.Lerp(0.95f, 1f, (t - 0.45f) / 0.15f) : 1f + Mathf.Sin(Time.time * 3.2f) * 0.035f;
                float bob = t < 0.6f ? 0f : Mathf.Sin(Time.time * 2.2f) * 14f;
                float gr = r * gk;
                GUI.DrawTexture(new Rect(c.x - gr, c.y - gr + bob, gr * 2, gr * 2), pic, ScaleMode.ScaleToFit);
            }

            int left = Mathf.Max(0, Mathf.CeilToInt(timer));
            string tt = (left / 60).ToString("00") + ":" + (left % 60).ToString("00");
            var tc = hurry && (int)(Time.time * 4) % 2 == 0 ? new Color(1f, 0.4f, 0.35f) : Color.white;
            timerSt.fontSize = 110;
            Hud.Outlined(new Rect(0, 615, vw, 120), tt, timerSt, tc, 1f, 8f);
            ByLine("RESET BY", resetBy, 755f, cyan, 1f);
        }
        else if (phase == Phase.Saved)
        {
            float a = Mathf.Clamp01((4.5f - t) / 0.5f);
            float k = t < 0.35f ? Mathf.Lerp(0.2f, 1.18f, t / 0.35f) : t < 0.55f ? Mathf.Lerp(1.18f, 1f, (t - 0.35f) / 0.2f) : 1f + Mathf.Sin(Time.time * 3f) * 0.02f;
            var c = new Vector2(cx, 490);
            var old = GUI.matrix;
            for (int i = 0; i < 12; i++)
            {
                GUIUtility.RotateAroundPivot(i * 30f + Time.time * 25f, new Vector2(c.x, c.y + oy) * s);
                Hud.Box(new Rect(c.x - 14, c.y - 340f * k, 28, 340f * k), new Color(0.75f, 0.95f, 1f, 0.14f * a));
                GUI.matrix = old;
            }
            float wave = (t * 300f) % 380f;
            Ring(c, 120f + wave, 6f, new Color(1f, 1f, 1f, 0.5f * a * (1f - wave / 380f)), 1f);
            big.fontSize = 110;
            Hud.Outlined(new Rect(0, 200, vw, 130), "SAVED!", big, Color.white, a, 8f);
            if (shieldPic != null)
            {
                float h = 330f * k, w = h * shieldPic.width / (float)shieldPic.height;
                var oc = GUI.color;
                GUI.color = new Color(1, 1, 1, a);
                GUI.DrawTexture(new Rect(cx - w / 2, c.y - h / 2, w, h), shieldPic);
                GUI.color = oc;
            }
            ByLine("SAVED BY", savedBy, 755f, new Color(0.5f, 1f, 0.55f), a);
        }
        else if (phase == Phase.Impact)
        {
            float a = Mathf.Clamp01((3.5f - t) / 0.5f);
            big.fontSize = 120;
            Hud.Outlined(new Rect(0, 300, vw, 140), "RESET!", big, new Color(1f, 0.45f, 0.3f), a, 9f);
            if (resetAdded > 0)
            {
                mid.fontSize = 64;
                Hud.Outlined(new Rect(0, 450, vw, 80), "+" + DirtCounter.Fmt(resetAdded), mid, DirtCounter.Red, a, 5f);
            }
            else
            {
                mid.fontSize = 48;
                Hud.Outlined(new Rect(0, 460, vw, 70), "IT WAS ALREADY DIRTIER THAN A NEW DAY", mid, Color.white, a, 4f);
            }
            ByLine("RESET BY", resetBy, 560f, new Color(1f, 0.6f, 0.45f), a);
        }
        GUI.matrix = Matrix4x4.identity;
    }

    // "RESET BY" + profilna i ime
    void ByLine(string label, string who, float y, Color col, float a)
    {
        float vw = curVw;
        mid.fontSize = 40;
        Hud.Outlined(new Rect(0, y, vw, 46), label, mid, col, a, 4f);
        if (string.IsNullOrEmpty(who)) return;
        small.fontSize = 58;
        Hud.PicLine(vw, y + 50, 60f, who, who, small, pin, Color.white, a, 5f, vw * 0.9f);
    }

    // krug od malih kvadratica (prsten)
    static void Ring(Vector2 c, float r, float th, Color col, float fill)
    {
        int n = Mathf.Clamp(Mathf.RoundToInt(r / 3f), 24, 90);
        int on = Mathf.RoundToInt(n * Mathf.Clamp01(fill));
        for (int i = 0; i < on; i++)
        {
            float a = i / (float)n * Mathf.PI * 2f - Mathf.PI / 2f;
            var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            Hud.Box(new Rect(p.x - th / 2, p.y - th / 2, th, th), col);
        }
    }
}

// sam meteor: kamen s uzarenim pukotinama, vatreni rep dok pada, lebdi pola metra iznad tla
public class Meteor : MonoBehaviour, ICutsceneTarget
{
    const float Radius = 1.7f, FallTime = 3.2f;
    ParkingGame game;
    Vector3 from, to, forward;
    float born, landedAt = -1f;
    Material mat;
    Transform rock;
    Light glow;
    ParticleSystem fire;
    static Texture2D tex;
    static Mesh mesh;

    public bool Landed => landedAt > 0f;
    public bool CutsceneDone => Landed && Time.time - landedAt > 1.4f;

    public void Shot(out Vector3 camPos, out Vector3 lookAt)
    {
        var eye = game.PlayerPos + Vector3.up * 1.7f;
        var right = Vector3.Cross(Vector3.up, forward);
        camPos = eye - forward * 5f + right * 3f + Vector3.up * 1.2f;
        lookAt = Vector3.Lerp(transform.position, to, Landed ? 1f : 0.3f);
    }

    public static Meteor Create(ParkingGame g, Vector3 ground, Vector3 fwd)
    {
        var go = new GameObject("Meteor");
        var m = go.AddComponent<Meteor>();
        m.game = g;
        m.forward = fwd;
        m.to = ground + Vector3.up * (0.5f + Radius);
        var right = Vector3.Cross(Vector3.up, fwd);
        m.from = m.to + fwd * 70f + right * 30f + Vector3.up * 110f;
        go.transform.position = m.from;
        m.born = Time.time;

        var r = new GameObject("Rock");
        r.transform.SetParent(go.transform, false);
        r.transform.localScale = Vector3.one * Radius * 2f;
        r.AddComponent<MeshFilter>().sharedMesh = RockMesh();
        var mr = r.AddComponent<MeshRenderer>();
        var sh = Resources.Load<Shader>("PeracinaMeteor");
        m.mat = new Material(sh != null ? sh : Shader.Find("Universal Render Pipeline/Lit"));
        m.mat.SetTexture("_MainTex", RockTexture());
        if (sh == null) m.mat.color = new Color(0.4f, 0.15f, 0.05f);
        mr.sharedMaterial = m.mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        m.rock = r.transform;

        m.glow = new GameObject("Glow").AddComponent<Light>();
        m.glow.transform.SetParent(go.transform, false);
        m.glow.type = LightType.Point;
        m.glow.color = new Color(1f, 0.5f, 0.15f);
        m.glow.range = 18f;
        m.glow.intensity = 6f;

        m.fire = Fx.System("meteor fire", new Color(1f, 0.85f, 0.3f, 1f), new Color(1f, 0.35f, 0.05f, 0.8f), 2.2f, 1.1f, -0.2f, 1500, 0.2f);
        AudioSource.PlayClipAtPoint(Fx.MeteorRoar(), g.PlayerEye.position + fwd * 6f + Vector3.up * 8f, 1f);
        return m;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!Landed)
        {
            float k = Mathf.Clamp01((Time.time - born) / FallTime);
            transform.position = Vector3.Lerp(from, to, k * k);
            rock.Rotate(new Vector3(0.6f, 1f, 0.3f), 200f * dt, Space.Self);
            // vatreni rep iza
            var back = (from - to).normalized;
            for (int i = 0; i < 6; i++)
            {
                var e = new ParticleSystem.EmitParams { position = transform.position + back * Random.Range(0f, 3f) + Random.insideUnitSphere * Radius * 0.9f, velocity = back * Random.Range(6f, 14f) + Random.insideUnitSphere * 2f, applyShapeToPosition = false };
                fire.Emit(e, 1);
            }
            if (k >= 1f) landedAt = Time.time;
        }
        else
        {
            transform.position = to + Vector3.up * Mathf.Sin((Time.time - landedAt) * 2f) * 0.08f;
            rock.Rotate(Vector3.up, 25f * dt, Space.World);
            if (Random.value < 0.7f)
            {
                var e = new ParticleSystem.EmitParams { position = transform.position + Random.onUnitSphere * Radius * 0.9f, velocity = Vector3.up * Random.Range(1.5f, 3.5f), applyShapeToPosition = false, startSize = Random.Range(0.6f, 1.4f) };
                fire.Emit(e, 1);
            }
        }
        float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 6f) + Random.Range(-0.05f, 0.05f);
        mat.SetFloat("_Pulse", pulse);
        glow.intensity = 5f + 2f * pulse;
    }

    void OnDestroy() { if (mat != null) Destroy(mat); }

    // spasen: kamen nestane (komadici lete iz SaveEvent)
    public void Shatter()
    {
        if (fire != null) Destroy(fire.gameObject, 1.5f);
        Destroy(gameObject);
    }

    // nije spasen: tresne u tlo
    public void Slam()
    {
        if (fire != null)
        {
            for (int i = 0; i < 120; i++)
            {
                var e = new ParticleSystem.EmitParams { position = new Vector3(transform.position.x, 0.4f, transform.position.z) + Random.insideUnitSphere * 1.5f, velocity = new Vector3(Random.Range(-1f, 1f), Random.Range(0.2f, 1f), Random.Range(-1f, 1f)).normalized * Random.Range(6f, 16f), applyShapeToPosition = false };
                fire.Emit(e, 1);
            }
            Destroy(fire.gameObject, 2f);
        }
        Destroy(gameObject);
    }

    // kugla s kvrgama
    static Mesh RockMesh()
    {
        if (mesh != null) return mesh;
        var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var src = tmp.GetComponent<MeshFilter>().sharedMesh;
        mesh = Object.Instantiate(src);
        Destroy(tmp);
        var v = mesh.vertices;
        for (int i = 0; i < v.Length; i++)
        {
            var p = v[i].normalized;
            float n = Mathf.PerlinNoise(p.x * 2.3f + 5f, p.y * 2.3f + p.z * 1.7f) * 0.6f + Mathf.PerlinNoise(p.z * 6f + 1f, p.x * 6f) * 0.25f;
            v[i] = p * 0.5f * (0.82f + n * 0.4f);
        }
        mesh.vertices = v;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // kamen (rgb) + pukotine (a): voronoi rubovi
    static Texture2D RockTexture()
    {
        if (tex != null) return tex;
        const int W = 256, H = 128;
        var pts = new Vector2[48];
        var rnd = new System.Random(17);
        for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2((float)rnd.NextDouble(), (float)rnd.NextDouble());
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                var uv = new Vector2(x / (float)W, y / (float)H);
                float d1 = 9f, d2 = 9f;
                foreach (var p in pts)
                {
                    float dx = Mathf.Abs(uv.x - p.x); dx = Mathf.Min(dx, 1f - dx);
                    float dy = (uv.y - p.y) * 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                }
                float edge = d2 - d1;
                float crack = Mathf.Clamp01(1f - edge / 0.012f);
                float n = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.6f + Mathf.PerlinNoise(x * 0.3f, y * 0.3f) * 0.4f;
                byte g = (byte)(30 + n * 45);
                px[y * W + x] = new Color32((byte)(g + 12), (byte)(g * 0.8f), (byte)(g * 0.7f), (byte)(crack * 255));
            }
        tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return tex;
    }
}
