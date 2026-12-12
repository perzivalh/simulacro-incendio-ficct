using TMPro;
using UnityEngine;

public enum EstadoSenal { Normal, Emergencia, Bloqueada }

// Cartel de SALIDA. Usa el material hecho con Shader Graph (SG_SenalSalida):
// _ColorA / _ColorB / _Parpadeo / _Velocidad / _Intensidad. Cambia según el estado del simulacro:
// - Normal: verde fijo y suave.
// - Emergencia: verde brillante que parpadea.
// - Bloqueada (si lleva a la salida que se derrumbó): rojo con parpadeo rápido y texto "BLOQUEADA".
public class SenalSalida : MonoBehaviour
{
    public Renderer panel;
    public TextMeshPro texto;
    public bool llevaASalidaPrincipal;
    public string textoNormal = "SALIDA";

    static readonly int ColorA = Shader.PropertyToID("_ColorA");
    static readonly int ColorB = Shader.PropertyToID("_ColorB");
    static readonly int Parpadeo = Shader.PropertyToID("_Parpadeo");
    static readonly int Velocidad = Shader.PropertyToID("_Velocidad");
    static readonly int Intensidad = Shader.PropertyToID("_Intensidad");

    MaterialPropertyBlock bloque;
    public EstadoSenal Estado { get; private set; }

    void Start()
    {
        bloque = new MaterialPropertyBlock();
        Aplicar(EstadoSenal.Normal);
        GestorSimulacro.I.AlIniciarEmergencia += () => Aplicar(EstadoSenal.Emergencia);
        GestorSimulacro.I.AlBloquearRuta += () =>
        {
            if (llevaASalidaPrincipal) Aplicar(EstadoSenal.Bloqueada);
        };
    }

    public void Aplicar(EstadoSenal e)
    {
        Estado = e;
        Color verde = new Color(0.05f, 1f, 0.35f);
        Color verdeOscuro = new Color(0.0f, 0.25f, 0.08f);
        Color rojo = new Color(1f, 0.06f, 0.03f);
        Color rojoOscuro = new Color(0.25f, 0f, 0f);

        panel.GetPropertyBlock(bloque);
        switch (e)
        {
            case EstadoSenal.Normal:
                bloque.SetColor(ColorA, verde);
                bloque.SetColor(ColorB, verde);
                bloque.SetFloat(Parpadeo, 0f);
                bloque.SetFloat(Velocidad, 1f);
                bloque.SetFloat(Intensidad, 1.2f);
                break;
            case EstadoSenal.Emergencia:
                bloque.SetColor(ColorA, verde);
                bloque.SetColor(ColorB, verdeOscuro);
                bloque.SetFloat(Parpadeo, 1f);
                bloque.SetFloat(Velocidad, 3f);
                bloque.SetFloat(Intensidad, 4f);
                break;
            case EstadoSenal.Bloqueada:
                bloque.SetColor(ColorA, rojo);
                bloque.SetColor(ColorB, rojoOscuro);
                bloque.SetFloat(Parpadeo, 1f);
                bloque.SetFloat(Velocidad, 7f);
                bloque.SetFloat(Intensidad, 5f);
                break;
        }
        panel.SetPropertyBlock(bloque);

        if (texto != null)
        {
            texto.text = e == EstadoSenal.Bloqueada ? "BLOQUEADA" : textoNormal;
        }
    }
}
