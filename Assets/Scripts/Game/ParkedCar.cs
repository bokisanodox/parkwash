using UnityEngine;

// auto na parkingu. auto gledatelja se doveze, stoji neko vrijeme, ode i ostavi mrlju ulja.
// auti bez imena su tu od pocetka i ne odlaze
public class ParkedCar : MonoBehaviour
{
    public string nick;
    public int stall;
    public bool Leaving { get; private set; }
    public bool Parked => !Leaving && leg >= path.Length;

    static readonly Color[] paint =
    {
        new Color(0.92f, 0.92f, 0.92f), new Color(0.08f, 0.08f, 0.09f), new Color(0.62f, 0.64f, 0.66f),
        new Color(0.7f, 0.08f, 0.08f), new Color(0.12f, 0.24f, 0.55f), new Color(0.15f, 0.32f, 0.2f),
        new Color(0.8f, 0.72f, 0.55f), new Color(0.9f, 0.45f, 0.1f),
    };

    ParkingGame game;
    Vector3 spot;
    float lane;
    Vector3[] path;
    int leg;
    float stay, leaveAt;

    public static ParkedCar Create(ParkingGame game, string nick, int stall, float stay, bool alreadyParked)
    {
        var root = new GameObject(nick == "" ? "Car" : "Car " + nick);
        var t = root.transform;
        var col = paint[Random.Range(0, paint.Length)];
        var glass = new Color(0.12f, 0.15f, 0.2f);
        var tyre = new Color(0.06f, 0.06f, 0.06f);

        if (!Models.Car(t, 4.2f, true))
        {
            ParkingGame.Part(PrimitiveType.Cube, t, new Vector3(0, 0.6f, 0), new Vector3(1.8f, 0.65f, 4.2f), col);
            // (kocke samo ako nema Kenney modela)
            ParkingGame.Part(PrimitiveType.Cube, t, new Vector3(0, 1.2f, -0.2f), new Vector3(1.6f, 0.6f, 2.2f), glass);
            ParkingGame.Part(PrimitiveType.Cube, t, new Vector3(0, 1.52f, -0.2f), new Vector3(1.62f, 0.06f, 2.0f), col);
            foreach (float x in new[] { -0.92f, 0.92f })
                foreach (float z in new[] { -1.35f, 1.35f })
                {
                    var w = ParkingGame.Part(PrimitiveType.Cylinder, t, new Vector3(x, 0.36f, z), new Vector3(0.72f, 0.12f, 0.72f), tyre);
                    w.transform.localRotation = Quaternion.Euler(0, 0, 90);
                }
        }

        Fx.Blob(t, 2.6f, 5.0f, 0.5f);

        // jednostavan box collider (jeftin), igrac ne prolazi kroz auto
        var box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0, 0.8f, 0);
        box.size = new Vector3(1.9f, 1.6f, 4.3f);
        // novi modeli nisu svi isti (kombi je visi, pickup duzi): collider po stvarnoj velicini auta
        var mf = root.GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh != null && mf.transform.parent == t)
        {
            var bb = mf.sharedMesh.bounds;
            box.center = mf.transform.localPosition + bb.center;
            box.size = Vector3.Scale(bb.size, mf.transform.localScale);
        }

        var car = root.AddComponent<ParkedCar>();
        car.game = game;
        car.nick = nick;
        car.stall = stall;
        car.stay = stay;
        car.spot = ParkingWorld.StallPos(stall);
        car.lane = ParkingWorld.LaneZ(stall);

        if (alreadyParked)
        {
            car.path = new[] { car.spot };
            car.leg = 1;
            car.leaveAt = Time.time + stay;
            t.position = car.spot;
            t.rotation = Quaternion.LookRotation(new Vector3(0, 0, Mathf.Sign(car.spot.z - car.lane)));
            car.enabled = false;   // nikad ne odlazi, ne treba mu Update
        }
        else
        {
            // ulazi s lijeve strane po svojoj traci, pa skrene u mjesto
            car.path = new[] { new Vector3(-ParkingWorld.Lot.x / 2f - 6f, 0, car.lane), new Vector3(car.spot.x, 0, car.lane), car.spot };
            t.position = car.path[0];
            t.rotation = Quaternion.LookRotation(Vector3.right);
            // auto koji se mice: kinematic rigidbody (pomicanje collidera bez njega je skupo)
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.None;
        }
        return car;
    }

    void Update()
    {
        if (leg < path.Length)
        {
            var pos = transform.position;
            var next = Vector3.MoveTowards(pos, path[leg], 11f * Time.deltaTime);
            var dir = next - pos;
            if (dir.sqrMagnitude > 1e-6f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 10f * Time.deltaTime);
            transform.position = next;
            if ((next - path[leg]).sqrMagnitude < 0.0001f)
            {
                leg++;
                if (leg == path.Length) Arrived();
            }
            return;
        }
        if (!Leaving && Time.time > leaveAt) Leave();
    }

    void Arrived()
    {
        if (Leaving) { Destroy(gameObject); return; }
        leaveAt = Time.time + stay;
    }

    public void Leave()
    {
        if (Leaving) return;
        bool wasParked = Parked;
        Leaving = true;
        if (wasParked)
        {
            // mrlja ulja gdje je stajao: tocno car_dirt
            long units = (long)game.Settings.car_dirt;
            if (units > 0)
            {
                game.AddDirtExact(spot, 1.2f, units, 1.3f);
                game.Counter.Added(nick, units);
            }
        }
        path = new[] { new Vector3(spot.x, 0, lane), new Vector3(ParkingWorld.Lot.x / 2f + 6f, 0, lane) };
        leg = 0;
    }
}
