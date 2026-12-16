using UnityEngine;

// blato na autu koji stalno stoji. TOCNO kao na parkingu: bajtovi, 255 = 1 na brojacu,
// celija je ili cista (0) ili ima barem MinVisible, pa nista nevidljivo ne ostane.
// mreza celija gleda auto odozgo (sirina x duzina); bocne strane uzimaju celiju iznad sebe.
// "ljuska" = isti mesh jos jednom s blatnim shaderom, malo napuhan, preko auta
public class CarMud : MonoBehaviour
{
    public const int Layer = 8;          // mlaz trazi ovaj sloj za aute
    const int NX = 12, NZ = 28;
    const int Unit = DirtMap.Unit, MinVisible = DirtMap.MinVisible, Max = DirtMap.MaxPerPixel;

    readonly ushort[] mud = new ushort[NX * NZ];
    long sum;
    Vector2 size = new Vector2(1.9f, 4.3f);   // m, lokalno x i z (kao box collider)
    Texture2D mask;
    readonly Color32[] maskPx = new Color32[NX * NZ];
    bool maskDirty;
    Material mat;

    public long SumBytes => sum;

    public void Init()
    {
        var box = GetComponent<BoxCollider>();
        if (box != null) size = new Vector2(box.size.x, box.size.z);
        foreach (var tr in GetComponentsInChildren<Transform>()) tr.gameObject.layer = Layer;

        mask = new Texture2D(NX, NZ, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Car mud" };
        var sh = Resources.Load<Shader>("PeracinaCarMud");
        if (sh == null) return;
        mat = new Material(sh);
        mat.SetTexture("_Mask", mask);
        mat.SetVector("_Size", new Vector4(size.x, size.y, 0, 0));

        // ljuska preko svakog dijela modela (ne preko sjene na podu)
        foreach (var mf in GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null || mf.GetComponent<MeshRenderer>() == null) continue;
            var src = mf.GetComponent<MeshRenderer>();
            if (src.sharedMaterial != null && src.sharedMaterial.shader != null && src.sharedMaterial.shader.name.Contains("Blob")) continue;
            var go = new GameObject("Mud shell");
            go.layer = Layer;
            go.transform.SetParent(mf.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var r = go.AddComponent<MeshRenderer>();
            var mats = new Material[Mathf.Max(1, mf.sharedMesh.subMeshCount)];
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        Upload();
    }

    void LateUpdate()
    {
        if (mat != null) mat.SetMatrix("_W2L", transform.worldToLocalMatrix);
        if (maskDirty) Upload();
    }

    void Upload()
    {
        maskDirty = false;
        for (int i = 0; i < mud.Length; i++)
        {
            int v = mud[i];
            byte a = (byte)(v == 0 ? 0 : Mathf.Clamp(110 + v / 4, 110, 255));
            maskPx[i] = new Color32(a, (byte)Mathf.Min(255, v / Unit * 40), 0, 255);
        }
        mask.SetPixels32(maskPx);
        mask.Apply(false);
    }

    int Cell(Vector3 world)
    {
        var l = transform.InverseTransformPoint(world);
        int x = Mathf.Clamp(Mathf.FloorToInt((l.x / size.x + 0.5f) * NX), 0, NX - 1);
        int z = Mathf.Clamp(Mathf.FloorToInt((l.z / size.y + 0.5f) * NZ), 0, NZ - 1);
        return z * NX + x;
    }

    // doda TOCNO bytes u mrlje. vraca koliko NIJE stalo (to ide na parking)
    public long AddExact(long bytes)
    {
        if (bytes <= 0) return 0;
        long left = bytes;
        for (int tries = 0; tries < 400 && left > 0; tries++)
        {
            // mrlja: krug celija oko slucajne tocke
            int cx = Random.Range(0, NX), cz = Random.Range(0, NZ);
            int rad = Random.Range(1, 4);
            int per = Random.Range(300, 1400);
            for (int z = cz - rad; z <= cz + rad && left > 0; z++)
                for (int x = cx - rad; x <= cx + rad && left > 0; x++)
                {
                    if (x < 0 || z < 0 || x >= NX || z >= NZ) continue;
                    if ((x - cx) * (x - cx) + (z - cz) * (z - cz) > rad * rad + 1) continue;
                    int i = z * NX + x;
                    int v = mud[i];
                    long give = System.Math.Min(left, System.Math.Min(per, Max - v));
                    if (v == 0 && give < MinVisible) continue;     // ne smije ostati nevidljivo
                    mud[i] = (ushort)(v + give);
                    left -= give;
                    sum += give;
                }
        }
        // mali ostatak: na celiju koja vec ima blata
        if (left > 0)
            for (int i = 0; i < mud.Length && left > 0; i++)
            {
                if (mud[i] == 0) continue;
                long give = System.Math.Min(left, Max - mud[i]);
                mud[i] = (ushort)(mud[i] + give);
                left -= give;
                sum += give;
            }
        maskDirty = true;
        return left;
    }

    // pere oko tocke pogotka. vraca TOCNO koliko je skinuto (najvise budget)
    public long Wash(Vector3 hit, float radiusM, long budget)
    {
        if (sum == 0 || budget <= 0) return 0;
        var l = transform.InverseTransformPoint(hit);
        float fx = (l.x / size.x + 0.5f) * NX, fz = (l.z / size.y + 0.5f) * NZ;
        float rx = radiusM / size.x * NX, rz = radiusM / size.y * NZ;
        long got = 0;
        for (int z = Mathf.FloorToInt(fz - rz); z <= Mathf.CeilToInt(fz + rz); z++)
            for (int x = Mathf.FloorToInt(fx - rx); x <= Mathf.CeilToInt(fx + rx); x++)
            {
                if (x < 0 || z < 0 || x >= NX || z >= NZ || budget - got <= 0) continue;
                float dx = (x + 0.5f - fx) / Mathf.Max(0.01f, rx), dz = (z + 0.5f - fz) / Mathf.Max(0.01f, rz);
                if (dx * dx + dz * dz > 1f) continue;
                int i = z * NX + x;
                int v = mud[i];
                if (v == 0) continue;
                long cut = System.Math.Min(v, System.Math.Min(1200, budget - got));
                long rest = v - cut;
                // ostatak ispod MinVisible: skini i njega ako ima budzeta, inace ostavi za sljedeci put
                if (rest > 0 && rest < MinVisible && budget - got - cut >= rest) { cut += rest; rest = 0; }
                mud[i] = (ushort)rest;
                got += cut;
            }
        sum -= got;
        if (got > 0) maskDirty = true;
        return got;
    }

    public void Clear()
    {
        System.Array.Clear(mud, 0, mud.Length);
        sum = 0;
        maskDirty = true;
    }

    // tocka s najvise blata (za strelice), ili null
    public bool DirtiestPoint(out Vector3 p)
    {
        p = transform.position;
        if (sum == 0) return false;
        int best = 0;
        for (int i = 1; i < mud.Length; i++) if (mud[i] > mud[best]) best = i;
        float x = ((best % NX) + 0.5f) / NX - 0.5f, z = ((best / NX) + 0.5f) / NZ - 0.5f;
        p = transform.TransformPoint(new Vector3(x * size.x, 1.5f, z * size.y));
        return true;
    }
}
