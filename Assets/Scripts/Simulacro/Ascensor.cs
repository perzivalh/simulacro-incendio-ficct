using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Ascensor funcional: cabina que viaja entre pisos, puertas corredizas en cada piso,
// botón de llamada afuera y panel adentro (teclas 0-4 o E para el piso siguiente).
// Al empezar la emergencia baja a planta baja, abre y queda FUERA DE SERVICIO (en un incendio se usa la escalera).
public class Ascensor : MonoBehaviour
{
    public Transform cabina;
    public float[] alturas;                 // altura del piso de cada nivel
    public Transform[] puertasPiso;         // hoja corrediza de cada nivel
    public Vector3 desplazamientoPuerta = new Vector3(1.25f, 0f, 0f);
    public Vector3 zonaCabinaCentro;        // relativo a la cabina
    public Vector3 zonaCabinaTam = new Vector3(2.3f, 2.3f, 2.2f);
    public TextMeshPro[] indicadores;       // número de piso sobre cada puerta y dentro de la cabina
    public float velocidad = 1.8f;
    public AudioSource audioCabina;

    public int PisoActual { get; private set; }
    public bool FueraDeServicio { get; private set; }
    public bool Moviendo { get; private set; }

    readonly Queue<int> cola = new Queue<int>();
    Vector3[] cerradas;
    float apertura;
    CharacterController jugador;
    bool recallHecho;

    void Start()
    {
        cerradas = new Vector3[puertasPiso.Length];
        for (int i = 0; i < puertasPiso.Length; i++) cerradas[i] = puertasPiso[i].localPosition;
        var c = FindFirstObjectByType<ControladorPrimeraPersona>();
        if (c != null) jugador = c.GetComponent<CharacterController>();
        if (GestorSimulacro.I != null) GestorSimulacro.I.AlIniciarEmergencia += PonerFueraDeServicio;
        StartCoroutine(Ciclo());
    }

    void OnDestroy()
    {
        if (GestorSimulacro.I != null) GestorSimulacro.I.AlIniciarEmergencia -= PonerFueraDeServicio;
    }

    public bool JugadorDentro()
    {
        if (jugador == null) return false;
        Bounds b = new Bounds(cabina.position + zonaCabinaCentro, zonaCabinaTam);
        return b.Contains(jugador.transform.position + Vector3.up * 0.3f);
    }

    public void Llamar(int piso)
    {
        if (FueraDeServicio)
        {
            HUD.I?.Toast("Ascensor FUERA DE SERVICIO por la emergencia: usá la escalera.");
            return;
        }
        piso = Mathf.Clamp(piso, 0, alturas.Length - 1);
        if (!cola.Contains(piso)) cola.Enqueue(piso);
    }

    public void SiguientePiso()
    {
        Llamar(PisoActual >= alturas.Length - 1 ? 0 : PisoActual + 1);
    }

    void PonerFueraDeServicio()
    {
        if (FueraDeServicio) return;
        FueraDeServicio = true;
        cola.Clear();
        cola.Enqueue(0);   // retorno automático a planta baja
        if (JugadorDentro()) HUD.I?.Toast("Alarma de incendio: el ascensor baja a planta baja y queda fuera de servicio.");
    }

    void Update()
    {
        // Teclas numéricas dentro de la cabina
        if (!FueraDeServicio && !Moviendo && JugadorDentro() && Keyboard.current != null)
        {
            Key[] teclas = { Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };
            for (int i = 0; i < alturas.Length && i < teclas.Length; i++)
                if (Keyboard.current[teclas[i]].wasPressedThisFrame) Llamar(i);
        }
        string txt = FueraDeServicio ? "X" : (Moviendo ? (cabina.position.y > alturas[PisoActual] ? "▲" : "▼") : PisoActual.ToString());
        if (Moviendo) txt = PisoAprox().ToString();
        if (indicadores != null)
            foreach (var t in indicadores) if (t != null) { t.text = txt; t.color = FueraDeServicio ? new Color(1f, 0.3f, 0.25f) : new Color(1f, 0.75f, 0.2f); }
    }

    int PisoAprox()
    {
        int mejor = 0; float d = float.MaxValue;
        for (int i = 0; i < alturas.Length; i++)
        {
            float dd = Mathf.Abs(cabina.position.y - alturas[i]);
            if (dd < d) { d = dd; mejor = i; }
        }
        return mejor;
    }

    IEnumerator Ciclo()
    {
        while (true)
        {
            if (cola.Count == 0) { yield return null; continue; }
            int destino = cola.Dequeue();
            if (destino != PisoActual)
            {
                yield return MoverPuertas(0f);
                yield return Viajar(destino);
            }
            yield return MoverPuertas(1f);
            if (FueraDeServicio && PisoActual == 0)
            {
                recallHecho = true;
                yield break;   // queda abierto en planta baja
            }
            float t = 0f;
            while (t < 3.5f && cola.Count == 0) { t += Time.deltaTime; yield return null; }
            if (cola.Count > 0 && cola.Peek() == PisoActual) cola.Dequeue();
            yield return MoverPuertas(0f);
        }
    }

    IEnumerator MoverPuertas(float objetivo)
    {
        while (!Mathf.Approximately(apertura, objetivo))
        {
            // No cerrar sobre el jugador si está parado en la puerta
            if (objetivo < apertura && JugadorEnPuerta()) { yield return null; continue; }
            apertura = Mathf.MoveTowards(apertura, objetivo, Time.deltaTime * 1.4f);
            AplicarPuertas();
            yield return null;
        }
    }

    bool JugadorEnPuerta()
    {
        if (jugador == null || PisoActual >= puertasPiso.Length) return false;
        Vector3 p = puertasPiso[PisoActual].parent.TransformPoint(cerradas[PisoActual]);
        Vector3 j = jugador.transform.position;
        return Mathf.Abs(j.x - p.x) < 0.9f && Mathf.Abs(j.z - p.z) < 0.6f && Mathf.Abs(j.y - p.y) < 2f;
    }

    void AplicarPuertas()
    {
        for (int i = 0; i < puertasPiso.Length; i++)
        {
            float a = i == PisoActual ? apertura : 0f;
            puertasPiso[i].localPosition = cerradas[i] + desplazamientoPuerta * Mathf.SmoothStep(0f, 1f, a);
        }
    }

    IEnumerator Viajar(int destino)
    {
        Moviendo = true;
        if (audioCabina != null) audioCabina.Play();
        bool llevaJugador = JugadorDentro();
        float objetivo = alturas[destino];
        while (Mathf.Abs(cabina.position.y - objetivo) > 0.0005f)
        {
            float y = Mathf.MoveTowards(cabina.position.y, objetivo, velocidad * Time.deltaTime);
            float dy = y - cabina.position.y;
            Vector3 d = new Vector3(0f, dy, 0f);
            if (llevaJugador && jugador != null && dy > 0f) jugador.Move(d);
            cabina.position += d;
            Physics.SyncTransforms();
            if (llevaJugador && jugador != null && dy < 0f) jugador.Move(d);
            yield return null;
        }
        PisoActual = destino;
        Moviendo = false;
        if (audioCabina != null) audioCabina.Stop();
    }
}
