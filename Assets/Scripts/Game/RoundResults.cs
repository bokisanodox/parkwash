using System.Collections.Generic;
using UnityEngine;

// ekran na kraju runde (poslije YOU WIN): lijevo top 5 koji su pomogli (zeleno), desno top 5 koji su prljali (crveno),
// u sredini brojke, dolje "NEW DAY IN n". 1 zlato, 2 srebro, 3 bronca; prvi ima krunu i sjaj oko profilne.
// crta se u "dizajnu" 1920x1080 koji se smanji da stane u svaki prozor (i uspravni)
public class RoundResults : MonoBehaviour
{
    public class Snapshot
    {
        public List<KeyValuePair<string, long>> helpers, dirty;
        public long dirtAdded, youCleaned, chatCleaned;
        public float seconds;
        public int round, wins;
        public string winsText;
        public bool showWins;
    }

    // polozeno 1920x1080, uspravno (TikTok) 1080x1920: poseban raspored, ne umanjena slika
    float W = 1920f, H = 1080f;
    static readonly Color Green = new Color(0.275f, 1f, 0.416f);
    static readonly Color Red = new Color(1f, 0.314f, 0.314f);
    static readonly Color Gold = new Color(1f, 0.847f, 0.29f);
    static readonly Color Silver = new Color(0.725f, 0.788f, 0.851f);
    static readonly Color Bronze = new Color(0.878f, 0.588f, 0.353f);
    static readonly Color Grey = new Color(0.56f, 0.6f, 0.58f);
    static readonly Color Ink = new Color(0.043f, 0.102f, 0.055f);

    Snapshot data;
    float shownAt, until;
    int ticked;
    GUIStyle center, left, right, small;
    static Texture2D crown;

    public bool Showing => data != null;

    public void Show(Snapshot s, float seconds)
    {
        data = s;
        shownAt = Time.time;
        until = Time.time + seconds;
        ticked = 0;
        var eye = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
        AudioSource.PlayClipAtPoint(Fx.Whoosh(), eye, 0.9f);
        AudioSource.PlayClipAtPoint(Fx.Chime(), eye, 0.7f);
    }

    public void Hide() => data = null;
    public float Left => data == null ? 0f : Mathf.Max(0f, until - Time.time);

    void Awake() => useGUILayout = false;

    void Update()
    {
        if (data == null) return;
        // svaki red koji uleti kratko kvrcne
        int rows = Mathf.Max(data.helpers.Count, data.dirty.Count);
        int due = Mathf.Clamp(Mathf.FloorToInt((Time.time - shownAt - 0.35f) / 0.12f) + 1, 0, rows);
        if (due > ticked)
        {
            ticked = due;
            var eye = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            AudioSource.PlayClipAtPoint(Fx.Tick(), eye, 0.5f);
        }
    }

    GUIStyle Style(int size, TextAnchor a)
    {
        var st = Hud.Make(size);
        st.alignment = a;
        return st;
    }

    void OnGUI()
    {
        if (data == null || Event.current.type != EventType.Repaint) return;
        GUI.depth = -20;   // preko brojaca i ljestvice
        if (center == null) { center = Style(44, TextAnchor.MiddleCenter); left = Style(36, TextAnchor.MiddleLeft); right = Style(36, TextAnchor.MiddleRight); small = Style(28, TextAnchor.MiddleCenter); }

        float t = Time.time - shownAt;
        float fade = Mathf.Clamp01(t / 0.3f);

        // zatamni cijeli ekran
        GUI.matrix = Matrix4x4.identity;
        Hud.Box(new Rect(0, 0, Screen.width, Screen.height), new Color(0.024f, 0.047f, 0.031f, 0.62f * fade));

        bool tall = Screen.height > Screen.width * 1.05f;
        W = tall ? 1080f : 1920f; H = tall ? 1920f : 1080f;
        float s = Mathf.Min(Screen.width / W, Screen.height / H);
        float ox = (Screen.width / s - W) / 2f, oy = (Screen.height / s - H) / 2f;
        float pop = t < 0.3f ? Mathf.Lerp(0.85f, 1f, EaseOut(t / 0.3f)) : 1f;
        GUI.matrix = Matrix4x4.Translate(new Vector3(Screen.width / 2f, Screen.height / 2f, 0))
                   * Matrix4x4.Scale(new Vector3(s * pop, s * pop, 1))
                   * Matrix4x4.Translate(new Vector3(-W / 2f, -H / 2f, 0));
        var old = GUI.color;

        if (tall) { Tall(t, fade); GUI.color = old; GUI.matrix = Matrix4x4.identity; return; }

        // naslov
        center.fontSize = 132;
        Hud.Outlined(new Rect(0, 50, W, 150), "PARKING CLEAN!", center, Green, fade, 6f);
        center.fontSize = 44;
        int m = Mathf.FloorToInt(data.seconds / 60f), sec = Mathf.FloorToInt(data.seconds % 60f);
        Hud.Outlined(new Rect(0, 192, W, 56), "ROUND " + data.round + "  ·  " + m + ":" + sec.ToString("00"), center, Color.white, fade, 3f);

        // dvije liste
        List(new Rect(110, 300, 640, 560), "TOP HELPERS", data.helpers, Green, new Color(0.03f, 0.08f, 0.043f, 0.85f), false, t, fade);
        List(new Rect(1170, 300, 640, 560), "TOP DIRTY", data.dirty, Red, new Color(0.1f, 0.03f, 0.03f, 0.85f), true, t, fade);

        // brojke u sredini
        float y = data.showWins ? 306f : 381f;
        float k = Count(t, 0.4f);
        Stat(ref y, "DIRT ADDED", DirtCounter.Fmt((long)(data.dirtAdded * k)), Red, fade, data.showWins);
        Stat(ref y, "YOU CLEANED", DirtCounter.Fmt((long)(data.youCleaned * k)), Color.white, fade, data.showWins);
        Stat(ref y, "CHAT CLEANED", DirtCounter.Fmt((long)(data.chatCleaned * k)), Green, fade, data.showWins);
        if (data.showWins) Stat(ref y, "WINS", data.winsText ?? data.wins.ToString(), Gold, fade, true);

        NewDay(905f, fade);

        GUI.color = old;
        GUI.matrix = Matrix4x4.identity;
    }

    // uspravno: naslov, brojke 2x2, pa dvije liste jedna ispod druge preko cijele sirine
    void Tall(float t, float fade)
    {
        center.fontSize = 128;
        Hud.Fit("PARKING CLEAN!", center, 980f);
        Hud.Outlined(new Rect(0, 90, W, 150), "PARKING CLEAN!", center, Green, fade, 6f);
        center.fontSize = 46;
        int m = Mathf.FloorToInt(data.seconds / 60f), sec = Mathf.FloorToInt(data.seconds % 60f);
        Hud.Outlined(new Rect(0, 236, W, 56), "ROUND " + data.round + "  ·  " + m + ":" + sec.ToString("00"), center, Color.white, fade, 3f);
        float k = Count(t, 0.4f);
        Box(new Rect(60, 316, 470, 124), "DIRT ADDED", DirtCounter.Fmt((long)(data.dirtAdded * k)), Red, fade);
        Box(new Rect(550, 316, 470, 124), "YOU CLEANED", DirtCounter.Fmt((long)(data.youCleaned * k)), Color.white, fade);
        Box(new Rect(data.showWins ? 60 : 305, 456, 470, 124), "CHAT CLEANED", DirtCounter.Fmt((long)(data.chatCleaned * k)), Green, fade);
        if (data.showWins) Box(new Rect(550, 456, 470, 124), "WINS", data.winsText ?? data.wins.ToString(), Gold, fade);
        List(new Rect(60, 606, 960, 550), "TOP HELPERS", data.helpers, Green, new Color(0.03f, 0.08f, 0.043f, 0.85f), false, t, fade);
        List(new Rect(60, 1176, 960, 550), "TOP DIRTY", data.dirty, Red, new Color(0.1f, 0.03f, 0.03f, 0.85f), false, t, fade, "+");
        NewDay(1750f, fade);
    }

    void NewDay(float y, float fade)
    {
        // odbrojavanje do novog dana
        float total = Mathf.Max(0.01f, until - shownAt);
        int left_ = Mathf.CeilToInt(Left);
        center.fontSize = 44;
        Hud.Outlined(new Rect(0, y, W, 60), "NEW DAY IN " + left_, center, Color.white, fade, 3f);
        var bar = new Rect(W / 2f - 280, y + 75, 560, 18);
        Round(bar, new Color(1, 1, 1, 0.18f * fade), 9f);
        float done = Mathf.Clamp01((Time.time - shownAt) / total);
        if (done > 0.03f) Round(new Rect(bar.x, bar.y, bar.width * done, bar.height), new Color(Green.r, Green.g, Green.b, fade), 9f);
    }

    void Stat(ref float y, string label, string value, Color c, float a, bool four)
    {
        Box(new Rect(790, y, 340, 128), label, value, c, a);
        y += 150f;
    }

    void Box(Rect r, string label, string value, Color c, float a)
    {
        Round(r, new Color(0.03f, 0.047f, 0.04f, 0.82f * a), 22f);
        small.fontSize = 28;
        Hud.Outlined(new Rect(r.x, r.y + 12, r.width, 38), label, small, new Color(0.81f, 0.85f, 0.82f), a, 0f);
        center.fontSize = 52;
        Hud.Fit(value, center, r.width - 24f);
        Hud.Outlined(new Rect(r.x, r.y + 52, r.width, 64), value, center, c, a, 3f);
    }

    void List(Rect r, string title, List<KeyValuePair<string, long>> rows, Color accent, Color bg, bool mirror, float t, float a, string sign = null)
    {
        Round(r, new Color(bg.r, bg.g, bg.b, bg.a * a), 28f);
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(accent.r, accent.g, accent.b, a), 4f, 28f);

        var head = mirror ? right : left;
        head.fontSize = 46;
        Hud.Outlined(new Rect(r.x + 32, r.y + 24, r.width - 64, 60), title, head, accent, a, 3f);

        if (rows.Count == 0)
        {
            center.fontSize = 34;
            Hud.Outlined(new Rect(r.x, r.y + 230, r.width, 60), "NOBODY THIS ROUND", center, Grey, a, 2f);
            return;
        }

        for (int i = 0; i < rows.Count; i++)
        {
            // red uleti sa strane, jedan za drugim
            float rt = t - 0.35f - i * 0.12f;
            if (rt <= 0f) continue;
            float ra = Mathf.Clamp01(rt / 0.25f) * a;
            float slide = (1f - EaseOut(Mathf.Clamp01(rt / 0.3f))) * 60f * (mirror ? 1f : -1f);
            float y = r.y + 120 + i * 84;
            float cy = y + 42;

            Color rc = i == 0 ? Gold : i == 1 ? Silver : i == 2 ? Bronze : Grey;
            string name = rows[i].Key;
            string amt = (sign ?? (mirror ? "+" : "−")) + DirtCounter.Fmt((long)(rows[i].Value * Count(t, 0.5f + i * 0.12f)));

            float rankX = mirror ? r.xMax - 32 - 44 : r.x + 32;
            float picX = mirror ? rankX - 18 - 64 : rankX + 44 + 18;
            var pic = new Rect(picX + slide, cy - 32, 64, 64);

            center.fontSize = 42;
            Hud.Outlined(new Rect(rankX + slide, y, 44, 84), (i + 1).ToString(), center, rc, ra, 3f);

            if (i == 0)
            {
                // sjaj oko prve profilne
                float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 4f);
                for (int g = 3; g >= 1; g--)
                {
                    float e = 6f + g * 7f;
                    Round(new Rect(pic.x - e, pic.y - e, pic.width + e * 2, pic.height + e * 2), new Color(accent.r, accent.g, accent.b, 0.16f * ra * pulse), 32f + e);
                }
                Round(new Rect(pic.x - 7, pic.y - 7, 78, 78), new Color(Ink.r, Ink.g, Ink.b, ra), 39f);
                Round(new Rect(pic.x - 4, pic.y - 4, 72, 72), new Color(accent.r, accent.g, accent.b, ra), 36f);
            }
            else Round(new Rect(pic.x - 3, pic.y - 3, 70, 70), new Color(1, 1, 1, ra), 35f);
            small.fontSize = 30;
            Hud.Pic(pic, name, small, ra);

            if (i == 0) Crown(new Rect(pic.x + 2, pic.y - 44, 60, 42), accent, ra);

            var amtSt = mirror ? left : right;
            amtSt.fontSize = 40;
            string full = (sign ?? (mirror ? "+" : "−")) + DirtCounter.Fmt(rows[i].Value);
            float aw = Mathf.Max(150f, Hud.Width(full, amtSt)) + 20f;       // ime dobije sav prostor koji broj ne treba
            float nameL = mirror ? r.x + 32 + aw : picX + 64 + 18;
            float nameR = mirror ? picX - 18 : r.xMax - 32 - aw;
            var nameSt = mirror ? right : left;
            nameSt.fontSize = 36;
            Hud.Fit(name, nameSt, nameR - nameL);
            Hud.Outlined(new Rect(nameL + slide, y, nameR - nameL, 84), name, nameSt, Color.white, ra, 2.5f);

            amtSt = mirror ? left : right;
            amtSt.fontSize = 40;
            Hud.Outlined(new Rect(r.x + 32 + slide, y, r.width - 64, 84), amt, amtSt, accent, ra, 3f);
        }
    }

    static float EaseOut(float x) => 1f - (1f - x) * (1f - x) * (1f - x);

    // brojevi se nabroje od 0 u 0.8 s, pocevsi od "from"
    float Count(float t, float from) => EaseOut(Mathf.Clamp01((t - from) / 0.8f));

    static void Round(Rect r, Color c, float radius)
    {
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, radius);
    }

    // kruna: tamni rub pa boja
    static void Crown(Rect r, Color c, float a)
    {
        if (crown == null) crown = MakeCrown();
        var old = GUI.color;
        GUI.color = new Color(Ink.r, Ink.g, Ink.b, a);
        GUI.DrawTexture(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), crown);
        GUI.color = new Color(c.r, c.g, c.b, a);
        GUI.DrawTexture(r, crown);
        GUI.color = old;
    }

    static Texture2D MakeCrown()
    {
        const int Wc = 120, Hc = 84;
        // obris krune (x desno, y gore), kao na dizajnu
        var poly = new[] { new Vector2(6, 6), new Vector2(12, 66), new Vector2(36, 40), new Vector2(60, 80), new Vector2(84, 40), new Vector2(108, 66), new Vector2(114, 6) };
        var px = new Color32[Wc * Hc];
        for (int y = 0; y < Hc; y++)
            for (int x = 0; x < Wc; x++)
            {
                // 4x4 uzorka po pikselu za glatke rubove
                int hit = 0;
                for (int sy = 0; sy < 4; sy++)
                    for (int sx = 0; sx < 4; sx++)
                        if (Inside(poly, new Vector2(x + (sx + 0.5f) / 4f, y + (sy + 0.5f) / 4f))) hit++;
                px[y * Wc + x] = new Color32(255, 255, 255, (byte)(hit * 255 / 16));
            }
        var t = new Texture2D(Wc, Hc, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.SetPixels32(px);
        t.Apply(false);
        return t;
    }

    static bool Inside(Vector2[] p, Vector2 q)
    {
        bool c = false;
        for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            if ((p[i].y > q.y) != (p[j].y > q.y) && q.x < (p[j].x - p[i].x) * (q.y - p[i].y) / (p[j].y - p[i].y) + p[i].x) c = !c;
        return c;
    }
}
