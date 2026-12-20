// Dependencias Java que el SDK de Cardboard necesita y que su .aar NO trae dentro.
// Sin ellas el SDK aborta en código nativo al iniciarse (visto en el teléfono: CRASH_NATIVE, señal 6).
// Comprobado leyendo GfxPluginCardboard.aar (v1.36.0): sus clases usan com.google.protobuf,
// com.google.android.gms.vision, androidx.appcompat y androidx.core. Las versiones son las del
// build.gradle oficial del SDK (github.com/googlevr/cardboard, sdk/build.gradle).
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor.Android;
using UnityEngine;

namespace MRP.EditorTools
{
    public class CardboardGradleDeps : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 999;

        static readonly string[] Deps =
        {
            "androidx.appcompat:appcompat:1.6.1",
            "com.google.android.gms:play-services-vision:20.1.3",
            "com.google.android.material:material:1.12.0",
            "com.google.protobuf:protobuf-javalite:3.19.4",
        };

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            // path = carpeta «unityLibrary» del proyecto Gradle generado.
            string gradle = Path.Combine(path, "build.gradle");
            if (!File.Exists(gradle)) { Debug.LogError("[MRP] No encuentro " + gradle + " para añadir las dependencias de Cardboard"); return; }
            string text = File.ReadAllText(gradle);
            var m = Regex.Match(text, @"(?m)^dependencies\s*\{");
            if (!m.Success) { Debug.LogError("[MRP] build.gradle sin bloque dependencies: no se añadieron las dependencias de Cardboard"); return; }
            string add = "";
            foreach (var d in Deps)
            {
                string name = d.Substring(0, d.LastIndexOf(':') + 1); // «grupo:artefacto:»
                bool present = false;
                foreach (var line in text.Split('\n'))
                {
                    string t = line.Trim();
                    if (t.StartsWith("//") || !t.Contains(name)) continue;
                    present = true;
                    Debug.Log("[MRP] Dependencia ya presente en build.gradle: " + t);
                }
                if (!present) add += $"\n    implementation '{d}'";
            }
            if (add.Length > 0)
            {
                text = text.Insert(m.Index + m.Length, add);
                File.WriteAllText(gradle, text);
            }
            Debug.Log("[MRP] Dependencias de Cardboard añadidas a unityLibrary/build.gradle:" + (add.Length > 0 ? add : " ninguna (ya estaban)"));
            var block = Regex.Match(File.ReadAllText(gradle), @"(?ms)^dependencies\s*\{.*?^\}");
            Debug.Log("[MRP] Bloque dependencies final:\n" + (block.Success ? block.Value : "(no encontrado)"));

            string props = Path.Combine(Path.GetDirectoryName(path.TrimEnd('/', '\\')), "gradle.properties");
            string p = File.Exists(props) ? File.ReadAllText(props) : "";
            if (!p.Contains("android.useAndroidX")) p += "\nandroid.useAndroidX=true";
            if (!p.Contains("android.enableJetifier")) p += "\nandroid.enableJetifier=true";
            File.WriteAllText(props, p);
        }
    }
}
