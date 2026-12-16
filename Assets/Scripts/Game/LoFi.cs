// chill lo-fi petlja, sve izracunato u kodu (nema tudje glazbe).
// 78 BPM, 16 taktova: Fmaj7 - Em7 - Dm7 - Cmaj7 (po 2 takta), drugi put s drugom melodijom.
// elektricni klavir, bas, mekani bubanj, sve malo priguseno. bez suma i pucketanja.
// cisti C# bez Unityja, pa se moze probati i izvan igre
public static class LoFi
{
    const double Bpm = 78;

    public static float[] Generate(int rate)
    {
        double beat = 60.0 / Bpm, bar = beat * 4;
        int bars = 16;
        int n = (int)(bar * bars * rate);
        var mix = new float[n];
        var rnd = new System.Random(1234);

        // akordi (MIDI), 2 takta svaki
        int[][] chords =
        {
            new[] { 53, 57, 60, 64 },   // Fmaj7
            new[] { 52, 55, 59, 62 },   // Em7
            new[] { 50, 53, 57, 60 },   // Dm7
            new[] { 48, 52, 55, 59 },   // Cmaj7
        };

        for (int b = 0; b < bars; b++)
        {
            var ch = chords[(b / 2) % 4];
            double t0 = b * bar;
            // klavir: 1. dobu i "i" od 2. (sinkopa), na drugom taktu samo 1.
            Ep(mix, rate, ch, t0, beat * 1.6, 0.16);
            if (b % 2 == 0) Ep(mix, rate, ch, t0 + beat * 1.5 + Swing(beat), beat * 2.2, 0.11);
            else Ep(mix, rate, ch, t0 + beat * 2.5 + Swing(beat), beat * 1.4, 0.08);
            // bas: korijen dvije oktave dolje
            int root = ch[0] - 24;
            Bass(mix, rate, root, t0, beat * 1.4, 0.32);
            Bass(mix, rate, root, t0 + beat * 2.5 + Swing(beat), beat * 0.9, 0.24);
            if (b % 2 == 1) Bass(mix, rate, root + 7, t0 + beat * 3.5 + Swing(beat), beat * 0.45, 0.18);

            // bubanj
            Kick(mix, rate, t0, 0.55);
            Kick(mix, rate, t0 + beat * 2.5 + Swing(beat), 0.42);
            if (b % 4 == 3) Kick(mix, rate, t0 + beat * 3.25, 0.3);
            Snare(mix, rate, t0 + beat, 0.2, rnd);
            Snare(mix, rate, t0 + beat * 3, 0.2, rnd);
            for (int h = 0; h < 8; h++)
            {
                double ht = t0 + h * beat / 2 + (h % 2 == 1 ? Swing(beat) : 0);
                Hat(mix, rate, ht, h % 2 == 0 ? 0.05 : 0.032, rnd);
            }
        }

        // melodija: pentatonika, rijetke tihe note; druga polovica druga
        int[] mel1 = { 72, -1, 69, -1, 67, 69, -1, -1, 64, -1, 67, -1, 69, -1, 72, 74, -1, -1, 72, -1, 69, -1, 67, -1, 64, -1, -1, 62, 64, -1, -1, -1 };
        int[] mel2 = { 76, -1, 74, 72, -1, 69, -1, -1, 72, -1, 74, -1, 76, -1, 79, -1, 76, -1, 74, -1, 72, -1, 69, 67, -1, -1, 69, -1, 72, -1, -1, -1 };
        for (int k = 0; k < 64; k++)
        {
            int note = k < 32 ? mel1[k] : mel2[k - 32];
            if (note < 0) continue;
            double t = k * beat;   // jedna doba po mjestu, 64 dobe = 16 taktova
            Lead(mix, rate, note, t, beat * 1.3, 0.07);
        }

        // prigušeno (low-pass) i lagano "zasićeno", pa normalizirano
        double lp = 0, lp2 = 0, peak = 0.0001;
        for (int i = 0; i < n; i++)
        {
            lp += (mix[i] - lp) * 0.32;
            lp2 += (lp - lp2) * 0.55;
            double v = System.Math.Tanh(lp2 * 1.4);
            mix[i] = (float)v;
            if (System.Math.Abs(v) > peak) peak = System.Math.Abs(v);
        }
        float g = (float)(0.8 / peak);
        for (int i = 0; i < n; i++) mix[i] *= g;

        // glatki spoj kraja i pocetka petlje
        int fade = rate / 10;
        for (int i = 0; i < fade; i++)
        {
            float w = i / (float)fade;
            mix[n - fade + i] = mix[n - fade + i] * (1 - w) + mix[i] * w;
        }
        return mix;
    }

    static double Swing(double beat) => beat * 0.06;
    static double Hz(int midi) => 440.0 * System.Math.Pow(2, (midi - 69) / 12.0);

    static void Add(float[] mix, int rate, double t0, double len, System.Func<double, double> f)
    {
        int a = (int)(t0 * rate), b = System.Math.Min(mix.Length, (int)((t0 + len) * rate));
        for (int i = System.Math.Max(0, a); i < b; i++) mix[i] += (float)f(i / (double)rate - t0);
    }

    // elektricni klavir: sinus + malo harmonika, tremolo, polako gasi
    static void Ep(float[] mix, int rate, int[] notes, double t0, double len, double vol)
    {
        foreach (var m in notes)
        {
            double f = Hz(m), d = (m * 0.0137) % 0.02;
            Add(mix, rate, t0 + d, len + 0.6, t =>
            {
                double env = System.Math.Min(1, t / 0.012) * System.Math.Exp(-t * 1.6) * (t > len ? System.Math.Exp(-(t - len) * 8) : 1);
                double wob = 1 + 0.0015 * System.Math.Sin(2 * System.Math.PI * 0.4 * t);
                double p = 2 * System.Math.PI * f * wob * t;
                double v = System.Math.Sin(p) + 0.25 * System.Math.Sin(2 * p) * System.Math.Exp(-t * 4) + 0.08 * System.Math.Sin(3 * p) * System.Math.Exp(-t * 8);
                double trem = 1 - 0.18 * (0.5 + 0.5 * System.Math.Sin(2 * System.Math.PI * 4.2 * t));
                return v * env * trem * vol;
            });
        }
    }

    static void Bass(float[] mix, int rate, int note, double t0, double len, double vol)
    {
        double f = Hz(note);
        Add(mix, rate, t0, len + 0.15, t =>
        {
            double env = System.Math.Min(1, t / 0.008) * System.Math.Exp(-t * 1.2) * (t > len ? System.Math.Exp(-(t - len) * 20) : 1);
            double v = System.Math.Tanh(System.Math.Sin(2 * System.Math.PI * f * t) * 1.6);
            return v * env * vol;
        });
    }

    static void Lead(float[] mix, int rate, int note, double t0, double len, double vol)
    {
        double f = Hz(note);
        Add(mix, rate, t0, len + 0.4, t =>
        {
            double env = System.Math.Min(1, t / 0.03) * System.Math.Exp(-t * 2.2) * (t > len ? System.Math.Exp(-(t - len) * 6) : 1);
            double vib = 1 + 0.003 * System.Math.Sin(2 * System.Math.PI * 5 * t) * System.Math.Min(1, t / 0.3);
            double p = 2 * System.Math.PI * f * vib * t;
            return (System.Math.Sin(p) + 0.15 * System.Math.Sin(3 * p)) * env * vol;
        });
    }

    static void Kick(float[] mix, int rate, double t0, double vol)
    {
        Add(mix, rate, t0, 0.35, t =>
        {
            double f = 50 + 70 * System.Math.Exp(-t * 30);
            double ph = 2 * System.Math.PI * (50 * t + 70 * (1 - System.Math.Exp(-t * 30)) / 30);
            return System.Math.Sin(ph) * System.Math.Exp(-t * 9) * vol;
        });
    }

    static void Snare(float[] mix, int rate, double t0, double vol, System.Random rnd)
    {
        double lp = 0;
        Add(mix, rate, t0, 0.25, t =>
        {
            double w = rnd.NextDouble() * 2 - 1;
            lp += (w - lp) * 0.35;
            double body = System.Math.Sin(2 * System.Math.PI * 185 * t) * System.Math.Exp(-t * 25) * 0.4;
            return (lp * System.Math.Exp(-t * 16) + body) * vol;
        });
    }

    static void Hat(float[] mix, int rate, double t0, double vol, System.Random rnd)
    {
        double prev = 0;
        Add(mix, rate, t0, 0.06, t =>
        {
            double w = rnd.NextDouble() * 2 - 1;
            double hp = w - prev;
            prev = w;
            return hp * System.Math.Exp(-t * 70) * vol;
        });
    }
}
