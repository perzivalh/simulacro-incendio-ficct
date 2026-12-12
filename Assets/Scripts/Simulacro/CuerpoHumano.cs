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
    }

    void LateUpdate()
    {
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
