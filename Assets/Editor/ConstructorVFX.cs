using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Fuego "premium": llamas con flipbook de 64 cuadros y mezcla entre cuadros, núcleo incandescente,
// brasas que suben con turbulencia, humo negro que choca con el techo y se expande,
// resplandor naranja en el piso y mancha de quemado. Todo con colores HDR para que el bloom lo haga brillar.
public static class ConstructorVFX
{
    const string RUTA_TEX = "Assets/Texturas/VFX/";
    const string RUTA_MAT = "Assets/Generado/Materiales/";
    public const string PREFAB = "Assets/Prefabs/FuegoPremium.prefab";

    static Texture2D Tex(string nombre, bool mip = true)
    {
        string ruta = RUTA_TEX + nombre + ".png";
        var imp = (TextureImporter)AssetImporter.GetAtPath(ruta);
        if (imp != null && (!imp.alphaIsTransparency || imp.wrapMode != TextureWrapMode.Clamp))
        {
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.mipmapEnabled = mip;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
    }

    static Material MatParticula(string nombre, Texture2D tex, bool aditivo, bool flipbook)
    {
        string ruta = RUTA_MAT + nombre + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(m, ruta);
        }
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", aditivo ? 2f : 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)(aditivo ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)(aditivo ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent + (aditivo ? 10 : 0);
        m.SetFloat("_FlipbookBlending", flipbook ? 1f : 0f);
        if (flipbook) m.EnableKeyword("_FLIPBOOKBLENDING_ON"); else m.DisableKeyword("_FLIPBOOKBLENDING_ON");
        m.SetShaderPassEnabled("DepthOnly", false);
        m.SetShaderPassEnabled("ShadowCaster", false);
        EditorUtility.SetDirty(m);
        return m;
    }

    static ParticleSystem PS(string nombre, Transform padre, Material mat, int max)
    {
        GameObject go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 2f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = max;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    static ParticleSystem.MinMaxCurve Rango(float a, float b) => new ParticleSystem.MinMaxCurve(a, b);

    static ParticleSystem.MinMaxGradient Grad(params (float t, Color c)[] cs)
    {
        var g = new Gradient();
        var ck = new List<GradientColorKey>();
        var ak = new List<GradientAlphaKey>();
        foreach (var (t, c) in cs) { ck.Add(new GradientColorKey(c, t)); ak.Add(new GradientAlphaKey(c.a, t)); }
        g.SetKeys(ck.ToArray(), ak.ToArray());
        return new ParticleSystem.MinMaxGradient(g);
    }

    static ParticleSystem.MinMaxCurve Curva(params (float t, float v)[] ks)
    {
        var c = new AnimationCurve();
        foreach (var (t, v) in ks) c.AddKey(t, v);
        return new ParticleSystem.MinMaxCurve(1f, c);
    }

    static void Flipbook(ParticleSystem ps)
    {
        var ts = ps.textureSheetAnimation;
        ts.enabled = true;
        ts.mode = ParticleSystemAnimationMode.Grid;
        ts.numTilesX = 8;
        ts.numTilesY = 8;
        ts.animation = ParticleSystemAnimationType.WholeSheet;
        ts.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0, 1, 1));
        ts.cycleCount = 1;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend
        });
    }

    static void Forma(ParticleSystem ps, float radio, float angulo)
    {
        var sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.radius = radio;
        sh.angle = angulo;
        sh.rotation = new Vector3(-90f, 0f, 0f);
        sh.radiusThickness = 1f;
    }

    public static GameObject CrearPrefabFuego()
    {
        Texture2D tFuego = Tex("T_FuegoFlipbook");
        Texture2D tHumo = Tex("T_HumoFlipbook");
        Texture2D tResp = Tex("T_Resplandor");
        Texture2D tChispa = Tex("T_Chispa");
        Texture2D tQuem = Tex("T_Quemado");
        Material mLlama = MatParticula("VFX_Llama", tFuego, true, true);
        Material mHumo = MatParticula("VFX_Humo", tHumo, false, true);
        Material mResp = MatParticula("VFX_Resplandor", tResp, true, false);
        Material mChispa = MatParticula("VFX_Chispa", tChispa, true, false);
        Material mQuem = MatParticula("VFX_Quemado", tQuem, false, false);

        GameObject raiz = new GameObject("FuegoPremium");
        BoxCollider bc = raiz.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = new Vector3(1.2f, 1.5f, 1.2f);
        bc.center = new Vector3(0f, 0.75f, 0f);
        AudioSource au = raiz.AddComponent<AudioSource>();
        au.playOnAwake = false;
        au.loop = true;
        au.spatialBlend = 1f;
        au.volume = 0.9f;

        // ---- Llamas (sistema principal; los demás son hijos y se encienden/apagan con él)
        ParticleSystem llamas = PS("Llamas", raiz.transform, mLlama, 120);
        {
            var m = llamas.main;
            m.startLifetime = Rango(0.75f, 1.25f);
            m.startSpeed = Rango(0.25f, 0.8f);
            m.startSize = Rango(0.75f, 1.45f);
            m.startRotation = Rango(-0.25f, 0.25f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1.6f, 1.05f, 0.75f, 1f), new Color(1.9f, 0.85f, 0.45f, 1f));
            var em = llamas.emission; em.rateOverTime = 42f;
            Forma(llamas, 0.38f, 6f);
            var vol = llamas.velocityOverLifetime; vol.enabled = true; vol.space = ParticleSystemSimulationSpace.Local;
            vol.x = Rango(0f, 0f); vol.y = Rango(0.35f, 0.9f); vol.z = Rango(0f, 0f);
            var col = llamas.colorOverLifetime; col.enabled = true;
            col.color = Grad((0f, new Color(1f, 0.9f, 0.7f, 0f)), (0.12f, new Color(1f, 0.85f, 0.6f, 1f)), (0.6f, new Color(1f, 0.55f, 0.25f, 0.9f)), (1f, new Color(0.7f, 0.2f, 0.05f, 0f)));
            var sol = llamas.sizeOverLifetime; sol.enabled = true;
            sol.size = Curva((0f, 0.55f), (0.35f, 1f), (1f, 0.75f));
            var nz = llamas.noise; nz.enabled = true; nz.strength = 0.35f; nz.frequency = 1.3f; nz.scrollSpeed = 0.9f; nz.quality = ParticleSystemNoiseQuality.Medium;
            Flipbook(llamas);
            var r = llamas.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Billboard; r.sortingFudge = -2f; r.maxParticleSize = 1.5f;
        }

        // ---- Núcleo incandescente en la base
        ParticleSystem nucleo = PS("Nucleo", llamas.transform, mLlama, 60);
        {
            var m = nucleo.main;
            m.startLifetime = Rango(0.35f, 0.6f);
            m.startSpeed = Rango(0.15f, 0.45f);
            m.startSize = Rango(0.4f, 0.75f);
            m.startRotation = Rango(-0.3f, 0.3f);
            m.startColor = new Color(2.6f, 1.7f, 1.1f, 1f);
            var em = nucleo.emission; em.rateOverTime = 34f;
            Forma(nucleo, 0.3f, 4f);
            var col = nucleo.colorOverLifetime; col.enabled = true;
            col.color = Grad((0f, new Color(1f, 1f, 1f, 0f)), (0.15f, new Color(1f, 0.95f, 0.8f, 1f)), (1f, new Color(1f, 0.5f, 0.15f, 0f)));
            Flipbook(nucleo);
            nucleo.GetComponent<ParticleSystemRenderer>().sortingFudge = -3f;
        }

        // ---- Brasas / chispas
        ParticleSystem brasas = PS("Brasas", llamas.transform, mChispa, 120);
        {
            var m = brasas.main;
            m.startLifetime = Rango(1.2f, 2.6f);
            m.startSpeed = Rango(1.2f, 3.2f);
            m.startSize = Rango(0.018f, 0.05f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(5f, 2.2f, 0.6f, 1f), new Color(4f, 1.2f, 0.25f, 1f));
            m.gravityModifier = -0.12f;
            var em = brasas.emission; em.rateOverTime = 16f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0.5f, 4, 10, 6, 0.7f) });
            Forma(brasas, 0.45f, 22f);
            var col = brasas.colorOverLifetime; col.enabled = true;
            col.color = Grad((0f, new Color(1f, 1f, 1f, 1f)), (0.7f, new Color(1f, 0.6f, 0.3f, 0.9f)), (1f, new Color(0.6f, 0.15f, 0.05f, 0f)));
            var sol = brasas.sizeOverLifetime; sol.enabled = true; sol.size = Curva((0f, 1f), (1f, 0.2f));
            var nz = brasas.noise; nz.enabled = true; nz.strength = 1.4f; nz.frequency = 1.8f; nz.scrollSpeed = 1.2f;
            var r = brasas.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.05f; r.lengthScale = 1.6f;
        }

        // ---- Resplandor naranja en el piso
        ParticleSystem resp = PS("Resplandor", llamas.transform, mResp, 12);
        {
            resp.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            var m = resp.main;
            m.startLifetime = Rango(0.35f, 0.6f);
            m.startSpeed = 0f;
            m.startSize = Rango(3.2f, 4f);
            m.startRotation = Rango(0f, 6.28f);
            m.startColor = new Color(1.4f, 0.45f, 0.1f, 0.32f);
            m.simulationSpace = ParticleSystemSimulationSpace.Local;
            var em = resp.emission; em.rateOverTime = 14f;
            var sh = resp.shape; sh.enabled = false;
            var col = resp.colorOverLifetime; col.enabled = true;
            col.color = Grad((0f, new Color(1f, 1f, 1f, 0f)), (0.5f, new Color(1f, 1f, 1f, 1f)), (1f, new Color(1f, 1f, 1f, 0f)));
            resp.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        }

        // ---- Humo negro y espeso (choca con el techo y se desparrama)
        ParticleSystem humo = PS("Humo", raiz.transform, mHumo, 90);
        {
            humo.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            var m = humo.main;
            m.startLifetime = Rango(5f, 8f);
            m.startSpeed = Rango(0.5f, 1.1f);
            m.startSize = Rango(0.9f, 1.6f);
            m.startRotation = Rango(0f, 6.28f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.16f, 0.15f, 0.14f, 0.85f), new Color(0.09f, 0.085f, 0.08f, 0.9f));
            var em = humo.emission; em.rateOverTime = 11f;
            Forma(humo, 0.35f, 14f);
            var vol = humo.velocityOverLifetime; vol.enabled = true; vol.space = ParticleSystemSimulationSpace.World;
            vol.x = Rango(-0.15f, 0.15f); vol.y = Rango(0.25f, 0.5f); vol.z = Rango(-0.15f, 0.15f);
            var rol = humo.rotationOverLifetime; rol.enabled = true; rol.z = Rango(-0.35f, 0.35f);
            var col = humo.colorOverLifetime; col.enabled = true;
            col.color = Grad((0f, new Color(1.6f, 0.75f, 0.35f, 0f)), (0.08f, new Color(1.2f, 0.7f, 0.45f, 0.85f)), (0.3f, new Color(1f, 1f, 1f, 0.8f)), (0.8f, new Color(1.25f, 1.25f, 1.25f, 0.45f)), (1f, new Color(1.4f, 1.4f, 1.4f, 0f)));
            var sol = humo.sizeOverLifetime; sol.enabled = true; sol.size = Curva((0f, 0.5f), (0.4f, 1.4f), (1f, 2.6f));
            var nz = humo.noise; nz.enabled = true; nz.strength = 0.35f; nz.frequency = 0.35f; nz.scrollSpeed = 0.25f;
            var co = humo.collision; co.enabled = true; co.type = ParticleSystemCollisionType.World; co.mode = ParticleSystemCollisionMode.Collision3D;
            co.dampen = 0.6f; co.bounce = 0f; co.lifetimeLoss = 0f; co.radiusScale = 0.35f; co.quality = ParticleSystemCollisionQuality.Medium;
            Flipbook(humo);
            var r = humo.GetComponent<ParticleSystemRenderer>(); r.sortMode = ParticleSystemSortMode.OldestInFront; r.sortingFudge = 2f;
        }

        // ---- Mancha de quemado en el piso (queda aunque el fuego se apague)
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "Quemado";
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(raiz.transform, false);
        q.transform.localPosition = new Vector3(0f, 0.012f, 0f);
        q.transform.localRotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
        q.transform.localScale = Vector3.one * 2.4f;
        var qr = q.GetComponent<MeshRenderer>(); qr.sharedMaterial = mQuem; qr.shadowCastingMode = ShadowCastingMode.Off;

        // ---- Luz que titila (la anima Fuego.cs)
        GameObject gl = new GameObject("LuzFuego");
        gl.transform.SetParent(raiz.transform, false);
        gl.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        Light l = gl.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.48f, 0.14f);
        l.range = 7f;
        l.intensity = 4f;
        l.shadows = LightShadows.None;

        Fuego f = raiz.AddComponent<Fuego>();
        var so = new SerializedObject(f);
        so.FindProperty("llamas").objectReferenceValue = llamas;
        so.FindProperty("humo").objectReferenceValue = humo;
        so.FindProperty("luz").objectReferenceValue = l;
        so.FindProperty("sonido").objectReferenceValue = au;
        so.FindProperty("intensidadLuz").floatValue = 7f;
        so.FindProperty("velocidadParpadeo").floatValue = 11f;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(raiz, PREFAB);
        Object.DestroyImmediate(raiz);
        return prefab;
    }
}
