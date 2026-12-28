using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// zajednicko za sve natpise na ekranu: font, obrubljen tekst, profilna u krugu
public static class Hud
{
    static Font font;
    static bool fontTried;
    static Texture2D arrow;

    public static Font Font
    {
        get
        {
            if (!fontTried) { font = Resources.Load<Font>("CounterFont"); fontTried = true; }
            return font;
        }
    }

    public static GUIStyle Make(int size)
    {
        var st = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow, wordWrap = false };
        if (Font != null) st.font = Font;
        st.normal.textColor = Color.white;
        return st;
    }

    // slova se crtaju u samo par stalnih velicina i onda skaliraju: kad se velicina teksta animira (pop),
    // Unity ne mora svaki frame praviti nova slova (to je kocilo igru)
    static readonly int[] Sizes = { 16, 24, 36, 56, 84, 128, 190 };
    static int Fixed(int want)
    {
        foreach (int s in Sizes) if (want <= s) return s;
        return Sizes[Sizes.Length - 1];
    }

    public static void Outlined(Rect r, string text, GUIStyle st, Color fill, float alpha, float th)
    {
        if (string.IsNullOrEmpty(text) || alpha <= 0.004f) return;
        int want = Mathf.Max(1, st.fontSize), b = Fixed(want);
        float k = want / (float)b;
        var m = GUI.matrix;
        var old = GUI.color;
        st.fontSize = b;
        GUI.matrix = m * Matrix4x4.Translate(new Vector3(r.x, r.y, 0)) * Matrix4x4.Scale(new Vector3(k, k, 1));
        float w = r.width / k, h = r.height / k, o = th / k;
        if (th > 0f)
        {
            int n = th < 5f ? 4 : 8;          // tanak rub: 4 kopije su dovoljne
            GUI.color = new Color(0, 0, 0, alpha);
            for (int i = 0; i < n; i++)
            {
                float a = (i + (n == 4 ? 0.5f : 0f)) * Mathf.PI * 2f / n;
                GUI.Label(new Rect(Mathf.Cos(a) * o, Mathf.Sin(a) * o + o * 0.5f, w, h), text, st);
            }
        }
        GUI.color = new Color(fill.r, fill.g, fill.b, fill.a * alpha);
        GUI.Label(new Rect(0, 0, w, h), text, st);
        GUI.color = old;
        GUI.matrix = m;
        st.fontSize = want;
    }

    static readonly GUIContent tmp = new GUIContent();
    public static float Width(string text, GUIStyle st)
    {
        int want = Mathf.Max(1, st.fontSize), b = Fixed(want);
        st.fontSize = b;
        tmp.text = text;
        float w = st.CalcSize(tmp).x * want / b;
        st.fontSize = want;
        return w;
    }

    // smanji slova da tekst stane u maxW (duga imena, uspravni ekran)
    public static void Fit(string text, GUIStyle st, float maxW)
    {
        float w = Width(text, st);
        if (w > maxW) st.fontSize = Mathf.Max(10, Mathf.FloorToInt(st.fontSize * maxW / w));
    }

    // [profilna] tekst u sredini reda
    public static void PicLine(float vw, float y, float h, string who, string text, GUIStyle st, GUIStyle pin, Color col, float a, float th, float maxW)
    {
        bool pic = !string.IsNullOrEmpty(who);
        float pw = pic ? h + 12f : 0f;
        Fit(text, st, maxW - pw);
        float w = Width(text, st), x = vw / 2f - (w + pw) / 2f;
        if (pic) Pic(new Rect(x, y, h, h), who, pin, a);
        var al = st.alignment;
        st.alignment = TextAnchor.MiddleLeft;
        Outlined(new Rect(x + pw, y, w + 20f, h), text, st, col, a, th);
        st.alignment = al;
    }

    // redovi pri dnu ekrana (zatvor, turbo, obavijesti): svaki koji crta uzme sljedeci red, pa se nikad ne preklope
    static int stripFrame = -1;
    static float stripY, lastVh, used;
    // koliko su redovi pri dnu zauzeli u proslom frameu
    public static float StripUsed => Time.frameCount - stripFrame > 1 ? 0f : used;
    // drugo crtanje u istom frameu: kreni opet od dna
    public static void StripAgain() => stripFrame = -1;
    public static float Strip(float vh, float h)
    {
        if (Time.frameCount != stripFrame) { used = stripFrame == Time.frameCount - 1 ? lastVh - stripY : 0f; stripFrame = Time.frameCount; stripY = vh - 26f; }
        lastVh = vh;
        stripY -= h;
        return stripY;
    }

    // veliki natpisi na sredini (SAVE, HOLD, YOU WIN) stanu izmedju brojaca i redova pri dnu.
    // crta se u svojim koordinatama od y = top do y = bottom, funkcija ih smanji i pomakne u slobodan prostor
    public static float BeginZone(ParkingGame g, float top, float bottom, out float vw, out float vh, out float oy)
    {
        float s0 = Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height)) / 1080f;
        float w0 = Screen.width / s0, h0 = Screen.height / s0;
        float z0 = g.Counter != null ? g.Counter.ZoneTop : 40f, z1 = g.Counter != null ? g.Counter.ZoneBottom : h0 - 40f;
        float k = Mathf.Min(1f, Mathf.Min(w0 / 1150f, Mathf.Max(200f, z1 - z0) / (bottom - top)));
        float s = s0 * k;
        vw = Screen.width / s;
        vh = Screen.height / s;
        oy = (z0 + (z1 - z0 - (bottom - top) * k) * 0.5f) / k - top;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1)) * Matrix4x4.Translate(new Vector3(0, oy, 0));
        return s;
    }

    // profilna u krugu, ili krug u boji s prvim slovom (st = stil za slovo)
    public static void Pic(Rect r, string name, GUIStyle st, float alpha = 1f)
    {
        var old = GUI.color;
        GUI.color = new Color(1, 1, 1, alpha);
        var pic = ViewerTags.ShowPictures ? Viewers.Avatar(name) : null;
        if (pic != null) GUI.DrawTexture(r, pic);
        else
        {
            GUI.DrawTexture(r, Viewers.Letter(name));
            int fs = st.fontSize;
            st.fontSize = Mathf.Max(8, Mathf.RoundToInt(r.height * 0.55f));
            Outlined(r, Viewers.Initial(name), st, Color.white, alpha, r.height * 0.04f);
            st.fontSize = fs;
        }
        GUI.color = old;
    }

    // ekran u "virtualnim" pikselima: kraca strana prozora je 1080 (radi za polozeno i uspravno). vraca skalu
    public static float Begin(out float vw, out float vh)
    {
        float s = Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height)) / 1080f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        vw = Screen.width / s;
        vh = Screen.height / s;
        return s;
    }

    // za velike natpise na sredini (SAVE, HOLD, zatvor...): blok visok 1080 u sredini ekrana, smanjen ako je ekran preuzak.
    // oy = koliko je blok pomaknut dolje (za stvari preko cijelog ekrana: Rect(0, -oy, vw, vh))
    public static float BeginCenter(out float vw, out float vh, out float oy)
    {
        float s0 = Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height)) / 1080f;
        float k = Mathf.Min(1f, (Screen.width / s0) / 1150f);
        float s = s0 * k;
        vw = Screen.width / s;
        vh = Screen.height / s;
        oy = (vh - 1080f) / 2f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1)) * Matrix4x4.Translate(new Vector3(0, oy, 0));
        return s;
    }

    public static void Box(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    // zuta strelica prema dolje s crnim rubom
    public static Texture2D Arrow
    {
        get
        {
            if (arrow != null) return arrow;
            const int N = 64;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    // trokut: vrh dolje (y = 0 je dolje u teksturi)
                    float fy = y / (float)(N - 1), half = fy * 0.5f, dx = Mathf.Abs(x / (float)(N - 1) - 0.5f);
                    float inside = half - dx;                // > 0 unutra
                    float top = 0.95f - fy;                  // gornji rub
                    float e = Mathf.Min(inside, top);
                    if (e < 0) { px[y * N + x] = new Color32(0, 0, 0, 0); continue; }
                    px[y * N + x] = e < 0.07f ? new Color32(0, 0, 0, 255) : new Color32(255, 215, 40, 255);
                }
            arrow = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            arrow.SetPixels32(px);
            arrow.Apply(false, true);
            return arrow;
        }
    }
}

// veliki DIRT LEFT brojac gore na sredini.
// dok peres: brojac postane zelen (bez brojeva po ekranu).
// gledatelji: ispod brojaca "+1,000" (crveno) ili "-1,000" (zeleno), a ispod profilna i ime.
// vise odjednom: idu u red, a ista osoba se zbraja
public class DirtCounter : MonoBehaviour
{
    static readonly Color Cream = new Color(1f, 0.96f, 0.72f);
    public static readonly Color Red = new Color(1f, 0.42f, 0.36f);
    public static readonly Color Green = new Color(0.35f, 1f, 0.42f);

    class Feed { public string who; public long amount; public bool add; public float t0, bump; }
    readonly List<Feed> feed = new List<Feed>();
    const float FeedTime = 1.8f, FeedFast = 0.9f, FeedFade = 0.25f;

    ParkingGame game;
    double shown;
    GUIStyle title, number, amount, nameSt, banner, help, small, pin;
    float punch, flashRed, playerGreen, lastPlayerClean = -10f;
    readonly List<Vector3> spots = new List<Vector3>();
    float nextSpots;

    public void Init(ParkingGame g)
    {
        game = g;
        shown = g.DirtLeft;
        Board = gameObject.AddComponent<Leaderboard>();
        Board.Init(g);
    }

    public Leaderboard Board { get; private set; }

    public const string LikesName = "LIKES";

    public void Added(string who, long amount)
    {
        if (Board != null && who != LikesName) Board.AddDirt(who, amount);
        punch = 1f;
        flashRed = 1f;
        Push(who, amount, true);
    }

    public void Cleaned(string who, long amount)
    {
        if (string.IsNullOrEmpty(who)) { lastPlayerClean = Time.time; if (Board != null) Board.AddYou(amount); return; }   // ti peres: samo zeleni brojac
        if (Board != null && who != LikesName) Board.AddClean(who, amount);
        Push(who, amount, false);
    }

    // TIKKIT natpis (vidi OnGUI)
    const float MarkTime = 5.5f;
    float quietSince, markStart = -1f, markEnd = -999f, markLastStart;
    Texture2D logo;
    GUIStyle markSt;
    public void Activity() => quietSince = Time.time;

    void Watermark(float cx, float y, float z, float a)
    {
        if (a <= 0f) return;
        if (logo == null) logo = Resources.Load<Texture2D>("TikkitLogo");
        if (markSt == null) { markSt = Hud.Make(40); markSt.alignment = TextAnchor.MiddleLeft; }
        markSt.fontSize = Mathf.Max(8, Mathf.RoundToInt(40 * z));
        float tw = Hud.Width("tikkit", markSt);
        float h = 62f * z, ls = 48f * z, pad = 18f * z, gap = 6f * z;
        float w = pad + ls + gap + tw + pad * 1.2f;
        var pill = new Rect(cx - w / 2f, y + 4f * z, w, h);
        GUI.DrawTexture(pill, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(0f, 0f, 0f, 0.55f * a), 0f, h / 2f);
        var old = GUI.color;
        if (logo != null) { GUI.color = new Color(1, 1, 1, 0.95f * a); GUI.DrawTexture(new Rect(pill.x + pad, pill.y + (h - ls) / 2f, ls, ls), logo); }
        GUI.color = new Color(1, 1, 1, 0.92f * a);
        GUI.Label(new Rect(pill.x + pad + ls + gap, pill.y, tw + pad, h), "tikkit", markSt);
        GUI.color = old;
    }

    void Push(string who, long amount, bool add)
    {
        quietSince = Time.time;
        if (string.IsNullOrEmpty(who) || amount <= 0) return;
        foreach (var f in feed)
            if (f.who == who && f.add == add)
            {
                f.amount += amount;
                f.bump = 1f;
                if (f == feed[0] && f.t0 >= 0f) f.t0 = Mathf.Max(f.t0, Time.time - FeedTime * 0.4f);   // jos malo ostane
                return;
            }
        feed.Add(new Feed { who = who, amount = amount, add = add, t0 = -1f });
        Viewers.Avatar(who);   // krene skidati
        if (feed.Count > 30) feed.RemoveAt(1);
    }

    long lastShown = -1;
    string shownText = "";
    string ShownText()
    {
        long v = (long)System.Math.Round(shown);
        if (v != lastShown) { lastShown = v; shownText = v.ToString("N0", CultureInfo.InvariantCulture); }
        return shownText;
    }

    static Color CounterColor(string id)
    {
        switch (id)
        {
            case "white": return Color.white;
            case "yellow": return new Color(1f, 0.85f, 0.1f);
            case "green": return new Color(0.4f, 1f, 0.45f);
            case "cyan": return new Color(0.3f, 0.9f, 1f);
            case "pink": return new Color(1f, 0.45f, 0.8f);
            case "orange": return new Color(1f, 0.6f, 0.15f);
            case "red": return new Color(1f, 0.3f, 0.25f);
            default: return Cream;
        }
    }

    public static string Fmt(double v) => System.Math.Round(v).ToString("N0", CultureInfo.InvariantCulture);
    public static string Fmt(long v) => v.ToString("N0", CultureInfo.InvariantCulture);
    // kratko: 10K, 1.5M
    public static string Short(long v)
    {
        if (v >= 1000000) return (v / 1000000f).ToString(v % 1000000 == 0 ? "0" : "0.#", CultureInfo.InvariantCulture) + "M";
        if (v >= 1000) return (v / 1000f).ToString(v % 1000 == 0 ? "0" : "0.#", CultureInfo.InvariantCulture) + "K";
        return v.ToString(CultureInfo.InvariantCulture);
    }

    void Update()
    {
        if (game == null) return;
        double target = game.DirtLeft;
        shown = System.Math.Abs(target - shown) < 0.5 ? target : shown + (target - shown) * (1f - Mathf.Exp(-8f * Time.deltaTime));
        punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * 4f);
        flashRed = Mathf.MoveTowards(flashRed, 0f, Time.deltaTime * 2.5f);
        playerGreen = Mathf.MoveTowards(playerGreen, Time.time - lastPlayerClean < 0.6f ? 1f : 0f, Time.deltaTime * 5f);

        // red: prvi stoji FeedTime (kraci ako ih ceka puno), pa ide sljedeci
        if (feed.Count > 0)
        {
            var f = feed[0];
            if (f.t0 < 0f) f.t0 = Time.time;
            float life = feed.Count > 3 ? FeedFast : FeedTime;
            if (Time.time - f.t0 > life) feed.RemoveAt(0);
            foreach (var x in feed) x.bump = Mathf.MoveTowards(x.bump, 0f, Time.deltaTime * 4f);
        }

        // kad ostane malo, pokazi gdje je jos prljavo
        if (Time.time > nextSpots)
        {
            nextSpots = Time.time + 1f;
            spots.Clear();
            if (game.DirtLeft > 0 && game.DirtLeft <= 2500) game.DirtySpots(spots, 6);
        }
    }

    void Awake() => useGUILayout = false;

    void OnGUI()
    {
        if (game == null || Event.current.type != EventType.Repaint) return;
        if (title == null)
        {
            title = Hud.Make(64);
            number = Hud.Make(160);
            amount = Hud.Make(84);
            nameSt = Hud.Make(46);
            banner = Hud.Make(96);
            small = Hud.Make(34);
            pin = Hud.Make(30);
            help = Hud.Make(20);
            help.alignment = TextAnchor.LowerLeft;
        }

        if (drawn == Time.frameCount) Hud.StripAgain();
        drawn = Time.frameCount;
        if (game.ResultsUp) return;              // rezultati su preko cijelog ekrana
        float s = Hud.Begin(out float vw, out float vh);
        bool film = game.Cut != null && game.Cut.Playing;

        if (!film) DrawSpots(s);

        var cfg = game.Settings;
        float z = Mathf.Clamp(cfg.counter_size, 10f, 300f) / 100f;
        float cx = vw * Mathf.Clamp01(cfg.counter_x / 100f);
        float w = vw * 2f;
        var col = CounterColor(cfg.counter_color);
        bool hasTitle = !string.IsNullOrEmpty(cfg.counter_title);
        bool wins = (game.Wins > 0 || game.WinGoal > 0) && cfg.show_wins;
        bool saved = game.Shields > 0 || game.Keys > 0;

        // koliko je sve visoko; ako je brojac dolje, podigni ga da stane do dna
        float stack = ((hasTitle ? 70f : 0f) + 200f + (wins ? 36f : 0f) + (saved ? 38f : 0f) + (game.ShowLikes ? 110f : 0f)) * z;
        bool low = cfg.counter_y > 50f;
        float top = vh * Mathf.Clamp01(cfg.counter_y / 100f);
        if (top + stack > vh - 20f) top = Mathf.Max(0f, vh - 20f - stack);
        float feedH = 170f * z;
        // slobodan prostor za velike natpise na sredini
        ZoneTop = low ? 40f : top + stack + 8f;
        reserve = Mathf.MoveTowards(reserve, Mathf.Max(215f, Hud.StripUsed + 14f), Time.deltaTime * 600f);
        ZoneBottom = low ? top - 20f : vh - reserve;
        FeedBottom = low ? 60f : top + stack + feedH;

        float yy = top;
        if (hasTitle)
        {
            title.fontSize = Mathf.RoundToInt(64 * z);
            Hud.Outlined(new Rect(cx - w / 2, yy + 15 * z, w, 80 * z), cfg.counter_title, title, Color.white, 1f, 5f * z);
            yy += 70 * z;
        }
        float k = 1f + 0.18f * punch * punch;
        number.fontSize = Mathf.RoundToInt(160 * k * z);
        var numCol = Color.Lerp(col, Green, playerGreen);
        numCol = Color.Lerp(numCol, Red, flashRed * 0.8f);
        Hud.Outlined(new Rect(cx - w / 2, yy + 15 * z - 90 * z * (k - 1), w, 180 * k * z), ShownText(), number, numCol, 1f, 9f * k * z);
        float under = yy + 200f * z;

        // pobjede
        if (wins)
        {
            small.fontSize = Mathf.RoundToInt(34 * z);
            Hud.Outlined(new Rect(cx - w / 2, under - 8 * z, w, 40 * z), "WINS " + game.WinsText, small, new Color(1f, 0.85f, 0.25f), 1f, 3f * z);
            under += 36 * z;
        }
        // spremljeni SAVE i UNJAIL gledalaca (stigli kad nije bilo meteora / zatvora)
        if (saved)
        {
            small.fontSize = Mathf.RoundToInt(34 * z);
            string t = (game.Shields > 0 ? "SHIELD x" + game.Shields : "") + (game.Shields > 0 && game.Keys > 0 ? "    " : "") + (game.Keys > 0 ? "KEY x" + game.Keys : "");
            Hud.Outlined(new Rect(cx - w / 2, under - 6 * z, w, 40 * z), t, small, new Color(0.45f, 0.95f, 1f), 1f, 3f * z);
            under += 38 * z;
        }

        // traka lajkova: "LIKES = ADD 10K" i 2,263 / 5,000
        if (game.ShowLikes)
        {
            float bw = 460f * z, bh = 18f * z, by = under + 6f * z;
            float fill = Mathf.Clamp01(game.LikesNow / (float)game.LikesGoal);
            Hud.Box(new Rect(cx - bw / 2f - 3f * z, by - 3f * z, bw + 6f * z, bh + 6f * z), new Color(0.08f, 0.08f, 0.1f, 0.85f));
            if (fill > 0f) Hud.Box(new Rect(cx - bw / 2f, by, bw * fill, bh), new Color(1f, 0.9f, 0.15f, 1f));
            under = by + bh + 6f * z;
            small.fontSize = Mathf.RoundToInt(36 * z);
            string p1 = "LIKES = ", p3 = (game.LikesClean ? "CLEAN " : "ADD ") + Short(game.LikesDirt);
            float w1 = Hud.Width(p1, small), w3 = Hud.Width(p3, small);
            float x = cx - (w1 + w3) / 2f, lh = 42f * z;
            Hud.Outlined(new Rect(x, under, w1, lh), p1, small, new Color(1f, 0.9f, 0.15f), 1f, 3f * z);
            Hud.Outlined(new Rect(x + w1, under, w3, lh), p3, small, game.LikesClean ? Green : Red, 1f, 3f * z);
            under += 38f * z;
            if (game.LikesNow != likesSeen || likesText.Length == 0) { likesSeen = game.LikesNow; likesText = Fmt(game.LikesNow) + " / " + Fmt(game.LikesGoal); }
            Hud.Outlined(new Rect(cx - w / 2, under, w, lh), likesText, small, Color.white, 1f, 3f * z);
            under += 42f * z;
        }

        // kut dolje lijevo: veza s Tikkitom, pomoc za prvi put
        Corner(vw, vh);

        // TIKKIT natpis: crna kapsula, t logo + bijelo "tikkit". 5.5 s.
        // pojavi se kad je 45 s tisina (i 45 s od proslog puta), a najkasnije svakih 12 min (barem 5x na sat)
        bool feedOn = feed.Count > 0, center = game.CenterBusy;
        if (feedOn) quietSince = Time.time;
        if (markStart < 0f)
        {
            bool quiet = !feedOn && Time.time - quietSince >= 45f && Time.time - markEnd >= 45f;
            bool overdue = Time.time - markLastStart >= 720f;
            if ((quiet || overdue) && !center && !film) { markStart = Time.time; markLastStart = Time.time; }
        }
        if (markStart >= 0f)
        {
            float t = Time.time - markStart;
            if (t > MarkTime) { markStart = -1f; markEnd = Time.time; quietSince = Time.time; }
            else if (!center && !film) Watermark(cx, low ? top - 75f * z : feedOn ? under + 175f * z : under, z, Mathf.Clamp01(t / 0.4f) * Mathf.Clamp01((MarkTime - t) / 0.4f));
        }

        // turbo: traka pri dnu
        float tl = game.TurboLeft;
        if (tl > 0f && !film)
        {
            float bw = 520f, bx = vw / 2 - bw / 2, y = Hud.Strip(vh, 88f);
            float fill = Mathf.Clamp01(tl / Mathf.Max(game.TurboTotal, 0.01f));
            small.fontSize = 44;
            string tt = "TURBO " + Mathf.CeilToInt(tl) + "s" + (string.IsNullOrEmpty(game.TurboBy) ? "" : "  thanks " + game.TurboBy + "!");
            Hud.Fit(tt, small, vw - 60f);
            Hud.Outlined(new Rect(0, y, vw, 50), tt, small, new Color(1f, 0.85f, 0.25f), 1f, 4f);
            Hud.Box(new Rect(bx - 4, y + 54, bw + 8, 28), new Color(0, 0, 0, 0.6f));
            Hud.Box(new Rect(bx, y + 58, bw * fill, 20), new Color(1f, 0.75f, 0.15f, 0.95f));
        }

        // gledatelj koji je upravo dodao ili ocistio. ispod brojaca; dok je na sredini SAVE ili HOLD, u jednom redu pri dnu
        if (feed.Count > 0 && feed[0].t0 >= 0f)
        {
            var f = feed[0];
            float life = feed.Count > 3 ? FeedFast : FeedTime;
            float t = Time.time - f.t0;
            float a = Mathf.Clamp01(t / 0.12f) * Mathf.Clamp01((life - t) / FeedFade);
            string amt = (f.add ? "+" : "-") + Fmt(f.amount);
            var fc = f.add ? Red : Green;
            if (center)
            {
                if (!film) { nameSt.fontSize = 46; Hud.PicLine(vw, Hud.Strip(vh, 60f), 54f, f.who, f.who + "  " + amt, nameSt, pin, fc, a, 4f, vw - 60f); }
            }
            else
            {
                float fy = low ? top - feedH : under;
                float pop = 1f + Mathf.Max(0f, 0.25f - t) * 1.6f + f.bump * 0.15f;
                amount.fontSize = Mathf.RoundToInt(84 * pop * z);
                Hud.Outlined(new Rect(cx - w / 2, fy, w, 96 * z), amt, amount, fc, a, 7f * z);
                nameSt.fontSize = Mathf.RoundToInt(46 * z);
                var m = GUI.matrix;
                GUI.matrix = m * Matrix4x4.Translate(new Vector3(cx - vw / 2f, 0, 0));
                Hud.PicLine(vw, fy + 100f * z, 56f * z, f.who, f.who, nameSt, pin, Color.white, a, 4f * z, vw * 0.8f);
                GUI.matrix = m;
            }
        }

        // obavijest preko sredine; dok je sredina zauzeta, u redu pri dnu
        string bn = game.Banner;
        if (bn != "" && !film)
        {
            if (center) { banner.fontSize = 48; Hud.Fit(bn, banner, vw - 60f); Hud.Outlined(new Rect(0, Hud.Strip(vh, 62f), vw, 58), bn, banner, Cream, 1f, 5f); }
            else { banner.fontSize = 96; Hud.Fit(bn, banner, vw - (vh > vw ? 320f : 340f)); Hud.Outlined(new Rect(0, vh * 0.5f - 60, vw, 120), bn, banner, Cream, 1f, 8f); }
        }

        GUI.matrix = Matrix4x4.identity;
    }

    // slobodan prostor na sredini i dno mjesta za +/- obavijesti (za ostale dijelove ekrana)
    public float ZoneTop { get; private set; } = 280f;
    public float ZoneBottom { get; private set; } = 840f;
    public float FeedBottom { get; private set; } = 400f;
    float reserve = 215f;
    int drawn = -1;
    long likesSeen = -1;
    string likesText = "";
    float connectedAt = -1f, clickAt = -1f;
    bool everConnected;
    static float helpUntil = -1f;

    void Corner(float vw, float vh)
    {
        // Tikkit nije spojen: mala oznaka, tek nakon 8 s (spajanje traje malo)
        if (Tikkit.Connected) { connectedAt = Time.unscaledTime; everConnected = true; }
        else if (connectedAt < 0f) connectedAt = Time.unscaledTime;
        string t = "";
        var c = new Color(1f, 0.6f, 0.45f);
        if (!Tikkit.Connected && Time.unscaledTime - connectedAt > 8f) t = everConnected ? "TIKKIT DISCONNECTED, RECONNECTING..." : "WAITING FOR TIKKIT... START THE GAME FROM TIKKIT";
        // klik za igranje: mali tekst u kutu, ne preko sredine streama
        bool free = Cursor.lockState != CursorLockMode.Locked && !PauseMenu.IsOpen;
        if (!free) clickAt = -1f; else if (clickAt < 0f) clickAt = Time.unscaledTime;
        if (free && Time.unscaledTime - clickAt < 6f) { t = "CLICK THE GAME TO PLAY"; c = Color.white; }
        // prvi put na ovom racunalu: kako se igra
        if (helpUntil < 0f)
        {
            helpUntil = PlayerPrefs.GetInt("pw_help", 0) == 0 ? Time.unscaledTime + 25f : 0f;
            PlayerPrefs.SetInt("pw_help", 1);
        }
        bool keys = game.Settings.show_controls || Time.unscaledTime < helpUntil;
        if (keys && t == "") { t = "WASD WALK   SHIFT RUN   HOLD LEFT CLICK TO WASH   ESC MENU"; c = Color.white; }
        if (t == "") return;
        float y = vh > vw ? Hud.Strip(vh, 34f) : vh - 38f;
        help.fontSize = 24;
        help.alignment = TextAnchor.MiddleLeft;
        Hud.Fit(t, help, vw - 48f);
        Hud.Outlined(new Rect(24, y, vw - 48f, 32), t, help, c, 0.9f, 2.5f);
    }

    // zute strelice iznad zadnjih prljavih mjesta
    void DrawSpots(float s)
    {
        if (spots.Count == 0) return;
        var cam = Cutscene.ActiveCam != null ? Cutscene.ActiveCam : Camera.main;
        if (cam == null) return;
        float bob = Mathf.Sin(Time.time * 5f) * 6f;
        foreach (var p in spots)
        {
            var sp = cam.WorldToScreenPoint(p + Vector3.up * 1.0f);
            if (sp.z <= 0) continue;
            float x = sp.x / s, y = (Screen.height - sp.y) / s;
            float d = Mathf.Clamp(900f / Mathf.Max(sp.z, 1f), 22f, 56f);
            GUI.DrawTexture(new Rect(x - d / 2, y - d + bob, d, d), Hud.Arrow);
        }
    }
}
