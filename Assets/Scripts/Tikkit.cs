// tikkit for unity. put it on one object in the first scene and set Game to your id from tikkit-game.json.
// url: TIKKIT_WS (when tikkit starts the game), else the field if filled, else %APPDATA%\Tikkit\games-ws.txt (dev key)
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

[Serializable] public class TkUser { public string id, name, nick, avatar; public int level, fan_level; public bool mod, sub; }
// file = the picture as png on disk (tikkit's cache), "" while it's still downloading. load it with Tikkit.GiftPicture
[Serializable] public class TkGift { public long id; public string name, image, file; public int coins, count; }

// one rule the streamer set up in tikkit: "every 1 Rose -> add_mud". comes in the "rules" message.
// trigger is the same as TkAction.from: gift, likes, follow, follows, share, sub, join, chat, goal, battle...
// gift is never null with JsonUtility (id 0 when there's none), so check trigger == "gift"
[Serializable] public class TkRule
{
    public string action, trigger, text;
    public int every;
    public long amount;
    // gift x5 = action x5
    public bool combo;
    public TkGift gift;
    // trigger gift without a gift = any gift, from / to coins (0 = no top)
    public int min_coins, max_coins;
}
[Serializable] class TkRules { public TkRule[] rules; }

// something the streamer wired up in tikkit: "every 5 follows -> spawn_fan"
[Serializable] public class TkAction
{
    public string action, from;
    public long amount;
    public TkUser user;
    // every N follows: all of them, oldest first
    public TkUser[] users;
    public TkGift gift;
}

// raw live event, only the types listed in "events" in tikkit-game.json
[Serializable] public class TkEvent
{
    public string kind, type, id, text;
    public long ts, delta, total, count;
    public bool test;
    public TkUser user;
    public TkGift gift;
}

[Serializable] class TkKind { public string kind; }

public class Tikkit : MonoBehaviour
{
    [Tooltip("id from tikkit-game.json")]
    public string game = "";
    [Tooltip("normally empty. only to point at another tikkit")]
    public string url = "";

    public static event Action<TkAction> OnAction;
    public static event Action<TkEvent> OnEvent;
    // settings changed (and once right after connecting). read them with Settings<T>()
    public static event Action OnSettings;
    public static bool Connected { get; private set; }

    // all enabled rules for this game, in the streamer's order. the whole list is replaced every time OnRules fires
    public static event Action OnRules;
    public static TkRule[] Rules { get; private set; } = new TkRule[0];

    // gift picture from tikkit's cache. null if there's none (yet), loaded once per file
    static readonly System.Collections.Generic.Dictionary<string, Texture2D> pics = new();
    public static Texture2D GiftPicture(TkGift g)
    {
        if (g == null || string.IsNullOrEmpty(g.file)) return null;
        if (pics.TryGetValue(g.file, out var t) && t != null) return t;
        try
        {
            if (!File.Exists(g.file)) return null;
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!t.LoadImage(File.ReadAllBytes(g.file))) { Destroy(t); return null; }
            t.wrapMode = TextureWrapMode.Clamp;
            pics[g.file] = t;
            return t;
        }
        catch { return null; }
    }

    static string settingsJson = "{}";
    static readonly ConcurrentQueue<string> outbox = new();
    static readonly SemaphoreSlim wake = new(0);

    readonly ConcurrentQueue<string> inbox = new();
    CancellationTokenSource stop;

    // your own [Serializable] class with the same names as the settings ids
    public static T Settings<T>() => JsonUtility.FromJson<T>(settingsJson);

    // 0..1, shows on the game overlay and in the dock. text is optional ("wax 63%")
    public static void Progress(float value, string text = "") =>
        Send("{\"kind\":\"progress\",\"value\":" + Mathf.Clamp01(value).ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"text\":\"" + Esc(text) + "\"}");

    // the chatbot writes it in tiktok chat (if the streamer has it on)
    public static void Say(string text) => Send("{\"kind\":\"say\",\"text\":\"" + Esc(text) + "\"}");

    static void Send(string json)
    {
        if (!Connected) return;
        outbox.Enqueue(json);
        wake.Release();
    }

    static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");

    void Awake() => DontDestroyOnLoad(gameObject);

    void Start()
    {
        stop = new CancellationTokenSource();
        _ = Run(stop.Token);
    }

    void OnDestroy() => stop?.Cancel();

    // read again on every try, tikkit gets a new token when it restarts
    string Url()
    {
        var env = Environment.GetEnvironmentVariable("TIKKIT_WS");
        if (!string.IsNullOrEmpty(env)) return env;
        if (!string.IsNullOrEmpty(url)) return url;
        try
        {
            var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tikkit", "games-ws.txt");
            if (File.Exists(f)) return File.ReadAllText(f).Trim();
        }
        catch { }
        return "ws://127.0.0.1:21313/";
    }

    async Task Run(CancellationToken ct)
    {
        var buf = new byte[64 * 1024];
        while (!ct.IsCancellationRequested)
        {
            using var ws = new ClientWebSocket();
            using var conn = CancellationTokenSource.CreateLinkedTokenSource(ct);
            try
            {
                await ws.ConnectAsync(new Uri(Url()), ct);
                while (outbox.TryDequeue(out _)) { }
                Connected = true;
                var hello = Encoding.UTF8.GetBytes("{\"kind\":\"hello\",\"game\":\"" + Esc(game) + "\"}");
                await ws.SendAsync(new ArraySegment<byte>(hello), WebSocketMessageType.Text, true, ct);
                _ = SendLoop(ws, conn.Token);
                // bytes, not text: a letter can be split between two pieces of a big message
                var msg = new MemoryStream();
                while (ws.State == WebSocketState.Open)
                {
                    var r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), ct);
                    if (r.MessageType == WebSocketMessageType.Close) break;
                    msg.Write(buf, 0, r.Count);
                    if (!r.EndOfMessage) continue;
                    inbox.Enqueue(Encoding.UTF8.GetString(msg.GetBuffer(), 0, (int)msg.Length));
                    msg.SetLength(0);
                }
            }
            catch (Exception e) when (!ct.IsCancellationRequested) { Debug.Log("tikkit: " + e.Message); }
            Connected = false;
            conn.Cancel();
            try { await Task.Delay(2000, ct); } catch { }
        }
    }

    // one send at a time, that's all a websocket allows
    static async Task SendLoop(ClientWebSocket ws, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await wake.WaitAsync(ct);
                while (outbox.TryDequeue(out var json))
                    await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)), WebSocketMessageType.Text, true, ct);
            }
        }
        catch { }
    }

    // unity stuff only on the main thread, so everything waits here
    void Update()
    {
        while (inbox.TryDequeue(out var json))
        {
            switch (JsonUtility.FromJson<TkKind>(json).kind)
            {
                case "action":
                    OnAction?.Invoke(JsonUtility.FromJson<TkAction>(json));
                    break;
                case "event":
                    OnEvent?.Invoke(JsonUtility.FromJson<TkEvent>(json));
                    break;
                case "rules":
                    // {"kind":"rules","v":1,"rules":[...]}
                    Rules = JsonUtility.FromJson<TkRules>(json).rules ?? new TkRule[0];
                    OnRules?.Invoke();
                    break;
                case "settings":
                    // {"kind":"settings","v":1,"values":{...}}, values is always last
                    var i = json.IndexOf("\"values\":", StringComparison.Ordinal);
                    if (i >= 0) settingsJson = json.Substring(i + 9, json.Length - i - 10);
                    OnSettings?.Invoke();
                    break;
            }
        }
    }
}
