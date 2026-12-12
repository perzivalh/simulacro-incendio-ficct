using UnityEngine;

// Sonidos que no venían con la base, generados por código (no hacen falta archivos extra).
public static class SintetizadorAudio
{
    const int Frecuencia = 44100;

    // Estruendo grave de un derrumbe: ruido filtrado con caída.
    public static AudioClip Derrumbe()
    {
        int n = Frecuencia * 3;
        float[] d = new float[n];
        float filtro = 0f;
        var rnd = new System.Random(7);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Frecuencia;
            float ruido = (float)(rnd.NextDouble() * 2.0 - 1.0);
            filtro += (ruido - filtro) * 0.035f;
            float env = Mathf.Exp(-t * 1.6f) * (t < 0.02f ? t / 0.02f : 1f);
            float golpes = (t % 0.37f < 0.05f && t < 1.4f) ? 1.6f : 1f;
            d[i] = Mathf.Clamp(filtro * 6f * env * golpes + Mathf.Sin(t * 2f * Mathf.PI * 42f) * 0.35f * env, -1f, 1f);
        }
        AudioClip c = AudioClip.Create("Derrumbe", n, 1, Frecuencia, false);
        c.SetData(d, 0);
        return c;
    }

    // Siseo del extintor.
    public static AudioClip Chorro()
    {
        int n = Frecuencia;
        float[] d = new float[n];
        var rnd = new System.Random(3);
        float prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float ruido = (float)(rnd.NextDouble() * 2.0 - 1.0);
            float alto = ruido - prev;   // filtro paso alto simple
            prev = ruido;
            d[i] = alto * 0.25f;
        }
        AudioClip c = AudioClip.Create("Chorro", n, 1, Frecuencia, false);
        c.SetData(d, 0);
        return c;
    }

    // Tos breve.
    public static AudioClip Tos()
    {
        int n = (int)(Frecuencia * 0.9f);
        float[] d = new float[n];
        var rnd = new System.Random(11);
        float f = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Frecuencia;
            float ruido = (float)(rnd.NextDouble() * 2.0 - 1.0);
            f += (ruido - f) * 0.25f;
            float e1 = t < 0.25f ? Mathf.Sin(t / 0.25f * Mathf.PI) : 0f;
            float e2 = (t > 0.38f && t < 0.6f) ? Mathf.Sin((t - 0.38f) / 0.22f * Mathf.PI) * 0.7f : 0f;
            d[i] = f * (e1 + e2) * 0.8f;
        }
        AudioClip c = AudioClip.Create("Tos", n, 1, Frecuencia, false);
        c.SetData(d, 0);
        return c;
    }
}
