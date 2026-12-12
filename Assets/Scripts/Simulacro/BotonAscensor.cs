using UnityEngine;

// Botón del ascensor: afuera (llamar al piso) o adentro de la cabina (piso siguiente; también teclas 0-4).
public class BotonAscensor : MonoBehaviour, IInteractuable
{
    public Ascensor ascensor;
    public int piso;
    public bool interior;

    void OnEnable() { Interaccion.Registrar(this); }
    void OnDisable() { Interaccion.Quitar(this); }

    public bool PuedeInteractuar => ascensor != null && !ascensor.Moviendo &&
                                    (GestorSimulacro.I == null || GestorSimulacro.I.Estado != EstadoSimulacro.Terminado);

    public string TextoInteraccion
    {
        get
        {
            if (ascensor.FueraDeServicio) return "Ascensor FUERA DE SERVICIO: usá la escalera";
            if (interior) return $"Ascensor (piso {ascensor.PisoActual}): E = piso siguiente · teclas 0-{ascensor.alturas.Length - 1} = ir a ese piso";
            return ascensor.PisoActual == piso ? "Abrir ascensor" : "Llamar ascensor";
        }
    }

    public Vector3 PosicionInteraccion => transform.position;

    public void Interactuar(Interaccion quien)
    {
        if (interior) ascensor.SiguientePiso();
        else ascensor.Llamar(piso);
    }
}
