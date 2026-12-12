using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Construye la escena y guarda capturas del edificio desde varios puntos (para comparar con fotos reales).
// Uso por consola: Unity -batchmode -projectPath ... -executeMethod CapturasFICCT.ConstruirYCapturar
public static class CapturasFICCT
{
    static readonly (string nombre, Vector3 pos, Vector3 mirar)[] Vistas =
    {
        ("01_esquina_suroeste", new Vector3(-12f, 1.8f, -24f), new Vector3(12f, 7f, 8f)),
        ("02_frente_sur", new Vector3(24f, 1.8f, -30f), new Vector3(24f, 7f, 8f)),
        ("03_esquina_sureste", new Vector3(66f, 2.2f, -20f), new Vector3(30f, 7f, 8f)),
        ("04_ingreso", new Vector3(-12.5f, 1.7f, 0.5f), new Vector3(0f, 6.5f, 8f)),
        ("05_aula_interior", new Vector3(30.2f, 8.9f, 13.2f), new Vector3(24f, 8.4f, 12f)),
        ("06_pasillo", new Vector3(44f, 5.3f, 8f), new Vector3(10f, 5f, 8f)),
        ("07_ascensor_escalera", new Vector3(13.5f, 1.65f, 8.8f), new Vector3(9.5f, 1.4f, 4.5f)),
        ("08_punta_completa", new Vector3(-16f, 3.2f, 8f), new Vector3(0f, 4.5f, 8f)),
    };

    [MenuItem("FICCT/Construir y capturar")]
    public static void ConstruirYCapturar()
    {
        int codigo = 0;
        try
        {
            ConstructorFICCT.Construir();
            Capturar();
        }
        catch (System.Exception e)
        {
            Debug.LogError("[FICCT] Error en capturas: " + e);
            codigo = 1;
        }
        if (Application.isBatchMode) EditorApplication.Exit(codigo);
    }

    public static void Capturar()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/FICCT.unity");
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Capturas"));
        Directory.CreateDirectory(dir);

        var go = new GameObject("CamaraCaptura");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 60f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 600f;
        var datos = go.AddComponent<UniversalAdditionalCameraData>();
        datos.renderPostProcessing = true;
        datos.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

        // Las cámaras de la escena no deben pisar la captura.
        foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            if (c != cam) c.enabled = false;

        var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        cam.targetTexture = rt;
        // Calentamiento: los primeros cuadros salen con shaders a medio cargar.
        go.transform.position = Vistas[1].pos;
        go.transform.LookAt(Vistas[1].mirar);
        for (int i = 0; i < 3; i++) cam.Render();
        foreach (var v in Vistas)
        {
            go.transform.position = v.pos;
            go.transform.LookAt(v.mirar);
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(dir, v.nombre + ".png"), tex.EncodeToPNG());
            Debug.Log("[FICCT] Captura: " + v.nombre);
        }
        cam.targetTexture = null;
        Object.DestroyImmediate(go);
        Object.DestroyImmediate(rt);
        EditorSceneManager.OpenScene("Assets/Scenes/FICCT.unity");   // descarta la cámara temporal
    }
}
