using UnityEngine;
using UnityEngine.InputSystem;

// Extintor: el jugador lo recoge con E y lo usa manteniendo el clic izquierdo.
// Lanza un raycast desde la cámara (y un cono alrededor) y un chorro de partículas;
// los fuegos pequeños pierden resistencia hasta apagarse, los grandes no.
public class Extintor : MonoBehaviour, IInteractuable
{
    [Header("Recogida")]
    public GameObject modeloEnElSuelo;   // el que está en el gabinete
    public GameObject modeloEnMano;      // hijo de la cámara, apagado al inicio

    [Header("Uso")]
    public float alcance = 6.5f;
    public float potencia = 45f;         // resistencia que quita por segundo
    public float cargaSegundos = 16f;
    public ParticleSystem chorro;
    public AudioSource sonidoChorro;

    bool enMano;
    float carga;
    float proximoAviso;
    Transform camara;
    Fuego[] fuegos = new Fuego[0];
    float proximaBusqueda;

    public static bool disparoGuiado;   // lo usa el modo guiado
    public bool EnMano => enMano;
    public float Carga01 => carga / cargaSegundos;

    void Awake()
    {
        carga = cargaSegundos;
        if (modeloEnMano != null) modeloEnMano.SetActive(false);
        if (sonidoChorro != null && sonidoChorro.clip == null) sonidoChorro.clip = SintetizadorAudio.Chorro();
    }

    void OnEnable() { Interaccion.Registrar(this); }
    void OnDisable() { Interaccion.Quitar(this); }

    public bool PuedeInteractuar => !enMano;
    public string TextoInteraccion => "[E] Tomar extintor";
    public Vector3 PosicionInteraccion => modeloEnElSuelo != null ? modeloEnElSuelo.transform.position + Vector3.up * 0.4f : transform.position;

    public void Interactuar(Interaccion quien)
    {
        enMano = true;
        camara = quien.Jugador.Camara;
        if (modeloEnElSuelo != null) modeloEnElSuelo.SetActive(false);
        if (modeloEnMano != null) modeloEnMano.SetActive(true);
        HUD.I?.Toast("Extintor listo: mantené CLIC IZQUIERDO apuntando a la base del fuego");
    }

    void Update()
    {
        if (!enMano || camara == null) return;
        if (GestorSimulacro.I.Estado == EstadoSimulacro.Terminado) { Detener(); return; }

        bool disparando = ((Mouse.current != null && Mouse.current.leftButton.isPressed) || disparoGuiado) && carga > 0f;
        if (!disparando)
        {
            Detener();
            return;
        }

        carga = Mathf.Max(0f, carga - Time.deltaTime);
        if (chorro != null && !chorro.isEmitting) chorro.Play();
        if (sonidoChorro != null && !sonidoChorro.isPlaying) sonidoChorro.Play();

        if (Time.time > proximaBusqueda)
        {
            fuegos = FindObjectsByType<Fuego>(FindObjectsSortMode.None);
            proximaBusqueda = Time.time + 0.5f;
        }

        // Raycast central: si choca con algo antes, el chorro se corta ahí.
        float distanciaLibre = alcance;
        if (Physics.Raycast(camara.position, camara.forward, out RaycastHit hit, alcance, ~0, QueryTriggerInteraction.Ignore))
        {
            distanciaLibre = hit.distance + 1.2f;
        }

        foreach (Fuego f in fuegos)
        {
            if (f == null || !f.Encendido) continue;
            Vector3 centro = f.transform.position + Vector3.up * 0.4f;
            Vector3 d = centro - camara.position;
            float dist = d.magnitude;
            if (dist > distanciaLibre) continue;
            float angulo = Vector3.Angle(camara.forward, d);
            if (angulo > 14f + 10f / Mathf.Max(1f, dist)) continue;

            if (!f.Apagar(potencia * Time.deltaTime) && Time.time > proximoAviso)
            {
                proximoAviso = Time.time + 3f;
                HUD.I?.Anunciar("¡Fuego demasiado grande!", "Un extintor no alcanza. No te arriesgues: evacuá.", 3f);
            }
        }

        if (carga <= 0f)
        {
            HUD.I?.Toast("El extintor se vació");
        }
    }

    void Detener()
    {
        if (chorro != null && chorro.isEmitting) chorro.Stop();
        if (sonidoChorro != null && sonidoChorro.isPlaying) sonidoChorro.Stop();
    }
}
