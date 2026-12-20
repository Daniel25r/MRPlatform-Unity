// MR Platform — puntos de entrada para compilar sin interfaz (GitHub Actions / GameCI).
//
// Se ejecutan en DOS arranques de Unity separados, a propósito:
//   1) MRP.EditorTools.MRPCI.Configure : aplica la configuración y la guarda en disco.
//   2) MRP.EditorTools.MRPCI.Build     : comprueba la configuración y compila el APK.
// Separarlos garantiza que el segundo arranque ya lea los ajustes guardados (en particular
// «Active Input Handling», que Unity solo aplica al iniciar el editor).
//
// Si algo falla, Unity sale con código ≠ 0 y el log dice exactamente qué paso falló.
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MRP.EditorTools
{
    public static class MRPCI
    {
        public static void Configure()
        {
            var log = new StringBuilder();
            bool ok = MRPInstaller.ConfigureCore(log);
            AssetDatabase.SaveAssets();
            Debug.Log("[MRP-CI] Configuración:\n" + log);
            if (!ok) Debug.LogError("[MRP-CI] La configuración tiene pasos con ✘ (ver arriba).");
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void Build()
        {
            var check = new StringBuilder();
            bool ok = MRPInstaller.CheckCore(check);
            Debug.Log("[MRP-CI] Comprobación:\n" + check);
            if (!ok)
            {
                Debug.LogError("[MRP-CI] La comprobación falló; no se compila.");
                EditorApplication.Exit(2);
                return;
            }

            // GameCI pasa -customBuildPath (ruta completa del APK). Fuera de GameCI, usa Builds/.
            string path = Arg("-customBuildPath") ?? $"Builds/MRPlatform_Fase0_{DateTime.Now:yyyyMMdd_HHmm}.apk";
            if (!path.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) path += ".apk";

            BuildReport rep;
            string msg;
            try { rep = MRPInstaller.BuildCore(path, false, out msg); }
            catch (Exception e)
            {
                Debug.LogError("[MRP-CI] Excepción al compilar: " + e);
                EditorApplication.Exit(3);
                return;
            }
            Debug.Log("[MRP-CI] " + msg);
            bool built = rep.summary.result == BuildResult.Succeeded && File.Exists(path);
            if (!built) Debug.LogError($"[MRP-CI] La compilación no produjo el APK ({rep.summary.result}).");
            EditorApplication.Exit(built ? 0 : 4);
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
