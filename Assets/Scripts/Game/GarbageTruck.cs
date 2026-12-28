using UnityEngine;

// smetlarski kamion (veci gift): unatrag dode po traci blizu igraca uz pistanje, stane,
// podigne se i istrese eksploziju smeca i vreca prema igracu, pa ode
public class GarbageTruck : MonoBehaviour, ICutsceneTarget
{
    // cutscena: gotovo malo nakon istresanja; kamera sa strane i iza, gleda prema straznjem dijelu
    public bool CutsceneDone => dumped && Time.time - dumpAt > 1.6f;
    float dumpAt;

    public void Shot(out Vector3 camPos, out Vector3 lookAt)
    {
        var p = transform.position;
        var back = -transform.forward;
        camPos = p + transform.right * 9f + back * 9f + Vector3.up * 4.5f;
        lookAt = p + back * 3f + Vector3.up * 1.5f;
    }

    const float Length = 8.5f;

    ParkingGame game;
    string who;
    Transform model;
    Vector3 stop, exit;
    int state;               // 0 = dolazi unatrag, 1 = istresa, 2 = odlazi
    float stateAt, nextBeep, speed;
    bool dumped;
    public string Who => who;
    public long UnitsLeft => dumped ? 0 : units;
    long units;              // TOCNO toliko blata istrese (kupljeni iznos)
    AudioSource engine;

    public static GarbageTruck Create(ParkingGame game, string who, long units)
    {
        var p = game.PlayerPos;
        float lane = ParkingWorld.NearestLane(p.z);
        // stane 8 m pored igraca, straznjom stranom prema njemu
        bool fromLeft = p.x > -ParkingWorld.Lot.x / 4f;
        float side = fromLeft ? -1f : 1f;
        float hx = ParkingWorld.Lot.x / 2f;
        var stop = new Vector3(Mathf.Clamp(p.x + side * 8.5f, -hx + 6f, hx - 6f), 0, lane);
        var start = new Vector3(side * (hx + 24f), 0, lane);   // iza zida, vrata se spuste

        var root = new GameObject("Garbage truck " + who);
        var t = root.transform;
        var truck = root.AddComponent<GarbageTruck>();
        truck.game = game;
        truck.who = who;
        truck.units = units;
        truck.stop = stop;
        truck.exit = new Vector3(side * (hx + 28f), 0, lane);

        var holder = new GameObject("Body").transform;   // ovaj se naginje kod istresanja
        holder.SetParent(t, false);
        truck.model = holder;
        if (!Models.Truck(holder, Length))
        {
            var green = new Color(0.15f, 0.45f, 0.2f);
            ParkingGame.Part(PrimitiveType.Cube, holder, new Vector3(0, 1.6f, -1f), new Vector3(2.5f, 2.6f, 5.5f), green);
            ParkingGame.Part(PrimitiveType.Cube, holder, new Vector3(0, 1.3f, 2.9f), new Vector3(2.4f, 2.2f, 2.2f), new Color(0.9f, 0.9f, 0.88f));
        }
        Fx.Blob(t, 3.4f, 9.2f, 0.55f);

        var box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0, 1.7f, 0);
        box.size = new Vector3(2.6f, 3.4f, Length);
        var rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;

        // gleda od igraca (straznja strana prema igracu), vozi unatrag
        t.position = start;
        t.rotation = Quaternion.LookRotation(new Vector3(side, 0, 0));
        truck.speed = 12f;

        truck.engine = root.AddComponent<AudioSource>();
        truck.engine.clip = Fx.Engine();
        truck.engine.loop = true;
        truck.engine.spatialBlend = 1f;
        truck.engine.minDistance = 6f;
        truck.engine.maxDistance = 80f;
        truck.engine.volume = 0.7f;
        truck.engine.Play();

        game.Show("GARBAGE TRUCK" + (string.IsNullOrEmpty(who) ? "!" : " FROM " + who.ToUpper() + "!"), 3f);
        return truck;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        var pos = transform.position;
        switch (state)
        {
            case 0:   // unatrag do stajalista, usporava pred kraj
                float dist = Vector3.Distance(pos, stop);
                float v = Mathf.Min(speed, 1.5f + dist * 1.2f);
                transform.position = Vector3.MoveTowards(pos, stop, v * dt);
                if (Time.time > nextBeep) { nextBeep = Time.time + 0.6f; AudioSource.PlayClipAtPoint(Fx.Beep(), pos + Vector3.up * 2f, 0.5f); }
                engine.pitch = 0.8f + v / speed * 0.5f;
                if (dist < 0.02f)
                {
                    state = 1;
                    stateAt = Time.time;
                    AudioSource.PlayClipAtPoint(Fx.AirBrake(), pos + Vector3.up, 0.9f);    // pssst
                    AudioSource.PlayClipAtPoint(Fx.Hydraulic(), pos + Vector3.up * 2f, 0.8f);
                }
                break;

            case 1:   // podigne se straga, istrese, spusti se
                float a = Time.time - stateAt;
                float tilt = a < 0.5f ? a / 0.5f : a < 1.3f ? 1f : Mathf.Max(0f, 1f - (a - 1.3f) / 0.6f);
                float shakeY = a > 0.45f && a < 0.9f ? Mathf.Sin(a * 60f) * 0.04f : 0f;
                model.localRotation = Quaternion.Euler(-7f * tilt, 0, 0);    // straga gore
                model.localPosition = new Vector3(0, 0.25f * tilt + shakeY, 0);
                if (!dumped && a > 0.5f) { dumped = true; dumpAt = Time.time; Dump(); }
                if (a > 2.2f) { state = 2; stateAt = Time.time; speed = 0; }
                break;

            case 2:   // ode naprijed
                speed = Mathf.Min(speed + 6f * dt, 14f);
                transform.position = Vector3.MoveTowards(pos, exit, speed * dt);
                engine.pitch = 0.8f + speed / 14f * 0.6f;
                if (Vector3.Distance(transform.position, exit) < 0.1f) Destroy(gameObject);
                break;
        }
    }

    void Dump()
    {
        var back = -transform.forward;
        var rear = transform.position + back * (Length * 0.5f) + Vector3.up * 1.6f;
        long total = units;

        // smece i vrece lete iz kamiona prema igracu, u lepezi (svaki komad vrijedi TrashValue)
        int maxPieces = (int)Mathf.Min(26, total / (long)ParkingGame.TrashValue);
        int pieces = 0;
        for (int k = 0; k < maxPieces; k++)
        {
            var dir = Quaternion.Euler(0, Random.Range(-65f, 65f), 0) * back;
            var vel = dir * Random.Range(4f, 11f) + Vector3.up * Random.Range(3f, 8f);
            if (game.FlingTrash(rear + Random.insideUnitSphere * 0.6f, vel, k < 5)) pieces++;
        }
        game.Explosion(rear, 2.2f);
        long wallU = game.WallPart(total, total - pieces * (long)ParkingGame.TrashValue);
        game.PutOnWall(rear, wallU);
        long dirtBytes = (total - pieces * (long)ParkingGame.TrashValue - wallU) * DirtMap.Unit;
        game.StartCoroutine(Wave(new Vector3(rear.x, 0, rear.z), back, dirtBytes));   // na igri, da se zavrsi i ako kamion ode
        game.Counter.Added(who, total);
    }

    // val blata koji se kroz pola sekunde siri iza kamiona. doda TOCNO zadane bajtove
    System.Collections.IEnumerator Wave(Vector3 ground, Vector3 back, long budget)
    {
        int tries = 0;
        while (budget > 0 && tries < 140)
        {
            for (int k = 0; k < 6 && budget > 0 && tries < 140; k++, tries++)
            {
                float reach = Mathf.Lerp(2f, 20f, Mathf.Sqrt(tries / 140f)) * Random.Range(0.6f, 1f);
                var off = Quaternion.Euler(0, Random.Range(-75f, 75f), 0) * back * reach;
                budget -= game.Dirt.Splat(game.Dirt.Clamp(ground + off, 0.5f), Random.Range(2.5f, 4.5f), 520f, 0.55f, budget);
            }
            yield return null;
        }
        // sto nije stalo iza kamiona ide bilo gdje na parking (ili ceka ako je sve puno)
        if (budget > 0) budget -= game.Dirt.Topup(ground, 20f, budget % DirtMap.Unit);
        if (budget > 0) game.AddDirtExact(ground, 25f, budget / DirtMap.Unit, 4f);
    }
}
