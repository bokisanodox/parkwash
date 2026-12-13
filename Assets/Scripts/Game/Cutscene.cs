using UnityEngine;
using UnityEngine.Rendering.Universal;

// vozilo koje se moze snimati u cutsceni (kamion, helikopter)
public interface ICutsceneTarget
{
    bool CutsceneDone { get; }                          // vozilo je istreslo, kamera se moze vratiti
    void Shot(out Vector3 camPos, out Vector3 lookAt);  // gdje kamera treba stajati i gdje gledati
}

// filmska cutscena: kamera odleti do vozila, prati ga dok ne istrese, pa se vrati igracu.
// crne trake gore i dolje, dolje velika profilna + ime + naziv vozila. igrac za to vrijeme stoji
public class Cutscene : MonoBehaviour
{
    public static Camera ActiveCam;     // kamera koja trenutno snima (za oznake iznad stvari)

    const float FlyIn = 1.1f, FlyBack = 0.9f, MaxTrack = 20f;

    ParkingGame game;
    Camera playerCam, cine;
    AudioListener playerEar, cineEar;
    AudioSource music, wind;
    MonoBehaviour target;
    string who = "", title = "";
    Color titleColor;
    int phase;             // 0 nista, 1 leti do vozila, 2 prati, 3 vraca se
    float phaseAt, bars, shake;
    Vector3 fromPos, camPos;
    Quaternion fromRot, camRot;
    GUIStyle big, small, letter;

    public bool Playing => phase != 0;

    public void Init(ParkingGame g, Camera player)
    {
        game = g;
        playerCam = player;
        playerEar = player.GetComponent<AudioListener>();
        useGUILayout = false;

        cine = new GameObject("Cinematic Camera").AddComponent<Camera>();
        cine.fieldOfView = 55;
        cine.nearClipPlane = 0.1f;
        cine.farClipPlane = 300f;
        cine.layerCullDistances = player.layerCullDistances;
        cine.layerCullSpherical = true;
        var urp = cine.GetUniversalAdditionalCameraData();
        if (urp != null)
        {
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urp.antialiasingQuality = AntialiasingQuality.Medium;
            urp.renderPostProcessing = true;
        }
        cineEar = cine.gameObject.AddComponent<AudioListener>();
        cineEar.enabled = false;
        cine.enabled = false;

        music = gameObject.AddComponent<AudioSource>();
        music.clip = Fx.Music();
        music.loop = true;
        music.volume = 0;
        wind = cine.gameObject.AddComponent<AudioSource>();
        wind.clip = Fx.Wind();
        wind.loop = true;
        wind.volume = 0;
    }

    public void Play(MonoBehaviour vehicle, string viewer, string vehicleTitle, Color color)
    {
        if (vehicle == null || !(vehicle is ICutsceneTarget)) return;
        target = vehicle;
        who = viewer ?? "";
        title = vehicleTitle;
        titleColor = color;
        phase = 1;
        phaseAt = Time.time;
        fromPos = playerCam.transform.position;
        fromRot = playerCam.transform.rotation;
        camPos = fromPos;
        camRot = fromRot;

        cine.transform.SetPositionAndRotation(fromPos, fromRot);
        cine.enabled = true;
        playerCam.enabled = false;
        if (playerEar != null) playerEar.enabled = false;
        cineEar.enabled = true;
        ActiveCam = cine;
        game.SetPlayerFrozen(true);

        AudioSource.PlayClipAtPoint(Fx.Whoosh(), fromPos, 0.9f);
        music.time = 0;
        music.Play();
        wind.Play();
        if (who.Length > 0) Viewers.Avatar(who);
    }

    public void Shake(float amount) => shake = Mathf.Max(shake, amount);

    void Update()
    {
        if (phase == 0) { bars = Mathf.MoveTowards(bars, 0, Time.deltaTime * 2.5f); return; }
        float dt = Time.deltaTime;
        float t = Time.time - phaseAt;
        bars = Mathf.MoveTowards(bars, phase == 3 ? 0 : 1, dt * 2.5f);
        music.volume = Mathf.MoveTowards(music.volume, phase == 3 ? 0 : 0.5f, dt * 1.2f);
        wind.volume = Mathf.MoveTowards(wind.volume, phase == 3 ? 0 : (title.StartsWith("HELI") ? 0.45f : 0.15f), dt);

        var tg = target as ICutsceneTarget;
        bool alive = target != null;
        Vector3 wantPos = camPos, look = camPos + camRot * Vector3.forward;
        if (alive) tg.Shot(out wantPos, out look);
        var wantRot = Quaternion.LookRotation((look - wantPos).sqrMagnitude > 1e-4f ? look - wantPos : Vector3.forward);

        switch (phase)
        {
            case 1:   // let do vozila, glatko
                float k = Smooth(t / FlyIn);
                camPos = Vector3.Lerp(fromPos, wantPos, k);
                camRot = Quaternion.Slerp(fromRot, wantRot, k);
                if (t >= FlyIn) { phase = 2; phaseAt = Time.time; }
                break;
            case 2:   // prati vozilo
                camPos = Vector3.Lerp(camPos, wantPos, 1f - Mathf.Exp(-4f * dt));
                camRot = Quaternion.Slerp(camRot, wantRot, 1f - Mathf.Exp(-5f * dt));
                if (!alive || tg.CutsceneDone || t > MaxTrack) Back();
                break;
            case 3:   // nazad igracu
                float b = Smooth(t / FlyBack);
                var pPos = playerCam.transform.position;
                var pRot = playerCam.transform.rotation;
                cine.transform.SetPositionAndRotation(Vector3.Lerp(fromPos, pPos, b), Quaternion.Slerp(fromRot, pRot, b));
                if (t >= FlyBack) End();
                return;
        }

        shake = Mathf.MoveTowards(shake, 0, dt * 2f);
        float st = Time.time * 20f;
        var jitter = Quaternion.Euler((Mathf.PerlinNoise(st, 1f) - 0.5f) * shake * 3f, (Mathf.PerlinNoise(2f, st) - 0.5f) * shake * 3f, 0);
        cine.transform.SetPositionAndRotation(camPos, camRot * jitter);
    }

    void Back()
    {
        phase = 3;
        phaseAt = Time.time;
        fromPos = cine.transform.position;
        fromRot = cine.transform.rotation;
        AudioSource.PlayClipAtPoint(Fx.Whoosh(), fromPos, 0.8f);
    }

    void End()
    {
        phase = 0;
        cine.enabled = false;
        cineEar.enabled = false;
        playerCam.enabled = true;
        if (playerEar != null) playerEar.enabled = true;
        ActiveCam = null;
        music.Stop();
        wind.Stop();
        game.SetPlayerFrozen(false);
    }

    static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    // crne trake + banner s profilnom, imenom i nazivom vozila
    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || bars <= 0.001f) return;
        float s = Screen.height / 1080f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        float vw = Screen.width / s;
        float bh = 130f * Smooth(bars);
        var old = GUI.color;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0, 0, vw, bh), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(0, 1080 - bh, vw, bh), Texture2D.whiteTexture);
        GUI.color = old;

        if (big == null)
        {
            var font = Resources.Load<Font>("CounterFont");
            big = new GUIStyle(GUI.skin.label) { fontSize = 54, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
            small = new GUIStyle(big) { fontSize = 34 };
            letter = new GUIStyle(big) { alignment = TextAnchor.MiddleCenter, fontSize = 70 };
            if (font != null) { big.font = font; small.font = font; letter.font = font; }
            big.normal.textColor = small.normal.textColor = letter.normal.textColor = Color.white;
        }

        // banner dolje na sredini: [profilna] NASLOV / ime
        float a = Smooth(bars);
        GUI.color = new Color(1, 1, 1, a);
        float pic = 150f, cx = vw / 2f, by = 1080f - bh - pic * 0.55f;
        float textW = 620f, total = pic + 24f + textW, x0 = cx - total / 2f;
        var r = new Rect(x0, by, pic, pic);
        if (who.Length > 0 && ViewerTags.ShowPictures)
        {
            var tex = Viewers.Avatar(who);
            if (tex != null) GUI.DrawTexture(r, tex);
            else { GUI.DrawTexture(r, Viewers.Letter(who)); GUI.Label(r, Viewers.Initial(who), letter); }
        }
        else x0 += pic / 2f;
        Outlined(new Rect(x0 + pic + 24f, by + 10, textW, 70), title, big, new Color(titleColor.r, titleColor.g, titleColor.b, a), 4f, a);
        if (who.Length > 0) Outlined(new Rect(x0 + pic + 24f, by + 78, textW, 50), "from " + who, small, new Color(1, 1, 1, a), 3f, a);
        GUI.color = old;
        GUI.matrix = Matrix4x4.identity;
    }

    static void Outlined(Rect r, string text, GUIStyle st, Color fill, float th, float alpha)
    {
        var old = GUI.color;
        GUI.color = new Color(0, 0, 0, alpha);
        for (int i = 0; i < 8; i++)
        {
            float an = i * Mathf.PI / 4f;
            GUI.Label(new Rect(r.x + Mathf.Cos(an) * th, r.y + Mathf.Sin(an) * th, r.width, r.height), text, st);
        }
        GUI.color = fill;
        GUI.Label(r, text, st);
        GUI.color = old;
    }
}
