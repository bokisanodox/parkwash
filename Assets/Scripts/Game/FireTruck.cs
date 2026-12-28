using UnityEngine;

// vatrogasni kamion (gift): uz sirenu i rotirajuca svjetla dode po traci do igraca i stane.
// stoji i vodeni top na krovu se vrti i pere oko kamiona dok ne ocisti TOCNO kupljeni iznos
// (ili sve sto ima na parkingu), pa rikverc ode. sve se vidi u cutsceni
public class FireTruck : MonoBehaviour, ICutsceneTarget
{
    public bool CutsceneDone => state == 2 && Time.time - stateAt > 1.2f;

    public void Shot(out Vector3 camPos, out Vector3 lookAt)
    {
        var p = transform.position;
        var side = Vector3.Cross(Vector3.up, dirX);
        float s = Vector3.Dot(side, game.PlayerPos - p) > 0 ? 1f : -1f;   // kamera s igraceve strane
        camPos = p + side * s * 13f - dirX * 6f + Vector3.up * 8f;
        lookAt = state == 1 ? Vector3.Lerp(p + Vector3.up * 2f, aim, 0.45f) : p + Vector3.up * 2.5f;
    }

    const float Length = 8f;
    const float StopFromPlayer = 10f;
    const float SprayTime = 6f;      // za ovoliko sekundi ocisti cijeli iznos (ako ima blata)
    const float WashRadius = 4.5f;

    ParkingGame game;
    string who;
    long budget, doneBytes, reportedUnits;
    int state;                       // 0 dolazi, 1 stoji i pere, 2 odlazi rikverc
    float stateAt, stopX, startX, speed, range, aimAt, nextReport;
    Vector3 dirX;                    // smjer voznje po traci

    Transform turret;
    Vector3 tipLocal;
    Quaternion turretRest;
    float turretYaw;
    Vector3 aim, aimGoal;

    LineRenderer jet;
    ParticleSystem splash, mist;
    AudioSource engine, siren, hiss;
    Material sirenRed, sirenBlue;

    public static FireTruck Create(ParkingGame game, string who, long units)
    {
        var go = new GameObject("Fire truck " + who);
        var f = go.AddComponent<FireTruck>();
        f.game = game;
        f.who = who;
        f.budget = units * DirtMap.Unit;

        // traka kod igraca; dolazi s dalje strane i stane 10 m prije igraca
        var pp = game.PlayerPos;
        float lane = ParkingWorld.NearestLane(pp.z);
        float side = pp.x > 0 ? -1f : 1f;                 // ulazi sa strane dalje od igraca
        float hx = ParkingWorld.Lot.x / 2f;
        f.startX = side * (hx + 22f);   // daleko iza zida, da se vrata stignu spustiti
        f.stopX = Mathf.Clamp(pp.x + side * StopFromPlayer, -hx + 6f, hx - 6f);
        f.dirX = new Vector3(-side, 0, 0);
        go.transform.position = new Vector3(f.startX, 0, lane);
        go.transform.rotation = Quaternion.LookRotation(f.dirX);
        f.speed = 12f;
        f.stateAt = Time.time;

        var parts = new System.Collections.Generic.List<Transform>();
        if (Models.FireTruck(go.transform, Length, parts, out var tip, out f.sirenRed, out f.sirenBlue) && parts.Count > 0)
        {
            f.turret = parts[0];
            f.tipLocal = f.turret.InverseTransformPoint(tip);
            f.turretRest = Quaternion.Inverse(go.transform.rotation) * f.turret.rotation;
        }
        else
        {
            var red = new Color(0.8f, 0.1f, 0.06f);
            ParkingGame.Part(PrimitiveType.Cube, go.transform, new Vector3(0, 1.7f, 0), new Vector3(2.5f, 2.8f, Length), red);
            f.turret = ParkingGame.Part(PrimitiveType.Cylinder, go.transform, new Vector3(0, 3.4f, 0.5f), new Vector3(0.6f, 0.3f, 0.6f), new Color(0.75f, 0.75f, 0.78f)).transform;
            f.tipLocal = new Vector3(0, 1f, 1.5f);
            f.turretRest = Quaternion.Inverse(go.transform.rotation) * f.turret.rotation;
        }
        Fx.Blob(go.transform, 3.2f, 8.6f, 0.55f);

        var box = go.AddComponent<BoxCollider>();
        box.center = new Vector3(0, 1.8f, 0);
        box.size = new Vector3(2.6f, 3.6f, Length);
        go.AddComponent<Rigidbody>().isKinematic = true;

        // mlaz vode: luk od mlaznice do tla
        f.jet = new GameObject("Fire jet").AddComponent<LineRenderer>();
        f.jet.transform.SetParent(go.transform, false);
        f.jet.material = game.JetMat;
        f.jet.positionCount = 16;
        f.jet.useWorldSpace = true;
        f.jet.widthCurve = new AnimationCurve(new Keyframe(0, 0.35f), new Keyframe(0.5f, 0.5f), new Keyframe(1, 1.1f));
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(0.7f, 0.88f, 1f), 0), new GradientColorKey(new Color(0.92f, 0.97f, 1f), 1) },
                  new[] { new GradientAlphaKey(0.95f, 0), new GradientAlphaKey(0.55f, 1) });
        f.jet.colorGradient = g;
        f.jet.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        f.jet.enabled = false;
        f.splash = Fx.System("fire splash", new Color(0.85f, 0.95f, 1f, 0.9f), new Color(1f, 1f, 1f, 0.7f), 0.2f, 0.7f, 1.6f, 500);
        f.mist = Fx.System("fire mist", new Color(0.92f, 0.97f, 1f, 0.2f), new Color(0.85f, 0.93f, 1f, 0.1f), 1.6f, 0.8f, -0.05f, 150, 2f);

        f.engine = f.Loop(Fx.Engine(), 0.6f, 8f);
        f.siren = f.Loop(Fx.Siren(), 0.55f, 12f);
        f.hiss = f.Loop(Fx.WasherLoop(), 0f, 6f);
        f.hiss.pitch = 0.7f;

        f.aim = f.aimGoal = go.transform.position + f.dirX * 6f;
        game.Show("FIRE TRUCK" + (string.IsNullOrEmpty(who) ? "!" : " FROM " + who.ToUpper() + "!"), 3f);
        return f;
    }

    AudioSource Loop(AudioClip clip, float vol, float minDist)
    {
        var a = gameObject.AddComponent<AudioSource>();
        a.clip = clip;
        a.loop = true;
        a.spatialBlend = 1f;
        a.minDistance = minDist;
        a.maxDistance = 90f;
        a.volume = vol;
        a.Play();
        return a;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        Sirens();
        var pos = transform.position;

        if (state == 0)
        {
            // vozi do mjesta stajanja, kocenje pred kraj
            float left = Vector3.Dot(new Vector3(stopX, 0, pos.z) - pos, dirX);
            float want = Mathf.Min(14f, Mathf.Sqrt(Mathf.Max(0f, 2f * 6f * left)));
            speed = Mathf.MoveTowards(speed, want, 10f * dt);
            transform.position = pos + dirX * Mathf.Min(speed * dt, Mathf.Max(left, 0f));
            if (left < 0.05f)
            {
                state = 1;
                stateAt = Time.time;
                speed = 0f;
                range = 9f;
                AudioSource.PlayClipAtPoint(Fx.AirBrake(), pos + Vector3.up, 0.9f);
                game.ShakePlayer(0.15f);
            }
            Aim(false, dt);
        }
        else if (state == 1)
        {
            bool done = budget <= 0 || game.Dirt.SumBytes == 0;
            if (!done && Time.time - stateAt > SprayTime + 1.5f)
            {
                FinishNow();     // ostatak odmah, da iznos uvijek bude tocan
                done = true;
            }
            if (done)
            {
                Report();
                state = 2;
                stateAt = Time.time;
                jet.enabled = false;
                if (game.Dirt.SumBytes == 0 && budget > 0) game.Show("PARKING IS CLEAN!", 2f);
            }
            else
            {
                PickAim(dt);
                Aim(true, dt);
                Spray(dt);
                if (Time.time > nextReport) { nextReport = Time.time + 0.5f; Report(); }
            }
        }
        else
        {
            // rikverc istim putem natrag
            Aim(false, dt);
            if (Time.time - stateAt > 0.8f)
            {
                speed = Mathf.MoveTowards(speed, 11f, 6f * dt);
                transform.position = pos - dirX * speed * dt;
                if (Mathf.Abs(transform.position.x) > ParkingWorld.Lot.x / 2f + 24f) Destroy(gameObject);
            }
        }

        engine.pitch = 0.75f + speed / 14f * 0.6f;
        hiss.volume = Mathf.MoveTowards(hiss.volume, jet.enabled ? 0.6f : 0f, 2f * dt);
    }

    // top trazi najprljavije mjesto oko kamiona; kad oko njega nestane blata, domet raste
    void PickAim(float dt)
    {
        if (Time.time > aimAt || (aim - aimGoal).sqrMagnitude < 0.3f)
        {
            aimAt = Time.time + 0.45f;
            var c = transform.position;
            aimGoal = game.Dirt.DirtiestNear(c, range);
            if (game.Dirt.MudAt(aimGoal) == 0) { range = Mathf.Min(range + 4f, 40f); aimGoal = game.Dirt.DirtiestNear(c, range); }
            var d = aimGoal - c; d.y = 0;
            if (d.magnitude < 4.5f) aimGoal = game.Dirt.Clamp(c + (d.sqrMagnitude > 0.01f ? d.normalized : transform.right) * 5f, 0.5f);
        }
        aim = Vector3.MoveTowards(aim, aimGoal, Mathf.Max(24f, range * 1.5f) * dt);
    }

    void Aim(bool on, float dt)
    {
        if (turret == null) return;
        var flat = aim - transform.position; flat.y = 0;
        float want = on && flat.sqrMagnitude > 0.01f ? Vector3.SignedAngle(transform.forward, flat, Vector3.up) : 0f;
        turretYaw = Mathf.MoveTowardsAngle(turretYaw, want, 220f * dt);
        turret.rotation = transform.rotation * Quaternion.AngleAxis(turretYaw, Vector3.up) * turretRest;
        jet.enabled = on && Mathf.Abs(Mathf.DeltaAngle(turretYaw, want)) < 25f;
    }

    void Spray(float dt)
    {
        if (!jet.enabled) return;

        var tip = turret.TransformPoint(tipLocal);
        var end = aim;
        float h = Mathf.Max(1.5f, (end - tip).magnitude * 0.18f);
        float wob = Time.time * 25f;
        for (int k = 0; k < jet.positionCount; k++)
        {
            float t = k / (float)(jet.positionCount - 1);
            var p = Vector3.Lerp(tip, end, t);
            p.y += Mathf.Sin(t * Mathf.PI) * h * (1f - t * 0.6f);
            p += new Vector3(Mathf.Sin(wob + k), Mathf.Cos(wob * 1.3f + k), 0) * 0.04f * t;
            jet.SetPosition(k, p);
        }

        // ravnomjerno kroz SprayTime: ovaj frame smije skinuti dio ostatka. ukupno TOCNO budget
        float timeLeft = Mathf.Max(SprayTime - (Time.time - stateAt), dt);
        long allowed = (long)System.Math.Ceiling(budget * (double)Mathf.Min(1f, dt / timeLeft * 1.4f));
        allowed = System.Math.Max(System.Math.Min(allowed, budget), 0);
        long got = game.Dirt.Wash(end, WashRadius, 1f, allowed);
        long pieceBytes = (long)ParkingGame.TrashValue * DirtMap.Unit;
        if (budget - got >= pieceBytes)
            got += game.SuckTrash(end, WashRadius, turret, (int)System.Math.Min(4, (budget - got) / pieceBytes)) * pieceBytes;
        budget -= got;
        doneBytes += got;

        var back = tip - end; back.y = 0; back = back.normalized;
        Fx.Burst(splash, end, 3, 4f, 2.2f, back * 1.5f);
        if (Random.value < 0.15f) Fx.Burst(mist, end, 1, 0.6f, 0.6f);
    }

    // ostatak budzeta skine s najprljavijih mjesta, prvo oko kamiona
    void FinishNow()
    {
        var c = transform.position;
        for (int k = 0; k < 3000 && budget > 0 && game.Dirt.SumBytes > 0; k++)
        {
            var p = game.Dirt.DirtiestNear(k < 1500 ? c : Vector3.zero, k < 1500 ? 40f : ParkingWorld.Reach);
            long got = game.Dirt.Wash(p, WashRadius, 1f, budget);
            budget -= got;
            doneBytes += got;
        }
    }

    void Sirens()
    {
        if (sirenRed == null) return;
        float t = Time.time * 3.2f;
        bool a = (int)t % 2 == 0;
        float pulse = 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(t * Mathf.PI));
        sirenRed.SetColor("_Color", a ? new Color(3.2f, 0.25f, 0.2f) * pulse : new Color(0.35f, 0.04f, 0.03f));
        sirenBlue.SetColor("_Color", !a ? new Color(0.3f, 0.6f, 3.6f) * pulse : new Color(0.03f, 0.06f, 0.35f));
    }

    void Report()
    {
        long units = doneBytes / DirtMap.Unit;
        if (units > reportedUnits) game.Counter.Cleaned(who, units - reportedUnits);
        reportedUnits = units;
    }

    void OnDestroy()
    {
        if (game != null) Report();
        if (sirenRed != null) Destroy(sirenRed);
        if (sirenBlue != null) Destroy(sirenBlue);
        if (splash != null) Destroy(splash.gameObject);
        if (mist != null) Destroy(mist.gameObject);
    }
}
