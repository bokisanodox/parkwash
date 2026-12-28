using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;

// JEDNOSTAVNE POSTAVKE (kao Ice Scrape): u Tikkitu je samo nekoliko postavki za giftove i lajkove,
// stvari same igre su u meniju igre (ESC > SETTINGS), a sve sitno se moze napisati u ADVANCED,
// npr. "monster_health=30000, results_seconds=20, wall_share=40"
public static class SimpleSettings
{
    // postavke koje se vide u Tikkitu; sve ostalo ide na zadano (stare spremljene vrijednosti se ne vuku),
    // osim ako je napisano u ADVANCED ili promijenjeno u meniju igre
    public static readonly HashSet<string> Visible = new HashSet<string> {
        "save_seconds", "jail_seconds", "turbo_seconds", "rain_seconds",
        "likes_goal", "likes_dirt", "likes_mode",
        "advanced" };

    public static void Apply(ParkingGame.Cfg c)
    {
        var def = new ParkingGame.Cfg();
        foreach (var f in typeof(ParkingGame.Cfg).GetFields(BindingFlags.Public | BindingFlags.Instance))
            if (!Visible.Contains(f.Name)) f.SetValue(c, f.GetValue(def));
        LocalSettings.Load(c);      // postavke iz menija igre
        c.show_likes = c.likes_goal > 0;   // lajkovi: 0 = ugaseno

        switch (c.counter_place)
        {
            case "left": c.counter_x = 22; c.counter_y = 1; break;
            case "right": c.counter_x = 78; c.counter_y = 1; break;
            case "bottom": c.counter_x = 50; c.counter_y = 78; break;
            default: c.counter_x = 50; c.counter_y = 1; break;
        }
        // ljestvica lijevo gore; legenda giftova pocinje ispod nje da se ne preklapaju
        float z = Mathf.Clamp(c.leaderboard_size, 10f, 300f) / 100f;
        c.leaderboard_x = 1; c.leaderboard_y = c.counter_place == "left" ? 20 : 12;
        c.legend_y = c.show_leaderboard ? Mathf.Min(70f, c.leaderboard_y + 32f * z) : 22f;

        SplitStart(c);
        Advanced(c, c.advanced);
    }

    // START DIRT iz menija = TOCNO zbroj parking + zid + auti
    static void SplitStart(ParkingGame.Cfg c)
    {
        double total = System.Math.Round(Mathf.Clamp(c.start_dirt, 0f, LocalSettings.MaxStart));
        double area = ParkingWorld.AreaK, wall = ParkingWorld.WallK;
        double wl = 1000000 * area, ww = 500000 * wall, wc = 100000 * area, all = wl + ww + wc;
        double lot = System.Math.Round(total * wl / all), wa = System.Math.Round(total * ww / all);
        c.day_dirt = (float)lot;
        c.wall_dirt = (float)wa;
        c.cars_dirt = (float)(total - lot - wa);
    }

    // "monster_health=30000, results_seconds = 20; show_fps=on" -> ta polja dobiju te vrijednosti
    static readonly Regex KeyRx = new Regex(@"([A-Za-z][A-Za-z0-9_]*)\s*[=:]\s*");
    static void Advanced(ParkingGame.Cfg c, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        var ms = KeyRx.Matches(text);
        for (int i = 0; i < ms.Count; i++)
        {
            int start = ms[i].Index + ms[i].Length;
            int end = i + 1 < ms.Count ? ms[i + 1].Index : text.Length;
            string key = ms[i].Groups[1].Value.ToLowerInvariant();
            string val = text.Substring(start, end - start).Trim().TrimEnd(',', ';').Trim();
            if (key == "advanced") continue;
            var f = typeof(ParkingGame.Cfg).GetField(key, BindingFlags.Public | BindingFlags.Instance);
            if (f == null) { Debug.Log("parkwash: ADVANCED, nepoznato: " + key); continue; }
            try
            {
                if (f.FieldType == typeof(float)) { if (TryNumber(val, out double d)) f.SetValue(c, (float)d); }
                else if (f.FieldType == typeof(bool)) f.SetValue(c, Bool(val));
                else if (f.FieldType == typeof(string)) f.SetValue(c, val);
            }
            catch { Debug.Log("parkwash: ADVANCED, krivo: " + key + "=" + val); }
        }
    }

    static bool Bool(string v)
    {
        v = v.Trim().ToLowerInvariant();
        return v == "1" || v == "true" || v == "on" || v == "yes" || v == "da" || v == "y";
    }

    // "100k" "1.5m" "100.000" "100,000" "250000" -> broj
    public static bool TryNumber(string s, out double v)
    {
        v = 0;
        if (string.IsNullOrEmpty(s)) return false;
        s = s.Trim().ToLowerInvariant().Replace(" ", "").Replace("_", "");
        double mul = 1;
        if (s.EndsWith("kk")) { mul = 1e6; s = s.Substring(0, s.Length - 2); }
        else if (s.EndsWith("m") || s.EndsWith("mil")) { mul = 1e6; s = s.TrimEnd('l', 'i').TrimEnd('m'); }
        else if (s.EndsWith("k")) { mul = 1e3; s = s.Substring(0, s.Length - 1); }
        if (s.Length == 0) return false;
        if (mul > 1) s = s.Replace(',', '.');
        else
        {
            var m = Regex.Match(s, @"^\d{1,3}([.,]\d{3})+$");
            if (m.Success) s = s.Replace(".", "").Replace(",", "");
            else s = s.Replace(',', '.');
        }
        if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return false;
        v = d * mul;
        return true;
    }
}
