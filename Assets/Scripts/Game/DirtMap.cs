using UnityEngine;

// prljavstina parkinga. blato je u slojevima: 0 = cisto, 255 = jedan pun sloj, do 65535 (oko 250 slojeva).
// za graficku 4 bajta po pikselu: blato (do 255), vrijeme pranja (2 bajta), debljina (koliko slojeva vise od jednog).
// "mokro" racuna shader iz vremena pranja, pa procesor ne mora susiti nista.
// na graficku se salju samo promijenjeni komadi 64x64 (Graphics.CopyTexture), ne cijela slika
public class DirtMap
{
    public readonly int W, H;
    public readonly Vector2 size;      // metri (x, z)
    public readonly Texture2D tex;

    const int T = 64;                  // velicina komada za slanje
    const int MaxTilesPerFrame = 24;
    const int WetUnitsPerSecond = 10;  // vrijeme pranja u desetinkama sekunde, 16 bita (krug od ~1.8 h)

    readonly byte[] px;                // za graficku: [blato do 255, vrijeme lo, vrijeme hi, debljina]
    readonly ushort[] mud;             // pravo blato po pikselu, u slojevima (255 = 1 sloj)
    public const int MaxPerPixel = 65535;
    readonly int tilesX, tilesY;
    // zbroj blata po kvadratu 64x64 piksela (za "gdje je jos prljavo" bez pretrazivanja cijele slike)
    const int C = 64;
    readonly int cw, ch;
    readonly long[] cellSum;
    readonly bool[] dirtyTile;
    readonly System.Collections.Generic.Queue<int> dirtyQueue = new System.Collections.Generic.Queue<int>();
    readonly Texture2D[] staging;
    readonly byte[] tileBuf = new byte[T * T * 4];
    readonly bool canCopy;
    bool fullDirty;
    long sum;
    float nextFull;

    public DirtMap(Vector2 size, int pxPerMeter)
    {
        this.size = size;
        W = Mathf.RoundToInt(size.x * pxPerMeter);
        H = Mathf.RoundToInt(size.y * pxPerMeter);
        px = new byte[W * H * 4];
        mud = new ushort[W * H];
        tex = new Texture2D(W, H, TextureFormat.RGBA32, false, true)
        {
            name = "Dirt mask",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };
        cw = (W + C - 1) / C;
        ch = (H + C - 1) / C;
        cellSum = new long[cw * ch];
        tilesX = (W + T - 1) / T;
        tilesY = (H + T - 1) / T;
        dirtyTile = new bool[tilesX * tilesY];
        canCopy = SystemInfo.copyTextureSupport != UnityEngine.Rendering.CopyTextureSupport.None;
        if (canCopy)
        {
            staging = new Texture2D[MaxTilesPerFrame];
            for (int i = 0; i < staging.Length; i++)
                staging[i] = new Texture2D(T, T, TextureFormat.RGBA32, false, true) { name = "Dirt tile" };
        }
        fullDirty = true;
        Upload(true);
    }

    public const int Unit = 255;
    // piksel je ili cist (0) ili ima barem ovoliko blata, da se uvijek vidi (shader prag je oko 0.28-0.4)
    public const int MinVisible = 150;                                  // 255 bajtova blata = 1 na brojacu
    public long SumBytes => sum;
    public float DirtLeft => sum / (float)Unit;                  // za brojac
    public float Clean => Mathf.Clamp01(1f - sum / (float)((long)W * H * 255L));  // 0..1 (vise slojeva = 0)
    // trenutno vrijeme u istim jedinicama koje pise u piksele (shader racuna koliko je davno oprano)
    public float WetNow => Now16;
    static int Now16 => (int)(Time.time * WetUnitsPerSecond) & 0xFFFF;
    static int Old16 => (Now16 - 3000) & 0xFFFF;   // "davno", da novo blato ne izgleda mokro

    // pocetna prljavstina. coverage 0..1 = otprilike koliko parkinga je prljavo
    public void Fill(float coverage)
    {
        float ox = Random.Range(0f, 500f), oy = Random.Range(0f, 500f);
        float thr = Mathf.Lerp(0.72f, 0.28f, Mathf.Clamp01(coverage));
        int old = Old16;
        byte lo = (byte)(old & 255), hi = (byte)(old >> 8);
        sum = 0;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float n = Mathf.PerlinNoise(ox + x * 0.012f, oy + y * 0.012f) * 0.7f
                        + Mathf.PerlinNoise(ox + x * 0.06f, oy + y * 0.06f) * 0.3f;
                float t = Mathf.InverseLerp(thr - 0.07f, thr + 0.07f, n);
                byte v = (byte)(t * 255f);
                int i = (y * W + x) * 4;
                mud[y * W + x] = v;
                px[i] = v;
                px[i + 1] = lo;
                px[i + 2] = hi;
                px[i + 3] = 0;
                sum += v;
            }
        fullDirty = true;
        Upload(true);
    }

    // pocetna prljavstina: TOCNO "bytes" bajtova, u mrljama (sum), svaki piksel 0 ili barem MinVisible.
    // ako je vise od jednog sloja, mrlje su deblje
    public void FillExact(long bytes, float coverage = 0.75f)
    {
        bytes = System.Math.Max(0, System.Math.Min(bytes, (long)W * H * MaxPerPixel));
        float ox = Random.Range(0f, 500f), oy = Random.Range(0f, 500f);
        var n = new float[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                n[y * W + x] = Mathf.PerlinNoise(ox + x * 0.012f, oy + y * 0.012f) * 0.7f + Mathf.PerlinNoise(ox + x * 0.06f, oy + y * 0.06f) * 0.3f;

        // jedan sloj: trazi prag. vise: prag za "coverage" pa trazi debljinu
        long full = (long)W * H * 255;
        float thr = 0.5f, k = 1f;
        if (bytes <= full * coverage)
        {
            float lo = 0f, hi = 1f;
            for (int it = 0; it < 22; it++) { thr = (lo + hi) / 2; if (Total(n, thr, 1f) > bytes) lo = thr; else hi = thr; }
        }
        else
        {
            thr = 0f;
            float lo = 0f, hi = 1f;
            for (int it = 0; it < 22; it++) { thr = (lo + hi) / 2; if (Total(n, thr, 1f) > full * coverage) lo = thr; else hi = thr; }
            float klo = 1f, khi = 257f;
            for (int it = 0; it < 30; it++) { k = (klo + khi) / 2; if (Total(n, thr, k) > bytes) khi = k; else klo = k; }
        }
        int old = Old16;
        byte olo = (byte)(old & 255), ohi = (byte)(old >> 8);
        sum = 0;
        for (int m = 0; m < W * H; m++)
        {
            int v = Shape(n[m], thr, k);
            Set(m, v);
            px[m * 4 + 1] = olo; px[m * 4 + 2] = ohi;
            sum += v;
        }
        // dotjeraj na tocan broj
        long diff = bytes - sum;
        int step = 7919, start = Random.Range(0, W * H), cap = k > 1.001f ? MaxPerPixel : 255;
        for (int pass = 0; pass < 3 && diff != 0; pass++)
            for (int j = 0, m = start; j < W * H && diff != 0; j++, m = (m + step) % (W * H))
            {
                int v = mud[m];
                if (diff > 0)
                {
                    if (pass == 0 && v == 0) continue;                               // prvo deblje postojece mrlje
                    int room = (pass == 2 ? MaxPerPixel : cap) - v;
                    if (room <= 0) continue;
                    int add = (int)System.Math.Min(room, diff);
                    if (v == 0 && add < MinVisible) continue;
                    Set(m, v + add); sum += add; diff -= add;
                }
                else
                {
                    if (v == 0) continue;
                    long need = -diff;
                    int nv = v - (int)System.Math.Min(need, v);
                    if (nv > 0 && nv < MinVisible) nv = pass == 0 ? MinVisible : (v > MinVisible ? MinVisible : v);
                    if (nv == v && pass > 0 && need >= v) nv = 0;
                    if (nv == v) continue;
                    Set(m, nv); sum -= v - nv; diff += v - nv;
                }
            }
        // ostatak manji od MinVisible: skini jedan piksel pa vrati razliku na drugi
        if (diff < 0)
            for (int m = 0; m < W * H && diff < 0; m++)
                if (mud[m] >= MinVisible && mud[m] <= MinVisible * 2 - 1)
                {
                    int v = mud[m]; Set(m, 0); sum -= v; diff += v;
                }
        if (diff > 0)
            for (int m = 0; m < W * H && diff > 0; m++)
                if (mud[m] >= MinVisible && mud[m] < MaxPerPixel)
                {
                    int add = (int)System.Math.Min(MaxPerPixel - mud[m], diff);
                    Set(m, mud[m] + add); sum += add; diff -= add;
                }
        fullDirty = true;
        Upload(true);
    }

    static int Shape(float n, float thr, float k)
    {
        float t = Mathf.Clamp01((n - thr) / 0.1f);
        int v = (int)(t * 255f * k);
        if (v < MinVisible) return t > 0f && k > 1.001f && v > 0 ? MinVisible : (v < MinVisible ? 0 : v);
        return v > MaxPerPixel ? MaxPerPixel : v;
    }

    static long Total(float[] n, float thr, float k)
    {
        long s = 0;
        for (int m = 0; m < n.Length; m += 3) s += Shape(n[m], thr, k);
        return s * 3;
    }

    // sitni ostatak (manji od jedne mrlje) doda na vec prljave piksele blizu tocke, pa bilo gdje. vraca koliko je stalo
    public long Topup(Vector3 near, float radiusM, long budget)
    {
        if (budget <= 0) return 0;
        long before = sum;
        if (Rect(near, radiusM, out var c, out float r, out int x0, out int x1, out int y0, out int y1))
            for (int y = y0; y <= y1 && budget > 0; y++)
                for (int x = x0; x <= x1 && budget > 0; x++)
                {
                    int m = y * W + x, o = mud[m];
                    if (o == 0 || o >= MaxPerPixel) continue;
                    int add = (int)System.Math.Min(MaxPerPixel - o, budget);
                    Set(m, o + add); sum += add; budget -= add;
                    MarkDirty(x, x, y, y);
                }
        for (int m = 0; m < W * H && budget > 0; m++)
        {
            int o = mud[m];
            if (o == 0 || o >= MaxPerPixel) continue;
            int add = (int)System.Math.Min(MaxPerPixel - o, budget);
            Set(m, o + add); sum += add; budget -= add;
            MarkDirty(m % W, m % W, m / W, m / W);
        }
        return sum - before;
    }

    // sve ocisti (bez brojanja)
    public void Clear()
    {
        System.Array.Clear(mud, 0, mud.Length);
        System.Array.Clear(cellSum, 0, cellSum.Length);
        for (int m = 0; m < W * H; m++) { px[m * 4] = 0; px[m * 4 + 3] = 0; }
        sum = 0;
        fullDirty = true;
        Upload(true);
    }

    // gdje je jos ostalo blata: sredista celija (cell metara) s najvise blata, najvise max komada
    public void DirtySpots(System.Collections.Generic.List<Vector3> into, int max, float cellIgnored = 4f)
    {
        into.Clear();
        if (sum == 0) return;
        var used = new bool[cellSum.Length];
        for (int k = 0; k < max; k++)
        {
            int best = -1; long bv = 0;
            for (int c = 0; c < cellSum.Length; c++) if (!used[c] && cellSum[c] > bv) { bv = cellSum[c]; best = c; }
            if (best < 0) break;
            used[best] = true;
            // sredina blata u tom kvadratu
            int x0 = (best % cw) * C, y0 = (best / cw) * C, x1 = Mathf.Min(W, x0 + C), y1 = Mathf.Min(H, y0 + C);
            double ax = 0, ay = 0, tot = 0;
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    int v = mud[y * W + x];
                    if (v == 0) continue;
                    ax += (double)x * v; ay += (double)y * v; tot += v;
                }
            if (tot <= 0) continue;
            into.Add(new Vector3(((float)(ax / tot) / W - 0.5f) * size.x, 0, ((float)(ay / tot) / H - 0.5f) * size.y));
        }
    }

    // dodaje blato s mekim, nepravilnim rubom, ali najvise "budget" bajtova (zadnji piksel se odsijece).
    // vraca TOCNO koliko je bajtova dodano. 255 bajtova = 1 na brojacu
    // cap: do koliko smije narasti piksel (255 = jedan sloj; vise = deblje blato kad je sve vec puno)
    public long Splat(Vector3 world, float radiusM, float amount, float roughness, long budget = long.MaxValue, int cap = 255)
    {
        if (budget <= 0) return 0;
        if (!Rect(world, radiusM, out var c, out float r, out int x0, out int x1, out int y0, out int y1)) return 0;
        long before = sum;
        float seed = Random.Range(0f, 100f);
        float inv = 1f / r;
        int old = Old16;
        byte lo = (byte)(old & 255), hi = (byte)(old >> 8);
        for (int y = y0; y <= y1 && budget > 0; y++)
        {
            float dy = (y - c.y) * inv;
            for (int x = x0; x <= x1; x++)
            {
                float dx = (x - c.x) * inv;
                float d2 = dx * dx + dy * dy;
                if (d2 >= 1f) continue;
                float f = (1f - d2) * (1f - roughness * Mathf.PerlinNoise(seed + x * 0.15f, seed + y * 0.15f));
                int dv = (int)(amount * f + 0.5f);
                if (dv <= 0) continue;
                int m = y * W + x, i = m * 4;
                int o = mud[m];
                int nv = o + dv > cap ? cap : o + dv;
                if (o == 0 && nv < MinVisible) nv = MinVisible;          // nema nevidljivih mrlja
                if (nv - o > budget) { if (o == 0 && budget < MinVisible) continue; nv = o + (int)budget; }
                if (nv <= o) continue;
                Set(m, nv);
                px[i + 1] = lo;
                px[i + 2] = hi;
                sum += nv - o;
                budget -= nv - o;
                if (budget <= 0) break;
            }
        }
        MarkDirty(x0, x1, y0, y1);
        return sum - before;
    }

    // cisti odjednom: unutar kruga sve skine, samo uzak rub je mekan. oznaci kao tek oprano.
    // najvise "budget" bajtova. vraca TOCNO koliko je bajtova ocisceno
    public long Wash(Vector3 world, float radiusM, float strength = 1f, long budget = long.MaxValue)
    {
        if (!Rect(world, radiusM, out var c, out float r, out int x0, out int x1, out int y0, out int y1)) return 0;
        long before = sum;
        float inv = 1f / r;
        int now = Now16;
        byte lo = (byte)(now & 255), hi = (byte)(now >> 8);
        for (int y = y0; y <= y1; y++)
        {
            float dy = (y - c.y) * inv;
            for (int x = x0; x <= x1; x++)
            {
                float dx = (x - c.x) * inv;
                float d2 = dx * dx + dy * dy;
                if (d2 >= 1f) continue;
                int m = y * W + x, i = m * 4;
                int o = mud[m];
                if (o > 0 && budget > 0)
                {
                    // jedan prolaz skine najvise jedan sloj (255)
                    float d = Mathf.Sqrt(d2);
                    float f = d < 0.8f ? 1f : (1f - d) * 5f;
                    int nv = o - (int)(255f * f * strength + 0.999f);
                    if (nv < MinVisible) nv = 0;                          // nevidljivi ostatak se skine skroz
                    if (o - nv > budget) { nv = o - (int)budget; if (nv > 0 && nv < MinVisible) { if (o > MinVisible) nv = MinVisible; else continue; } }
                    Set(m, nv);
                    sum += nv - o;
                    budget -= o - nv;
                }
                if (d2 < 0.8f) { px[i + 1] = lo; px[i + 2] = hi; }
            }
        }
        MarkDirty(x0, x1, y0, y1);
        return before - sum;
    }

    // potez od a do b, da ne ostanu rupe kad brzo mices mlaz
    // isto, ali najvise "budget" bajtova (perac ima ogranicenu brzinu): kad ponestane, ostatak poteza ostane prljav
    public long WashLine(Vector3 a, Vector3 b, float radiusM, long budget)
    {
        float dist = Vector3.Distance(a, b);
        int steps = Mathf.Max(1, Mathf.CeilToInt(dist / (radiusM * 0.4f)));
        long total = 0;
        for (int s = 1; s <= steps && budget - total > 0; s++) total += Wash(Vector3.Lerp(a, b, s / (float)steps), radiusM, 1f, budget - total);
        return total;
    }

    public float WashLine(Vector3 a, Vector3 b, float radiusM)
    {
        float dist = Vector3.Distance(a, b);
        int steps = Mathf.Max(1, Mathf.CeilToInt(dist / (radiusM * 0.4f)));
        long total = 0;
        for (int s = 1; s <= steps; s++) total += Wash(Vector3.Lerp(a, b, s / (float)steps), radiusM);
        return total / (float)Unit;
    }

    // upise blato u piksel i u ono sto ide na graficku (blato do 255 + debljina za vise slojeva)
    void Set(int m, int v)
    {
        cellSum[(m / W / C) * cw + (m % W) / C] += v - mud[m];
        mud[m] = (ushort)v;
        int i = m * 4;
        px[i] = (byte)(v > 255 ? 255 : v);
        int thick = v > 255 ? (v - 255) / 6 : 0;          // ~43 sloja = najtamnije
        px[i + 3] = (byte)(thick > 255 ? 255 : thick);
    }

    // pravokutnik piksela oko kruga. false ako je cijeli izvan parkinga
    bool Rect(Vector3 world, float radiusM, out Vector2 c, out float r, out int x0, out int x1, out int y0, out int y1)
    {
        c = ToPx(world);
        r = Mathf.Max(radiusM * W / size.x, 0.5f);
        x0 = Mathf.Max(0, (int)(c.x - r)); x1 = Mathf.Min(W - 1, (int)(c.x + r));
        y0 = Mathf.Max(0, (int)(c.y - r)); y1 = Mathf.Min(H - 1, (int)(c.y + r));
        return x0 <= x1 && y0 <= y1;
    }

    void MarkDirty(int x0, int x1, int y0, int y1)
    {
        for (int ty = y0 / T; ty <= y1 / T; ty++)
            for (int tx = x0 / T; tx <= x1 / T; tx++)
            {
                int k = ty * tilesX + tx;
                if (dirtyTile[k]) continue;
                dirtyTile[k] = true;
                dirtyQueue.Enqueue(k);
            }
    }

    // ostavljeno zbog starog koda: susenje sad radi shader
    public void Dry() { }

    public void Upload(bool force = false)
    {
        if (fullDirty || !canCopy)
        {
            if (!fullDirty && dirtyQueue.Count == 0) return;
            if (!force && !fullDirty && Time.unscaledTime < nextFull) return;   // bez CopyTexture: najvise 30 puta u sekundi
            nextFull = Time.unscaledTime + 1f / 30f;
            tex.SetPixelData(px, 0);
            tex.Apply(false);
            fullDirty = false;
            while (dirtyQueue.Count > 0) dirtyTile[dirtyQueue.Dequeue()] = false;
            return;
        }

        // samo promijenjeni komadi, najvise 24 po frameu
        for (int n = 0; n < MaxTilesPerFrame && dirtyQueue.Count > 0; n++)
        {
            int k = dirtyQueue.Dequeue();
            dirtyTile[k] = false;
            int tx = (k % tilesX) * T, ty = (k / tilesX) * T;
            int w = Mathf.Min(T, W - tx), h = Mathf.Min(T, H - ty);
            for (int row = 0; row < h; row++)
                System.Buffer.BlockCopy(px, ((ty + row) * W + tx) * 4, tileBuf, row * T * 4, w * 4);
            var st = staging[n];
            st.SetPixelData(tileBuf, 0);
            st.Apply(false);
            Graphics.CopyTexture(st, 0, 0, 0, 0, w, h, tex, 0, 0, tx, ty);
        }
    }

    // sigurno nadje blato: najprljaviji piksel u kvadratu s najvise blata (za "ostatak odmah", da iznos bude tocan)
    public bool DirtiestAnywhere(out Vector3 p)
    {
        p = Vector3.zero;
        if (sum == 0) return false;
        int best = -1; long bv = 0;
        for (int c = 0; c < cellSum.Length; c++) if (cellSum[c] > bv) { bv = cellSum[c]; best = c; }
        if (best < 0) return false;
        int x0 = (best % cw) * C, y0 = (best / cw) * C, x1 = Mathf.Min(W, x0 + C), y1 = Mathf.Min(H, y0 + C);
        int bx = -1, by = -1, b = 0;
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
                if (mud[y * W + x] > b) { b = mud[y * W + x]; bx = x; by = y; }
        if (bx < 0) return false;
        p = new Vector3(((bx + 0.5f) / W - 0.5f) * size.x, 0, ((by + 0.5f) / H - 0.5f) * size.y);
        return true;
    }

    // za robote: od nekoliko nasumicnih tocaka u krugu uzmi najprljaviju
    public Vector3 DirtiestNear(Vector3 center, float radius)
    {
        int best = -1;
        Vector3 bp = Clamp(center, 1f);
        for (int k = 0; k < 60; k++)
        {
            var p = Clamp(center + new Vector3(Random.Range(-radius, radius), 0, Random.Range(-radius, radius)), 1f);
            var c = ToPx(p);
            int x = Mathf.Clamp((int)c.x, 0, W - 1), y = Mathf.Clamp((int)c.y, 0, H - 1);
            int v = mud[y * W + x];
            if (v > best) { best = v; bp = p; }
        }
        return bp;
    }

    public Vector3 RandomPoint(float margin) => new Vector3(
        Random.Range(-size.x / 2 + margin, size.x / 2 - margin), 0,
        Random.Range(-size.y / 2 + margin, size.y / 2 - margin));

    public Vector3 Clamp(Vector3 p, float margin) => new Vector3(
        Mathf.Clamp(p.x, -size.x / 2 + margin, size.x / 2 - margin), 0,
        Mathf.Clamp(p.z, -size.y / 2 + margin, size.y / 2 - margin));

    // koliko blata (bajtova) je na tocki
    public int MudAt(Vector3 p)
    {
        var c = ToPx(p);
        int x = (int)c.x, y = (int)c.y;
        if (x < 0 || y < 0 || x >= W || y >= H) return 0;
        return mud[y * W + x];
    }

    // pocisti sve u pravokutniku (parking mjesto). vraca TOCNO koliko je skinuto
    // koliko blata (bajtova) je u pravokutniku
    public long SumRect(Vector3 center, float sx, float sz)
    {
        var a = ToPx(center - new Vector3(sx / 2f, 0, sz / 2f));
        var b = ToPx(center + new Vector3(sx / 2f, 0, sz / 2f));
        int x0 = Mathf.Clamp((int)a.x, 0, W - 1), x1 = Mathf.Clamp((int)b.x, 0, W - 1);
        int y0 = Mathf.Clamp((int)a.y, 0, H - 1), y1 = Mathf.Clamp((int)b.y, 0, H - 1);
        long got = 0;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++) got += mud[y * W + x];
        return got;
    }

    public long ClearRect(Vector3 center, float sx, float sz)
    {
        var a = ToPx(center - new Vector3(sx / 2f, 0, sz / 2f));
        var b = ToPx(center + new Vector3(sx / 2f, 0, sz / 2f));
        int x0 = Mathf.Clamp((int)a.x, 0, W - 1), x1 = Mathf.Clamp((int)b.x, 0, W - 1);
        int y0 = Mathf.Clamp((int)a.y, 0, H - 1), y1 = Mathf.Clamp((int)b.y, 0, H - 1);
        long got = 0;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int m = y * W + x;
                int o = mud[m];
                if (o == 0) continue;
                Set(m, 0);
                got += o;
            }
        sum -= got;
        if (got > 0) MarkDirty(x0, x1, y0, y1);
        return got;
    }

    // brzo stavi blato oko tocke (debeli slojevi dozvoljeni), najvise "budget". vraca koliko je stavljeno
    public long SplatFast(Vector3 world, float radiusM, long budget)
    {
        long got = 0;
        for (int k = 0; k < 10 && got < budget; k++)
        {
            var off = Random.insideUnitCircle * radiusM * 0.8f;
            got += Splat(world + new Vector3(off.x, 0, off.y), radiusM * Random.Range(0.6f, 1f), 900f, 0.5f, budget - got, MaxPerPixel);
        }
        return got;
    }

    // koliki dio pravokutnika (sredina, sirina x, duzina z u metrima) ima blata, 0..1
    public float DirtyFraction(Vector3 center, float sx, float sz)
    {
        var a = ToPx(center - new Vector3(sx / 2f, 0, sz / 2f));
        var b = ToPx(center + new Vector3(sx / 2f, 0, sz / 2f));
        int x0 = Mathf.Clamp((int)a.x, 0, W - 1), x1 = Mathf.Clamp((int)b.x, 0, W - 1);
        int y0 = Mathf.Clamp((int)a.y, 0, H - 1), y1 = Mathf.Clamp((int)b.y, 0, H - 1);
        int dirty = 0, total = 0;
        for (int y = y0; y <= y1; y++)
        {
            int row = y * W;
            for (int x = x0; x <= x1; x++) { total++; if (mud[row + x] != 0) dirty++; }
        }
        return total == 0 ? 0f : dirty / (float)total;
    }

    Vector2 ToPx(Vector3 w) => new Vector2((w.x / size.x + 0.5f) * W, (w.z / size.y + 0.5f) * H);
}
