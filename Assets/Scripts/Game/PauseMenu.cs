using UnityEngine;

// pauza meni (Esc): RESUME, SETTINGS, RESTART, QUIT.
// igra NE stoji: giftovi se odigravaju i dalje, samo ti ne mozes hodati ni prati dok je meni otvoren.
// postavke igre (velicina parkinga, pocetno blato, brojac, ekran, zvuk) se pamte na ovom racunalu
public class PauseMenu : MonoBehaviour
{
    public static bool IsOpen { get; private set; }
    public static float MusicPref = 1f, SoundPref = 1f, MouseSens = 1f;

    enum Page { Main, Settings, Restart, Quit }
    static readonly string[] Tabs = { "GAME", "COUNTER", "SCREEN", "VIDEO", "SOUND" };
    int tab;
    // tipkanje (naslov brojaca, pocetni led)
    string editing;
    string editText = "";

    static readonly string[] ColorIds = { "cream", "white", "yellow", "green", "cyan", "pink", "orange", "red" };
    static readonly string[] ColorNames = { "CREAM", "WHITE", "YELLOW", "GREEN", "CYAN", "PINK", "ORANGE", "RED" };
    static readonly string[] PlaceIds = { "top", "left", "right", "bottom" };
    static readonly string[] PlaceNames = { "TOP", "TOP LEFT", "TOP RIGHT", "BOTTOM" };
    static readonly string[] LegendIds = { "always", "cycle", "off" };
    static readonly string[] LegendNames = { "ALWAYS", "20 S OF EVERY MIN", "OFF" };
    int pendingSize = -1;     // velicina parkinga: primijeni se kad zatvoris meni (scena se ucita ponovo)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => IsOpen = false;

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
        game.ApplyVolume();
    }

    void Awake() => useGUILayout = false;

    void Update()
    {
        if (editing != null)     // tipkanje broja ili naslova
        {
            if (Controls.Backspace && editText.Length > 0) editText = editText.Substring(0, editText.Length - 1);
            if (Controls.Escape) CancelEdit();
            else if (Controls.Enter) EndEdit();
            return;
        }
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
        pendingSize = ParkingWorld.Size;
        openedAt = Time.unscaledTime;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void OnApplicationQuit() { if (game != null) Save(); }      // X na prozoru ili QUIT: glasnoca i mis ostanu zapamceni

    void OnDestroy() { StopTyping(); IsOpen = false; }

    void StopTyping() { Controls.Listen(false); Controls.Typed -= Typed; }

    void BeginEdit(string key, string text)
    {
        EndEdit();
        editing = key;
        editText = text ?? "";
        Controls.Typed += Typed;
        Controls.Listen(true);
    }

    void Typed(char ch)
    {
        if (editing == null || char.IsControl(ch)) return;
        if (editing == "start_dirt") { if (char.IsDigit(ch) && editText.Length < 8) editText += ch; }
        else if (editText.Length < 24) editText += ch;
    }

    // ESC: odustani, ostaje kako je bilo
    void CancelEdit()
    {
        editing = null;
        StopTyping();
    }

    void EndEdit()
    {
        if (editing == null) return;
        string k = editing;
        editing = null;
        StopTyping();
        if (k == "start_dirt")
        {
            if (float.TryParse(editText, out float v)) Put(LocalSettings.StartKey, Mathf.Clamp(v, 1000f, LocalSettings.MaxStart));
        }
        else { LocalSettings.Set(k, editText.Trim()); game.LoadSettings(); }
    }

    void Put(string k, float v) { LocalSettings.Set(k, v); game.LoadSettings(); }
    void Put(string k, bool v) { LocalSettings.Set(k, v); game.LoadSettings(); }
    void Put(string k, string v) { LocalSettings.Set(k, v); game.LoadSettings(); }

    void Close()
    {
        EndEdit();
        IsOpen = false;
        dragSlider = -1;
        Save();
        // nova velicina parkinga: spremi i ucitaj scenu ponovo (novi dan, WINS ostaje)
        if (pendingSize >= 0 && pendingSize != ParkingWorld.Size)
        {
            game.PrepareReload();      // giftovi koji cekaju prelaze na novi parking
            PlayerPrefs.SetInt("pw_size", pendingSize);
            PlayerPrefs.Save();
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
            return;
        }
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
        if (paint) Hud.Box(new Rect(0, 0, Screen.width, Screen.height), new Color(0.02f, 0.03f, 0.05f, page == Page.Settings && tab >= 1 && tab <= 3 ? 0.15f : 0.6f));   // brojac i tabele se vide dok ih namjestas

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
            if (down && editing != null) EndEdit();     // klik bilo gdje zavrsi tipkanje
            var c = game.Settings;
            for (int i = 0; i < Tabs.Length; i++)
                if (Tab(ref newHover, i, new Rect(94 + i * 127, panel.y + 86, 122, 60))) { tab = i; dragSlider = -1; }
            y = panel.y + 176;
            const float Row = 112f;
            if (tab == 0)
            {
                int ps = Pick(ref newHover, "size", "PARKING", y, ParkingWorld.SizeNames[pendingSize < 0 ? ParkingWorld.Size : pendingSize], false);
                if (ps != 0) pendingSize = ((pendingSize < 0 ? ParkingWorld.Size : pendingSize) + ps + ParkingWorld.SizeNames.Length) % ParkingWorld.SizeNames.Length;
                if (paint && pendingSize >= 0 && pendingSize != ParkingWorld.Size)
                { small.fontSize = 22; Hud.Outlined(new Rect(150, y + 88, 520, 28), "new day on the new parking when you close the menu", small, Lime, 1f, 0f); }
                y += Row;
                int d = Pick(ref newHover, "start_dirt", "START DIRT", y, editing == "start_dirt" ? editText : c.start_dirt.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), true);
                if (d == 2) BeginEdit("start_dirt", "");
                else if (d != 0) Put(LocalSettings.StartKey, Mathf.Clamp(c.start_dirt + d * 100000f, 10000f, LocalSettings.MaxStart));
                if (paint) { small.fontSize = 22; Hud.Outlined(new Rect(150, y + 88, 520, 28), "parking + wall + cars, starts with the next new day", small, new Color(0.8f, 0.82f, 0.9f), 1f, 0f); }
                y += Row;
                Num(1, "hold_seconds", "HOLD TO WIN", y, c.hold_seconds, 5f, 120f, 5f, " s"); y += Row;
                Num(2, "win_goal", "WINS GOAL", y, c.win_goal, 0f, 20f, 1f, ""); y += Row;
                Slider(4, "SENSITIVITY", y, ref MouseSens, 0.2f, 3f, MouseSens.ToString("0.0") + "x"); y += Row;
            }
            else if (tab == 1)
            {
                int d = Pick(ref newHover, "counter_title", "TITLE", y, editing == "counter_title" ? editText : c.counter_title, true, false);
                if (d == 2) BeginEdit("counter_title", c.counter_title);
                y += Row;
                Choice(ref newHover, "counter_color", "COLOR", y, c.counter_color, ColorIds, ColorNames); y += Row;
                Choice(ref newHover, "counter_place", "POSITION", y, c.counter_place, PlaceIds, PlaceNames); y += Row;
                Num(1, "counter_size", "SIZE", y, c.counter_size, 20f, 150f, 5f, "%"); y += Row;
                Toggle(ref newHover, "show_wins", "SHOW WINS", y, c.show_wins); y += Row;
            }
            else if (tab == 2)
            {
                Toggle(ref newHover, "show_leaderboard", "LEADERBOARD", y, c.show_leaderboard); y += Row;
                Num(1, "leaderboard_size", "LEADERBOARD SIZE", y, c.leaderboard_size, 20f, 150f, 5f, "%"); y += Row;
                Choice(ref newHover, "legend_mode", "GIFT LIST", y, c.legend_mode, LegendIds, LegendNames); y += Row;
                Toggle(ref newHover, "show_avatars", "PROFILE PICTURES", y, c.show_avatars); y += Row;
            }
            else if (tab == 3)
            {
                Toggle(ref newHover, "cutscenes", "MOVIE CAMERA", y, c.cutscenes); y += Row;
                Toggle(ref newHover, "fps", "SHOW FPS", y, game.FpsShown); y += Row;
                Toggle(ref newHover, "limit", "LIMIT TO 60 FPS (FOR OBS)", y, ParkingGame.Limit60); y += Row;
            }
            else
            {
                Slider(1, "MUSIC", y, ref MusicPref, 0f, 1f, Mathf.RoundToInt(MusicPref * 100) + "%"); y += Row;
                float sp = SoundPref;
                Slider(2, "SOUNDS", y, ref SoundPref, 0f, 1f, Mathf.RoundToInt(SoundPref * 100) + "%"); y += Row;
                if (sp != SoundPref) game.ApplyVolume();
            }
            if (Button(ref newHover, "back", new Rect(210, panel.yMax - 118, 400, 88), "BACK", Blue)) { EndEdit(); Save(); page = Page.Main; }
        }
        else if (page == Page.Restart)
        {
            if (Button(ref newHover, "newday", new Rect(130, y, 560, 104), "NEW DAY", Purple)) { game.Restart(false); Close(); }
            if (paint) { small.fontSize = 26; Hud.Outlined(new Rect(130, y + 104, 560, 40), "lot dirty again, wins stay", small, new Color(0.8f, 0.82f, 0.9f), 1f, 0f); }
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

        // verzija i zasluge
        if (paint && page == Page.Main)
        {
            small.fontSize = 20;
            Hud.Outlined(new Rect(100, panel.yMax + 14, 620, 30), "PARKING WASH  v" + Application.version + "   BY TIKKIT   FONT: LILITA ONE (OFL)", small, new Color(0.8f, 0.82f, 0.9f), 0.8f, 1.5f);
        }

        // tikkit logo dolje u ploci
        if (paint && logo != null && page != Page.Settings)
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

    bool Hit(ref string newHover, string id, Rect r)
    {
        bool over = r.Contains(mouse);
        if (over) { newHover = id; if (down) pressed = id; }
        return click && over && pressed == id;
    }

    bool Tab(ref string newHover, int i, Rect r)
    {
        bool hit = Hit(ref newHover, "tab" + i, r);
        if (Event.current.type == EventType.Repaint)
        {
            Round(r, tab == i ? Orange : hover == "tab" + i ? Grey : new Color(1, 1, 1, 0.1f), 30f);
            btn.fontSize = 21;
            Hud.Outlined(r, Tabs[i], btn, Color.white, 1f, 2.5f);
        }
        return hit;
    }

    void Name(string name, float y)
    {
        label.fontSize = 34;
        Hud.Outlined(new Rect(150, y, 400, 56), name, label, Color.white, 1f, 3f);
    }

    // broj na klizacu, zaokruzen na korak
    void Num(int id, string key, string name, float y, float v, float min, float max, float step, string unit)
    {
        float n = v;
        Slider(id, name, y, ref n, min, max, (step < 1f ? v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : key == "win_goal" && v < 1f ? "OFF" : Mathf.RoundToInt(v).ToString()) + unit);
        if (n == v) return;
        n = Mathf.Clamp(Mathf.Round(n / step) * step, min, max);
        if (!Mathf.Approximately(n, v)) Put(key, n);
    }

    void Toggle(ref string newHover, string key, string name, float y, bool on)
    {
        var tg = new Rect(550, y + 22, 120, 56);
        if (Event.current.type == EventType.Repaint)
        {
            Name(name, y + 22);
            Round(tg, on ? Green : Grey, 28f);
            Round(new Rect(on ? tg.xMax - 52 : tg.x + 4, tg.y + 4, 48, 48), Color.white, 24f);
        }
        if (!Hit(ref newHover, key, tg)) return;
        if (key == "fps") game.FpsShown = !on; else if (key == "limit") ParkingGame.Limit60 = !on; else Put(key, !on);
    }

    void Choice(ref string newHover, string key, string name, float y, string now, string[] ids, string[] names)
    {
        int i = Mathf.Max(0, System.Array.IndexOf(ids, now));
        int d = Pick(ref newHover, key, name, y, names[i], false);
        if (d == 0) return;
        int k = (i + d + ids.Length) % ids.Length;
        Put(key, ids[k]);
    }

    // ime iznad, ispod [<] vrijednost [>]. vraca -1 / +1, ili 2 = klik na vrijednost (tipkanje)
    int Pick(ref string newHover, string key, string name, float y, string shown, bool typed, bool arrows = true)
    {
        var l = new Rect(150, y + 44, 56, 46);
        var r = new Rect(614, y + 44, 56, 46);
        var m = arrows ? new Rect(214, y + 44, 392, 46) : new Rect(150, y + 44, 520, 46);
        int res = 0;
        if (arrows && Hit(ref newHover, key + "<", l)) res = -1;
        if (arrows && Hit(ref newHover, key + ">", r)) res = 1;
        if (typed && Hit(ref newHover, key + "=", m)) res = 2;
        if (Event.current.type == EventType.Repaint)
        {
            Name(name, y - 10);
            bool ed = editing == key;
            Round(m, ed ? new Color(1, 1, 1, 0.28f) : new Color(1, 1, 1, typed && hover == key + "=" ? 0.2f : 0.1f), 23f);
            btn.fontSize = 32;
            if (ed && Time.unscaledTime % 1f < 0.5f) shown += "|";
            if (!ed && string.IsNullOrEmpty(shown)) shown = "NO TITLE";
            Hud.Outlined(m, shown, btn, Lime, 1f, 3f);
            if (arrows)
            {
                Round(l, hover == key + "<" ? Blue : Grey, 23f);
                Round(r, hover == key + ">" ? Blue : Grey, 23f);
                Hud.Outlined(l, "<", btn, Color.white, 1f, 2f);
                Hud.Outlined(r, ">", btn, Color.white, 1f, 2f);
            }
        }
        return res;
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
        Hud.Outlined(new Rect(150, y, 400, 56), name, label, Color.white, 1f, 3f);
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
