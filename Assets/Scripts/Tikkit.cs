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
[Serializable] public class TkGift { public long id; public string name, image; public int coins, count; }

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
                var sb = new StringBuilder();
                while (ws.State == WebSocketState.Open)
                {
                    var r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), ct);
                    if (r.MessageType == WebSocketMessageType.Close) break;
                    sb.Append(Encoding.UTF8.GetString(buf, 0, r.Count));
                    if (!r.EndOfMessage) continue;
                    inbox.Enqueue(sb.ToString());
                    sb.Clear();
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
