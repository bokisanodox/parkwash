using UnityEngine;

// efekti: cestice (kapljice, magla, komadi blata) i zvukovi napravljeni u kodu, bez datoteka
public static class Fx
{
    static Material mat;
    static Material Mat => mat != null ? mat : (mat = new Material(Resources.Load<Shader>("PeracinaParticle")));

    // sustav cestica koji pali samo kad mu kazes (Burst)
    public static ParticleSystem System(string name, Color a, Color b, float size, float life, float gravity, int max, float grow = 1f)
    {
        var go = new GameObject("Fx " + name);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startColor = new ParticleSystem.MinMaxGradient(a, b);
        main.gravityModifier = gravity;
        main.maxParticles = max;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = ps.emission;
        em.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                  new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0, 1) });
        col.color = g;

        if (grow != 1f)
        {
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, grow));
        }

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.material = Mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        ps.Play();
        return ps;
    }

    static readonly global::System.Collections.Generic.Dictionary<float, Material> blobMats = new global::System.Collections.Generic.Dictionary<float, Material>();
    static Mesh quad;

    // mekana sjena na tlu ispod predmeta. jedan materijal po prozirnosti, dijele ga svi (bez MaterialPropertyBlock-a)
    public static Transform Blob(Transform parent, float width, float length, float alpha = 0.55f)
    {
        if (!blobMats.TryGetValue(alpha, out var m) || m == null)
        {
            m = new Material(Resources.Load<Shader>("PeracinaBlob")) { enableInstancing = true };
            m.SetColor("_Color", new Color(0, 0, 0, alpha));
            blobMats[alpha] = m;
        }
        if (quad == null)
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);
        }
        var q = new GameObject("Blob shadow");
        q.AddComponent<MeshFilter>().sharedMesh = quad;
        var r = q.AddComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        q.transform.SetParent(parent, false);
        q.transform.localPosition = new Vector3(0, 0.012f, 0);
        q.transform.localRotation = Quaternion.Euler(90, 0, 0);
        q.transform.localScale = new Vector3(width, length, 1);
        return q.transform;
    }

    static Texture2D noiseTex;

    // tekstura suma za pod (umjesto racunanja suma u shaderu za svaki piksel). ponavlja se bez sava
    // r, g = fbm (4 oktave, 4 celije po teksturi), b = sitniji sum, a = nasumicno po pikselu
    public static Texture2D NoiseTexture()
    {
        if (noiseTex != null) return noiseTex;
        const int N = 256;
        var r = Fbm(N, 4, 4, 11);
        var g = Fbm(N, 4, 4, 23);
        var b = Fbm(N, 16, 2, 37);
        var rnd = new global::System.Random(5);
        var px = new Color32[N * N];
        for (int i = 0; i < px.Length; i++)
            px[i] = new Color32((byte)(r[i] * 255), (byte)(g[i] * 255), (byte)(b[i] * 255), (byte)rnd.Next(256));
        noiseTex = new Texture2D(N, N, TextureFormat.RGBA32, true, true)
        {
            name = "Ground noise",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Trilinear,
            anisoLevel = 4,
        };
        noiseTex.SetPixels32(px);
        noiseTex.Apply(true, true);
        return noiseTex;
    }

    static float[] Fbm(int n, int cells, int octaves, int seed)
    {
        var res = new float[n * n];
        float amp = 0.5f;
        for (int o = 0; o < octaves; o++, cells *= 2, amp *= 0.5f)
        {
            var rnd = new global::System.Random(seed + o * 101);
            var lat = new float[cells * cells];
            for (int i = 0; i < lat.Length; i++) lat[i] = (float)rnd.NextDouble();
            float step = cells / (float)n;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x * step, fy = y * step;
                    int x0 = (int)fx, y0 = (int)fy;
                    float tx = fx - x0, ty = fy - y0;
                    tx = tx * tx * (3 - 2 * tx);
                    ty = ty * ty * (3 - 2 * ty);
                    int x1 = (x0 + 1) % cells, y1 = (y0 + 1) % cells;
                    float a = Mathf.Lerp(lat[y0 * cells + x0], lat[y0 * cells + x1], tx);
                    float c = Mathf.Lerp(lat[y1 * cells + x0], lat[y1 * cells + x1], tx);
                    res[y * n + x] += Mathf.Lerp(a, c, ty) * amp;
                }
        }
        // rastegni na 0..1
        float mn = 1, mx = 0;
        foreach (var v in res) { mn = Mathf.Min(mn, v); mx = Mathf.Max(mx, v); }
        for (int i = 0; i < res.Length; i++) res[i] = (res[i] - mn) / Mathf.Max(mx - mn, 1e-4f);
        return res;
    }

    // n cestica iz tocke: up = brzina prema gore, spread = brzina u stranu, push = dodatni smjer
    // izduzene cestice u smjeru leta (kapljice izgledaju kao crtice, kao prava voda)
    public static void Stretch(ParticleSystem ps, float velocityScale, float lengthScale)
    {
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = velocityScale;
        r.lengthScale = lengthScale;
    }

    public static void Burst(ParticleSystem ps, Vector3 pos, int n, float up, float spread, Vector3 push = default(Vector3))
    {
        var e = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int k = 0; k < n; k++)
        {
            var side = Random.insideUnitCircle * spread;
            e.position = pos + new Vector3(Random.Range(-0.15f, 0.15f), 0.05f, Random.Range(-0.15f, 0.15f));
            e.velocity = new Vector3(side.x, Random.Range(up * 0.4f, up), side.y) + push;
            ps.Emit(e, 1);
        }
    }

    // zvuk perača: sum + brujanje motora, vrti se u krug
    static AudioClip washerClip, splatClip;
    public static AudioClip WasherLoop()
    {
        if (washerClip != null) return washerClip;
        int rate = 44100, n = rate * 2;
        var data = new float[n];
        float lp = 0, lp2 = 0;
        var rnd = new global::System.Random(7);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float white = (float)rnd.NextDouble() * 2f - 1f;
            lp += (white - lp) * 0.35f;
            lp2 += (lp - lp2) * 0.5f;
            float hiss = lp - lp2 * 0.6f;
            float hum = Mathf.Sin(2 * Mathf.PI * 110 * t) * 0.08f + Mathf.Sin(2 * Mathf.PI * 220 * t) * 0.03f;
            float wobble = 1f + 0.08f * Mathf.Sin(2 * Mathf.PI * 7 * t);
            data[i] = (hiss * 0.6f * wobble + hum) * 0.8f;
        }
        // glatki spoj kraja i pocetka
        int fade = rate / 20;
        for (int i = 0; i < fade; i++)
        {
            float w = i / (float)fade;
            data[n - fade + i] = data[n - fade + i] * (1 - w) + data[i] * w;
        }
        var clip = AudioClip.Create("washer", n, 1, rate, false);
        clip.SetData(data, 0);
        return washerClip = clip;
    }

    static AudioClip engineClip, beepClip, boomClip, rotorClip;
    static AudioClip whooshClip, windClip, musicClip, brakeClip, hydraulicClip, clangClip;

    static AudioClip Make(string name, float[] data)
    {
        var c = AudioClip.Create(name, data.Length, 1, 44100, false);
        c.SetData(data, 0);
        return c;
    }

    static AudioClip sirenClip, roarClip, rumbleClip, chimeClip, popClip, fanfareClip, breakClip;

    // meteor pada: hucanje koje raste + zvizduk koji pada
    public static AudioClip MeteorRoar()
    {
        if (roarClip != null) return roarClip;
        int rate = 44100, n = (int)(rate * 3.4f);
        var d = new float[n];
        var rnd = new global::System.Random(71);
        float lp = 0, lp2 = 0; double ph = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate, k = t / 3.4f;
            float w = (float)rnd.NextDouble() * 2f - 1f;
            lp += (w - lp) * Mathf.Lerp(0.02f, 0.18f, k);
            lp2 += (lp - lp2) * 0.5f;
            ph += (1800f - 1500f * k) / rate;
            float whistle = Mathf.Sin(2 * Mathf.PI * (float)(ph % 1.0)) * 0.12f * k;
            d[i] = Mathf.Clamp((lp2 * 3.5f + whistle) * Mathf.Lerp(0.15f, 1f, k * k), -1f, 1f);
        }
        return roarClip = Make("meteor roar", d);
    }

    // tutnjava dok meteor lebdi (petlja)
    public static AudioClip Rumble()
    {
        if (rumbleClip != null) return rumbleClip;
        int rate = 44100, n = rate * 2;
        var d = new float[n];
        var rnd = new global::System.Random(81);
        float lp = 0, lp2 = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float w = (float)rnd.NextDouble() * 2f - 1f;
            lp += (w - lp) * 0.015f;
            lp2 += (lp - lp2) * 0.05f;
            float crackle = rnd.NextDouble() < 0.0006 ? (float)rnd.NextDouble() * 0.6f : 0f;
            d[i] = (lp2 * 9f) * (0.75f + 0.25f * Mathf.Sin(2 * Mathf.PI * t * 1.5f)) + Mathf.Sin(2 * Mathf.PI * 42f * t) * 0.15f + crackle;
        }
        int fade = rate / 10;
        for (int i = 0; i < fade; i++) { float k = i / (float)fade; d[n - fade + i] = d[n - fade + i] * (1 - k) + d[i] * k; }
        return rumbleClip = Make("rumble", d);
    }

    // SAVED: svijetli zvoncici, arpeggio gore
    public static AudioClip Chime()
    {
        if (chimeClip != null) return chimeClip;
        int rate = 44100, n = (int)(rate * 2.2f);
        var d = new float[n];
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate, v = 0;
            for (int k = 0; k < notes.Length; k++)
            {
                float st = k * 0.09f;
                if (t < st) continue;
                float tt = t - st;
                v += (Mathf.Sin(2 * Mathf.PI * notes[k] * tt) + 0.4f * Mathf.Sin(2 * Mathf.PI * notes[k] * 2.01f * tt)) * Mathf.Exp(-tt * 2.2f) * 0.22f;
            }
            v += Mathf.Sin(2 * Mathf.PI * 2093f * t) * Mathf.Exp(-t * 6f) * 0.08f * (Mathf.Sin(t * 90f) > 0 ? 1 : 0);
            d[i] = Mathf.Clamp(v, -1f, 1f);
        }
        return chimeClip = Make("chime", d);
    }

    // kisa: sum koji se vrti u krug (sitne kapi + dublji sum)
    static AudioClip rainClip;
    public static AudioClip RainLoop()
    {
        if (rainClip != null) return rainClip;
        int rate = 44100, n = rate * 4;
        var d = new float[n];
        var rnd = new global::System.Random(77);
        float lp = 0, lp2 = 0;
        for (int i = 0; i < n; i++)
        {
            float w = (float)rnd.NextDouble() * 2f - 1f;
            lp += (w - lp) * 0.5f;
            lp2 += (w - lp2) * 0.04f;
            float drop = rnd.NextDouble() < 0.002 ? ((float)rnd.NextDouble() * 2f - 1f) * 0.6f : 0f;
            d[i] = (lp * 0.25f + lp2 * 0.9f + drop) * 0.6f;
        }
        int fade = rate / 5;
        for (int i = 0; i < fade; i++)
        {
            float w = i / (float)fade;
            d[n - fade + i] = d[n - fade + i] * (1 - w) + d[i] * w;
        }
        return rainClip = Make("rain", d);
    }

    // blato koje mlaz skida: dublji, pjeskoviti sum s pucketanjem (vrti se u krug ispod sistanja mlaza)
    static AudioClip gritClip;
    public static AudioClip MudGrit()
    {
        if (gritClip != null) return gritClip;
        int rate = 44100, n = rate * 2;
        var d = new float[n];
        var rnd = new global::System.Random(31);
        float lp = 0, bp = 0, crack = 0;
        for (int i = 0; i < n; i++)
        {
            float w = (float)rnd.NextDouble() * 2f - 1f;
            lp += (w - lp) * 0.18f;                 // srednje-niski sum
            bp += (lp - bp) * 0.05f;
            if (rnd.NextDouble() < 0.004) crack = ((float)rnd.NextDouble() * 2f - 1f) * 0.9f;
            crack *= 0.93f;
            float mod = 0.75f + 0.25f * Mathf.Sin(i * 2f * Mathf.PI * 7f / rate);
            d[i] = ((lp - bp) * 1.6f * mod + crack * 0.5f) * 0.55f;
        }
        int fade = rate / 10;
        for (int i = 0; i < fade; i++) { float k = i / (float)fade; d[n - fade + i] = d[n - fade + i] * (1 - k) + d[i] * k; }
        return gritClip = Make("grit", d);
    }

    // "ding" kad je parking mjesto cisto: zvono, dva tona
    static AudioClip dingClip;
    public static AudioClip Ding()
    {
        if (dingClip != null) return dingClip;
        int rate = 44100, n = (int)(rate * 1.1f);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float v = Mathf.Sin(2 * Mathf.PI * 1318.5f * t) * Mathf.Exp(-t * 5f) * 0.35f
                    + Mathf.Sin(2 * Mathf.PI * 1975.5f * t) * Mathf.Exp(-t * 7f) * 0.2f
                    + Mathf.Sin(2 * Mathf.PI * 3951f * t) * Mathf.Exp(-t * 18f) * 0.08f;
            float attack = Mathf.Clamp01(t / 0.004f);
            d[i] = Mathf.Clamp(v * attack, -1f, 1f);
        }
        return dingClip = Make("ding", d);
    }

    // kratki "tik" kad red uleti na ekranu s rezultatima
    static AudioClip tickClip;
    public static AudioClip Tick()
    {
        if (tickClip != null) return tickClip;
        int rate = 44100, n = (int)(rate * 0.12f);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float f = Mathf.Lerp(1800f, 900f, t / 0.12f);
            d[i] = (Mathf.Sin(2 * Mathf.PI * f * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * f * 2.5f * t) * 0.15f) * Mathf.Exp(-t * 45f);
        }
        return tickClip = Make("tick", d);
    }

    // vatromet: pucanj
    public static AudioClip Pop()
    {
        if (popClip != null) return popClip;
        int rate = 44100, n = (int)(rate * 0.9f);
        var d = new float[n];
        var rnd = new global::System.Random(91);
        float lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float w = (float)rnd.NextDouble() * 2f - 1f;
            lp += (w - lp) * 0.3f;
            float crack = w * Mathf.Exp(-t * 40f);
            float tail = lp * Mathf.Exp(-t * 5f) * 0.5f * (rnd.NextDouble() < 0.02 ? 1.6f : 1f);
            d[i] = Mathf.Clamp((crack + tail) * 0.8f, -1f, 1f);
        }
        return popClip = Make("pop", d);
    }

    // pobjeda: kratka fanfara
    public static AudioClip Fanfare()
    {
        if (fanfareClip != null) return fanfareClip;
        int rate = 44100, n = (int)(rate * 2.6f);
        var d = new float[n];
        float[][] chords = { new[] { 392f, 493.9f, 587.3f }, new[] { 392f, 493.9f, 587.3f }, new[] { 523.3f, 659.3f, 784f } };
        float[] starts = { 0f, 0.22f, 0.5f };
        float[] lens = { 0.18f, 0.22f, 2.0f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate, v = 0;
            for (int c = 0; c < chords.Length; c++)
            {
                float tt = t - starts[c];
                if (tt < 0 || tt > lens[c] + 0.4f) continue;
                float env = Mathf.Clamp01(tt * 40f) * (tt > lens[c] ? Mathf.Exp(-(tt - lens[c]) * 8f) : 1f) * Mathf.Exp(-tt * 0.6f);
                foreach (var f in chords[c])
                {
                    float x = (tt * f) % 1f;
                    v += ((x < 0.5f ? 1f : -1f) * 0.35f + Mathf.Sin(2 * Mathf.PI * f * tt) * 0.65f) * env * 0.12f;
                }
            }
            d[i] = Mathf.Clamp(v, -1f, 1f);
        }
        return fanfareClip = Make("fanfare", d);
    }

    // "puklo" kad netko zaprlja dok cekas pobjedu
    public static AudioClip Break()
    {
        if (breakClip != null) return breakClip;
        int rate = 44100, n = (int)(rate * 0.7f);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float f = 300f - 220f * (t / 0.7f);
            d[i] = Mathf.Sin(2 * Mathf.PI * f * t) * (t < 0.6f ? 1f : (0.7f - t) * 10f) * 0.4f * ((t * 8f) % 1f < 0.8f ? 1f : 0.3f);
        }
        return breakClip = Make("break", d);
    }

    // americka sirena: ton klizi gore-dolje (wail), 4 s petlja
    public static AudioClip Siren()
    {
        if (sirenClip != null) return sirenClip;
        int rate = 44100, n = rate * 4;
        var d = new float[n];
        double ph = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float sweep = 0.5f - 0.5f * Mathf.Cos(2 * Mathf.PI * t / 4f);   // 0..1..0, glatko se vrti u krug
            float f = 650f + 800f * sweep;
            ph += f / rate;
            float x = (float)(ph % 1.0);
            float tri = 4f * Mathf.Abs(x - 0.5f) - 1f;
            float sq = x < 0.5f ? 1f : -1f;
            d[i] = (tri * 0.7f + sq * 0.12f) * 0.45f;
        }
        return sirenClip = Make("siren", d);
    }

    // "fiuuu" kad kamera leti: sum koji se pojaca pa utisa, filtar se otvara
    public static AudioClip Whoosh()
    {
        if (whooshClip != null) return whooshClip;
        int rate = 44100, n = (int)(rate * 0.8f);
        var d = new float[n];
        var rnd = new global::System.Random(31);
        float lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float w = (float)rnd.NextDouble() * 2f - 1f;
            lp += (w - lp) * Mathf.Lerp(0.02f, 0.25f, Mathf.Sin(t * Mathf.PI));
            d[i] = lp * 2.2f * Mathf.Sin(t * Mathf.PI) * Mathf.Sin(t * Mathf.PI);
        }
        return whooshClip = Make("whoosh", d);
    }

    // vjetar, vrti se u krug
    public static AudioClip Wind()
    {
        if (windClip != null) return windClip;
        int rate = 44100, n = rate * 3;
        var d = new float[n];
        var rnd = new global::System.Random(41);
        float lp = 0, lp2 = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float w = (float)rnd.NextDouble() * 2f - 1f;
            lp += (w - lp) * 0.03f;
            lp2 += (lp - lp2) * 0.3f;
            float gust = 0.6f + 0.4f * Mathf.Sin(2 * Mathf.PI * t / 3f);
            d[i] = lp2 * 3f * gust;
        }
        int fade = rate / 10;
        for (int i = 0; i < fade; i++) { float k = i / (float)fade; d[n - fade + i] = d[n - fade + i] * (1 - k) + d[i] * k; }
        return windClip = Make("wind", d);
    }

    // kratka dramaticna petlja: bubanj "bum-bum" + bas, 120 bpm, 4 takta (8 s)
    public static AudioClip Music()
    {
        if (musicClip != null) return musicClip;
        int rate = 44100;
        float beat = 0.5f;
        int n = (int)(rate * beat * 16);
        var d = new float[n];
        float[] bass = { 55f, 55f, 65.4f, 49f };   // A, A, C, G
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            int b = (int)(t / beat);
            float tb = t - b * beat;
            // bubanj na svaki dobu, dupli udarac na 4. dobi
            float kick = Mathf.Sin(2 * Mathf.PI * (50f + 90f * Mathf.Exp(-tb * 30f)) * tb) * Mathf.Exp(-tb * 9f);
            if (b % 4 == 3 && tb > 0.25f) { float t2 = tb - 0.25f; kick += Mathf.Sin(2 * Mathf.PI * (50f + 90f * Mathf.Exp(-t2 * 30f)) * t2) * Mathf.Exp(-t2 * 10f); }
            // bas: pila kroz filtar, mijenja ton svaki takt
            float f = bass[(b / 4) % 4];
            float saw = 2f * ((t * f) % 1f) - 1f;
            float env = 0.6f + 0.4f * Mathf.Exp(-tb * 4f);
            // napetost: tihi visoki ton koji raste kroz petlju
            float riser = Mathf.Sin(2 * Mathf.PI * (440f + 220f * (t / (beat * 16))) * t) * 0.04f;
            d[i] = Mathf.Clamp(kick * 0.8f + saw * 0.18f * env + riser, -1f, 1f) * 0.8f;
        }
        return musicClip = Make("music", d);
    }

    // zracne kocnice kamiona: "pssssst"
    public static AudioClip AirBrake()
    {
        if (brakeClip != null) return brakeClip;
        int rate = 44100, n = (int)(rate * 0.9f);
        var d = new float[n];
        var rnd = new global::System.Random(51);
        float prev = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float w = (float)rnd.NextDouble() * 2f - 1f;
            float hp = w - prev; prev = w;                 // visoki sum
            float env = Mathf.Clamp01(t * 40f) * Mathf.Exp(-t * 3.5f);
            d[i] = hp * 0.5f * env;
        }
        return brakeClip = Make("airbrake", d);
    }

    // hidraulika: zujanje koje raste dok se sanduk dize
    public static AudioClip Hydraulic()
    {
        if (hydraulicClip != null) return hydraulicClip;
        int rate = 44100, n = (int)(rate * 1.2f);
        var d = new float[n];
        var rnd = new global::System.Random(61);
        float lp = 0, ph = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float f = 90f + 60f * (t / 1.2f);
            ph += f / rate;
            float w = (float)rnd.NextDouble() * 2f - 1f;
            lp += (w - lp) * 0.1f;
            float env = Mathf.Clamp01(t * 8f) * Mathf.Clamp01((1.2f - t) * 6f);
            float hum = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * ph)) * 0.15f + Mathf.Sin(4 * Mathf.PI * ph) * 0.1f;
            d[i] = (hum + lp * 0.4f) * env * 0.7f;
        }
        return hydraulicClip = Make("hydraulic", d);
    }

    // metalni "klang" (vrata helikoptera)
    public static AudioClip Clang()
    {
        if (clangClip != null) return clangClip;
        int rate = 44100, n = (int)(rate * 0.8f);
        var d = new float[n];
        float[] partials = { 340f, 910f, 1530f, 2270f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float v = 0;
            for (int k = 0; k < partials.Length; k++) v += Mathf.Sin(2 * Mathf.PI * partials[k] * t) * Mathf.Exp(-t * (5f + k * 3f)) / (k + 1);
            d[i] = v * 0.5f;
        }
        return clangClip = Make("clang", d);
    }

    // "flap flap" helikoptera: udarci lopatica + sum turbine, vrti se u krug
    public static AudioClip Rotor()
    {
        if (rotorClip != null) return rotorClip;
        int rate = 44100, n = rate * 2;
        var data = new float[n];
        float lp = 0, lp2 = 0;
        var rnd = new global::System.Random(21);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float white = (float)rnd.NextDouble() * 2f - 1f;
            lp += (white - lp) * 0.12f;
            lp2 += (white - lp2) * 0.6f;
            float ph = (t * 11f) % 1f;                       // 11 udaraca u sekundi (2 s = tocno 22, petlja bez skoka)
            float chop = Mathf.Exp(-ph * 18f);
            float turbine = Mathf.Sin(2 * Mathf.PI * 880 * t) * 0.03f + lp2 * 0.08f;
            data[i] = Mathf.Clamp(lp * 3f * (0.25f + chop) + turbine, -1f, 1f) * 0.8f;
        }
        rotorClip = AudioClip.Create("rotor", n, 1, rate, false);
        rotorClip.SetData(data, 0);
        return rotorClip;
    }

    // brujanje dizel motora, vrti se u krug
    public static AudioClip Engine()
    {
        if (engineClip != null) return engineClip;
        int rate = 44100, n = rate * 2;
        var data = new float[n];
        float lp = 0;
        var rnd = new global::System.Random(9);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float white = (float)rnd.NextDouble() * 2f - 1f;
            lp += (white - lp) * 0.05f;
            float firing = Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * 30f * t)), 6f);   // 30 Hz udarci motora
            data[i] = (firing * 0.5f + lp * 1.5f) * 0.6f + Mathf.Sin(2 * Mathf.PI * 60 * t) * 0.15f;
        }
        int fade = rate / 20;
        for (int i = 0; i < fade; i++) { float w = i / (float)fade; data[n - fade + i] = data[n - fade + i] * (1 - w) + data[i] * w; }
        engineClip = AudioClip.Create("engine", n, 1, rate, false);
        engineClip.SetData(data, 0);
        return engineClip;
    }

    // "bip" kad kamion ide unatrag
    public static AudioClip Beep()
    {
        if (beepClip != null) return beepClip;
        int rate = 44100, n = rate * 3 / 10;
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Clamp01(t * 200f) * Mathf.Clamp01((0.3f - t) * 60f);
            data[i] = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 1000 * t)) * 0.25f * env;
        }
        beepClip = AudioClip.Create("beep", n, 1, rate, false);
        beepClip.SetData(data, 0);
        return beepClip;
    }

    // duboki "bum" za eksploziju smeca
    public static AudioClip Boom()
    {
        if (boomClip != null) return boomClip;
        int rate = 44100, n = rate;
        var data = new float[n];
        float lp = 0;
        var rnd = new global::System.Random(13);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float white = (float)rnd.NextDouble() * 2f - 1f;
            lp += (white - lp) * 0.04f;
            float thump = Mathf.Sin(2 * Mathf.PI * (70 - 50 * t) * t) * Mathf.Exp(-t * 6f);
            data[i] = Mathf.Clamp((lp * 4f * Mathf.Exp(-t * 4f) + thump) * 0.9f, -1f, 1f);
        }
        boomClip = AudioClip.Create("boom", n, 1, rate, false);
        boomClip.SetData(data, 0);
        return boomClip;
    }

    // tup "splat" kad blato padne
    public static AudioClip Splat()
    {
        if (splatClip != null) return splatClip;
        int rate = 44100, n = rate / 3;
        var data = new float[n];
        float lp = 0;
        var rnd = new global::System.Random(3);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float white = (float)rnd.NextDouble() * 2f - 1f;
            lp += (white - lp) * 0.08f;
            float env = Mathf.Exp(-t * 14f);
            float thump = Mathf.Sin(2 * Mathf.PI * (90 - 120 * t) * t) * Mathf.Exp(-t * 20f);
            data[i] = (lp * 2.5f * env + thump * 0.8f) * 0.9f;
        }
        var clip = AudioClip.Create("splat", n, 1, rate, false);
        clip.SetData(data, 0);
        return splatClip = clip;
    }

    // izracunaj sve zvukove na ucitavanju, da prvi kamion / meteor / kisa ne zakoce igru
    public static void Prewarm()
    {
        WasherLoop(); Splat(); MeteorRoar(); Rumble(); Chime(); RainLoop(); MudGrit(); Ding(); Tick(); Pop(); Fanfare(); Break(); Siren();
        Whoosh(); Wind(); Music(); AirBrake(); Hydraulic(); Clang(); Rotor(); Engine(); Beep(); Boom();
    }
}
