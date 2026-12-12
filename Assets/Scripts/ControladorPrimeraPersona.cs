using UnityEngine;
using UnityEngine.InputSystem;

// Mueve al jugador en primera persona con CharacterController.
// Ampliado para el parcial: agacharse (C / Ctrl), correr (Shift) y entrada directa
// por teclado y ratón cuando no se asignan Input Actions.
[RequireComponent(typeof(CharacterController))]
public class ControladorPrimeraPersona : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] Transform camara;
    [SerializeField] InputActionReference accionMover;
    [SerializeField] InputActionReference accionMirar;
    [SerializeField] InputActionReference accionCorrer;

    [Header("Velocidades (m/s)")]
    [SerializeField] float velocidadCaminar = 3.2f;
    [SerializeField] float velocidadCorrer = 5.4f;
    [SerializeField] float velocidadAgachado = 1.6f;
    [SerializeField] float gravedad = -20f;

    [Header("Mirada")]
    [SerializeField] float sensibilidad = 0.12f;
    [SerializeField] float limiteVertical = 85f;

    [Header("Agacharse")]
    [SerializeField] float alturaDePie = 1.8f;
    [SerializeField] float alturaAgachado = 1.0f;
    [SerializeField] float ojosDePie = 1.65f;
    [SerializeField] float ojosAgachado = 0.85f;

    CharacterController controlador;
    float velocidadVertical;
    float giroVertical;
    float ojosActual;
    float balanceo;

    public bool Agachado { get; private set; }
    public bool Corriendo { get; private set; }
    public float Rapidez { get; private set; }
    public Transform Camara => camara;

    // Mientras sea true (pantalla de resultados, derrota) el jugador no se mueve.
    public bool Bloqueado { get; set; }

    // Modo guiado: el recorrido automático maneja al jugador (dirección, correr, agacharse y mirada).
    public bool Guiado;
    public Vector3 guiaDireccion;
    public bool guiaCorrer, guiaAgachar;
    public void FijarMirada(float yaw, float pitch)
    {
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        giroVertical = Mathf.Clamp(pitch, -limiteVertical, limiteVertical);
        camara.localRotation = Quaternion.Euler(giroVertical, 0f, 0f);
    }
    public float Pitch => giroVertical;

    void Awake()
    {
        controlador = GetComponent<CharacterController>();
        ojosActual = ojosDePie;
    }

    void OnEnable()
    {
        if (accionMover != null) accionMover.action.Enable();
        if (accionMirar != null) accionMirar.action.Enable();
        if (accionCorrer != null) accionCorrer.action.Enable();
        BloquearCursor(true);
    }

    void OnDisable()
    {
        BloquearCursor(false);
    }

    public static void BloquearCursor(bool bloquear)
    {
        Cursor.lockState = bloquear ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !bloquear;
    }

    void Update()
    {
        if (Bloqueado)
        {
            Rapidez = 0f;
            return;
        }
        if (!Guiado) Mirar();
        Agacharse();
        Mover();
    }

    Vector2 LeerMirada()
    {
        if (accionMirar != null) return accionMirar.action.ReadValue<Vector2>();
        return Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
    }

    Vector2 LeerMovimiento()
    {
        if (Guiado) return Vector2.ClampMagnitude(new Vector2(Vector3.Dot(guiaDireccion, transform.right), Vector3.Dot(guiaDireccion, transform.forward)), 1f);
        if (accionMover != null) return accionMover.action.ReadValue<Vector2>();
        Keyboard k = Keyboard.current;
        if (k == null) return Vector2.zero;
        Vector2 v = Vector2.zero;
        if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1f;
        if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1f;
        if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1f;
        if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1f;
        return Vector2.ClampMagnitude(v, 1f);
    }

    bool LeerCorrer()
    {
        if (Guiado) return guiaCorrer;
        if (accionCorrer != null) return accionCorrer.action.IsPressed();
        return Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
    }

    void Mirar()
    {
        Vector2 raton = LeerMirada() * sensibilidad;

        // El cuerpo gira a los lados y solo la cámara mira arriba y abajo.
        transform.Rotate(0f, raton.x, 0f);
        giroVertical = Mathf.Clamp(giroVertical - raton.y, -limiteVertical, limiteVertical);
        camara.localRotation = Quaternion.Euler(giroVertical, 0f, 0f);
    }

    void Agacharse()
    {
        Keyboard k = Keyboard.current;
        bool quiere = Guiado ? guiaAgachar : (k != null && (k.cKey.isPressed || k.leftCtrlKey.isPressed));

        // Para levantarse tiene que haber lugar sobre la cabeza.
        if (!quiere && Agachado)
        {
            Vector3 cabeza = transform.position + Vector3.up * (alturaAgachado - controlador.radius);
            if (Physics.SphereCast(cabeza, controlador.radius * 0.9f, Vector3.up, out _, alturaDePie - alturaAgachado, ~0, QueryTriggerInteraction.Ignore))
            {
                quiere = true;
            }
        }
        Agachado = quiere;

        float alturaObjetivo = Agachado ? alturaAgachado : alturaDePie;
        controlador.height = Mathf.MoveTowards(controlador.height, alturaObjetivo, 6f * Time.deltaTime);
        controlador.center = new Vector3(0f, controlador.height * 0.5f, 0f);

        float ojosObjetivo = Agachado ? ojosAgachado : ojosDePie;
        ojosActual = Mathf.MoveTowards(ojosActual, ojosObjetivo, 5f * Time.deltaTime);
    }

    void Mover()
    {
        Vector2 entrada = LeerMovimiento();
        Corriendo = LeerCorrer() && !Agachado && (Guiado ? entrada.sqrMagnitude > 0.01f : entrada.y > 0.1f);
        float velocidad = Agachado ? velocidadAgachado : (Corriendo ? velocidadCorrer : velocidadCaminar);

        // Convierte la tecla pulsada en una dirección según hacia dónde mira el jugador.
        Vector3 direccion = transform.right * entrada.x + transform.forward * entrada.y;
        Vector3 movimiento = direccion * velocidad;
        Rapidez = movimiento.magnitude;

        // La gravedad acumula velocidad hacia abajo mientras el jugador no toca el suelo.
        if (controlador.isGrounded && velocidadVertical < 0f)
        {
            velocidadVertical = -2f;
        }
        velocidadVertical += gravedad * Time.deltaTime;
        movimiento.y = velocidadVertical;

        controlador.Move(movimiento * Time.deltaTime);

        // Balanceo suave de la cámara al caminar.
        balanceo += Rapidez * Time.deltaTime * 2.2f;
        float bob = Rapidez > 0.1f ? Mathf.Sin(balanceo * Mathf.PI) * 0.035f * Mathf.Clamp01(Rapidez / 3f) : 0f;
        sacudida = Mathf.MoveTowards(sacudida, 0f, Time.deltaTime * 0.6f);
        camara.localPosition = new Vector3(0f, ojosActual + bob, 0f) + Random.insideUnitSphere * sacudida * 0.25f;
    }

    float sacudida;

    // Sacude la cámara (derrumbe, explosión).
    public void Sacudir(float fuerza)
    {
        sacudida = Mathf.Max(sacudida, fuerza);
    }

    // CharacterController impide mover al jugador directamente: se apaga, se mueve y se enciende.
    public void Teletransportar(Vector3 posicion)
    {
        controlador.enabled = false;
        transform.position = posicion;
        controlador.enabled = true;
        velocidadVertical = 0f;
    }
}
