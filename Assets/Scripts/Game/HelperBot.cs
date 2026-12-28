using System.Collections.Generic;
using UnityEngine;

// robot usisavac koji sam pere najprljavija mjesta oko igraca i usisava smece, pa nakon nekog vremena nestane
// model: nasumicno iz Assets/Resources/Robots, inace zuti valjak
public class HelperBot : MonoBehaviour
{
    public string nick;

    ParkingGame game;
    Vector3 target;
    float dieAt, retargetAt, nextReport, bornAt;
    float idle;
    public long UnitsLeft => leaving ? 0 : budget / DirtMap.Unit;
    long budget, doneBytes, reportedUnits;   // robot ocisti TOCNO kupljeni iznos, pa ode
    bool leaving;
    readonly List<Transform> brushes = new List<Transform>();

    public static HelperBot Create(ParkingGame game, string nick, float life, long units)
    {
        var go = new GameObject("Helper " + nick);
        var bot = go.AddComponent<HelperBot>();
        bot.game = game;
        bot.nick = nick;

        if (!Models.Robot(go.transform, 0.9f, bot.brushes))
        {
            ParkingGame.Part(PrimitiveType.Cylinder, go.transform, new Vector3(0, 0.15f, 0), new Vector3(0.9f, 0.15f, 0.9f), new Color(1f, 0.8f, 0.1f), false);
            ParkingGame.Part(PrimitiveType.Cube, go.transform, new Vector3(0, 0.25f, 0.3f), new Vector3(0.2f, 0.12f, 0.2f), new Color(0.15f, 0.15f, 0.15f), false);
        }

        Fx.Blob(go.transform, 1.25f, 1.25f, 0.6f);
        bot.bornAt = Time.time;
        bot.dieAt = Time.time + life;   // sigurnosno, ako nema sto cistiti
        bot.budget = units * DirtMap.Unit;
        bot.nextReport = Time.time + 1.5f;
        var near = game.PlayerPos + new Vector3(Random.Range(-5f, 5f), 0, Random.Range(-5f, 5f));
        go.transform.position = game.Dirt.Clamp(near, 1f);
        go.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
        return bot;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (Time.time > dieAt)
        {
            // vrijeme isteklo: ostatak placenog ciscenja odmah, da iznos uvijek bude tocan
            if (!leaving && budget > 0) { long got = game.CleanAnywhere(budget); budget -= got; doneBytes += got; }
            Report(); Destroy(gameObject); return;
        }

        // pojavi se brzo, na kraju se smanji i nestane
        float age = Time.time - bornAt, left = dieAt - Time.time;
        float s = Mathf.Min(Mathf.Clamp01(age / 0.25f), Mathf.Clamp01(left / 0.4f));
        transform.localScale = Vector3.one * Mathf.SmoothStep(0, 1, s);

        var pos = transform.position;
        pos.y = 0;
        if (Time.time > retargetAt || (pos - target).sqrMagnitude < 0.2f)
        {
            // prvo oko tebe; ako tu nema blata, trazi po cijelom parkingu
            target = game.Dirt.DirtiestNear(game.PlayerPos, 16f);
            if (game.Dirt.MudAt(target) <= 0) target = game.Dirt.DirtiestNear(Vector3.zero, ParkingWorld.Reach);
            retargetAt = Time.time + 3f;
        }

        var dir = target - pos;
        dir.y = 0;
        if (dir.sqrMagnitude > 1e-4f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 360f * dt);
        // vozi u smjeru u kojem gleda, sporije dok se okrece
        float facing = dir.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(transform.forward, dir.normalized)) : 0f;
        var next = game.Dirt.Clamp(pos + transform.forward * 5f * facing * dt, 0.5f);
        transform.position = next;

        foreach (var b in brushes)
            if (b != null) b.Rotate(Vector3.up, (b.name.StartsWith("Brush_L") ? 900f : -900f) * dt, Space.World);

        if (!leaving)
        {
            long got = game.Dirt.Wash(next, 1.0f, 0.15f, budget);
            int pieceBytes = (int)ParkingGame.TrashValue * DirtMap.Unit;
            got += game.SuckTrash(next, 1.0f, transform, (int)((budget - got) / pieceBytes)) * (long)pieceBytes;
            budget -= got;
            doneBytes += got;
            if (budget <= 0) { leaving = true; dieAt = Time.time + 0.6f; Report(); }   // odradio je svoje
        }
        // parking je cist ali zid ili auti nisu: robot to ocisti odmah. kad je SVE cisto ceka novo blato
        idle = !leaving && game.Dirt.SumBytes == 0 && game.LiveTrash == 0 && !game.AllClean ? idle + dt : 0f;
        if (idle > 2f) dieAt = Time.time;
        if (Time.time > nextReport) { nextReport = Time.time + 1.5f; Report(); }
    }

    void Report()
    {
        long units = doneBytes / DirtMap.Unit;
        if (units > reportedUnits) game.Counter.Cleaned(nick, units - reportedUnits);
        reportedUnits = units;
    }
}
