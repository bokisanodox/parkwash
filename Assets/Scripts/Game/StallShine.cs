using System.Collections.Generic;
using UnityEngine;

// "bling": kad parking mjesto postane skoro cisto (ispod 2% prljavih piksela), ostatak blata nestane,
// zasvjetluca, zazvoni i iskoci CLEAN!. mjesto mora prije biti stvarno prljavo (barem 10%), da ne zvoni samo od sebe.
// ostatak se TOCNO oduzme od DIRT LEFT (kao da si ga oprao).
// zvono je sve vise ako cistis mjesta jedno za drugim (combo)
public class StallShine : MonoBehaviour
{
    const float CleanBelow = 0.02f, ArmAbove = 0.10f;
    const long MaxRest = 300;
    const float StallX = 3f, StallZ = 5f;
    const int PerFrame = 24;

    ParkingGame game;
    bool[] armed = new bool[ParkingWorld.Stalls];   // ParkingWorld.Configure ide u Awake, prije ovoga
    int next;
    float combo, lastBling = -10f, nextAllowed;
    ParticleSystem stars;
    Material flashMat;
    GUIStyle style;

    class Pop { public Vector3 at; public float t0; public Transform flash; public Material mat; }
    readonly List<Pop> pops = new List<Pop>();

    public void Init(ParkingGame g)
    {
        game = g;
        stars = Fx.System("stall stars", new Color(1f, 0.97f, 0.7f, 1f), new Color(0.6f, 1f, 0.7f, 1f), 0.16f, 0.9f, -0.35f, 600);
        var sh = Resources.Load<Shader>("PeracinaUnlit");
        if (sh != null) flashMat = new Material(sh);
    }

    // novi dan / clean all: niko ne zvoni dok se mjesta opet ne zaprljaju pa operu
    public void Rearm()
    {
        for (int i = 0; i < armed.Length; i++) armed[i] = false;
    }

    void Update()
    {
        if (game == null || game.Dirt == null) return;
        for (int k = 0; k < PerFrame; k++)
        {
            int i = next;
            next = (next + 1) % ParkingWorld.Stalls;
            float f = game.Dirt.DirtyFraction(ParkingWorld.StallPos(i), StallX, StallZ);
            if (f >= ArmAbove) armed[i] = true;
            // samo sitni ostatak (najvise MaxRest jedinica): debelo blato gledalaca se nikad ne brise samo od sebe
            else if (armed[i] && f < CleanBelow && game.Dirt.SumRect(ParkingWorld.StallPos(i), StallX, StallZ) <= MaxRest * DirtMap.Unit)
            {
                armed[i] = false;
                // ostatak blata na mjestu odmah nestane (racuna se kao da si ga ti oprao)
                long rest = game.Dirt.ClearRect(ParkingWorld.StallPos(i), StallX, StallZ);
                if (rest > 0) game.Player.AddCleaned(rest / (double)DirtMap.Unit);
                // puno odjednom (npr. clean all): samo par efekata, ostala tiho
                if (Time.time >= nextAllowed) { Bling(i); nextAllowed = Time.time + 0.15f; }
            }
        }

        for (int i = pops.Count - 1; i >= 0; i--)
        {
            var p = pops[i];
            float t = Time.time - p.t0;
            if (p.flash != null)
            {
                float a = Mathf.Clamp01(1f - t / 0.7f);
                p.flash.localScale = new Vector3(StallX, StallZ, 1f) * (1f + t * 0.15f);
                p.mat.color = new Color(0.4f, 1f, 0.5f, 0.55f * a);
                if (t > 0.7f) { Destroy(p.flash.gameObject); Destroy(p.mat); p.flash = null; }
            }
            if (t > 1.3f && p.flash == null) pops.RemoveAt(i);
        }
    }

    void Bling(int stall)
    {
        var c = ParkingWorld.StallPos(stall);
        // zvijezdice po cijelom mjestu
        var e = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int n = 0; n < 45; n++)
        {
            e.position = c + new Vector3(Random.Range(-StallX / 2, StallX / 2), 0.1f, Random.Range(-StallZ / 2, StallZ / 2));
            e.velocity = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(1.2f, 3f), Random.Range(-0.4f, 0.4f));
            e.startSize = Random.Range(0.08f, 0.2f);
            stars.Emit(e, 1);
        }
        // zeleni bljesak na tlu
        Transform flash = null;
        Material fm = null;
        if (flashMat != null)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "Stall flash";
            flash = q.transform;
            flash.position = c + Vector3.up * 0.03f;
            flash.rotation = Quaternion.Euler(90, 0, 0);
            flash.localScale = new Vector3(StallX, StallZ, 1f);
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = fm = new Material(flashMat);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        pops.Add(new Pop { at = c, t0 = Time.time, flash = flash, mat = fm });

        // combo: svako sljedece mjesto unutar 4 s zvoni pola tona vise (do oktave)
        combo = Time.time - lastBling < 4f ? Mathf.Min(combo + 1f, 12f) : 0f;
        lastBling = Time.time;
        var src = new GameObject("Ding").AddComponent<AudioSource>();
        src.transform.position = game.PlayerEye.position;
        src.clip = Fx.Ding();
        src.pitch = Mathf.Pow(2f, combo / 12f);
        src.volume = 0.6f;
        src.spatialBlend = 0f;
        src.Play();
        Destroy(src.gameObject, 2f);
    }

    void Awake() => useGUILayout = false;

    // CLEAN! iznad mjesta, ode gore i nestane
    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || pops.Count == 0) return;
        if (game.Cut != null && game.Cut.Playing) return;
        var cam = Camera.main;
        if (cam == null) return;
        if (style == null) style = Hud.Make(40);
        float s = Hud.Begin(out float vw, out float vh);
        foreach (var p in pops)
        {
            float t = Time.time - p.t0;
            if (t > 1.3f) continue;
            var sp = cam.WorldToScreenPoint(p.at + Vector3.up * (1.2f + t * 1.5f));
            if (sp.z <= 0f) continue;
            float a = t < 0.9f ? 1f : Mathf.Clamp01((1.3f - t) / 0.4f);
            float k = t < 0.15f ? Mathf.Lerp(0.5f, 1.15f, t / 0.15f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((t - 0.15f) / 0.15f));
            float dist = Vector3.Distance(cam.transform.position, p.at);
            style.fontSize = Mathf.RoundToInt(Mathf.Clamp(46f * 12f / Mathf.Max(6f, dist), 20f, 52f) * k);
            float x = sp.x / s, y = (Screen.height - sp.y) / s;
            Hud.Outlined(new Rect(x - 200, y - 40, 400, 80), "CLEAN!", style, new Color(0.4f, 1f, 0.45f), a, 3f);
        }
        GUI.matrix = Matrix4x4.identity;
    }
}
