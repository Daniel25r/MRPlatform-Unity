// Sesión ARCore conducida directamente desde los subsistemas del XRLoader de ARCore.
// No se usan los componentes ARSession/ARCameraManager porque buscan el proveedor en
// XRManagerSettings.activeLoader, que en el Modo C es Cardboard. Así el mismo código sirve
// para el Modo B (solo ARCore) y el Modo C (Cardboard + ARCore).
// Mide: estado de tracking, fotogramas de cámara por segundo, edad del fotograma de cámara,
// resolución de la imagen de CPU, configuración de cámara y soporte de profundidad.
using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

namespace MRP.Runtime
{
    public class ArcoreSession : MonoBehaviour
    {
        XRSessionSubsystem m_Session;
        XRCameraSubsystem m_Camera;
        XRInputSubsystem m_Input;
        XRLoader m_Loader;

        public bool Running { get; private set; }
        public string Status { get; private set; } = "sin iniciar";
        public TrackingState Tracking { get; private set; } = TrackingState.None;
        public NotTrackingReason NotTracking { get; private set; }
        public float CameraHz { get; private set; }
        public double CameraAgeMs { get; private set; } = double.NaN;
        public string CameraAgeNote { get; private set; } = "no medido";
        public Vector2Int CpuImageSize { get; private set; }
        public string CameraConfig { get; private set; } = "?";
        public string DepthSupport { get; private set; } = "desconocido";
        public bool EverTracked { get; private set; }

        long m_LastTs; int m_Frames; float m_Window; bool m_ConfigChosen;

        public bool Begin(XRLoader loader)
        {
            m_Loader = loader;
            if (loader == null) { Status = "sin XRLoader de ARCore"; return false; }
            m_Session = loader.GetLoadedSubsystem<XRSessionSubsystem>();
            m_Camera = loader.GetLoadedSubsystem<XRCameraSubsystem>();
            m_Input = loader.GetLoadedSubsystem<XRInputSubsystem>();
            if (m_Session == null) { Status = "ARCore no creó el subsistema de sesión"; return false; }
            try
            {
                m_Session.Start();      // pide permiso de cámara e instala/actualiza ARCore si hace falta
                m_Camera?.Start();
                m_Input?.Start();
            }
            catch (Exception e) { Status = "Error iniciando ARCore: " + e.Message; Debug.LogError("[MRP] " + Status); return false; }
            Running = true;
            Status = "iniciando";
            var occ = loader.GetLoadedSubsystem<XROcclusionSubsystem>();
            if (occ != null) DepthSupport = occ.subsystemDescriptor.environmentDepthImageSupported.ToString();
            Debug.Log("[MRP] ARCore iniciado (sesión" + (m_Camera != null ? " + cámara" : "") + (m_Input != null ? " + pose" : "") + ")");
            return true;
        }

        void Update()
        {
            if (!Running) return;
            m_Session.Update(new XRSessionUpdateParams
            {
                screenOrientation = Screen.orientation,
                screenDimensions = new Vector2Int(Screen.width, Screen.height)
            });
            Tracking = m_Session.trackingState;
            NotTracking = m_Session.notTrackingReason;
            if (Tracking == TrackingState.Tracking) EverTracked = true;
            Status = Tracking == TrackingState.Tracking ? "rastreando" : $"{Tracking} ({NotTracking})";

            if (m_Camera != null && m_Camera.running)
            {
                var p = new XRCameraParams { zNear = 0.05f, zFar = 100f, screenWidth = Screen.width, screenHeight = Screen.height, screenOrientation = Screen.orientation };
                if (m_Camera.TryGetLatestFrame(p, out var frame) && frame.hasTimestamp && frame.timestampNs != m_LastTs)
                {
                    m_LastTs = frame.timestampNs;
                    m_Frames++;
                }
                if (!m_ConfigChosen && EverTracked) ChooseConfig();
            }

            m_Window += Time.unscaledDeltaTime;
            if (m_Window >= 1f)
            {
                CameraHz = m_Frames / m_Window;
                m_Frames = 0; m_Window = 0;
                MeasureCameraAge();
                if (m_Camera != null && m_Camera.running && m_Camera.TryAcquireLatestCpuImage(out var img))
                {
                    CpuImageSize = new Vector2Int(img.width, img.height);
                    img.Dispose();
                }
                if (DepthSupport == "Unknown" || DepthSupport == "desconocido")
                {
                    var occ = m_Loader.GetLoadedSubsystem<XROcclusionSubsystem>();
                    if (occ != null) DepthSupport = occ.subsystemDescriptor.environmentDepthImageSupported.ToString();
                }
            }
        }

        void MeasureCameraAge()
        {
            if (m_LastTs == 0) return;
            long now = AndroidBridge.ElapsedRealtimeNanos;
            if (now <= 0) { CameraAgeNote = "no medido (sin reloj de Android)"; return; }
            double age = (now - m_LastTs) / 1e6;
            // Solo es válido si la cámara usa la misma base de tiempo (BOOTTIME). Si no, se dice.
            if (age >= 0 && age < 1000) { CameraAgeMs = age; CameraAgeNote = "medido (reloj BOOTTIME)"; }
            else { CameraAgeMs = double.NaN; CameraAgeNote = "no comparable: la cámara usa otra base de tiempo"; }
        }

        /// <summary>Elige la configuración de cámara con más FPS (más FPS = poses de ARCore más frecuentes).</summary>
        void ChooseConfig()
        {
            m_ConfigChosen = true;
            try
            {
                using (var configs = m_Camera.GetConfigurations(Allocator.Temp))
                {
                    if (configs.Length == 0) { CameraConfig = "sin configuraciones"; return; }
                    int best = -1;
                    for (int i = 0; i < configs.Length; i++)
                    {
                        var c = configs[i];
                        if (best < 0) { best = i; continue; }
                        var b = configs[best];
                        int fc = c.framerate ?? 0, fb = b.framerate ?? 0;
                        bool better = fc > fb || (fc == fb && c.resolution.x < b.resolution.x && c.resolution.x >= 640);
                        if (better) best = i;
                    }
                    var chosen = configs[best];
                    var cur = m_Camera.currentConfiguration;
                    if (!cur.HasValue || cur.Value != chosen)
                    {
                        m_Camera.currentConfiguration = chosen;
                        Debug.Log("[MRP] Configuración de cámara ARCore: " + chosen);
                    }
                    CameraConfig = $"{chosen.resolution.x}x{chosen.resolution.y} @ {(chosen.framerate.HasValue ? chosen.framerate.Value + " fps" : "? fps")} (de {configs.Length})";
                }
            }
            catch (Exception e) { CameraConfig = "no se pudo cambiar: " + e.Message; }
        }

        void OnDestroy()
        {
            if (!Running) return;
            Running = false;
            try { m_Input?.Stop(); m_Camera?.Stop(); m_Session?.Stop(); }
            catch (Exception e) { Debug.LogWarning("[MRP] Parando ARCore: " + e.Message); }
        }
    }
}
