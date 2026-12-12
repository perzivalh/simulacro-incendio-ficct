using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Propagación del fuego: cuando empieza la emergencia, una corrutina va encendiendo
// focos nuevos en distintas zonas según su "segundo" de aparición.
// Los fuegos pequeños que nadie apaga crecen hasta volverse grandes (ver Fuego.cs).
public class GestorFuego : MonoBehaviour
{
    public List<PuntoFuego> puntos = new List<PuntoFuego>();
    public List<CapaHumo> capasHumo = new List<CapaHumo>();

    public int FuegosActivos { get; private set; }

    void Start()
    {
        if (puntos.Count == 0) puntos.AddRange(FindObjectsByType<PuntoFuego>(FindObjectsSortMode.None));
        if (capasHumo.Count == 0) capasHumo.AddRange(FindObjectsByType<CapaHumo>(FindObjectsSortMode.None));
        puntos.Sort((a, b) => a.segundo.CompareTo(b.segundo));
        GestorSimulacro.I.AlIniciarFuego += () => StartCoroutine(Propagar());
    }

    IEnumerator Propagar()
    {
        float inicio = Time.time;

        // El humo de cada piso empieza con su propio retraso (sube por las escaleras).
        foreach (CapaHumo capa in capasHumo)
        {
            StartCoroutine(ActivarHumo(capa, inicio));
        }

        foreach (PuntoFuego p in puntos)
        {
            while (Time.time - inicio < p.segundo)
            {
                if (GestorSimulacro.I.Estado == EstadoSimulacro.Terminado) yield break;
                yield return null;
            }
            Encender(p);
            yield return new WaitForSeconds(0.2f);
        }
    }

    IEnumerator ActivarHumo(CapaHumo capa, float inicio)
    {
        yield return new WaitForSeconds(capa.segundoInicio);
        capa.Activar();
    }

    void Encender(PuntoFuego p)
    {
        GameObject prefab = GestorSimulacro.I.prefabFuego;
        if (prefab == null) return;
        GameObject go = Instantiate(prefab, p.transform.position, p.transform.rotation, p.transform);
        go.name = (p.grande ? "FuegoGrande_" : "FuegoPequeno_") + p.name;
        Fuego f = go.GetComponent<Fuego>();
        f.grande = p.grande;
        f.segundosParaCrecer = p.segundosParaCrecer;
        f.Encender();
        FuegosActivos++;

        if (p.mensaje != "" && HUD.I != null) HUD.I.Toast(p.mensaje);
    }
}
