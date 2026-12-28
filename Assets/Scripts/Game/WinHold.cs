using System.Collections.Generic;
using UnityEngine;

// kad je SVE cisto (parking, zid, smece): HOLD FOR THE WIN i odbrojavanje (hold_seconds).
// ako netko zaprlja prije kraja, odbrojavanje stane i krece ispocetka kad opet ocistis.
// pobjeda: vatromet, konfeti, fanfara, YOU WIN, +1 pobjeda, ljestvica od nule, pa novi dan
public class WinHold : MonoBehaviour
{
    ParkingGame game;
    RoundResults results;
    const float WinTextTime = 2.5f;   // YOU WIN, pa ekran s rezultatima
    bool holding, celebrating, resultsUp, challenge;
    float TextTime => challenge ? 5.5f : WinTextTime;
    RoundResults.Snapshot snap;
    float holdFrom, winAt, brokeAt = -10f;
    readonly List<ParticleSystem> fireworks = new List<ParticleSystem>();
    float nextFirework;
    GUIStyle big, num, mid;
    float lastVw = 1920f, lastVh = 1080f, lastOy = 0f;

    class Confetti { public Vector2 p, v; public float rot, spin, w, h; public Color c; }
    readonly List<Confetti> confetti = new List<Confetti>();

    public void Init(ParkingGame g)
    {
        game = g;
        results = gameObject.AddComponent<RoundResults>();
        var cols = new[] { new Color(1f, 0.85f, 0.2f), new Color(1f, 0.35f, 0.7f), new Color(0.3f, 0.9f, 1f), new Color(0.45f, 1f, 0.4f), new Color(1f, 0.45f, 0.2f) };
        foreach (var c in cols) fireworks.Add(Fx.System("firework", c, Color.Lerp(c, Color.white, 0.5f), 0.55f, 1.6f, 0.35f, 800));
    }

    void Update()
    {
        if (celebrating)
        {
            float t = Time.time - winAt;
            if (t < (challenge ? 9f : 5.5f) && Time.time > nextFirework)
            {
                nextFirework = Time.time + (challenge ? Random.Range(0.1f, 0.25f) : Random.Range(0.25f, 0.5f));
                Firework();
            }
            if (challenge && t > 2.6f && !secondFanfare)
            {
                secondFanfare = true;
                AudioSource.PlayClipAtPoint(Fx.Fanfare(), game.PlayerEye.position, 1f);
                AudioSource.PlayClipAtPoint(Fx.Chime(), game.PlayerEye.position, 1f);
                AddConfetti(220);
            }
            for (int i = confetti.Count - 1; i >= 0; i--)
            {
                var c = confetti[i];
                c.v.y += 260f * Time.deltaTime;
                c.v.x += Mathf.Sin(Time.time * 3f + i) * 40f * Time.deltaTime;
                c.p += c.v * Time.deltaTime;
                c.rot += c.spin * Time.deltaTime;
                if (c.p.y > lastVh - lastOy + 60f) confetti.RemoveAt(i);
            }
            if (!resultsUp && t > TextTime && snap != null)
            {
                resultsUp = true;
                results.Show(snap, Mathf.Max(3f, game.Settings.results_seconds));
            }
            if (t > TextTime + Mathf.Max(3f, game.Settings.results_seconds))
            {
                celebrating = false;
                if (challenge) { game.Wins = 0; challenge = false; }   // cilj ispunjen: ispocetka 0/5
                resultsUp = false;
                results.Hide();
                confetti.Clear();
                game.DayFill();
                game.Counter.Board.RoundStart = Time.time;
                game.Show("NEW DAY, NEW MUD", 3f);
            }
            return;
        }

        bool clean = game.AllClean;
        if (clean && !holding)
        {
            holding = true;
            holdFrom = Time.time;
            AudioSource.PlayClipAtPoint(Fx.Beep(), game.PlayerEye.position, 0.7f);
        }
        else if (!clean && holding)
        {
            holding = false;
            brokeAt = Time.time;
            AudioSource.PlayClipAtPoint(Fx.Break(), game.PlayerEye.position, 0.8f);
        }
        // meteor u zraku: pobjeda ceka da se zavrsi (SAVE ili udar)
        if (holding && Time.time - holdFrom >= Mathf.Max(1f, game.Settings.hold_seconds) && !game.MeteorBusy) Win();
    }

    public bool Busy => celebrating;
    public bool ResultsUp => resultsUp;
    public bool Holding => holding;
    public bool Showing => holding || celebrating || Time.time - brokeAt < 1.5f;

    // novi dan iz menija dok traje proslava
    public void Cancel()
    {
        celebrating = false; holding = false; resultsUp = false;
        if (challenge) { game.Wins = 0; challenge = false; }
        results.Hide();
        confetti.Clear();
    }

    // samo za probu u editoru (F5)
    public void TestWin() { if (!celebrating) Win(); }

    void Win()
    {
        holding = false;
        celebrating = true;
        winAt = Time.time;
        game.Wins = game.Wins + 1;
        challenge = game.WinGoal > 0 && game.Wins >= game.WinGoal;
        secondFanfare = false;
        var b = game.Counter.Board;
        snap = new RoundResults.Snapshot
        {
            helpers = b.TopList(false, 5),
            dirty = b.TopList(true, 5),
            dirtAdded = b.TotalDirt,
            chatCleaned = b.TotalChatClean,
            youCleaned = b.YouCleaned,
            seconds = Time.time - b.RoundStart,
            round = game.Wins,
            wins = game.Wins,
            winsText = game.WinsText,
            showWins = game.Settings.show_wins,
        };
        resultsUp = false;
        b.Clear();
        AudioSource.PlayClipAtPoint(Fx.Fanfare(), game.PlayerEye.position, 1f);
        Tikkit.Say(challenge ? "CHALLENGE COMPLETE! " + game.WinsText + " wins!" : "WE WON! The parking lot stayed clean! Win " + game.WinsText);
        AddConfetti(challenge ? 300 : 160);
    }

    bool secondFanfare;

    void AddConfetti(int count)
    {
        for (int i = 0; i < count; i++)
        {
            float sw = lastVw;
            confetti.Add(new Confetti
            {
                p = new Vector2(Random.Range(0f, sw), Random.Range(-500f, -20f) - lastOy),
                v = new Vector2(Random.Range(-80f, 80f), Random.Range(100f, 300f)),
                rot = Random.Range(0f, 360f), spin = Random.Range(-400f, 400f),
                w = Random.Range(10f, 18f), h = Random.Range(18f, 30f),
                c = Color.HSVToRGB(Random.value, 0.75f, 1f),
            });
        }
    }

    // raketa eksplodira na nebu ispred igraca
    void Firework()
    {
        var ps = fireworks[Random.Range(0, fireworks.Count)];
        var right = Vector3.Cross(Vector3.up, game.PlayerForward);
        var p = game.PlayerPos + game.PlayerForward * Random.Range(30f, 50f) + right * Random.Range(-25f, 25f) + Vector3.up * Random.Range(18f, 32f);
        float speed = Random.Range(9f, 14f);
        for (int i = 0; i < 120; i++)
        {
            var e = new ParticleSystem.EmitParams { position = p, velocity = Random.onUnitSphere * speed * Random.Range(0.85f, 1f), applyShapeToPosition = false };
            ps.Emit(e, 1);
        }
        AudioSource.PlayClipAtPoint(Fx.Pop(), game.PlayerEye.position + (p - game.PlayerEye.position).normalized * 10f, 0.9f);
    }

    void Awake() => useGUILayout = false;

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        bool broke = Time.time - brokeAt < 1.5f;
        if (!holding && !celebrating && !broke) return;
        if (game.Cut != null && game.Cut.Playing) return;
        if (big == null) { big = Hud.Make(110); num = Hud.Make(200); mid = Hud.Make(56); }
        float s = Hud.BeginZone(game, holding ? 300f : 250f, holding ? 830f : 700f, out float vw, out float vh, out float oy);
        lastVw = vw; lastVh = vh; lastOy = oy;
        float cx = vw / 2f;

        if (holding)
        {
            float total = Mathf.Max(1f, game.Settings.hold_seconds);
            float t = Time.time - holdFrom;
            int left = Mathf.Max(0, Mathf.CeilToInt(total - t));
            float pop = 1f + Mathf.Max(0f, 0.3f - t) * 1.2f;
            big.fontSize = Mathf.RoundToInt(110 * pop);
            Hud.Outlined(new Rect(0, 300, vw, 130), "HOLD FOR THE WIN", big, Color.white, 1f, 9f);
            var c = new Vector2(cx, 620);
            // prsten: dio koji je prosao svijetli
            int n = 60;
            float done = Mathf.Clamp01(t / total);
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f - Mathf.PI / 2f;
                var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 190f;
                bool lit = i / (float)n < done;
                Hud.Box(new Rect(p.x - 5, p.y - 5, 10, 10), lit ? new Color(0.4f, 1f, 0.6f, 0.95f) : new Color(1f, 1f, 1f, 0.35f));
            }
            float tick = (t % 1f);
            num.fontSize = Mathf.RoundToInt(200 * (1f + Mathf.Max(0f, 0.15f - tick)));
            Hud.Outlined(new Rect(0, c.y - 120, vw, 240), left.ToString(), num, Color.white, 1f, 12f);
        }
        else if (celebrating)
        {
            foreach (var cf in confetti)
            {
                var old = GUI.matrix;
                GUIUtility.RotateAroundPivot(cf.rot, new Vector2(cf.p.x, cf.p.y + oy) * s);
                Hud.Box(new Rect(cf.p.x - cf.w / 2, cf.p.y - cf.h / 2, cf.w, cf.h), cf.c);
                GUI.matrix = old;
            }
            float t = Time.time - winAt;
            if (t > TextTime) { GUI.matrix = Matrix4x4.identity; return; }
            float k = t < 0.4f ? Mathf.Lerp(0.3f, 1.15f, t / 0.4f) : 1f + Mathf.Sin(Time.time * 4f) * 0.04f;
            if (challenge)
            {
                // cilj ispunjen: dva reda, zlatno-zeleno pulsiranje
                var gold = Color.Lerp(new Color(1f, 0.85f, 0.25f), new Color(0.3f, 1f, 0.45f), 0.5f + 0.5f * Mathf.Sin(Time.time * 6f));
                big.fontSize = Mathf.RoundToInt(140 * k);
                Hud.Outlined(new Rect(0, 250, vw, 170), "CHALLENGE", big, gold, 1f, 11f);
                Hud.Outlined(new Rect(0, 410, vw, 170), "COMPLETE!", big, gold, 1f, 11f);
                mid.fontSize = 72;
                Hud.Outlined(new Rect(0, 600, vw, 90), game.WinsText + " WINS", mid, Color.white, 1f, 5f);
            }
            else
            {
                big.fontSize = Mathf.RoundToInt(150 * k);
                Hud.Outlined(new Rect(0, 330, vw, 180), "YOU WIN!", big, new Color(1f, 0.85f, 0.25f), 1f, 11f);
                mid.fontSize = 64;
                Hud.Outlined(new Rect(0, 520, vw, 80), "WINS " + game.WinsText, mid, Color.white, 1f, 5f);
            }
        }
        else if (broke)
        {
            float a = Mathf.Clamp01((1.5f - (Time.time - brokeAt)) / 0.4f);
            big.fontSize = 100;
            Hud.Outlined(new Rect(0, 340, vw, 130), "DIRTY AGAIN!", big, new Color(1f, 0.45f, 0.35f), a, 8f);
        }
        GUI.matrix = Matrix4x4.identity;
    }
}
