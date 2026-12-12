using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public enum TipoPersona { Normal, Desorientada, Atrapada, Herida }

// Una persona de la FICCT que se mueve con NavMesh (amplía PersonaEvacuando de clase).
// - Antes de la alarma: rutina propia (camina por el pasillo, entra y sale de aulas).
// - Con la alarma: reacciona con su propio retraso, velocidad y ruta, y evacúa al patio.
// - Desorientada: se queda dando vueltas hasta que el jugador la guía (E).
// - Atrapada / Herida: no puede salir sola; con E sigue al jugador hasta el punto de encuentro.
[RequireComponent(typeof(NavMeshAgent))]
public class Persona : MonoBehaviour, IInteractuable
{
    enum Estado { Rutina, Reaccionando, Evacuando, Perdida, EsperandoAyuda, Siguiendo, AlSalvo }

    [Header("Identidad")]
    public string nombre = "Estudiante";
    public TipoPersona tipo = TipoPersona.Normal;
    public int piso;

    [Header("Rutina antes de la alarma")]
    public Vector3[] puntosRutina = new Vector3[0];
    public Vector2 pausaRutina = new Vector2(2f, 7f);
    public float velocidadRutina = 1.2f;

    [Header("Evacuación")]
    public float velocidadEvacuacion = 2.6f;
    public float retrasoReaccion = 1f;
    public Vector3[] rutaEvacuacion = new Vector3[0]; // puntos intermedios (escalera elegida, etc.)
    public Vector3 destinoFinal;                       // lugar en el patio

    [Header("Piezas")]
    public CuerpoHumano cuerpo;
    public GameObject icono;          // "!" o "?" que aparece sobre la cabeza

    NavMeshAgent agente;
    Estado estado = Estado.Rutina;
    Queue<Vector3> pendientes = new Queue<Vector3>();
    Transform jugador;
    float esperaHasta;
    float quietoDesde;
    Vector3 ultimaPos;
    int puntoActual;
    bool contada;

    public bool NecesitaAyuda => tipo != TipoPersona.Normal;
    public bool EstaAlSalvo => estado == Estado.AlSalvo;

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        agente.avoidancePriority = Random.Range(30, 70);
        agente.autoRepath = true;
    }

    void OnEnable() { Interaccion.Registrar(this); }
    void OnDisable() { Interaccion.Quitar(this); }

    void Start()
    {
        GestorSimulacro g = GestorSimulacro.I;
        g.AlIniciarEmergencia += AlSonarAlarma;
        g.AlBloquearRuta += Recalcular;
        g.TotalPersonas++;
        if (NecesitaAyuda) g.TotalParaSalvar++;
        jugador = g.jugador != null ? g.jugador.transform : null;

        if (icono != null) icono.SetActive(false);
        agente.speed = velocidadRutina;

        if (tipo == TipoPersona.Atrapada || tipo == TipoPersona.Herida)
        {
            estado = Estado.EsperandoAyuda;
            agente.isStopped = true;
            cuerpo.pose = tipo == TipoPersona.Herida ? PoseCuerpo.Acostado : PoseCuerpo.Sentado;
        }
        else
        {
            puntoActual = Random.Range(0, Mathf.Max(1, puntosRutina.Length));
            esperaHasta = Time.time + Random.Range(0f, 3f);
        }
    }

    void OnDestroy()
    {
        if (GestorSimulacro.I != null)
        {
            GestorSimulacro.I.AlIniciarEmergencia -= AlSonarAlarma;
            GestorSimulacro.I.AlBloquearRuta -= Recalcular;
        }
    }

    // ---------- Eventos ----------

    void AlSonarAlarma()
    {
        if (estado == Estado.EsperandoAyuda)
        {
            // Quienes están atrapados empiezan a pedir ayuda.
            if (tipo == TipoPersona.Atrapada) cuerpo.pose = PoseCuerpo.PidiendoAyuda;
            if (icono != null) icono.SetActive(true);
            return;
        }
        if (estado == Estado.Rutina) StartCoroutine(Reaccionar());
    }

    IEnumerator Reaccionar()
    {
        estado = Estado.Reaccionando;
        agente.ResetPath();
        cuerpo.pose = PoseCuerpo.Normal;
        yield return new WaitForSeconds(retrasoReaccion);

        if (tipo == TipoPersona.Desorientada)
        {
            estado = Estado.Perdida;
            cuerpo.pose = PoseCuerpo.Desorientado;
            agente.isStopped = true;
            if (icono != null) icono.SetActive(true);
            yield break;
        }
        Evacuar();
    }

    void Evacuar()
    {
        estado = Estado.Evacuando;
        agente.isStopped = false;
        agente.speed = velocidadEvacuacion;
        agente.acceleration = 10f;
        agente.stoppingDistance = 0.3f;
        cuerpo.pose = velocidadEvacuacion > 3.2f ? PoseCuerpo.Panico : PoseCuerpo.Normal;
        pendientes.Clear();
        foreach (Vector3 p in rutaEvacuacion) pendientes.Enqueue(p);
        pendientes.Enqueue(destinoFinal);
        IrAlSiguiente();
    }

    // Tras el derrumbe: el NavMeshObstacle con carve cambió la malla, se vuelve a pedir el camino.
    void Recalcular()
    {
        if (!agente.isOnNavMesh || !agente.hasPath) return;
        Vector3 destino = agente.destination;
        agente.ResetPath();
        agente.SetDestination(destino);
    }

    void IrAlSiguiente()
    {
        if (pendientes.Count == 0) return;
        Vector3 p = pendientes.Peek();
        if (NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas)) p = hit.position;
        if (agente.isOnNavMesh) agente.SetDestination(p);
    }

    // ---------- Interacción (E) ----------

    public bool PuedeInteractuar =>
        GestorSimulacro.I != null && GestorSimulacro.I.Estado == EstadoSimulacro.Emergencia &&
        (estado == Estado.EsperandoAyuda || estado == Estado.Perdida);

    public string TextoInteraccion => tipo switch
    {
        TipoPersona.Desorientada => $"[E] Guiar a {nombre} (desorientada)",
        TipoPersona.Herida => $"[E] Ayudar a {nombre} (herida)",
        _ => $"[E] Liberar a {nombre} (atrapada)"
    };

    public Vector3 PosicionInteraccion => transform.position + Vector3.up * (estado == Estado.EsperandoAyuda ? 0.6f : 1.3f);

    public void Interactuar(Interaccion quien)
    {
        jugador = quien.transform;
        estado = Estado.Siguiendo;
        if (icono != null) icono.SetActive(false);
        agente.isStopped = false;
        agente.stoppingDistance = 1.7f;
        agente.speed = tipo == TipoPersona.Herida ? 3.0f : 3.8f;
        agente.acceleration = 12f;
        cuerpo.pose = tipo == TipoPersona.Herida ? PoseCuerpo.Cojeando : PoseCuerpo.Normal;
        HUD.I?.Toast($"{nombre} te sigue. Llevala al punto de encuentro.");
    }

    // ---------- Bucle ----------

    void Update()
    {
        cuerpo.velocidad = agente.velocity.magnitude;

        switch (estado)
        {
            case Estado.Rutina: ActualizarRutina(); break;
            case Estado.Evacuando: ActualizarEvacuacion(); break;
            case Estado.Siguiendo: ActualizarSeguir(); break;
            case Estado.Perdida:
                transform.Rotate(0f, Mathf.Sin(Time.time * 0.7f) * 40f * Time.deltaTime, 0f);
                break;
        }

        if (icono != null && icono.activeSelf && Camera.main != null)
        {
            icono.transform.rotation = Quaternion.LookRotation(icono.transform.position - Camera.main.transform.position);
            icono.transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 5f) * 0.12f);
        }
    }

    void ActualizarRutina()
    {
        if (puntosRutina.Length == 0 || !agente.isOnNavMesh) return;
        if (Time.time < esperaHasta) return;

        if (!agente.hasPath && !agente.pathPending)
        {
            puntoActual = (puntoActual + Random.Range(1, puntosRutina.Length)) % puntosRutina.Length;
            agente.SetDestination(puntosRutina[puntoActual]);
            return;
        }
        if (!agente.pathPending && agente.remainingDistance < 0.5f)
        {
            agente.ResetPath();
            esperaHasta = Time.time + Random.Range(pausaRutina.x, pausaRutina.y);
        }
    }

    void ActualizarEvacuacion()
    {
        if (!agente.isOnNavMesh) return;

        if (!agente.pathPending && agente.remainingDistance < 1.2f)
        {
            pendientes.Dequeue();
            if (pendientes.Count == 0)
            {
                LlegarAlPatio(false);
                return;
            }
            IrAlSiguiente();
        }

        // Si queda trabado varios segundos, pide otra vez el camino.
        if ((transform.position - ultimaPos).sqrMagnitude > 0.04f)
        {
            ultimaPos = transform.position;
            quietoDesde = Time.time;
        }
        else if (Time.time - quietoDesde > 4f)
        {
            quietoDesde = Time.time;
            IrAlSiguiente();
        }
    }

    void ActualizarSeguir()
    {
        if (jugador == null || !agente.isOnNavMesh) return;
        if (Time.frameCount % 10 == 0)
        {
            Vector3 objetivo = jugador.position;
            if (NavMesh.SamplePosition(objetivo, out NavMeshHit hit, 2.5f, NavMesh.AllAreas)) objetivo = hit.position;
            agente.SetDestination(objetivo);
        }
        if (GestorSimulacro.I.zonaEncuentro.Contains(transform.position + Vector3.up))
        {
            LlegarAlPatio(true);
        }
    }

    // La llama el GestorSimulacro cuando el jugador llega: quien lo sigue de cerca llega con él.
    public void LlegoConElJugador()
    {
        if (estado == Estado.Siguiendo && jugador != null && Vector3.Distance(jugador.position, transform.position) < 14f)
        {
            LlegarAlPatio(true);
        }
    }

    void LlegarAlPatio(bool rescatada)
    {
        if (contada) return;
        contada = true;
        estado = Estado.AlSalvo;
        cuerpo.pose = tipo == TipoPersona.Herida ? PoseCuerpo.Sentado : PoseCuerpo.Normal;
        if (rescatada)
        {
            GestorSimulacro.I.RegistrarSalvado(this);
            agente.stoppingDistance = 0.3f;
            agente.speed = 1.4f;
            if (agente.isOnNavMesh) agente.SetDestination(destinoFinal);
        }
        else
        {
            agente.ResetPath();
            transform.rotation = Quaternion.LookRotation(Vector3.forward);
        }
        GestorSimulacro.I.RegistrarEvacuado();
    }
}
