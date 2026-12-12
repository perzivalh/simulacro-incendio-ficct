using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Interfaz completa creada por código: vida, postura, misiones, cronómetro, avisos,
// interacción (E), efectos de daño/humo y la pantalla de resultados con reinicio.
public class HUD : MonoBehaviour
{
    public static HUD I { get; private set; }

    Canvas canvas;
    Image barraVida, fondoVida, overlayRojo, overlayHumo, barraExtintor, fondoExtintor;
    TextMeshProUGUI textoVida, textoPostura, textoMisiones, textoReloj, textoInteraccion, tituloAnuncio, subAnuncio, textoToasts, textoAyuda;
    CanvasGroup grupoAnuncio, grupoResultados, grupoHUD;
    TextMeshProUGUI resTitulo, resCuerpo;
    float finAnuncio;
    readonly List<(string texto, float fin)> toasts = new List<(string, float)>();

    SaludJugador salud;
    ControladorPrimeraPersona jugador;
    Extintor extintor;

    static readonly Color Ambar = new Color(1f, 0.72f, 0.2f);
    static readonly Color Verde = new Color(0.3f, 1f, 0.55f);

    void Awake()
    {
        I = this;
        Construir();
    }

    void Start()
    {
        salud = FindFirstObjectByType<SaludJugador>();
        jugador = FindFirstObjectByType<ControladorPrimeraPersona>();
        extintor = FindFirstObjectByType<Extintor>();
    }

    // ---------- Construcción ----------

    void Construir()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        CanvasScaler cs = gameObject.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080);
        cs.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        overlayHumo = Imagen("OverlayHumo", transform, new Color(0.25f, 0.24f, 0.22f, 0f));
        Estirar(overlayHumo.rectTransform);
        overlayRojo = Imagen("OverlayRojo", transform, new Color(0.7f, 0f, 0f, 0f));
        Estirar(overlayRojo.rectTransform);

        GameObject hud = new GameObject("HUD", typeof(RectTransform), typeof(CanvasGroup));
        hud.transform.SetParent(transform, false);
        Estirar((RectTransform)hud.transform);
        grupoHUD = hud.GetComponent<CanvasGroup>();

        // Mira.
        Image mira = Imagen("Mira", hud.transform, new Color(1f, 1f, 1f, 0.8f));
        Anclar(mira.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6, 6));

        // Vida (abajo a la izquierda).
        Image panelVida = Imagen("PanelVida", hud.transform, new Color(0f, 0f, 0f, 0.45f));
        Anclar(panelVida.rectTransform, new Vector2(0f, 0f), new Vector2(40, 40), new Vector2(420, 96), new Vector2(0f, 0f));
        textoVida = Texto("TextoVida", panelVida.transform, "VIDA", 22, TextAlignmentOptions.Left, Color.white);
        Anclar(textoVida.rectTransform, new Vector2(0f, 1f), new Vector2(18, -10), new Vector2(380, 30), new Vector2(0f, 1f));
        fondoVida = Imagen("FondoVida", panelVida.transform, new Color(1f, 1f, 1f, 0.12f));
        Anclar(fondoVida.rectTransform, new Vector2(0f, 0f), new Vector2(18, 16), new Vector2(384, 18), new Vector2(0f, 0f));
        barraVida = Imagen("BarraVida", fondoVida.transform, Verde);
        barraVida.rectTransform.pivot = new Vector2(0f, 0.5f);
        barraVida.rectTransform.anchorMin = Vector2.zero;
        barraVida.rectTransform.anchorMax = Vector2.one;
        barraVida.rectTransform.offsetMin = barraVida.rectTransform.offsetMax = Vector2.zero;
        textoPostura = Texto("Postura", panelVida.transform, "DE PIE", 18, TextAlignmentOptions.Right, new Color(1f, 1f, 1f, 0.7f));
        Anclar(textoPostura.rectTransform, new Vector2(1f, 1f), new Vector2(-18, -12), new Vector2(240, 26), new Vector2(1f, 1f));

        // Extintor.
        fondoExtintor = Imagen("FondoExtintor", hud.transform, new Color(0f, 0f, 0f, 0.45f));
        Anclar(fondoExtintor.rectTransform, new Vector2(0f, 0f), new Vector2(40, 146), new Vector2(420, 40), new Vector2(0f, 0f));
        TextMeshProUGUI te = Texto("TextoExt", fondoExtintor.transform, "EXTINTOR", 17, TextAlignmentOptions.Left, Color.white);
        Anclar(te.rectTransform, new Vector2(0f, 0.5f), new Vector2(18, 0), new Vector2(120, 30), new Vector2(0f, 0.5f));
        Image fondoBarraExt = Imagen("FondoBarraExt", fondoExtintor.transform, new Color(1f, 1f, 1f, 0.12f));
        Anclar(fondoBarraExt.rectTransform, new Vector2(0f, 0.5f), new Vector2(140, 0), new Vector2(262, 12), new Vector2(0f, 0.5f));
        barraExtintor = Imagen("BarraExt", fondoBarraExt.transform, new Color(0.85f, 0.95f, 1f));
        barraExtintor.rectTransform.pivot = new Vector2(0f, 0.5f);
        barraExtintor.rectTransform.anchorMin = Vector2.zero;
        barraExtintor.rectTransform.anchorMax = Vector2.one;
        barraExtintor.rectTransform.offsetMin = barraExtintor.rectTransform.offsetMax = Vector2.zero;
        fondoExtintor.gameObject.SetActive(false);

        // Misiones y reloj (arriba a la izquierda).
        Image panelMis = Imagen("PanelMisiones", hud.transform, new Color(0f, 0f, 0f, 0.42f));
        Anclar(panelMis.rectTransform, new Vector2(0f, 1f), new Vector2(40, -40), new Vector2(560, 300), new Vector2(0f, 1f));
        textoReloj = Texto("Reloj", panelMis.transform, "", 30, TextAlignmentOptions.Left, Ambar);
        textoReloj.fontStyle = FontStyles.Bold;
        Anclar(textoReloj.rectTransform, new Vector2(0f, 1f), new Vector2(22, -14), new Vector2(520, 40), new Vector2(0f, 1f));
        textoMisiones = Texto("Misiones", panelMis.transform, "", 20, TextAlignmentOptions.TopLeft, Color.white);
        textoMisiones.lineSpacing = 8f;
        Anclar(textoMisiones.rectTransform, new Vector2(0f, 1f), new Vector2(22, -62), new Vector2(520, 230), new Vector2(0f, 1f));

        // Ayuda de controles (abajo a la derecha).
        textoAyuda = Texto("Ayuda", hud.transform,
            "WASD mover · Ratón mirar · Shift correr · C/Ctrl agacharse\nE interactuar · Clic izq. extintor · F1 adelantar alarma · R reiniciar al final",
            16, TextAlignmentOptions.BottomRight, new Color(1f, 1f, 1f, 0.55f));
        Anclar(textoAyuda.rectTransform, new Vector2(1f, 0f), new Vector2(-40, 36), new Vector2(900, 60), new Vector2(1f, 0f));

        // Interacción.
        textoInteraccion = Texto("Interaccion", hud.transform, "", 28, TextAlignmentOptions.Center, Color.white);
        textoInteraccion.fontStyle = FontStyles.Bold;
        Anclar(textoInteraccion.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -90), new Vector2(1000, 50));

        // Toasts (derecha).
        textoToasts = Texto("Toasts", hud.transform, "", 21, TextAlignmentOptions.TopRight, Verde);
        Anclar(textoToasts.rectTransform, new Vector2(1f, 1f), new Vector2(-40, -40), new Vector2(760, 300), new Vector2(1f, 1f));

        // Anuncio grande (centro arriba).
        GameObject anun = new GameObject("Anuncio", typeof(RectTransform), typeof(CanvasGroup));
        anun.transform.SetParent(transform, false);
        grupoAnuncio = anun.GetComponent<CanvasGroup>();
        Anclar((RectTransform)anun.transform, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(1400, 180), new Vector2(0.5f, 1f));
        Image fondoAn = Imagen("Fondo", anun.transform, new Color(0f, 0f, 0f, 0.5f));
        Estirar(fondoAn.rectTransform);
        tituloAnuncio = Texto("Titulo", anun.transform, "", 54, TextAlignmentOptions.Center, Ambar);
        tituloAnuncio.fontStyle = FontStyles.Bold;
        Anclar(tituloAnuncio.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -16), new Vector2(1360, 72), new Vector2(0.5f, 1f));
        subAnuncio = Texto("Sub", anun.transform, "", 26, TextAlignmentOptions.Center, Color.white);
        Anclar(subAnuncio.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 20), new Vector2(1320, 80), new Vector2(0.5f, 0f));
        grupoAnuncio.alpha = 0f;

        // Resultados.
        GameObject res = new GameObject("Resultados", typeof(RectTransform), typeof(CanvasGroup));
        res.transform.SetParent(transform, false);
        Estirar((RectTransform)res.transform);
        grupoResultados = res.GetComponent<CanvasGroup>();
        Image velo = Imagen("Velo", res.transform, new Color(0.02f, 0.02f, 0.03f, 0.82f));
        Estirar(velo.rectTransform);
        Image tarjeta = Imagen("Tarjeta", res.transform, new Color(0.08f, 0.09f, 0.11f, 0.96f));
        Anclar(tarjeta.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 720));
        Image franja = Imagen("Franja", tarjeta.transform, Ambar);
        Anclar(franja.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1000, 8), new Vector2(0.5f, 1f));
        TextMeshProUGUI cab = Texto("Cabecera", tarjeta.transform, "SIMULACRO DE INCENDIO · FICCT UAGRM", 20, TextAlignmentOptions.Center, new Color(1f, 1f, 1f, 0.6f));
        cab.characterSpacing = 6f;
        Anclar(cab.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -36), new Vector2(900, 30), new Vector2(0.5f, 1f));
        resTitulo = Texto("ResTitulo", tarjeta.transform, "", 76, TextAlignmentOptions.Center, Verde);
        resTitulo.fontStyle = FontStyles.Bold;
        Anclar(resTitulo.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -76), new Vector2(900, 100), new Vector2(0.5f, 1f));
        resCuerpo = Texto("ResCuerpo", tarjeta.transform, "", 26, TextAlignmentOptions.TopLeft, Color.white);
        resCuerpo.lineSpacing = 10f;
        Anclar(resCuerpo.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -196), new Vector2(840, 420), new Vector2(0.5f, 1f));

        GameObject boton = new GameObject("BotonReiniciar", typeof(RectTransform), typeof(Image), typeof(Button));
        boton.transform.SetParent(tarjeta.transform, false);
        boton.GetComponent<Image>().color = Ambar;
        Anclar((RectTransform)boton.transform, new Vector2(0.5f, 0f), new Vector2(0, 44), new Vector2(420, 72), new Vector2(0.5f, 0f));
        TextMeshProUGUI tb = Texto("Texto", boton.transform, "REINICIAR SIMULACRO  (R)", 26, TextAlignmentOptions.Center, new Color(0.08f, 0.06f, 0.02f));
        tb.fontStyle = FontStyles.Bold;
        Estirar(tb.rectTransform);
        boton.GetComponent<Button>().onClick.AddListener(() => GestorSimulacro.I.Reiniciar());

        grupoResultados.alpha = 0f;
        grupoResultados.blocksRaycasts = false;
        grupoResultados.interactable = false;

        // EventSystem para poder hacer clic en el botón.
        if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
                typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            es.transform.SetParent(transform, false);
        }
    }

    // ---------- API ----------

    public void Anunciar(string titulo, string sub, float segundos)
    {
        tituloAnuncio.text = titulo;
        subAnuncio.text = sub;
        finAnuncio = Time.time + segundos;
    }

    public void Toast(string texto)
    {
        toasts.Add((texto, Time.time + 5f));
        if (toasts.Count > 6) toasts.RemoveAt(0);
    }

    public void MostrarInteraccion(string texto)
    {
        if (textoInteraccion != null) textoInteraccion.text = texto ?? "";
    }

    public void MostrarResultados()
    {
        GestorSimulacro g = GestorSimulacro.I;
        grupoResultados.alpha = 1f;
        grupoResultados.blocksRaycasts = true;
        grupoResultados.interactable = true;
        grupoHUD.alpha = 0f;
        grupoAnuncio.alpha = 0f;

        bool exito = g.Exito;
        resTitulo.text = exito ? "SIMULACRO EXITOSO" : "SIMULACRO FALLIDO";
        resTitulo.color = exito ? Verde : new Color(1f, 0.3f, 0.25f);

        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"<color=#FFFFFF99>{g.MotivoFinal}</color>\n");
        sb.AppendLine($"Tiempo de evacuación:  <b>{FormatoTiempo(g.TiempoEvacuacion)}</b>");
        sb.AppendLine($"Personas salvadas por vos:  <b>{g.Salvados} / {g.TotalParaSalvar}</b>");
        sb.AppendLine($"Personas evacuadas en total:  <b>{g.Evacuados} / {g.TotalPersonas}</b>");
        sb.AppendLine($"Vida restante:  <b>{Mathf.CeilToInt(salud != null ? salud.Vida : 0)}%</b>\n");
        sb.AppendLine("<b>Misiones</b>");
        int cumplidas = 0;
        foreach (Mision m in g.misiones)
        {
            if (m.cumplida) cumplidas++;
            string marca = m.cumplida ? "<color=#4DFF8C>✔</color>" : "<color=#FF5A4A>✘</color>";
            if (!m.cumplida) marca = "<color=#FF5A4A>X</color>";
            else marca = "<color=#4DFF8C>OK</color>";
            string det = string.IsNullOrEmpty(m.detalle) ? "" : $" <color=#FFFFFF77>({m.detalle})</color>";
            sb.AppendLine($"  {marca}  {m.titulo}{det}");
        }
        sb.AppendLine($"\nMisiones cumplidas: <b>{cumplidas} / {g.misiones.Count}</b>");
        resCuerpo.text = sb.ToString();
    }

    public static string FormatoTiempo(float s)
    {
        int m = Mathf.FloorToInt(s / 60f);
        int r = Mathf.FloorToInt(s % 60f);
        return $"{m:00}:{r:00}";
    }

    // ---------- Actualización ----------

    void Update()
    {
        GestorSimulacro g = GestorSimulacro.I;
        if (g == null) return;

        // Anuncio con fundido.
        float objetivo = Time.time < finAnuncio ? 1f : 0f;
        grupoAnuncio.alpha = Mathf.MoveTowards(grupoAnuncio.alpha, g.Estado == EstadoSimulacro.Terminado ? 0f : objetivo, Time.deltaTime * 3f);

        // Toasts.
        toasts.RemoveAll(t => Time.time > t.fin);
        StringBuilder st = new StringBuilder();
        for (int i = toasts.Count - 1; i >= 0; i--) st.AppendLine(toasts[i].texto);
        textoToasts.text = st.ToString();

        // Reloj.
        switch (g.Estado)
        {
            case EstadoSimulacro.Clase: textoReloj.text = "En clase · 18:45"; textoReloj.color = new Color(1f, 1f, 1f, 0.8f); break;
            case EstadoSimulacro.FuegoSinAlarma: textoReloj.text = "¿Huele a humo?"; textoReloj.color = Ambar; break;
            case EstadoSimulacro.Emergencia:
                textoReloj.text = "EVACUACIÓN  " + FormatoTiempo(g.TiempoDesdeAlarma);
                textoReloj.color = Color.Lerp(Ambar, new Color(1f, 0.3f, 0.2f), Mathf.PingPong(Time.time, 1f));
                break;
        }

        // Misiones.
        StringBuilder sm = new StringBuilder();
        foreach (Mision m in g.misiones)
        {
            string color = m.cumplida ? "#4DFF8C" : (m.fallida ? "#FF6A5A" : "#FFFFFF");
            string marca = m.cumplida ? "[OK]" : (m.fallida ? "[X]" : "[  ]");
            string det = string.IsNullOrEmpty(m.detalle) ? "" : $" <color=#FFFFFF88>· {m.detalle}</color>";
            if (m.id == "salvar" && string.IsNullOrEmpty(m.detalle)) det = $" <color=#FFFFFF88>· {g.Salvados}/{g.TotalParaSalvar}</color>";
            sm.AppendLine($"<color={color}>{marca} {m.titulo}</color>{det}");
        }
        if (g.RutaBloqueada) sm.AppendLine("<color=#FF6A5A>! Salida principal BLOQUEADA</color>");
        textoMisiones.text = sm.ToString();

        // Vida y efectos.
        if (salud != null)
        {
            float v = salud.Vida / salud.VidaMaxima;
            barraVida.rectTransform.localScale = new Vector3(Mathf.Clamp01(v), 1f, 1f);
            barraVida.color = Color.Lerp(new Color(1f, 0.25f, 0.2f), Verde, v);
            textoVida.text = $"VIDA  {Mathf.CeilToInt(salud.Vida)}";

            float alfaRojo = (1f - v) * 0.35f;
            if (salud.Ardiendo) alfaRojo += 0.2f + Mathf.PingPong(Time.time * 2f, 0.15f);
            Color cr = overlayRojo.color; cr.a = alfaRojo; overlayRojo.color = cr;

            Color ch = overlayHumo.color; ch.a = Mathf.Lerp(ch.a, salud.HumoActual * 0.55f, Time.deltaTime * 3f); overlayHumo.color = ch;
        }
        if (jugador != null)
        {
            bool enHumo = salud != null && salud.HumoActual > 0.3f;
            textoPostura.text = jugador.Agachado ? "AGACHADO" : (enHumo ? "<color=#FF6A5A>DE PIE · ¡AGACHATE!</color>" : (jugador.Corriendo ? "CORRIENDO" : "DE PIE"));
        }
        if (extintor != null)
        {
            fondoExtintor.gameObject.SetActive(extintor.EnMano);
            barraExtintor.rectTransform.localScale = new Vector3(extintor.Carga01, 1f, 1f);
        }
    }

    // ---------- Utilidades UI ----------

    static Image Imagen(string nombre, Transform padre, Color color)
    {
        GameObject g = new GameObject(nombre, typeof(RectTransform), typeof(Image));
        g.transform.SetParent(padre, false);
        Image i = g.GetComponent<Image>();
        i.color = color;
        i.raycastTarget = false;
        return i;
    }

    static TextMeshProUGUI Texto(string nombre, Transform padre, string texto, float tam, TextAlignmentOptions al, Color color)
    {
        GameObject g = new GameObject(nombre, typeof(RectTransform));
        g.transform.SetParent(padre, false);
        TextMeshProUGUI t = g.AddComponent<TextMeshProUGUI>();
        t.text = texto;
        t.fontSize = tam;
        t.alignment = al;
        t.color = color;
        t.raycastTarget = false;
        t.richText = true;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    static void Estirar(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    static void Anclar(RectTransform r, Vector2 ancla, Vector2 pos, Vector2 tam, Vector2? pivote = null)
    {
        r.anchorMin = r.anchorMax = ancla;
        r.pivot = pivote ?? new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = tam;
    }
}

