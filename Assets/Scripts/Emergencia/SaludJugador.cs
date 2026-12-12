using UnityEngine;

// La vida del jugador. Ampliada para el parcial:
// - Fuego: si lo toca se prende y pierde vida un rato (como en clase).
// - Humo: cada capa de humo le resta vida por segundo; de pie pierde mucho más que agachado.
// - Si llega a 0, el simulacro termina en fracaso.
public class SaludJugador : MonoBehaviour
{
    [Header("Vida")]
    [SerializeField] float vidaMaxima = 100f;
    [SerializeField] float danoPorSegundo = 20f;     // por fuego
    [SerializeField] float segundosEnLlamas = 2f;    // sigue ardiendo un rato después de salir del fuego
    [SerializeField] float regeneracion = 1.5f;      // por segundo, fuera de peligro

    [Header("Referencias")]
    [SerializeField] ControladorPrimeraPersona controlador;
    [SerializeField] AudioSource sonidoQuemadura;
    [SerializeField] AudioSource sonidoTos;

    float vida;
    float tiempoEnLlamas;
    float danoHumoEsteCuadro;
    float ultimoPeligro;

    public static float vidaMinima;
    public float Vida => vida;
    public float VidaMaxima => vidaMaxima;
    public bool Ardiendo => tiempoEnLlamas > 0f;
    public float HumoActual { get; private set; }   // 0..1 para el efecto visual
    public bool Derrotado { get; private set; }

    void Awake()
    {
        vida = vidaMaxima;
        if (controlador == null) controlador = GetComponent<ControladorPrimeraPersona>();
        if (sonidoTos != null && sonidoTos.clip == null) sonidoTos.clip = SintetizadorAudio.Tos();
    }

    // La llama el fuego en cada cuadro mientras el jugador lo toca.
    public void Prender()
    {
        tiempoEnLlamas = segundosEnLlamas;
    }

    // La llaman las capas de humo: dps ya calculado según si está de pie o agachado.
    public void RecibirHumo(float danoPorSegundoHumo, float densidad)
    {
        danoHumoEsteCuadro = Mathf.Max(danoHumoEsteCuadro, danoPorSegundoHumo);
        HumoActual = Mathf.Max(HumoActual, densidad);
    }

    void LateUpdate()
    {
        if (Derrotado || GestorSimulacro.I == null || GestorSimulacro.I.Estado == EstadoSimulacro.Terminado)
        {
            danoHumoEsteCuadro = 0f;
            return;
        }

        float dano = danoHumoEsteCuadro;
        if (Ardiendo)
        {
            tiempoEnLlamas -= Time.deltaTime;
            dano += danoPorSegundo;
        }

        if (dano > 0f)
        {
            // Time.deltaTime son los segundos desde el cuadro anterior:
            // multiplicar por él hace que se pierda "dano" en cada segundo.
            vida -= dano * Time.deltaTime;
            if (vidaMinima > 0f) vida = Mathf.Max(vida, vidaMinima);   // modo guiado: el recorrido no puede morir
            ultimoPeligro = Time.time;
            if (vida <= 0f)
            {
                Perder();
            }
        }
        else if (Time.time - ultimoPeligro > 4f)
        {
            vida = Mathf.Min(vidaMaxima, vida + regeneracion * Time.deltaTime);
        }

        ActualizarSonidos(danoHumoEsteCuadro > 0f);
        HumoActual = Mathf.MoveTowards(HumoActual, 0f, Time.deltaTime * 0.5f);
        danoHumoEsteCuadro = 0f;
    }

    void ActualizarSonidos(bool enHumo)
    {
        if (sonidoQuemadura != null)
        {
            if (Ardiendo && !sonidoQuemadura.isPlaying) sonidoQuemadura.Play();
            else if (!Ardiendo && sonidoQuemadura.isPlaying) sonidoQuemadura.Stop();
        }
        if (sonidoTos != null && enHumo && !sonidoTos.isPlaying && Random.value < 0.01f)
        {
            sonidoTos.pitch = Random.Range(0.9f, 1.15f);
            sonidoTos.Play();
        }
    }

    void Perder()
    {
        Derrotado = true;
        vida = 0f;
        if (sonidoQuemadura != null) sonidoQuemadura.Stop();
        Debug.Log("El jugador no sobrevivió.");
        GestorSimulacro.I.Terminar(false, Ardiendo ? "Te alcanzaron las llamas." : "Inhalaste demasiado humo. Recordá: agachado se respira mejor.");
    }
}
