using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

// MODO GUIADO: el jugador se maneja solo de principio a fin (menos de 3 minutos).
// Huele el humo, activa el pulsador, rescata a Lucía y a Diego (desorientado), toma el extintor y apaga un fuego,
// cierra la puerta cortafuego del laboratorio, rescata a Carlos y a la Ing. Rosa y sale por la salida de emergencia al patio.
// Se activa con la tecla G durante la clase, o al abrir el juego con  -guiado.
// Con  -grabar <carpeta>  además graba cuadros (30 fps) y el audio para armar el video.
public class ModoGuiado : MonoBehaviour
{
    const float H = 3.6f;
    public static bool Activo { get; private set; }

    ControladorPrimeraPersona jugador;
    Interaccion interaccion;
    GestorSimulacro g;
    readonly List<Persona> rescatados = new List<Persona>();

    // grabación
    string carpetaGrabacion;
    int cuadro;
    List<float> audio;
    int canales;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Instalar()
    {
        if (FindFirstObjectByType<ModoGuiado>() != null) return;
        var go = new GameObject("ModoGuiado");
        var m = go.AddComponent<ModoGuiado>();
        string[] a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-grabar");
        if (i >= 0 && i + 1 < a.Length) m.carpetaGrabacion = a[i + 1];
        if (Array.IndexOf(a, "-guiado") >= 0 || m.carpetaGrabacion != null) m.StartCoroutine(m.ArrancarAlInicio());
    }

    IEnumerator ArrancarAlInicio()
    {
        yield return null;
        Empezar();
    }

    void Update()
    {
        if (Activo || Keyboard.current == null) return;
        if (Keyboard.current.gKey.wasPressedThisFrame && GestorSimulacro.I != null && GestorSimulacro.I.Estado == EstadoSimulacro.Clase)
            Empezar();
    }

    void Empezar()
    {
        g = GestorSimulacro.I;
        jugador = FindFirstObjectByType<ControladorPrimeraPersona>();
        if (g == null || jugador == null) return;
        interaccion = jugador.GetComponent<Interaccion>();
        Activo = true;
        jugador.Guiado = true;
        SaludJugador.vidaMinima = 35f;
        g.segundosDeClase = 9999f;          // el guion decide cuándo empieza el fuego
        g.segundosAlarmaAutomatica = 9999f;
        if (carpetaGrabacion != null) IniciarGrabacion();
        StartCoroutine(Guion());
    }

    // ------------------------------------------------------------------ GUION
    IEnumerator Guion()
    {
        HUD.I?.Anunciar("MODO GUIADO", "Simulacro de incendio en la FICCT — recorrido automático", 4f);
        yield return MirarHacia(new Vector3(24.5f, 2 * H + 1.4f, 15.6f), 1.2f);   // pizarra
        yield return Esperar(1.5f);
        yield return MirarHacia(new Vector3(27f, 2 * H + 1.0f, 11.5f), 1.0f);     // compañeros
        g.IniciarFuego();
        yield return Esperar(1.2f);
        HUD.I?.Anunciar("1 · Huele a humo", "Hay fuego en el laboratorio del 1er piso: primero, dar la alarma", 3.5f);
        yield return MirarHacia(new Vector3(25.5f, 2 * H + 1.2f, 9f), 0.8f);

        // 1) Pulsador de alarma
        PulsadorAlarma pulsador = FindFirstObjectByType<PulsadorAlarma>();
        Vector3 pp = pulsador.transform.position;
        yield return IrA(new Vector3(pp.x, 2 * H, pp.z - 0.9f), 3.4f, false);
        yield return MirarHacia(pp, 0.5f);
        yield return Esperar(0.3f);
        pulsador.Interactuar(interaccion);
        yield return Esperar(2.2f);

        // 2) Lucía, herida en el aula del extremo oeste
        HUD.I?.Anunciar("2 · Rescatar a Lucía", "Está herida en el aula 2-01 (extremo oeste del 2do piso)", 3f);
        yield return Rescatar("Lucía", 5.2f);

        // 3) Diego, desorientado en el 2do piso
        Persona diego = BuscarPersona("Diego");
        if (diego != null)
        {
            HUD.I?.Anunciar("3 · Guiar a Diego", "Está desorientado: hay que llevarlo con nosotros", 3f);
            yield return Rescatar("Diego", 4.6f);
        }

        // 4) Extintor y fuego del pasillo
        HUD.I?.Anunciar("4 · Tomar el extintor", "Un fuego pequeño todavía se puede apagar", 3f);
        Extintor ext = FindFirstObjectByType<Extintor>();
        Vector3 pe = ext.PosicionInteraccion;
        yield return IrA(new Vector3(pe.x - 0.6f, 2 * H, pe.z + 1.0f), 4.6f, true);
        yield return MirarHacia(pe, 0.5f);
        ext.Interactuar(interaccion);
        yield return Esperar(0.6f);
        Fuego fp = null;
        float limite = Time.time + 25f;
        while (fp == null && Time.time < limite)
        {
            fp = FuegoEn(new Vector3(29.5f, 2 * H, 6.9f), 1.5f);
            yield return MirarHacia(new Vector3(29.5f, 2 * H + 0.4f, 6.9f), 0.3f);
        }
        if (fp != null)
        {
            HUD.I?.Anunciar("5 · Apagar el fuego", "Apuntar a la base de las llamas", 3f);
            yield return IrA(new Vector3(27.2f, 2 * H, 7.6f), 2.5f, false);
            yield return MirarHacia(fp.transform.position + Vector3.up * 0.4f, 0.4f);
            Extintor.disparoGuiado = true;
            float t = Time.time + 9f;
            while (fp != null && fp.Encendido && Time.time < t)
            {
                jugador.FijarMirada(Yaw(fp.transform.position), Mathf.Lerp(jugador.Pitch, PitchHacia(fp.transform.position + Vector3.up * 0.4f), 0.2f));
                yield return null;
            }
            Extintor.disparoGuiado = false;
            yield return Esperar(0.8f);
        }

        // 6) Bajar por la escalera este y cerrar la puerta cortafuego del laboratorio
        HUD.I?.Anunciar("6 · Puerta cortafuego", "Bajar al 1er piso y cerrar la puerta del laboratorio para frenar el humo", 3.5f);
        PuertaCortafuego puerta = FindFirstObjectByType<PuertaCortafuego>();
        Vector3 pz = puerta.transform.position;
        yield return IrA(new Vector3(pz.x + 0.6f, H, pz.z - 1.4f), 4.2f, true);
        yield return MirarHacia(pz + new Vector3(0.5f, 1.2f, 0f), 0.5f);
        puerta.Interactuar(interaccion);
        yield return Esperar(1.4f);

        // 7) Carlos, atrapado en el 1er piso
        HUD.I?.Anunciar("7 · Rescatar a Carlos", "Está atrapado en un aula del 1er piso", 3f);
        yield return Rescatar("Carlos", 4.2f);

        // 8) Ing. Rosa, herida en el 3er piso (hay humo: agacharse)
        HUD.I?.Anunciar("8 · Rescatar a la Ing. Rosa", "Está herida en el 3er piso. Hay humo: avanzar agachado", 3.5f);
        yield return Rescatar("Ing. Rosa", 4.4f, true);

        // 9) Evacuar por la salida de emergencia
        HUD.I?.Anunciar("9 · Evacuar", "La salida principal está bloqueada: usar la SALIDA DE EMERGENCIA (este)", 3.5f);
        yield return IrA(new Vector3(46.5f, 0f, 8f), 4.2f, true);
        yield return IrA(new Vector3(53f, 0f, 8f), 4.2f, false);
        yield return IrA(new Vector3(26f, 0f, -7.5f), 4.6f, false);
        // esperar a que los rescatados lleguen (cuentan si llegan junto al jugador)
        float tope = Time.time + 22f;
        while (Time.time < tope && LejosMax() > 5f) { yield return MirarHacia(CentroRescatados() + Vector3.up * 1.2f, 0.5f); }
        yield return IrA(new Vector3(24f, 0f, -16f), 3f, false);
        jugador.guiaDireccion = Vector3.zero;
        for (int i = 0; i < 210; i++) yield return null;   // pantalla de resultados (7 s de video)

        if (carpetaGrabacion != null)
        {
            TerminarGrabacion();
            Application.Quit();
        }
        jugador.Guiado = false;
        Activo = false;
    }

    // ------------------------------------------------------------------ acciones
    IEnumerator Rescatar(string nombre, float vel, bool agachadoAlLlegar = false)
    {
        Persona p = BuscarPersona(nombre);
        if (p == null) yield break;
        float limite = Time.time + 45f;
        while (Time.time < limite)
        {
            Vector3 dest = p.transform.position;
            Vector3 d = dest - jugador.transform.position; d.y = 0f;
            if (d.magnitude < 1.6f && Mathf.Abs(dest.y - jugador.transform.position.y) < 1.5f) break;
            yield return IrA(dest, vel, true, 1.4f, 2.5f, agachadoAlLlegar);
        }
        yield return MirarHacia(p.transform.position + Vector3.up * 0.9f, 0.5f);
        if (p.PuedeInteractuar) p.Interactuar(interaccion);
        rescatados.Add(p);
        yield return Esperar(1.0f);
    }

    float LejosMax()
    {
        float m = 0f;
        foreach (Persona p in rescatados)
            if (p != null) m = Mathf.Max(m, Vector3.Distance(p.transform.position, jugador.transform.position));
        return m;
    }

    Vector3 CentroRescatados()
    {
        Vector3 c = Vector3.zero; int n = 0;
        foreach (Persona p in rescatados) if (p != null) { c += p.transform.position; n++; }
        return n > 0 ? c / n : jugador.transform.position + jugador.transform.forward;
    }

    Persona BuscarPersona(string nombre)
    {
        foreach (Persona p in FindObjectsByType<Persona>(FindObjectsSortMode.None))
            if (p.nombre == nombre) return p;
        return null;
    }

    Fuego FuegoEn(Vector3 pos, float radio)
    {
        foreach (Fuego f in FindObjectsByType<Fuego>(FindObjectsSortMode.None))
            if (f.Encendido && Vector3.Distance(f.transform.position, pos) < radio) return f;
        return null;
    }

    IEnumerator Esperar(float s)
    {
        float t = Time.time + s;
        jugador.guiaDireccion = Vector3.zero;
        while (Time.time < t) yield return null;
    }

    float Yaw(Vector3 objetivo)
    {
        Vector3 d = objetivo - jugador.transform.position; d.y = 0f;
        return d.sqrMagnitude < 0.0001f ? jugador.transform.eulerAngles.y : Quaternion.LookRotation(d).eulerAngles.y;
    }

    float PitchHacia(Vector3 objetivo)
    {
        Vector3 ojo = jugador.Camara.position;
        Vector3 d = objetivo - ojo;
        float h = new Vector2(d.x, d.z).magnitude;
        return -Mathf.Atan2(d.y, Mathf.Max(0.01f, h)) * Mathf.Rad2Deg;
    }

    IEnumerator MirarHacia(Vector3 objetivo, float segundos)
    {
        jugador.guiaDireccion = Vector3.zero;
        float y0 = jugador.transform.eulerAngles.y, p0 = jugador.Pitch;
        float y1 = Yaw(objetivo), p1 = PitchHacia(objetivo);
        float t = 0f;
        while (t < segundos)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, t / segundos);
            jugador.FijarMirada(Mathf.LerpAngle(y0, y1, k), Mathf.Lerp(p0, p1, k));
            yield return null;
        }
    }

    // Camina por el NavMesh hasta el destino. Recalcula la ruta cada segundo (el fuego y el derrumbe cortan la malla).
    IEnumerator IrA(Vector3 destino, float vel, bool correr, float tolerancia = 0.6f, float maxSeg = 40f, bool agacharEnHumo = false)
    {
        float limite = Time.time + maxSeg;
        var ruta = new NavMeshPath();
        float proximoCalculo = 0f;
        int esquina = 1;
        Vector3 ultimaPos = jugador.transform.position;
        float chequeoAtasco = Time.time + 2f;
        float yaw = jugador.transform.eulerAngles.y;

        while (Time.time < limite)
        {
            Vector3 pos = jugador.transform.position;
            Vector3 dif = destino - pos;
            if (new Vector2(dif.x, dif.z).magnitude < tolerancia && Mathf.Abs(dif.y) < 1.6f) break;
            if (g.Estado == EstadoSimulacro.Terminado) break;
            // no dejar atrás a quienes nos siguen
            if (rescatados.Count > 0 && LejosMax() > 10f)
            {
                jugador.guiaDireccion = Vector3.zero;
                float espera = Time.time + 4f;
                while (Time.time < espera && LejosMax() > 6f) yield return null;
                limite += 4f;
            }

            if (Time.time >= proximoCalculo)
            {
                proximoCalculo = Time.time + 1f;
                if (NavMesh.SamplePosition(pos, out NavMeshHit a, 2f, NavMesh.AllAreas) &&
                    NavMesh.SamplePosition(destino, out NavMeshHit b, 3f, NavMesh.AllAreas))
                {
                    NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, ruta);
                    esquina = 1;
                }
            }
            Vector3 objetivo = destino;
            if (ruta.corners != null && ruta.corners.Length > 1)
            {
                while (esquina < ruta.corners.Length - 1)
                {
                    Vector3 c = ruta.corners[esquina] - pos;
                    if (new Vector2(c.x, c.z).magnitude < 0.45f && Mathf.Abs(c.y) < 1.4f) esquina++;
                    else break;
                }
                objetivo = ruta.corners[Mathf.Min(esquina, ruta.corners.Length - 1)];
            }
            Vector3 dir = objetivo - pos; dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f) dir.Normalize();

            // humo denso cerca del techo: avanzar agachado
            bool agachar = agacharEnHumo && pos.y > 2.5f * H && Vector3.Distance(pos, destino) < 14f;
            jugador.guiaAgachar = agachar;
            jugador.guiaCorrer = correr && !agachar;
            jugador.guiaDireccion = dir * Mathf.Clamp01(vel / (correr ? 5.4f : 3.2f));

            // mirada: hacia donde camina, suave; algo hacia abajo en las escaleras
            float yawObj = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir).eulerAngles.y : yaw;
            yaw = Mathf.MoveTowardsAngle(yaw, yawObj, 220f * Time.deltaTime);
            float bajando = objetivo.y < pos.y - 0.3f ? 14f : (objetivo.y > pos.y + 0.3f ? -6f : 4f);
            jugador.FijarMirada(yaw, Mathf.Lerp(jugador.Pitch, bajando, Time.deltaTime * 3f));

            if (Time.time > chequeoAtasco)
            {
                if (Vector3.Distance(pos, ultimaPos) < 0.3f)
                {
                    // destrabar: pequeño salto hacia el próximo punto de la ruta
                    jugador.Teletransportar(Vector3.MoveTowards(pos, objetivo, 0.6f) + Vector3.up * 0.1f);
                    proximoCalculo = 0f;
                }
                ultimaPos = pos;
                chequeoAtasco = Time.time + 1.5f;
            }
            yield return null;
        }
        jugador.guiaDireccion = Vector3.zero;
        jugador.guiaCorrer = false;
        jugador.guiaAgachar = false;
    }

    // ------------------------------------------------------------------ grabación
    void IniciarGrabacion()
    {
        Directory.CreateDirectory(carpetaGrabacion);
        Time.captureFramerate = 30;
        canales = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
        audio = new List<float>(48000 * 2 * 200);
        try { AudioRenderer.Start(); } catch (Exception e) { Debug.LogWarning("Sin audio: " + e.Message); audio = null; }
        StartCoroutine(CapturarCuadros());
    }

    IEnumerator CapturarCuadros()
    {
        var fin = new WaitForEndOfFrame();
        while (true)
        {
            yield return fin;
            Texture2D t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(carpetaGrabacion, $"f{cuadro:D5}.jpg"), t.EncodeToJPG(92));
            Destroy(t);
            cuadro++;
            if (audio != null)
            {
                int n = AudioRenderer.GetSampleCountForCaptureFrame();
                if (n > 0)
                {
                    var buf = new NativeArray<float>(n * canales, Allocator.Temp);
                    AudioRenderer.Render(buf);
                    audio.AddRange(buf);
                    buf.Dispose();
                }
            }
        }
    }

    void TerminarGrabacion()
    {
        if (audio == null) return;
        try { AudioRenderer.Stop(); } catch { }
        int sr = AudioSettings.outputSampleRate;
        using (var w = new BinaryWriter(File.Create(Path.Combine(carpetaGrabacion, "audio.wav"))))
        {
            int datos = audio.Count * 2;
            w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + datos); w.Write(new[] { 'W', 'A', 'V', 'E' });
            w.Write(new[] { 'f', 'm', 't', ' ' }); w.Write(16); w.Write((short)1); w.Write((short)canales);
            w.Write(sr); w.Write(sr * canales * 2); w.Write((short)(canales * 2)); w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(datos);
            foreach (float s in audio) w.Write((short)Mathf.Clamp(s * 32767f, -32768f, 32767f));
        }
    }
}
