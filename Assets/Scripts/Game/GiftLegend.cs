using System.Collections.Generic;
using UnityEngine;

// legenda giftova: slaze se SAMO iz Tikkit.Rules (pravila koja streamer postavi u Tikkitu), nikad iz postavki.
// lijevo sto pomaze (zeleno), desno sto odmaze (crveno). red = slicica gifta + mala ikona efekta + broj za 1 gift.
// prikaz: legend_mode = always / cycle (20 s vidljivo, 40 s skriveno) / off
public class GiftLegend : MonoBehaviour
{
    class Row { public bool help; public Texture2D pic; public string label; public Texture2D icon; public string value; public bool named; }

    ParkingGame game;
    readonly List<Row> left = new List<Row>(), right = new List<Row>();
    readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
    GUIStyle valSt, nameSt;
    bool dirty = true;

    static readonly Color Green = new Color(0.3f, 1f, 0.42f);
    static readonly Color Red = new Color(1f, 0.33f, 0.3f);

    static readonly HashSet<string> Helps = new HashSet<string> { "helper", "turbo", "fire_truck", "rain", "save", "free", "clean_all" };
    static readonly HashSet<string> Harms = new HashSet<string> { "add_mud", "garbage_truck", "helicopter", "reset", "jail", "dirty_all", "mud_monster" };

    public void Init(ParkingGame g)
    {
        game = g;
        Tikkit.OnRules += Rebuild;
        Tikkit.OnSettings += Rebuild;   // brojevi ovise o postavkama
    }

    void OnDestroy()
    {
        Tikkit.OnRules -= Rebuild;
        Tikkit.OnSettings -= Rebuild;
    }

    void Rebuild() => dirty = true;

    Texture2D Icon(string name)
    {
        if (icons.TryGetValue(name, out var t)) return t;
        t = name == "save" ? Resources.Load<Texture2D>("Shield") : Resources.Load<Texture2D>("Icons/" + name);
        icons[name] = t;
        return t;
    }

    void Build()
    {
        dirty = false;
        missing = false;
        left.Clear(); right.Clear();
        foreach (var r in Tikkit.Rules)
        {
            if (r == null || string.IsNullOrEmpty(r.action)) continue;
            bool help = Helps.Contains(r.action);
            if (!help && !Harms.Contains(r.action)) continue;   // like_bar, reset_wins...: nisu u legendi
            var row = new Row { help = help, icon = Icon(r.action), value = Value(r.action, System.Math.Max(1, r.amount)) };
            string trig = r.trigger ?? "";
            if (trig == "gift" && r.gift != null && r.gift.id > 0)
            {
                row.pic = Tikkit.GiftPicture(r.gift);
                row.label = r.gift.name ?? "";
                if (row.pic == null) missing = true;
            }
            else if (trig == "gift")
            {
                row.named = true;
                row.pic = Icon("gift");
                row.label = r.max_coins > 0 ? r.min_coins + "-" + r.max_coins : (r.min_coins > 0 ? r.min_coins + "+" : "ANY");
            }
            else if (trig == "likes") { row.named = true; row.pic = Icon("likes"); row.label = Mathf.Max(1, r.every) + " LIKES"; }
            else if (trig == "follow" || trig == "follows") { row.named = true; row.pic = Icon("follow"); row.label = r.every > 1 ? r.every + " FOLLOWS" : "FOLLOW"; }
            else if (trig == "share") { row.named = true; row.pic = Icon("share"); row.label = r.every > 1 ? r.every + " SHARES" : "SHARE"; }
            else if (trig == "sub") { row.named = true; row.pic = Icon("sub"); row.label = "SUB"; }
            else if (trig == "chat") { row.named = true; row.pic = Icon("chat"); row.label = string.IsNullOrEmpty(r.text) ? "CHAT" : r.text; }
            else continue;
            (help ? left : right).Add(row);
        }
    }

    // sto jedno okidanje (1 gift) TOCNO napravi: iznos izabran kod akcije u Tikkitu (isto kao u igri)
    string Value(string action, long amt)
    {
        var c = game.Settings;
        long units = ParkingGame.DefaultUnits(action);
        if (units > 0) units = amt > 1 && amt >= 100 ? amt : units * amt;
        switch (action)
        {
            case "add_mud": case "garbage_truck": case "helicopter": return "+" + DirtCounter.Short(units);
            case "mud_monster": return "UP TO +" + DirtCounter.Short(units);
            case "dirty_all": return "ALL";
            case "reset": return "RESET";
            case "jail": return Mathf.RoundToInt(c.jail_seconds * amt) + "s";
            case "helper": case "fire_truck": case "rain": return "\u2212" + DirtCounter.Short(units);
            case "turbo": return Mathf.RoundToInt(c.turbo_seconds * amt) + "s";
            case "clean_all": return "ALL";
            case "save": return "SAVE";
            case "free": return "FREE";
        }
        return "";
    }

    void Awake() => useGUILayout = false;

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || game == null) return;
        if (game.ResultsUp || (game.Cut != null && game.Cut.Playing)) return;
        string mode = game.Settings.legend_mode;
        if (mode == "off") return;
        float alpha = 1f;
        if (mode == "cycle")
        {
            float t = Time.time % 60f;
            if (t > 20f) return;
            alpha = Mathf.Clamp01(t / 0.5f) * Mathf.Clamp01((20f - t) / 0.5f);
        }
        // slicica gifta se mozda jos skida u Tikkitu: probaj opet svake 2 s dok ne stigne
        if (dirty || (missing && Time.unscaledTime > nextTry)) { nextTry = Time.unscaledTime + 2f; Build(); }
        if (left.Count == 0 && right.Count == 0) return;

        Hud.Begin(out float vw, out float vh);
        bool tall = vh > vw * 1.05f;
        if (tall && game.CenterBusy) return;       // uspravno: SAVE i HOLD trebaju cijelu sirinu
        float k = Mathf.Clamp(game.Settings.legend_size, 40f, 200f) / 100f;
        if (valSt == null) { valSt = Hud.Make(30); nameSt = Hud.Make(22); }
        float set = game.Settings.legend_y >= 0f ? vh * Mathf.Clamp01(game.Settings.legend_y / 100f) : -1f;
        float under = tall ? game.Counter.FeedBottom : vh * 0.12f;
        float board = game.Counter.Board.Bottom;
        Column(left, false, vw, vh, set >= 0f ? set : Mathf.Max(under, board > 0f ? board + 12f : 0f), k, alpha);
        Column(right, true, vw, vh, set >= 0f ? set : game.Settings.counter_place == "right" ? game.Counter.FeedBottom : under, k, alpha);
        GUI.matrix = Matrix4x4.identity;
    }

    bool missing;
    float nextTry;

    void Column(List<Row> rows, bool onRight, float vw, float vh, float top, float k, float alpha)
    {
        if (rows.Count == 0) return;
        float avail = vh - top - 60f;
        float rowH = 112f * k;
        int per = rows.Count, first = 0;
        if (rows.Count * rowH > avail)
        {
            // malo smanji; ako i dalje ne stane, listaj strane svakih 8 s umjesto da slova budu necitka
            float k2 = Mathf.Max(k * 0.78f, k * avail / (rows.Count * rowH));
            k = k2; rowH = 112f * k;
            per = Mathf.Max(1, Mathf.FloorToInt(avail / rowH + 0.01f));
            if (per < rows.Count)
            {
                int pages = Mathf.CeilToInt(rows.Count / (float)per);
                first = (int)(Time.time / 8f) % pages * per;
            }
            else per = rows.Count;
        }
        float pic = 70f * k, ic = 44f * k, pad = 14f * k;
        float colW = pic + ic + 6f * k;
        float x0 = onRight ? vw - pad - colW : pad;
        var col = onRight ? Red : Green;
        var old = GUI.color;
        for (int i = first; i < rows.Count && i < first + per; i++)
        {
            var r = rows[i];
            float y = top + (i - first) * rowH;
            // tamna podloga za citljivost
            GUI.DrawTexture(new Rect(x0 - 6f * k, y - 4f * k, colW + 12f * k, rowH - 6f * k), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(0f, 0f, 0f, 0.38f * alpha), 0f, 16f * k);
            // slicica gifta uz rub, ikona efekta prema sredini
            var picR = new Rect(onRight ? x0 + colW - pic : x0, y, pic, pic);
            var icR = new Rect(onRight ? picR.x - ic - 6f * k : picR.xMax + 6f * k, y + pic - ic, ic, ic);
            if (r.pic != null) { GUI.color = new Color(1, 1, 1, alpha); GUI.DrawTexture(picR, r.pic, ScaleMode.ScaleToFit); }
            if (r.icon != null) { GUI.color = new Color(1, 1, 1, alpha); GUI.DrawTexture(icR, r.icon, ScaleMode.ScaleToFit); }
            GUI.color = old;
            if (r.pic == null || r.named)
            {
                // nema slike gifta (jos se skida) ili nije gift: ime preko donjeg dijela
                nameSt.fontSize = Mathf.RoundToInt(24 * k);
                Hud.Fit(r.label, nameSt, pic + 6f * k);
                if (nameSt.fontSize < 17 * k) { nameSt.fontSize = Mathf.RoundToInt(24 * k); Hud.Fit(r.label, nameSt, colW + 8f * k); Hud.Outlined(new Rect(x0 - 4f * k, y - 2f * k, colW + 8f * k, 26f * k), r.label, nameSt, Color.white, alpha, 2.5f * k); }
                else Hud.Outlined(new Rect(picR.x - 3f * k, picR.yMax - 26f * k, picR.width + 6f * k, 26f * k), r.label, nameSt, Color.white, alpha, 2.5f * k);
            }
            valSt.fontSize = Mathf.RoundToInt(32 * k);
            Hud.Fit(r.value, valSt, colW + 10f * k);
            Hud.Outlined(new Rect(x0 - 5f * k, y + pic, colW + 10f * k, 36f * k), r.value, valSt, col, alpha, 3f * k);
        }
        GUI.color = old;
    }
}
