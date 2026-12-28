using UnityEngine;

// ZATVOR (gift): kavez padne oko tebe. ne mozes hodati ni prati (gledati mozes).
// vrijeme se zbraja ako te vise ljudi stavi. "free" gift te izvadi odmah.
// dolje pise tko te stavio i koliko jos traje
public class Jail : MonoBehaviour
{
    ParkingGame game;
    float until, total;
    string by = "";
    int jailers;
    Transform cage;
    float cageY, cageWant;
    GUIStyle label, nameSt, timeSt, pin, big;
    string freedBy = "";
    float freedAt = -10f;

    public bool Active => until > Time.time;

    public void Init(ParkingGame g) => game = g;

    public void Add(string who, float seconds)
    {
        if (seconds <= 0f) return;
        bool was = Active;
        // najvise jail_max sekundi zatvora odjednom (ADVANCED), da streamer ne bude zatvoren satima
        float max = Mathf.Max(5f, game.Settings.jail_max);
        until = Mathf.Min(Mathf.Max(Time.time, until) + seconds, Time.time + max);
        total = until - Time.time;
        by = who ?? "";
        jailers = was ? jailers + 1 : 1;
        Viewers.Avatar(by);
        if (!was)
        {
            BuildCage();
            game.SetJailed(true);
            AudioSource.PlayClipAtPoint(Fx.Clang(), game.PlayerEye.position, 1f);
            Tikkit.Say(by + " put the cleaner in jail!");
        }
    }

    public void Free(string who)
    {
        if (!Active) return;
        until = 0f;
        freedBy = who ?? "";
        freedAt = Time.time;
        Viewers.Avatar(freedBy);
        Release();
    }

    void Update()
    {
        if (cage != null)
        {
            cageY = Mathf.MoveTowards(cageY, cageWant, (cageWant > cageY ? 6f : 22f) * Time.deltaTime);
            var p = cage.position;
            p.y = cageY;
            cage.position = p;
            if (cageWant > 0.5f && cageY >= cageWant - 0.01f) { Destroy(cage.gameObject); cage = null; }
        }
        if (game.PlayerJailed && !Active && until > 0f) { until = 0f; Release(); }
    }

    void Release()
    {
        game.SetJailed(false);
        cageWant = 7f;
        AudioSource.PlayClipAtPoint(Fx.Clang(), game.PlayerEye.position, 0.7f);
    }

    void BuildCage()
    {
        if (cage != null) Destroy(cage.gameObject);
        var root = new GameObject("Jail cage").transform;
        var at = game.PlayerPos;
        root.position = new Vector3(at.x, 7f, at.z);
        cageY = 7f;
        cageWant = 0f;
        var iron = new Color(0.12f, 0.12f, 0.14f);
        const int Bars = 12;
        const float R = 0.95f, H = 2.6f;
        for (int i = 0; i < Bars; i++)
        {
            float a = i * Mathf.PI * 2f / Bars;
            ParkingGame.Part(PrimitiveType.Cylinder, root, new Vector3(Mathf.Cos(a) * R, H / 2f, Mathf.Sin(a) * R), new Vector3(0.07f, H / 2f, 0.07f), iron);
            // gornji i donji obruc od komadica
            float a2 = (i + 0.5f) * Mathf.PI * 2f / Bars;
            float seg = 2f * R * Mathf.Sin(Mathf.PI / Bars) + 0.05f;
            foreach (float y in new[] { 0.06f, H, H * 0.55f })
            {
                var b = ParkingGame.Part(PrimitiveType.Cube, root, new Vector3(Mathf.Cos(a2) * R * Mathf.Cos(Mathf.PI / Bars), y, Mathf.Sin(a2) * R * Mathf.Cos(Mathf.PI / Bars)), new Vector3(seg, 0.09f, 0.09f), iron);
                b.transform.localRotation = Quaternion.Euler(0, -a2 * Mathf.Rad2Deg - 90f, 0);   // duza os uz obruc
            }
        }
        // krov od resetki
        for (int k = -2; k <= 2; k++)
        {
            ParkingGame.Part(PrimitiveType.Cube, root, new Vector3(k * 0.35f, H + 0.02f, 0), new Vector3(0.06f, 0.06f, 2f * Mathf.Sqrt(Mathf.Max(0.01f, R * R - k * 0.35f * k * 0.35f))), iron);
            ParkingGame.Part(PrimitiveType.Cube, root, new Vector3(0, H + 0.02f, k * 0.35f), new Vector3(2f * Mathf.Sqrt(Mathf.Max(0.01f, R * R - k * 0.35f * k * 0.35f)), 0.06f, 0.06f), iron);
        }
        cage = root;
        Invoke(nameof(Landed), 0.32f);
    }

    void Landed()
    {
        if (!Active) return;
        game.ShakePlayer(0.8f);
        AudioSource.PlayClipAtPoint(Fx.Clang(), game.PlayerEye.position, 1f);
        if (game.MudFx != null) Fx.Burst(game.MudFx, game.PlayerPos, 20, 2f, 3f);
    }

    void Awake() => useGUILayout = false;

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        bool freed = Time.time - freedAt < 2.5f;
        if (!Active && !freed) return;
        if (game.Cut != null && game.Cut.Playing) return;
        if (label == null) { label = Hud.Make(46); nameSt = Hud.Make(72); timeSt = Hud.Make(78); pin = Hud.Make(30); big = Hud.Make(110); }
        Hud.Begin(out float vw, out float vh);
        float cx = vw / 2f;
        if (vw < 1150f) { Hud.BeginCenter(out vw, out vh, out float oyc); cx = vw / 2f; vh -= oyc; }   // uski prozor: sve malo manje

        if (Active)
        {
            float left = until - Time.time;
            // resetke preko ekrana (lagano)
            for (int i = 0; i < 9; i++) Hud.Box(new Rect(vw * (i + 0.5f) / 9f - 7f, -vh, 14f, vh * 3f), new Color(0f, 0f, 0f, 0.18f));
            float y = vh - 300f;
            Hud.Outlined(new Rect(0, y, vw, 56), "JAILED BY", label, new Color(1f, 0.55f, 0.35f), 1f, 4f);
            string who = jailers > 1 ? by + " +" + (jailers - 1) : by;
            float nw = nameSt.CalcSize(new GUIContent(who)).x, ph = 76f, tot = ph + 16 + nw, x0 = cx - tot / 2f;
            Hud.Pic(new Rect(x0, y + 60, ph, ph), by, pin);
            nameSt.alignment = TextAnchor.MiddleLeft;
            Hud.Outlined(new Rect(x0 + ph + 16, y + 60, nw + 20, ph), who, nameSt, Color.white, 1f, 6f);
            nameSt.alignment = TextAnchor.MiddleCenter;
            Hud.Outlined(new Rect(0, y + 150, vw, 90), Mathf.CeilToInt(left) + "S LEFT", timeSt, new Color(0.6f, 1f, 0.45f), 1f, 6f);
            float bw = 520f, bx = cx - bw / 2f, by_ = y + 250f;
            Hud.Box(new Rect(bx - 3, by_ - 3, bw + 6, 20), new Color(0, 0, 0, 0.6f));
            Hud.Box(new Rect(bx, by_, bw * Mathf.Clamp01(left / Mathf.Max(total, 0.01f)), 14), new Color(1f, 0.55f, 0.35f));
        }
        else
        {
            float a = Mathf.Clamp01((2.5f - (Time.time - freedAt)) / 0.5f);
            Hud.Outlined(new Rect(0, 380, vw, 130), "FREE!", big, new Color(0.6f, 1f, 0.45f), a, 8f);
            if (freedBy != "") Hud.Outlined(new Rect(0, 510, vw, 60), "thanks " + freedBy, label, Color.white, a, 4f);
        }
        GUI.matrix = Matrix4x4.identity;
    }
}
