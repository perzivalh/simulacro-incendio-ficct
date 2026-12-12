using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Genera el ejecutable de Windows (Build/SimulacroFICCT.exe).
// Menú: FICCT > Compilar ejecutable Windows.  Consola: -executeMethod CompilarWindows.Compilar
public static class CompilarWindows
{
    [MenuItem("FICCT/Compilar ejecutable Windows")]
    public static void Compilar()
    {
        string salida = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Build", "SimulacroFICCT.exe"));
        BuildPlayerOptions o = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/FICCT.unity" },
            locationPathName = salida,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport r = BuildPipeline.BuildPlayer(o);
        Debug.Log($"[FICCT] Build: {r.summary.result} · {r.summary.totalSize / (1024 * 1024)} MB · {salida}");
        if (Application.isBatchMode) EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
