using UnityEngine;

// Pulsador manual de alarma (caja roja en el pasillo). Misión: activarlo antes que el detector.
public class PulsadorAlarma : MonoBehaviour, IInteractuable
{
    public Transform boton;
    public Light luzTestigo;
    bool usado;

    void OnEnable() { Interaccion.Registrar(this); }
    void OnDisable() { Interaccion.Quitar(this); }

    public bool PuedeInteractuar => !usado && GestorSimulacro.I != null && GestorSimulacro.I.Estado != EstadoSimulacro.Terminado;

    public string TextoInteraccion => GestorSimulacro.I.Estado == EstadoSimulacro.Emergencia
        ? "[E] Pulsador de alarma (ya está sonando)"
        : "[E] Romper el vidrio y activar la ALARMA";

    public Vector3 PosicionInteraccion => transform.position;

    public void Interactuar(Interaccion quien)
    {
        usado = true;
        if (boton != null) boton.localPosition += new Vector3(0f, 0f, 0.02f);
        if (luzTestigo != null) luzTestigo.enabled = true;

        GestorSimulacro g = GestorSimulacro.I;
        if (g.Estado == EstadoSimulacro.Emergencia)
        {
            HUD.I?.Toast("La alarma ya estaba sonando");
            return;
        }
        g.CumplirMision("pulsador", "activado a tiempo");
        g.IniciarEmergencia("Activaste el pulsador de alarma");
    }
}
