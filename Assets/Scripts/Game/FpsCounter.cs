using UnityEngine;

// FPS u gornjem desnom kutu. F3 pali/gasi. broj se osvjezava 2 puta u sekundi (prosjek), plus najgori frame
public class FpsCounter : MonoBehaviour
{
    public bool show = true;
    public System.Func<string> Extra;   // dodatni redak (procjena koliko treba za cijeli parking)

    int frames;
    float time, worst, nextUpdate;
    string text = "";
    Color color = Color.white;
    GUIStyle style;

    void Awake() => useGUILayout = false;

    void Update()
    {
        if (Controls.ToggleFps) show = !show;

        float dt = Time.unscaledDeltaTime;
        frames++;
        time += dt;
        if (dt > worst) worst = dt;

        if (Time.unscaledTime >= nextUpdate)
        {
            float fps = frames / Mathf.Max(time, 1e-4f);
            text = Mathf.RoundToInt(fps) + " FPS  " + (1000f * time / Mathf.Max(frames, 1)).ToString("0.0") + " ms  (max " + (worst * 1000f).ToString("0") + " ms)";
            color = fps >= 55 ? new Color(0.4f, 1f, 0.4f) : fps >= 30 ? new Color(1f, 0.85f, 0.2f) : new Color(1f, 0.35f, 0.3f);
            frames = 0;
            time = worst = 0;
            nextUpdate = Time.unscaledTime + 0.5f;
            if (Extra != null) text += "\n" + Extra();
        }
    }

    void OnGUI()
    {
        if (!show || Event.current.type != EventType.Repaint) return;
        if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
        GUI.matrix = Matrix4x4.identity;
        var r = new Rect(Screen.width - 620, 10, 610, 60);
        style.normal.textColor = Color.black;
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
        style.normal.textColor = color;
        GUI.Label(r, text, style);
    }
}
