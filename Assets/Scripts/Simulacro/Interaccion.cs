using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Todo lo que el jugador puede usar con la tecla E.
public interface IInteractuable
{
    bool PuedeInteractuar { get; }
    string TextoInteraccion { get; }
    Vector3 PosicionInteraccion { get; }
    void Interactuar(Interaccion quien);
}

// En el jugador: busca el objeto interactuable más cercano frente a la cámara,
// muestra el aviso "[E] ..." y lo activa al pulsar E.
public class Interaccion : MonoBehaviour
{
    public float alcance = 2.6f;
    public static readonly List<IInteractuable> registrados = new List<IInteractuable>();

    ControladorPrimeraPersona jugador;
    IInteractuable actual;

    public ControladorPrimeraPersona Jugador => jugador;

    public static void Registrar(IInteractuable i) { if (!registrados.Contains(i)) registrados.Add(i); }
    public static void Quitar(IInteractuable i) { registrados.Remove(i); }

    void Awake()
    {
        jugador = GetComponent<ControladorPrimeraPersona>();
    }

    void Update()
    {
        if (jugador.Bloqueado)
        {
            HUD.I?.MostrarInteraccion(null);
            return;
        }

        Transform cam = jugador.Camara;
        actual = null;
        float mejor = float.MaxValue;
        foreach (IInteractuable i in registrados)
        {
            if (i == null || !i.PuedeInteractuar) continue;
            Vector3 d = i.PosicionInteraccion - cam.position;
            float dist = d.magnitude;
            if (dist > alcance) continue;
            float alineacion = Vector3.Dot(cam.forward, d.normalized);
            if (alineacion < 0.55f) continue;
            // Que no haya una pared entre el jugador y el objeto.
            if (Physics.Raycast(cam.position, d.normalized, out RaycastHit hit, dist - 0.3f, ~0, QueryTriggerInteraction.Ignore))
            {
                Component comp = i as Component;
                if (comp == null || !hit.collider.transform.IsChildOf(comp.transform)) continue;
            }
            float puntaje = dist * (2f - alineacion);
            if (puntaje < mejor)
            {
                mejor = puntaje;
                actual = i;
            }
        }

        HUD.I?.MostrarInteraccion(actual != null ? actual.TextoInteraccion : null);

        if (actual != null && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            actual.Interactuar(this);
        }
    }
}
