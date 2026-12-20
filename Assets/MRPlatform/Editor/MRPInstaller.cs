// MR Platform — instalador y configurador del proyecto (solo Editor).
// Este ensamblado NO referencia ningún paquete para poder compilar en un proyecto recién creado;
// lo que depende de paquetes (XR Plug-in Management, ARCore) se configura por reflexión y,
// si algo no se encuentra, se dice exactamente qué falta en lugar de fingir que está hecho.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MRP.EditorTools
{
    public static class MRPInstaller
    {
        // Versiones fijadas y comprobadas contra packages.unity.com (ver docs/VERSIONES.md).
        public static readonly string[] Packages =
        {
            "com.unity.inputsystem@1.14.2",
            "com.unity.xr.management@4.5.4",
            "com.unity.xr.arfoundation@6.7.1",
            "com.unity.xr.arcore@6.7.1",
            "https://github.com/googlevr/cardboard-xr-plugin.git#v1.36.0",
        };

        public const string MinUnity = "6000.0.58f2"; // exigido por Cardboard XR Plugin 1.36.0

        /// <summary>Compara versiones tipo "6000.0.58f2": mayor, menor, parche, letra de canal (a&lt;b&lt;f&lt;p), número.</summary>
        internal static int CompareUnityVersions(string a, string b)
        {
            long[] Parse(string v)
            {
                var m = System.Text.RegularExpressions.Regex.Match(v ?? "", @"^(\d+)\.(\d+)\.(\d+)([abfp])?(\d+)?");
                if (!m.Success) return new long[] { 0, 0, 0, 0, 0 };
                int ch = m.Groups[4].Success ? "abfp".IndexOf(m.Groups[4].Value[0]) : 2;
                return new long[] { long.Parse(m.Groups[1].Value), long.Parse(m.Groups[2].Value), long.Parse(m.Groups[3].Value), ch,
                                    m.Groups[5].Success ? long.Parse(m.Groups[5].Value) : 0 };
            }
            var x = Parse(a); var y = Parse(b);
            for (int i = 0; i < 5; i++) if (x[i] != y[i]) return x[i].CompareTo(y[i]);
            return 0;
        }
        public const string SceneDir = "Assets/MRPlatform/Scenes";
        public const string ScenePath = SceneDir + "/MRP_ImmersiveWorldTest.unity";
        public const string ResDir = "Assets/MRPlatform/Resources/MRP";
        public const string AppId = "com.mrplatform.fase0";

        // Dependencias Android del SDK de Cardboard (sdk/build.gradle del repositorio googlevr/cardboard).
        static readonly string[] GradleDeps =
        {
            "implementation 'androidx.appcompat:appcompat:1.6.1'",
            "implementation 'com.google.android.gms:play-services-vision:20.1.3'",
            "implementation 'com.google.android.material:material:1.12.0'",
            "implementation 'com.google.protobuf:protobuf-javalite:3.19.4'",
        };

        static AddAndRemoveRequest s_Req;

        // ------------------------------------------------------------------ 1
        [MenuItem("MR Platform/1. Instalar paquetes (versiones fijas)", priority = 1)]
        public static void InstallPackages()
        {
            if (s_Req != null && !s_Req.IsCompleted) { Debug.LogWarning("[MRP] Ya hay una instalación en curso."); return; }
            Debug.Log("[MRP] Instalando: " + string.Join(", ", Packages));
            s_Req = Client.AddAndRemove(Packages, null);
            EditorApplication.update += WaitInstall;
        }

        static void WaitInstall()
        {
            if (s_Req == null || !s_Req.IsCompleted) return;
            EditorApplication.update -= WaitInstall;
            if (s_Req.Status == StatusCode.Success)
            {
                var sb = new StringBuilder("[MRP] Paquetes instalados:\n");
                foreach (var p in s_Req.Result) sb.AppendLine($"  {p.name} {p.version}");
                Debug.Log(sb.ToString());
                Dialog("MR Platform", "Paquetes instalados.\n\nSi Unity pregunta por el nuevo Input System, responde «Yes» (se reinicia).\n\nDespués: «MR Platform/2. Configurar proyecto».");
            }
            else
            {
                Debug.LogError("[MRP] Falló la instalación: " + s_Req.Error?.message);
                Dialog("MR Platform", "Falló la instalación de paquetes:\n" + s_Req.Error?.message);
            }
        }

        // ------------------------------------------------------------------ 2
        [MenuItem("MR Platform/2. Configurar proyecto (Android + XR)", priority = 2)]
        public static void Configure()
        {
            var log = new StringBuilder();
            ConfigureCore(log);
            Debug.Log("[MRP] Configuración:\n" + log);
            Dialog("MR Platform — Configuración", log.ToString());
        }

        /// <summary>Configura todo sin ventanas. Devuelve false si algún paso marcó ✘.</summary>
        public static bool ConfigureCore(StringBuilder log)
        {
            try
            {
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                {
                    bool ok = EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                    log.AppendLine(ok ? "✔ Plataforma cambiada a Android" : "✘ No se pudo cambiar a Android (¿instalaste Android Build Support?)");
                }
                ConfigurePlayer(log);
                ConfigureGradle(log);
                EnsureUrp(log);
                CreateResources(log);
                CreateScene(log);
                ConfigureXR(log);
                AssetDatabase.SaveAssets();
            }
            catch (Exception e)
            {
                log.AppendLine("✘ Error: " + e);
            }
            return !log.ToString().Contains("✘");
        }

        static void Dialog(string title, string msg)
        {
            if (Application.isBatchMode) return; // en CI no hay nadie para pulsar «OK»
            EditorUtility.DisplayDialog(title, msg, "OK");
        }

        public const string UrpAssetPath = "Assets/MRPlatform/Settings/MRP_URP.asset";

        // Si el proyecto no trae un asset de URP (p. ej. proyecto creado desde cero en CI), se crea uno.
        // Por reflexión, porque este ensamblado no referencia URP.
        static void EnsureUrp(StringBuilder log)
        {
            var cur = GraphicsSettings.defaultRenderPipeline;
            if (cur != null && cur.GetType().Name.Contains("Universal")) { log.AppendLine("✔ URP ya asignado: " + cur.name); return; }

            var assetType = FindType("UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset");
            var rendererType = FindType("UnityEngine.Rendering.Universal.RendererType");
            if (assetType == null || rendererType == null) { log.AppendLine("✘ URP no está instalado (com.unity.render-pipelines.universal)"); return; }

            var asset = AssetDatabase.LoadAssetAtPath(UrpAssetPath, assetType) as RenderPipelineAsset;
            if (asset == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(UrpAssetPath));
                var create = assetType.GetMethod("Create", BindingFlags.Public | BindingFlags.Static);
                asset = create.Invoke(null, new object[] { null }) as RenderPipelineAsset;
                AssetDatabase.CreateAsset(asset, UrpAssetPath);
                // API pública de URP 17: crea Assets/UniversalRenderer.asset y lo asigna al asset.
                var load = assetType.GetMethod("LoadBuiltinRendererData", BindingFlags.Public | BindingFlags.Instance);
                load.Invoke(asset, new object[] { Enum.Parse(rendererType, "UniversalRenderer") });
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssets();
            }
            GraphicsSettings.defaultRenderPipeline = asset;
            // Niveles de calidad sin asset propio usan el de GraphicsSettings; los que tengan otro, se alinean.
            int levels = QualitySettings.names.Length, current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < levels; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                if (QualitySettings.renderPipeline != null && QualitySettings.renderPipeline != asset) QualitySettings.renderPipeline = asset;
            }
            QualitySettings.SetQualityLevel(current, false);
            AssetDatabase.SaveAssets();
            log.AppendLine(GraphicsSettings.defaultRenderPipeline == asset ? "✔ URP asignado: " + UrpAssetPath : "✘ No se pudo asignar URP");
        }

        static void ConfigurePlayer(StringBuilder log)
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.companyName = "MRPlatform";
            PlayerSettings.productName = "MR Platform Fase 0";
            PlayerSettings.SetApplicationIdentifier(android, AppId);
            PlayerSettings.bundleVersion = "0.3.0";
            PlayerSettings.Android.bundleVersionCode = 3;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            SetEntryPointActivity(log);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.Android.startInFullscreen = true;
            PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.enableFrameTimingStats = true;   // necesario para medir CPU/GPU por fotograma
            PlayerSettings.runInBackground = false;
            log.AppendLine("✔ Player: IL2CPP, ARM64, API mínima 26, OpenGL ES 3, horizontal, Frame Timing Stats");

            // Manejo de entrada: «Both» (0=antiguo, 1=nuevo, 2=ambos). No hay API pública, se usa el asset.
            try
            {
                var ps = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
                var so = new SerializedObject(ps);
                var prop = so.FindProperty("activeInputHandler");
                if (prop != null)
                {
                    if (prop.intValue != 2) { prop.intValue = 2; so.ApplyModifiedPropertiesWithoutUndo(); log.AppendLine("✔ Input handling = Both (Unity pedirá reiniciar)"); }
                    else log.AppendLine("✔ Input handling ya es Both");
                }
                else log.AppendLine("⚠ No encontré activeInputHandler: revisa Player > Active Input Handling = Both");
            }
            catch (Exception e) { log.AppendLine("⚠ Input handling: " + e.Message); }
        }

        static void ConfigureGradle(StringBuilder log)
        {
            string src = Path.Combine(BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.Android, BuildOptions.None), "Tools", "GradleTemplates");
            string dst = "Assets/Plugins/Android";
            Directory.CreateDirectory(dst);

            string main = Path.Combine(dst, "mainTemplate.gradle");
            if (!File.Exists(main))
            {
                if (!File.Exists(Path.Combine(src, "mainTemplate.gradle"))) { log.AppendLine("✘ No encontré la plantilla mainTemplate.gradle en " + src); return; }
                File.Copy(Path.Combine(src, "mainTemplate.gradle"), main);
            }
            string g = File.ReadAllText(main);
            int idx = g.IndexOf("**DEPS**", StringComparison.Ordinal);
            if (idx < 0) { log.AppendLine("✘ mainTemplate.gradle no tiene **DEPS**; añade a mano: " + string.Join("; ", GradleDeps)); }
            else
            {
                var add = new StringBuilder();
                foreach (var d in GradleDeps) if (!g.Contains(d)) add.Append("    ").Append(d).Append('\n');
                if (add.Length > 0) { g = g.Insert(idx, add.ToString()); File.WriteAllText(main, g); }
                log.AppendLine("✔ mainTemplate.gradle con dependencias de Cardboard");
            }

            string props = Path.Combine(dst, "gradleTemplate.properties");
            if (!File.Exists(props))
            {
                if (File.Exists(Path.Combine(src, "gradleTemplate.properties"))) File.Copy(Path.Combine(src, "gradleTemplate.properties"), props);
                else File.WriteAllText(props, "**ADDITIONAL_PROPERTIES**\n");
            }
            string p = File.ReadAllText(props);
            if (!p.Contains("android.useAndroidX=true")) p += "\nandroid.useAndroidX=true";
            if (!p.Contains("android.enableJetifier=true")) p += "\nandroid.enableJetifier=true";
            File.WriteAllText(props, p.TrimEnd() + "\n");
            log.AppendLine("✔ gradleTemplate.properties con AndroidX + Jetifier");
            AssetDatabase.Refresh();
        }

        static Material SaveMaterial(string name, Shader sh, Action<Material> setup, StringBuilder log)
        {
            string path = $"{ResDir}/{name}.mat";
            if (sh == null) { log.AppendLine($"✘ Shader para {name} no encontrado (¿el proyecto usa URP?)"); return null; }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            setup?.Invoke(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// El SDK de Cardboard obtiene la actividad con UnityPlayer.currentActivity (Runtime/XRLoader.cs).
        /// Se usa la entrada clásica «Activity» en lugar de GameActivity (Unity 6 la trae por defecto).
        /// Por reflexión para no depender del nombre exacto de la API en cada versión del editor.
        /// </summary>
        static void SetEntryPointActivity(StringBuilder log)
        {
            var prop = typeof(PlayerSettings.Android).GetProperty("applicationEntry", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (prop == null) { log.AppendLine("• applicationEntry no existe en este editor (sin GameActivity)"); return; }
            try
            {
                var value = System.Enum.Parse(prop.PropertyType, "Activity");
                prop.SetValue(null, value);
                log.AppendLine("✔ Punto de entrada Android: " + prop.GetValue(null));
            }
            catch (System.Exception e) { log.AppendLine("• No se pudo fijar applicationEntry=Activity: " + e.Message); }
        }

        static void CreateResources(StringBuilder log)
        {
            Directory.CreateDirectory(ResDir);
            AssetDatabase.Refresh();
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            // Estos materiales existen para que los shaders y sus variantes entren en el APK
            // (los materiales creados en tiempo de ejecución no impiden que Unity los elimine).
            SaveMaterial("Lit", lit, m => { m.SetFloat("_Smoothness", 0.3f); }, log);
            SaveMaterial("LitEmissive", lit, m =>
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetColor("_EmissionColor", Color.white);
            }, log);
            SaveMaterial("Unlit", unlit, m => { if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0); }, log);
            SaveMaterial("Text", Shader.Find("GUI/Text Shader"), null, log);
            SaveMaterial("Sky", Shader.Find("Skybox/Procedural"), m =>
            {
                m.SetFloat("_SunSize", 0.04f); m.SetFloat("_AtmosphereThickness", 1.0f);
                m.SetColor("_SkyTint", new Color(0.5f, 0.6f, 0.75f)); m.SetColor("_GroundColor", new Color(0.37f, 0.35f, 0.32f));
                m.SetFloat("_Exposure", 1.2f);
            }, log);
            AssetDatabase.SaveAssets();
            log.AppendLine("✔ Materiales en Resources/MRP (Lit, LitEmissive, Unlit, Text, Sky)");
        }

        static void CreateScene(StringBuilder log)
        {
            Directory.CreateDirectory(SceneDir);
            if (!File.Exists(ScenePath))
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { log.AppendLine("⚠ Escena no creada (cancelado)"); return; }
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                // La escena queda vacía a propósito: MRP.Runtime construye todo al arrancar
                // (MRPBootstrap). Así no dependemos de prefabs ni de GUIDs que no puedo generar fuera de Unity.
                var note = new GameObject("MR PLATFORM — IMMERSIVE WORLD TEST (se construye al iniciar)");
                note.hideFlags = HideFlags.None;
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            log.AppendLine("✔ Escena MRP_ImmersiveWorldTest en Build Settings");
        }

        static Type FindType(string fullName)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = a.GetType(fullName, false);
                if (t != null) return t;
            }
            return null;
        }

        static void ConfigureXR(StringBuilder log)
        {
            var perBT = FindType("UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget");
            var store = FindType("UnityEditor.XR.Management.Metadata.XRPackageMetadataStore");
            if (perBT == null || store == null) { log.AppendLine("✘ XR Plug-in Management no está instalado (paso 1)"); return; }

            EditorBuildSettings.TryGetConfigObject("com.unity.xr.management.loader_settings", out ScriptableObject perBTAsset);
            if (perBTAsset == null)
            {
                // Lo mismo que hace la ventana de XR Plug-in Management al abrirse por primera vez.
                var getOrCreate = perBT.GetMethod("GetOrCreate", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
                perBTAsset = getOrCreate?.Invoke(null, null) as ScriptableObject;
                if (perBTAsset == null)
                {
                    log.AppendLine("✘ Falta el asset de XR: abre Edit > Project Settings > XR Plug-in Management una vez y repite este paso");
                    return;
                }
                log.AppendLine("✔ Creado el asset de XR Plug-in Management");
            }
            var hasMgr = perBT.GetMethod("HasManagerSettingsForBuildTarget");
            if (!(bool)hasMgr.Invoke(perBTAsset, new object[] { BuildTargetGroup.Android }))
                perBT.GetMethod("CreateDefaultManagerSettingsForBuildTarget").Invoke(perBTAsset, new object[] { BuildTargetGroup.Android });

            var general = perBT.GetMethod("SettingsForBuildTarget").Invoke(perBTAsset, new object[] { BuildTargetGroup.Android }) as ScriptableObject;
            if (general == null) { log.AppendLine("✘ No hay XRGeneralSettings para Android"); return; }
            var manager = general.GetType().GetProperty("Manager").GetValue(general) as ScriptableObject;

            var assign = store.GetMethod("AssignLoader", BindingFlags.Public | BindingFlags.Static);
            foreach (var loader in new[] { "Google.XR.Cardboard.XRLoader", "UnityEngine.XR.ARCore.ARCoreLoader" })
            {
                bool ok = (bool)assign.Invoke(null, new object[] { manager, loader, BuildTargetGroup.Android });
                log.AppendLine((ok ? "✔ " : "✘ ") + "Proveedor XR Android: " + loader);
            }
            // Ningún proveedor arranca solo: la app inicia exactamente UNO según el modo elegido.
            general.GetType().GetProperty("InitManagerOnStart").SetValue(general, false);
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(manager);
            log.AppendLine("✔ «Initialize XR on Startup» desactivado (la app elige el proveedor en tiempo de ejecución)");

            var arcoreSettings = FindType("UnityEditor.XR.ARCore.ARCoreSettings");
            if (arcoreSettings != null)
            {
                var s = arcoreSettings.GetMethod("GetOrCreateSettings", BindingFlags.Public | BindingFlags.Static).Invoke(null, null) as ScriptableObject;
                var reqType = arcoreSettings.GetNestedType("Requirement");
                object optional = Enum.Parse(reqType, "Optional");
                arcoreSettings.GetProperty("requirement").SetValue(s, optional);
                arcoreSettings.GetProperty("depth")?.SetValue(s, optional);
                EditorUtility.SetDirty(s);
                log.AppendLine("✔ ARCore: Requirement = Optional, Depth = Optional (la app abre aunque el móvil no tenga ARCore)");
            }
            else log.AppendLine("✘ Paquete ARCore no encontrado");
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ 3
        [MenuItem("MR Platform/3. Comprobar configuración", priority = 3)]
        public static void Check()
        {
            var r = new StringBuilder();
            CheckCore(r);
            Debug.Log("[MRP] Comprobación:\n" + r);
            Dialog("MR Platform — Comprobación", r.ToString());
        }

        /// <summary>Comprueba todos los requisitos. Devuelve false si alguno falla.</summary>
        public static bool CheckCore(StringBuilder r)
        {
            void C(bool ok, string what) => r.AppendLine((ok ? "✔ " : "✘ ") + what);
            C(CompareUnityVersions(Application.unityVersion, MinUnity) >= 0,
              $"Unity {Application.unityVersion} (mínimo {MinUnity} por Cardboard 1.36.0)");
            C(GraphicsSettings.defaultRenderPipeline != null && GraphicsSettings.defaultRenderPipeline.GetType().Name.Contains("Universal"), "URP activo");
            C(EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android, "Plataforma Android");
            C(PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) == ScriptingImplementation.IL2CPP, "IL2CPP");
            C(PlayerSettings.Android.targetArchitectures == AndroidArchitecture.ARM64, "Solo ARM64");
            C(PlayerSettings.Android.minSdkVersion >= AndroidSdkVersions.AndroidApiLevel26, "API mínima ≥ 26");
            C(PlayerSettings.GetGraphicsAPIs(BuildTarget.Android).FirstOrDefault() == GraphicsDeviceType.OpenGLES3, "OpenGL ES 3");
            C(File.Exists("Assets/Plugins/Android/mainTemplate.gradle") && File.ReadAllText("Assets/Plugins/Android/mainTemplate.gradle").Contains("protobuf-javalite"), "Gradle con dependencias de Cardboard");
            C(Resources.Load<Material>("MRP/Lit") != null && Resources.Load<Material>("MRP/Unlit") != null, "Materiales MRP");
            C(EditorBuildSettings.scenes.Any(s => s.path == ScenePath && s.enabled), "Escena en Build Settings");
            C(FindType("Google.XR.Cardboard.Api") != null, "Cardboard XR Plugin");
            C(FindType("UnityEngine.XR.ARFoundation.ARSession") != null, "AR Foundation");
            C(FindType("UnityEngine.XR.ARCore.ARCoreLoader") != null, "ARCore XR Plugin");
            C(FindType("MRP.Runtime.MRPBootstrap") != null, "Código MRP.Runtime compilado (si falla: faltan paquetes)");
            EditorBuildSettings.TryGetConfigObject("com.unity.xr.management.loader_settings", out ScriptableObject perBTAsset);
            bool loaders = false, noAuto = false;
            if (perBTAsset != null)
            {
                var general = perBTAsset.GetType().GetMethod("SettingsForBuildTarget").Invoke(perBTAsset, new object[] { BuildTargetGroup.Android }) as ScriptableObject;
                if (general != null)
                {
                    var mgr = general.GetType().GetProperty("Manager").GetValue(general);
                    var list = mgr?.GetType().GetProperty("activeLoaders").GetValue(mgr) as System.Collections.IEnumerable;
                    var names = new List<string>();
                    if (list != null) foreach (var l in list) names.Add(l.GetType().FullName);
                    loaders = names.Contains("Google.XR.Cardboard.XRLoader") && names.Contains("UnityEngine.XR.ARCore.ARCoreLoader");
                    noAuto = !(bool)general.GetType().GetProperty("InitManagerOnStart").GetValue(general);
                }
            }
            C(loaders, "Proveedores Android: Cardboard + ARCore marcados");
            C(noAuto, "Initialize XR on Startup desactivado");
            C(InputHandlerIsBoth(), "Active Input Handling = Both");
            return !r.ToString().Contains("✘");
        }

        static bool InputHandlerIsBoth()
        {
            try
            {
                var so = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
                var prop = so.FindProperty("activeInputHandler");
                return prop != null && prop.intValue == 2;
            }
            catch { return false; }
        }

        // ------------------------------------------------------------------ 4
        [MenuItem("MR Platform/4. Compilar APK", priority = 20)]
        public static void BuildApk() => Build(false);

        [MenuItem("MR Platform/5. Compilar, instalar y ejecutar en el móvil (USB)", priority = 21)]
        public static void BuildAndRun() => Build(true);

        static void Build(bool run)
        {
            string path = $"Builds/MRPlatform_Fase0_{DateTime.Now:yyyyMMdd_HHmm}.apk";
            var rep = BuildCore(path, run, out string msg);
            Dialog("MR Platform — Build", msg);
        }

        public static BuildReport BuildCore(string path, bool run, out string msg)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            Directory.CreateDirectory("Builds");
            var opts = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                target = BuildTarget.Android,
                locationPathName = path,
                options = run ? BuildOptions.AutoRunPlayer : BuildOptions.None,
            };
            EditorUserBuildSettings.buildAppBundle = false;
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            var s = rep.summary;
            msg = $"Resultado: {s.result}\nErrores: {s.totalErrors}  Avisos: {s.totalWarnings}\nTamaño: {s.totalSize / (1024f * 1024f):F1} MB\nTiempo: {s.totalTime}\nAPK: {Path.GetFullPath(path)}";
            File.WriteAllText("Builds/ultimo_build.txt", msg + $"\nUnity {Application.unityVersion}\n");
            Debug.Log("[MRP] " + msg);
            return rep;
        }
    }
}
