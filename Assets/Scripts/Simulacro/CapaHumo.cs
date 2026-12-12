using UnityEngine;

// Capa de humo de un piso: el humo caliente se junta en el techo y va bajando con el tiempo.
// Si los ojos del jugador quedan dentro de la capa (de pie) pierde mucha vida;
// agachado respira por debajo y pierde mucho menos.
public class CapaHumo : MonoBehaviour
{
    [Header("Zona del piso")]
    public Bounds zona;                // volumen del piso (en mundo)
    public float alturaTecho = 3.3f;   // relativa al suelo del piso
    public float alturaMinima = 1.15f; // hasta dónde baja la capa como máximo

    [Header("Tiempos")]
    public float segundoInicio = 0f;   // tras el inicio del fuego
    public float segundosHastaMaximo = 120f;
    public float multiplicadorVelocidad = 1f; // la puerta cortafuego cerrada lo reduce

    [Header("Daño (por segundo, a densidad máxima)")]
    public float danoDePie = 9f;
    public float danoAgachado = 1.5f;

    [Header("Visual")]
    public Transform visual;           // caja de humo semitransparente, pivote arriba
    public Renderer rendererVisual;

    bool activa;
    float progreso;                    // 0..1
    SaludJugador salud;
    ControladorPrimeraPersona jugador;
    Material mat;
    Color colorBase;

    public float Densidad => progreso;
    public float AlturaInferiorMundo => zona.min.y + Mathf.Lerp(alturaTecho, alturaMinima, progreso);

    void Start()
    {
        salud = FindFirstObjectByType<SaludJugador>();
        jugador = FindFirstObjectByType<ControladorPrimeraPersona>();
        if (rendererVisual != null)
        {
            mat = rendererVisual.material;
            colorBase = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.gray;
            rendererVisual.enabled = false;
        }
    }

    public void Activar()
    {
        activa = true;
        if (rendererVisual != null) rendererVisual.enabled = true;
    }

    void Update()
    {
        if (!activa) return;
        if (GestorSimulacro.I != null && GestorSimulacro.I.Estado == EstadoSimulacro.Terminado) return;

        progreso = Mathf.Clamp01(progreso + Time.deltaTime / segundosHastaMaximo * multiplicadorVelocidad);

        // Visual: la caja crece hacia abajo desde el techo.
        if (visual != null)
        {
            float espesor = Mathf.Max(0.05f, alturaTecho - Mathf.Lerp(alturaTecho, alturaMinima, progreso));
            Vector3 s = visual.localScale;
            s.y = espesor;
            visual.localScale = s;
        }
        if (mat != null)
        {
            Color c = colorBase;
            c.a = Mathf.Lerp(0.25f, colorBase.a, progreso);
            mat.SetColor("_BaseColor", c);
            Vector2 off = new Vector2(Time.time * 0.02f, Time.time * 0.013f);
            mat.SetTextureOffset("_BaseMap", off);
        }

        // Daño al jugador.
        if (salud == null || jugador == null) return;
        Vector3 p = jugador.transform.position;
        if (!zona.Contains(p + Vector3.up * 0.2f)) return;

        float ojos = jugador.Camara.position.y;
        float d = Mathf.SmoothStep(0f, 1f, progreso);
        if (ojos > AlturaInferiorMundo)
        {
            salud.RecibirHumo(danoDePie * Mathf.Max(0.25f, d), 0.35f + 0.65f * d);
        }
        else if (progreso > 0.15f)
        {
            salud.RecibirHumo(danoAgachado * d, 0.2f * d);
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.4f, 0.4f, 0.6f);
        Gizmos.DrawWireCube(zona.center, zona.size);
    }
}
