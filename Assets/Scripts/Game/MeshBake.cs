using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// model iz vise dijelova (FBX) pretvori u jedan mesh s jednim dijelom po materijalu, jednom po modelu.
// svaki primjerak je onda jedan MeshRenderer: puno manje draw callova, bez Animatora, bez praznih objekata
public static class MeshBake
{
    public class Part { public string name; public Mesh mesh; public Material[] mats; public Matrix4x4 local; }

    public class Baked
    {
        public Mesh mesh;
        public Material[] mats;
        public Bounds bounds;
        public readonly List<Part> parts = new List<Part>();                       // dijelovi koji ostaju zasebni (npr. cetkice)
        public readonly Dictionary<string, Vector3> markers = new Dictionary<string, Vector3>(); // Front, Tip...
    }

    static readonly Dictionary<(GameObject, string), Baked> cache = new Dictionary<(GameObject, string), Baked>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() => cache.Clear();

    // skipPrefix: dijelovi cije ime pocinje s tim ostaju zasebni objekti (npr. "Brush_" da se mogu vrtjeti)
    public static Baked Get(GameObject prefab, string skipPrefix = null)
    {
        var key = (prefab, skipPrefix ?? "");
        if (cache.TryGetValue(key, out var b)) return b;

        b = new Baked();
        var tmp = Object.Instantiate(prefab);
        tmp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        tmp.transform.localScale = Vector3.one;
        var toRoot = tmp.transform.worldToLocalMatrix;

        foreach (var t in tmp.GetComponentsInChildren<Transform>())
            if (t.name.StartsWith("Front") || t.name.StartsWith("Tip") || t.name.StartsWith("Battery"))
                b.markers[t.name.Split('.')[0]] = toRoot.MultiplyPoint3x4(t.position);

        var groups = new Dictionary<Material, List<CombineInstance>>();
        var order = new List<Material>();
        int verts = 0;
        foreach (var mf in tmp.GetComponentsInChildren<MeshFilter>())
        {
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || mf.sharedMesh == null) continue;
            var m = toRoot * mf.transform.localToWorldMatrix;
            if (skipPrefix != null && mf.name.StartsWith(skipPrefix))
            {
                b.parts.Add(new Part { name = mf.name, mesh = mf.sharedMesh, mats = mr.sharedMaterials, local = m });
                continue;
            }
            var mats = mr.sharedMaterials;
            for (int s = 0; s < mf.sharedMesh.subMeshCount; s++)
            {
                var mat = mats[Mathf.Min(s, mats.Length - 1)];
                if (!groups.TryGetValue(mat, out var list)) { list = new List<CombineInstance>(); groups[mat] = list; order.Add(mat); }
                list.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = s, transform = m });
            }
            verts += mf.sharedMesh.vertexCount;
        }

        var fmt = verts > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        var subs = new List<CombineInstance>();
        foreach (var mat in order)
        {
            var part = new Mesh { indexFormat = fmt };
            part.CombineMeshes(groups[mat].ToArray(), true, true);
            subs.Add(new CombineInstance { mesh = part, transform = Matrix4x4.identity });
        }
        b.mesh = new Mesh { name = prefab.name + " (baked)", indexFormat = fmt };
        b.mesh.CombineMeshes(subs.ToArray(), false, false);
        b.mesh.RecalculateBounds();
        foreach (var s in subs) Object.Destroy(s.mesh);
        b.mats = order.ToArray();
        b.bounds = b.mesh.bounds;

        Object.DestroyImmediate(tmp);
        cache[key] = b;
        return b;
    }

    // jedan objekt s gotovim meshom. zasebni dijelovi (cetkice) postanu djeca i vrate se u "parts"
    public static GameObject Spawn(Baked b, string name, Transform parent, Vector3 localPos, Quaternion localRot, float scale, bool shadows, List<Transform> parts = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = Vector3.one * scale;
        Renderer(go, b.mesh, b.mats, shadows);
        foreach (var p in b.parts)
        {
            var c = new GameObject(p.name);
            c.transform.SetParent(go.transform, false);
            c.transform.localPosition = p.local.GetColumn(3);
            c.transform.localRotation = p.local.rotation;
            c.transform.localScale = p.local.lossyScale;
            Renderer(c, p.mesh, p.mats, shadows);
            parts?.Add(c.transform);
        }
        return go;
    }

    static void Renderer(GameObject go, Mesh mesh, Material[] mats, bool shadows)
    {
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = mats;
        mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    // kako okrenuti, skalirati i spustiti model da stoji na tlu, sredina u (0,0), duzina/visina = size
    // byLength: size je duzina po z (auti), inace visina
    public static void Fit(Baked b, float size, bool byLength, out Vector3 pos, out Quaternion rot, out float scale)
    {
        var bb = b.bounds;
        rot = byLength && bb.size.x > bb.size.z ? Quaternion.Euler(0, 90, 0) : Quaternion.identity;
        float along = byLength ? Mathf.Max(bb.size.x, bb.size.z) : bb.size.y;
        scale = size / Mathf.Max(along, 0.001f);
        var c = rot * bb.center;
        pos = new Vector3(-c.x * scale, -bb.min.y * scale, -c.z * scale);
    }
}
