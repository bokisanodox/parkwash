using System.Collections.Generic;
using UnityEngine;

// kisa (gift koji pomaze): rain_seconds pada po cijelom parkingu i polako pere.
// TOCNO rain_clean po giftu (ili sve sto ima, ako ima manje): parking, blato koje ceka i auti.
// vise kisa jedna za drugom: svaka ima svoje ime i svoj iznos, pada dok sve ne prodju
public class Rain : MonoBehaviour
{
    class Job { public string who; public long budget, done, reported; public float seconds, started; }

    ParkingGame game;
    readonly Queue<Job> jobs = new Queue<Job>();
    Job cur;
    ParticleSystem drops, splashes;
    AudioSource sound;
    Light sun;
    float sunBase = -1f, wet;   // wet 0..1: koliko je "kisno" (svjetlo, zvuk, kapi)

    public bool Raining => cur != null || jobs.Count > 0;

    public void Init(ParkingGame g)
    {
        game = g;
        drops = Fx.System("rain", new Color(0.75f, 0.85f, 1f, 0.45f), new Color(0.85f, 0.92f, 1f, 0.3f), 0.025f, 1.3f, 0f, 3000);
        Fx.Stretch(drops, 0.05f, 2f);
        splashes = Fx.System("rain splash", new Color(0.8f, 0.9f, 1f, 0.6f), new Color(1f, 1f, 1f, 0.4f), 0.05f, 0.25f, 1.5f, 600);
        sound = gameObject.AddComponent<AudioSource>();
        sound.clip = Fx.RainLoop();
        sound.loop = true;
        sound.volume = 0f;
        sound.spatialBlend = 0f;
    }

    public void Add(string who, int count)
    {
        for (int i = 0; i < count && jobs.Count < 50; i++)
            jobs.Enqueue(new Job { who = who, budget = (long)game.Settings.rain_clean * DirtMap.Unit, seconds = Mathf.Max(1f, game.Settings.rain_seconds) });
        if (cur == null) Next();
    }

    void Next()
    {
        cur = jobs.Count > 0 ? jobs.Dequeue() : null;
        if (cur == null) return;
        cur.started = Time.time;
        game.Show("RAIN BY " + cur.who.ToUpperInvariant(), 3f);
        Tikkit.Say(cur.who + " made it rain!");
    }

    void Update()
    {
        float dt = Time.deltaTime;
        wet = Mathf.MoveTowards(wet, cur != null ? 1f : 0f, dt / 2.5f);

        if (cur != null)
        {
            float timeLeft = cur.seconds - (Time.time - cur.started);
            if (timeLeft <= 0f || cur.budget <= 0)
            {
                FinishNow(cur);
                Report(cur);
                Next();
            }
            else
            {
                // ravnomjerno kroz vrijeme kise, ukupno TOCNO budget
                long allowed = (long)System.Math.Ceiling(cur.budget * (double)Mathf.Min(1f, dt / timeLeft * 1.2f));
                allowed = System.Math.Max(System.Math.Min(allowed, cur.budget), 0);
                long got = Wash(allowed, 6);
                cur.budget -= got;
                cur.done += got;
                Report(cur);
            }
        }
        Look(dt);
    }

    // skine najvise "max" bajtova: vecinom po parkingu (slucajno, ali gdje je prljavo), malo s auta, pa blato koje ceka
    long Wash(long max, int tries)
    {
        long got = 0;
        var cars = game.CarMudList;
        for (int k = 0; k < tries && got < max; k++)
        {
            if (cars.Count > 0 && game.CarBytes > 0 && (k % 4 == 3 || game.Dirt.SumBytes == 0))
            {
                var c = cars[Random.Range(0, cars.Count)];
                if (c.SumBytes == 0) continue;
                var p = c.transform.TransformPoint(new Vector3(Random.Range(-0.8f, 0.8f), 1.4f, Random.Range(-2f, 2f)));
                got += c.Wash(p, 0.7f, max - got);
            }
            else if (game.Dirt.SumBytes > 0)
            {
                var p = game.Dirt.DirtiestNear(game.Dirt.RandomPoint(2f), 8f);
                got += game.Dirt.Wash(p, 1.3f, 0.6f, max - got);
            }
        }
        if (got < max) got += game.TakeOverflow(max - got);
        return got;
    }

    // kraj kise: ostatak odmah, da iznos uvijek bude tocan
    void FinishNow(Job j)
    {
        for (int k = 0; k < 4000 && j.budget > 0 && (game.Dirt.SumBytes > 0 || game.CarBytes > 0); k++)
        {
            long got = 0;
            if (game.Dirt.SumBytes > 0)
            {
                var p = game.Dirt.DirtiestNear(Vector3.zero, 45f);
                got = game.Dirt.Wash(p, 1.3f, 1f, j.budget);
            }
            else
                foreach (var c in game.CarMudList)
                    if (c.SumBytes > 0 && c.DirtiestPoint(out var cp)) { got = c.Wash(cp, 0.8f, j.budget); break; }
            if (got <= 0) break;
            j.budget -= got;
            j.done += got;
        }
        if (j.budget > 0) { long o = game.TakeOverflow(j.budget); j.budget -= o; j.done += o; }
    }

    void Report(Job j)
    {
        long units = j.done / DirtMap.Unit;
        if (units > j.reported) game.Counter.Cleaned(j.who, units - j.reported);
        j.reported = units;
    }

    // kapi oko kamere, prskanje po tlu, tamnije svjetlo, zvuk
    void Look(float dt)
    {
        sound.volume = wet * 0.5f;
        if (wet > 0.01f && !sound.isPlaying) sound.Play();
        if (wet <= 0.01f && sound.isPlaying) sound.Stop();

        if (sun == null)
        {
            sun = RenderSettings.sun;
            if (sun == null)
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional) { sun = l; break; }
        }
        if (sun != null)
        {
            if (wet <= 0.001f) sunBase = sun.intensity;
            else if (sunBase > 0f) sun.intensity = Mathf.Lerp(sunBase, sunBase * 0.55f, wet);
        }

        if (wet <= 0.01f) return;
        var cam = Camera.main;
        if (cam == null) return;
        var c = cam.transform.position;
        var e = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        int n = Mathf.RoundToInt(700f * wet * dt + Random.value);
        for (int i = 0; i < n; i++)
        {
            e.position = c + new Vector3(Random.Range(-18f, 18f), Random.Range(6f, 14f), Random.Range(-18f, 18f)) + cam.transform.forward * 8f;
            e.velocity = new Vector3(0.6f, -16f, 0.3f);
            drops.Emit(e, 1);
        }
        int s = Mathf.RoundToInt(60f * wet * dt + Random.value);
        for (int i = 0; i < s; i++)
        {
            var p = new Vector3(c.x, 0.02f, c.z) + new Vector3(Random.Range(-10f, 10f), 0, Random.Range(-10f, 10f)) + new Vector3(cam.transform.forward.x, 0, cam.transform.forward.z) * 6f;
            Fx.Burst(splashes, p, 2, 1.2f, 0.6f);
        }
    }
}
