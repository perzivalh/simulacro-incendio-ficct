using System.IO;
using UnityEditor;
using UnityEngine;

// Texturas generadas por código (ladrillo, cerámica, césped, adoquín, cielo raso, humo, íconos de salida).
// Se guardan como PNG en Assets/Generado/Texturas para que queden en el repositorio.
public static class TexturasProcedurales
{
    const string Carpeta = "Assets/Generado/Texturas";

    static float Fbm(float x, float y, int oct = 4)
    {
        float v = 0f, a = 0.5f, f = 1f;
        for (int i = 0; i < oct; i++)
        {
            v += a * Mathf.PerlinNoise(x * f + 17.3f * i, y * f + 9.1f * i);
            f *= 2f;
            a *= 0.5f;
        }
        return v;
    }

    static float Hash(int x, int y)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }
    }

    static Texture2D Guardar(string nombre, Texture2D t, bool lineal = false, bool alfa = false, TextureWrapMode wrap = TextureWrapMode.Repeat)
    {
        Directory.CreateDirectory(Carpeta);
        string ruta = $"{Carpeta}/{nombre}.png";
        File.WriteAllBytes(ruta, t.EncodeToPNG());
        AssetDatabase.ImportAsset(ruta, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(ruta);
        ti.sRGBTexture = !lineal;
        ti.alphaIsTransparency = alfa;
        ti.wrapMode = wrap;
        ti.mipmapEnabled = true;
        ti.anisoLevel = 4;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
    }

    static Texture2D Nueva(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false);

    public static Texture2D Ruido(string nombre, Color c, float variacion, float escala, int tam = 256)
    {
        Texture2D t = Nueva(tam, tam);
        for (int y = 0; y < tam; y++)
        for (int x = 0; x < tam; x++)
        {
            float u = x / (float)tam, v = y / (float)tam;
            // ruido tileable: mezcla de 4 muestras
            float n = Mathf.Lerp(Mathf.Lerp(Fbm(u * escala, v * escala), Fbm((u - 1) * escala, v * escala), u),
                                 Mathf.Lerp(Fbm(u * escala, (v - 1) * escala), Fbm((u - 1) * escala, (v - 1) * escala), u), v);
            float g = (n - 0.5f) * variacion + (Hash(x, y) - 0.5f) * variacion * 0.25f;
            t.SetPixel(x, y, new Color(c.r + g, c.g + g, c.b + g, 1f));
        }
        t.Apply();
        return Guardar(nombre, t);
    }

    // Ladrillo visto: hiladas de 6 x 2 ladrillos por textura (1 textura = 1.5 m).
    public static Texture2D Ladrillo(string nombre)
    {
        int tam = 512;
        Texture2D t = Nueva(tam, tam);
        int filas = 8, cols = 4;
        float altoL = tam / (float)filas, anchoL = tam / (float)cols, junta = 5f;
        for (int y = 0; y < tam; y++)
        for (int x = 0; x < tam; x++)
        {
            int fila = (int)(y / altoL);
            float desplaz = (fila % 2) * anchoL * 0.5f;
            float xx = (x + desplaz) % tam;
            int col = (int)(xx / anchoL);
            float lx = xx - col * anchoL, ly = y - fila * altoL;
            bool esJunta = lx < junta || ly < junta;
            float n = Fbm(x * 0.03f, y * 0.03f);
            Color c;
            if (esJunta)
            {
                float g = 0.62f + n * 0.12f;
                c = new Color(g, g * 0.97f, g * 0.92f);
            }
            else
            {
                float var = Hash(col + fila * 31, fila) * 0.18f - 0.09f;
                float detalle = (Hash(x, y) - 0.5f) * 0.06f + (n - 0.5f) * 0.18f;
                c = new Color(0.62f + var + detalle, 0.30f + var * 0.6f + detalle * 0.7f, 0.20f + var * 0.4f + detalle * 0.5f);
            }
            t.SetPixel(x, y, c);
        }
        t.Apply();
        return Guardar(nombre, t);
    }

    // Baldosas: n x n piezas por textura con junta.
    public static Texture2D Baldosa(string nombre, Color a, Color b, Color junta, int n, float moteado = 0.08f)
    {
        int tam = 512;
        Texture2D t = Nueva(tam, tam);
        float lado = tam / (float)n;
        for (int y = 0; y < tam; y++)
        for (int x = 0; x < tam; x++)
        {
            int cx = (int)(x / lado), cy = (int)(y / lado);
            float lx = x - cx * lado, ly = y - cy * lado;
            bool j = lx < 3 || ly < 3;
            Color c = ((cx + cy) % 2 == 0) ? a : b;
            float mot = (Hash(x, y) - 0.5f) * moteado + (Fbm(x * 0.05f, y * 0.05f) - 0.5f) * moteado;
            float tono = (Hash(cx, cy) - 0.5f) * 0.05f;
            c = new Color(c.r + mot + tono, c.g + mot + tono, c.b + mot + tono);
            t.SetPixel(x, y, j ? junta : c);
        }
        t.Apply();
        return Guardar(nombre, t);
    }

    public static Texture2D CieloRaso(string nombre)
    {
        int tam = 256;
        Texture2D t = Nueva(tam, tam);
        for (int y = 0; y < tam; y++)
        for (int x = 0; x < tam; x++)
        {
            bool perfil = (x % 128) < 3 || (y % 128) < 3;
            float g = perfil ? 0.78f : 0.93f + (Hash(x, y) - 0.5f) * 0.05f;
            t.SetPixel(x, y, new Color(g, g, g * 0.98f));
        }
        t.Apply();
        return Guardar(nombre, t);
    }

    public static Texture2D Cesped(string nombre)
    {
        int tam = 512;
        Texture2D t = Nueva(tam, tam);
        for (int y = 0; y < tam; y++)
        for (int x = 0; x < tam; x++)
        {
            float n = Fbm(x * 0.02f, y * 0.02f, 5);
            float h = Hash(x, y);
            Color c = new Color(0.30f + n * 0.14f + h * 0.05f, 0.50f + n * 0.20f + h * 0.08f, 0.17f + n * 0.07f);
            if (n < 0.38f) c = Color.Lerp(c, new Color(0.42f, 0.36f, 0.22f), 0.45f); // parches secos (Santa Cruz)
            t.SetPixel(x, y, c);
        }
        t.Apply();
        return Guardar(nombre, t);
    }

    public static Texture2D Adoquin(string nombre)
    {
        int tam = 512;
        Texture2D t = Nueva(tam, tam);
        int n = 8;
        float lado = tam / (float)n;
        for (int y = 0; y < tam; y++)
        for (int x = 0; x < tam; x++)
        {
            int fila = (int)(y / (lado * 0.5f));
            float des = (fila % 2) * lado * 0.5f;
            float xx = (x + des) % tam;
            int cx = (int)(xx / lado);
            float lx = xx - cx * lado, ly = y - fila * lado * 0.5f;
            bool j = lx < 3 || ly < 3;
            float v = Hash(cx, fila) * 0.12f;
            float n2 = (Fbm(x * 0.04f, y * 0.04f) - 0.5f) * 0.12f;
            Color c = new Color(0.58f + v + n2, 0.55f + v + n2, 0.52f + v + n2);
            t.SetPixel(x, y, j ? new Color(0.32f, 0.31f, 0.29f) : c);
        }
        t.Apply();
        return Guardar(nombre, t);
    }

    public static Texture2D Madera(string nombre, Color c)
    {
        int tam = 256;
        Texture2D t = Nueva(tam, tam);
        for (int y = 0; y < tam; y++)
        for (int x = 0; x < tam; x++)
        {
            float vetas = Mathf.Sin((x * 0.09f + Fbm(x * 0.01f, y * 0.04f) * 6f)) * 0.5f + 0.5f;
            float g = vetas * 0.12f - 0.06f + (Hash(x, y) - 0.5f) * 0.03f;
            t.SetPixel(x, y, new Color(c.r + g, c.g + g * 0.8f, c.b + g * 0.6f));
        }
        t.Apply();
        return Guardar(nombre, t);
    }

    // Humo: nubes en el alfa.
    public static Texture2D Humo(string nombre)
    {
        int tam = 256;
        Texture2D t = Nueva(tam, tam);
        for (int y = 0; y < tam; y++)
        for (int x = 0; x < tam; x++)
        {
            float u = x / (float)tam, v = y / (float)tam, e = 4f;
            float n = Mathf.Lerp(Mathf.Lerp(Fbm(u * e, v * e, 5), Fbm((u - 1) * e, v * e, 5), u),
                                 Mathf.Lerp(Fbm(u * e, (v - 1) * e, 5), Fbm((u - 1) * e, (v - 1) * e, 5), u), v);
            float g = 0.75f + n * 0.25f;
            t.SetPixel(x, y, new Color(g, g, g, Mathf.Clamp01(0.55f + (n - 0.5f) * 1.2f)));
        }
        t.Apply();
        return Guardar(nombre, t, false, true);
    }

    // --- Ícono de salida (ISO 7010 simplificado): persona corriendo hacia una puerta + flecha ---
    static float Segmento(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
        return (pa - ba * h).magnitude;
    }

    public static Texture2D IconoSalida(string nombre, bool haciaDerecha)
    {
        int w = 512, h = 192;
        Texture2D t = Nueva(w, h);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float px = haciaDerecha ? x : (w - 1 - x);
            Vector2 p = new Vector2(px, y);
            float v = 0f;

            // Puerta (marco) a la derecha de la figura.
            Rect puerta = new Rect(190, 30, 70, 135);
            bool enMarco = puerta.Contains(p) && !(new Rect(puerta.x + 10, puerta.y, puerta.width - 20, puerta.height - 10).Contains(p));
            if (enMarco) v = 1f;

            // Figura corriendo.
            float grosor = 11f;
            Vector2 cadera = new Vector2(120, 78), hombro = new Vector2(140, 128);
            float d = Segmento(p, cadera, hombro);
            d = Mathf.Min(d, Segmento(p, hombro, new Vector2(170, 112)));
            d = Mathf.Min(d, Segmento(p, new Vector2(170, 112), new Vector2(186, 130)));
            d = Mathf.Min(d, Segmento(p, hombro, new Vector2(112, 118)));
            d = Mathf.Min(d, Segmento(p, new Vector2(112, 118), new Vector2(98, 98)));
            d = Mathf.Min(d, Segmento(p, cadera, new Vector2(150, 52)));
            d = Mathf.Min(d, Segmento(p, new Vector2(150, 52), new Vector2(150, 24)));
            d = Mathf.Min(d, Segmento(p, cadera, new Vector2(98, 50)));
            d = Mathf.Min(d, Segmento(p, new Vector2(98, 50), new Vector2(72, 44)));
            if (d < grosor) v = 1f;
            if ((p - new Vector2(152, 156)).magnitude < 15f) v = 1f;

            // Flecha a la izquierda de la figura, apuntando hacia la puerta.
            float dFlecha = Segmento(p, new Vector2(18, 92), new Vector2(66, 92));
            if (dFlecha < 9f) v = 1f;
            if (px > 52 && px < 84 && Mathf.Abs(y - 92) < (84 - px) * 0.9f) v = 1f;

            t.SetPixel(x, y, new Color(v, v, v, 1f));
        }
        t.Apply();
        return Guardar(nombre, t, false, false, TextureWrapMode.Clamp);
    }
}
