using UnityEngine;

// slozi svijet: ogroman parking, velika prodavnica, lampe, trava okolo
// sve u metrima, parking je centriran na (0,0,0): x -40..40, z -30..30, prodavnica iza z = 30
public static class ParkingWorld
{
    public static readonly Vector2 Lot = new Vector2(80, 60);
    public const float StoreFront = 30f;

    // 6 redova mjesta po 24, mjesto 3 x 5 m. brojevi moraju odgovarat PeracinaGround.shader
    static readonly float[] rowFrom = { 6, 11, 23, 28, 40, 45 };      // z od juznog ruba
    static readonly float[] laneZ = { 3, 19.5f, 19.5f, 36.5f, 36.5f, 53.5f }; // traka iz koje se ulazi
    public const int PerRow = 24, Rows = 6, Stalls = PerRow * Rows;

    public static Vector3 StallPos(int i) =>
        new Vector3(-Lot.x / 2 + 4 + 1.5f + 3 * (i % PerRow), 0, rowFrom[i / PerRow] + 2.5f - Lot.y / 2);

    public static float LaneZ(int i) => laneZ[i / PerRow] - Lot.y / 2;

    // traka (z) najbliza tocki
    public static float NearestLane(float z)
    {
        float best = laneZ[0] - Lot.y / 2;
        foreach (var l in laneZ)
        {
            float w = l - Lot.y / 2;
            if (Mathf.Abs(w - z) < Mathf.Abs(best - z)) best = w;
        }
        return best;
    }

    // sve sto se ne mice ide pod jedan objekt, na kraju se spoji (static batching) u par velikih meshova
    public static Transform root;

    public static Transform Build(Material groundMat)
    {
        root = new GameObject("World").transform;

        // asfalt
        var ground = GameObject.CreatePrimitive(PrimitiveType.Quad);
        ground.name = "Parking";
        Object.Destroy(ground.GetComponent<Collider>());
        ground.transform.SetParent(root, false);
        ground.transform.rotation = Quaternion.Euler(90, 0, 0);
        ground.transform.localScale = new Vector3(Lot.x, Lot.y, 1);
        var gr = ground.GetComponent<Renderer>();
        gr.sharedMaterial = groundMat;
        gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // trava okolo
        ParkingGame.Part(PrimitiveType.Cube, root, new Vector3(0, -0.06f, 40), new Vector3(400, 0.1f, 400), new Color(0.32f, 0.45f, 0.22f), false).name = "Grass";

        // rubnjak na juznoj strani
        ParkingGame.Part(PrimitiveType.Cube, root, new Vector3(0, 0.08f, -Lot.y / 2 - 0.2f), new Vector3(Lot.x, 0.16f, 0.4f), new Color(0.75f, 0.75f, 0.72f), false);

        // prava prodavnica iz Blendera ako postoji, inace kocke
        if (Models.Store(root, new Vector3(0, 0, StoreFront + 4f)))
            ParkingGame.Part(PrimitiveType.Cube, root, new Vector3(0, -0.02f, StoreFront + 2f), new Vector3(Lot.x, 0.06f, 4f), new Color(0.62f, 0.62f, 0.6f), false).name = "Sidewalk";
        else
            BuildStore();

        // cunjevi ispred ulaza i na rubu parkinga (ako ima Kenney modela)
        foreach (float x in new[] { -10f, -8f, 8f, 10f })
            Models.Prop("Cars/cone", root, new Vector3(x, 0, StoreFront - 3.5f), 0.7f, Random.Range(0f, 360f));
        foreach (float x in new[] { -39f, -37.5f, 37.5f, 39f })
            Models.Prop("Cars/cone", root, new Vector3(x, 0, -Lot.y / 2 + 1f), 0.7f, Random.Range(0f, 360f));

        // kolica: dva ispred prodavnice, tri uz rubove parkinga (izvan traka kojima voze kamioni)
        var cartSpots = new[] { new Vector3(Random.Range(-28f, -14f), 0, 27.6f), new Vector3(Random.Range(14f, 28f), 0, 27.8f),
                                new Vector3(-38f, 0, -21.5f), new Vector3(38.2f, 0, -1.5f), new Vector3(-38.3f, 0, 15f) };
        foreach (var c in cartSpots) Models.Cart(root, c, Random.Range(0f, 360f));

        // lampe na srednjim linijama redova
        foreach (float z in new[] { 11f, 28f, 45f })
            foreach (float x in new[] { -30f, -15f, 0f, 15f, 30f })
                Lamp(new Vector3(x, 0, z - Lot.y / 2));

        // pod za igraca i nevidljivi zidovi oko parkinga (prodavnica je sa sjeverne strane)
        Wall("Floor", new Vector3(0, -0.5f, 0), new Vector3(200, 1, 200));
        Wall("WallWest", new Vector3(-Lot.x / 2 - 0.5f, 2, 0), new Vector3(1, 4, Lot.y + 10));
        Wall("WallEast", new Vector3(Lot.x / 2 + 0.5f, 2, 0), new Vector3(1, 4, Lot.y + 10));
        Wall("WallSouth", new Vector3(0, 2, -Lot.y / 2 - 0.5f), new Vector3(Lot.x + 10, 4, 1));
        Wall("WallStore", new Vector3(0, 2, StoreFront - 0.5f), new Vector3(Lot.x + 10, 4, 1));
        return root;
    }

    static void Wall(string name, Vector3 pos, Vector3 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        go.AddComponent<BoxCollider>().size = size;
    }

    // na kraju: sve pod "World" spoji u par velikih meshova
    public static void Bake() => StaticBatchingUtility.Combine(root.gameObject);

    static void BuildStore()
    {
        var wall = new Color(0.86f, 0.8f, 0.68f);
        var dark = new Color(0.12f, 0.15f, 0.2f);
        var green = new Color(0.1f, 0.33f, 0.24f);
        var gold = new Color(0.85f, 0.68f, 0.25f);
        float f = StoreFront;

        ParkingGame.Part(PrimitiveType.Cube, root, new Vector3(0, 7, f + 15), new Vector3(70, 14, 30), wall).name = "Store";
        ParkingGame.Part(PrimitiveType.Cube, root, new Vector3(0, 14.3f, f + 15), new Vector3(71, 0.8f, 31), new Color(0.35f, 0.33f, 0.3f));
        // ulaz i izlozi
        ParkingGame.Part(PrimitiveType.Cube, root, new Vector3(0, 3, f - 0.1f), new Vector3(16, 6, 0.4f), dark);
        foreach (float x in new[] { -24f, 24f })
            ParkingGame.Part(PrimitiveType.Cube, root, new Vector3(x, 3.2f, f - 0.1f), new Vector3(14, 3.5f, 0.3f), dark);
        // nadstresnica iznad ulaza
        ParkingGame.Part(PrimitiveType.Cube, root, new Vector3(0, 6.4f, f - 2f), new Vector3(20, 0.4f, 4), green);
        // velika tabla
        ParkingGame.Part(PrimitiveType.Cube, root, new Vector3(0, 10.5f, f - 0.3f), new Vector3(36, 5, 0.4f), gold);
        ParkingGame.Part(PrimitiveType.Cube, root, new Vector3(0, 10.5f, f - 0.5f), new Vector3(35, 4.3f, 0.4f), green);
        Text("MEGA MARKET", new Vector3(0, 10.5f, f - 0.75f), 0.32f, new Color(1f, 0.95f, 0.8f));
        // manje table
        ParkingGame.Part(PrimitiveType.Cube, root, new Vector3(-24, 6.2f, f - 0.3f), new Vector3(12, 1.6f, 0.3f), green);
        Text("FRESH FOOD", new Vector3(-24, 6.2f, f - 0.5f), 0.1f, Color.white);
        ParkingGame.Part(PrimitiveType.Cube, root, new Vector3(24, 6.2f, f - 0.3f), new Vector3(12, 1.6f, 0.3f), new Color(0.55f, 0.12f, 0.25f));
        Text("OPEN 24/7", new Vector3(24, 6.2f, f - 0.5f), 0.1f, Color.white);
    }

    static void Lamp(Vector3 p)
    {
        var grey = new Color(0.4f, 0.42f, 0.45f);
        var pole = ParkingGame.Part(PrimitiveType.Cylinder, root, p + new Vector3(0, 4, 0), new Vector3(0.25f, 4, 0.25f), grey);
        pole.name = "Lamp";
        pole.AddComponent<CapsuleCollider>();
        ParkingGame.Part(PrimitiveType.Cube, root, p + new Vector3(0, 8, 0), new Vector3(3.2f, 0.18f, 0.25f), grey);
        foreach (float x in new[] { -1.4f, 1.4f })
            ParkingGame.Part(PrimitiveType.Cube, root, p + new Vector3(x, 7.85f, 0), new Vector3(0.9f, 0.2f, 0.5f), new Color(0.95f, 0.93f, 0.8f));
    }

    // tekst u svijetu, cita se gledajuci prema +z (prema prodavnici)
    static void Text(string text, Vector3 pos, float size, Color color)
    {
        var go = new GameObject("Text " + text);
        go.transform.SetParent(root, false);
        var tm = go.AddComponent<TextMesh>();
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.font = font;
        tm.text = text;
        tm.fontSize = 100;
        tm.characterSize = size;
        tm.fontStyle = FontStyle.Bold;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;
        go.GetComponent<MeshRenderer>().material = font.material;
        go.transform.position = pos;
    }
}
