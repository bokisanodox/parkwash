using System.Collections.Generic;
using UnityEngine;

// helikopter (najveci gift): doleti iznad parkinga blizu igraca, lebdi i istresa vrece i smece,
// pa ode. doda TOCNO kupljeni iznos (smece iz njega + blato po velikom dijelu parkinga)
public class Helicopter : MonoBehaviour, ICutsceneTarget
{
    // cutscena: gotovo kad krene odlaziti; kamera nisko sa strane, gleda gore prema helikopteru
    public bool CutsceneDone => state == 2 && Time.time - stateAt > 0.8f;

    public void Shot(out Vector3 camPos, out Vector3 lookAt)
    {
        var p = transform.position;
        var g = new Vector3(p.x, 0, p.z);
        var f = transform.forward; f.y = 0; f = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
        var side = Vector3.Cross(Vector3.up, f);
        camPos = g + side * 16f - f * 10f + Vector3.up * 5f;
        lookAt = p + Vector3.down * 3f;
    }

    const float Height = 16f, Length = 12f, HoverTime = 4.5f;

    ParkingGame game;
    string who;
    Vector3 hover, exit;
    long wallUnits;
    int state;                 // 0 = dolijece, 1 = lebdi i istresa, 2 = odlazi
    float stateAt, speed = 22f, nextDrop;
    int piecesLeft;
    long dirtBytes;
    Transform model, mainRotor, tailRotor, blob;
    AudioSource rotorSound;
    public string Who => who;
    public long UnitsLeft => state == 2 ? 0 : dirtBytes / DirtMap.Unit + wallUnits + piecesLeft * (long)ParkingGame.TrashValue;

    public static Helicopter Create(ParkingGame game, string who, long units)
    {
        // lebdi 10-14 m ispred igraca, iznad parkinga
        var f = game.PlayerForward;
        var hoverGround = game.Dirt.Clamp(game.PlayerPos + f * 12f, 8f);
        var side = Vector3.Cross(Vector3.up, f).normalized;
        var start = hoverGround - f * 70f + side * 30f + Vector3.up * (Height + 8f);

        var root = new GameObject("Helicopter " + who);
        var heli = root.AddComponent<Helicopter>();
        heli.game = game;
        heli.who = who;
        heli.hover = hoverGround + Vector3.up * Height;
        heli.exit = hoverGround + f * 80f - side * 30f + Vector3.up * (Height + 10f);

        heli.model = new GameObject("Body").transform;
        heli.model.SetParent(root.transform, false);
        var rotors = new List<Transform>();
        if (Models.Helicopter(heli.model, Length, rotors))
        {
            foreach (var r in rotors)
                if (r.name.StartsWith("Rotor_Main")) heli.mainRotor = r; else heli.tailRotor = r;
        }
        else
        {
            ParkingGame.Part(PrimitiveType.Capsule, heli.model, Vector3.zero, new Vector3(2.5f, 2f, 6f), new Color(0.95f, 0.45f, 0.05f));
            heli.mainRotor = ParkingGame.Part(PrimitiveType.Cube, heli.model, new Vector3(0, 2.2f, 0), new Vector3(11f, 0.08f, 0.4f), new Color(0.1f, 0.1f, 0.1f)).transform;
        }

        heli.blob = Fx.Blob(null, 9f, 9f, 0.45f);

        // tocno: smece (TrashValue po komadu) + ostatak blato
        long total = units;
        heli.piecesLeft = (int)Mathf.Min(60, total / (long)ParkingGame.TrashValue);
        heli.wallUnits = game.WallPart(total, total - heli.piecesLeft * (long)ParkingGame.TrashValue);
        heli.dirtBytes = (total - heli.wallUnits - heli.piecesLeft * (long)ParkingGame.TrashValue) * DirtMap.Unit;    // smece je vec odvojeno

        heli.rotorSound = root.AddComponent<AudioSource>();
        heli.rotorSound.clip = Fx.Rotor();
        heli.rotorSound.loop = true;
        heli.rotorSound.spatialBlend = 0.8f;
        heli.rotorSound.minDistance = 15f;
        heli.rotorSound.maxDistance = 150f;
        heli.rotorSound.volume = 0.9f;
        heli.rotorSound.Play();

        root.transform.position = start;
        root.transform.rotation = Quaternion.LookRotation(Flat(heli.hover - start));
        game.Show("HELICOPTER" + (string.IsNullOrEmpty(who) ? "!" : " FROM " + who.ToUpper() + "!"), 3f);
        game.Counter.Added(who, total);
        return heli;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward; }

    void Update()
    {
        float dt = Time.deltaTime;
        var pos = transform.position;

        if (mainRotor != null) mainRotor.Rotate(transform.up, 1100f * dt, Space.World);
        if (tailRotor != null) tailRotor.Rotate(transform.right, 2200f * dt, Space.World);

        float tilt = 0f, bank = 0f;
        switch (state)
        {
            case 0:   // dolijece, usporava iznad mjesta
                float d = Vector3.Distance(pos, hover);
                float v = Mathf.Min(speed, 2f + d * 0.8f);
                var next = Vector3.MoveTowards(pos, hover, v * dt);
                Face(next - pos, dt);
                transform.position = next;
                tilt = Mathf.Clamp01(v / speed) * 12f;
                if (d < 0.05f)
                {
                    state = 1;
                    stateAt = Time.time;
                    AudioSource.PlayClipAtPoint(Fx.Clang(), pos, 1f);   // vrata se otvaraju
                    game.PutOnWall(new Vector3(hover.x, 0, hover.z), wallUnits);   // dio na zid
                    wallUnits = 0;
                }
                break;

            case 1:   // lebdi, lagano se njise i istresa
                float a = Time.time - stateAt;
                transform.position = hover + new Vector3(Mathf.Sin(a * 1.3f) * 0.6f, Mathf.Sin(a * 2.1f) * 0.3f, Mathf.Cos(a * 1.1f) * 0.6f);
                bank = Mathf.Sin(a * 1.3f) * 3f;
                if (Time.time > nextDrop && a < HoverTime - 0.5f) { nextDrop = Time.time + 0.08f; DropSome(); }
                if (a > HoverTime) { FinishDirt(); state = 2; stateAt = Time.time; speed = 0f; }
                break;

            case 2:   // ode
                speed = Mathf.Min(speed + 10f * dt, 28f);
                var nx = Vector3.MoveTowards(pos, exit, speed * dt);
                Face(nx - pos, dt);
                transform.position = nx;
                tilt = Mathf.Clamp01(speed / 28f) * 14f;
                if (Vector3.Distance(nx, exit) < 0.5f) { if (blob != null) Destroy(blob.gameObject); Destroy(gameObject); return; }
                break;
        }
        model.localRotation = Quaternion.Euler(tilt, 0, bank);

        // sjena na tlu ispod, manja i blijeda kad je visoko
        if (blob != null)
        {
            var g = transform.position;
            blob.position = new Vector3(g.x, 0.02f, g.z);
            blob.localScale = Vector3.one * Mathf.Lerp(10f, 5f, Mathf.InverseLerp(Height, Height + 10f, g.y));
        }

        // tresenje kamere kad je blizu
        float dist = Vector3.Distance(new Vector3(pos.x, 0, pos.z), game.PlayerPos);
        if (dist < 30f) game.ShakePlayer(Mathf.Lerp(0.5f, 0.05f, dist / 30f));
    }

    void Face(Vector3 dir, float dt)
    {
        dir.y = 0;
        if (dir.sqrMagnitude < 1e-6f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 2.5f * dt);
    }

    // svaki put: par komada smeca iz trbuha + dio blata na tlu
    void DropSome()
    {
        var belly = transform.position + Vector3.down * 1.2f;
        for (int k = 0; k < 2 && piecesLeft > 0; k++)
        {
            var vel = new Vector3(Random.Range(-6f, 6f), Random.Range(-2f, 1f), Random.Range(-6f, 6f));
            if (!game.FlingTrash(belly + Random.insideUnitSphere * 0.8f, vel, Random.value < 0.4f))
                dirtBytes += (long)ParkingGame.TrashValue * DirtMap.Unit;      // nema modela: isti iznos kao blato
            piecesLeft--;
        }
        // blato pada u sirokom krugu ispod (do 28 m), dio po dio
        var ground = new Vector3(hover.x, 0, hover.z);
        for (int k = 0; k < 5 && dirtBytes > 0; k++)
        {
            var off = Random.insideUnitCircle * 28f * Mathf.Sqrt(Random.value);
            long chunk = System.Math.Min(dirtBytes, 2500L * DirtMap.Unit);
            dirtBytes -= game.Dirt.Splat(game.Dirt.Clamp(ground + new Vector3(off.x, 0, off.y), 0.5f), Random.Range(2.5f, 4.5f), 520f, 0.55f, chunk);
        }
    }

    // sto nije palo dok je lebdio, rasporedi tocno (iznos mora biti tocan)
    void FinishDirt()
    {
        if (game == null || game.Dirt == null) return;
        dirtBytes += piecesLeft * (long)ParkingGame.TrashValue * DirtMap.Unit;   // smece koje nije stiglo ispasti
        piecesLeft = 0;
        if (dirtBytes <= 0) return;
        var g = new Vector3(hover.x, 0, hover.z);
        dirtBytes -= game.Dirt.Topup(g, 28f, dirtBytes % DirtMap.Unit);
        game.AddDirtExact(g, 28f, dirtBytes / DirtMap.Unit, 4f);
        if (dirtBytes % DirtMap.Unit != 0) game.AddOverflow(dirtBytes % DirtMap.Unit);
        dirtBytes = 0;
    }

    void OnDestroy()
    {
        if (wallUnits > 0 && game != null && game.Dirt != null) { game.PutOnWall(new Vector3(hover.x, 0, hover.z), wallUnits); wallUnits = 0; }
        FinishDirt();
        if (blob != null) Destroy(blob.gameObject);
    }
}
