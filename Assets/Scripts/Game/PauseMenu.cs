using UnityEngine;

// pauza meni (Esc): RESUME, SETTINGS, RESTART, QUIT.
// igra NE stoji: giftovi se odigravaju i dalje, samo ti ne mozes hodati ni prati dok je meni otvoren.
// postavke (glazba, zvukovi, mis, FPS) se pamte na ovom racunalu
public class PauseMenu : MonoBehaviour
{
    public static bool IsOpen { get; private set; }
    public static float MusicPref = 1f, SoundPref = 1f, MouseSens = 1f;

    enum Page { Main, Settings, Restart, Quit }
    ParkingGame game;
    Page page;
    float openedAt;
    string hover, pressed;
    int dragSlider = -1;
    GUIStyle btn, title, label, small;
    Texture2D logo;

    static readonly Color Lime = new Color(0.72f, 1f, 0.36f);
    static readonly Color Ink = new Color(0.04f, 0.05f, 0.08f);
    static readonly Color Green = new Color(0.22f, 0.78f, 0.24f);
    static readonly Color Orange = new Color(1f, 0.6f, 0.1f);
    static readonly Color Purple = new Color(0.56f, 0.32f, 0.96f);
    static readonly Color Red = new Color(0.92f, 0.22f, 0.24f);
    static readonly Color Blue = new Color(0.2f, 0.55f, 1f);
    static readonly Color Grey = new Color(0.35f, 0.38f, 0.45f);

    const float W = 820f, H = 1080f;

    public void Init(ParkingGame g)
    {
        game = g;
        MusicPref = PlayerPrefs.GetFloat("pw_music", 1f);
        SoundPref = PlayerPrefs.GetFloat("pw_sound", 1f);
        MouseSens = PlayerPrefs.GetFloat("pw_mouse", 1f);
        if (PlayerPrefs.HasKey("pw_fps")) game.FpsShown = PlayerPrefs.GetInt("pw_fps") == 1;
        AudioListener.volume = SoundPref;
    }

    void Awake() => useGUILayout = false;

    void Update()
    {
        if (Controls.Escape)
        {
            if (!IsOpen) Open();
            else if (page != Page.Main) page = Page.Main;
            else Close();
        }
    }

    void Open()
    {
        IsOpen = true;
        page = Page.Main;
        openedAt = Time.unscaledTime;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Close()
    {
        IsOpen = false;
        dragSlider = -1;
        Save();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Save()
    {
        PlayerPrefs.SetFloat("pw_music", MusicPref);
        PlayerPrefs.SetFloat("pw_sound", SoundPref);
        PlayerPrefs.SetFloat("pw_mouse", MouseSens);
        PlayerPrefs.SetInt("pw_fps", game.FpsShown ? 1 : 0);
        PlayerPrefs.Save();
    }

    // ---- crtanje i klikovi (u prostoru dizajna 820 x 1080, smanjeno da stane) ----
    float s, ox, oy;
    Vector2 mouse;
    bool click, down, held;

    void OnGUI()
    {
        if (!IsOpen) return;
        GUI.depth = -30;
        GUI.matrix = Matrix4x4.identity;   // mis u koordinatama ekrana
        var e = Event.current;
        s = Mathf.Min(Screen.width / W, Screen.height / H);
        ox = (Screen.width - W * s) / 2f;
        oy = (Screen.height - H * s) / 2f;
        mouse = (e.mousePosition - new Vector2(ox, oy)) / s;
        click = e.type == EventType.MouseUp && e.button == 0;
        down = e.type == EventType.MouseDown && e.button == 0;
        if (down) held = true;
        if (e.type == EventType.MouseUp) { dragSlider = -1; held = false; }

        if (btn == null)
        {
            btn = Hud.Make(46); title = Hud.Make(84); label = Hud.Make(34); small = Hud.Make(26);
            label.alignment = TextAnchor.MiddleLeft;
            logo = Resources.Load<Texture2D>("TikkitLogo");
        }

        bool paint = e.type == EventType.Repaint;
        GUI.matrix = Matrix4x4.identity;
        if (paint) Hud.Box(new Rect(0, 0, Screen.width, Screen.height), new Color(0.02f, 0.03f, 0.05f, 0.6f));

        float t = Time.unscaledTime - openedAt;
        float pop = t < 0.18f ? Mathf.Lerp(0.88f, 1f, 1f - (1f - t / 0.18f) * (1f - t / 0.18f)) : 1f;
        GUI.matrix = Matrix4x4.Translate(new Vector3(Screen.width / 2f, Screen.height / 2f, 0)) * Matrix4x4.Scale(new Vector3(s * pop, s * pop, 1)) * Matrix4x4.Translate(new Vector3(-W / 2f, -H / 2f, 0));
        string newHover = null;

        // ploca
        var panel = new Rect(70, 200, 680, page == Page.Settings ? 870 : page == Page.Main ? 740 : 700);
        if (paint)
        {
            Round(new Rect(panel.x, panel.y + 14, panel.width, panel.height), new Color(0, 0, 0, 0.45f), 44f);
            Round(panel, new Color(0.08f, 0.09f, 0.14f, 0.97f), 44f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Lime, 6f, 44f);
            // natpis na vrhu
            var tag = new Rect(W / 2f - 230, panel.y - 62, 460, 124);
            Round(new Rect(tag.x, tag.y + 10, tag.width, tag.height), new Color(0, 0, 0, 0.4f), 62f);
            Round(tag, Lime, 62f);
            Round(new Rect(tag.x + 10, tag.y + 8, tag.width - 20, tag.height * 0.45f), new Color(1, 1, 1, 0.25f), 50f);
            string head = page == Page.Main ? "PAUSED" : page == Page.Settings ? "SETTINGS" : page == Page.Restart ? "RESTART" : "QUIT?";
            title.fontSize = 76;
            Hud.Outlined(tag, head, title, Color.white, 1f, 6f);
        }

        float y = panel.y + 110;
        if (page == Page.Main)
        {
            if (Button(ref newHover, "resume", new Rect(150, y, 520, 104), "RESUME", Green)) Close(); y += 132;
            if (Button(ref newHover, "settings", new Rect(150, y, 520, 104), "SETTINGS", Orange)) page = Page.Settings; y += 132;
            if (Button(ref newHover, "restart", new Rect(150, y, 520, 104), "RESTART", Purple)) page = Page.Restart; y += 132;
            if (Button(ref newHover, "quit", new Rect(150, y, 520, 104), "QUIT GAME", Red)) page = Page.Quit; y += 132;
        }
        else if (page == Page.Settings)
        {
            Slider(0, "MUSIC", y, ref MusicPref, 0f, 1f, Mathf.RoundToInt(MusicPref * 100) + "%"); y += 120;
            float sp = SoundPref;
            Slider(1, "SOUNDS", y, ref SoundPref, 0f, 1f, Mathf.RoundToInt(SoundPref * 100) + "%"); y += 120;
            if (sp != SoundPref) AudioListener.volume = SoundPref;
            Slider(2, "MOUSE", y, ref MouseSens, 0.2f, 3f, MouseSens.ToString("0.0") + "x"); y += 120;
            // FPS: prekidac
            if (paint) { label.fontSize = 34; Hud.Outlined(new Rect(150, y, 300, 70), "SHOW FPS", label, Color.white, 1f, 3f); }
            var tg = new Rect(550, y + 8, 120, 56);
            bool on = game.FpsShown;
            if (paint)
            {
                Round(tg, on ? Green : Grey, 28f);
                Round(new Rect(on ? tg.xMax - 52 : tg.x + 4, tg.y + 4, 48, 48), Color.white, 24f);
            }
            if (tg.Contains(mouse)) { newHover = "fps"; if (down) pressed = "fps"; }
            if (click && pressed == "fps" && tg.Contains(mouse)) game.FpsShown = !on;
            y += 110;
            if (Button(ref newHover, "back", new Rect(210, y, 400, 96), "BACK", Blue)) { Save(); page = Page.Main; }
        }
        else if (page == Page.Restart)
        {
            if (Button(ref newHover, "newday", new Rect(130, y, 560, 104), "NEW DAY", Purple)) { game.Restart(false); Close(); }
            if (paint) { small.fontSize = 26; Hud.Outlined(new Rect(130, y + 104, 560, 40), "parking dirty again, wins stay", small, new Color(0.8f, 0.82f, 0.9f), 1f, 0f); }
            y += 170;
            if (Button(ref newHover, "fullreset", new Rect(130, y, 560, 104), "FULL RESET", Red)) { game.Restart(true); Close(); }
            if (paint) Hud.Outlined(new Rect(130, y + 104, 560, 40), "new day and wins back to 0", small, new Color(0.8f, 0.82f, 0.9f), 1f, 0f);
            y += 190;
            if (Button(ref newHover, "back", new Rect(210, y, 400, 96), "BACK", Blue)) page = Page.Main;
        }
        else
        {
            if (paint) { label.fontSize = 36; var c = label.alignment; label.alignment = TextAnchor.MiddleCenter; Hud.Outlined(new Rect(100, y - 10, 620, 80), "close the game?", label, Color.white, 1f, 3f); label.alignment = c; }
            y += 110;
            if (Button(ref newHover, "quityes", new Rect(150, y, 520, 104), "YES, QUIT", Red)) Application.Quit();
            y += 132;
            if (Button(ref newHover, "quitno", new Rect(150, y, 520, 104), "NO", Green)) page = Page.Main;
        }

        // tikkit logo dolje u ploci
        if (paint && logo != null)
        {
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, 0.7f);
            GUI.DrawTexture(new Rect(W / 2f - 28, panel.yMax - 74, 56, 56), logo);
            GUI.color = old;
        }

        if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag || e.type == EventType.Repaint) hover = newHover;
        if (click) pressed = null;
        if (e.type == EventType.MouseDown || e.type == EventType.MouseUp || e.type == EventType.MouseDrag) e.Use();
        GUI.matrix = Matrix4x4.identity;
    }

    // sareni gumb: sjena, boja, sjaj gore, tekst. vraca true na klik
    bool Button(ref string newHover, string id, Rect r, string text, Color c)
    {
        bool over = r.Contains(mouse);
        if (over) newHover = id;
        if (over && down) pressed = id;
        bool held = over && pressed == id && this.held;
        if (Event.current.type == EventType.Repaint)
        {
            float k = held ? 0.97f : hover == id ? 1.04f : 1f;
            var rr = new Rect(r.center.x - r.width * k / 2f, r.center.y - r.height * k / 2f, r.width * k, r.height * k);
            float rad = rr.height / 2f;
            var dark = new Color(c.r * 0.55f, c.g * 0.55f, c.b * 0.55f, 1f);
            Round(new Rect(rr.x, rr.y + (held ? 4 : 9), rr.width, rr.height), dark, rad);
            Round(new Rect(rr.x, rr.y + (held ? 4 : 0), rr.width, rr.height), hover == id ? Color.Lerp(c, Color.white, 0.15f) : c, rad);
            Round(new Rect(rr.x + 14, rr.y + (held ? 4 : 0) + 8, rr.width - 28, rr.height * 0.42f), new Color(1, 1, 1, 0.28f), rad * 0.8f);
            GUI.DrawTexture(new Rect(rr.x, rr.y + (held ? 4 : 0), rr.width, rr.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(1, 1, 1, 0.55f), 4f, rad);
            btn.fontSize = Mathf.RoundToInt(46 * k);
            Hud.Outlined(new Rect(rr.x, rr.y + (held ? 4 : 0), rr.width, rr.height), text, btn, Color.white, 1f, 4f);
        }
        return Event.current.type == EventType.MouseUp && Event.current.button == 0 && over && pressed == id;
    }

    void Slider(int id, string name, float y, ref float v, float min, float max, string shown)
    {
        var track = new Rect(150, y + 70, 520, 22);
        var hit = new Rect(track.x - 20, track.y - 24, track.width + 40, track.height + 48);
        if (down && hit.Contains(mouse)) dragSlider = id;
        if (dragSlider == id && (Event.current.type == EventType.MouseDown || Event.current.type == EventType.MouseDrag))
            v = Mathf.Lerp(min, max, Mathf.Clamp01((mouse.x - track.x) / track.width));
        if (Event.current.type != EventType.Repaint) return;
        label.fontSize = 34;
        Hud.Outlined(new Rect(150, y, 300, 56), name, label, Color.white, 1f, 3f);
        var ra = label.alignment; label.alignment = TextAnchor.MiddleRight;
        Hud.Outlined(new Rect(470, y, 200, 56), shown, label, Lime, 1f, 3f);
        label.alignment = ra;
        float f = Mathf.InverseLerp(min, max, v);
        Round(track, new Color(1, 1, 1, 0.15f), 11f);
        if (f > 0.02f) Round(new Rect(track.x, track.y, track.width * f, track.height), Lime, 11f);
        float kx = track.x + track.width * f;
        Round(new Rect(kx - 22, track.center.y - 22, 44, 44), Ink, 22f);
        Round(new Rect(kx - 18, track.center.y - 18, 36, 36), Color.white, 18f);
    }

    static void Round(Rect r, Color c, float radius)
    {
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, radius);
    }
}
