using System.Collections.Generic;
using UnityEngine;

// modeli napravljeni u Blenderu (isti postupak kao Bomb Run), svi u jednoj datoteci: Resources/ParkModels.bytes.
// boja tocke je prava boja ili utor 1 ("A") koji igra oboji (boja auta). sjena u udubljenjima je vec upisana u boju.
// alfa boje = koliko svijetli sama (neon, svjetla), uv.x = sjaj
public static class ParkKit
{
    class Model { public Vector3[] V, N; public Color[] C; public byte[] S; public float[] Ao, Gloss, Glow; public int[] T; public Vector3 Min, Max; }

    static Dictionary<string, Model> all;
    static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
    static Material mat;

    // Unity izmedju dva Play-a pamti stare modele: uvijek ucitaj ponovo
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { all = null; meshes.Clear(); mat = null; }

    static void Ensure()
    {
        if (all != null) return;
        all = new Dictionary<string, Model>();
        var t = Resources.Load<TextAsset>("ParkModels");
        if (t == null) { Debug.LogWarning("parkwash: nema ParkModels.bytes, koriste se stari modeli"); return; }
        Read(t.bytes);
        Resources.UnloadAsset(t);
    }

    public static bool Has(string name) { Ensure(); return all.ContainsKey(name); }

    public static Bounds BoundsOf(string name)
    {
        Ensure();
        if (!all.TryGetValue(name, out var d)) return new Bounds();
        var b = new Bounds(); b.SetMinMax(d.Min, d.Max); return b;
    }

    static int I32(byte[] b, ref int p) { int v = b[p] | b[p + 1] << 8 | b[p + 2] << 16 | b[p + 3] << 24; p += 4; return v; }
    static float F32(byte[] b, ref int p) { float v = System.BitConverter.ToSingle(b, p); p += 4; return v; }

    static void Read(byte[] b)
    {
        int p = 0;
        int count = I32(b, ref p);
        for (int m = 0; m < count; m++)
        {
            int len = b[p++];
            string name = System.Text.Encoding.ASCII.GetString(b, p, len); p += len;
            int nv = I32(b, ref p), nt = I32(b, ref p);
            var ext = new Vector3(F32(b, ref p), F32(b, ref p), F32(b, ref p));
            var mid = new Vector3(F32(b, ref p), F32(b, ref p), F32(b, ref p));
            var d = new Model { V = new Vector3[nv], N = new Vector3[nv], C = new Color[nv], S = new byte[nv], Ao = new float[nv], Gloss = new float[nv], Glow = new float[nv], T = new int[nt * 3], Min = mid - ext, Max = mid + ext };
            for (int i = 0; i < nv; i++)
            {
                float x = (short)(b[p] | b[p + 1] << 8) / 32767f, y = (short)(b[p + 2] | b[p + 3] << 8) / 32767f, z = (short)(b[p + 4] | b[p + 5] << 8) / 32767f;
                p += 6;
                d.V[i] = new Vector3(mid.x + x * ext.x, mid.y + y * ext.y, mid.z + z * ext.z);
            }
            for (int i = 0; i < nv; i++) { d.N[i] = new Vector3((sbyte)b[p] / 127f, (sbyte)b[p + 1] / 127f, (sbyte)b[p + 2] / 127f); p += 3; }
            for (int i = 0; i < nv; i++) { d.C[i] = new Color(b[p] / 255f, b[p + 1] / 255f, b[p + 2] / 255f); p += 3; }
            for (int i = 0; i < nv; i++) d.S[i] = b[p++];
            for (int i = 0; i < nv; i++) d.Ao[i] = b[p++] / 255f;
            for (int i = 0; i < nv; i++) { d.Gloss[i] = b[p] / 255f; d.Glow[i] = b[p + 1] / 255f; p += 2; }
            bool big = nv > 65535;
            for (int i = 0; i < nt * 3; i++)
            {
                if (big) d.T[i] = I32(b, ref p);
                else { d.T[i] = b[p] | b[p + 1] << 8; p += 2; }
            }
            all[name] = d;
        }
    }

    static float Lin(float c) => c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);

    // mesh modela; paint = boja za utor "A" (auto). isti model i boja se rade samo jednom
    public static Mesh Mesh(string name, Color paint)
    {
        Ensure();
        string key = name + "|" + ColorUtility.ToHtmlStringRGB(paint);
        if (meshes.TryGetValue(key, out var mesh) && mesh != null) return mesh;
        if (!all.TryGetValue(name, out var d)) return null;
        int n = d.V.Length;
        var col = new Color[n];
        var uv = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            var c = d.S[i] == 1 ? paint : d.C[i];
            float k = d.Ao[i];
            col[i] = new Color(Lin(c.r * k), Lin(c.g * k), Lin(c.b * k), d.Glow[i]);
            uv[i] = new Vector2(d.Gloss[i], 0f);
        }
        mesh = new Mesh { name = name, indexFormat = n > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        mesh.vertices = d.V;
        mesh.normals = d.N;
        mesh.colors = col;
        mesh.uv = uv;
        mesh.triangles = d.T;
        mesh.RecalculateBounds();
        meshes[key] = mesh;
        return mesh;
    }

    public static Material Material
    {
        get
        {
            if (mat != null) return mat;
            var sh = Resources.Load<Shader>("ParkToon");
            mat = new Material(sh != null ? sh : Shader.Find("Universal Render Pipeline/Unlit")) { name = "ParkToon", enableInstancing = true };
            return mat;
        }
    }

    // model kao dijete "parent", na pos / rot / scale (lokalno). vraca null ako modela nema
    public static GameObject Spawn(string name, Transform parent, Vector3 pos, Quaternion rot, float scale, bool shadows, Color paint, string goName = "Model")
    {
        var mesh = Mesh(name, paint);
        if (mesh == null) return null;
        var go = new GameObject(goName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = Vector3.one * scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = Material;
        r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    public static GameObject Spawn(string name, Transform parent, Vector3 pos, Quaternion rot, float scale = 1f, bool shadows = true)
        => Spawn(name, parent, pos, rot, scale, shadows, Color.white);
}
