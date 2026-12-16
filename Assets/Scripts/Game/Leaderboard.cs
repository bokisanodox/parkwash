using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// ljestvica lijevo: top 3 koji su najvise zaprljali (crveno) i top 3 cijih su roboti najvise ocistili (zeleno).
// krece od nule kad je parking cist. polozaj, velicina i paljenje u postavkama u Tikkitu
public class Leaderboard : MonoBehaviour
{
    const int Top = 3;

    static readonly Color Red = new Color(1f, 0.32f, 0.26f);
    static readonly Color Green = new Color(0.38f, 1f, 0.42f);

    ParkingGame game;
    readonly Dictionary<string, long> dirtied = new Dictionary<string, long>();
    readonly Dictionary<string, long> cleaned = new Dictionary<string, long>();
    readonly List<KeyValuePair<string, long>> topDirt = new List<KeyValuePair<string, long>>();
    readonly List<KeyValuePair<string, long>> topClean = new List<KeyValuePair<string, long>>();
    readonly List<string> lines = new List<string>();
    bool changed = true;
    GUIStyle head, row;
    Font font;

    void Awake() => useGUILayout = false;

    public void Init(ParkingGame g)
    {
        game = g;
        font = Resources.Load<Font>("CounterFont");
        RoundStart = Time.time;
    }

    public void AddDirt(string who, long units) => Add(dirtied, who, units);
    public void AddClean(string who, long units) => Add(cleaned, who, units);

    // za ekran na kraju runde
    public long YouCleaned { get; private set; }
    public float RoundStart { get; set; }
    public void AddYou(long units) { if (units > 0) YouCleaned += units; }
    public long TotalDirt { get { long t = 0; foreach (var v in dirtied.Values) t += v; return t; } }
    public long TotalChatClean { get { long t = 0; foreach (var v in cleaned.Values) t += v; return t; } }
    // top n, najveci prvi (dirt = tko je prljao, inace tko je cistio)
    public List<KeyValuePair<string, long>> TopList(bool dirt, int n)
    {
        var all = new List<KeyValuePair<string, long>>(dirt ? dirtied : cleaned);
        all.Sort((a, b) => b.Value.CompareTo(a.Value));
        if (all.Count > n) all.RemoveRange(n, all.Count - n);
        return all;
    }

    void Add(Dictionary<string, long> d, string who, long units)
    {
        if (string.IsNullOrEmpty(who) || units <= 0) return;
        d.TryGetValue(who, out var v);
        d[who] = v + units;
        changed = true;
    }

    public void Clear()
    {
        dirtied.Clear();
        cleaned.Clear();
        YouCleaned = 0;
        changed = true;
    }

    // top N se racuna samo kad se nesto promijeni
    void Rebuild()
    {
        Fill(dirtied, topDirt);
        Fill(cleaned, topClean);
        changed = false;
    }

    static void Fill(Dictionary<string, long> src, List<KeyValuePair<string, long>> dst)
    {
        dst.Clear();
        foreach (var kv in src)
        {
            int i = 0;
            while (i < dst.Count && dst[i].Value >= kv.Value) i++;
            if (i >= Top) continue;
            dst.Insert(i, kv);
            if (dst.Count > Top) dst.RemoveAt(Top);
        }
    }

    GUIStyle Make(int size)
    {
        var st = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft, clipping = TextClipping.Overflow };
        if (font != null) st.font = font;
        st.normal.textColor = Color.white;
        return st;
    }

    void OnGUI()
    {
        if (game == null || Event.current.type != EventType.Repaint) return;
        var cfg = game.Settings;
        if (!cfg.show_leaderboard) return;
        if (changed) Rebuild();
        if (topDirt.Count == 0 && topClean.Count == 0) return;
        if (head == null) { head = Make(34); row = Make(30); }

        Hud.Begin(out float vw, out float vh);
        float z = Mathf.Clamp(cfg.leaderboard_size, 10f, 300f) / 100f;
        float x = vw * Mathf.Clamp01(cfg.leaderboard_x / 100f);
        float y = vh * Mathf.Clamp01(cfg.leaderboard_y / 100f);
        head.fontSize = Mathf.Max(8, Mathf.RoundToInt(34 * z));
        row.fontSize = Mathf.Max(8, Mathf.RoundToInt(30 * z));

        if (topDirt.Count > 0)
        {
            Outlined(new Rect(x, y, 900, 44 * z), "MOST DIRT", head, Red, 3f * z);
            y += 44 * z;
            for (int i = 0; i < topDirt.Count; i++, y += 38 * z)
                Outlined(new Rect(x, y, 900, 38 * z), (i + 1) + ". " + topDirt[i].Key + "  +" + Fmt(topDirt[i].Value), row, Color.white, 3f * z);
            y += 14 * z;
        }
        if (topClean.Count > 0)
        {
            Outlined(new Rect(x, y, 900, 44 * z), "TOP CLEANERS", head, Green, 3f * z);
            y += 44 * z;
            for (int i = 0; i < topClean.Count; i++, y += 38 * z)
                Outlined(new Rect(x, y, 900, 38 * z), (i + 1) + ". " + topClean[i].Key + "  -" + Fmt(topClean[i].Value), row, Color.white, 3f * z);
        }
        GUI.matrix = Matrix4x4.identity;
    }

    static string Fmt(long v) => v.ToString("N0", CultureInfo.InvariantCulture);

    static void Outlined(Rect r, string text, GUIStyle st, Color fill, float th)
    {
        var old = GUI.color;
        GUI.color = Color.black;
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f;
            GUI.Label(new Rect(r.x + Mathf.Cos(a) * th, r.y + Mathf.Sin(a) * th + th * 0.5f, r.width, r.height), text, st);
        }
        GUI.color = fill;
        GUI.Label(r, text, st);
        GUI.color = old;
    }
}
