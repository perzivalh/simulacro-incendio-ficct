using UnityEngine;

// Niebla global que representa el humo que respira el jugador.
// Ampliado: la densidad sigue al humo real alrededor del jugador (SaludJugador.HumoActual),
// así al agacharse por debajo de la capa la vista se aclara.
public class HumoAmbiente : MonoBehaviour
{
    [SerializeField] Color colorHumo = new Color(0.22f, 0.21f, 0.2f);
    [SerializeField] float densidadBase = 0.004f;
    [SerializeField] float densidadMaxima = 0.22f;

    SaludJugador salud;
    float densidad;

    void Start()
    {
        salud = FindFirstObjectByType<SaludJugador>();
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = colorHumo;
        RenderSettings.fogDensity = densidadBase;
    }

    // Compatibilidad con la escena de clase (evento del GestorEmergencia).
    public void Activar()
    {
        RenderSettings.fog = true;
    }

    void Update()
    {
        float objetivo = densidadBase;
        if (salud != null)
        {
            objetivo = Mathf.Lerp(densidadBase, densidadMaxima, salud.HumoActual * salud.HumoActual);
        }
        densidad = Mathf.Lerp(densidad, objetivo, Time.deltaTime * 2f);
        RenderSettings.fogDensity = densidad;
        RenderSettings.fogColor = colorHumo;
    }
}
