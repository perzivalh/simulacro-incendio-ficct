using UnityEngine;
using UnityEngine.AI;

// Puerta que se abre y cierra con E. Si es cortafuego, cerrarla frena el humo del piso
// (la capa de humo baja más lento) y cumple la misión.
public class PuertaCortafuego : MonoBehaviour, IInteractuable
{
    public Transform hoja;              // pivote de la bisagra
    public float anguloAbierta = -100f;
    public bool abierta = true;
    public bool esCortafuego = true;
    public CapaHumo[] capasQueFrena;
    public float factorFreno = 0.35f;

    float angulo;
    NavMeshObstacle obstaculo;
    bool misionHecha;

    void OnEnable() { Interaccion.Registrar(this); }
    void OnDisable() { Interaccion.Quitar(this); }

    void Start()
    {
        angulo = abierta ? anguloAbierta : 0f;
        if (hoja != null) hoja.localRotation = Quaternion.Euler(0f, angulo, 0f);
        obstaculo = GetComponentInChildren<NavMeshObstacle>();
        if (obstaculo != null) obstaculo.enabled = !abierta;
    }

    public bool PuedeInteractuar => GestorSimulacro.I != null && GestorSimulacro.I.Estado != EstadoSimulacro.Terminado;
    public string TextoInteraccion => abierta
        ? (esCortafuego ? "[E] Cerrar puerta cortafuego (frena el humo)" : "[E] Cerrar puerta")
        : "[E] Abrir puerta";
    public Vector3 PosicionInteraccion => (hoja != null ? hoja.position : transform.position) + Vector3.up * 1.1f;

    public void Interactuar(Interaccion quien)
    {
        abierta = !abierta;
        if (obstaculo != null) obstaculo.enabled = !abierta;

        if (esCortafuego)
        {
            foreach (CapaHumo c in capasQueFrena)
            {
                if (c != null) c.multiplicadorVelocidad = abierta ? 1f : factorFreno;
            }
            if (!abierta && !misionHecha && GestorSimulacro.I.Estado != EstadoSimulacro.Clase)
            {
                misionHecha = true;
                GestorSimulacro.I.CumplirMision("puerta", "humo contenido en el laboratorio");
            }
        }
    }

    void Update()
    {
        float objetivo = abierta ? anguloAbierta : 0f;
        angulo = Mathf.MoveTowards(angulo, objetivo, 220f * Time.deltaTime);
        if (hoja != null) hoja.localRotation = Quaternion.Euler(0f, angulo, 0f);
    }
}
