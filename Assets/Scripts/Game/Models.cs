using System.Collections.Generic;
using UnityEngine;

// pravi 3D modeli ako postoje u Resources, inace igra koristi kocke. svaki model se "ispece" u jedan mesh (MeshBake)
public static class Models
{
    // auti koji se parkiraju (Kenney Car Kit u Assets/Resources/Cars) i koliko se cesto pojavljuju
    static readonly (string name, int weight)[] parkingCars =
    {
        ("sedan", 6), ("sedan-sports", 3), ("suv", 5), ("suv-luxury", 3), ("hatchback-sports", 4),
        ("van", 3), ("taxi", 2), ("truck", 2), ("delivery", 1), ("police", 1), ("ambulance", 1),
    };

    static GameObject[] cars, robots, trash, bags;
    static int[] weights;
    static int total;

    // Unity 6 ne resetira static polja izmedu dva Play-a
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { cars = robots = trash = bags = null; kenneyMat = null; glow.Clear(); }

    static void LoadCars()
    {
        var list = new List<GameObject>();
        var w = new List<int>();
        foreach (var pc in parkingCars)
        {
            var go = Resources.Load<GameObject>("Cars/" + pc.name);
            if (go == null) continue;
            list.Add(go);
            w.Add(pc.weight);
        }
        cars = list.ToArray();
        weights = w.ToArray();
        total = 0;
        foreach (var x in weights) total += x;
    }

    static GameObject[] TrashSet => trash ?? (trash = Resources.LoadAll<GameObject>("Trash"));
    static GameObject[] BagSet => bags ?? (bags = Resources.LoadAll<GameObject>("Bags"));
    static GameObject[] RobotSet => robots ?? (robots = Resources.LoadAll<GameObject>("Robots"));
    public static bool HasTrash => TrashSet.Length > 0;
    public static bool HasBags => BagSet.Length > 0;

    // ispeci sve modele odmah na pocetku (inace prvi robot / vreca / auto kratko zakoci igru)
    public static void Prewarm()
    {
        bool kit = ParkKit.Has("car_sedan");
        if (!kit)
        {
            if (cars == null) LoadCars();
            foreach (var c in cars) MeshBake.Get(c);
        }
        foreach (var r in RobotSet) MeshBake.Get(r, "Brush_");
        foreach (var t in TrashSet) MeshBake.Get(t);
        foreach (var b in BagSet) MeshBake.Get(b);
        if (kit) return;       // ostalo su stari modeli, koriste se samo ako nema ParkModels.bytes
        var hp = Resources.Load<GameObject>("Models/Helicopter");
        if (hp != null) MeshBake.Get(hp, "Rotor_");
        var gt = Resources.Load<GameObject>("Cars/garbage-truck");
        if (gt != null) MeshBake.Get(gt);
        var ca = Resources.Load<GameObject>("Models/Cart");
        if (ca != null) MeshBake.Get(ca);
        var ft = Resources.Load<GameObject>("Models/FireTruck");
        if (ft != null) MeshBake.Get(ft, "Cannon_");
    }

    // novi auti (ParkModels.bytes) i koliko se cesto pojavljuju; boja karoserije je nasumicna iz palete
    static readonly (string name, int weight)[] kitCars = { ("car_sedan", 6), ("car_hatch", 5), ("car_suv", 5), ("car_van", 3), ("car_pickup", 3), ("car_taxi", 1) };
    static readonly Color[] paints =
    {
        new Color(0.86f, 0.16f, 0.14f), new Color(0.16f, 0.42f, 0.9f), new Color(0.94f, 0.94f, 0.92f), new Color(0.16f, 0.17f, 0.2f),
        new Color(0.7f, 0.73f, 0.78f), new Color(0.15f, 0.62f, 0.32f), new Color(0.98f, 0.56f, 0.12f), new Color(0.56f, 0.24f, 0.78f),
        new Color(0.2f, 0.72f, 0.82f), new Color(0.96f, 0.4f, 0.6f),
    };

    static bool KitCar(Transform parent, bool shadows)
    {
        int total2 = 0;
        foreach (var c in kitCars) if (ParkKit.Has(c.name)) total2 += c.weight;
        if (total2 == 0) return false;
        int pick = Random.Range(0, total2);
        foreach (var c in kitCars)
        {
            if (!ParkKit.Has(c.name)) continue;
            if (pick >= c.weight) { pick -= c.weight; continue; }
            var paint = c.name == "car_taxi" ? new Color(1f, 0.8f, 0.1f) : paints[Random.Range(0, paints.Length)];
            return ParkKit.Spawn(c.name, parent, Vector3.zero, Quaternion.identity, 1f, shadows, paint) != null;
        }
        return false;
    }

    // nasumican auto pod parent, okrenut po z, dug "length" metara. false = nema modela
    public static bool Car(Transform parent, float length, bool shadows)
    {
        if (KitCar(parent, shadows)) return true;
        if (cars == null) LoadCars();
        if (cars.Length == 0) return false;
        int pick = Random.Range(0, total), i = 0;
        while (pick >= weights[i]) { pick -= weights[i]; i++; }
        var b = MeshBake.Get(cars[i]);
        MeshBake.Fit(b, length, true, out var pos, out var rot, out var s);
        MeshBake.Spawn(b, "Model", parent, pos, rot, s, shadows);
        return true;
    }

    // smetlarski kamion (Kenney garbage-truck), okrenut po z, dug "length" metara
    public static bool Truck(Transform parent, float length)
    {
        if (ParkKit.Spawn("garbage_truck", parent, Vector3.zero, Quaternion.identity, length / 8.5f) != null) return true;
        var prefab = Resources.Load<GameObject>("Cars/garbage-truck");
        if (prefab == null) return false;
        var b = MeshBake.Get(prefab);
        MeshBake.Fit(b, length, true, out var pos, out var rot, out var s);
        MeshBake.Spawn(b, "Model", parent, pos, rot, s, true);
        return true;
    }

    // helikopter (Assets/Resources/Models/Helicopter.fbx): nos po z, dug "length", sredina u (0,0,0). rotori ostaju zasebni
    public static bool Helicopter(Transform parent, float length, List<Transform> rotors)
    {
        if (ParkKit.Has("heli_body"))
        {
            // tijelo sredinom u (0,0,0) kao prije; rotori zasebno (glavni se vrti oko y, repni oko x)
            var bb = ParkKit.BoundsOf("heli_body");
            float k = length / Mathf.Max(bb.size.z, 0.01f);
            var off = -bb.center * k;
            ParkKit.Spawn("heli_body", parent, off, Quaternion.identity, k);
            var main = ParkKit.Spawn("heli_rotor", parent, off + new Vector3(0, 2.86f, 0.6f) * k, Quaternion.identity, k, true, Color.white, "Rotor_Main");
            var tail = ParkKit.Spawn("heli_tail", parent, off + new Vector3(0.3f, 1.95f, -6.05f) * k, Quaternion.identity, k, false, Color.white, "Rotor_Tail");
            if (main != null) rotors.Add(main.transform);
            if (tail != null) rotors.Add(tail.transform);
            return true;
        }
        var prefab = Resources.Load<GameObject>("Models/Helicopter");
        if (prefab == null) return false;
        var b = MeshBake.Get(prefab, "Rotor_");
        var rot = Quaternion.identity;
        if (b.markers.TryGetValue("Front", out var front))
        {
            var dir = front - b.bounds.center;
            dir.y = 0;
            rot = Quaternion.AngleAxis(Vector3.SignedAngle(dir, Vector3.forward, Vector3.up), Vector3.up);
        }
        float s = length / Mathf.Max(Mathf.Max(b.bounds.size.x, b.bounds.size.z), 0.01f);
        var c = rot * b.bounds.center;
        var go = MeshBake.Spawn(b, "Model", parent, -c * s, rot, s, true, rotors);
        // neon natpis: materijal koji svijetli sam od sebe (bloom)
        var r = go.GetComponent<MeshRenderer>();
        var mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
            if (mats[i] != null && mats[i].name.StartsWith("Neon")) mats[i] = NeonMaterial();
        r.sharedMaterials = mats;
        return true;
    }

    // vatrogasni kamion (Assets/Resources/Models/FireTruck.fbx): nos po z, dug "length", na tlu.
    // top "Cannon_Turret" ostaje zaseban (vrti se), tip = vrh mlaznice u svijetu, lampe dobiju svoje svjetlece materijale
    public static bool FireTruck(Transform parent, float length, List<Transform> turret, out Vector3 tip, out Material red, out Material blue)
    {
        tip = Vector3.zero; red = blue = null;
        if (ParkKit.Has("fire_truck"))
        {
            float k = length / 8f;
            ParkKit.Spawn("fire_truck", parent, Vector3.zero, Quaternion.identity, k);
            var t = ParkKit.Spawn("fire_turret", parent, new Vector3(0, 3.08f, 0.9f) * k, Quaternion.identity, k, true, Color.white, "Cannon_Turret");
            if (t != null)
            {
                turret.Add(t.transform);
                tip = t.transform.TransformPoint(new Vector3(0, 0.62f, 1.45f));
            }
            red = Lamp(new Color(3.2f, 0.25f, 0.2f));
            blue = Lamp(new Color(0.3f, 0.6f, 3.6f));
            for (int i = 0; i < 2; i++)
            {
                var l = ParkKit.Spawn("fire_lamp", parent, new Vector3(i == 0 ? -0.45f : 0.45f, 3.08f, 2.7f) * k, Quaternion.identity, k, false, Color.white, "Siren");
                if (l != null) l.GetComponent<MeshRenderer>().sharedMaterial = i == 0 ? red : blue;
            }
            return true;
        }
        var prefab = Resources.Load<GameObject>("Models/FireTruck");
        if (prefab == null) return false;
        var b = MeshBake.Get(prefab, "Cannon_");
        var rot = Quaternion.identity;
        if (b.markers.TryGetValue("Front", out var front))
        {
            var dir = front - b.bounds.center;
            dir.y = 0;
            rot = Quaternion.AngleAxis(Vector3.SignedAngle(dir, Vector3.forward, Vector3.up), Vector3.up);
        }
        float s = length / Mathf.Max(Mathf.Max(b.bounds.size.x, b.bounds.size.z), 0.01f);
        var c = rot * b.bounds.center;
        var go = MeshBake.Spawn(b, "Model", parent, new Vector3(-c.x * s, -b.bounds.min.y * s, -c.z * s), rot, s, true, turret);
        // vrh mlaznice: tocka topa najdalje naprijed (i malo gore), po sredini cijevi. ne oslanja se na marker iz FBX-a
        tip = parent.position + Vector3.up * length * 0.6f;
        if (turret.Count > 0)
        {
            var tr = turret[0];
            var mesh = tr.GetComponent<MeshFilter>().sharedMesh;
            var fwd = tr.InverseTransformDirection(parent.forward).normalized;
            var up = tr.InverseTransformDirection(Vector3.up).normalized;
            var right = tr.InverseTransformDirection(parent.right).normalized;
            var vs = mesh.vertices;
            var mc = mesh.bounds.center;
            float best = float.MinValue;
            var bv = mc;
            foreach (var v in vs)
            {
                float score = Vector3.Dot(v - mc, fwd) + 0.3f * Vector3.Dot(v - mc, up);
                if (score > best) { best = score; bv = v; }
            }
            bv -= right * Vector3.Dot(bv - mc, right);   // na os cijevi
            tip = tr.TransformPoint(bv);
        }

        red = Lamp(new Color(3f, 0.2f, 0.15f));
        blue = Lamp(new Color(0.3f, 0.6f, 3.5f));
        var r = go.GetComponent<MeshRenderer>();
        var mats = r.sharedMaterials;
        var kenney = KenneyMaterial();
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] == null) continue;
            var n = mats[i].name;
            bool mine = n.StartsWith("Cannon") || n.StartsWith("Chrome") || n.StartsWith("Siren");
            if (kenney != null && !mine && mats[i].mainTexture == null) mats[i] = kenney;   // karoserija bez teksture
            else if (n.StartsWith("SirenRed")) mats[i] = red;
            else if (mats[i].name.StartsWith("SirenBlue")) mats[i] = blue;
        }
        r.sharedMaterials = mats;
        return true;
    }

    // materijal Kenney auta s teksturom boja: uzme ga od kamiona za smece, ili napravi od Cars/Textures/colormap
    static Material kenneyMat;
    static Material KenneyMaterial()
    {
        if (kenneyMat != null) return kenneyMat;
        var gt = Resources.Load<GameObject>("Cars/garbage-truck");
        if (gt != null)
            foreach (var m in MeshBake.Get(gt).mats)
                if (m != null && m.mainTexture != null) return kenneyMat = m;
        var tex = Resources.Load<Texture2D>("Cars/Textures/colormap");
        if (tex == null) return null;
        kenneyMat = new Material(PartBase());
        kenneyMat.mainTexture = tex;
        kenneyMat.SetTexture("_BaseMap", tex);
        kenneyMat.SetFloat("_Smoothness", 0.25f);
        return kenneyMat;
    }

    static Material PartBase()
    {
        var p = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        if (p != null && p.defaultMaterial != null) return p.defaultMaterial;
        return new Material(Shader.Find("Universal Render Pipeline/Lit"));
    }

    static Material Lamp(Color col)
    {
        var sh = Resources.Load<Shader>("PeracinaNeon");
        var m = sh != null ? new Material(sh) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_Color", col);
        return m;
    }

    static Material neon;
    static Material NeonMaterial()
    {
        if (neon != null) return neon;
        var sh = Resources.Load<Shader>("PeracinaNeon");
        neon = sh != null ? new Material(sh) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        neon.SetColor("_Color", new Color(0.3f, 2.4f, 0.35f, 1f));
        if (neon.HasProperty("_BaseColor")) neon.SetColor("_BaseColor", new Color(0.3f, 1f, 0.35f, 1f));
        return neon;
    }

    // robot usisavac, okrenut po z, sirok "diameter" metara. cetkice ostaju zasebne da se vrte
    public static bool Robot(Transform parent, float diameter, List<Transform> brushes)
    {
        var set = RobotSet;
        if (set.Length == 0) return false;
        var b = MeshBake.Get(set[Random.Range(0, set.Length)], "Brush_");

        var rot = Quaternion.identity;
        if (b.markers.TryGetValue("Front", out var front))
        {
            var dir = front - b.bounds.center;
            dir.y = 0;
            rot = Quaternion.AngleAxis(Vector3.SignedAngle(dir, Vector3.forward, Vector3.up), Vector3.up);
        }
        var size = b.bounds.size;
        float s = diameter / Mathf.Max(Mathf.Max(size.x, size.z), 0.01f);
        var c = rot * b.bounds.center;
        var pos = new Vector3(-c.x * s, -b.bounds.min.y * s, -c.z * s);
        MeshBake.Spawn(b, "Model", parent, pos, rot, s, false, brushes);
        return true;
    }

    // smece / vreca: jedan objekt, dno na tlu, bez sjene (ispod je mekana sjena)
    public static GameObject Trash(Vector3 pos, float scale) => Loose(TrashSet, "Trash", pos, scale);
    public static GameObject Bag(Vector3 pos, float scale) => Loose(BagSet, "Trash bag", pos, scale);

    static GameObject Loose(GameObject[] set, string name, Vector3 pos, float scale)
    {
        if (set.Length == 0) return null;
        var b = MeshBake.Get(set[Random.Range(0, set.Length)]);
        return MeshBake.Spawn(b, name, null, pos, Quaternion.Euler(0, Random.Range(0f, 360f), 0), scale, false);
    }

    // bilo koji model (npr. "Cars/cone") na mjesto, visok "size" metara
    public static bool Prop(string path, Transform parent, Vector3 pos, float size, float yaw = 0)
    {
        if (path == "Cars/cone" && ParkKit.Spawn("cone", parent, pos, Quaternion.Euler(0, yaw, 0), size / 0.71f) != null) return true;
        var prefab = Resources.Load<GameObject>(path);
        if (prefab == null) return false;
        var b = MeshBake.Get(prefab);
        MeshBake.Fit(b, size, false, out var p, out var r, out var s);
        var root = new GameObject(prefab.name).transform;
        root.SetParent(parent, false);
        root.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        MeshBake.Spawn(b, "Model", root, p, r, s, false);
        return true;
    }

    // prodavnica (Assets/Resources/Models/TikkitStore.fbx). fasada na "pos", gleda prema -z (parking)
    public static bool Store(Transform parent, Vector3 pos)
    {
        if (ParkKit.Spawn("store", parent, pos, Quaternion.identity, 1f, true, Color.white, "Store") != null) return true;
        var prefab = Resources.Load<GameObject>("Models/TikkitStore");
        if (prefab == null) return false;
        var b = MeshBake.Get(prefab);
        var rot = Quaternion.identity;
        float s = 1f;
        if (b.markers.TryGetValue("Front", out var front))
        {
            var dir = front;
            dir.y = 0;
            float len = dir.magnitude;   // u Blenderu je 10 m
            if (len < 5f || len > 20f) s = 10f / Mathf.Max(len, 0.001f);
            rot = Quaternion.AngleAxis(Vector3.SignedAngle(dir, Vector3.back, Vector3.up), Vector3.up);
        }
        var go = MeshBake.Spawn(b, "Store", parent, pos, rot, s, true);
        // "Glow..." materijali iz Blendera: neon, svjetla i osvijetljena unutrasnjost kroz izloge
        var r = go.GetComponent<MeshRenderer>();
        var mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
            if (mats[i] != null && mats[i].name.StartsWith("Glow")) mats[i] = Glow(mats[i].name.Split(' ')[0]);
        r.sharedMaterials = mats;
        return true;
    }

    static readonly Dictionary<string, Material> glow = new Dictionary<string, Material>();
    static Material Glow(string name)
    {
        if (glow.TryGetValue(name, out var m) && m != null) return m;
        Color c;
        switch (name)
        {
            case "GlowGreen": c = new Color(0.3f, 2.6f, 0.4f); break;      // Tikkit neon
            case "GlowWhite": c = new Color(2.0f, 2.0f, 1.9f); break;      // svjetla, natpisi
            case "GlowInterior": c = new Color(1.0f, 0.98f, 0.92f); break;
            case "GlowFloor": c = new Color(0.62f, 0.62f, 0.6f); break;
            case "GlowShelf": c = new Color(0.78f, 0.8f, 0.82f); break;
            case "GlowProdRed": c = new Color(0.85f, 0.15f, 0.12f); break;
            case "GlowProdYellow": c = new Color(0.95f, 0.78f, 0.15f); break;
            case "GlowProdBlue": c = new Color(0.15f, 0.35f, 0.85f); break;
            case "GlowProdOrange": c = new Color(0.95f, 0.45f, 0.1f); break;
            case "GlowProdGreen": c = new Color(0.25f, 0.7f, 0.3f); break;
            default: c = new Color(0.92f, 0.92f, 0.9f); break;
        }
        m = Lamp(c);
        m.name = name;
        glow[name] = m;
        return m;
    }

    // kolica za kupovinu (Models/Cart.fbx), s colliderom da se ne prolazi kroz njih
    public static bool Cart(Transform parent, Vector3 pos, float yaw)
    {
        if (ParkKit.Has("cart"))
        {
            var cr = new GameObject("Cart").transform;
            cr.SetParent(parent, false);
            cr.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            ParkKit.Spawn("cart", cr, Vector3.zero, Quaternion.identity);
            var bx = cr.gameObject.AddComponent<BoxCollider>();
            bx.center = new Vector3(0, 0.55f, 0);
            bx.size = new Vector3(0.7f, 1.1f, 1.05f);
            return true;
        }
        var prefab = Resources.Load<GameObject>("Models/Cart");
        if (prefab == null) return false;
        var b = MeshBake.Get(prefab);
        MeshBake.Fit(b, 1.03f, false, out var p, out var r, out var s);
        var root = new GameObject("Cart").transform;
        root.SetParent(parent, false);
        root.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        MeshBake.Spawn(b, "Model", root, p, r, s, true);
        var box = root.gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0, 0.5f, 0);
        box.size = new Vector3(0.62f, 1.05f, 1.15f);
        return true;
    }
}
