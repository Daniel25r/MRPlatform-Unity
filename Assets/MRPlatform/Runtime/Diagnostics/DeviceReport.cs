// Informe de capacidades del teléfono: solo datos leídos del sistema. Lo que no se puede leer
// aparece como «no disponible», y las conclusiones dicen de qué dato salen.
using System;
using System.IO;
using System.Linq;
using System.Text;
using MRP.MathCore;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MRP.Runtime
{
    public static class DeviceReport
    {
        public static string LastPath { get; private set; }
        public static string ArCoreState { get; private set; } = "sin comprobar";

        /// <summary>ArCoreApk puede responder UNKNOWN_CHECKING al principio; se reintenta unos segundos.</summary>
        public static System.Collections.IEnumerator CheckArCore()
        {
            for (int i = 0; i < 10; i++)
            {
                string s = AndroidBridge.ArCoreAvailability;
                ArCoreState = s ?? "no disponible (Editor o sin ArCoreApk)";
                if (s == null || !s.StartsWith("UNKNOWN")) yield break;
                yield return new WaitForSecondsRealtime(0.5f);
            }
        }

        public static string Build(string extra = null)
        {
            var sb = new StringBuilder();
            sb.AppendLine("MR PLATFORM — INFORME DEL TELÉFONO (Fase 0)");
            sb.AppendLine($"Fecha: {DateTime.Now:yyyy-MM-dd HH:mm:ss} · App {Application.version} · Unity {Application.unityVersion}");
            sb.AppendLine();
            sb.AppendLine("== Teléfono ==");
            sb.AppendLine($"Fabricante/modelo: {AndroidBridge.BuildField("MANUFACTURER") ?? "?"} {AndroidBridge.BuildField("MODEL") ?? SystemInfo.deviceModel}");
            sb.AppendLine($"Android {AndroidBridge.Release ?? "?"} (API {AndroidBridge.SdkInt}) · {SystemInfo.operatingSystem}");
            string soc = AndroidBridge.SdkInt >= 31 ? AndroidBridge.BuildField("SOC_MODEL") : null;
            sb.AppendLine($"SoC: {soc ?? AndroidBridge.BuildField("HARDWARE") ?? "?"} · CPU {SystemInfo.processorType} × {SystemInfo.processorCount} núcleos, {SystemInfo.processorFrequency} MHz");
            sb.AppendLine($"RAM: {SystemInfo.systemMemorySize} MB · GPU: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceVendor}) · {SystemInfo.graphicsDeviceVersion}");
            sb.AppendLine($"API gráfica: {SystemInfo.graphicsDeviceType} · textura máx. {SystemInfo.maxTextureSize} · MSAA RT: {SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32)}");
            sb.AppendLine();

            sb.AppendLine("== Pantalla ==");
            bool measured = ViewerParams.ScreenMeters(out double wM, out double hM, out var d);
            int wp = Mathf.Max(d.widthPx, d.heightPx), hp = Mathf.Min(d.widthPx, d.heightPx);
            double diag = Math.Sqrt(wM * wM + hM * hM) / 0.0254;
            sb.AppendLine($"Resolución física: {wp} × {hp} px · xdpi {d.xdpi:F1} ydpi {d.ydpi:F1} {(measured ? "(DisplayMetrics)" : "(NO medido)")}");
            sb.AppendLine($"Tamaño: {wM * 1000:F1} × {hM * 1000:F1} mm, diagonal {diag:F2}\" (escala de corrección {Settings.ScreenScale:F3})");
            sb.AppendLine("  Compruébalo con una regla: si el ancho real difiere, ajusta «Tamaño pantalla» en Calibración.");
            var modes = AndroidBridge.GetDisplayModes();
            sb.AppendLine("Modos de pantalla: " + (modes.Count == 0 ? "no disponible" : string.Join(", ", modes.Select(m => $"{m.w}x{m.h}@{m.hz:F0}Hz"))));
            sb.AppendLine($"Refresco actual: {AndroidBridge.CurrentRefreshRate:F1} Hz · Unity: {Screen.currentResolution.refreshRateRatio.value:F1} Hz");
            sb.AppendLine();

            sb.AppendLine("== Visor y resolución por ojo ==");
            var p = ViewerParams.Effective();
            sb.AppendLine(p.ToString());
            sb.AppendLine(ViewerParams.LoadNote);
            try
            {
                var lens = new LensModel(p, wM, hM);
                var f = lens.Fov(Eye.Left);
                double r2d = 180 / Math.PI;
                double ppm = wp / wM;
                sb.AppendLine($"FOV por ojo (modelo Cardboard): H {(f[0] + f[1]) * r2d:F1}°, V {(f[2] + f[3]) * r2d:F1}°");
                sb.AppendLine($"Píxeles físicos por ojo: {wp / 2} × {hp} (mitad de pantalla) · densidad en el centro: {lens.PixelsPerDegreeAtCenter(ppm):F1} px/grado");
                lens.EyeTextureSize(Eye.Left, ppm, hp / hM, 1.0, 4096, out int tw, out int th);
                sb.AppendLine($"Textura por ojo para 1:1 en el centro: {tw} × {th} (no se inventan píxeles: más allá solo suaviza)");
                sb.AppendLine("Referencia: Meta Quest 3 ≈ 25 px/grado; comparar con la cifra de arriba.");
            }
            catch (Exception e) { sb.AppendLine("Modelo de lente: error " + e.Message); }
            sb.AppendLine();

            sb.AppendLine("== Sensores (Android SensorManager) ==");
            var sensors = AndroidBridge.Sensors();
            if (sensors.Count == 0) sb.AppendLine("no disponible");
            foreach (var s in sensors.Where(s => s.type == 1 || s.type == 4 || s.type == 11 || s.type == 15 || s.type == 16 || s.type == 35))
                sb.AppendLine($"  [{s.type}] {s.name} ({s.vendor}) máx {s.maxHz:F0} Hz");
            sb.AppendLine("Input System: " + string.Join(", ", InputSystem.devices.Where(dv => dv is Sensor).Select(dv => dv.layout)));
            sb.AppendLine();

            sb.AppendLine("== Cámaras (Camera2) ==");
            var cams = AndroidBridge.Cameras();
            if (cams.Count == 0) sb.AppendLine("no disponible");
            foreach (var c in cams)
                sb.AppendLine($"  id {c.id}: {c.facing}, nivel HW {c.hwLevel}{(c.logicalMulti ? ", multi-cámara lógica" : "")}{(c.depthOutput ? ", salida de PROFUNDIDAD (sensor)" : "")}");
            sb.AppendLine();

            sb.AppendLine("== ARCore ==");
            sb.AppendLine($"Disponibilidad (ArCoreApk): {ArCoreState}");
            sb.AppendLine("Soporte de profundidad: se mide al entrar en el Modo B (ver resultados de esa sesión).");
            sb.AppendLine();

            sb.AppendLine("== Estado ==");
            sb.AppendLine($"Térmico: {AndroidBridge.ThermalStatus} · batería {AndroidBridge.BatteryTemperatureC:F1} °C {SystemInfo.batteryLevel * 100:F0}% ({SystemInfo.batteryStatus})");
            sb.AppendLine(XRProviders.Describe());
            sb.AppendLine();

            sb.AppendLine("== Conclusiones (de los datos de arriba) ==");
            bool arcoreOk = ArCoreState != null && ArCoreState.StartsWith("SUPPORTED");
            sb.AppendLine(arcoreOk
                ? "• 6DoF: POSIBLE con ARCore (Modo B/C). Requiere luz y textura en el entorno; la cámara trasera debe ver."
                : "• 6DoF: NO disponible (ARCore no soportado o no instalado). Solo 3DoF (Modo A). No se simulará 6DoF.");
            bool hasGameRV = sensors.Any(s => s.type == 15);
            sb.AppendLine(hasGameRV ? "• Orientación: hay Game Rotation Vector → giro a frecuencia de pantalla." : "• Orientación: sin Game Rotation Vector; se usará el Rotation Vector o ARCore.");
            sb.AppendLine(cams.Any(c => c.depthOutput) ? "• Profundidad: hay cámara con salida de profundidad por hardware." : "• Profundidad del entorno: sin sensor ToF declarado; ARCore Depth (si está) es ESTIMADA por movimiento.");
            sb.AppendLine("• Manos: requieren la cámara trasera + modelo de visión (fase posterior). No implementado en Fase 0.");
            if (!string.IsNullOrEmpty(extra)) { sb.AppendLine(); sb.AppendLine(extra); }

            string text = sb.ToString();
            try
            {
                LastPath = Path.Combine(Application.persistentDataPath, $"informe_telefono_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
                File.WriteAllText(LastPath, text);
            }
            catch (Exception e) { Debug.LogWarning("[MRP] Informe: " + e.Message); }
            Debug.Log("[MRP] " + text);
            return text;
        }
    }
}
