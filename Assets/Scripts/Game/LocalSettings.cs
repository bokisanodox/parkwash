using UnityEngine;

// postavke SAME IGRE (ESC > SETTINGS), pamte se na ovom racunalu. u Tikkitu su samo stvari za gledatelje i giftove.
public static class LocalSettings
{
    const string P = "pw_set_";

    // najvise pocetnog blata: float je tocan do 16.777.216, pa da iznos uvijek bude TOCAN
    public const float MaxStart = 16000000f;

    // zadano pocetno blato za velicinu parkinga (veliki = 1.600.000), zaokruzeno na 10.000
    public static float DefaultStart(int size)
    {
        var lot = ParkingWorld.LotFor(size);
        float area = lot.x * lot.y / 4800f, wall = (lot.x + 2f * lot.y) / 200f;
        return Mathf.Max(10000f, Mathf.Round((1100000f * area + 500000f * wall) / 10000f) * 10000f);
    }

    // pocetno blato se pamti za svaku velicinu posebno
    public static string StartKey => "start_dirt_" + ParkingWorld.Size;

    // sve sto se mijenja u meniju igre. ako nista nije spremljeno, ostaje zadano iz Cfg
    public static void Load(ParkingGame.Cfg c)
    {
        c.start_dirt = Num(StartKey, DefaultStart(ParkingWorld.Size));
        c.hold_seconds = Num("hold_seconds", c.hold_seconds);
        c.win_goal = Num("win_goal", c.win_goal);
        c.counter_title = PlayerPrefs.GetString(P + "counter_title", c.counter_title);
        c.counter_color = PlayerPrefs.GetString(P + "counter_color", c.counter_color);
        c.counter_place = PlayerPrefs.GetString(P + "counter_place", c.counter_place);
        c.counter_size = Num("counter_size", c.counter_size);
        c.show_wins = Flag("show_wins", c.show_wins);
        c.show_leaderboard = Flag("show_leaderboard", c.show_leaderboard);
        c.leaderboard_size = Num("leaderboard_size", c.leaderboard_size);
        c.legend_mode = PlayerPrefs.GetString(P + "legend_mode", c.legend_mode);
        c.show_avatars = Flag("show_avatars", c.show_avatars);
        c.cutscenes = Flag("cutscenes", c.cutscenes);
    }

    static float Num(string k, float d) => PlayerPrefs.GetFloat(P + k, d);
    static bool Flag(string k, bool d) => PlayerPrefs.GetInt(P + k, d ? 1 : 0) == 1;
    public static void Set(string k, float v) { PlayerPrefs.SetFloat(P + k, v); PlayerPrefs.Save(); }
    public static void Set(string k, bool v) { PlayerPrefs.SetInt(P + k, v ? 1 : 0); PlayerPrefs.Save(); }
    public static void Set(string k, string v) { PlayerPrefs.SetString(P + k, v); PlayerPrefs.Save(); }
}
