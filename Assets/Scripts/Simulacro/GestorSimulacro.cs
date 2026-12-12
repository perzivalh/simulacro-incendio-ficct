using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum EstadoSimulacro { Clase, FuegoSinAlarma, Emergencia, Terminado }

[Serializable]
public class Mision
{
    public string id;
    public string titulo;
    public bool cumplida;
    public bool fallida;
    public string detalle;
}

// Cerebro del simulacro: controla la línea de tiempo (clase → fuego → alarma → derrumbe),
// las misiones, el conteo de personas y la pantalla de resultados.
public class GestorSimulacro : MonoBehaviour
{
    public static GestorSimulacro I { get; private set; }

    [Header("Línea de tiempo (segundos)")]
    public float segundosDeClase = 22f;          // actividad normal antes de que empiece el fuego
    public float segundosAlarmaAutomatica = 30f; // si nadie toca el pulsador, el detector la dispara
    public float segundosHastaDerrumbe = 70f;    // tras la alarma, cae el techo de la salida principal
    public float segundosLimite = 420f;          // tras la alarma, el edificio queda inhabitable

    [Header("Recursos compartidos")]
    public GameObject prefabFuego;
    public Material materialHumoParticulas;
    public AudioClip sonidoAlarma;
    public AudioClip sonidoFuego;

    [Header("Escena")]
    public ControladorPrimeraPersona jugador;
    public Transform puntoEncuentro;
    public Bounds zonaEncuentro = new Bounds(new Vector3(24f, 1f, -18f), new Vector3(22f, 6f, 14f));
    public Bounds limitesEscenario = new Bounds(new Vector3(24f, 10f, -4f), new Vector3(90f, 40f, 70f));

    public EstadoSimulacro Estado { get; private set; } = EstadoSimulacro.Clase;
    public float TiempoDesdeAlarma => Estado >= EstadoSimulacro.Emergencia ? Time.time - momentoAlarma : 0f;
    public float TiempoEvacuacion { get; private set; }
    public bool RutaBloqueada { get; private set; }
    public bool Exito { get; private set; }
    public string MotivoFinal { get; private set; } = "";

    public int Salvados { get; private set; }
    public int TotalParaSalvar { get; set; }
    public int Evacuados { get; private set; }
    public int TotalPersonas { get; set; }
    public int Victimas { get; private set; }

    public readonly List<Mision> misiones = new List<Mision>();

    public event Action AlIniciarFuego;
    public event Action AlIniciarEmergencia;
    public event Action AlBloquearRuta;
    public event Action AlTerminar;

    float momentoAlarma;
    float momentoFuego;
    AudioSource fuenteAlarma;
    Vector3 inicioJugador;

    void Awake()
    {
        I = this;
        Time.timeScale = 1f;
        misiones.Add(new Mision { id = "evacuar", titulo = "Llegar al punto de encuentro (patio)" });
        misiones.Add(new Mision { id = "salvar", titulo = "Rescatar personas atrapadas o heridas (E)" });
        misiones.Add(new Mision { id = "pulsador", titulo = "Activar el pulsador de alarma" });
        misiones.Add(new Mision { id = "puerta", titulo = "Cerrar la puerta cortafuego del laboratorio" });
        misiones.Add(new Mision { id = "extintor", titulo = "Apagar un fuego pequeño con el extintor" });

        fuenteAlarma = gameObject.AddComponent<AudioSource>();
        fuenteAlarma.clip = sonidoAlarma;
        fuenteAlarma.loop = true;
        fuenteAlarma.volume = 0.35f;
        fuenteAlarma.spatialBlend = 0f;
    }

    void Start()
    {
        if (jugador != null) inicioJugador = jugador.transform.position;
        StartCoroutine(LineaDeTiempo());
        HUD.I?.Anunciar("FICCT · UAGRM — 18:45", "Clase de Sistemas Operativos, 2do piso. Explorá con WASD, mirá con el ratón. Tecla G: modo guiado.", 6f);
    }

    IEnumerator LineaDeTiempo()
    {
        yield return new WaitForSeconds(segundosDeClase);
        IniciarFuego();

        float limite = Time.time + segundosAlarmaAutomatica;
        while (Estado == EstadoSimulacro.FuegoSinAlarma && Time.time < limite)
        {
            yield return null;
        }
        if (Estado == EstadoSimulacro.FuegoSinAlarma)
        {
            Mision m = Buscar("pulsador");
            m.fallida = true;
            m.detalle = "la alarma la disparó el detector, tarde";
            IniciarEmergencia("El detector de humo activó la alarma");
        }

        while (Estado == EstadoSimulacro.Emergencia && TiempoDesdeAlarma < segundosHastaDerrumbe)
        {
            yield return null;
        }
        if (Estado == EstadoSimulacro.Emergencia)
        {
            BloquearRuta();
        }
    }

    public void IniciarFuego()
    {
        if (Estado != EstadoSimulacro.Clase) return;
        Estado = EstadoSimulacro.FuegoSinAlarma;
        momentoFuego = Time.time;
        AlIniciarFuego?.Invoke();
        HUD.I?.Anunciar("¿Olor a quemado?", "Sale humo del laboratorio del 1er piso. Buscá el pulsador de alarma rojo del pasillo.", 6f);
    }

    // Lo llama el pulsador (misión) o el detector automático.
    public void IniciarEmergencia(string motivo)
    {
        if (Estado == EstadoSimulacro.Clase) IniciarFuego();
        if (Estado != EstadoSimulacro.FuegoSinAlarma) return;
        Estado = EstadoSimulacro.Emergencia;
        momentoAlarma = Time.time;
        if (fuenteAlarma.clip != null) fuenteAlarma.Play();
        AlIniciarEmergencia?.Invoke();
        HUD.I?.Anunciar("¡ALARMA DE INCENDIO!", motivo + ". Evacuá hacia el patio. Agachate (C) en el humo.", 6f);
    }

    public void BloquearRuta()
    {
        if (RutaBloqueada) return;
        RutaBloqueada = true;
        AlBloquearRuta?.Invoke();
        if (jugador != null) jugador.Sacudir(1.2f);
        HUD.I?.Anunciar("¡DERRUMBE!", "El ingreso principal (lado oeste) quedó bloqueado. Usá la SALIDA DE EMERGENCIA (lado este).", 7f);
    }

    public Mision Buscar(string id) => misiones.Find(m => m.id == id);

    public void CumplirMision(string id, string detalle = null)
    {
        Mision m = Buscar(id);
        if (m == null || m.cumplida) return;
        m.cumplida = true;
        m.fallida = false;
        if (detalle != null) m.detalle = detalle;
        HUD.I?.Toast("Misión cumplida: " + m.titulo);
    }

    public void RegistrarSalvado(Persona p)
    {
        Salvados++;
        Mision m = Buscar("salvar");
        m.detalle = $"{Salvados}/{TotalParaSalvar}";
        if (Salvados >= TotalParaSalvar) m.cumplida = true;
        HUD.I?.Toast($"{p.nombre} está a salvo ({Salvados}/{TotalParaSalvar})");
    }

    public void RegistrarEvacuado()
    {
        Evacuados++;
    }

    public void RegistrarVictima(Persona p)
    {
        Victimas++;
    }

    void Update()
    {
        if (jugador == null) return;
        Vector3 pos = jugador.transform.position;

        // Red de seguridad heredada de LimiteEscenario: si sale del mapa vuelve al inicio.
        if (!limitesEscenario.Contains(pos))
        {
            jugador.Teletransportar(inicioJugador);
        }

        if (Estado == EstadoSimulacro.Emergencia)
        {
            if (zonaEncuentro.Contains(pos))
            {
                Terminar(true, "Llegaste al punto de encuentro.");
            }
            else if (TiempoDesdeAlarma > segundosLimite)
            {
                Terminar(false, "El fuego tomó el edificio antes de que salieras.");
            }
        }
        else if (Estado == EstadoSimulacro.Terminado)
        {
            Keyboard k = Keyboard.current;
            if (k != null && k.rKey.wasPressedThisFrame) Reiniciar();
        }

        // Atajo de presentación: F1 dispara el fuego/alarma ya.
        if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
        {
            if (Estado == EstadoSimulacro.Clase) IniciarFuego();
            else if (Estado == EstadoSimulacro.FuegoSinAlarma) IniciarEmergencia("Alarma manual (F1)");
        }
    }

    public void Terminar(bool llegoVivo, string motivo)
    {
        if (Estado == EstadoSimulacro.Terminado) return;
        TiempoEvacuacion = Estado >= EstadoSimulacro.Emergencia ? Time.time - momentoAlarma : 0f;
        Estado = EstadoSimulacro.Terminado;

        if (llegoVivo)
        {
            Buscar("evacuar").cumplida = true;
            // Quien venía siguiendo al jugador llega con él.
            foreach (Persona p in FindObjectsByType<Persona>(FindObjectsSortMode.None))
            {
                p.LlegoConElJugador();
            }
        }
        else
        {
            Buscar("evacuar").fallida = true;
        }

        Exito = llegoVivo;
        MotivoFinal = motivo;
        fuenteAlarma.volume = 0.12f;
        jugador.Bloqueado = true;
        ControladorPrimeraPersona.BloquearCursor(false);
        AlTerminar?.Invoke();
        HUD.I?.MostrarResultados();
    }

    public void Reiniciar()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0f, 1f, 0.3f, 0.5f);
        Gizmos.DrawWireCube(zonaEncuentro.center, zonaEncuentro.size);
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.4f);
        Gizmos.DrawWireCube(limitesEscenario.center, limitesEscenario.size);
    }
}
