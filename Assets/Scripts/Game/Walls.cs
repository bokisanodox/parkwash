using System.Collections.Generic;
using UnityEngine;

// betonski zid oko parkinga (zapad, jug, istok), 3 m visok. ima svoju mapu blata (Map) koja se prlja i pere kao parking.
// unutarnja strana zida je "razmotana" u traku: u = metri uz zid (od sjevera zapadne strane, preko juga, do sjevera istocne), v = visina.
// na svakoj traci su vrata koja se spuste u zemlju kad kamion dolazi (i ona se prljaju i peru).
public class Walls : MonoBehaviour
{
    public const float Height = 3f, Thick = 0.4f;
    public static float NorthEnd => ParkingWorld.StoreFront + 4f;   // bocni zidovi idu do fasade prodavnice
    public static float SouthZ => -ParkingWorld.Lot.y / 2f - 0.4f;  // iza rubnjaka
    static float WestX => -ParkingWorld.Lot.x / 2f;
    static float EastX => ParkingWorld.Lot.x / 2f;
    const float StoreX = 35f;                        // prodavnica je siroka 70 m (x -35..35)
    public const int Layer = 7;                     // mlaz trazi samo ovaj sloj
    const float GateWidth = 7f;
    static List<float> Lanes => ParkingWorld.Lanes();

    // zid ide redom: kratki komad od ugla prodavnice, zapad, jug, istok, kratki komad do ugla prodavnice.
    // kad je parking uzi od prodavnice (mali parking), bocni zidovi idu ravno u fasadu, bez kratkih komada
    static Vector3[] seg;
    static Vector2 segFor;
    static Vector3[] Seg
    {
        get
        {
            if (seg != null && segFor == ParkingWorld.Lot) return seg;
            segFor = ParkingWorld.Lot;
            var l = new List<Vector3>();
            bool wide = EastX > StoreX + 0.5f;
            if (wide) l.Add(new Vector3(-StoreX, 0, NorthEnd));
            l.Add(new Vector3(WestX, 0, NorthEnd)); l.Add(new Vector3(WestX, 0, SouthZ));
            l.Add(new Vector3(EastX, 0, SouthZ)); l.Add(new Vector3(EastX, 0, NorthEnd));
            if (wide) l.Add(new Vector3(StoreX, 0, NorthEnd));
            return seg = l.ToArray();
        }
    }
    static float SegLen(int i) => Vector3.Distance(Seg[i], Seg[i + 1]);
    static float SegStart(int i) { float u = 0; for (int k = 0; k < i; k++) u += SegLen(k); return u; }
    static int SegCount => Seg.Length - 1;
    public static float Length => SegStart(SegCount);

    // tocka na unutarnjoj strani zida za u (metri uz zid) i visinu h
    public static Vector3 PointAt(float u, float h)
    {
        for (int i = 0; i < SegCount; i++)
        {
            float l = SegLen(i);
            if (u <= l || i == SegCount - 1) { var p = Vector3.Lerp(Seg[i], Seg[i + 1], Mathf.Clamp01(u / l)); p.y = h; return p; }
            u -= l;
        }
        return Seg[0];
    }

    static int SegAt(float u)
    {
        for (int i = 0; i < SegCount; i++) { float l = SegLen(i); if (u < l) return i; u -= l; }
        return SegCount - 1;
    }

    // normala zida (prema parkingu)
    static Vector3 SegNormal(int i)
    {
        var d = (Seg[i + 1] - Seg[i]).normalized;
        var n = new Vector3(-d.z, 0, d.x);                       // okomito
        var mid = (Seg[i] + Seg[i + 1]) / 2f;
        return Vector3.Dot(n, new Vector3(0, 0, 2f) - mid) > 0 ? n : -n;   // prema sredini parkinga
    }
    public static Vector3 NormalAt(float u) => SegNormal(SegAt(u));

    // najbliza tocka zida tocki p: u (metri uz zid) i udaljenost
    public static float NearestU(Vector3 p, out float dist)
    {
        p.y = 0;
        float bestU = 0; dist = float.MaxValue;
        for (int i = 0; i < SegCount; i++)
        {
            var a = Seg[i]; var d = Seg[i + 1] - a; float l = d.magnitude;
            float t = Mathf.Clamp(Vector3.Dot(p - a, d / l), 0f, l);
            float dd = Vector3.Distance(p, a + d / l * t);
            if (dd < dist) { dist = dd; bestU = SegStart(i) + t; }
        }
        return bestU;
    }

    // u mapi blata: x = u - pola duzine, z = visina - pola visine
    static Vector3 MapPos(float u, float h) => new Vector3(u - Length / 2f, 0, h - Height / 2f);

    public DirtMap Map { get; private set; }
    public Material Mat { get; private set; }

    ParkingGame game;
    ParticleSystem mudFx;

    class Gate { public Transform t; public float x, z, y; public bool moving; }
    readonly List<Gate> gates = new List<Gate>();

    // ---------- gradnja ----------

    public void Init(ParkingGame g, Transform world, ParticleSystem mud)
    {
        game = g;
        mudFx = mud;
        Map = new DirtMap(new Vector2(Length, Height), 20);
        var sh = Resources.Load<Shader>("PeracinaWall");
        if (sh == null) Debug.LogError("nema Assets/Resources/PeracinaWall.shader");
        Mat = new Material(sh != null ? sh : Shader.Find("Universal Render Pipeline/Lit"));
        Mat.SetTexture("_Mask", Map.tex);
        Mat.SetTexture("_Noise", Fx.NoiseTexture());
        Mat.SetVector("_Len", new Vector4(Length, Height, 0, 0));

        // dijelovi zida: svaka strana bez vrata, vrata posebno
        var cuts = new List<Vector2>();   // u od-do za vrata
        foreach (float side in new[] { -1f, 1f })
            foreach (float lz in Lanes)
            {
                float z0 = Mathf.Max(lz - GateWidth / 2f, SouthZ + 0.01f), z1 = lz + GateWidth / 2f;
                float x = side < 0 ? WestX : EastX;
                float ua = NearestU(new Vector3(x, 0, z0), out _), ub = NearestU(new Vector3(x, 0, z1), out _);
                if (ua > ub) { float t = ua; ua = ub; ub = t; }
                cuts.Add(new Vector2(ua, ub));
                var gate = new Gate { x = x, z = (z0 + z1) / 2f };
                gate.t = Piece("Gate", world, ua, ub, true).transform;
                gates.Add(gate);
            }
        cuts.Sort((a, b) => a.x.CompareTo(b.x));
        float u = 0f;
        foreach (var c in cuts)
        {
            Segments(world, u, c.x);
            u = c.y;
        }
        Segments(world, u, Length);
    }

    // od u0 do u1, razbijeno na uglovima
    void Segments(Transform world, float u0, float u1)
    {
        var corners = new float[SegCount - 1];
        for (int i = 1; i < SegCount; i++) corners[i - 1] = SegStart(i);
        float a = u0;
        foreach (float c in corners)
            if (c > a && c < u1) { Piece("Wall", world, a, c, false); a = c; }
        if (u1 - a > 0.01f) Piece("Wall", world, a, u1, false);
    }

    // jedan ravni komad zida od ua do ub: lice s blatom + betonsko tijelo + kapa + collider
    GameObject Piece(string name, Transform world, float ua, float ub, bool gate)
    {
        var p0 = PointAt(ua + 0.001f, 0);
        var p1 = PointAt(ub - 0.001f, 0);
        var n = NormalAt((ua + ub) / 2f);
        var mid = (p0 + p1) / 2f;
        float len = ub - ua;
        var along = (p1 - p0).normalized;

        var go = new GameObject(name);
        go.layer = Layer;
        go.transform.SetParent(gate ? null : world, false);
        go.transform.position = mid;
        go.transform.rotation = Quaternion.LookRotation(n);   // z = prema parkingu

        // lice: quad s uv = (u / duzina, v / visina)
        var mesh = new Mesh { name = name + " face" };
        var right = Quaternion.Inverse(go.transform.rotation) * along;
        var v = new[] { -right * len / 2f, right * len / 2f, -right * len / 2f + Vector3.up * Height, right * len / 2f + Vector3.up * Height };
        mesh.vertices = v;
        mesh.uv = new[] { new Vector2(ua / Length, 0), new Vector2(ub / Length, 0), new Vector2(ua / Length, 1), new Vector2(ub / Length, 1) };
        mesh.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
        // trokuti okrenuti prema +z (prema parkingu)
        // u Unityju je prednja strana trokuta (a,b,c) tamo kamo pokazuje Cross(b-a, c-a)
        bool front = Vector3.Dot(Vector3.Cross(v[1] - v[0], v[2] - v[0]), Vector3.forward) > 0;
        mesh.triangles = front ? new[] { 0, 1, 2, 2, 1, 3 } : new[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateBounds();
        var face = new GameObject("Face");
        face.layer = Layer;
        face.transform.SetParent(go.transform, false);
        face.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = face.AddComponent<MeshRenderer>();
        mr.sharedMaterial = Mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // sjenu baca betonsko tijelo iza

        // betonsko tijelo malo iza lica, i kapa na vrhu
        var concrete = new Color(0.6f, 0.6f, 0.58f);
        var body = ParkingGame.Part(PrimitiveType.Cube, go.transform, new Vector3(0, Height / 2f, -Thick / 2f - 0.02f), new Vector3(len, Height, Thick), concrete);
        body.transform.localRotation = Quaternion.identity;
        body.transform.localScale = new Vector3(len, Height, Thick);
        var cap = ParkingGame.Part(PrimitiveType.Cube, go.transform, new Vector3(0, Height + 0.06f, -Thick / 2f), new Vector3(len, 0.12f, Thick + 0.12f), new Color(0.68f, 0.68f, 0.66f));
        cap.transform.localScale = new Vector3(len, 0.12f, Thick + 0.12f);
        if (gate)
        {
            // vrata: zute crte da se vidi da su vrata
            foreach (float k in new[] { -0.5f, 0.5f })
            {
                var stripe = ParkingGame.Part(PrimitiveType.Cube, go.transform, new Vector3(k * len, Height / 2f, -0.01f), new Vector3(0.18f, Height, 0.03f), new Color(0.95f, 0.72f, 0.1f));
                stripe.transform.localScale = new Vector3(0.18f, Height, 0.03f);
            }
        }
        var col = go.AddComponent<BoxCollider>();
        col.center = new Vector3(0, Height / 2f, -Thick / 2f);
        col.size = new Vector3(len, Height, Thick);
        foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.layer = Layer;
        return go;
    }

    // ---------- igra ----------

    void Update()
    {
        if (Map == null) return;
        Map.Upload();
        Mat.SetFloat("_WetNow", Map.WetNow);

        // vrata: spuste se kad vozilo dolazi ili odlazi, podignu kad prode
        foreach (var g in gates)
        {
            bool open = false;
            foreach (var v in game.Vehicles())
            {
                if (v == null) continue;
                var p = v.position;
                if (Mathf.Abs(p.z - g.z) < 4f && Mathf.Abs(p.x - g.x) < 30f) { open = true; break; }
            }
            float want = open ? -Height - 0.2f : 0f;
            if (Mathf.Abs(g.y - want) > 0.001f)
            {
                if (!g.moving) { g.moving = true; AudioSource.PlayClipAtPoint(Fx.Hydraulic(), new Vector3(g.x, 1.5f, g.z), 0.6f); }
                g.y = Mathf.MoveTowards(g.y, want, 8f * Time.deltaTime);
                var pos = g.t.position;
                pos.y = g.y;
                g.t.position = pos;
            }
            else g.moving = false;
        }
    }

    // pranje mlazom: tocka na zidu (iz Physics.Raycast). vraca ocisceno u jedinicama brojaca
    // vraca ocisceno u bajtovima, najvise "budget"
    public long Wash(Vector3 hit, float radius, Vector3 last, bool continued, long budget)
    {
        float u = NearestU(hit, out _);
        var a = MapPos(u, hit.y);
        if (!continued) return Map.Wash(a, radius, 1f, budget);
        float ul = NearestU(last, out _);
        if (Mathf.Abs(ul - u) > 3f) return Map.Wash(a, radius, 1f, budget);
        return Map.WashLine(MapPos(ul, last.y), a, radius, budget);
    }

    // stavi TOCNO "units" blata na zid najblize tocki "near" (u sirini oko 20 m). vraca bajtove koji nisu stali
    public long AddExact(Vector3 near, long units)
    {
        if (units <= 0) return 0;
        long budget = units * DirtMap.Unit;
        float u0 = NearestU(near, out _);
        var wp = PointAt(u0, 1.2f);
        if (mudFx != null) Fx.Burst(mudFx, wp + NormalAt(u0) * 0.4f, 25, 3f, 2.5f);
        int miss = 0;
        for (int k = 0; k < 160 && budget > 0 && miss < 12; k++)
        {
            float spread = Mathf.Lerp(2f, 14f, k / 160f);
            float u = Mathf.Repeat(u0 + Random.Range(-spread, spread), Length);
            float h = Mathf.Clamp(Height * Mathf.Pow(Random.value, 1.6f), 0.15f, Height - 0.15f);   // vise dolje
            long got = Map.Splat(MapPos(u, h), Random.Range(0.6f, 1.4f), 600f, 0.55f, budget);
            miss = got < 5 * DirtMap.Unit ? miss + 1 : 0;
            budget -= got;
        }
        // zid je pun jednog sloja: deblje
        for (int k = 0; k < 300 && budget > 0; k++)
        {
            float u = Mathf.Repeat(u0 + Random.Range(-14f, 14f), Length);
            budget -= Map.Splat(MapPos(u, Random.Range(0.2f, Height - 0.2f)), 1.4f, 2000f, 0.4f, budget, DirtMap.MaxPerPixel);
        }
        budget -= Map.Topup(MapPos(u0, 1f), 14f, budget);
        return budget;
    }

    // novi dan: TOCNO "units" na zidu, u mrljama
    public long Fill(long units) => Map.FillExact(units * DirtMap.Unit, 0.8f);

    // za strelice "jos ovdje": prljava mjesta na zidu, u svijetu
    public void DirtySpots(List<Vector3> into, int max)
    {
        Map.DirtySpots(into, max, 4f);
        for (int i = 0; i < into.Count; i++)
        {
            var m = into[i];
            into[i] = PointAt(m.x + Length / 2f, m.z + Height / 2f) + NormalAt(m.x + Length / 2f) * 0.1f;
        }
    }
}
