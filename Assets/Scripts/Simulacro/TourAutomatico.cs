using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Recorrido de control de calidad: solo se activa al abrir el juego con  -tour -tourdir <carpeta>.
// Saca capturas del juego real (personas caminando, alarma, fuego, humo, evacuación) y cierra.
public class TourAutomatico : MonoBehaviour
{
    string carpeta;
    Camera cam;
    const float H = 3.6f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Iniciar()
    {
        string[] a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-tour");
        if (i < 0) return;
        var go = new GameObject("TourAutomatico");
        DontDestroyOnLoad(go);
        var t = go.AddComponent<TourAutomatico>();
        int d = Array.IndexOf(a, "-tourdir");
        t.carpeta = d >= 0 && d + 1 < a.Length ? a[d + 1] : Path.Combine(Application.persistentDataPath, "tour");
        Directory.CreateDirectory(t.carpeta);
    }

    IEnumerator Start()
    {
        cam = new GameObject("CamaraTour").AddComponent<Camera>();
        cam.depth = 50;
        cam.fieldOfView = 68f;
        cam.nearClipPlane = 0.05f;
        var data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        yield return new WaitForSeconds(1.5f);

        // Jugador a un rincón seguro del patio (fuera del punto de encuentro) para que no muera ni termine el juego.
        var j = FindFirstObjectByType<ControladorPrimeraPersona>();
        if (j != null)
        {
            var cc = j.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            j.transform.position = new Vector3(-10f, 0.1f, -33f);
            if (cc != null) cc.enabled = true;
        }
        yield return new WaitForSeconds(2f);

        yield return Foto("A1_pasillo_p2", new Vector3(40f, 2 * H + 1.6f, 8f), new Vector3(20f, 2 * H + 1.3f, 8f));
        yield return Foto("A2_aula_p2", new Vector3(30.2f, 2 * H + 1.7f, 13.2f), new Vector3(24f, 2 * H + 1.1f, 12f));
        yield return Foto("A3_recepcion", new Vector3(1.5f, 1.6f, 11f), new Vector3(6f, 0.9f, 2f));
        yield return Foto("A4_terraza", new Vector3(-2.5f, H + 1.7f, 14.5f), new Vector3(6f, H + 0.9f, 1f));
        yield return Foto("A5_ascensor_p2", new Vector3(13.5f, 2 * H + 1.65f, 8.8f), new Vector3(9.5f, 2 * H + 1.3f, 4.5f));
        yield return Foto("A6_escalera_oeste", new Vector3(12f, H + 1.7f, 8.6f), new Vector3(12f, H + 0.3f, 14f));
        yield return Foto("A7_exterior", new Vector3(-12f, 1.8f, -24f), new Vector3(12f, 7f, 8f));
        yield return PrimerPlanoPersona("A8_persona");

        GestorSimulacro g = GestorSimulacro.I;
        g?.IniciarFuego();
        yield return new WaitForSeconds(12f);
        yield return Foto("B1_fuego_lab", new Vector3(16.3f, H + 1.7f, 11.2f), new Vector3(22f, H + 0.6f, 14f));
        g?.IniciarEmergencia("tour");
        yield return new WaitForSeconds(6f);
        yield return Foto("B2_evacuacion_p2", new Vector3(40f, 2 * H + 1.6f, 8f), new Vector3(20f, 2 * H + 1.3f, 8f));
        yield return Foto("B3_escalera_este", new Vector3(44f, H + 1.7f, 9.2f), new Vector3(45.5f, H + 0.4f, 13f));
        yield return Foto("B4_recepcion_evac", new Vector3(1.5f, 1.6f, 11f), new Vector3(10f, 0.9f, 7f));
        yield return PrimerPlanoPersona("B5_persona_evac");
        Time.timeScale = 3f;
        yield return new WaitForSeconds(16f * 3f / 3f);   // ~ t=40 s del fuego
        Time.timeScale = 1f;
        yield return Foto("C1_fuego_pasillo2", new Vector3(26.2f, 2 * H + 1.5f, 8.6f), new Vector3(29.5f, 2 * H + 0.5f, 6.9f));
        yield return Foto("C2_fuego_pasillo1", new Vector3(28f, H + 1.6f, 8.2f), new Vector3(19f, H + 0.8f, 9f));
        yield return Foto("C3_salida_emergencia", new Vector3(57f, 1.7f, 3f), new Vector3(48f, 1.3f, 8f));
        yield return Foto("C4_patio", new Vector3(24f, 2.2f, -31f), new Vector3(24f, 0.8f, -18f));
        Time.timeScale = 4f;
        yield return new WaitForSeconds(60f);
        Time.timeScale = 1f;
        yield return Foto("D1_exterior_fuego", new Vector3(-12f, 1.8f, -24f), new Vector3(12f, 7f, 8f));
        yield return Foto("D2_pasillo1_grande", new Vector3(30f, H + 1.6f, 8.5f), new Vector3(15f, H + 1f, 8f));
        yield return Foto("D3_derrumbe", new Vector3(17f, 1.6f, 8f), new Vector3(10.8f, 0.8f, 8f));
        yield return Foto("D4_pasillo3_humo", new Vector3(36f, 3 * H + 1.6f, 8f), new Vector3(15f, 3 * H + 1.2f, 8f));
        yield return Foto("D5_frente_sur", new Vector3(24f, 1.8f, -30f), new Vector3(24f, 7f, 8f));
        Application.Quit();
    }

    IEnumerator PrimerPlanoPersona(string nombre)
    {
        Persona mejor = null;
        float d = float.MaxValue;
        foreach (Persona p in FindObjectsByType<Persona>(FindObjectsSortMode.None))
        {
            float dd = Vector3.Distance(p.transform.position, new Vector3(24f, 2 * H, 8f));
            if (dd < d) { d = dd; mejor = p; }
        }
        if (mejor == null) yield break;
        Vector3 c = mejor.transform.position + Vector3.up * 1.2f;
        Vector3 dir = mejor.transform.forward;
        yield return Foto(nombre, c + dir * 2.2f + Vector3.up * 0.25f + mejor.transform.right * 0.6f, c);
    }

    IEnumerator Foto(string nombre, Vector3 pos, Vector3 mira)
    {
        cam.transform.position = pos;
        cam.transform.rotation = Quaternion.LookRotation(mira - pos);
        for (int i = 0; i < 4; i++) yield return null;
        yield return new WaitForEndOfFrame();
        Texture2D t = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(carpeta, nombre + ".jpg"), t.EncodeToJPG(88));
        Destroy(t);
        yield return new WaitForSeconds(0.3f);
    }
}
