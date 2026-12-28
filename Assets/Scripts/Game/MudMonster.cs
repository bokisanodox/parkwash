using System.Collections.Generic;
using UnityEngine;

// blatno cudoviste (gift koji odmaze): velika planina blata s ocima izroni iz zemlje,
// seta po parkingu, ostavlja trag i pljuje grude blata prema tebi.
// TOCNO monster_rate blata u sekundi dok je ziv (sve ide na ime tko ga je poslao).
// ubijes ga mlazom: svako pranje ga smanji, kad mu nestane zdravlja (monster_health) raspadne se.
// vise cudovista: dolaze jedno za drugim
public class MudMonster : MonoBehaviour
{
    public const int Layer = 9;   // mlaz trazi ovaj sloj

    // ---- upravitelj (jedan na igri) ----
    public class Manager
    {
        readonly ParkingGame game;
        readonly List<KeyValuePair<string, long>> waiting = new List<KeyValuePair<string, long>>();
        MudMonster alive;
        public Manager(ParkingGame g) { game = g; }
        public bool Alive => alive != null;
        public void Cancel()
        {
            waiting.Clear();
            if (alive != null) { Object.Destroy(alive.gameObject); alive = null; }
        }
        public void KillNow() { if (alive != null && alive.dying < 0f) alive.Die(); }

        // units = NAJVISE toliko blata ispljune (pa ode sam). ako ga operes prije, ispljune manje
        public void Add(string who, long units)
        {
            if (units <= 0) return;
            if (waiting.Count >= 20) { var l = waiting[waiting.Count - 1]; waiting[waiting.Count - 1] = new KeyValuePair<string, long>(l.Key, l.Value + units); }
            else waiting.Add(new KeyValuePair<string, long>(who, units));
            if (alive == null) Next();
        }

        // sto jos nije ispljunuto prelazi u novu scenu (promjena velicine parkinga)
        public void CarryTo(List<TkAction> into)
        {
            if (alive != null && alive.dying < 0f && alive.cap - alive.committed > 0) into.Add(new TkAction { action = "mud_monster", amount = alive.cap - alive.committed, user = new TkUser { nick = alive.who } });
            foreach (var w in waiting) into.Add(new TkAction { action = "mud_monster", amount = w.Value, user = new TkUser { nick = w.Key } });
        }

        public void Next()
        {
            alive = null;
            if (waiting.Count == 0) return;
            var w = waiting[0]; waiting.RemoveAt(0);
            alive = Spawn(game, w.Key, this);
            alive.cap = w.Value;
        }
    }

    ParkingGame game;
    Manager mgr;
    string who;
    Transform body, eyesRoot;
    readonly List<Transform> pupils = new List<Transform>();
    Material mudMat;
    float born, hitFlash, nextSpit, nextTrail, nextGrowl, rise = 0f, dying = -1f;
    Vector3 target;
    float nextTarget;
    long hp, maxHp;
    // brojanje blata (jedinice): owed = rate * vrijeme zivota. committed = sve sto je vec dodijeljeno
    // (trag na tlu + grude u letu i pale + spitPending). na kraju je ukupno stavljeno TOCNO floor(owed)
    double owed;
    long cap = 100000;    // najvise toliko blata (kupljeni iznos)
    long committed;
    long spitPending;     // dodijeljeno sljedecoj grudi, jos nije bacena
    readonly List<Blob> blobs = new List<Blob>();
    GUIStyle nameSt, smallSt;
    static Mesh mountain;

    class Blob { public Transform t; public Vector3 a, b; public float t0, dur; public long units; }

    // brzina: monster_rate, ali tako da cijeli iznos traje barem 20 s (inace bi nestao prije nego ga stignes oprati)
    float Rate => Mathf.Min(Mathf.Max(0f, game.Settings.monster_rate), Mathf.Max(1f, cap / 20f));
    void OnDestroy() { foreach (var m in mats) if (m != null) Destroy(m); foreach (var b in blobs) if (b.t != null) Destroy(b.t.gameObject); }
    readonly List<Material> mats = new List<Material>();
    float Life01 => maxHp <= 0 ? 0f : hp / (float)maxHp;

    static MudMonster Spawn(ParkingGame g, string who, Manager m)
    {
        var go = new GameObject("Mud monster");
        var mm = go.AddComponent<MudMonster>();
        mm.game = g;
        mm.mgr = m;
        mm.who = who;
        mm.Build();
        return mm;
    }

    void Build()
    {
        // izroni ~18 m ispred tebe (unutar parkinga)
        var p = game.Dirt.Clamp(game.PlayerPos + game.PlayerForward * 18f, 6f);
        transform.position = p;
        var face = game.PlayerPos - p; face.y = 0;
        transform.rotation = face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face) : Quaternion.identity;
        target = p;
        born = Time.time;
        maxHp = hp = (long)Mathf.Max(1f, game.Settings.monster_health) * DirtMap.Unit;

        if (ParkKit.Has("mm_body")) BuildGolem();
        else BuildOld();

        body.localPosition = new Vector3(0, -Deep, 0);
        AudioSource.PlayClipAtPoint(Fx.Rumble(), game.PlayerEye.position, 1f);
        AudioSource.PlayClipAtPoint(Growl(), game.PlayerEye.position, 1f);
        game.ShakePlayer(1f);
        game.Show("MUD MONSTER BY " + who.ToUpperInvariant() + "!", 3f);
        Tikkit.Say(who + " sent a MUD MONSTER! Wash it away!");
        nextSpit = Time.time + 2.5f;
        nextTrail = Time.time + 0.5f;
        nextGrowl = Time.time + 4f;
    }

    // golem od blata iz Blendera (ParkModels.bytes): tijelo s cunjem na glavi, oci, obrve i dvije ruke koje se micu
    const float Deep = 5.5f;
    Vector3 baseScale = new Vector3(3.4f, 3.8f, 3.4f);
    Transform armL, armR, browL, browR;
    readonly List<Transform> eyes = new List<Transform>();
    float throwAt = -10f;
    bool golem;
    float dieSize = 1f;

    Transform Piece(string name, Vector3 pos, bool mirror)
    {
        var g = ParkKit.Spawn(name, body, pos, Quaternion.identity);
        g.layer = Layer;
        g.GetComponent<MeshRenderer>().sharedMaterial = mudMat;
        if (mirror) g.transform.localScale = new Vector3(-1, 1, 1);
        return g.transform;
    }

    void BuildGolem()
    {
        golem = true;
        baseScale = Vector3.one * 1.15f;
        mudMat = new Material(ParkKit.Material); mats.Add(mudMat);
        body = new GameObject("Body").transform;
        body.SetParent(transform, false);
        body.gameObject.layer = Layer;
        var col = body.gameObject.AddComponent<SphereCollider>();
        col.center = new Vector3(0, 1.8f, 0);
        col.radius = 1.85f;
        body.localScale = baseScale;
        Piece("mm_body", Vector3.zero, false);
        eyes.Add(Piece("mm_eye", new Vector3(-0.44f, 2.72f, 0.98f), false));
        eyes.Add(Piece("mm_eye", new Vector3(0.44f, 2.72f, 0.98f), false));
        browL = Piece("mm_brow", new Vector3(-0.44f, 3.06f, 1.14f), false);
        browR = Piece("mm_brow", new Vector3(0.44f, 3.06f, 1.14f), true);
        armR = Piece("mm_arm", new Vector3(1.6f, 1.85f, 0.1f), false);
        armL = Piece("mm_arm", new Vector3(-1.6f, 1.85f, 0.1f), true);
        Fx.Blob(transform, 6f, 6f, 0.5f);
    }

    // hoda klateci se, mase rukama, zamahne desnom kad baca blato, trepce i mrsti se kad ga peres
    void Animate(float dt)
    {
        if (!golem) return;
        float t = Time.time, th = t - throwAt;
        float sway = Mathf.Sin(t * 3.4f);
        armL.localRotation = Quaternion.Euler(-20f + sway * 22f, 0, -28f - hitFlash * 25f);
        float up = th < 0.35f ? Mathf.SmoothStep(-20f, -170f, th / 0.35f) : th < 0.5f ? Mathf.Lerp(-170f, 35f, (th - 0.35f) / 0.15f) : th < 1f ? Mathf.SmoothStep(35f, -20f, (th - 0.5f) / 0.5f) : -20f;
        armR.localRotation = Quaternion.Euler(up - (th >= 1f ? sway * 22f : 0f), 0, 28f + hitFlash * 25f);
        float blink = Mathf.Repeat(t, 3.7f) < 0.14f ? 0.12f : 1f - hitFlash * 0.45f;
        var look = Quaternion.Euler(8f + Mathf.Sin(t * 0.9f) * 5f, Mathf.Sin(t * 0.7f) * 9f, 0);
        foreach (var e in eyes) { e.localRotation = look; e.localScale = new Vector3(1f, blink, 1f); }
        float frown = hitFlash * 12f + Mathf.Sin(t * 1.7f) * 3f;
        browL.localRotation = Quaternion.Euler(0, 0, -frown);
        browR.localRotation = Quaternion.Euler(0, 0, frown);
        body.localRotation = Quaternion.Euler(0, 0, sway * 3f);
    }

    void BuildOld()
    {
        var sh = Resources.Load<Shader>("PeracinaMonster");
        mudMat = new Material(sh); mats.Add(mudMat);

        body = new GameObject("Body").transform;
        body.SetParent(transform, false);
        body.gameObject.layer = Layer;
        body.gameObject.AddComponent<MeshFilter>().sharedMesh = Mountain();
        body.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mudMat;
        var col = body.gameObject.AddComponent<SphereCollider>();
        col.center = new Vector3(0, 0.45f, 0);
        col.radius = 0.75f;
        body.localScale = new Vector3(3.4f, 3.8f, 3.4f);

        // oci: bijelo + zjenica, gledaju u tebe
        eyesRoot = new GameObject("Eyes").transform;
        eyesRoot.SetParent(body, false);
        var white = new Material(sh); mats.Add(white); white.SetFloat("_Mud", 0f); white.color = new Color(0.95f, 0.95f, 0.92f);
        var black = new Material(sh); mats.Add(black); black.SetFloat("_Mud", 0f); black.color = new Color(0.03f, 0.03f, 0.03f);
        for (int s = -1; s <= 1; s += 2)
        {
            var e = Ball(eyesRoot, white, new Vector3(0.2f * s, 0.62f, 0.5f), new Vector3(0.24f, 0.3f, 0.2f));
            var pu = Ball(e, black, new Vector3(0, -0.05f, 0.42f), new Vector3(0.5f, 0.5f, 0.35f));
            pupils.Add(pu);
            // ljute obrve od blata
            var brow = Ball(eyesRoot, mudMat, new Vector3(0.2f * s, 0.8f, 0.5f), new Vector3(0.3f, 0.07f, 0.12f));
            brow.localRotation = Quaternion.Euler(0, 0, -18f * s);
        }
        // usta: tamna rupa
        var mouthMat = new Material(sh); mats.Add(mouthMat); mouthMat.SetFloat("_Mud", 0f); mouthMat.color = new Color(0.08f, 0.04f, 0.02f);
        Ball(eyesRoot, mouthMat, new Vector3(0, 0.38f, 0.6f), new Vector3(0.34f, 0.12f, 0.12f));
    }

    static Transform Ball(Transform parent, Material m, Vector3 pos, Vector3 scale)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        var r = g.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g.transform;
    }

    // kvrgava planina: kugla, dno spljosteno, sum po povrsini
    static Mesh Mountain()
    {
        if (mountain != null) return mountain;
        const int LAT = 28, LON = 40;
        var v = new List<Vector3>();
        var tri = new List<int>();
        for (int a = 0; a <= LAT; a++)
        {
            float th = Mathf.PI * a / LAT;
            for (int b = 0; b <= LON; b++)
            {
                float ph = 2 * Mathf.PI * b / LON;
                var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                float bump = 1f + 0.16f * (Mathf.PerlinNoise(d.x * 2.1f + 5f, d.z * 2.1f + d.y * 1.7f + 3f) - 0.5f) * 2f
                               + 0.06f * (Mathf.PerlinNoise(d.x * 6f + 1f, d.y * 6f + d.z * 4f) - 0.5f) * 2f;
                var p = d * 0.5f * bump;
                p.y = p.y < 0 ? p.y * 0.12f : p.y * 1.15f;   // spljosteno dno, malo visi vrh
                p.y += 0.06f;
                // siri pri dnu (planina)
                float spread = 1f + Mathf.Clamp01(0.35f - p.y) * 0.5f;
                p.x *= spread; p.z *= spread;
                v.Add(p);
            }
        }
        for (int a = 0; a < LAT; a++)
            for (int b = 0; b < LON; b++)
            {
                int i0 = a * (LON + 1) + b, i1 = i0 + 1, i2 = i0 + LON + 1, i3 = i2 + 1;
                tri.Add(i0); tri.Add(i1); tri.Add(i2);
                tri.Add(i1); tri.Add(i3); tri.Add(i2);
            }
        mountain = new Mesh { name = "Mud mountain" };
        mountain.SetVertices(v);
        mountain.SetTriangles(tri, 0);
        mountain.RecalculateNormals();
        mountain.RecalculateBounds();
        return mountain;
    }

    // mlaz ga pogodi: skine zdravlje, vrati koliko je potroseno (iz budzeta mlaza)
    public static MudMonster Hit(Collider c) => c != null ? c.GetComponentInParent<MudMonster>() : null;

    public long Wash(long budget, Vector3 at)
    {
        if (dying >= 0f || rise < 1f || budget <= 0) return 0;
        long used = System.Math.Min(budget, hp);
        hp -= used;
        hitFlash = 1f;
        var mud = game.MudFx;
        if (mud != null && Random.value < 0.5f) Fx.Burst(mud, at, 3, 4f, 3f);
        if (hp <= 0) Die();
        return used;
    }

    void Die(bool empty = false)
    {
        dieSize = Size();
        dying = Time.time;
        SettleOwed();
        var mud = game.MudFx;
        if (mud != null) for (int i = 0; i < 5; i++) Fx.Burst(mud, transform.position + Vector3.up * 1.5f, 60, 9f, 10f);
        AudioSource.PlayClipAtPoint(Fx.Splat(), game.PlayerEye.position, 1f);
        AudioSource.PlayClipAtPoint(Fx.Chime(), game.PlayerEye.position, 0.9f);
        game.Show(empty ? "MUD MONSTER IS EMPTY" : "MUD MONSTER DEFEATED!", 3f);
        Tikkit.Say(empty ? "The mud monster spat all its mud and sank." : "The mud monster is gone!");
    }

    // kraj: sve sto je ostalo duzno (i neobacena gruda) padne pod njega
    void SettleOwed()
    {
        long due = (long)System.Math.Floor(owed) - committed;
        if (due < 0) due = 0;
        committed += due;
        Place(transform.position, 3f, due + spitPending, 1.8f);
        spitPending = 0;
    }

    void Place(Vector3 at, float spread, long units, float splat)
    {
        if (units <= 0) return;
        game.AddDirtFast(at, units, splat);
        game.Counter.Added(who, units);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        UpdateBlobs();

        if (dying >= 0f)
        {
            float k = 1f - Mathf.Clamp01((Time.time - dying) / 0.9f);
            // rastopi se u lokvu
            body.localScale = Vector3.Scale(baseScale, new Vector3(1.6f - 0.6f * k, k, 1.6f - 0.6f * k)) * dieSize;
            if (k <= 0f && blobs.Count == 0)
            {
                mgr.Next();
                Destroy(gameObject);
            }
            return;
        }

        // izranjanje
        rise = Mathf.Clamp01((Time.time - born) / 1.6f);
        float wob = Mathf.Sin(Time.time * 3f) * 0.04f;
        body.localPosition = new Vector3(0, Mathf.Lerp(-Deep, 0f, 1f - (1f - rise) * (1f - rise)), 0);
        body.localScale = Vector3.Scale(baseScale, new Vector3(1f + wob, 1f - wob, 1f + wob)) * Size();
        hitFlash = Mathf.MoveTowards(hitFlash, 0f, dt * 4f);
        mudMat.SetFloat(golem ? "_Flash" : "_Hit", hitFlash);
        Animate(dt);
        if (rise < 1f) return;

        // dug raste TOCNO rate po sekundi
        owed = System.Math.Min(owed + Rate * dt, (double)cap);
        if (owed >= cap && dying < 0f) { Die(true); return; }   // ispljunuo sve kupljeno: potone sam

        // hoda: nove tocke blizu tebe, ali ne preblizu
        if (Time.time > nextTarget || (transform.position - target).sqrMagnitude < 1f)
        {
            nextTarget = Time.time + Random.Range(3f, 6f);
            var off = Random.insideUnitCircle.normalized * Random.Range(9f, 16f);
            target = game.Dirt.Clamp(game.PlayerPos + new Vector3(off.x, 0, off.y), 6f);
        }
        var to = target - transform.position; to.y = 0;
        if (to.sqrMagnitude > 0.05f)
        {
            transform.position += to.normalized * Mathf.Min(to.magnitude, 2.2f * dt);
        }
        // gleda u tebe
        var look = game.PlayerPos - transform.position; look.y = 0;
        if (look.sqrMagnitude > 0.1f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), dt * 3f);
        foreach (var pu in pupils) pu.localPosition = new Vector3(Mathf.Sin(Time.time * 0.7f) * 0.08f, -0.05f, 0.42f);

        // pola duga ide u trag pod njim, pola u grude
        long due = (long)System.Math.Floor(owed) - committed;
        if (Time.time > nextTrail && due > 0)
        {
            nextTrail = Time.time + 0.5f;
            committed += due;
            long trail = due / 2;
            spitPending += due - trail;
            Place(transform.position, 2.2f, trail, 1.6f);
        }
        if (Time.time > nextSpit && spitPending > 0)
        {
            nextSpit = Time.time + Random.Range(1.4f, 2.2f);
            throwAt = Time.time;          // zamah, gruda poleti kad je ruka gore
            Invoke(nameof(Spit), 0.4f);
        }
        if (Time.time > nextGrowl)
        {
            nextGrowl = Time.time + Random.Range(6f, 10f);
            AudioSource.PlayClipAtPoint(Growl(), transform.position + Vector3.up * 2f, 0.8f);
        }
    }

    // velicina: od 100% do 35% kako mu pada zdravlje
    float Size() => Mathf.Lerp(0.35f, 1f, Life01);

    void Spit()
    {
        if (dying >= 0f || spitPending <= 0) return;       // umro usred zamaha: SettleOwed je to vec spustio
        var b = new Blob();
        var g = ParkKit.Spawn("mm_blob", null, Vector3.zero, Quaternion.identity);
        if (g == null)
        {
            g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(g.GetComponent<Collider>());
        }
        g.GetComponent<MeshRenderer>().sharedMaterial = mudMat;
        g.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.1f, Mathf.Clamp01(spitPending / 20000f));
        b.t = g.transform;
        b.a = golem ? armR.TransformPoint(new Vector3(0, -1.5f, 0.2f)) : transform.position + Vector3.up * 3f * Size() + transform.forward * 1.2f;
        var off = Random.insideUnitCircle * 4f;
        b.b = game.Dirt.Clamp(game.PlayerPos + new Vector3(off.x, 0, off.y), 1f);
        b.t0 = Time.time;
        b.dur = Mathf.Clamp(Vector3.Distance(b.a, b.b) / 14f, 0.6f, 1.4f);
        b.units = spitPending;   // vec u "committed"; na tlo ide kad padne
        spitPending = 0;
        g.transform.position = b.a;
        blobs.Add(b);
        AudioSource.PlayClipAtPoint(Fx.Whoosh(), b.a, 0.5f);
    }

    void UpdateBlobs()
    {
        for (int i = blobs.Count - 1; i >= 0; i--)
        {
            var b = blobs[i];
            float k = (Time.time - b.t0) / b.dur;
            if (k >= 1f)
            {
                Place(b.b, 2.2f, b.units, 1.5f);
                AudioSource.PlayClipAtPoint(Fx.Splat(), b.b, 0.9f);
                var mud = game.MudFx;
                if (mud != null) Fx.Burst(mud, b.b + Vector3.up * 0.2f, 30, 6f, 4f);
                if ((b.b - game.PlayerPos).sqrMagnitude < 9f) game.ShakePlayer(0.4f);
                Destroy(b.t.gameObject);
                blobs.RemoveAt(i);
                continue;
            }
            var p = Vector3.Lerp(b.a, b.b, k);
            p.y += Mathf.Sin(k * Mathf.PI) * 5f;
            b.t.position = p;
            b.t.Rotate(400f * Time.deltaTime, 200f * Time.deltaTime, 0);
        }
    }


    // rezanje kroz blato: nisko, dubi zvuk koji se mijenja
    static AudioClip growl;
    static AudioClip Growl()
    {
        if (growl != null) return growl;
        int rate = 44100, n = (int)(rate * 1.4f);
        var d = new float[n];
        var rnd = new System.Random(9);
        float lp = 0, ph = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float f = 55f + 25f * Mathf.Sin(t * 7f) + 15f * Mathf.Sin(t * 23f);
            ph += 2 * Mathf.PI * f / rate;
            float w = (float)rnd.NextDouble() * 2f - 1f;
            lp += (w - lp) * 0.06f;
            float env = Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01((1.4f - t) / 0.5f);
            d[i] = Mathf.Clamp((Mathf.Sin(ph) * 0.6f + Mathf.Sin(ph * 2.01f) * 0.25f) * (0.6f + lp * 3f) * env, -1f, 1f);
        }
        growl = AudioClip.Create("growl", n, 1, rate, false);
        growl.SetData(d, 0);
        return growl;
    }

    void Awake() => useGUILayout = false;

    // traka zdravlja iznad glave + ime
    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || dying >= 0f || rise < 1f) return;
        if (game.Cut != null && game.Cut.Playing) return;
        var cam = Camera.main;
        if (cam == null) return;
        var sp = cam.WorldToScreenPoint(transform.position + Vector3.up * ((golem ? 5.6f : 4.6f) * Size() + 0.8f));
        if (sp.z <= 0f) return;
        if (nameSt == null) { nameSt = Hud.Make(30); smallSt = Hud.Make(22); }
        float s = Hud.Begin(out float vw, out float vh);
        float x = sp.x / s, y = (Screen.height - sp.y) / s;
        float w = 260f;
        Hud.Outlined(new Rect(x - 200, y - 74, 400, 36), "MUD MONSTER", nameSt, new Color(1f, 0.55f, 0.3f), 1f, 3f);
        Hud.Box(new Rect(x - w / 2 - 3, y - 34, w + 6, 22), new Color(0, 0, 0, 0.75f));
        Hud.Box(new Rect(x - w / 2, y - 31, w * Life01, 16), Color.Lerp(new Color(1f, 0.25f, 0.2f), new Color(1f, 0.75f, 0.2f), Life01));
        Hud.Outlined(new Rect(x - 200, y - 8, 400, 28), who, smallSt, Color.white, 1f, 2f);
        GUI.matrix = Matrix4x4.identity;
    }
}
