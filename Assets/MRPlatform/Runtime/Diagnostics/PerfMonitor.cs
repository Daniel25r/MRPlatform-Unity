// Monitor de rendimiento. Todo lo que muestra es MEDIDO en el teléfono, salvo la línea de
// latencia total, que se etiqueta como ESTIMACIÓN (no hay fotodiodo).
// Guarda un CSV cada 5 s en Application.persistentDataPath para sesiones largas.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MRP.MathCore;
using UnityEngine;

namespace MRP.Runtime
{
    public class PerfMonitor : MonoBehaviour
    {
        public readonly FrameStats Frames = new FrameStats(600);
        public double CpuFrameMs = double.NaN, CpuMainMs = double.NaN, CpuRenderMs = double.NaN, GpuMs = double.NaN;
        public bool FrameTimingAvailable { get; private set; }
        public int Thermal { get; private set; } = -1;
        public float Headroom { get; private set; } = float.NaN;
        public float BatteryTemp { get; private set; } = float.NaN;
        public float CpuPercent { get; private set; } = -1;
        public float RssMb { get; private set; } = -1;
        public float DisplayHz { get; private set; }
        public int TargetFps { get; private set; }
        public float SessionSeconds => Time.realtimeSinceStartup - m_Start;
        public string CsvPath { get; private set; }

        // fuentes opcionales
        public HeadTracking Tracking;
        public ArcoreSession Arcore;
        public string ModeName = "menú";

        readonly FrameTiming[] m_Timing = new FrameTiming[1];
        float m_Start, m_Slow, m_Csv, m_Log;
        double m_SumFps, m_MinFps = double.MaxValue; int m_FpsSamples;
        readonly List<double> m_FpsHistory = new List<double>();

        void Start()
        {
            m_Start = Time.realtimeSinceStartup;
            CsvPath = Path.Combine(Application.persistentDataPath, $"rendimiento_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            File.WriteAllText(CsvPath, "t_s,modo,fps,p50_ms,p95_ms,p99_ms,saltos,cpu_frame_ms,cpu_main_ms,cpu_render_ms,gpu_ms,cpu_proc_pct,rss_mb,termico,margen_termico,bateria_c,bateria_pct,pantalla_hz,fps_objetivo,arcore_pose_hz,camara_fps,sensor_hz,edad_sensor_ms,retraso_arcore_ms,residuo_fusion_deg,latencia_estimada_ms\n");
            Debug.Log("[MRP] CSV de rendimiento: " + CsvPath);
        }

        public void SetTarget(int fps) => TargetFps = fps;

        void Update()
        {
            Frames.Add(Time.unscaledDeltaTime * 1000.0);

            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, m_Timing) > 0)
            {
                FrameTimingAvailable = true;
                CpuFrameMs = m_Timing[0].cpuFrameTime;
                CpuMainMs = m_Timing[0].cpuMainThreadFrameTime;
                CpuRenderMs = m_Timing[0].cpuRenderThreadFrameTime;
                GpuMs = m_Timing[0].gpuFrameTime > 0 ? m_Timing[0].gpuFrameTime : double.NaN;
            }

            float now = Time.realtimeSinceStartup;
            if (now - m_Slow > 1f)
            {
                m_Slow = now;
                Thermal = AndroidBridge.ThermalStatus;
                Headroom = AndroidBridge.ThermalHeadroom;
                CpuPercent = AndroidBridge.ProcessCpuPercent();
                RssMb = AndroidBridge.ProcessRssMb();
                float hz = AndroidBridge.CurrentRefreshRate;
                DisplayHz = hz > 0 ? hz : (float)Screen.currentResolution.refreshRateRatio.value;
                double fps = Frames.Fps;
                if (Frames.Count > 30) { m_SumFps += fps; m_FpsSamples++; m_MinFps = Math.Min(m_MinFps, fps); m_FpsHistory.Add(fps); }
            }
            if (now - m_Csv > 5f) { m_Csv = now; BatteryTemp = AndroidBridge.BatteryTemperatureC; WriteCsv(); }
            if (now - m_Log > 10f) { m_Log = now; Debug.Log("[MRP] " + OneLine()); }
        }

        /// <summary>Latencia movimiento→fotón ESTIMADA: edad del sensor al empezar a dibujar + trabajo de
        /// render (hilo de render o GPU, el mayor) + un periodo de refresco (escaneo de pantalla).</summary>
        public double EstimatedLatencyMs(out string how)
        {
            double sensor = Tracking != null ? Tracking.SensorAgeMs : double.NaN;
            double render = Max(CpuRenderMs, GpuMs);
            double scan = DisplayHz > 0 ? 1000.0 / DisplayHz : double.NaN;
            if (double.IsNaN(sensor) || double.IsNaN(render) || double.IsNaN(scan))
            {
                how = "no estimable (faltan medidas: " + (double.IsNaN(sensor) ? "sensor " : "") + (double.IsNaN(render) ? "render " : "") + (double.IsNaN(scan) ? "refresco" : "") + ")";
                return double.NaN;
            }
            how = $"estimación: sensor {sensor:F1} + render {render:F1} + escaneo {scan:F1} ms (sin fotodiodo)";
            return sensor + render + scan;
        }

        static double Max(double a, double b) => double.IsNaN(a) ? b : double.IsNaN(b) ? a : Math.Max(a, b);
        static string Ms(double v) => double.IsNaN(v) ? "n/m" : v.ToString("F1");

        public string ThermalText => Thermal switch
        {
            -1 => "no disponible", 0 => "normal", 1 => "leve", 2 => "moderado", 3 => "severo", 4 => "crítico", 5 => "emergencia", 6 => "apagado", _ => Thermal.ToString()
        };

        public string Hud()
        {
            var sb = new StringBuilder();
            double over = TargetFps > 0 ? 1500.0 / TargetFps : 25;
            sb.AppendLine(ModeName);
            sb.AppendLine($"FPS {Frames.Fps:F1} (objetivo {TargetFps}) · pantalla {DisplayHz:F0} Hz · p50 {Frames.Percentile(50):F1} p95 {Frames.Percentile(95):F1} p99 {Frames.Percentile(99):F1} ms · saltos {Frames.CountOver(over)}/{Frames.Count}");
            sb.AppendLine(FrameTimingAvailable
                ? $"CPU frame {Ms(CpuFrameMs)} · main {Ms(CpuMainMs)} · render {Ms(CpuRenderMs)} · GPU {Ms(GpuMs)} ms"
                : "CPU/GPU por fotograma: no medido (FrameTimingManager sin datos en este teléfono)");
            if (Arcore != null)
                sb.AppendLine($"ARCore: {Arcore.Status} · cámara {Arcore.CameraHz:F0} fps {Arcore.CameraConfig} · edad cámara {(double.IsNaN(Arcore.CameraAgeMs) ? Arcore.CameraAgeNote : Arcore.CameraAgeMs.ToString("F0") + " ms")}");
            if (Tracking != null) sb.AppendLine(Tracking.Summary());
            double lat = EstimatedLatencyMs(out string how);
            sb.AppendLine($"Latencia total: {(double.IsNaN(lat) ? "" : lat.ToString("F0") + " ms — ")}{how}");
            sb.AppendLine($"Térmico {ThermalText}{(float.IsNaN(Headroom) ? "" : $" (margen {Headroom:F2})")} · batería {(float.IsNaN(BatteryTemp) ? "n/m" : BatteryTemp.ToString("F1") + " °C")} {SystemInfo.batteryLevel * 100:F0}% · RAM proceso {(RssMb < 0 ? "n/m" : RssMb.ToString("F0") + " MB")} · CPU proceso {(CpuPercent < 0 ? "n/m" : CpuPercent.ToString("F0") + "%")}");
            sb.Append($"Sesión {TimeSpan.FromSeconds(SessionSeconds):mm\\:ss}");
            return sb.ToString();
        }

        string OneLine() => $"{ModeName} fps {Frames.Fps:F1} p95 {Frames.Percentile(95):F1}ms gpu {Ms(GpuMs)} térmico {ThermalText} rss {RssMb:F0}MB";

        public string Summary()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Duración medida: {TimeSpan.FromSeconds(SessionSeconds):hh\\:mm\\:ss}");
            if (m_FpsSamples > 0)
            {
                sb.AppendLine($"FPS medio {m_SumFps / m_FpsSamples:F1}, mínimo (1 s) {m_MinFps:F1}, objetivo {TargetFps}");
                if (m_FpsHistory.Count >= 120)
                {
                    double first = Avg(m_FpsHistory, 0, 60), last = Avg(m_FpsHistory, m_FpsHistory.Count - 60, 60);
                    sb.AppendLine($"Primer minuto {first:F1} FPS → último minuto {last:F1} FPS ({(last - first >= -1 ? "sin degradación apreciable" : "DEGRADACIÓN (posible calentamiento)")})");
                }
            }
            else sb.AppendLine("FPS: sin datos suficientes");
            sb.AppendLine($"Fotograma p50 {Frames.Percentile(50):F1} / p95 {Frames.Percentile(95):F1} / p99 {Frames.Percentile(99):F1} ms (últimos {Frames.Count})");
            sb.AppendLine($"Térmico final: {ThermalText}; batería {BatteryTemp:F1} °C; CSV: {CsvPath}");
            return sb.ToString();
        }

        static double Avg(List<double> l, int start, int n) { double s = 0; for (int i = 0; i < n; i++) s += l[start + i]; return s / n; }

        void WriteCsv()
        {
            try
            {
                var c = System.Globalization.CultureInfo.InvariantCulture;
                string F(double v) => double.IsNaN(v) ? "" : v.ToString("F2", c);
                double lat = EstimatedLatencyMs(out _);
                string line = string.Join(",",
                    F(SessionSeconds), ModeName.Replace(",", " "), F(Frames.Fps), F(Frames.Percentile(50)), F(Frames.Percentile(95)), F(Frames.Percentile(99)),
                    Frames.CountOver(TargetFps > 0 ? 1500.0 / TargetFps : 25).ToString(c), F(CpuFrameMs), F(CpuMainMs), F(CpuRenderMs), F(GpuMs),
                    CpuPercent < 0 ? "" : F(CpuPercent), RssMb < 0 ? "" : F(RssMb), Thermal.ToString(c), F(Headroom), F(BatteryTemp), F(SystemInfo.batteryLevel * 100),
                    F(DisplayHz), TargetFps.ToString(c),
                    Tracking != null ? F(Tracking.ArcorePoseHz) : "", Arcore != null ? F(Arcore.CameraHz) : "",
                    Tracking != null ? F(Tracking.SensorHz) : "", Tracking != null ? F(Tracking.SensorAgeMs) : "",
                    Tracking != null ? F(Tracking.ArcoreLagMs) : "", Tracking != null ? F(Tracking.FusionResidualDeg) : "", F(lat));
                File.AppendAllText(CsvPath, line + "\n");
            }
            catch (Exception e) { Debug.LogWarning("[MRP] CSV: " + e.Message); }
        }
    }

    /// <summary>Frecuencia de refresco: solo se piden modos que el panel declara (Display.getSupportedModes).</summary>
    public static class FrameRate
    {
        public static List<int> SupportedRates()
        {
            var rates = new List<int>();
            foreach (var m in AndroidBridge.GetDisplayModes())
            {
                int r = Mathf.RoundToInt(m.hz);
                if (!rates.Contains(r)) rates.Add(r);
            }
            if (rates.Count == 0) rates.Add(Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value));
            rates.Sort();
            return rates;
        }

        /// <summary>Aplica Settings.TargetHz (0 = máximo soportado). Devuelve el objetivo usado.</summary>
        public static int Apply()
        {
            var rates = SupportedRates();
            int target = Settings.TargetHz == 0 || !rates.Contains(Settings.TargetHz) ? rates[rates.Count - 1] : Settings.TargetHz;
            var cur = AndroidBridge.GetDisplay();
            int best = -1; float bestScore = float.MaxValue;
            foreach (var m in AndroidBridge.GetDisplayModes())
            {
                // mismo tamaño de pantalla (no cambiamos resolución), frecuencia más cercana
                bool sameSize = !cur.valid || (Mathf.Max(m.w, m.h) == Mathf.Max(cur.widthPx, cur.heightPx));
                float score = Mathf.Abs(m.hz - target) + (sameSize ? 0 : 1000);
                if (score < bestScore) { bestScore = score; best = m.id; }
            }
            if (best >= 0) AndroidBridge.RequestDisplayMode(best);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = target;
            Debug.Log($"[MRP] FPS objetivo {target} (soportados: {string.Join(", ", rates)})");
            return target;
        }
    }
}
