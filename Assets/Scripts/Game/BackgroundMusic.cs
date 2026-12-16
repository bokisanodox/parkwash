using System.Threading;
using UnityEngine;

// chill lo-fi u pozadini (LoFi.cs), vrti se u krug. glasnoca u Tikkitu (music_volume, 0 = ugaseno).
// racuna se u pozadinskoj niti da igra ne zastane na pocetku. utisa se dok traje cutscena (ona ima svoju glazbu)
public class BackgroundMusic : MonoBehaviour
{
    ParkingGame game;
    AudioSource src;
    float[] data;
    volatile bool ready;
    const int Rate = 44100;

    public void Init(ParkingGame g)
    {
        game = g;
        src = gameObject.AddComponent<AudioSource>();
        src.loop = true;
        src.spatialBlend = 0f;
        src.volume = 0f;
        new Thread(() => { data = LoFi.Generate(Rate); ready = true; }) { IsBackground = true }.Start();
    }

    void Update()
    {
        if (src == null) return;
        if (ready && src.clip == null)
        {
            var clip = AudioClip.Create("lofi", data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            data = null;
            src.clip = clip;
            src.Play();
        }
        float want = Mathf.Clamp01(game.Settings.music_volume / 100f) * 0.6f;
        if (game.Cut != null && game.Cut.Playing) want = 0f;
        src.volume = Mathf.MoveTowards(src.volume, want, Time.deltaTime * 0.5f);
    }
}
