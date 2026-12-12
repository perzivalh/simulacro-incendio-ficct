using UnityEngine;
using UnityEngine.AI;

// Ruta bloqueada: en un momento de la emergencia se cae parte del techo sobre el ingreso principal (punta oeste del pasillo).
// Un NavMeshObstacle con carve corta la malla y las personas recalculan su ruta
// hacia la salida de emergencia.
public class Derrumbe : MonoBehaviour
{
    public NavMeshObstacle obstaculo;     // caja que tapa la salida (carve)
    public Collider bloqueoJugador;       // para que el jugador tampoco pase
    public Material materialEscombro;
    public Vector3 tamanoZona = new Vector3(5f, 3f, 3f);
    public int piezas = 26;
    public Light luzPolvo;

    void Start()
    {
        if (obstaculo != null)
        {
            obstaculo.carving = true;
            obstaculo.carveOnlyStationary = false;
            obstaculo.enabled = false;
        }
        if (bloqueoJugador != null) bloqueoJugador.enabled = false;
        GestorSimulacro.I.AlBloquearRuta += Caer;
    }

    void OnDestroy()
    {
        if (GestorSimulacro.I != null) GestorSimulacro.I.AlBloquearRuta -= Caer;
    }

    void Caer()
    {
        if (obstaculo != null) obstaculo.enabled = true;
        if (bloqueoJugador != null) bloqueoJugador.enabled = true;

        // Escombros con física que caen del techo.
        for (int i = 0; i < piezas; i++)
        {
            GameObject g = GameObject.CreatePrimitive(i % 4 == 0 ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            g.name = "Escombro";
            g.transform.SetParent(transform, false);
            g.transform.localPosition = new Vector3(
                Random.Range(-tamanoZona.x, tamanoZona.x) * 0.5f,
                Random.Range(2.2f, 3.4f),
                Random.Range(-tamanoZona.z, tamanoZona.z) * 0.5f);
            g.transform.localRotation = Random.rotation;
            float s = Random.Range(0.35f, 1.1f);
            g.transform.localScale = i % 4 == 0 ? new Vector3(0.12f, 1.4f, 0.12f) : new Vector3(s * 1.4f, s * 0.35f, s);
            if (materialEscombro != null) g.GetComponent<Renderer>().sharedMaterial = materialEscombro;
            // los escombros no se apoyan sobre el bloqueo invisible (si no, quedan flotando a media altura)
            if (bloqueoJugador != null) Physics.IgnoreCollision(g.GetComponent<Collider>(), bloqueoJugador);
            Rigidbody rb = g.AddComponent<Rigidbody>();
            rb.mass = 40f * s;
            rb.linearVelocity = Random.insideUnitSphere * 1.5f;
            rb.angularVelocity = Random.insideUnitSphere * 4f;
        }

        // Polvo.
        ParticleSystem polvo = new GameObject("Polvo").AddComponent<ParticleSystem>();
        polvo.transform.SetParent(transform, false);
        polvo.transform.localPosition = Vector3.up * 1.2f;
        polvo.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = polvo.main;
        main.duration = 3f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
        main.startColor = new Color(0.55f, 0.5f, 0.45f, 0.55f);
        main.maxParticles = 200;
        var em = polvo.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 90), new ParticleSystem.Burst(0.6f, 40) });
        var shape = polvo.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = tamanoZona;
        var col = polvo.colorOverLifetime;
        col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                   new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;
        ParticleSystemRenderer r = polvo.GetComponent<ParticleSystemRenderer>();
        if (GestorSimulacro.I.materialHumoParticulas != null) r.sharedMaterial = GestorSimulacro.I.materialHumoParticulas;
        polvo.Play();

        // Golpe sonoro sintetizado (ruido grave).
        AudioSource a = gameObject.AddComponent<AudioSource>();
        a.clip = SintetizadorAudio.Derrumbe();
        a.spatialBlend = 0.6f;
        a.maxDistance = 60f;
        a.volume = 1f;
        a.Play();

        if (luzPolvo != null) luzPolvo.enabled = false;
    }
}
