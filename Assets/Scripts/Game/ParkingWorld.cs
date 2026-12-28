using System.Collections.Generic;
using UnityEngine;

// slozi svijet: ogroman parking, velika prodavnica, lampe, trava okolo
// sve u metrima, parking je centriran na (0,0,0): x -40..40, z -30..30, prodavnica iza z = 30
public static class ParkingWorld
{
    // velicina parkinga (meni igre): mala, srednja, velika (stara), ogromna.
    // parking su "blokovi" od dva reda mjesta (3 x 5 m) oko srednje linije; izmedju blokova je traka.
    // brojevi moraju odgovarat PeracinaGround.shader (_Lot, _Blocks)
    public static readonly string[] SizeNames = { "SMALL", "MEDIUM", "LARGE", "HUGE" };
    static readonly int[] blocksBy = { 1, 2, 3, 4 }, perRowBy = { 12, 18, 24, 32 };
    public static int Size { get; private set; } = 2;
    public static int Blocks { get; private set; } = 3;
    public static int PerRow { get; private set; } = 24;
    public static int Rows => Blocks * 2;
    public static int Stalls => PerRow * Rows;
    public static Vector2 Lot { get; private set; } = new Vector2(80, 60);
    public static float StoreFront => Lot.y / 2f;
    // od sredine do najdaljeg ugla (+ malo), za "trazi po cijelom parkingu"
    public static float Reach => Lot.magnitude / 2f + 2f;
    // koliko je parking velik u odnosu na veliki (80 x 60): za pocetno blato
    public static float AreaK => Lot.x * Lot.y / 4800f;
    public static float WallK => (Lot.x + 2f * Lot.y) / 200f;

    public static Vector2 LotFor(int size)
    {
        size = Mathf.Clamp(size, 0, 3);
        return new Vector2(8 + 3 * perRowBy[size], 26 + 17 * (blocksBy[size] - 1));
    }

    public static void Configure(int size)
    {
        Size = Mathf.Clamp(size, 0, 3);
        Blocks = blocksBy[Size];
        PerRow = perRowBy[Size];
        Lot = new Vector2(8 + 3 * PerRow, 26 + 17 * (Blocks - 1));
    }

    // z (od juznog ruba) prvog reda mjesta u bloku, i traka ispred svakog reda
    static float RowFrom(int r) => 6 + 17 * (r / 2) + 5 * (r % 2);
    static float LaneOfRow(int r) => r % 2 == 1 ? 19.5f + 17 * (r / 2) : (r / 2 == 0 ? 3f : 19.5f + 17 * (r / 2 - 1));

    public static Vector3 StallPos(int i) =>
        new Vector3(-Lot.x / 2 + 4 + 1.5f + 3 * (i % PerRow), 0, RowFrom(i / PerRow) + 2.5f - Lot.y / 2);

    public static float LaneZ(int i) => LaneOfRow(i / PerRow) - Lot.y / 2;

    // sve trake (z u svijetu): juzna, izmedju blokova, sjeverna
    public static List<float> Lanes()
    {
        var l = new List<float> { 3f - Lot.y / 2 };
        for (int k = 0; k < Blocks; k++) l.Add(19.5f + 17 * k - Lot.y / 2);
        return l;
    }

    // traka (z) najbliza tocki
    public static float NearestLane(float z)
    {
        float best = 3f - Lot.y / 2;
        foreach (var w in Lanes())
            if (Mathf.Abs(w - z) < Mathf.Abs(best - z)) best = w;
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

        // lampe na srednjim linijama redova, svakih 15 m
        for (int b = 0; b < Blocks; b++)
            for (float x = -Mathf.Floor((Lot.x / 2 - 8) / 15f) * 15f; x <= Lot.x / 2 - 8; x += 15f)
                Lamp(new Vector3(x, 0, 11 + 17 * b - Lot.y / 2));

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
        if (ParkKit.Has("lamp"))
        {
            var go = ParkKit.Spawn("lamp", root, p, Quaternion.identity);
            go.name = "Lamp";
            var cc = go.AddComponent<CapsuleCollider>();
            cc.center = new Vector3(0, 4f, 0); cc.radius = 0.25f; cc.height = 8f;
            return;
        }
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
