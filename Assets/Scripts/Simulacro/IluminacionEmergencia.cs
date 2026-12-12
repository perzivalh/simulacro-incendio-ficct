using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Iluminación del edificio. Amplía LucesAlarma de clase:
// al empezar la emergencia se corta la luz normal (con un parpadeo) y quedan solo
// las luces de emergencia y las balizas rojas que laten.
public class IluminacionEmergencia : MonoBehaviour
{
    public List<Light> lucesNormales = new List<Light>();
    public List<Renderer> panelesNormales = new List<Renderer>();   // plafones con emisión
    public List<Light> lucesEmergencia = new List<Light>();         // bloques autónomos blancos
    public List<Light> balizas = new List<Light>();                 // rojas, laten con la alarma
    public List<Renderer> panelesBaliza = new List<Renderer>();
    public Volume volumenPost;
    public float intensidadBaliza = 1.5f;

    bool emergencia;
    ColorAdjustments ajustes;
    Vignette vineta;
    MaterialPropertyBlock mpb;

    void Start()
    {
        mpb = new MaterialPropertyBlock();
        foreach (Light l in lucesEmergencia) l.enabled = false;
        foreach (Light l in balizas) l.enabled = false;
        if (volumenPost != null && volumenPost.profile != null)
        {
            volumenPost.profile.TryGet(out ajustes);
            volumenPost.profile.TryGet(out vineta);
        }
        GestorSimulacro.I.AlIniciarEmergencia += () => StartCoroutine(CorteDeLuz());
    }

    IEnumerator CorteDeLuz()
    {
        // Parpadeo antes del corte.
        for (int i = 0; i < 5; i++)
        {
            Encender(lucesNormales, panelesNormales, i % 2 == 1);
            yield return new WaitForSeconds(Random.Range(0.05f, 0.18f));
        }
        Encender(lucesNormales, panelesNormales, false);
        yield return new WaitForSeconds(0.6f);

        emergencia = true;
        // Sin luz de red el edificio queda en penumbra: baja la luz ambiente.
        RenderSettings.ambientSkyColor *= 0.35f;
        RenderSettings.ambientEquatorColor *= 0.35f;
        RenderSettings.ambientGroundColor *= 0.35f;
        foreach (Light l in lucesEmergencia) { l.enabled = true; l.intensity *= 0.75f; }
        foreach (Light l in balizas) l.enabled = true;
    }

    void Encender(List<Light> luces, List<Renderer> paneles, bool on)
    {
        foreach (Light l in luces) if (l != null) l.enabled = on;
        foreach (Renderer r in paneles)
        {
            if (r == null) continue;
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_EmissionColor", on ? Color.white * 2.2f : Color.black);
            r.SetPropertyBlock(mpb);
        }
    }

    void Update()
    {
        if (!emergencia) return;

        float latido = Mathf.Pow(Mathf.PingPong(Time.time * 1.6f, 1f), 2f);
        foreach (Light l in balizas) l.intensity = latido * intensidadBaliza;
        foreach (Renderer r in panelesBaliza)
        {
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_EmissionColor", new Color(1f, 0.05f, 0.02f) * (0.3f + latido * 6f));
            r.SetPropertyBlock(mpb);
        }

        if (ajustes != null)
        {
            ajustes.colorFilter.overrideState = true;
            ajustes.colorFilter.value = Color.Lerp(new Color(1f, 0.96f, 0.94f), new Color(1f, 0.88f, 0.86f), latido * 0.5f);
        }
        if (vineta != null)
        {
            SaludJugador s = GestorSimulacro.I.jugador != null ? GestorSimulacro.I.jugador.GetComponent<SaludJugador>() : null;
            float dano = s != null ? 1f - s.Vida / s.VidaMaxima : 0f;
            vineta.intensity.overrideState = true;
            vineta.intensity.value = Mathf.Lerp(0.3f, 0.55f, dano) + latido * 0.05f;
            vineta.color.overrideState = true;
            vineta.color.value = Color.Lerp(Color.black, new Color(0.4f, 0f, 0f), dano);
        }
    }
}
