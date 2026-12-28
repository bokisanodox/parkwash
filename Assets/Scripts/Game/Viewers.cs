using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// gledatelji: prikazno ime + profilna (skine se s interneta jednom, izreze u krug)
public static class Viewers
{
    public const int Size = 128;

    static readonly Dictionary<string, string> urls = new Dictionary<string, string>();
    static readonly Dictionary<string, Texture2D> pics = new Dictionary<string, Texture2D>();
    static readonly Dictionary<string, Texture2D> letters = new Dictionary<string, Texture2D>();
    static readonly HashSet<string> loading = new HashSet<string>();
    public static MonoBehaviour host;     // na njemu se vrti skidanje slika

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { byId.Clear(); owner.Clear(); used.Clear(); urls.Clear(); pics.Clear(); letters.Clear(); loading.Clear(); }

    // prikazno ime (bez emojija koje font ne zna nacrtati), najvise 20 znakova
    // dva razlicita gledaoca s istim nadimkom: drugi dobije "ime 2", da im se ne mijesaju bodovi ni slike
    static readonly Dictionary<string, string> byId = new Dictionary<string, string>(), owner = new Dictionary<string, string>();

    public static string Name(TkUser u)
    {
        if (u == null) return "";
        if (string.IsNullOrEmpty(u.id)) return Clean(u);
        if (byId.TryGetValue(u.id, out var known)) return known;
        string n = Clean(u), use = n;
        for (int k = 2; n.Length > 0 && owner.TryGetValue(use, out var id) && id != u.id; k++) use = n + " " + k;
        if (n.Length > 0) { byId[u.id] = use; owner[use] = u.id; }
        return use;
    }

    static string Clean(TkUser u)
    {
        string raw = !string.IsNullOrEmpty(u.nick) ? u.nick : u.name ?? "";
        var sb = new StringBuilder();
        foreach (char c in raw)
        {
            if (char.IsSurrogate(c) || c == '️' || c == '‍' || char.IsControl(c)) continue;
            if (c >= '←' && c <= '⯿') continue;   // strelice, simboli, "emoji" bez surogata
            sb.Append(c);
        }
        var s = sb.ToString().Trim();
        if (s.Length == 0) s = (u.name ?? "").Trim();
        if (s.Length > 20) s = s.Substring(0, 20);
        return s;
    }

    // zapamti profilnu za ovo ime (zove se kad stigne akcija)
    public static void Remember(TkUser u)
    {
        if (u == null) return;
        var n = Name(u);
        if (n.Length > 0 && !string.IsNullOrEmpty(u.avatar)) urls[n] = u.avatar;
    }

    // okrugla profilna, ili null dok se skida / ako je nema (tada crtaj Letter)
    public static Texture2D Avatar(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        used[name] = Time.unscaledTime;
        if (pics.TryGetValue(name, out var t)) return t;
        if (host != null && urls.TryGetValue(name, out var url) && !loading.Contains(name))
        {
            loading.Add(name);
            host.StartCoroutine(Load(name, url));
        }
        return null;
    }

    // dug stream = hiljade gledalaca: slike koje niko nije gledao 2 min se izbrisu, da memorija ne raste
    static readonly Dictionary<string, float> used = new Dictionary<string, float>();
    static void Trim()
    {
        if (pics.Count + letters.Count < 400) return;
        float old = Time.unscaledTime - 120f;
        foreach (var d in new[] { pics, letters })
            foreach (var k in new List<string>(d.Keys))
                if (!used.TryGetValue(k, out var u) || u < old) { if (d[k] != null) Object.Destroy(d[k]); d.Remove(k); }
        foreach (var k in new List<string>(used.Keys)) if (used[k] < old) used.Remove(k);
    }

    static IEnumerator Load(string name, string url)
    {
        using (var req = UnityWebRequestTexture.GetTexture(url))
        {
            req.timeout = 10;
            yield return req.SendWebRequest();
            Texture2D circle = null;
            if (req.result == UnityWebRequest.Result.Success)
            {
                var src = DownloadHandlerTexture.GetContent(req);
                if (src != null) { circle = Circle(src, new Color(1, 1, 1, 1)); Object.Destroy(src); }
            }
            else Debug.Log("tikkit: profilna nije skinuta (" + name + "): " + req.error);
            Trim();
            loading.Remove(name);
            pics[name] = circle;   // null = nema slike, crta se slovo
        }
    }

    // krug u boji imena (za "prvo slovo" kad nema slike)
    public static Texture2D Letter(string name)
    {
        used[name ?? ""] = Time.unscaledTime;
        if (letters.TryGetValue(name ?? "", out var t)) return t;
        Trim();
        float h = (Mathf.Abs((name ?? "").GetHashCode()) % 360) / 360f;
        var fill = Color.HSVToRGB(h, 0.55f, 0.85f);
        var px = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                px[y * Size + x] = RingPixel(x, y, fill);
        t = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels32(px);
        t.Apply(false, true);
        letters[name ?? ""] = t;
        return t;
    }

    public static string Initial(string name) => string.IsNullOrEmpty(name) ? "?" : char.ToUpperInvariant(name[0]).ToString();

    // izrezi sliku u krug s bijelim rubom
    static Texture2D Circle(Texture2D src, Color ring)
    {
        var rt = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(src, rt);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var t = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        t.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        var px = t.GetPixels32();
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int i = y * Size + x;
                px[i] = RingPixel(x, y, px[i]);
            }
        t.SetPixels32(px);
        t.Apply(false, true);
        return t;
    }

    // unutra slika/boja, uz rub bijeli prsten, vani prozirno (mekani rub)
    static Color32 RingPixel(int x, int y, Color inside)
    {
        float c = (Size - 1) / 2f;
        float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;   // 0 sredina, 1 rub
        const float ring = 0.9f;
        Color col = d < ring ? inside : Color.white;
        float edgeIn = Mathf.Clamp01((d - ring) / 0.02f);
        if (d < ring + 0.02f && d >= ring) col = Color.Lerp(inside, Color.white, edgeIn);
        col.a = Mathf.Clamp01((1f - d) / 0.03f);
        return col;
    }
}

// oznake iznad stvari: okrugla profilna + ime ispod. jedna komponenta crta sve (jeftino)
public class ViewerTags : MonoBehaviour
{
    class Tag { public Transform t; public string name; public float height, until, scale; }

    static readonly List<Tag> tags = new List<Tag>();
    public static bool ShowPictures = true;
    GUIStyle nameStyle, letterStyle;
    Font font;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() => tags.Clear();

    // oznaka iznad "t", "height" m iznad njega, traje "seconds" (ili dok t postoji)
    public static void Add(Transform t, string name, float height, float seconds = 9999f, float scale = 1f)
    {
        if (t == null || string.IsNullOrEmpty(name)) return;
        tags.Add(new Tag { t = t, name = name, height = height, until = Time.time + seconds, scale = scale });
        Viewers.Avatar(name);   // krene skidati odmah
    }

    void Awake()
    {
        useGUILayout = false;
        font = Resources.Load<Font>("CounterFont");
    }

    void Update()
    {
        for (int i = tags.Count - 1; i >= 0; i--)
            if (tags[i].t == null || Time.time > tags[i].until) tags.RemoveAt(i);
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || tags.Count == 0) return;
        var cam = Cutscene.ActiveCam != null ? Cutscene.ActiveCam : Camera.main;
        if (cam == null) return;
        if (nameStyle == null)
        {
            nameStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, clipping = TextClipping.Overflow };
            letterStyle = new GUIStyle(nameStyle) { alignment = TextAnchor.MiddleCenter };
            if (font != null) { nameStyle.font = font; letterStyle.font = font; }
            nameStyle.normal.textColor = letterStyle.normal.textColor = Color.white;
        }
        GUI.matrix = Matrix4x4.identity;
        float ui = Mathf.Min(Screen.width, Screen.height) / 1080f;

        foreach (var tg in tags)
        {
            if (tg.t == null) continue;
            var world = tg.t.position + Vector3.up * tg.height;
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0.5f || sp.z > 90f) continue;
            float size = Mathf.Clamp(1600f * tg.scale / sp.z, 46f * tg.scale, 130f * tg.scale) * ui;
            float x = sp.x, y = Screen.height - sp.y;

            if (ShowPictures)
            {
                var rect = new Rect(x - size / 2, y - size, size, size);
                var pic = Viewers.Avatar(tg.name);
                if (pic != null) GUI.DrawTexture(rect, pic);
                else
                {
                    GUI.DrawTexture(rect, Viewers.Letter(tg.name));
                    letterStyle.fontSize = Mathf.RoundToInt(size * 0.5f);
                    Hud.Outlined(rect, Viewers.Initial(tg.name), letterStyle, Color.white, 1f, 0f);
                }
            }
            nameStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(size * 0.26f));
            Hud.Outlined(new Rect(x - 200 * ui, y + 2, 400 * ui, size * 0.4f), tg.name, nameStyle, Color.white, 1f, Mathf.Max(1.5f, size * 0.03f));
        }
    }

}
