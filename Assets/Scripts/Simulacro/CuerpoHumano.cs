using UnityEngine;

public enum PoseCuerpo { Normal, Sentado, Acostado, PidiendoAyuda, Desorientado, Panico, Cojeando }

// Animación procedural de una persona hecha con piezas: piernas y brazos se balancean
// según la velocidad real del NavMeshAgent. Sin Animator ni clips.
public class CuerpoHumano : MonoBehaviour
{
    public Transform raiz;        // todo el cuerpo (para acostarse / sentarse)
    public Transform torso;
    public Transform cabeza;
    public Transform piernaIzq, piernaDer;
    public Transform brazoIzq, brazoDer;

    public PoseCuerpo pose = PoseCuerpo.Normal;
    public float velocidad;       // m/s, la escribe Persona
    public float zancada = 1f;
    public Animator animador;     // si hay modelo 3D animado, se usan sus clips (walk/idle/sit/work/wave)

    string estadoActual;
    float giroCabeza;

    float fase;
    Vector3 raizPos;
    Quaternion raizRot;

    void Awake()
    {
        if (raiz != null)
        {
            raizPos = raiz.localPosition;
            raizRot = raiz.localRotation;
        }
        fase = Random.value * 10f;
        idleTrabajo = Random.value < 0.4f;
    }

    void Reproducir(string estado, float vel)
    {
        if (estadoActual != estado)
        {
            animador.CrossFadeInFixedTime(estado, 0.25f, 0, Random.value * 0.5f);
            estadoActual = estado;
        }
        animador.speed = vel;
    }

    void AnimarModelo()
    {
        float t = Time.time;
        Vector3 off = Vector3.zero;
        Quaternion rot = Quaternion.identity;
        float caminar = velocidad / zancada;
        switch (pose)
        {
            case PoseCuerpo.Sentado:
                Reproducir("sit", 1f);
                break;
            case PoseCuerpo.PidiendoAyuda:
                Reproducir("wave", 1.15f);
                break;
            case PoseCuerpo.Acostado:
                Reproducir("idle", 0.4f);
                off = new Vector3(0f, 0.14f, 0.85f);
                rot = Quaternion.Euler(-86f, 0f, 0f);
                break;
            case PoseCuerpo.Desorientado:
                if (velocidad > 0.1f) Reproducir("walk", Mathf.Clamp(caminar / 1.2f, 0.5f, 1.4f));
                else Reproducir("idle", 1.3f);
                break;
            default:
                if (velocidad > 0.12f)
                {
                    float factor = pose == PoseCuerpo.Panico ? 1.15f : (pose == PoseCuerpo.Cojeando ? 0.85f : 1f);
                    Reproducir("walk", Mathf.Clamp(caminar / 1.25f * factor, 0.55f, 2.3f));
                }
                else Reproducir(idleTrabajo ? "work" : "idle", 1f);
                break;
        }
        if (raiz != null)
        {
            raiz.localPosition = Vector3.Lerp(raiz.localPosition, raizPos + off, Time.deltaTime * 6f);
            raiz.localRotation = Quaternion.Slerp(raiz.localRotation, raizRot * rot, Time.deltaTime * 6f);
        }
        // Desorientada: mira para todos lados (se suma encima de la animación)
        float objetivo = pose == PoseCuerpo.Desorientado ? Mathf.Sin(t * 1.9f) * 55f : 0f;
        giroCabeza = Mathf.Lerp(giroCabeza, objetivo, Time.deltaTime * 4f);
        if (cabeza != null && Mathf.Abs(giroCabeza) > 0.5f) cabeza.localRotation *= Quaternion.Euler(0f, giroCabeza, 0f);
    }

    public bool idleTrabajo;

    void LateUpdate()
    {
        if (animador != null) { AnimarModelo(); return; }
        float t = Time.time;
        float mov = Mathf.Clamp01(velocidad / 1.6f);
        fase += Time.deltaTime * (2.2f + velocidad * 2.4f) / zancada;

        float piernas = 0f, brazoI = 0f, brazoD = 0f, brazoLatI = 0f, brazoLatD = 0f;
        float inclinacion = 0f, cabezaGiro = 0f, cabezaInc = 0f, rebote = 0f;
        Vector3 offRaiz = Vector3.zero;
        Quaternion rotRaiz = Quaternion.identity;

        switch (pose)
        {
            case PoseCuerpo.Normal:
            case PoseCuerpo.Panico:
            case PoseCuerpo.Cojeando:
                piernas = Mathf.Sin(fase) * 32f * mov;
                brazoI = -Mathf.Sin(fase) * 28f * mov;
                brazoD = Mathf.Sin(fase) * 28f * mov;
                rebote = Mathf.Abs(Mathf.Cos(fase)) * 0.05f * mov;
                inclinacion = 6f * mov;
                if (pose == PoseCuerpo.Panico)
                {
                    inclinacion = 14f * mov;
                    brazoI = -60f - Mathf.Sin(fase) * 20f;
                    brazoD = -60f + Mathf.Sin(fase) * 20f;
                }
                if (pose == PoseCuerpo.Cojeando)
                {
                    rebote = Mathf.Max(0f, Mathf.Sin(fase)) * 0.09f * mov;
                    inclinacion = 10f;
                    brazoLatI = 10f;
                }
                // Respiración en reposo.
                if (mov < 0.05f) rebote = Mathf.Sin(t * 1.7f) * 0.008f;
                break;

            case PoseCuerpo.Sentado:
                offRaiz = new Vector3(0f, -0.45f, 0f);
                piernas = -85f;
                brazoI = -35f;
                brazoD = -35f;
                inclinacion = -10f;
                cabezaInc = 15f + Mathf.Sin(t * 0.8f) * 5f;
                break;

            case PoseCuerpo.PidiendoAyuda:
                offRaiz = new Vector3(0f, -0.45f, 0f);
                piernas = -85f;
                brazoI = -20f;
                brazoD = -160f;
                brazoLatD = Mathf.Sin(t * 6f) * 25f;
                cabezaGiro = Mathf.Sin(t * 1.3f) * 35f;
                break;

            case PoseCuerpo.Acostado:
                offRaiz = new Vector3(0f, 0.16f, 0.9f);
                rotRaiz = Quaternion.Euler(-88f, 0f, 0f);
                brazoI = -20f;
                brazoD = -40f + Mathf.Sin(t * 0.7f) * 10f;
                cabezaGiro = Mathf.Sin(t * 0.5f) * 20f;
                break;

            case PoseCuerpo.Desorientado:
                piernas = Mathf.Sin(fase) * 20f * mov;
                brazoI = -50f;
                brazoD = -50f;
                brazoLatI = -20f;
                brazoLatD = 20f;
                cabezaGiro = Mathf.Sin(t * 1.9f) * 55f;
                cabezaInc = Mathf.Sin(t * 1.1f) * 10f;
                break;
        }

        if (raiz != null)
        {
            raiz.localPosition = raizPos + offRaiz + Vector3.up * rebote;
            raiz.localRotation = raizRot * rotRaiz;
        }
        if (torso != null) torso.localRotation = Quaternion.Euler(inclinacion, 0f, 0f);
        if (cabeza != null) cabeza.localRotation = Quaternion.Euler(cabezaInc, cabezaGiro, 0f);
        if (piernaIzq != null) piernaIzq.localRotation = Quaternion.Euler(pose == PoseCuerpo.Sentado || pose == PoseCuerpo.PidiendoAyuda ? piernas : piernas, 0f, 0f);
        if (piernaDer != null) piernaDer.localRotation = Quaternion.Euler(pose == PoseCuerpo.Sentado || pose == PoseCuerpo.PidiendoAyuda ? piernas : -piernas, 0f, 0f);
        if (brazoIzq != null) brazoIzq.localRotation = Quaternion.Euler(brazoI, 0f, -6f - brazoLatI);
        if (brazoDer != null) brazoDer.localRotation = Quaternion.Euler(brazoD, 0f, 6f + brazoLatD);
    }
}
