using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Construye la escena completa del simulacro de incendio en la FICCT (UAGRM):
// edificio de 4 pisos (planta baja + 3), aulas, laboratorio, dos escaleras, salida principal,
// salida de emergencia, patio con punto de encuentro, mobiliario, iluminación normal y de emergencia,
// NavMesh, personas, fuegos, humo, misiones y HUD.
// Menú: FICCT > Construir escena.  Consola: -executeMethod ConstructorFICCT.ConstruirDesdeConsola
public static class ConstructorFICCT
{
    // ---------------- Medidas del edificio ----------------
    const float H = 3.6f;          // piso a piso
    const float LOSA = 0.25f;
    const int PISOS = 5;           // planta baja + 4 pisos (como el Módulo 236)
    const float X1 = 48f, Z1 = 16f;
    const float ZCs = 6f, ZCn = 10f;   // paredes del pasillo (sur / norte)
    const float PARED = 0.2f;
    const float PROF = 3.3f;          // cuánto vuelan los pisos altos sobre la entrada hueca (punta oeste)
    const float ALTO_PUERTA = 2.2f;
    const float ANCHO_PUERTA = 1.3f;

    static readonly float[] DivSur = { 0, 8, 11, 16, 24, 32, 40, 48 };   // 8..11 = pozo del ascensor
    static readonly float[] DivNorte = { 0, 9, 15, 24, 33, 42 };        // 9..15 = escalera oeste
    const float XESC = 9f;                                               // inicio de la caja de escalera oeste
    const float ASC0 = 8.1f, ASC1 = 10.9f, ASCZ0 = 3.3f, ASCZ1 = 5.9f;   // pozo del ascensor
    const string ESCENA = "Assets/Scenes/FICCT.unity";
    const string GEN = "Assets/Generado";

    // ---------------- Estado de construcción ----------------
    static Dictionary<string, Material> mats;
    static Dictionary<string, float> tileMat;
    static Dictionary<string, Mesh> mallas;
    static Mesh contenedorMallas;
    static Transform raiz, tEdificio, tMuebles, tPatio, tLuces, tSistemas, tPersonas;
    static List<Light> lucesNormales, lucesEmergencia, balizas;
    static List<Renderer> plafones, panelesBaliza;
    static Material matSenal;
    static Texture2D iconoDer, iconoIzq;
    static System.Random rnd;

    [MenuItem("FICCT/Construir escena")]
    public static void Construir()
    {
        rnd = new System.Random(236);
        mats = new Dictionary<string, Material>();
        tileMat = new Dictionary<string, float>();
        mallas = new Dictionary<string, Mesh>();
        lucesNormales = new List<Light>();
        lucesEmergencia = new List<Light>();
        balizas = new List<Light>();
        plafones = new List<Renderer>();
        panelesBaliza = new List<Renderer>();

        Directory.CreateDirectory(GEN + "/Materiales");
        Directory.CreateDirectory(GEN + "/Texturas");
        AssetDatabase.DeleteAsset(GEN + "/Mallas.asset");
        AssetDatabase.DeleteAsset(GEN + "/NavMesh_FICCT.asset");

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        contenedorMallas = new Mesh { name = "Mallas" };
        AssetDatabase.CreateAsset(contenedorMallas, GEN + "/Mallas.asset");

        CrearMateriales();

        raiz = new GameObject("FICCT").transform;
        tEdificio = Grupo("Edificio", raiz);
        tMuebles = Grupo("Mobiliario", raiz);
        tPatio = Grupo("Patio y entorno", raiz);
        tLuces = Grupo("Iluminacion", raiz);
        tSistemas = new GameObject("Sistemas del simulacro").transform;
        tPersonas = new GameObject("Personas").transform;

        Ambiente();
        Edificio();
        Interiores();
        Patio();
        Iluminacion();
        Senaletica();

        // NavMesh: se hornea con la geometría estática (antes de crear personas y objetos móviles).
        NavMeshSurface surf = HornearNavMesh();

        GestorSimulacro gestor = Sistemas();
        ControladorPrimeraPersona jugador = Jugador(gestor);
        ConstruirAscensor();
        Personas(gestor);

        surf.transform.SetAsLastSibling();
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), ESCENA);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ESCENA, true) };

        PlayerSettings.productName = "Simulacro de Incendio FICCT";
        PlayerSettings.companyName = "UAGRM FICCT";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.runInBackground = true;
        AssetDatabase.SaveAssets();
        Debug.Log("[FICCT] Escena construida: " + ESCENA);
    }

    public static void ConstruirDesdeConsola()
    {
        try
        {
            Construir();
            EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.LogError("[FICCT] Error construyendo: " + e);
            EditorApplication.Exit(1);
        }
    }

    // =====================================================================
    // Materiales
    // =====================================================================

    static Material Lit(string nombre, Color color, Texture2D tex = null, float tile = 1f, float suave = 0.3f, float metal = 0f)
    {
        Material m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = nombre };
        m.SetColor("_BaseColor", color);
        if (tex != null) m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Smoothness", suave);
        m.SetFloat("_Metallic", metal);
        AssetDatabase.CreateAsset(m, $"{GEN}/Materiales/{nombre}.mat");
        mats[nombre] = m;
        tileMat[nombre] = tile;
        return m;
    }

    static Material Emisivo(string nombre, Color color, Color emision)
    {
        Material m = Lit(nombre, color, null, 1f, 0.6f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emision);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        return m;
    }

    static void HacerTransparente(Material m, bool dobleCara)
    {
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetShaderPassEnabled("DepthOnly", false);
        m.SetShaderPassEnabled("ShadowCaster", false);
        if (dobleCara) m.SetFloat("_Cull", 0f);
    }

    static void CrearMateriales()
    {
        Texture2D ladrillo = TexturasProcedurales.Ladrillo("T_Ladrillo");
        Texture2D pintura = TexturasProcedurales.Ruido("T_Pintura", new Color(0.86f, 0.84f, 0.78f), 0.05f, 6f);
        Texture2D concreto = TexturasProcedurales.Ruido("T_Concreto", new Color(0.78f, 0.77f, 0.74f), 0.14f, 8f);
        Texture2D ceramica = TexturasProcedurales.Baldosa("T_Ceramica", new Color(0.80f, 0.76f, 0.68f), new Color(0.78f, 0.74f, 0.66f), new Color(0.55f, 0.53f, 0.5f), 4);
        Texture2D granito = TexturasProcedurales.Baldosa("T_Granito", new Color(0.55f, 0.56f, 0.58f), new Color(0.62f, 0.62f, 0.63f), new Color(0.35f, 0.35f, 0.36f), 2, 0.2f);
        Texture2D cielo = TexturasProcedurales.CieloRaso("T_CieloRaso");
        Texture2D cesped = TexturasProcedurales.Cesped("T_Cesped");
        Texture2D adoquin = TexturasProcedurales.Adoquin("T_Adoquin");
        Texture2D madera = TexturasProcedurales.Madera("T_Madera", new Color(0.55f, 0.38f, 0.22f));
        Texture2D maderaClara = TexturasProcedurales.Madera("T_MaderaClara", new Color(0.78f, 0.64f, 0.45f));
        Texture2D humo = TexturasProcedurales.Humo("T_Humo");
        Texture2D asfalto = TexturasProcedurales.Ruido("T_Asfalto", new Color(0.22f, 0.22f, 0.23f), 0.1f, 20f);
        iconoDer = TexturasProcedurales.IconoSalida("T_IconoSalida_Der", true);
        iconoIzq = TexturasProcedurales.IconoSalida("T_IconoSalida_Izq", false);

        Lit("Ladrillo", Color.white, ladrillo, 1.5f, 0.12f);
        Lit("Pintura", Color.white, pintura, 3f, 0.15f);
        Lit("PinturaVerde", new Color(0.35f, 0.55f, 0.45f), pintura, 3f, 0.25f);   // zócalo del pasillo
        Lit("Concreto", Color.white, concreto, 3f, 0.1f);
        Lit("ConcretoOscuro", new Color(0.55f, 0.55f, 0.55f), concreto, 3f, 0.1f);
        Lit("Ceramica", Color.white, ceramica, 1.6f, 0.55f);
        Lit("Granito", Color.white, granito, 1.2f, 0.7f);
        Lit("CieloRaso", Color.white, cielo, 1.2f, 0.05f);
        Lit("Cesped", Color.white, cesped, 6f, 0.05f);
        Lit("Adoquin", Color.white, adoquin, 3f, 0.15f);
        Lit("Asfalto", Color.white, asfalto, 6f, 0.2f);
        Lit("Madera", Color.white, madera, 1f, 0.35f);
        Lit("MaderaClara", Color.white, maderaClara, 1f, 0.4f);
        Lit("Metal", new Color(0.55f, 0.57f, 0.6f), null, 1f, 0.6f, 0.8f);
        Lit("MetalOscuro", new Color(0.12f, 0.12f, 0.13f), null, 1f, 0.5f, 0.6f);
        Lit("Aluminio", new Color(0.75f, 0.76f, 0.78f), null, 1f, 0.7f, 0.9f);
        Lit("Pizarra", new Color(0.96f, 0.97f, 0.97f), null, 1f, 0.85f);
        Lit("PlasticoNegro", new Color(0.06f, 0.06f, 0.07f), null, 1f, 0.55f);
        Lit("PlasticoAzul", new Color(0.10f, 0.25f, 0.55f), null, 1f, 0.4f);
        Lit("Puerta", new Color(0.45f, 0.30f, 0.18f), madera, 1f, 0.45f);
        Lit("PuertaCortafuego", new Color(0.75f, 0.14f, 0.1f), null, 1f, 0.5f, 0.3f);
        Lit("RojoExtintor", new Color(0.8f, 0.05f, 0.04f), null, 1f, 0.7f, 0.2f);
        Lit("Tronco", new Color(0.45f, 0.42f, 0.33f), concreto, 2f, 0.1f);
        Lit("Hojas", new Color(0.20f, 0.42f, 0.16f), null, 1f, 0.1f);
        Lit("Hojas2", new Color(0.13f, 0.32f, 0.12f), null, 1f, 0.1f);
        Lit("Hojas3", new Color(0.32f, 0.50f, 0.20f), null, 1f, 0.1f);
        Lit("FloresToborochi", new Color(0.93f, 0.45f, 0.70f), null, 1f, 0.1f);
        Lit("Tierra", new Color(0.42f, 0.30f, 0.2f), concreto, 2f, 0.05f);
        Lit("Escombro", new Color(0.6f, 0.58f, 0.55f), concreto, 1f, 0.05f);
        Lit("BanderaRojo", new Color(0.8f, 0.08f, 0.08f), null, 1f, 0.3f);
        Lit("BanderaAmarillo", new Color(0.98f, 0.82f, 0.05f), null, 1f, 0.3f);
        Lit("BanderaVerde", new Color(0.0f, 0.5f, 0.2f), null, 1f, 0.3f);
        Lit("VerdeEncuentro", new Color(0.1f, 0.65f, 0.3f), null, 1f, 0.3f);
        Lit("Blanco", new Color(0.95f, 0.95f, 0.93f), null, 1f, 0.3f);
        Lit("AzulUAGRM", new Color(0.05f, 0.18f, 0.45f), null, 1f, 0.35f);
        Lit("Corcho", new Color(0.62f, 0.45f, 0.28f), null, 1f, 0.1f);
        Lit("Tapiz", new Color(0.18f, 0.22f, 0.32f), null, 1f, 0.1f);
        // Fachada del Módulo 236 (según fotos): revoque blanco, marco rosado y celosías grises.
        Texture2D revoque = TexturasProcedurales.Ruido("T_Revoque", new Color(0.97f, 0.97f, 0.95f), 0.035f, 5f);
        Lit("Revoque", Color.white, revoque, 2f, 0.12f);
        Lit("RosaFICCT", new Color(0.50f, 0.51f, 0.53f), revoque, 2f, 0.2f);   // marco gris del módulo
        Lit("Celosia", new Color(0.70f, 0.70f, 0.68f), concreto, 2f, 0.1f);
        Lit("Grafito", new Color(0.24f, 0.25f, 0.27f), concreto, 2f, 0.15f);
        Lit("Calamina", new Color(0.52f, 0.26f, 0.17f), concreto, 1f, 0.35f, 0.35f);
        Lit("AireExterior", new Color(0.88f, 0.88f, 0.86f), null, 1f, 0.35f, 0.2f);

        Material vidrio = Lit("Vidrio", new Color(0.55f, 0.68f, 0.75f, 0.28f), null, 1f, 0.95f, 0.1f);
        HacerTransparente(vidrio, true);

        Material capa = Lit("CapaHumo", new Color(0.16f, 0.15f, 0.14f, 0.92f), humo, 1f, 0f);
        capa.shader = Shader.Find("Universal Render Pipeline/Unlit");
        capa.SetColor("_BaseColor", new Color(0.16f, 0.15f, 0.14f, 0.92f));
        capa.SetTexture("_BaseMap", humo);
        capa.SetTextureScale("_BaseMap", new Vector2(10f, 3f));
        HacerTransparente(capa, true);

        Emisivo("Plafon", Color.white, Color.white * 2.2f);
        Emisivo("Baliza", new Color(0.5f, 0.05f, 0.05f), new Color(0.3f, 0.02f, 0.01f));
        Emisivo("LuzEmergencia", Color.white, Color.white * 1.2f);
        Emisivo("Pantalla", new Color(0.02f, 0.03f, 0.05f), new Color(0.15f, 0.35f, 0.75f) * 1.4f);
        Emisivo("Farol", Color.white, new Color(1f, 0.85f, 0.6f) * 3f);
        Emisivo("Antena", new Color(0.6f, 0.05f, 0.05f), new Color(1f, 0.05f, 0.02f) * 3f);
        Emisivo("VentanaVecina", new Color(0.2f, 0.2f, 0.22f), new Color(1f, 0.85f, 0.55f) * 0.8f);

        // Personas
        Color[] pieles = { new Color(0.80f, 0.62f, 0.48f), new Color(0.66f, 0.47f, 0.34f), new Color(0.55f, 0.38f, 0.27f), new Color(0.88f, 0.72f, 0.58f) };
        Color[] remeras = { new Color(0.85f, 0.15f, 0.15f), new Color(0.15f, 0.35f, 0.75f), new Color(0.95f, 0.95f, 0.92f), new Color(0.1f, 0.1f, 0.12f),
                            new Color(0.2f, 0.55f, 0.3f), new Color(0.95f, 0.75f, 0.1f), new Color(0.5f, 0.25f, 0.6f), new Color(0.95f, 0.5f, 0.15f),
                            new Color(0.4f, 0.65f, 0.85f), new Color(0.55f, 0.55f, 0.58f) };
        Color[] pantalones = { new Color(0.12f, 0.18f, 0.32f), new Color(0.08f, 0.08f, 0.09f), new Color(0.55f, 0.48f, 0.35f), new Color(0.28f, 0.35f, 0.5f) };
        Color[] pelos = { new Color(0.05f, 0.04f, 0.03f), new Color(0.22f, 0.13f, 0.07f), new Color(0.12f, 0.08f, 0.05f), new Color(0.45f, 0.3f, 0.15f) };
        for (int i = 0; i < pieles.Length; i++) Lit("Piel" + i, pieles[i], null, 1f, 0.35f);
        for (int i = 0; i < remeras.Length; i++) Lit("Remera" + i, remeras[i], null, 1f, 0.15f);
        for (int i = 0; i < pantalones.Length; i++) Lit("Pantalon" + i, pantalones[i], null, 1f, 0.15f);
        for (int i = 0; i < pelos.Length; i++) Lit("Pelo" + i, pelos[i], null, 1f, 0.3f);
        Lit("Zapato", new Color(0.1f, 0.09f, 0.08f), null, 1f, 0.4f);
        Lit("Mochila", new Color(0.18f, 0.2f, 0.25f), null, 1f, 0.2f);
        Lit("ChalecoDocente", new Color(0.25f, 0.25f, 0.3f), null, 1f, 0.2f);

        // Señal de salida: material del Shader Graph.
        Shader sg = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/SG_SenalSalida.shadergraph");
        if (sg == null)
        {
            Debug.LogError("[FICCT] No se encontró SG_SenalSalida.shadergraph; se usa Unlit.");
            sg = Shader.Find("Universal Render Pipeline/Unlit");
        }
        matSenal = new Material(sg) { name = "M_SenalSalida" };
        AssetDatabase.CreateAsset(matSenal, $"{GEN}/Materiales/M_SenalSalida.mat");
        Material matSenalIzq = new Material(matSenal) { name = "M_SenalSalida_Izq" };
        matSenal.SetTexture("_Icono", iconoDer);
        matSenalIzq.SetTexture("_Icono", iconoIzq);
        AssetDatabase.CreateAsset(matSenalIzq, $"{GEN}/Materiales/M_SenalSalida_Izq.mat");
        mats["SenalDer"] = matSenal;
        mats["SenalIzq"] = matSenalIzq;

        // Cielo
        Material sky = new Material(Shader.Find("Skybox/Procedural")) { name = "Cielo_Atardecer" };
        sky.SetFloat("_SunDisk", 2f);
        sky.SetFloat("_SunSize", 0.05f);
        sky.SetFloat("_SunSizeConvergence", 6f);
        sky.SetFloat("_AtmosphereThickness", 1.0f);
        sky.SetColor("_SkyTint", new Color(0.5f, 0.55f, 0.68f));
        sky.SetColor("_GroundColor", new Color(0.18f, 0.17f, 0.17f));
        sky.SetFloat("_Exposure", 1.15f);
        AssetDatabase.CreateAsset(sky, $"{GEN}/Materiales/Cielo_Atardecer.mat");
        mats["Cielo"] = sky;
    }

    static Material M(string n) => mats[n];

    // =====================================================================
    // Geometría básica: cajas con UV en metros (la textura no se estira)
    // =====================================================================

    static Transform Grupo(string nombre, Transform padre)
    {
        Transform t = new GameObject(nombre).transform;
        t.SetParent(padre, false);
        return t;
    }

    static Mesh MallaCaja(Vector3 s, float tile)
    {
        string clave = $"{s.x:F3}_{s.y:F3}_{s.z:F3}_{tile:F2}";
        if (mallas.TryGetValue(clave, out Mesh m)) return m;

        Vector3 h = s * 0.5f;
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var tri = new List<int>();
        void Cara(Vector3 normal, Vector3 u, Vector3 w, float lu, float lw)
        {
            int b = v.Count;
            Vector3 c = Vector3.Scale(normal, h);
            Vector3 hu = u * (lu * 0.5f), hw = w * (lw * 0.5f);
            v.Add(c - hu - hw); v.Add(c + hu - hw); v.Add(c + hu + hw); v.Add(c - hu + hw);
            for (int i = 0; i < 4; i++) n.Add(normal);
            float su = lu / tile, sw = lw / tile;
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(su, 0)); uv.Add(new Vector2(su, sw)); uv.Add(new Vector2(0, sw));
            // orden de triángulos según orientación
            if (Vector3.Dot(Vector3.Cross(u, w), normal) > 0)
            {
                tri.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }
            else
            {
                tri.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
        }
        Cara(Vector3.right, Vector3.forward, Vector3.up, s.z, s.y);
        Cara(Vector3.left, Vector3.back, Vector3.up, s.z, s.y);
        Cara(Vector3.up, Vector3.right, Vector3.forward, s.x, s.z);
        Cara(Vector3.down, Vector3.right, Vector3.back, s.x, s.z);
        Cara(Vector3.forward, Vector3.left, Vector3.up, s.x, s.y);
        Cara(Vector3.back, Vector3.right, Vector3.up, s.x, s.y);

        m = new Mesh { name = "Caja_" + clave };
        m.SetVertices(v);
        m.SetNormals(n);
        m.SetUVs(0, uv);
        m.SetTriangles(tri, 0);
        m.RecalculateTangents();
        m.RecalculateBounds();
        AssetDatabase.AddObjectToAsset(m, contenedorMallas);
        mallas[clave] = m;
        return m;
    }

    static GameObject Caja(string nombre, Transform padre, Vector3 centro, Vector3 tam, string mat, bool colision = true, bool estatico = true)
    {
        GameObject g = new GameObject(nombre);
        g.transform.SetParent(padre, false);
        g.transform.position = centro;
        float tile = tileMat.TryGetValue(mat, out float t) ? t : 1f;
        g.AddComponent<MeshFilter>().sharedMesh = MallaCaja(tam, tile);
        MeshRenderer r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = M(mat);
        if (colision) g.AddComponent<BoxCollider>().size = tam;
        if (estatico) GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic);
        return g;
    }

    // Caja definida por esquinas mín/máx.
    static GameObject CajaMM(string nombre, Transform padre, Vector3 a, Vector3 b, string mat, bool colision = true)
    {
        Vector3 min = Vector3.Min(a, b), max = Vector3.Max(a, b);
        return Caja(nombre, padre, (min + max) * 0.5f, max - min, mat, colision);
    }

    static GameObject Primitiva(PrimitiveType tipo, string nombre, Transform padre, Vector3 posLocal, Vector3 escala, string mat, Quaternion? rot = null)
    {
        GameObject g = GameObject.CreatePrimitive(tipo);
        g.name = nombre;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(padre, false);
        g.transform.localPosition = posLocal;
        g.transform.localRotation = rot ?? Quaternion.identity;
        g.transform.localScale = escala;
        g.GetComponent<Renderer>().sharedMaterial = M(mat);
        return g;
    }

    struct Hueco
    {
        public float a, b, y0, y1;     // a..b a lo largo del muro; y0..y1 relativo a la base del muro
        public bool vidrio;
        public Hueco(float a, float b, float y0, float y1, bool vidrio = false) { this.a = a; this.b = b; this.y0 = y0; this.y1 = y1; this.vidrio = vidrio; }
    }

    // Muro a lo largo de X (en z fijo) con huecos (puertas/ventanas).
    static void MuroX(Transform padre, string nombre, float z, float x0, float x1, float yBase, float alto, float espesor, string mat, List<Hueco> huecos = null)
    {
        Muro(padre, nombre, true, z, x0, x1, yBase, alto, espesor, mat, huecos);
    }

    static void MuroZ(Transform padre, string nombre, float x, float z0, float z1, float yBase, float alto, float espesor, string mat, List<Hueco> huecos = null)
    {
        Muro(padre, nombre, false, x, z0, z1, yBase, alto, espesor, mat, huecos);
    }

    static void Muro(Transform padre, string nombre, bool alongX, float fijo, float s0, float s1, float yBase, float alto, float espesor, string mat, List<Hueco> huecos)
    {
        huecos = huecos ?? new List<Hueco>();
        huecos.Sort((p, q) => p.a.CompareTo(q.a));
        float cursor = s0;
        void Pieza(float a, float b, float y0, float y1, string m, bool col = true)
        {
            if (b - a < 0.01f || y1 - y0 < 0.01f) return;
            Vector3 c, t;
            if (alongX)
            {
                c = new Vector3((a + b) * 0.5f, yBase + (y0 + y1) * 0.5f, fijo);
                t = new Vector3(b - a, y1 - y0, espesor);
            }
            else
            {
                c = new Vector3(fijo, yBase + (y0 + y1) * 0.5f, (a + b) * 0.5f);
                t = new Vector3(espesor, y1 - y0, b - a);
            }
            Caja(nombre, padre, c, t, m, col);
        }
        foreach (Hueco hu in huecos)
        {
            Pieza(cursor, hu.a, 0, alto, mat);
            Pieza(hu.a, hu.b, 0, hu.y0, mat);
            Pieza(hu.a, hu.b, hu.y1, alto, mat);
            if (hu.vidrio)
            {
                // Vidrio con parantes cada ~1.5 m
                float ancho = hu.b - hu.a;
                int paños = Mathf.Max(1, Mathf.RoundToInt(ancho / 1.5f));
                for (int i = 0; i <= paños; i++)
                {
                    float p = hu.a + ancho * i / paños;
                    float pa = Mathf.Clamp(p - 0.03f, hu.a, hu.b), pb = Mathf.Clamp(p + 0.03f, hu.a, hu.b);
                    Pieza(pa, pb, hu.y0, hu.y1, "Aluminio", false);
                }
                Pieza(hu.a, hu.b, hu.y0 - 0.04f, hu.y0, "Aluminio", false);
                Vector3 c, t;
                if (alongX)
                {
                    c = new Vector3((hu.a + hu.b) * 0.5f, yBase + (hu.y0 + hu.y1) * 0.5f, fijo);
                    t = new Vector3(hu.b - hu.a, hu.y1 - hu.y0, 0.03f);
                }
                else
                {
                    c = new Vector3(fijo, yBase + (hu.y0 + hu.y1) * 0.5f, (hu.a + hu.b) * 0.5f);
                    t = new Vector3(0.03f, hu.y1 - hu.y0, hu.b - hu.a);
                }
                GameObject v = Caja("Vidrio", padre, c, t, "Vidrio", true);
                v.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            cursor = hu.b;
        }
        Pieza(cursor, s1, 0, alto, mat);
    }

    // =====================================================================
    // Ambiente: cielo, sol de atardecer, posproceso
    // =====================================================================

    static void Ambiente()
    {
        RenderSettings.skybox = M("Cielo");
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.52f, 0.58f, 0.70f);
        RenderSettings.ambientEquatorColor = new Color(0.46f, 0.43f, 0.40f);
        RenderSettings.ambientGroundColor = new Color(0.20f, 0.18f, 0.15f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.0025f;
        RenderSettings.fogColor = new Color(0.62f, 0.62f, 0.64f);

        Light sol = new GameObject("Sol de la tarde").AddComponent<Light>();
        sol.transform.SetParent(tLuces, false);
        sol.type = LightType.Directional;
        sol.color = new Color(1f, 0.86f, 0.70f);
        sol.intensity = 1.9f;
        sol.shadows = LightShadows.Soft;
        sol.shadowStrength = 0.85f;
        sol.transform.rotation = Quaternion.Euler(34f, -38f, 0f);
        RenderSettings.sun = sol;

        // Posproceso
        VolumeProfile perfil = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(perfil, GEN + "/Posproceso_FICCT.asset");
        Bloom bloom = perfil.Add<Bloom>(true);
        bloom.threshold.value = 1.0f;
        bloom.intensity.value = 0.9f;
        bloom.scatter.value = 0.65f;
        Tonemapping tone = perfil.Add<Tonemapping>(true);
        tone.mode.value = TonemappingMode.ACES;
        ColorAdjustments ca = perfil.Add<ColorAdjustments>(true);
        ca.postExposure.value = 0.2f;
        ca.contrast.value = 12f;
        ca.saturation.value = 8f;
        ca.colorFilter.value = Color.white;
        Vignette vig = perfil.Add<Vignette>(true);
        vig.intensity.value = 0.3f;
        vig.smoothness.value = 0.45f;
        FilmGrain grano = perfil.Add<FilmGrain>(true);
        grano.intensity.value = 0.12f;
        foreach (VolumeComponent c in perfil.components) AssetDatabase.AddObjectToAsset(c, perfil);
        EditorUtility.SetDirty(perfil);

        Volume vol = new GameObject("Posproceso").AddComponent<Volume>();
        vol.transform.SetParent(tLuces, false);
        vol.isGlobal = true;
        vol.sharedProfile = perfil;
    }

    // =====================================================================
    // Edificio
    // =====================================================================

    static float Y(int k) => k * H;

    static void Edificio()
    {
        Transform t = tEdificio;

        // Losas (piso) y cielo raso.
        for (int k = 0; k <= PISOS; k++)
        {
            Transform tp = Grupo(k == PISOS ? "Azotea" : $"Piso {k}", t);
            string piso = k == 0 ? "Granito" : "Ceramica";
            if (k == 0)
            {
                CajaMM("Losa", tp, new Vector3(0, -0.3f, 0), new Vector3(X1, 0, Z1), piso);
            }
            else if (k < PISOS)
            {
                CajaMM("Losa", tp, new Vector3(0, Y(k) - LOSA, 0), new Vector3(ASC0, Y(k), 10.8f), piso);
                CajaMM("Losa", tp, new Vector3(ASC1, Y(k) - LOSA, 0), new Vector3(X1, Y(k), 10.8f), piso);
                CajaMM("Losa", tp, new Vector3(ASC0, Y(k) - LOSA, 0), new Vector3(ASC1, Y(k), ASCZ0), piso);
                CajaMM("Losa", tp, new Vector3(ASC0, Y(k) - LOSA, ASCZ1), new Vector3(ASC1, Y(k), 10.8f), piso);
                CajaMM("Losa", tp, new Vector3(0, Y(k) - LOSA, 10.8f), new Vector3(XESC, Y(k), Z1), piso);
                CajaMM("Losa", tp, new Vector3(XESC + 6f, Y(k) - LOSA, 10.8f), new Vector3(42, Y(k), Z1), piso);
                // Franja de descanso entre escaleras (z 10..10.8) ya incluida en la primera losa.
            }
            else
            {
                CajaMM("Losa techo", tp, new Vector3(0, Y(k) - LOSA, 0), new Vector3(X1, Y(k), Z1), "Concreto");
            }
            if (k > 0)
            {
                // Cielo raso bajo la losa
                CajaMM("CieloRaso", tp, new Vector3(0.1f, Y(k) - LOSA - 0.02f, 0.1f), new Vector3(ASC0, Y(k) - LOSA, k < PISOS ? 10.8f : Z1 - 0.1f), "CieloRaso", false);
                CajaMM("CieloRaso", tp, new Vector3(ASC1, Y(k) - LOSA - 0.02f, 0.1f), new Vector3(X1 - 0.1f, Y(k) - LOSA, k < PISOS ? 10.8f : Z1 - 0.1f), "CieloRaso", false);
                CajaMM("CieloRaso", tp, new Vector3(ASC0, Y(k) - LOSA - 0.02f, 0.1f), new Vector3(ASC1, Y(k) - LOSA, ASCZ0), "CieloRaso", false);
                CajaMM("CieloRaso", tp, new Vector3(ASC0, Y(k) - LOSA - 0.02f, ASCZ1), new Vector3(ASC1, Y(k) - LOSA, 10.8f), "CieloRaso", false);
                if (k < PISOS)
                {
                    CajaMM("CieloRaso", tp, new Vector3(0.1f, Y(k) - LOSA - 0.02f, 10.8f), new Vector3(XESC, Y(k) - LOSA, Z1 - 0.1f), "CieloRaso", false);
                    CajaMM("CieloRaso", tp, new Vector3(XESC + 6f, Y(k) - LOSA - 0.02f, 10.8f), new Vector3(42, Y(k) - LOSA, Z1 - 0.1f), "CieloRaso", false);
                }
                // Banda de hormigón en fachada (marca cada losa)
                float yb0 = Y(k) - 0.42f, yb1 = k == 1 ? Y(k) - 0.01f : Y(k) + 0.08f;   // en P1 queda al ras de la terraza
                CajaMM("Banda", tp, new Vector3(-0.35f, yb0, -0.35f), new Vector3(X1 + 0.35f, yb1, -0.05f), "Revoque");
                CajaMM("Banda", tp, new Vector3(-0.35f, yb0, Z1 + 0.05f), new Vector3(X1 + 0.35f, yb1, Z1 + 0.35f), "Revoque");
                CajaMM("Banda", tp, new Vector3(-0.35f, yb0, -0.05f), new Vector3(-0.05f, yb1, Z1 + 0.05f), "Revoque");
                CajaMM("Banda", tp, new Vector3(X1 + 0.05f, yb0, -0.05f), new Vector3(X1 + 0.35f, yb1, Z1 + 0.05f), "Revoque");
            }
        }

        for (int k = 0; k < PISOS; k++)
        {
            Transform tp = t.Find($"Piso {k}");
            float y = Y(k), alto = H - LOSA;
            ParedesExteriores(tp, k, y, alto);
            ParedesInteriores(tp, k, y, alto);
            Escalera(tp, XESC, k);
            Escalera(tp, 42f, k);
        }

        Azotea();
        Fachada();
    }

    static void ParedesExteriores(Transform tp, int k, float y, float alto)
    {
        // Sur (fachada principal, hacia el patio)
        var sur = new List<Hueco>();
        for (int i = 0; i < DivSur.Length - 1; i++)
        {
            float a = DivSur[i], b = DivSur[i + 1];
            if (k == 0) continue;                       // planta baja: pared lisa, sin ventanas (detrás del pasillo de pilares)
            if (k == 1 && a < 8f) continue;             // tramo hueco de la esquina
            if (a == 8f) continue;                      // pozo del ascensor: pared ciega
            // Una ventana por módulo, como en el Módulo 236 (grilla de aletas cada módulo).
            foreach (float c in CentrosModulo(a, b)) sur.Add(new Hueco(c - 0.68f, c + 0.68f, 0.95f, 2.75f, true));
        }
        if (k <= 1) sur.Add(new Hueco(-0.3f, 7.9f, 0f, alto));   // esquina hueca: solo pilares
        MuroX(tp, "Fachada sur", -0.1f, -0.2f, X1 + 0.2f, y, alto, 0.2f, "Pintura", Clonar(sur));
        MuroX(tp, "Revoque sur", -0.25f, -0.3f, X1 + 0.3f, y, alto, 0.1f, "Revoque", Clonar(sur, false));

        // Norte
        var norte = new List<Hueco>();
        norte.Add(new Hueco(XESC + 1.2f, XESC + 4.8f, 1.6f, 3.0f, true));   // escalera oeste
        if (k <= 1) norte.Add(new Hueco(-0.3f, XESC - 0.1f, 0f, alto));    // la esquina norte también es hueca
        for (int i = 0; i < DivNorte.Length - 1; i++)
        {
            if (DivNorte[i] == XESC) continue;
            if (k <= 1 && DivNorte[i] == 0f) continue;
            foreach (float c in CentrosModulo(DivNorte[i], DivNorte[i + 1])) norte.Add(new Hueco(c - 0.68f, c + 0.68f, 0.95f, 2.75f, true));
        }
        norte.Add(new Hueco(43.2f, 46.8f, 1.6f, 3.0f, true)); // escalera este
        MuroX(tp, "Fachada norte", Z1 + 0.1f, -0.2f, X1 + 0.2f, y, alto, 0.2f, "Pintura", Clonar(norte));
        MuroX(tp, "Revoque norte", Z1 + 0.25f, -0.3f, X1 + 0.3f, y, alto, 0.1f, "Revoque", Clonar(norte, false));

        // Oeste: ventana corrida al final del pasillo
        var oeste = new List<Hueco>();
        if (k <= 1)
        {
            // Frente vidriado ancho (planta baja: ingreso; 1er piso: detrás de la terraza)
            // Punta hueca de lado a lado: en PB la recepción/ingreso, en P1 la terraza.
            oeste.Add(new Hueco(-0.1f, Z1 + 0.1f, 0f, alto));
        }
        // pisos 2+: la punta queda tapada por el volumen que vuela, sin ventana
        MuroZ(tp, "Fachada oeste", -0.1f, 0f, Z1, y, alto, 0.2f, "Pintura", Clonar(oeste));
        MuroZ(tp, "Revoque oeste", -0.25f, 0f, Z1, y, alto, 0.1f, "Revoque", Clonar(oeste, false));

        // Este: en planta baja, la SALIDA DE EMERGENCIA al final del pasillo
        var este = new List<Hueco>();
        if (k == 0) este.Add(new Hueco(6.8f, 9.2f, 0f, 2.5f));
        else este.Add(new Hueco(6.6f, 9.4f, 0.9f, 2.8f, true));
        MuroZ(tp, "Fachada este", X1 + 0.1f, 0f, Z1, y, alto, 0.2f, "Pintura", Clonar(este));
        MuroZ(tp, "Revoque este", X1 + 0.25f, 0f, Z1, y, alto, 0.1f, "Revoque", Clonar(este, false));
    }

    // Centros de las ventanas de un tramo de fachada: módulos de ~2 m.
    static List<float> CentrosModulo(float a, float b)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt((b - a) / 2f));
        float paso = (b - a) / n;
        var r = new List<float>();
        for (int i = 0; i < n; i++) r.Add(a + paso * (i + 0.5f));
        return r;
    }

    // Límites entre módulos (donde van las aletas verticales).
    static List<float> LimitesModulo(float[] div)
    {
        var r = new List<float>();
        for (int i = 0; i < div.Length - 1; i++)
        {
            float a = div[i], b = div[i + 1];
            int n = Mathf.Max(1, Mathf.RoundToInt((b - a) / 2f));
            for (int j = 0; j < n; j++) r.Add(a + (b - a) / n * j);
        }
        r.Add(div[div.Length - 1]);
        return r;
    }

    static List<Hueco> Clonar(List<Hueco> h, bool conVidrio = true)
    {
        var r = new List<Hueco>();
        foreach (var x in h) r.Add(new Hueco(x.a, x.b, x.y0, x.y1, conVidrio && x.vidrio));
        return r;
    }

    static void ParedesInteriores(Transform tp, int k, float y, float alto)
    {
        // Pared sur del pasillo (z = 6): puertas de las aulas del lado sur
        var hs = new List<Hueco>();
        for (int i = 0; i < DivSur.Length - 1; i++)
        {
            float a = DivSur[i], b = DivSur[i + 1];
            if (k == 0 && a >= 16 && b <= 32) continue;
            if (a == 8f) { hs.Add(new Hueco(8.7f, 10.3f, 0, 2.35f)); continue; }   // puerta del ascensor
            hs.Add(new Hueco(b - 2.4f, b - 2.4f + ANCHO_PUERTA, 0, ALTO_PUERTA));
        }
        if (k == 0)
        {
            // Hall abierto al pasillo
            MuroX(tp, "Pared pasillo sur", ZCs, 8f, 16f, y, alto, PARED, "Pintura", Filtrar(hs, 8f, 16f));
            MuroX(tp, "Pared pasillo sur", ZCs, 32f, X1 - 0.1f, y, alto, PARED, "Pintura", Filtrar(hs, 32f, X1));
            Caja("Columna", tp, new Vector3(24f, y + alto * 0.5f, ZCs), new Vector3(0.45f, alto, 0.45f), "Concreto");
        }
        else
        {
            float xs0 = k == 1 ? 8f : 0.1f;   // en P1 la terraza se une al pasillo
            MuroX(tp, "Pared pasillo sur", ZCs, xs0, X1 - 0.1f, y, alto, PARED, "Pintura", Filtrar(hs, xs0, X1));
        }
        Zocalo(tp, ZCs + 0.11f, y, k == 0 ? new[] { (8f, 16f), (32f, X1 - 0.1f) } : (k == 1 ? new[] { (8f, X1 - 0.1f) } : new[] { (0.1f, X1 - 0.1f) }), hs, true);

        // Pared norte del pasillo (z = 10): puertas de aulas norte + accesos a escaleras
        var hn = new List<Hueco>
        {
            new Hueco(XESC + 0.6f, XESC + 5.4f, 0, 2.6f),
            new Hueco(42.6f, 47.4f, 0, 2.6f)
        };
        for (int i = 0; i < DivNorte.Length - 1; i++)
        {
            float a = DivNorte[i];
            if (a == XESC) continue;
            if (k <= 1 && a == 0f) continue;
            hn.Add(new Hueco(a + 1.0f, a + 1.0f + ANCHO_PUERTA, 0, ALTO_PUERTA));
        }
        float xn0 = k <= 1 ? XESC : 0.1f;
        MuroX(tp, "Pared pasillo norte", ZCn, xn0, X1 - 0.1f, y, alto, PARED, "Pintura", Filtrar(hn, xn0, X1));
        Zocalo(tp, ZCn - 0.11f, y, new[] { (xn0, X1 - 0.1f) }, hn, false);

        // Divisiones entre aulas del sur
        for (int i = 1; i < DivSur.Length - 1; i++)
        {
            float x = DivSur[i];
            if (k == 0 && x == 24f) continue;
            MuroZ(tp, "Division", x, 0.1f, ZCs - 0.1f, y, alto, PARED, "Pintura");
        }
        // Divisiones del norte (incluye paredes de las cajas de escalera en x=6 y x=42)
        foreach (float x in DivNorte) if (x > 0f) MuroZ(tp, "Division", x, ZCn + 0.1f, Z1 - 0.1f, y, alto, PARED, "Pintura");

        // Marcos de puertas
        foreach (Hueco h in hs)
        {
            if (k <= 1 && h.b <= 8.01f) continue;          // sin pared en la esquina hueca
            if (h.a > 8.6f && h.b < 10.4f) continue;       // la puerta del ascensor tiene su propio marco
            Marco(tp, true, ZCs, h.a, h.b, y);
        }
        foreach (Hueco h in hn) if (h.b - h.a < 2f) Marco(tp, true, ZCn, h.a, h.b, y);
    }

    static List<Hueco> Filtrar(List<Hueco> h, float a, float b)
    {
        var r = new List<Hueco>();
        foreach (var x in h) if (x.a >= a && x.b <= b) r.Add(x);
        return r;
    }

    // Zócalo verde de 1.1 m en el pasillo (detalle típico de pasillos universitarios).
    static void Zocalo(Transform tp, float z, float y, (float, float)[] tramos, List<Hueco> huecos, bool sur)
    {
        foreach (var (a0, b0) in tramos)
        {
            float cursor = a0;
            var hs = new List<Hueco>(huecos);
            hs.Sort((p, q) => p.a.CompareTo(q.a));
            foreach (Hueco h in hs)
            {
                if (h.b < a0 || h.a > b0) continue;
                if (h.a - cursor > 0.05f) CajaMM("Zocalo", tp, new Vector3(cursor, y, z - 0.01f), new Vector3(h.a, y + 1.1f, z + 0.01f), "PinturaVerde", false);
                cursor = h.b;
            }
            if (b0 - cursor > 0.05f) CajaMM("Zocalo", tp, new Vector3(cursor, y, z - 0.01f), new Vector3(b0, y + 1.1f, z + 0.01f), "PinturaVerde", false);
        }
    }

    static void Marco(Transform tp, bool alongX, float z, float a, float b, float y)
    {
        float e = 0.26f;
        CajaMM("Marco", tp, new Vector3(a - 0.06f, y, z - e / 2), new Vector3(a, y + ALTO_PUERTA + 0.06f, z + e / 2), "MetalOscuro", false);
        CajaMM("Marco", tp, new Vector3(b, y, z - e / 2), new Vector3(b + 0.06f, y + ALTO_PUERTA + 0.06f, z + e / 2), "MetalOscuro", false);
        CajaMM("Marco", tp, new Vector3(a - 0.06f, y + ALTO_PUERTA, z - e / 2), new Vector3(b + 0.06f, y + ALTO_PUERTA + 0.06f, z + e / 2), "MetalOscuro", false);
    }

    // Escalera de dos tramos con descanso, dentro de la caja x0..x0+6, z 10..16.
    static void Escalera(Transform tp, float x0, int k)
    {
        Transform te = Grupo("Escalera " + (x0 < 24 ? "oeste" : "este"), tp);
        float y = Y(k);
        int pasos = 12;
        float huella = 0.3f, contra = 0.15f;
        if (k < PISOS - 1)
        {
            for (int i = 0; i < pasos; i++)
            {
                // Tramo A: sube de z 10.8 a 14.4 por el lado oeste de la caja
                float top = y + contra * (i + 1);
                float bot = k == 0 ? y : top - 0.42f;
                CajaMM("Peldano", te, new Vector3(x0 + 0.1f, bot, 10.8f + huella * i), new Vector3(x0 + 2.9f, top, 10.8f + huella * (i + 1)), "Granito");
                // Tramo B: del descanso (z 14.4) vuelve a z 10.8 por el lado este
                float topB = y + 1.8f + contra * (i + 1);
                float botB = k == 0 ? y : topB - 0.42f;
                CajaMM("Peldano", te, new Vector3(x0 + 3.1f, botB, 14.4f - huella * (i + 1)), new Vector3(x0 + 5.9f, topB, 14.4f - huella * i), "Granito");
            }
            // Descanso
            CajaMM("Descanso", te, new Vector3(x0 + 0.1f, k == 0 ? y : y + 1.8f - 0.25f, 14.4f), new Vector3(x0 + 5.9f, y + 1.8f, Z1 - 0.1f), "Granito");
            // Muro central
            CajaMM("Muro central", te, new Vector3(x0 + 2.9f, y, 10.8f), new Vector3(x0 + 3.1f, y + H, 14.4f), "Concreto");
            // Pasamanos
            for (int i = 0; i < 2; i++)
            {
                float xp = x0 + (i == 0 ? 2.85f : 3.15f);
                GameObject pm = Caja("Pasamanos", te, new Vector3(xp, y + (i == 0 ? 0.9f + 0.9f : 1.8f + 0.9f + 0.9f), 12.6f), new Vector3(0.05f, 0.05f, 4.02f), "Aluminio", false);
                pm.transform.rotation = Quaternion.Euler(i == 0 ? -26.565f : 26.565f, 0f, 0f);
            }
        }
        else
        {
            // Último piso: barandas alrededor del vacío de la escalera
            CajaMM("Baranda", te, new Vector3(x0 + 0.1f, y, 10.75f), new Vector3(x0 + 2.9f, y + 1.1f, 10.85f), "Aluminio");
            CajaMM("Muro central", te, new Vector3(x0 + 2.9f, y, 10.8f), new Vector3(x0 + 3.1f, y + 1.1f, 14.4f), "Concreto");
        }

        // Número de piso pintado en la caja de escalera
        Texto3D(te, $"PISO {k}", new Vector3(x0 + (x0 < 24 ? 0.12f : 5.88f), y + 2.4f, 12.4f), Quaternion.Euler(0, x0 < 24 ? -90 : 90, 0), 3.2f, new Color(0.15f, 0.35f, 0.25f), 3f);
    }

    static void Azotea()
    {
        Transform ta = tEdificio.Find("Azotea");
        float y = Y(PISOS);
        // Parapeto: el marco rosado que corona el Módulo 236 y sobresale de la grilla de aletas.
        const float V = 1.0f;   // vuelo del marco
        CajaMM("Marco gris", ta, new Vector3(-PROF - V, y - 0.5f, -V), new Vector3(X1 + V, y + 1.3f, -0.05f), "RosaFICCT");
        CajaMM("Marco gris", ta, new Vector3(-PROF - V, y - 0.5f, Z1 + 0.05f), new Vector3(X1 + V, y + 1.3f, Z1 + V), "RosaFICCT");
        CajaMM("Marco gris", ta, new Vector3(-PROF - V, y - 0.5f, -0.05f), new Vector3(-0.05f, y + 1.3f, Z1 + 0.05f), "RosaFICCT");
        CajaMM("Marco gris", ta, new Vector3(X1 + 0.05f, y - 0.5f, -0.05f), new Vector3(X1 + V, y + 1.3f, Z1 + 0.05f), "RosaFICCT");
        // Techo de calamina rojiza a dos aguas (cumbrera a lo largo del edificio).
        float alero = 0.6f, subida = 2.2f, medio = Z1 / 2f;
        float largo = Mathf.Sqrt((medio + alero) * (medio + alero) + subida * subida);
        float ang = Mathf.Atan2(subida, medio + alero) * Mathf.Rad2Deg;
        float yAlero = y + 0.5f;
        GameObject sur = Caja("Techo sur", ta, new Vector3(X1 / 2f, yAlero + subida / 2f, medio - (medio + alero) / 2f), new Vector3(X1 + 2f * alero, 0.12f, largo), "Calamina");
        sur.transform.rotation = Quaternion.Euler(-ang, 0, 0);
        GameObject norte = Caja("Techo norte", ta, new Vector3(X1 / 2f, yAlero + subida / 2f, medio + (medio + alero) / 2f), new Vector3(X1 + 2f * alero, 0.12f, largo), "Calamina");
        norte.transform.rotation = Quaternion.Euler(ang, 0, 0);
        Caja("Cumbrera", ta, new Vector3(X1 / 2f, yAlero + subida + 0.05f, medio), new Vector3(X1 + 2f * alero, 0.18f, 0.5f), "Calamina");
        // Hastiales (triángulos de cierre aproximados con escalones)
        foreach (float xe in new[] { 0.05f, X1 - 0.05f })
            for (int i = 0; i < 6; i++)
            {
                float f = (i + 0.5f) / 6f;
                Caja("Hastial", ta, new Vector3(xe, yAlero + subida * f * 0.98f - subida / 12f, medio), new Vector3(0.2f, subida / 6f, (1f - f) * Z1 + 0.2f), "Revoque");
            }
    }

    static void Fachada()
    {
        Transform tf = Grupo("Fachada", tEdificio);
        // Grilla del Módulo 236: aletas verticales blancas entre cada ventana, de la planta baja al marco.
        float yTope = Y(PISOS) - 0.5f;
        foreach (float x in LimitesModulo(DivSur))
        {
            float yA = x <= 8.01f ? Y(2) - 0.3f : Y(1) - 0.3f;
            CajaMM("Aleta sur", tf, new Vector3(x - 0.11f, yA, -0.9f), new Vector3(x + 0.11f, yTope, -0.3f), "Revoque");
        }
        var divN = new List<float>(DivNorte);
        divN.Add(45f); divN.Add(48f);
        foreach (float x in LimitesModulo(divN.ToArray()))
            CajaMM("Aleta norte", tf, new Vector3(x - 0.11f, x <= XESC + 0.01f ? Y(2) - 0.3f : 0f, Z1 + 0.3f), new Vector3(x + 0.11f, yTope, Z1 + 0.9f), "Revoque");
        for (float x = 0f; x <= XESC + 0.01f; x += 4.5f)
            Caja("Pilar esquina norte", tf, new Vector3(x, (Y(2) - 0.3f) / 2f, Z1 + 0.6f), new Vector3(0.45f, Y(2) - 0.3f, 0.45f), "Revoque");

        // Pasillo abierto en planta baja a lo largo del lado sur: sin pared exterior, solo pilares.
        const float GAL = 2.8f;
        CajaMM("Losa galeria", tf, new Vector3(-PROF, Y(1) - 0.3f, -GAL), new Vector3(X1, Y(1), -0.05f), "Revoque");
        CajaMM("Cielo galeria", tf, new Vector3(-PROF, Y(1) - 0.33f, -GAL), new Vector3(X1, Y(1) - 0.3f, -0.05f), "Revoque", false);
        CajaMM("Piso galeria", tf, new Vector3(-PROF, -0.02f, -GAL), new Vector3(X1, 0.01f, -0.05f), "Granito", false);
        for (float x = 0f; x <= X1 + 0.01f; x += 4f)
            Caja("Pilar galeria", tf, new Vector3(x, (Y(1) - 0.3f) / 2f, -GAL + 0.3f), new Vector3(0.45f, Y(1) - 0.3f, 0.45f), "Revoque");
        for (int i = 0; i < 6; i++)
            Primitiva(PrimitiveType.Cylinder, "Lampara galeria", tf, new Vector3(4f + i * 8f, Y(1) - 0.36f, -1.4f), new Vector3(0.3f, 0.02f, 0.3f), "Plafon");

        // Aires acondicionados colgados bajo las ventanas (alternados, como en las fotos).
        for (int k = 1; k < PISOS; k++)
        {
            int n = 0;
            for (int i = 0; i < DivSur.Length - 1; i++)
                foreach (float c in CentrosModulo(DivSur[i], DivSur[i + 1]))
                    if ((n++ + k) % 3 == 0 && !(k == 1 && c < 8f))
                    {
                        CajaMM("Aire exterior", tf, new Vector3(c - 0.42f, Y(k) + 0.25f, -0.78f), new Vector3(c + 0.42f, Y(k) + 0.8f, -0.32f), "AireExterior", false);
                        CajaMM("Rejilla", tf, new Vector3(c - 0.3f, Y(k) + 0.33f, -0.79f), new Vector3(c + 0.3f, Y(k) + 0.72f, -0.775f), "MetalOscuro", false);
                    }
        }

        // Esquinas rosadas que bajan por las puntas del edificio (el "marco" de las fachadas cortas).
        float yM = Y(PISOS) + 1.3f;
        foreach (float xe in new[] { 0f, X1 })
        {
            float s = xe == 0f ? -1f : 1f;
            float xa = xe == 0f ? -PROF : xe + s * 0.2f, xb = xe == 0f ? -PROF - 0.8f : xe + s * 1.0f;
            CajaMM("Pilar gris", tf, new Vector3(Mathf.Min(xa, xb), 0f, -1.0f), new Vector3(Mathf.Max(xa, xb), yM, 0.8f), "RosaFICCT");
            CajaMM("Pilar gris", tf, new Vector3(Mathf.Min(xa, xb), 0f, Z1 - 0.8f), new Vector3(Mathf.Max(xa, xb), yM, Z1 + 1.0f), "RosaFICCT");
            // Celosías grises horizontales (persianas de hormigón) en la fachada corta, pisos altos.
            float xc0 = xe + s * 0.3f, xc1 = xe + s * 0.42f;
            if (xe == 0f) continue;   // la punta del ingreso no lleva celosías grises (paredes blancas lisas)
            var tramosCel = new[] { (1.4f, 5.9f), (10.1f, 14.8f) };
            foreach (var (z0, z1) in tramosCel)
                for (float yy = H + 0.2f; yy < Y(PISOS) - 0.7f; yy += 0.32f)
                    CajaMM("Celosia", tf, new Vector3(Mathf.Min(xc0, xc1), yy, z0), new Vector3(Mathf.Max(xc0, xc1), yy + 0.12f, z1), "Celosia", false);
        }

        // Ingreso del Módulo 236 en la punta angosta (oeste), según las fotos:
        //  la punta es HUECA en planta baja y 1er piso (todo el ancho), dividida por la losa de la terraza;
        //  dos columnas gris oscuro al frente; arriba (pisos 2 a 4) el volumen macizo vuela sobre el hueco,
        //  con el panel de celosías blancas al centro. En planta baja, a la derecha, bancos sin respaldo.
        float xf = -PROF, yTopeE = Y(PISOS) - 0.5f;
        Caja("Columna ingreso", tf, new Vector3(xf + 0.4f, Y(2) / 2f, 4.4f), new Vector3(0.75f, Y(2), 0.75f), "Grafito");
        Caja("Columna ingreso", tf, new Vector3(xf + 0.4f, Y(2) / 2f, 11.6f), new Vector3(0.75f, Y(2), 0.75f), "Grafito");
        CajaMM("Viga ingreso", tf, new Vector3(xf, Y(2) - 0.5f, 4.0f), new Vector3(xf + 0.8f, Y(2), 12.0f), "Grafito");
        // Piso del porche y losa de la terraza (todo el ancho de la punta)
        CajaMM("Piso porche", tf, new Vector3(xf, -0.02f, 0.05f), new Vector3(0.05f, 0.01f, Z1 - 0.05f), "Granito", false);
        CajaMM("Terraza", tf, new Vector3(xf, Y(1) - LOSA, 0.05f), new Vector3(0.05f, Y(1), Z1 - 0.05f), "Ceramica");
        // Piso continuo de la esquina hueca (tapa las juntas entre losas: sin "escalones" falsos)
        CajaMM("Piso continuo terraza", tf, new Vector3(xf + 0.02f, Y(1) + 0.002f, -0.02f), new Vector3(XESC - 0.02f, Y(1) + 0.012f, Z1 - 0.02f), "Ceramica", false);
        CajaMM("Piso continuo recepcion", tf, new Vector3(xf + 0.02f, 0.012f, 0.03f), new Vector3(7.95f, 0.022f, Z1 - 0.02f), "Granito", false);
        CajaMM("Borde terraza", tf, new Vector3(xf - 0.12f, Y(1) - 0.5f, 0f), new Vector3(xf + 0.05f, Y(1) + 0.08f, Z1), "Revoque");
        CajaMM("Cielo porche", tf, new Vector3(xf, Y(1) - LOSA - 0.03f, 0.05f), new Vector3(0f, Y(1) - LOSA, Z1 - 0.05f), "Revoque", false);
        // Baranda de la terraza: pasamanos de madera y barrotes oscuros, de lado a lado
        CajaMM("Pasamanos", tf, new Vector3(xf + 0.02f, Y(1) + 0.95f, 0.1f), new Vector3(xf + 0.14f, Y(1) + 1.04f, Z1 - 0.1f), "Madera", false);
        CajaMM("Baranda", tf, new Vector3(xf + 0.05f, Y(1) + 0.45f, 0.1f), new Vector3(xf + 0.1f, Y(1) + 0.5f, Z1 - 0.1f), "MetalOscuro", false);
        for (float zb = 0.3f; zb < Z1 - 0.2f; zb += 0.25f)
            CajaMM("Baranda", tf, new Vector3(xf + 0.06f, Y(1), zb - 0.02f), new Vector3(xf + 0.1f, Y(1) + 0.95f, zb + 0.02f), "MetalOscuro", false);
        Caja("Limite baranda", tf, new Vector3(xf + 0.08f, Y(1) + 0.6f, Z1 / 2f), new Vector3(0.1f, 1.2f, Z1), "MetalOscuro").GetComponent<MeshRenderer>().enabled = false;
        // Baranda norte de la terraza (de punta a punta, hasta la escalera)
        CajaMM("Pasamanos", tf, new Vector3(xf, Y(1) + 0.95f, Z1 + 0.04f), new Vector3(XESC, Y(1) + 1.04f, Z1 + 0.16f), "Madera", false);
        CajaMM("Baranda", tf, new Vector3(xf, Y(1) + 0.45f, Z1 + 0.08f), new Vector3(XESC, Y(1) + 0.5f, Z1 + 0.13f), "MetalOscuro", false);
        for (float xb3 = xf + 0.2f; xb3 < XESC; xb3 += 0.25f)
            CajaMM("Baranda", tf, new Vector3(xb3 - 0.02f, Y(1), Z1 + 0.09f), new Vector3(xb3 + 0.02f, Y(1) + 0.95f, Z1 + 0.13f), "MetalOscuro", false);
        Caja("Limite baranda", tf, new Vector3((xf + XESC) / 2f, Y(1) + 0.6f, Z1 + 0.1f), new Vector3(XESC - xf, 1.2f, 0.1f), "MetalOscuro").GetComponent<MeshRenderer>().enabled = false;
        // Baranda sur de la terraza (la terraza dobla la esquina hasta x = 8)
        CajaMM("Pasamanos", tf, new Vector3(xf, Y(1) + 0.95f, -0.16f), new Vector3(8f, Y(1) + 1.04f, -0.04f), "Madera", false);
        CajaMM("Baranda", tf, new Vector3(xf, Y(1) + 0.45f, -0.13f), new Vector3(8f, Y(1) + 0.5f, -0.08f), "MetalOscuro", false);
        for (float xb2 = xf + 0.2f; xb2 < 8f; xb2 += 0.25f)
            CajaMM("Baranda", tf, new Vector3(xb2 - 0.02f, Y(1), -0.13f), new Vector3(xb2 + 0.02f, Y(1) + 0.95f, -0.09f), "MetalOscuro", false);
        Caja("Limite baranda", tf, new Vector3((xf + 8f) / 2f, Y(1) + 0.6f, -0.1f), new Vector3(8f - xf, 1.2f, 0.1f), "MetalOscuro").GetComponent<MeshRenderer>().enabled = false;
        // Techo de la terraza = fondo del volumen que vuela, con lámparas
        CajaMM("Cielo terraza", tf, new Vector3(xf, Y(2) - LOSA - 0.03f, 0.05f), new Vector3(0f, Y(2) - LOSA, Z1 - 0.05f), "Revoque", false);
        for (int i = 0; i < 4; i++)
            Primitiva(PrimitiveType.Cylinder, "Lampara terraza", tf, new Vector3(xf / 2f, Y(2) - LOSA - 0.06f, 2.5f + i * 3.7f), new Vector3(0.35f, 0.03f, 0.35f), "Plafon");
        // Bancas en la terraza
        Caja("Banca terraza", tf, new Vector3(-0.7f, Y(1) + 0.23f, 3.0f), new Vector3(0.45f, 0.45f, 1.8f), "Madera");
        Caja("Banca terraza", tf, new Vector3(-0.7f, Y(1) + 0.23f, 13.0f), new Vector3(0.45f, 0.45f, 1.8f), "Madera");
        // Planta baja: a la derecha de la entrada (lado sur), bancos sin respaldo; a la izquierda, aires acondicionados
        // Recepción honda con varias filas de asientos sin respaldo
        for (int fila = 0; fila < 4; fila++)
            foreach (float zc in new[] { 1.6f, 4.0f })
            {
                float xb = 1.4f + fila * 1.6f;
                Caja("Banco sin respaldo", tf, new Vector3(xb, 0.44f, zc), new Vector3(0.45f, 0.07f, 1.9f), "MaderaClara");
                foreach (float dz in new[] { -0.75f, 0.75f })
                    Caja("Pata banco", tf, new Vector3(xb, 0.21f, zc + dz), new Vector3(0.38f, 0.4f, 0.08f), "MetalOscuro");
            }
        foreach (float za in new[] { 12.6f, 14.4f })
        {
            CajaMM("Aire ingreso", tf, new Vector3(-0.75f, 2.3f, za - 0.45f), new Vector3(-0.3f, 2.85f, za + 0.45f), "AireExterior", false);
            CajaMM("Rejilla", tf, new Vector3(-0.77f, 2.38f, za - 0.32f), new Vector3(-0.75f, 2.77f, za + 0.32f), "MetalOscuro", false);
        }
        // Volumen macizo de los pisos 2 a 4 que vuela sobre el hueco
        for (int k = 2; k < PISOS; k++)
            CajaMM("Losa volumen", tf, new Vector3(xf - 0.1f, Y(k) - 0.35f, 0f), new Vector3(0f, Y(k), Z1), "Revoque");
        CajaMM("Frente volumen", tf, new Vector3(xf, Y(2), 0f), new Vector3(xf + 0.25f, yTopeE, 4.0f), "Revoque");
        CajaMM("Frente volumen", tf, new Vector3(xf, Y(2), 12.0f), new Vector3(xf + 0.25f, yTopeE, Z1), "Revoque");
        CajaMM("Costado volumen", tf, new Vector3(xf, Y(2), 0f), new Vector3(0f, yTopeE, 0.25f), "Revoque");
        CajaMM("Costado volumen", tf, new Vector3(xf, Y(2), Z1 - 0.25f), new Vector3(0f, yTopeE, Z1), "Revoque");
        for (int k = 2; k < PISOS; k++)
            foreach (float zc in new[] { 2.0f, 14.0f })
                CajaMM("Ventana volumen", tf, new Vector3(xf - 0.02f, Y(k) + 0.95f, zc - 0.9f), new Vector3(xf + 0.01f, Y(k) + 2.6f, zc + 0.9f), "Vidrio", false);
        // Panel central de celosías blancas con ventana detrás
        CajaMM("Fondo celosia", tf, new Vector3(xf + 0.35f, Y(2), 4.0f), new Vector3(xf + 0.45f, yTopeE, 12.0f), "Revoque");
        for (int k = 2; k < PISOS; k++)
            CajaMM("Ventana celosia", tf, new Vector3(xf + 0.33f, Y(k) + 1.0f, 6.9f), new Vector3(xf + 0.35f, Y(k) + 2.4f, 9.1f), "PlasticoNegro", false);
        for (float yy = Y(2) + 0.15f; yy < yTopeE - 0.1f; yy += 0.24f)
            CajaMM("Celosia ingreso", tf, new Vector3(xf - 0.05f, yy, 4.2f), new Vector3(xf + 0.12f, yy + 0.09f, 11.8f), "Revoque", false);
        CajaMM("Marco celosia", tf, new Vector3(xf - 0.12f, Y(2), 3.9f), new Vector3(xf + 0.3f, yTopeE, 4.2f), "Revoque");
        CajaMM("Marco celosia", tf, new Vector3(xf - 0.12f, Y(2), 11.8f), new Vector3(xf + 0.3f, yTopeE, 12.1f), "Revoque");
        CajaMM("Grada ingreso", tf, new Vector3(-4.6f, -0.3f, 4.0f), new Vector3(-0.3f, 0f, 12.0f), "Granito");
        CajaMM("Sendero ingreso", tf, new Vector3(-6.5f, -0.02f, -2f), new Vector3(-3.5f, 0.0f, 12.0f), "Adoquin", false);
        Quaternion haciaOeste = Quaternion.Euler(0, 90, 0);
        Texto3D(tf, "FACULTAD DE INGENIERÍA EN CIENCIAS DE LA COMPUTACIÓN Y TELECOMUNICACIONES", new Vector3(-3.36f, H - LOSA - 0.12f, 8f), haciaOeste, 1.25f, new Color(0.15f, 0.2f, 0.3f), 7.6f, FontStyles.Bold);

        // "236" y el escudo pintados en el pilar gris grande de la esquina derecha del ingreso.
        float xp236 = -PROF - 0.83f, zp236 = -0.1f;
        Texto3D(tf, "236", new Vector3(xp236, 4.6f, zp236), haciaOeste, 8f, Color.white, 1.8f, FontStyles.Bold);
        Primitiva(PrimitiveType.Cylinder, "Escudo FICCT aro", tf, new Vector3(xp236 + 0.01f, 2.9f, zp236), new Vector3(1.25f, 0.01f, 1.25f), "Blanco", Quaternion.Euler(0, 0, 90));
        Primitiva(PrimitiveType.Cylinder, "Escudo FICCT", tf, new Vector3(xp236, 2.9f, zp236), new Vector3(1.1f, 0.01f, 1.1f), "AzulUAGRM", Quaternion.Euler(0, 0, 90));
        Primitiva(PrimitiveType.Cube, "Cruz", tf, new Vector3(xp236 - 0.01f, 2.9f, zp236), new Vector3(0.01f, 0.5f, 0.12f), "Blanco");
        Primitiva(PrimitiveType.Cube, "Cruz", tf, new Vector3(xp236 - 0.01f, 2.95f, zp236), new Vector3(0.01f, 0.12f, 0.38f), "Blanco");


        // Rótulos
        TextMeshPro ficct = Texto3D(tf, "FICCT", new Vector3(24f, Y(PISOS) + 0.75f, -1.12f), Quaternion.identity, 11f, Color.white, 12f, FontStyles.Bold);
        ficct.alignment = TextAlignmentOptions.Midline;
        Texto3D(tf, "FACULTAD DE INGENIERÍA EN CIENCIAS DE LA COMPUTACIÓN Y TELECOMUNICACIONES", new Vector3(24f, H - 0.14f, -3.32f), Quaternion.identity, 2.2f, new Color(0.15f, 0.2f, 0.3f), 7.6f, FontStyles.Bold);
        Texto3D(tf, "UNIVERSIDAD AUTÓNOMA GABRIEL RENÉ MORENO", new Vector3(24f, Y(PISOS) - 0.22f, -1.12f), Quaternion.identity, 2.2f, Color.white, 16f, FontStyles.Bold);
    }

    static TextMeshPro Texto3D(Transform padre, string texto, Vector3 pos, Quaternion rot, float tam, Color color, float ancho, FontStyles estilo = FontStyles.Normal)
    {
        GameObject g = new GameObject("Texto " + texto);
        g.transform.SetParent(padre, false);
        g.transform.position = pos;
        g.transform.rotation = rot;
        TextMeshPro t = g.AddComponent<TextMeshPro>();
        t.font = TMP_Settings.defaultFontAsset;
        t.text = texto;
        t.fontSize = tam;
        t.color = color;
        t.fontStyle = estilo;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.rectTransform.sizeDelta = new Vector2(ancho, tam * 0.25f + 0.5f);
        return t;
    }

    // =====================================================================
    // Interiores: aulas, laboratorio, hall, dirección, biblioteca
    // =====================================================================

    struct Ambiente_ { public float x0, x1, z0, z1; public int k; public string nombre; public bool sur; }
    static readonly List<Ambiente_> ambientes = new List<Ambiente_>();

    static string NombreAmbiente(int k, bool sur, int idx, float x0)
    {
        if (k == 0 && sur && x0 == 0) return "DIRECCIÓN";
        if (k == 0 && sur && x0 == 40) return "BIBLIOTECA";
        if (k == 0 && !sur && x0 == 15) return "CENTRO DE ESTUDIANTES";
        if (k == 1 && !sur && x0 == 15) return "LAB. COMPUTACIÓN";
        return $"AULA {k}-{(sur ? "0" : "1")}{idx + 1}";
    }

    static void Interiores()
    {
        ambientes.Clear();
        for (int k = 0; k < PISOS; k++)
        {
            Transform tp = Grupo($"Piso {k}", tMuebles);
            float y = Y(k);
            for (int i = 0; i < DivSur.Length - 1; i++)
            {
                float a = DivSur[i], b = DivSur[i + 1];
                if (k == 0 && a >= 16 && b <= 32) continue;
                if (k <= 1 && a < 8f) continue;   // esquina hueca: recepción (PB) y terraza (P1)
                if (a == 8f) continue;            // pozo del ascensor
                string n = NombreAmbiente(k, true, i, a);
                ambientes.Add(new Ambiente_ { x0 = a, x1 = b, z0 = 0, z1 = ZCs, k = k, nombre = n, sur = true });
                Cartel(tp, n, new Vector3(b - 2.4f - 0.55f, y + 1.7f, ZCs + 0.13f), Quaternion.Euler(0, 180, 0));
                if (n == "DIRECCIÓN") Oficina(tp, a, b, 0, ZCs, y);
                else if (n == "BIBLIOTECA") Biblioteca(tp, a, b, 0, ZCs, y);
                else Aula(tp, a, b, 0, ZCs, y, true);
            }
            for (int i = 0; i < DivNorte.Length - 1; i++)
            {
                float a = DivNorte[i], b = DivNorte[i + 1];
                if (a == XESC) continue;                 // caja de escalera
                if (k <= 1 && a == 0f) continue;         // esquina hueca
                string n = NombreAmbiente(k, false, i, a);
                ambientes.Add(new Ambiente_ { x0 = a, x1 = b, z0 = ZCn, z1 = Z1, k = k, nombre = n, sur = false });
                Cartel(tp, n, new Vector3(a + 1.0f + ANCHO_PUERTA + 0.55f, y + 1.7f, ZCn - 0.13f), Quaternion.identity);
                if (n == "LAB. COMPUTACIÓN") Laboratorio(tp, a, b, ZCn, Z1, y);
                else if (n == "CENTRO DE ESTUDIANTES") Oficina(tp, a, b, ZCn, Z1, y);
                else Aula(tp, a, b, ZCn, Z1, y, false);
            }
            Pasillo(tp, k, y);
        }
        Hall();
    }

    static void Cartel(Transform tp, string texto, Vector3 pos, Quaternion rot)
    {
        GameObject placa = Caja("Placa " + texto, tp, pos, new Vector3(0.9f, 0.22f, 0.02f), "AzulUAGRM", false);
        placa.transform.rotation = rot;
        Texto3D(placa.transform, texto, pos + rot * new Vector3(0, 0, -0.02f), rot, 1.1f, Color.white, 0.85f, FontStyles.Bold);
    }

    static void Aula(Transform tp, float x0, float x1, float z0, float z1, float y, bool sur)
    {
        Transform ta = Grupo("Aula", tp);
        // Pizarra en la pared oeste del aula; los alumnos miran hacia -x.
        Caja("Pizarra", ta, new Vector3(x0 + 0.13f, y + 1.55f, (z0 + z1) * 0.5f), new Vector3(0.04f, 1.2f, 3.6f), "Pizarra", false);
        Caja("Marco pizarra", ta, new Vector3(x0 + 0.12f, y + 1.55f, (z0 + z1) * 0.5f), new Vector3(0.03f, 1.3f, 3.7f), "Aluminio", false);
        Caja("Bandeja", ta, new Vector3(x0 + 0.17f, y + 0.93f, (z0 + z1) * 0.5f), new Vector3(0.08f, 0.03f, 3.4f), "Aluminio", false);
        // Escritorio docente
        Caja("Escritorio docente", ta, new Vector3(x0 + 1.3f, y + 0.38f, (z0 + z1) * 0.5f + 0.8f), new Vector3(0.7f, 0.76f, 1.4f), "Madera");
        // Proyector en el techo
        Caja("Proyector", ta, new Vector3(x0 + 3.5f, y + H - LOSA - 0.35f, (z0 + z1) * 0.5f), new Vector3(0.4f, 0.15f, 0.35f), "Blanco", false);
        Caja("Soporte", ta, new Vector3(x0 + 3.5f, y + H - LOSA - 0.15f, (z0 + z1) * 0.5f), new Vector3(0.05f, 0.3f, 0.05f), "MetalOscuro", false);

        // Pupitres: grilla dejando pasillo libre junto a la puerta
        float zA = sur ? z0 + 0.9f : z0 + 2.0f;
        float zB = sur ? z1 - 1.8f : z1 - 0.8f;
        for (float x = x0 + 2.6f; x < x1 - 0.7f; x += 1.25f)
        {
            for (float z = zA; z <= zB; z += 1.05f)
            {
                Pupitre(ta, new Vector3(x, y, z));
            }
        }
    }

    static void Pupitre(Transform padre, Vector3 p)
    {
        // Un solo collider por pupitre (mesa + silla) para que el NavMesh lo rodee.
        GameObject g = new GameObject("Pupitre");
        g.transform.SetParent(padre, false);
        g.transform.position = p;
        BoxCollider bc = g.AddComponent<BoxCollider>();
        bc.center = new Vector3(0.1f, 0.4f, 0f);
        bc.size = new Vector3(0.95f, 0.8f, 0.62f);
        GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic);
        Transform t = g.transform;
        Caja("Tablero", t, p + new Vector3(-0.15f, 0.74f, 0), new Vector3(0.45f, 0.03f, 0.6f), "MaderaClara", false);
        Caja("Pata", t, p + new Vector3(-0.15f, 0.37f, 0.25f), new Vector3(0.03f, 0.74f, 0.03f), "MetalOscuro", false);
        Caja("Pata", t, p + new Vector3(-0.15f, 0.37f, -0.25f), new Vector3(0.03f, 0.74f, 0.03f), "MetalOscuro", false);
        Caja("Asiento", t, p + new Vector3(0.3f, 0.45f, 0), new Vector3(0.42f, 0.04f, 0.42f), "PlasticoAzul", false);
        Caja("Respaldo", t, p + new Vector3(0.52f, 0.72f, 0), new Vector3(0.03f, 0.4f, 0.4f), "PlasticoAzul", false);
        Caja("PataSilla", t, p + new Vector3(0.3f, 0.22f, 0), new Vector3(0.36f, 0.44f, 0.03f), "MetalOscuro", false);
    }

    static void Laboratorio(Transform tp, float x0, float x1, float z0, float z1, float y)
    {
        Transform tl = Grupo("Laboratorio", tp);
        Caja("Pizarra", tl, new Vector3(x0 + 0.13f, y + 1.55f, (z0 + z1) * 0.5f), new Vector3(0.04f, 1.2f, 3.2f), "Pizarra", false);
        for (int fila = 0; fila < 3; fila++)
        {
            float z = z0 + 1.9f + fila * 1.45f;
            CajaMM("Mesa lab", tl, new Vector3(x0 + 2.4f, y, z - 0.35f), new Vector3(x1 - 0.8f, y + 0.76f, z + 0.35f), "MaderaClara");
            for (float x = x0 + 2.8f; x < x1 - 1.0f; x += 1.1f)
            {
                Caja("Monitor", tl, new Vector3(x, y + 1.02f, z + 0.15f), new Vector3(0.5f, 0.32f, 0.03f), "Pantalla", false);
                Caja("Base", tl, new Vector3(x, y + 0.8f, z + 0.18f), new Vector3(0.18f, 0.08f, 0.15f), "PlasticoNegro", false);
                Caja("Teclado", tl, new Vector3(x, y + 0.775f, z - 0.12f), new Vector3(0.42f, 0.02f, 0.14f), "PlasticoNegro", false);
                Caja("CPU", tl, new Vector3(x + 0.35f, y + 0.98f, z + 0.15f), new Vector3(0.18f, 0.42f, 0.4f), "PlasticoNegro", false);
                Caja("Silla", tl, new Vector3(x, y + 0.45f, z - 0.62f), new Vector3(0.42f, 0.06f, 0.42f), "PlasticoNegro", false);
            }
        }
        // Rack de servidores (origen del fuego: cortocircuito)
        CajaMM("Rack", tl, new Vector3(x1 - 1.1f, y, z1 - 0.9f), new Vector3(x1 - 0.2f, y + 2.0f, z1 - 0.15f), "PlasticoNegro");
        for (int i = 0; i < 6; i++) Caja("Led", tl, new Vector3(x1 - 0.65f, y + 0.4f + i * 0.28f, z1 - 0.92f), new Vector3(0.6f, 0.02f, 0.01f), "Pantalla", false);
    }

    static void Oficina(Transform tp, float x0, float x1, float z0, float z1, float y)
    {
        Transform to = Grupo("Oficina", tp);
        float zc = (z0 + z1) * 0.5f;
        Caja("Escritorio", to, new Vector3(x0 + 3f, y + 0.38f, zc), new Vector3(1.6f, 0.76f, 0.8f), "Madera");
        Caja("Escritorio", to, new Vector3(x0 + 6f, y + 0.38f, zc), new Vector3(1.6f, 0.76f, 0.8f), "Madera");
        Caja("Monitor", to, new Vector3(x0 + 3f, y + 1.0f, zc + 0.2f), new Vector3(0.5f, 0.32f, 0.03f), "Pantalla", false);
        Caja("Armario", to, new Vector3(x0 + 0.5f, y + 1f, zc), new Vector3(0.6f, 2f, 2.4f), "Metal");
        Caja("Sofa", to, new Vector3(x1 - 0.7f, y + 0.35f, zc), new Vector3(0.8f, 0.7f, 2.2f), "Tapiz");
    }

    static void Biblioteca(Transform tp, float x0, float x1, float z0, float z1, float y)
    {
        Transform tb = Grupo("Biblioteca", tp);
        for (int i = 0; i < 4; i++)
        {
            float x = x0 + 1.5f + i * 1.6f;
            CajaMM("Estante", tb, new Vector3(x - 0.25f, y, z0 + 0.6f), new Vector3(x + 0.25f, y + 2.1f, z0 + 3.4f), "Madera");
            for (int j = 0; j < 4; j++)
                CajaMM("Libros", tb, new Vector3(x - 0.3f, y + 0.3f + j * 0.48f, z0 + 0.7f), new Vector3(x + 0.3f, y + 0.6f + j * 0.48f, z0 + 3.3f), j % 2 == 0 ? "BanderaRojo" : "AzulUAGRM", false);
        }
        Caja("Mesa lectura", tb, new Vector3((x0 + x1) * 0.5f, y + 0.38f, z1 - 1.5f), new Vector3(3.2f, 0.76f, 1.0f), "MaderaClara");
    }

    static void Pasillo(Transform tp, int k, float y)
    {
        Transform tpa = Grupo("Pasillo", tp);
        // Bancas, basureros y murales a lo largo del pasillo
        for (float x = 10f; x < 40f; x += 9f)
        {
            if (k == 0 && x > 15 && x < 33) continue;
            Caja("Banca", tpa, new Vector3(x + 2.5f, y + 0.23f, ZCs + 0.35f), new Vector3(1.6f, 0.45f, 0.4f), "Madera");
        }
        for (float x = 7f; x < 44f; x += 12f)
        {
            if (k <= 1 && x < XESC) continue;   // esquina hueca: no hay pared
            Caja("Mural", tpa, new Vector3(x, y + 1.6f, ZCn - 0.12f), new Vector3(1.4f, 0.9f, 0.03f), "Corcho", false);
            Primitiva(PrimitiveType.Cylinder, "Basurero", tpa, new Vector3(x + 1.4f, y + 0.35f, ZCn - 0.3f), new Vector3(0.35f, 0.35f, 0.35f), "BanderaVerde");
        }
        // Gabinetes de extintor decorativos cerca de cada escalera
        if (k >= 2) Caja("Gabinete", tpa, new Vector3(7f, y + 1.1f, ZCn - 0.14f), new Vector3(0.5f, 0.7f, 0.08f), "RojoExtintor", false);
        Caja("Gabinete", tpa, new Vector3(41f, y + 1.1f, ZCn - 0.14f), new Vector3(0.5f, 0.7f, 0.08f), "RojoExtintor", false);
    }

    static void Hall()
    {
        Transform th = Grupo("Hall de ingreso", tMuebles);
        Caja("Mesón informaciones", th, new Vector3(18.5f, 0.55f, 3.6f), new Vector3(0.6f, 1.1f, 3f), "Madera");
        Caja("Tablero informativo", th, new Vector3(16.13f, 1.6f, 3f), new Vector3(0.04f, 1.2f, 3f), "Corcho", false);
        Caja("Maquina snacks", th, new Vector3(31.3f, 0.95f, 3.5f), new Vector3(0.8f, 1.9f, 0.9f), "BanderaRojo");
        Caja("Vitrina", th, new Vector3(31.35f, 1.25f, 3.08f), new Vector3(0.6f, 1.1f, 0.05f), "Pantalla", false);
        for (int i = 0; i < 3; i++) Caja("Banca hall", th, new Vector3(21.5f + i * 2.5f, 0.23f, 4.8f), new Vector3(1.8f, 0.45f, 0.45f), "Madera");
        Maceta(th, new Vector3(17.2f, 0, 0.8f));
        Maceta(th, new Vector3(30.8f, 0, 0.8f));
        Texto3D(th, "BIENVENIDOS A LA FICCT", new Vector3(24f, 2.75f, 9.86f), Quaternion.identity, 4.5f, new Color(0.05f, 0.18f, 0.45f), 10f, FontStyles.Bold);
    }

    static void Maceta(Transform p, Vector3 pos)
    {
        Primitiva(PrimitiveType.Cylinder, "Maceta", p, pos + Vector3.up * 0.3f, new Vector3(0.6f, 0.3f, 0.6f), "Tierra");
        Primitiva(PrimitiveType.Sphere, "Planta", p, pos + Vector3.up * 1.0f, new Vector3(0.9f, 1.2f, 0.9f), "Hojas");
    }

    // =====================================================================
    // Patio (punto de encuentro) y entorno
    // =====================================================================

    static void Patio()
    {
        Transform t = tPatio;
        // Suelo general
        CajaMM("Suelo", t, new Vector3(-60, -0.6f, -80), new Vector3(110, -0.02f, 70), "Cesped");
        // Plaza de adoquines frente al edificio (patio de la facultad)
        CajaMM("Plaza", t, new Vector3(4, -0.02f, -30), new Vector3(44, 0.0f, -0.3f), "Adoquin");
        // Sendero de la salida de emergencia (lado este)
        CajaMM("Sendero emergencia", t, new Vector3(48.3f, -0.02f, 5.5f), new Vector3(54, 0.0f, 10.5f), "Adoquin");
        CajaMM("Sendero emergencia", t, new Vector3(51, -0.02f, -30), new Vector3(54, 0.0f, 5.5f), "Adoquin");
        CajaMM("Sendero emergencia", t, new Vector3(44, -0.02f, -16), new Vector3(51, 0.0f, -12), "Adoquin");
        // Calle y vereda
        CajaMM("Calle", t, new Vector3(-60, -0.03f, -48), new Vector3(110, -0.01f, -40), "Asfalto");

        // Punto de encuentro: círculo verde pintado + cartel
        GameObject circulo = Primitiva(PrimitiveType.Cylinder, "Punto de encuentro", t, new Vector3(24, 0.005f, -18), new Vector3(9f, 0.005f, 9f), "VerdeEncuentro");
        Primitiva(PrimitiveType.Cylinder, "Punto interior", t, new Vector3(24, 0.008f, -18), new Vector3(7.6f, 0.005f, 7.6f), "Adoquin");
        Caja("Poste cartel", t, new Vector3(24f, 1.3f, -11.5f), new Vector3(0.12f, 2.6f, 0.12f), "Metal");
        GameObject cartel = Caja("Cartel encuentro", t, new Vector3(24f, 2.5f, -11.56f), new Vector3(2.4f, 1.0f, 0.05f), "VerdeEncuentro", false);
        Texto3D(t, "PUNTO DE\nENCUENTRO", new Vector3(24f, 2.66f, -11.5f), Quaternion.Euler(0, 180, 0), 2.6f, Color.white, 2.6f, FontStyles.Bold);
        Texto3D(t, "SIMULACRO DE EVACUACIÓN", new Vector3(24f, 2.25f, -11.5f), Quaternion.Euler(0, 180, 0), 1.8f, Color.white, 2.3f);
        Texto3D(t, "PUNTO DE\nENCUENTRO", new Vector3(24f, 2.66f, -11.62f), Quaternion.identity, 2.6f, Color.white, 2.6f, FontStyles.Bold);

        // Toborochis (árbol emblema de Santa Cruz) y árboles
        Vector3[] toborochis = { new Vector3(8, 0, -8), new Vector3(40, 0, -8), new Vector3(8, 0, -26), new Vector3(40, 0, -26), new Vector3(56, 0, -20) };
        foreach (Vector3 p in toborochis) Toborochi(t, p);
        for (int i = 0; i < 12; i++)
        {
            Vector3 p = new Vector3(-8 + (i % 6) * 12 + (float)rnd.NextDouble() * 3, 0, -34 + (i / 6) * 58 + (float)rnd.NextDouble() * 3);
            Arbol(t, p);
        }
        // Bancas y faroles alrededor de la plaza
        for (int i = 0; i < 5; i++)
        {
            float x = 10 + i * 7;
            Caja("Banca patio", t, new Vector3(x, 0.25f, -28.5f), new Vector3(2f, 0.5f, 0.5f), "Concreto");
        }
        float[] faroles = { 6, 18, 30, 42 };
        foreach (float x in faroles)
        {
            Farol(t, new Vector3(x, 0, -12));
            Farol(t, new Vector3(x, 0, -27));
        }
        Farol(t, new Vector3(53, 0, 0));
        Farol(t, new Vector3(53, 0, -14));

        // Asta con bandera de Bolivia
        Primitiva(PrimitiveType.Cylinder, "Asta", t, new Vector3(4, 4, -20), new Vector3(0.12f, 4f, 0.12f), "Aluminio");
        Primitiva(PrimitiveType.Cube, "Bandera R", t, new Vector3(4.9f, 7.45f, -20), new Vector3(1.6f, 0.3f, 0.02f), "BanderaRojo");
        Primitiva(PrimitiveType.Cube, "Bandera A", t, new Vector3(4.9f, 7.15f, -20), new Vector3(1.6f, 0.3f, 0.02f), "BanderaAmarillo");
        Primitiva(PrimitiveType.Cube, "Bandera V", t, new Vector3(4.9f, 6.85f, -20), new Vector3(1.6f, 0.3f, 0.02f), "BanderaVerde");

        // Cerco perimetral (límite del escenario: no se sale del mapa)
        float xa = -14, xb = 62, za = -38, zb = 26;
        CajaMM("Cerco", t, new Vector3(xa, 0, za), new Vector3(xb, 2.4f, za + 0.25f), "Ladrillo");
        CajaMM("Cerco", t, new Vector3(xa, 0, zb - 0.25f), new Vector3(xb, 2.4f, zb), "Ladrillo");
        CajaMM("Cerco", t, new Vector3(xa, 0, za), new Vector3(xa + 0.25f, 2.4f, zb), "Ladrillo");
        CajaMM("Cerco", t, new Vector3(xb - 0.25f, 0, za), new Vector3(xb, 2.4f, zb), "Ladrillo");
        // Muro invisible alto para que no se trepe
        foreach (var (a, b) in new[] { (new Vector3(xa, 0, za - 0.5f), new Vector3(xb, 8, za)), (new Vector3(xa, 0, zb), new Vector3(xb, 8, zb + 0.5f)),
                                       (new Vector3(xa - 0.5f, 0, za), new Vector3(xa, 8, zb)), (new Vector3(xb, 0, za), new Vector3(xb + 0.5f, 8, zb)) })
        {
            GameObject inv = CajaMM("Limite invisible", t, a, b, "Concreto");
            inv.GetComponent<MeshRenderer>().enabled = false;
        }

        // Otros módulos de la UAGRM alrededor (siluetas con ventanas iluminadas)
        Vecino(t, new Vector3(-34, 0, -5), new Vector3(16, 10, 26));
        Vecino(t, new Vector3(88, 0, 30), new Vector3(22, 6, 12));   // comedor
        Cancha(t);
        Vecino(t, new Vector3(20, 0, 46), new Vector3(46, 9, 14));
        Vecino(t, new Vector3(-20, 0, -62), new Vector3(30, 7, 12));
        Vecino(t, new Vector3(60, 0, -62), new Vector3(26, 11, 12));
    }

    static void Toborochi(Transform p, Vector3 pos)
    {
        Transform t = Grupo("Toborochi", p);
        t.position = pos;
        Primitiva(PrimitiveType.Sphere, "Panza", t, new Vector3(0, 1.4f, 0), new Vector3(1.3f, 2.4f, 1.3f), "Tronco");
        Primitiva(PrimitiveType.Cylinder, "Tronco", t, new Vector3(0, 3.2f, 0), new Vector3(0.45f, 1.6f, 0.45f), "Tronco");
        // Ramas abiertas y copa en racimos (flores rosadas con algo de hoja)
        for (int i = 0; i < 5; i++)
        {
            float a = (i * 72f + pos.x * 7f) * Mathf.Deg2Rad;
            Primitiva(PrimitiveType.Cylinder, "Rama", t, new Vector3(Mathf.Cos(a) * 0.7f, 4.6f, Mathf.Sin(a) * 0.7f), new Vector3(0.16f, 0.9f, 0.16f), "Tronco",
                Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a))) * Quaternion.Euler(50f, 0, 0));
        }
        Racimo(t, new Vector3(0, 6f, 0), 2.6f, 18, "FloresToborochi", "Hojas3", 0.25f, pos);
        CapsuleCollider c = t.gameObject.AddComponent<CapsuleCollider>();
        c.center = new Vector3(0, 1.5f, 0);
        c.radius = 0.6f;
        c.height = 3f;
    }

    static void Arbol(Transform p, Vector3 pos)
    {
        Transform t = Grupo("Arbol", p);
        t.position = pos;
        Primitiva(PrimitiveType.Cylinder, "Tronco", t, new Vector3(0, 1.6f, 0), new Vector3(0.35f, 1.6f, 0.35f), "Tronco");
        Racimo(t, new Vector3(0, 4.6f, 0), 2.4f, 16, "Hojas", "Hojas2", 0.5f, pos);
        CapsuleCollider c = t.gameObject.AddComponent<CapsuleCollider>();
        c.center = new Vector3(0, 1.5f, 0);
        c.radius = 0.3f;
        c.height = 3f;
    }

    // Copa hecha de muchas esferas chicas, achatada, con dos tonos (se ve menos "globo").
    static void Racimo(Transform t, Vector3 centro, float radio, int n, string mat1, string mat2, float proporcion2, Vector3 semilla)
    {
        var r = new System.Random((int)(semilla.x * 131 + semilla.z * 17));
        for (int i = 0; i < n; i++)
        {
            float u = (float)r.NextDouble() * Mathf.PI * 2f, v = (float)r.NextDouble() * 0.9f;
            float d = radio * (0.45f + 0.55f * (float)r.NextDouble());
            Vector3 o = centro + new Vector3(Mathf.Cos(u) * d, (v - 0.35f) * radio * 0.9f, Mathf.Sin(u) * d);
            float s = radio * (0.55f + 0.4f * (float)r.NextDouble());
            Primitiva(PrimitiveType.Sphere, "Copa", t, o, new Vector3(s, s * 0.75f, s), r.NextDouble() < proporcion2 ? mat2 : mat1);
        }
        Primitiva(PrimitiveType.Sphere, "Copa centro", t, centro, new Vector3(radio * 1.7f, radio * 1.1f, radio * 1.7f), mat1);
    }

    // Cancha de fútbol al este del módulo (como en la vista satelital).
    static void Cancha(Transform p)
    {
        Transform t = Grupo("Cancha", p);
        float x0 = 68f, x1 = 108f, z0 = -24f, z1 = 14f;
        CajaMM("Cancha cesped", t, new Vector3(x0, -0.02f, z0), new Vector3(x1, 0.0f, z1), "VerdeEncuentro", false);
        float zc = (z0 + z1) / 2f, xc = (x0 + x1) / 2f;
        CajaMM("Linea", t, new Vector3(x0 + 1, 0.0f, z0 + 1), new Vector3(x1 - 1, 0.01f, z0 + 1.12f), "Blanco", false);
        CajaMM("Linea", t, new Vector3(x0 + 1, 0.0f, z1 - 1.12f), new Vector3(x1 - 1, 0.01f, z1 - 1), "Blanco", false);
        CajaMM("Linea", t, new Vector3(x0 + 1, 0.0f, z0 + 1), new Vector3(x0 + 1.12f, 0.01f, z1 - 1), "Blanco", false);
        CajaMM("Linea", t, new Vector3(x1 - 1.12f, 0.0f, z0 + 1), new Vector3(x1 - 1, 0.01f, z1 - 1), "Blanco", false);
        CajaMM("Linea", t, new Vector3(xc - 0.06f, 0.0f, z0 + 1), new Vector3(xc + 0.06f, 0.01f, z1 - 1), "Blanco", false);
        foreach (float xa in new[] { x0 + 1.2f, x1 - 1.2f })
        {
            Caja("Arco", t, new Vector3(xa, 1.2f, zc - 3.6f), new Vector3(0.12f, 2.4f, 0.12f), "Blanco");
            Caja("Arco", t, new Vector3(xa, 1.2f, zc + 3.6f), new Vector3(0.12f, 2.4f, 0.12f), "Blanco");
            Caja("Arco", t, new Vector3(xa, 2.4f, zc), new Vector3(0.12f, 0.12f, 7.3f), "Blanco");
        }
        foreach (float xa in new[] { x0, x1 })
            CajaMM("Malla", t, new Vector3(xa - 0.03f, 0f, z0), new Vector3(xa + 0.03f, 3f, z1), "Metal", false);
    }

    static void Farol(Transform p, Vector3 pos)
    {
        Transform t = Grupo("Farol", p);
        t.position = pos;
        Primitiva(PrimitiveType.Cylinder, "Poste", t, new Vector3(0, 2.2f, 0), new Vector3(0.12f, 2.2f, 0.12f), "MetalOscuro");
        Primitiva(PrimitiveType.Sphere, "Globo", t, new Vector3(0, 4.5f, 0), Vector3.one * 0.45f, "Farol");
        Light l = new GameObject("Luz farol").AddComponent<Light>();
        l.transform.SetParent(t, false);
        l.transform.localPosition = new Vector3(0, 4.3f, 0);
        l.type = LightType.Point;
        l.range = 14f;
        l.intensity = 3.5f;
        l.color = new Color(1f, 0.82f, 0.58f);
        l.shadows = LightShadows.None;
        CapsuleCollider c = t.gameObject.AddComponent<CapsuleCollider>();
        c.center = new Vector3(0, 2.2f, 0);
        c.radius = 0.15f;
        c.height = 4.4f;
    }

    static void Vecino(Transform p, Vector3 pos, Vector3 tam)
    {
        Transform t = Grupo("Modulo UAGRM", p);
        CajaMM("Volumen", t, pos - new Vector3(tam.x / 2, 0, tam.z / 2), pos + new Vector3(tam.x / 2, tam.y, tam.z / 2), "Ladrillo");
        int pisos = Mathf.FloorToInt(tam.y / 3.3f);
        for (int k = 0; k < pisos; k++)
        for (float x = -tam.x / 2 + 1.5f; x < tam.x / 2 - 1.5f; x += 3f)
        {
            if (rnd.NextDouble() < 0.35) continue;
            float yy = pos.y + 1.6f + k * 3.3f;
            Caja("Ventana", t, new Vector3(pos.x + x, yy, pos.z - tam.z / 2 - 0.02f), new Vector3(1.8f, 1.2f, 0.04f), rnd.NextDouble() < 0.5 ? "VentanaVecina" : "Vidrio", false);
            Caja("Ventana", t, new Vector3(pos.x + x, yy, pos.z + tam.z / 2 + 0.02f), new Vector3(1.8f, 1.2f, 0.04f), rnd.NextDouble() < 0.5 ? "VentanaVecina" : "Vidrio", false);
        }
    }

    // =====================================================================
    // Iluminación normal, de emergencia y balizas
    // =====================================================================

    static Light Luz(Transform p, string nombre, Vector3 pos, Color c, float intensidad, float rango)
    {
        Light l = new GameObject(nombre).AddComponent<Light>();
        l.transform.SetParent(p, false);
        l.transform.position = pos;
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensidad;
        l.range = rango;
        l.shadows = LightShadows.None;
        return l;
    }

    static void Iluminacion()
    {
        Color calida = new Color(1f, 0.95f, 0.86f);
        for (int k = 0; k < PISOS; k++)
        {
            Transform tp = Grupo($"Piso {k}", tLuces);
            float techo = Y(k) + H - LOSA;
            foreach (Ambiente_ a in ambientes)
            {
                if (a.k != k) continue;
                int n = (a.x1 - a.x0) > 8.5f ? 2 : 2;
                for (int i = 0; i < n; i++)
                {
                    float x = Mathf.Lerp(a.x0, a.x1, (i + 0.5f) / n);
                    float z = (a.z0 + a.z1) * 0.5f;
                    lucesNormales.Add(Luz(tp, "Luz aula", new Vector3(x, techo - 0.3f, z), calida, 2.2f, 7.5f));
                    plafones.Add(Caja("Plafon", tp, new Vector3(x, techo - 0.04f, z), new Vector3(1.2f, 0.04f, 0.6f), "Plafon", false).GetComponent<Renderer>());
                }
            }
            for (float x = 4f; x < X1; x += 6f)
            {
                lucesNormales.Add(Luz(tp, "Luz pasillo", new Vector3(x, techo - 0.3f, 8f), calida, 1.8f, 6.5f));
                plafones.Add(Caja("Plafon", tp, new Vector3(x, techo - 0.04f, 8f), new Vector3(0.6f, 0.04f, 1.2f), "Plafon", false).GetComponent<Renderer>());
            }
            // Escaleras (luz normal)
            lucesNormales.Add(Luz(tp, "Luz escalera", new Vector3(XESC + 3f, techo - 0.4f, 15f), calida, 1.8f, 7f));
            lucesNormales.Add(Luz(tp, "Luz escalera", new Vector3(45f, techo - 0.4f, 15f), calida, 1.8f, 7f));

            // Luces de emergencia (bloques autónomos blancos sobre accesos de escalera y a mitad del pasillo)
            Vector3[] em = { new Vector3(XESC + 3f, Y(k) + 2.75f, 9.85f), new Vector3(45f, Y(k) + 2.75f, 9.85f), new Vector3(24f, Y(k) + 2.75f, 6.15f) };
            foreach (Vector3 p in em)
            {
                Caja("Bloque emergencia", tp, p, new Vector3(0.35f, 0.1f, 0.08f), "LuzEmergencia", false);
                lucesEmergencia.Add(Luz(tp, "Luz emergencia", p + Vector3.down * 0.15f, new Color(0.9f, 0.95f, 1f), 1.6f, 9f));
            }
            // Balizas rojas que laten con la alarma
            foreach (float x in new[] { 12f, 36f })
            {
                panelesBaliza.Add(Primitiva(PrimitiveType.Sphere, "Baliza", tp, new Vector3(x, techo - 0.1f, 8f), Vector3.one * 0.18f, "Baliza").GetComponent<Renderer>());
                balizas.Add(Luz(tp, "Luz baliza", new Vector3(x, techo - 0.3f, 8f), new Color(1f, 0.08f, 0.05f), 0f, 11f));
            }
        }
        // Hall y salida de emergencia
        lucesEmergencia.Add(Luz(tLuces, "Luz emergencia hall", new Vector3(24f, 2.8f, 0.6f), new Color(0.9f, 0.95f, 1f), 1.8f, 10f));
        lucesEmergencia.Add(Luz(tLuces, "Luz emergencia salida este", new Vector3(47.5f, 2.6f, 8f), new Color(0.9f, 0.95f, 1f), 1.8f, 9f));
        // Iluminación de fachada (no se corta: circuito exterior)
        foreach (float x in new[] { 8f, 40f })
        {
            Light s = new GameObject("Reflector fachada").AddComponent<Light>();
            s.transform.SetParent(tLuces, false);
            s.transform.position = new Vector3(x, 0.3f, -6f);
            s.transform.rotation = Quaternion.LookRotation(new Vector3(0, 1.2f, 1f));
            s.type = LightType.Spot;
            s.spotAngle = 70f;
            s.range = 22f;
            s.intensity = 4f;
            s.color = new Color(1f, 0.9f, 0.75f);
        }
    }

    // =====================================================================
    // Señalización de salida (material Shader Graph)
    // =====================================================================

    static readonly List<SenalSalida> senales = new List<SenalSalida>();

    static void Senal(Vector3 pos, Vector3 normal, Vector3 dirSalida, bool principal, string texto = "SALIDA")
    {
        Transform tp = tLuces.Find("Senales") ?? Grupo("Senales", tLuces);
        GameObject g = new GameObject("Senal " + texto);
        g.transform.SetParent(tp, false);
        g.transform.position = pos;
        g.transform.rotation = Quaternion.LookRotation(-normal, Vector3.up);

        Vector3 derechaVisor = Vector3.Cross(Vector3.up, -normal);
        bool der = Vector3.Dot(dirSalida, derechaVisor) >= 0f;

        GameObject carcasa = Caja("Carcasa", g.transform, pos + normal * 0.02f, new Vector3(1.04f, 0.4f, 0.03f), "Blanco", false);
        carcasa.transform.rotation = g.transform.rotation;
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Panel";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(g.transform, false);
        quad.transform.localPosition = new Vector3(0, 0, -0.005f);
        quad.transform.localScale = new Vector3(1.0f, 0.36f, 1f);
        Renderer r = quad.GetComponent<Renderer>();
        r.sharedMaterial = der ? M("SenalDer") : M("SenalIzq");
        r.shadowCastingMode = ShadowCastingMode.Off;

        GameObject tg = new GameObject("Texto");
        tg.transform.SetParent(g.transform, false);
        tg.transform.localPosition = new Vector3(der ? 0.22f : -0.22f, 0, -0.012f);
        TextMeshPro tmp = tg.AddComponent<TextMeshPro>();
        tmp.font = TMP_Settings.defaultFontAsset;
        tmp.text = texto;
        tmp.fontSize = texto.Length > 8 ? 1.0f : 1.6f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.5f;
        tmp.fontSizeMax = texto.Length > 8 ? 1.0f : 1.6f;
        tmp.rectTransform.sizeDelta = new Vector2(0.56f, 0.34f);

        SenalSalida s = g.AddComponent<SenalSalida>();
        s.panel = r;
        s.texto = tmp;
        s.textoNormal = texto;
        s.llevaASalidaPrincipal = principal;
        senales.Add(s);
    }


    static void Senaletica()
    {
        senales.Clear();
        for (int k = 0; k < PISOS; k++)
        {
            float y = Y(k) + 2.55f;
            if (k == 0)
            {
                // Planta baja: mitad oeste → salida principal (hall); mitad este → salida de emergencia.
                Senal(new Vector3(17f, y, ZCn - 0.13f), Vector3.back, Vector3.left, true);
                Senal(new Vector3(40f, y, ZCn - 0.13f), Vector3.back, Vector3.right, false, "SALIDA DE EMERGENCIA");
                Senal(new Vector3(36f, y, ZCs + 0.13f), Vector3.forward, Vector3.right, false, "SALIDA DE EMERGENCIA");
                Senal(new Vector3(5f, 3.0f, 8f), Vector3.right, Vector3.left, true, "SALIDA");
                Senal(new Vector3(4.94f, 3.0f, 8f), Vector3.left, Vector3.left, true, "SALIDA");
                Senal(new Vector3(47.85f, 2.75f, 8f), Vector3.left, Vector3.right, false, "SALIDA DE EMERGENCIA");
                Senal(new Vector3(20f, y, ZCn - 0.13f), Vector3.back, Vector3.left, true);
            }
            else
            {
                // Pisos superiores: hacia la escalera más cercana
                Senal(new Vector3(17f, y, ZCn - 0.13f), Vector3.back, Vector3.left, false, "SALIDA");
                Senal(new Vector3(36f, y, ZCn - 0.13f), Vector3.back, Vector3.right, false, "SALIDA");
                Senal(new Vector3(18f, y, ZCs + 0.13f), Vector3.forward, Vector3.left, false, "SALIDA");
                Senal(new Vector3(30f, y, ZCs + 0.13f), Vector3.forward, Vector3.right, false, "SALIDA");
            }
            // Sobre los accesos a las escaleras
            Senal(new Vector3(XESC + 3f, Y(k) + 2.8f, ZCn - 0.13f), Vector3.back, Vector3.left, false, "ESCALERA");
            Senal(new Vector3(45f, Y(k) + 2.8f, ZCn - 0.13f), Vector3.back, Vector3.right, false, "ESCALERA");
        }
    }

    // =====================================================================
    // NavMesh
    // =====================================================================

    // Ascensor funcional frente a la escalera oeste (se crea después del horneado: no es caminable por la IA).
    static void ConstruirAscensor()
    {
        Transform t = Grupo("Ascensor", null);
        float cx = (ASC0 + ASC1) / 2f, cz = (ASCZ0 + ASCZ1) / 2f;
        GameObject cab = new GameObject("Cabina");
        cab.transform.SetParent(t, false);
        cab.transform.position = new Vector3(cx, 0f, cz);
        Transform c = cab.transform;
        Vector3 P(float x, float y, float z) => new Vector3(cx + x, y, cz + z);
        Caja("Piso cabina", c, P(0, -0.06f, 0), new Vector3(2.7f, 0.12f, 2.5f), "Granito", true, false);
        Caja("Techo cabina", c, P(0, 2.5f, 0), new Vector3(2.7f, 0.08f, 2.5f), "Aluminio", true, false);
        Caja("Fondo cabina", c, P(0, 1.25f, -1.22f), new Vector3(2.7f, 2.5f, 0.06f), "Aluminio", true, false);
        Caja("Lado cabina", c, P(-1.32f, 1.25f, 0), new Vector3(0.06f, 2.5f, 2.5f), "Aluminio", true, false);
        Caja("Lado cabina", c, P(1.32f, 1.25f, 0), new Vector3(0.06f, 2.5f, 2.5f), "Aluminio", true, false);
        Caja("Espejo", c, P(0, 1.4f, -1.18f), new Vector3(1.6f, 1.2f, 0.02f), "Vidrio", false, false);
        Caja("Pasamanos cabina", c, P(0, 0.95f, -1.13f), new Vector3(2.3f, 0.05f, 0.05f), "MetalOscuro", false, false);
        Luz(c, "Luz cabina", P(0, 2.35f, 0), new Color(1f, 0.95f, 0.85f), 1.4f, 4f);
        // Panel interior
        Caja("Panel", c, P(1.28f, 1.3f, 0.75f), new Vector3(0.03f, 0.7f, 0.3f), "MetalOscuro", false, false);
        GameObject bi = Caja("Boton interior", c, P(1.26f, 1.15f, 0.75f), new Vector3(0.02f, 0.1f, 0.1f), "Blanco", false, false);
        var indicadores = new List<TextMeshPro>();
        indicadores.Add(Texto3D(c, "0", P(1.25f, 1.5f, 0.75f), Quaternion.Euler(0, -90, 0), 1.2f, new Color(1f, 0.75f, 0.2f), 0.3f, FontStyles.Bold));

        Ascensor asc = t.gameObject.AddComponent<Ascensor>();
        asc.cabina = c;
        asc.alturas = new float[PISOS];
        asc.puertasPiso = new Transform[PISOS];
        for (int k = 0; k < PISOS; k++)
        {
            float y = Y(k);
            asc.alturas[k] = y;
            // Puerta corrediza de piso (lado pasillo)
            GameObject hoja = Caja($"Puerta ascensor {k}", t, new Vector3(9.5f, y + 1.175f, ZCs + 0.14f), new Vector3(1.62f, 2.35f, 0.05f), "Aluminio", true, false);
            asc.puertasPiso[k] = hoja.transform;
            CajaMM("Marco ascensor", t, new Vector3(8.55f, y, ZCs + 0.1f), new Vector3(8.7f, y + 2.5f, ZCs + 0.2f), "MetalOscuro", false);
            CajaMM("Marco ascensor", t, new Vector3(10.3f, y, ZCs + 0.1f), new Vector3(10.45f, y + 2.5f, ZCs + 0.2f), "MetalOscuro", false);
            CajaMM("Marco ascensor", t, new Vector3(8.55f, y + 2.35f, ZCs + 0.1f), new Vector3(10.45f, y + 2.5f, ZCs + 0.2f), "MetalOscuro", false);
            indicadores.Add(Texto3D(t, "0", new Vector3(9.5f, y + 2.75f, ZCs + 0.13f), Quaternion.Euler(0, 180, 0), 2.2f, new Color(1f, 0.75f, 0.2f), 0.6f, FontStyles.Bold));
            Texto3D(t, "ASCENSOR", new Vector3(9.5f, y + 3.05f, ZCs + 0.13f), Quaternion.Euler(0, 180, 0), 1.1f, Color.white, 1.6f, FontStyles.Bold);
            // Botón de llamada
            Caja("Placa llamada", t, new Vector3(10.8f, y + 1.2f, ZCs + 0.13f), new Vector3(0.14f, 0.26f, 0.02f), "MetalOscuro", false, false);
            GameObject bl = Caja("Boton llamada", t, new Vector3(10.8f, y + 1.2f, ZCs + 0.15f), new Vector3(0.07f, 0.07f, 0.02f), "Blanco", false, false);
            BotonAscensor b = bl.AddComponent<BotonAscensor>();
            b.ascensor = asc; b.piso = k;
            Texto3D(t, "EN CASO DE INCENDIO\nNO USE EL ASCENSOR", new Vector3(11.55f, y + 1.25f, ZCs + 0.13f), Quaternion.Euler(0, 180, 0), 0.45f, new Color(0.85f, 0.1f, 0.05f), 0.9f, FontStyles.Bold);
        }
        BotonAscensor bin = bi.AddComponent<BotonAscensor>();
        bin.ascensor = asc; bin.interior = true;
        asc.indicadores = indicadores.ToArray();
        asc.zonaCabinaCentro = new Vector3(0f, 1.1f, 0f);
    }

    static Transform BuscarHueso(Transform t, string n)
    {
        if (t.name == n) return t;
        foreach (Transform c in t) { Transform r = BuscarHueso(c, n); if (r != null) return r; }
        return null;
    }

    static RuntimeAnimatorController controladorPersonas;
    // Controlador con las 5 animaciones de animaciones.glb (copiadas en bucle). Los estados se eligen desde CuerpoHumano.
    static RuntimeAnimatorController ControladorPersonas()
    {
        if (controladorPersonas != null) return controladorPersonas;
        string ruta = GEN + "/Personas.controller";
        AssetDatabase.DeleteAsset(ruta);
        var ctrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(ruta);
        var sm = ctrl.layers[0].stateMachine;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath("Assets/Modelos/Personajes/animaciones.glb"))
        {
            if (!(o is AnimationClip c) || c.name.StartsWith("__preview")) continue;
            string rc = GEN + "/Anim_" + c.name + ".anim";
            AssetDatabase.DeleteAsset(rc);
            AnimationClip copia = Object.Instantiate(c);
            copia.name = c.name;
            var st = AnimationUtility.GetAnimationClipSettings(copia);
            st.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(copia, st);
            AssetDatabase.CreateAsset(copia, rc);
            var estado = sm.AddState(c.name);
            estado.motion = copia;
            if (c.name == "idle") sm.defaultState = estado;
        }
        AssetDatabase.SaveAssets();
        controladorPersonas = ctrl;
        return ctrl;
    }

    static NavMeshSurface HornearNavMesh()
    {
        GameObject g = new GameObject("NavMesh FICCT");
        NavMeshSurface s = g.AddComponent<NavMeshSurface>();
        s.collectObjects = CollectObjects.Volume;
        s.center = new Vector3(24f, 8f, -6f);
        s.size = new Vector3(80f, 40f, 68f);
        s.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        s.agentTypeID = 0;
        s.BuildNavMesh();
        AssetDatabase.CreateAsset(s.navMeshData, GEN + "/NavMesh_FICCT.asset");
        Debug.Log("[FICCT] NavMesh horneado.");
        return s;
    }

    // =====================================================================
    // Sistemas del simulacro
    // =====================================================================

    static GestorSimulacro Sistemas()
    {
        Transform t = tSistemas;
        GameObject go = new GameObject("GestorSimulacro");
        go.transform.SetParent(t, false);
        GestorSimulacro g = go.AddComponent<GestorSimulacro>();
        g.prefabFuego = ConstructorVFX.CrearPrefabFuego();
        g.materialHumoParticulas = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/Mat_Humo.mat");
        g.sonidoAlarma = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Alarma.wav");
        g.sonidoFuego = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Fuego.wav");
        g.zonaEncuentro = new Bounds(new Vector3(24f, 1.5f, -18f), new Vector3(24f, 6f, 14f));
        g.limitesEscenario = new Bounds(new Vector3(24f, 8f, -6f), new Vector3(80f, 40f, 68f));
        Transform pe = new GameObject("Punto de encuentro").transform;
        pe.SetParent(t, false);
        pe.position = new Vector3(24f, 0f, -18f);
        g.puntoEncuentro = pe;

        go.AddComponent<HumoAmbiente>();

        // HUD
        GameObject hud = new GameObject("HUD");
        hud.transform.SetParent(t, false);
        hud.AddComponent<HUD>();

        // Iluminación de emergencia
        IluminacionEmergencia ie = new GameObject("IluminacionEmergencia").AddComponent<IluminacionEmergencia>();
        ie.transform.SetParent(t, false);
        ie.lucesNormales = lucesNormales;
        ie.panelesNormales = plafones;
        ie.lucesEmergencia = lucesEmergencia;
        ie.balizas = balizas;
        ie.panelesBaliza = panelesBaliza;
        ie.volumenPost = Object.FindFirstObjectByType<Volume>();

        // Capas de humo por piso
        GestorFuego gf = new GameObject("GestorFuego").AddComponent<GestorFuego>();
        gf.transform.SetParent(t, false);
        float[] inicio = { 85f, 4f, 28f, 48f, 75f };
        float[] duracion = { 220f, 110f, 140f, 150f, 170f };
        float[] minimo = { 1.5f, 1.1f, 1.15f, 1.2f, 1.3f };
        CapaHumo[] capas = new CapaHumo[PISOS];
        for (int k = 0; k < PISOS; k++)
        {
            GameObject cg = new GameObject($"CapaHumo piso {k}");
            cg.transform.SetParent(gf.transform, false);
            CapaHumo c = cg.AddComponent<CapaHumo>();
            c.zona = new Bounds(new Vector3(24f, Y(k) + 1.7f, 8f), new Vector3(48f, 3.4f, 16f));
            c.alturaTecho = H - LOSA - 0.02f;
            c.alturaMinima = minimo[k];
            c.segundoInicio = inicio[k];
            c.segundosHastaMaximo = duracion[k];
            Transform vis = new GameObject("Visual").transform;
            vis.SetParent(cg.transform, false);
            vis.position = new Vector3(24f, Y(k) + H - LOSA - 0.02f, 8f);
            vis.localScale = new Vector3(47.6f, 0.05f, 15.6f);
            GameObject cubo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubo.name = "Humo";
            Object.DestroyImmediate(cubo.GetComponent<Collider>());
            cubo.transform.SetParent(vis, false);
            cubo.transform.localPosition = new Vector3(0, -0.5f, 0);
            Renderer rr = cubo.GetComponent<Renderer>();
            rr.sharedMaterial = M("CapaHumo");
            rr.shadowCastingMode = ShadowCastingMode.Off;
            c.visual = vis;
            c.rendererVisual = rr;
            capas[k] = c;
            gf.capasHumo.Add(c);
        }

        // Puntos de fuego (propagación por tiempo)
        void PF(string n, Vector3 p, float seg, bool grande, string msg = "", float crecer = 40f)
        {
            GameObject pg = new GameObject("PuntoFuego " + n);
            pg.transform.SetParent(gf.transform, false);
            pg.transform.position = p;
            PuntoFuego pf = pg.AddComponent<PuntoFuego>();
            pf.segundo = seg;
            pf.grande = grande;
            pf.mensaje = msg;
            pf.segundosParaCrecer = crecer;
            gf.puntos.Add(pf);
        }
        float y1 = Y(1), y2 = Y(2), y3 = Y(3);
        PF("Lab rack", new Vector3(23.2f, y1, 14.8f), 0f, true);
        PF("Lab mesas", new Vector3(20.5f, y1, 13.2f), 6f, true);
        PF("Lab puerta", new Vector3(17.5f, y1, 11.4f), 14f, false, "", 45f);
        PF("Pasillo 1 lab", new Vector3(20.5f, y1, 9.3f), 26f, false, "Se ve fuego en el pasillo del 1er piso", 45f);
        PF("Pasillo 2 extintor", new Vector3(29.5f, y2, 6.9f), 34f, false, "¡Fuego en el pasillo del 2do piso! Hay un extintor cerca", 50f);
        PF("Pasillo 1 oeste", new Vector3(11.5f, y1, 9.3f), 62f, true, "El fuego se extiende por el 1er piso");
        PF("Aula 2 oeste", new Vector3(19.5f, y2, 13.5f), 80f, false, "", 40f);
        PF("Pasillo 3", new Vector3(22f, y3, 6.8f), 98f, false, "Hay fuego también en el 3er piso", 40f);
        PF("Pasillo 1 este", new Vector3(29f, y1, 6.8f), 118f, true);
        PF("Pasillo 2 este", new Vector3(36.5f, y2, 9.3f), 140f, true, "El 2do piso se vuelve intransitable");
        PF("Planta baja", new Vector3(12f, 0f, 6.8f), 170f, false, "", 35f);
        PF("Aula 3", new Vector3(30f, y3, 3f), 185f, true);
        PF("Pasillo 4", new Vector3(26f, Y(4), 9.2f), 128f, false, "El humo y el fuego llegan al 4to piso", 40f);

        // Puerta cortafuego del laboratorio (misión)
        float xp = 16f, zp = ZCn;
        GameObject marco = new GameObject("Puerta cortafuego laboratorio");
        marco.transform.SetParent(t, false);
        marco.transform.position = new Vector3(xp, y1, zp);
        Transform hoja = new GameObject("Hoja (bisagra)").transform;
        hoja.SetParent(marco.transform, false);
        hoja.localPosition = Vector3.zero;
        GameObject hv = Caja("Hoja", hoja, new Vector3(xp + ANCHO_PUERTA * 0.5f, y1 + ALTO_PUERTA * 0.5f - 0.02f, zp + 0.06f), new Vector3(ANCHO_PUERTA - 0.04f, ALTO_PUERTA - 0.04f, 0.06f), "PuertaCortafuego", true, false);
        Caja("Barra antipánico", hoja, new Vector3(xp + ANCHO_PUERTA * 0.6f, y1 + 1.0f, zp + 0.11f), new Vector3(0.8f, 0.05f, 0.05f), "Aluminio", false, false);
        Texto3D(hoja, "PUERTA CORTAFUEGO\nMANTENER CERRADA", new Vector3(xp + 0.65f, y1 + 1.6f, zp + 0.025f), Quaternion.identity, 0.9f, Color.white, 1.1f, FontStyles.Bold);
        GameObject obs = new GameObject("Obstaculo puerta");
        obs.transform.SetParent(marco.transform, false);
        obs.transform.position = new Vector3(xp + ANCHO_PUERTA * 0.5f, y1 + 1.1f, zp);
        NavMeshObstacle no = obs.AddComponent<NavMeshObstacle>();
        no.shape = NavMeshObstacleShape.Box;
        no.size = new Vector3(ANCHO_PUERTA, 2.2f, 0.3f);
        no.carving = true;
        PuertaCortafuego pc = marco.AddComponent<PuertaCortafuego>();
        pc.hoja = hoja;
        pc.anguloAbierta = -100f;
        pc.abierta = true;
        pc.capasQueFrena = new[] { capas[1], capas[2], capas[3] };

        // Pulsador de alarma (2do piso, pasillo, junto al aula de inicio)
        GameObject pul = new GameObject("Pulsador de alarma");
        pul.transform.SetParent(t, false);
        pul.transform.position = new Vector3(22.6f, y2 + 1.45f, ZCn - 0.16f);
        Caja("Caja", pul.transform, pul.transform.position, new Vector3(0.22f, 0.22f, 0.08f), "RojoExtintor", true, false);
        GameObject boton = Caja("Boton", pul.transform, pul.transform.position + new Vector3(0, 0, -0.05f), new Vector3(0.1f, 0.1f, 0.03f), "Blanco", false, false);
        Texto3D(pul.transform, "ALARMA\nINCENDIO", pul.transform.position + new Vector3(0, 0.22f, -0.04f), Quaternion.identity, 0.55f, new Color(0.8f, 0.05f, 0.04f), 0.4f, FontStyles.Bold);
        Light testigo = Luz(pul.transform, "Testigo", pul.transform.position + new Vector3(0, 0, -0.2f), new Color(1f, 0.1f, 0.05f), 1.2f, 2f);
        testigo.enabled = false;
        PulsadorAlarma pa = pul.AddComponent<PulsadorAlarma>();
        pa.boton = boton.transform;
        pa.luzTestigo = testigo;

        // Derrumbe sobre la salida principal (ruta bloqueada)
        GameObject der = new GameObject("Derrumbe salida principal");
        der.transform.SetParent(t, false);
        der.transform.position = new Vector3(10.8f, 0f, 8f);
        Derrumbe d = der.AddComponent<Derrumbe>();
        GameObject dob = new GameObject("Obstaculo derrumbe");
        dob.transform.SetParent(der.transform, false);
        dob.transform.localPosition = new Vector3(0, 1.5f, 0);
        NavMeshObstacle dno = dob.AddComponent<NavMeshObstacle>();
        dno.shape = NavMeshObstacleShape.Box;
        dno.size = new Vector3(3.6f, 3f, 4.2f);
        BoxCollider dbc = dob.AddComponent<BoxCollider>();
        dbc.size = new Vector3(3.6f, 3f, 4.2f);
        d.obstaculo = dno;
        d.bloqueoJugador = dbc;
        d.materialEscombro = M("Escombro");
        d.tamanoZona = new Vector3(3f, 3f, 3.8f);

        return g;
    }

    // =====================================================================
    // Jugador
    // =====================================================================

    static ControladorPrimeraPersona Jugador(GestorSimulacro g)
    {
        GameObject j = new GameObject("Jugador");
        j.tag = "Player";
        j.transform.position = new Vector3(30.2f, Y(2) + 0.05f, 13.2f);
        j.transform.rotation = Quaternion.Euler(0, -90f, 0);
        CharacterController cc = j.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.32f;
        cc.center = new Vector3(0, 0.9f, 0);
        cc.stepOffset = 0.35f;
        cc.slopeLimit = 50f;
        cc.skinWidth = 0.04f;

        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(j.transform, false);
        camGo.transform.localPosition = new Vector3(0, 1.65f, 0);
        Camera cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.04f;
        cam.farClipPlane = 400f;
        cam.fieldOfView = 70f;
        camGo.AddComponent<AudioListener>();
        UniversalAdditionalCameraData ucd = cam.GetUniversalAdditionalCameraData();
        ucd.renderPostProcessing = true;
        ucd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        ucd.antialiasingQuality = AntialiasingQuality.High;

        ControladorPrimeraPersona c = j.AddComponent<ControladorPrimeraPersona>();
        SerializedObject so = new SerializedObject(c);
        so.FindProperty("camara").objectReferenceValue = cam.transform;
        so.ApplyModifiedPropertiesWithoutUndo();

        AudioSource quem = j.AddComponent<AudioSource>();
        quem.clip = g.sonidoFuego;
        quem.loop = true;
        quem.playOnAwake = false;
        quem.volume = 0.6f;
        AudioSource tos = j.AddComponent<AudioSource>();
        tos.playOnAwake = false;
        tos.volume = 0.7f;
        SaludJugador s = j.AddComponent<SaludJugador>();
        SerializedObject ss = new SerializedObject(s);
        ss.FindProperty("controlador").objectReferenceValue = c;
        ss.FindProperty("sonidoQuemadura").objectReferenceValue = quem;
        ss.FindProperty("sonidoTos").objectReferenceValue = tos;
        ss.ApplyModifiedPropertiesWithoutUndo();
        j.AddComponent<Interaccion>();
        g.jugador = c;

        // Extintor: gabinete en el pasillo del 2do piso + modelo en la mano
        GameObject ext = new GameObject("Extintor (gabinete)");
        Vector3 pg = new Vector3(27.5f, Y(2), ZCs + 0.2f);
        ext.transform.position = pg;
        Caja("Gabinete", ext.transform, pg + new Vector3(0, 1.0f, -0.05f), new Vector3(0.7f, 1.0f, 0.12f), "RojoExtintor", true, false);
        Texto3D(ext.transform, "EXTINTOR", pg + new Vector3(0, 1.62f, 0.02f), Quaternion.Euler(0, 180, 0), 1.2f, new Color(0.8f, 0.05f, 0.04f), 0.8f, FontStyles.Bold);
        GameObject suelo = new GameObject("Extintor");
        suelo.transform.SetParent(ext.transform, false);
        suelo.transform.position = pg + new Vector3(0, 0.0f, 0.12f);
        Primitiva(PrimitiveType.Cylinder, "Cuerpo", suelo.transform, new Vector3(0, 0.95f, 0), new Vector3(0.18f, 0.28f, 0.18f), "RojoExtintor");
        Primitiva(PrimitiveType.Cylinder, "Valvula", suelo.transform, new Vector3(0, 1.28f, 0), new Vector3(0.06f, 0.06f, 0.06f), "MetalOscuro");
        Primitiva(PrimitiveType.Cube, "Manguera", suelo.transform, new Vector3(0.08f, 1.1f, 0.05f), new Vector3(0.03f, 0.3f, 0.03f), "PlasticoNegro");

        GameObject mano = new GameObject("Extintor en mano");
        mano.transform.SetParent(cam.transform, false);
        mano.transform.localPosition = new Vector3(0.3f, -0.34f, 0.55f);
        mano.transform.localRotation = Quaternion.Euler(8f, -6f, 0f);
        Primitiva(PrimitiveType.Cylinder, "Cuerpo", mano.transform, new Vector3(0, -0.05f, 0), new Vector3(0.14f, 0.2f, 0.14f), "RojoExtintor");
        Primitiva(PrimitiveType.Cylinder, "Valvula", mano.transform, new Vector3(0, 0.18f, 0), new Vector3(0.05f, 0.04f, 0.05f), "MetalOscuro");
        Primitiva(PrimitiveType.Cylinder, "Boquilla", mano.transform, new Vector3(-0.04f, 0.17f, 0.14f), new Vector3(0.035f, 0.12f, 0.035f), "PlasticoNegro", Quaternion.Euler(80, 0, 0));
        foreach (Renderer r in mano.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        GameObject chorroGo = new GameObject("Chorro");
        chorroGo.transform.SetParent(mano.transform, false);
        chorroGo.transform.localPosition = new Vector3(-0.04f, 0.18f, 0.27f);
        ParticleSystem ps = chorroGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(8f, 11f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
        main.startColor = new Color(0.95f, 0.97f, 1f, 0.55f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.15f;
        main.maxParticles = 600;
        var em = ps.emission;
        em.rateOverTime = 160f;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 7f;
        sh.radius = 0.02f;
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.4f, 1, 4f));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0.7f, 0), new GradientAlphaKey(0f, 1) });
        col.color = gr;
        var colision = ps.collision;
        colision.enabled = true;
        colision.type = ParticleSystemCollisionType.World;
        colision.dampen = 0.6f;
        colision.bounce = 0.1f;
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = g.materialHumoParticulas;
        AudioSource sch = mano.AddComponent<AudioSource>();
        sch.loop = true;
        sch.playOnAwake = false;
        sch.volume = 0.5f;

        Extintor ex = ext.AddComponent<Extintor>();
        ex.modeloEnElSuelo = suelo;
        ex.modeloEnMano = mano;
        ex.chorro = ps;
        ex.sonidoChorro = sch;
        return c;
    }

    // =====================================================================
    // Personas (NavMesh)
    // =====================================================================

    static readonly string[] Nombres = { "Valeria", "Mateo", "Camila", "Santiago", "Daniela", "Joaquín", "Mariana", "Rodrigo", "Fernanda",
        "Andrés", "Gabriela", "Sebastián", "Paola", "Marcelo", "Natalia", "Bruno", "Carla", "Iván", "Alejandra", "Luis", "Sofía",
        "Jorge", "Melany", "Kevin", "Ing. Rojas" };

    static float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

    static List<Vector3> PuntosRutina(int k, bool sinLab = true)
    {
        var l = new List<Vector3>();
        float y = Y(k);
        foreach (Ambiente_ a in ambientes)
        {
            if (a.k != k) continue;
            if (sinLab && a.nombre.StartsWith("LAB")) continue;
            // un punto dentro del aula, cerca de la puerta (zona libre de pupitres)
            if (a.sur) l.Add(new Vector3(a.x1 - R(1.2f, 2.6f), y, ZCs - R(0.6f, 1.1f)));
            else l.Add(new Vector3(a.x0 + R(1.0f, 2.4f), y, ZCn + R(0.7f, 1.3f)));
        }
        for (float x = 4f; x < X1 - 2f; x += 5f) l.Add(new Vector3(x + R(-1, 1), y, R(7f, 9f)));
        if (k == 0) { l.Add(new Vector3(24, 0, 3)); l.Add(new Vector3(20, 0, 2)); l.Add(new Vector3(28, 0, 4)); }
        return l;
    }

    static Vector3 Muestrear(Vector3 p)
    {
        return NavMesh.SamplePosition(p, out NavMeshHit h, 2.5f, NavMesh.AllAreas) ? h.position : p;
    }

    static void Personas(GestorSimulacro g)
    {
        int[] porPiso = { 4, 5, 6, 5, 4 };
        int n = 0;
        for (int k = 0; k < PISOS; k++)
        {
            List<Vector3> todos = PuntosRutina(k);
            for (int i = 0; i < porPiso[k]; i++)
            {
                TipoPersona tipo = (k == 2 && i == 0) ? TipoPersona.Desorientada : TipoPersona.Normal;
                string nombre = tipo == TipoPersona.Desorientada ? "Diego" : Nombres[n % Nombres.Length];
                var rutina = new List<Vector3>();
                for (int r = 0; r < 4; r++) rutina.Add(Muestrear(todos[rnd.Next(todos.Count)]));
                Vector3 inicio = rutina[0];
                Persona p = CrearPersona(nombre, tipo, k, inicio, n);
                p.puntosRutina = rutina.ToArray();
                ConfigurarEvacuacion(p, k, inicio);
                n++;
            }
        }

        // Personas atrapadas o heridas (misión de rescate)
        Persona a1 = CrearPersona("Carlos", TipoPersona.Atrapada, 1, Muestrear(new Vector3(37.5f, Y(1), 1.2f)), 90);
        a1.transform.rotation = Quaternion.Euler(0, 0, 0);
        CajaMM("Estante caido", tMuebles, new Vector3(35.2f, Y(1), 1.9f), new Vector3(36.8f, Y(1) + 0.5f, 2.4f), "Metal").transform.rotation = Quaternion.Euler(0, 0, 8);
        Persona a2 = CrearPersona("Ing. Rosa", TipoPersona.Herida, 3, Muestrear(new Vector3(28.5f, Y(3), 15.0f)), 91);
        a2.transform.rotation = Quaternion.Euler(0, 90, 0);
        Persona a3 = CrearPersona("Lucía", TipoPersona.Herida, 2, Muestrear(new Vector3(5.5f, Y(2), 4.9f)), 92);
        a3.transform.rotation = Quaternion.Euler(0, -90, 0);
        foreach (Persona p in new[] { a1, a2, a3 }) ConfigurarEvacuacion(p, p.piso, p.transform.position);
    }

    static void ConfigurarEvacuacion(Persona p, int k, Vector3 inicio)
    {
        // Variedad: velocidad, reacción y ruta (escalera cercana/lejana, salida principal/de emergencia)
        float perfil = (float)rnd.NextDouble();
        p.velocidadEvacuacion = perfil < 0.15f ? R(1.3f, 1.7f) : (perfil > 0.8f ? R(3.6f, 4.3f) : R(2.2f, 3.2f));
        p.retrasoReaccion = R(0.3f, 4.5f);
        p.velocidadRutina = R(0.9f, 1.5f);
        var ruta = new List<Vector3>();
        bool oesteCerca = inicio.x < 24f;
        bool usarOeste = rnd.NextDouble() < 0.7 ? oesteCerca : !oesteCerca;
        if (k > 0)
        {
            ruta.Add(Muestrear(new Vector3(usarOeste ? XESC + 3f : 46.5f, Y(k), 10.4f)));
        }
        bool porEmergencia = (!usarOeste && rnd.NextDouble() < 0.6) || (k == 0 && inicio.x > 34f);
        if (porEmergencia) ruta.Add(Muestrear(new Vector3(50.5f, 0f, 8f)));
        p.rutaEvacuacion = ruta.ToArray();
        p.destinoFinal = Muestrear(new Vector3(24f + R(-8f, 8f), 0f, -18f + R(-4.5f, 4.5f)));
    }

    static Persona CrearPersona(string nombre, TipoPersona tipo, int k, Vector3 pos, int semilla)
    {
        GameObject g = new GameObject($"Persona {nombre} ({tipo}, piso {k})");
        g.transform.SetParent(tPersonas, false);
        g.transform.position = pos;
        g.transform.rotation = Quaternion.Euler(0, R(0, 360), 0);

        NavMeshAgent ag = g.AddComponent<NavMeshAgent>();
        ag.radius = 0.28f;
        ag.height = 1.8f;
        ag.speed = 1.2f;
        ag.angularSpeed = 540f;
        ag.acceleration = 8f;
        ag.stoppingDistance = 0.3f;
        ag.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
        CapsuleCollider cc = g.AddComponent<CapsuleCollider>();
        cc.center = new Vector3(0, 0.9f, 0);
        cc.height = 1.8f;
        cc.radius = 0.25f;

        bool docente = nombre.StartsWith("Ing") || nombre.StartsWith("Lic");
        float escala = R(0.97f, 1.08f);
        string[] estudiantes = { "estudiante1", "estudiante2", "estudiante3", "estudiante4", "cajero" };
        string modelo = docente ? (rnd.Next(2) == 0 ? "dueno" : "encargada")
                      : (rnd.NextDouble() < 0.08 ? "almacen" : estudiantes[rnd.Next(estudiantes.Length)]);
        Transform cuerpo = Grupo("Cuerpo", g.transform);
        cuerpo.localScale = Vector3.one * escala;
        GameObject pref = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Modelos/Personajes/{modelo}.glb");
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(pref, cuerpo);
        inst.name = "Armature";   // mismo camino que en animaciones.glb: Armature/Hips/...
        foreach (Renderer r in inst.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = ShadowCastingMode.On;
            if (r is SkinnedMeshRenderer smr) { smr.updateWhenOffscreen = false; smr.localBounds = new Bounds(new Vector3(0, 90f, 0), new Vector3(120f, 200f, 120f)); }
        }
        Animator an = cuerpo.gameObject.AddComponent<Animator>();
        an.runtimeAnimatorController = ControladorPersonas();
        an.applyRootMotion = false;
        an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

        CuerpoHumano ch = g.AddComponent<CuerpoHumano>();
        ch.raiz = cuerpo;
        ch.animador = an;
        ch.cabeza = BuscarHueso(inst.transform, "Head");
        ch.zancada = escala;

        Persona p = g.AddComponent<Persona>();
        p.nombre = nombre;
        p.tipo = tipo;
        p.piso = k;
        p.cuerpo = ch;

        if (tipo != TipoPersona.Normal)
        {
            GameObject ic = new GameObject("Icono");
            ic.transform.SetParent(g.transform, false);
            ic.transform.localPosition = new Vector3(0, tipo == TipoPersona.Desorientada ? 2.25f : 1.6f, 0);
            TextMeshPro t = ic.AddComponent<TextMeshPro>();
            t.font = TMP_Settings.defaultFontAsset;
            t.text = tipo == TipoPersona.Desorientada ? "?" : "!";
            t.fontSize = 6f;
            t.fontStyle = FontStyles.Bold;
            t.alignment = TextAlignmentOptions.Center;
            t.color = tipo == TipoPersona.Desorientada ? new Color(1f, 0.85f, 0.1f) : new Color(1f, 0.2f, 0.15f);
            t.outlineWidth = 0.25f;
            t.outlineColor = Color.black;
            t.rectTransform.sizeDelta = new Vector2(1f, 1f);
            Light l = Luz(ic.transform, "Brillo", ic.transform.position, t.color, 1.5f, 3f);
            p.icono = ic;
        }
        return p;
    }
}
