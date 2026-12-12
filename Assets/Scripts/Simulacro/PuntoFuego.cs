using UnityEngine;

// Marca un lugar donde el fuego aparecerá con el tiempo (lo enciende GestorFuego).
public class PuntoFuego : MonoBehaviour
{
    public float segundo;               // segundos después de que empezó el fuego
    public bool grande;                 // grande = no se puede apagar
    public float segundosParaCrecer = 40f;
    public string mensaje = "";

    void OnDrawGizmos()
    {
        Gizmos.color = grande ? new Color(1f, 0.2f, 0f) : new Color(1f, 0.7f, 0f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, grande ? 0.9f : 0.5f);
    }
}
