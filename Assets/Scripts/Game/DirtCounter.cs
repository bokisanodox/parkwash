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

    public static void Outlined(Rect r, string text, GUIStyle st, Color fill, float alpha, float th)
    {
        var old = GUI.color;
        GUI.color = new Color(0, 0, 0, alpha);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f;
            GUI.Label(new Rect(r.x + Mathf.Cos(a) * th, r.y + Mathf.Sin(a) * th + th * 0.5f, r.width, r.height), text, st);
        }
        GUI.color = new Color(fill.r, fill.g, fill.b, fill.a * alpha);
        GUI.Label(r, text, st);
        GUI.color = old;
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
    float shown;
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

    public void Added(string who, float amount)
    {
        if (Board != null && who != LikesName) Board.AddDirt(who, (long)System.Math.Round(amount));
        punch = 1f;
        flashRed = 1f;
        Push(who, (long)System.Math.Round(amount), true);
    }

    public void Cleaned(string who, float amount)
    {
        if (string.IsNullOrEmpty(who)) { lastPlayerClean = Time.time; if (Board != null) Board.AddYou((long)System.Math.Round(amount)); return; }   // ti peres: samo zeleni brojac
        if (Board != null && who != LikesName) Board.AddClean(who, (long)System.Math.Round(amount));
        Push(who, (long)System.Math.Round(amount), false);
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
        float tw = markSt.CalcSize(new GUIContent("tikkit")).x;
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

    int lastShown = -1;
    string shownText = "";
    string ShownText()
    {
        int v = Mathf.RoundToInt(shown);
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

    public static string Fmt(float v) => Mathf.RoundToInt(v).ToString("N0", CultureInfo.InvariantCulture);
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
        float target = game.DirtLeft;
        shown = Mathf.Abs(target - shown) < 0.5f ? target : Mathf.Lerp(shown, target, 1f - Mathf.Exp(-8f * Time.deltaTime));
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

        float s = Hud.Begin(out float vw, out float vh);

        DrawSpots(s);

        var cfg = game.Settings;
        float z = Mathf.Clamp(cfg.counter_size, 10f, 300f) / 100f;
        float cx = vw * Mathf.Clamp01(cfg.counter_x / 100f);
        float top = vh * Mathf.Clamp01(cfg.counter_y / 100f);
        float w = vw * 2f;
        var col = CounterColor(cfg.counter_color);

        float yy = top;
        if (!string.IsNullOrEmpty(cfg.counter_title))
        {
            title.fontSize = Mathf.Max(8, Mathf.RoundToInt(64 * z));
            Hud.Outlined(new Rect(cx - w / 2, yy + 15 * z, w, 80 * z), cfg.counter_title, title, Color.white, 1f, 5f * z);
            yy += 70 * z;
        }
        float k = 1f + 0.18f * punch * punch;
        number.fontSize = Mathf.Max(8, Mathf.RoundToInt(160 * k * z));
        var numCol = Color.Lerp(col, Green, playerGreen);
        numCol = Color.Lerp(numCol, Red, flashRed * 0.8f);
        Hud.Outlined(new Rect(cx - w / 2, yy + 15 * z - 90 * z * (k - 1), w, 180 * k * z), ShownText(), number, numCol, 1f, 9f * k * z);
        float under = yy + 200f * z;

        // pobjede
        if ((game.Wins > 0 || game.WinGoal > 0) && cfg.show_wins)
        {
            small.fontSize = Mathf.Max(8, Mathf.RoundToInt(34 * z));
            Hud.Outlined(new Rect(cx - w / 2, under - 8 * z, w, 40 * z), "WINS " + game.WinsText, small, new Color(1f, 0.85f, 0.25f), 1f, 3f * z);
            under += 36 * z;
        }

        // traka lajkova: "LIKES = ADD 10K" i 2,263 / 5,000
        if (game.ShowLikes)
        {
            float bw = 460f * z, bh = 18f * z, by = under + 6f * z;
            float fill = Mathf.Clamp01(game.LikesNow / (float)game.LikesGoal);
            Hud.Box(new Rect(cx - bw / 2f - 3f * z, by - 3f * z, bw + 6f * z, bh + 6f * z), new Color(0.08f, 0.08f, 0.1f, 0.85f));
            if (fill > 0f) Hud.Box(new Rect(cx - bw / 2f, by, bw * fill, bh), new Color(1f, 0.9f, 0.15f, 1f));
            under = by + bh + 6f * z;
            small.fontSize = Mathf.Max(8, Mathf.RoundToInt(36 * z));
            string p1 = "LIKES", p2 = " = ", p3 = (game.LikesClean ? "CLEAN " : "ADD ") + Short(game.LikesDirt);
            float w1 = small.CalcSize(new GUIContent(p1)).x, w2 = small.CalcSize(new GUIContent(p2)).x, w3 = small.CalcSize(new GUIContent(p3)).x;
            float x = cx - (w1 + w2 + w3) / 2f, lh = 42f * z;
            Hud.Outlined(new Rect(x, under, w1, lh), p1, small, new Color(1f, 0.9f, 0.15f), 1f, 3f * z);
            Hud.Outlined(new Rect(x + w1, under, w2, lh), p2, small, Color.white, 1f, 3f * z);
            Hud.Outlined(new Rect(x + w1 + w2, under, w3, lh), p3, small, game.LikesClean ? Green : Red, 1f, 3f * z);
            under += 38f * z;
            Hud.Outlined(new Rect(cx - w / 2, under, w, lh), Fmt(game.LikesNow) + " / " + Fmt(game.LikesGoal), small, Color.white, 1f, 3f * z);
            under += 42f * z;
        }

        // TIKKIT natpis: crna kapsula, t logo + bijelo "tikkit". 5.5 s.
        // pojavi se kad je 45 s tisina (i 45 s od proslog puta), a najkasnije svakih 12 min (barem 5x na sat)
        bool feedOn = feed.Count > 0;
        if (feedOn) quietSince = Time.time;
        if (markStart < 0f)
        {
            bool quiet = !feedOn && Time.time - quietSince >= 45f && Time.time - markEnd >= 45f;
            bool overdue = Time.time - markLastStart >= 720f;
            if (quiet || overdue) { markStart = Time.time; markLastStart = Time.time; }
        }
        if (markStart >= 0f)
        {
            float t = Time.time - markStart;
            if (t > MarkTime) { markStart = -1f; markEnd = Time.time; quietSince = Time.time; }
            else Watermark(cx, feedOn ? under + 175f * z : under, z, Mathf.Clamp01(t / 0.4f) * Mathf.Clamp01((MarkTime - t) / 0.4f));
        }

        // gledatelj koji je upravo dodao ili ocistio
        if (feed.Count > 0 && feed[0].t0 >= 0f)
        {
            var f = feed[0];
            float life = feed.Count > 3 ? FeedFast : FeedTime;
            float t = Time.time - f.t0;
            float a = Mathf.Clamp01(t / 0.12f) * Mathf.Clamp01((life - t) / FeedFade);
            float pop = 1f + Mathf.Max(0f, 0.25f - t) * 1.6f + f.bump * 0.15f;
            amount.fontSize = Mathf.Max(8, Mathf.RoundToInt(84 * pop * z));
            Hud.Outlined(new Rect(cx - w / 2, under, w, 96 * z), (f.add ? "+" : "-") + Fmt(f.amount), amount, f.add ? Red : Green, a, 7f * z);
            float ph = 56f * z;
            nameSt.fontSize = Mathf.Max(8, Mathf.RoundToInt(46 * z));
            float nw = nameSt.CalcSize(new GUIContent(f.who)).x;
            float total = ph + 14f * z + nw;
            float x0 = cx - total / 2f, y0 = under + 100f * z;
            Hud.Pic(new Rect(x0, y0, ph, ph), f.who, pin, a);
            nameSt.alignment = TextAnchor.MiddleLeft;
            Hud.Outlined(new Rect(x0 + ph + 14f * z, y0, nw + 20, ph), f.who, nameSt, Color.white, a, 4f * z);
            nameSt.alignment = TextAnchor.MiddleCenter;
        }

        // turbo traka dolje na sredini
        float tl = game.TurboLeft;
        if (tl > 0f)
        {
            float bw = 520f, bh = 26f, bx = vw / 2 - bw / 2, by = vh - 150f;
            float fill = Mathf.Clamp01(tl / Mathf.Max(game.TurboTotal, 0.01f));
            Hud.Box(new Rect(bx - 4, by - 4, bw + 8, bh + 8), new Color(0, 0, 0, 0.6f));
            Hud.Box(new Rect(bx, by, bw * fill, bh), new Color(1f, 0.75f, 0.15f, 0.95f));
            string tt = "TURBO " + Mathf.CeilToInt(tl) + "s" + (string.IsNullOrEmpty(game.TurboBy) ? "" : "  thanks " + game.TurboBy + "!");
            small.fontSize = 44;
            Hud.Outlined(new Rect(0, by - 62, vw, 56), tt, small, new Color(1f, 0.85f, 0.25f), 1f, 4f);
        }

        if (game.Banner != "") Hud.Outlined(new Rect(0, vh / 2f - 60, vw, 120), game.Banner, banner, Cream, 1f, 8f);

        bool showKeys = cfg.show_controls;
#if UNITY_EDITOR
        showKeys = true;
#endif
        if (showKeys)
        {
            string keys = "WASD walk   SHIFT run   mouse look   hold LEFT CLICK wash   ESC free mouse";
#if UNITY_EDITOR
            keys += "      editor:  1 bag  2 robot  3 fire  4 truck  5 turbo  6 heli  7 reset  8 save  9 jail  0 free";
#endif
            Hud.Outlined(new Rect(25, vh - 50, vw, 30), keys, help, new Color(1, 1, 1, 0.8f), 0.8f, 2f);
        }

        GUI.matrix = Matrix4x4.identity;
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
