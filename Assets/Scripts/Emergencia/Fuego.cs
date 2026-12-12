using UnityEngine;
using UnityEngine.AI;

// Un foco de fuego. Está apagado hasta que el GestorFuego lo enciende.
// Ampliado para el parcial:
// - Fuego pequeño: se apaga con el extintor (Apagar), pero si nadie lo apaga crece y se vuelve grande.
// - Fuego grande: no se puede apagar, bloquea el paso (NavMeshObstacle con carve) y obliga a evacuar.
// - Quema al jugador que se acerca (distancia, sin depender de triggers).
public class Fuego : MonoBehaviour
{
    [Header("Partes del fuego")]
    [SerializeField] ParticleSystem llamas;
    [SerializeField] ParticleSystem humo;
    [SerializeField] Light luz;
    [SerializeField] AudioSource sonido;

    [Header("Luz")]
    [SerializeField] float intensidadLuz = 3f;
    [SerializeField] float velocidadParpadeo = 8f;

    [Header("Comportamiento")]
    public bool grande;
    public float resistencia = 100f;        // "vida" del fuego pequeño frente al extintor
    public float segundosParaCrecer = 40f;  // si no se apaga en este tiempo, pasa a ser grande
    public float escalaPequeno = 0.7f;
    public float escalaGrande = 1.8f;
    public float radioQuemadura = 1.1f;

    bool encendido;
    bool apagado;
    float momentoEncendido;
    float resistenciaInicial;
    float escalaActual;
    NavMeshObstacle obstaculo;
    SaludJugador jugador;

    public bool Encendido => encendido && !apagado;
    public bool EsGrande => grande;

    void Awake()
    {
        if (luz != null) luz.enabled = false;
        resistenciaInicial = resistencia;

        // Para poder escalar el fuego entero, las partículas heredan la escala del objeto.
        foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.playOnAwake = false;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        obstaculo = GetComponent<NavMeshObstacle>();
        if (obstaculo == null) obstaculo = gameObject.AddComponent<NavMeshObstacle>();
        obstaculo.shape = NavMeshObstacleShape.Capsule;
        obstaculo.radius = 0.6f;
        obstaculo.height = 2f;
        obstaculo.center = Vector3.up;
        obstaculo.carving = true;
        obstaculo.carveOnlyStationary = false;
        obstaculo.enabled = false;

        foreach (Collider c in GetComponentsInChildren<Collider>()) c.isTrigger = true;
        transform.localScale = Vector3.one * 0.01f;
    }

    void Start()
    {
        jugador = FindFirstObjectByType<SaludJugador>();
    }

    // La llama el GestorFuego cuando el fuego aparece en esta zona.
    public void Encender()
    {
        if (encendido) return;
        encendido = true;
        momentoEncendido = Time.time;
        escalaActual = 0.05f;
        if (llamas != null) llamas.Play();
        if (humo != null) humo.Play();
        if (luz != null) luz.enabled = true;
        if (sonido != null)
        {
            if (sonido.clip == null && GestorSimulacro.I != null) sonido.clip = GestorSimulacro.I.sonidoFuego;
            sonido.loop = true;
            sonido.spatialBlend = 1f;
            sonido.maxDistance = 18f;
            sonido.rolloffMode = AudioRolloffMode.Linear;
            sonido.Play();
        }
        if (grande) VolverseGrande();
    }

    void VolverseGrande()
    {
        grande = true;
        obstaculo.radius = 0.75f;
        obstaculo.enabled = true;
        radioQuemadura = 1.6f;
    }

    // La llama el extintor. Devuelve false si el fuego es demasiado grande.
    public bool Apagar(float cantidad)
    {
        if (!Encendido) return true;
        if (grande) return false;

        resistencia -= cantidad;
        if (resistencia <= 0f)
        {
            Extinguir();
        }
        return true;
    }

    void Extinguir()
    {
        apagado = true;
        if (llamas != null) llamas.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (humo != null)
        {
            var em = humo.emission;
            em.rateOverTimeMultiplier *= 0.4f;
            Invoke(nameof(PararHumo), 4f);
        }
        if (luz != null) luz.enabled = false;
        if (sonido != null) sonido.Stop();
        obstaculo.enabled = false;
        GestorSimulacro.I?.CumplirMision("extintor", "fuego apagado");
        HUD.I?.Toast("¡Fuego apagado!");
    }

    void PararHumo()
    {
        if (humo != null) humo.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    void Update()
    {
        if (!encendido || apagado)
        {
            return;
        }

        float vivo = Time.time - momentoEncendido;
        if (!grande && vivo > segundosParaCrecer)
        {
            VolverseGrande();
        }

        // El fuego crece: pequeño según cuánto le queda de resistencia, grande hasta su escala máxima.
        float objetivo = grande ? escalaGrande : escalaPequeno * Mathf.Lerp(0.45f, 1f, resistencia / resistenciaInicial) * Mathf.Lerp(0.8f, 1.15f, vivo / segundosParaCrecer);
        escalaActual = Mathf.MoveTowards(escalaActual, objetivo, Time.deltaTime * 0.35f);
        transform.localScale = Vector3.one * escalaActual;

        // PerlinNoise da números entre 0 y 1 que cambian suave: la luz titila como una llama.
        if (luz != null)
        {
            float ruido = Mathf.PerlinNoise(Time.time * velocidadParpadeo, transform.position.x);
            luz.intensity = intensidadLuz * escalaActual * (0.6f + 0.4f * ruido);
            luz.range = 4f + 4f * escalaActual;
        }

        // Quema al jugador si está cerca y en el mismo piso.
        if (jugador != null)
        {
            Vector3 d = jugador.transform.position - transform.position;
            float alto = d.y;
            d.y = 0f;
            if (alto > -1f && alto < 2f && d.magnitude < radioQuemadura * Mathf.Max(0.6f, escalaActual))
            {
                jugador.Prender();
            }
        }
    }
}
