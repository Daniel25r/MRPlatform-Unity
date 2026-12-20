// Modos A y C: render del SDK oficial de Google Cardboard (corrección de lentes con el QR del visor).
//  · Modo A: orientación del rastreador de Cardboard (3DoF). Posición: ninguna (no hay 6DoF real).
//  · Modo C: Cardboard dibuja, pero la cámara la mueve HeadTracking (ARCore 6DoF + sensor).
//    Experimental: depende de que Unity aplique los desplazamientos de cada ojo de Cardboard
//    relativos al Transform de la cámara. Se verifica en el visor con la prueba guiada.
using Google.XR.Cardboard;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

namespace MRP.Runtime
{
    public class CardboardRig : VRRig
    {
        Camera m_Cam;
        HeadTracking m_Tracking;
        bool m_UseArcore, m_Recentered;
        int m_ParamsCount;

        public override string ModeName => m_UseArcore ? "Modo C · Cardboard + ARCore 6DoF (experimental)"
            : m_Passthrough ? "Modo A + cámara · mundo real 3DoF (prototipo)" : "Modo A · Cardboard 3DoF (lentes oficiales)";
        public override bool Has6DoF => m_UseArcore;
        public override bool SupportsLiveCalibration => true; // vía Api.SaveDeviceParams

        public event System.Action CloseRequested;

        bool m_Passthrough;

        public void Init(HeadTracking trackingOrNull, bool passthrough = false)
        {
            m_Passthrough = passthrough;
            m_Tracking = trackingOrNull;
            m_UseArcore = trackingOrNull != null;
            TrackingSpace = new GameObject("TrackingSpace").transform;
            TrackingSpace.SetParent(transform, false);
            TrackingSpace.position = new Vector3(0, Settings.EyeHeight, 0);

            var go = new GameObject("CardboardCamera");
            go.tag = "MainCamera";
            go.transform.SetParent(TrackingSpace, false);
            m_Cam = go.AddComponent<Camera>();
            m_Cam.nearClipPlane = 0.03f; m_Cam.farClipPlane = 1500f;
            m_Cam.clearFlags = passthrough ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
            m_Cam.backgroundColor = Color.black;
            // Las capas «solo ojo izquierdo/derecho» son del Modo B; aquí se ocultan ambas.
            m_Cam.cullingMask = ~((1 << StereoRig.LayerLeftOnly) | (1 << StereoRig.LayerRightOnly) | (1 << StereoRig.LayerCompositor));
            var cd = go.AddComponent<UniversalAdditionalCameraData>();
            cd.renderShadows = true; cd.renderPostProcessing = false;
            go.AddComponent<AudioListener>();
            Head = go.transform;

            // Giro de cabeza (3DoF). En el teléfono real la cámara NO giraba con TrackedPoseDriver + <XRHMD>,
            // así que la orientación la pone este script: la de Cardboard si se comprueba que cambia,
            // y si no, la del sensor de rotación de Android leído directamente (PhoneSensors).
            UnityEngine.XR.XRDevice.DisableAutoXRCameraTracking(m_Cam, true);
            if (!m_UseArcore)
            {
                m_Sensors = new PhoneSensors();
                m_Sensors.Start(true);
                if (!passthrough) // con la cámara se ve tu cuarto real: ahí no tiene sentido moverse
                {
                    Walk = gameObject.AddComponent<WalkInPlace>();
                    Walk.Sensors = m_Sensors; Walk.Head = go.transform; Walk.TrackingSpace = TrackingSpace;
                    Walk.Enabled = Settings.WalkInPlace;
                    var vig = gameObject.AddComponent<ComfortVignette>();
                    vig.Head = go.transform; var w = Walk; vig.IsMoving = () => w != null && w.Moving;
                }
                Application.onBeforeRender += ApplyPhonePose;
            }
            else Application.onBeforeRender += ApplyArcorePose;

            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.brightness = 1.0f;
            if (!Api.HasDeviceParams()) Api.ScanDeviceParams();
            ApplyQuality();
        }

        void Update()
        {
            if (Api.IsCloseButtonPressed) CloseRequested?.Invoke();
            if (Api.IsGearButtonPressed) Api.ScanDeviceParams();
            if (Api.HasNewDeviceParams())
            {
                Api.ReloadDeviceParams();
                ViewerParams.Reload(); // el SDK guardó el QR nuevo: el Modo B también lo usará
            }
            Api.UpdateScreenParams();
        }

        // ---------------------------------------------------------- giro 3DoF (Modo A)
        PhoneSensors m_Sensors;
        Quaternion m_LastXr = Quaternion.identity;
        bool m_XrMoves, m_PoseRecentered;
        float m_XrChecked;
        public string RotationSource { get; private set; } = "ninguna";
        public PhoneSensors Sensors => m_Sensors;
        public WalkInPlace Walk { get; private set; }

        bool TryXrRotation(out Quaternion q)
        {
            q = Quaternion.identity;
            var dev = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.CenterEye);
            if (!dev.isValid) dev = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head);
            if (!dev.isValid) return false;
            if (!dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyeRotation, out q) &&
                !dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out q)) return false;
            if (Quaternion.Angle(q, m_LastXr) > 0.05f && m_XrChecked > 0) m_XrMoves = true;
            m_LastXr = q; m_XrChecked += Time.unscaledDeltaTime;
            return true;
        }

        void ApplyPhonePose()
        {
            if (Head == null) return;
            bool xr = TryXrRotation(out var qx);
            if (xr && m_XrMoves) { Head.localRotation = qx; RotationSource = "Cardboard (XR)"; }
            else if (m_Sensors != null && m_Sensors.TryGetCameraRotation(out var qs)) { Head.localRotation = qs; RotationSource = "sensor Android: " + m_Sensors.RotationSensorName; }
            else { RotationSource = "NINGUNA (no llegan datos de giro)"; return; }
            Head.localPosition = Vector3.zero;
            if (!m_PoseRecentered) { m_PoseRecentered = true; Recenter(); }
        }

        void LateUpdate()
        {
            if (m_UseArcore) ApplyArcorePose();
            else { m_Sensors?.Tick(Time.unscaledDeltaTime); ApplyPhonePose(); }
        }

        void ApplyArcorePose()
        {
            if (m_Tracking == null || !m_Tracking.TryGetHeadPose(out var p, out var q)) return;
            Head.localPosition = p;
            Head.localRotation = q;
            if (!m_Recentered) { m_Recentered = true; Recenter(); }
        }

        public override void Recenter()
        {
            if (m_UseArcore) PlaceTrackingSpace(TrackingSpace, Head);
            else
            {
                // Gira el espacio para que lo que miras ahora quede al frente (+Z); se conserva la posición
                // (la del caminar en el sitio, si está activo).
                Vector3 f = Head.localRotation * Vector3.forward;
                float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                TrackingSpace.rotation = Quaternion.Euler(0, -yaw, 0);
                var p = TrackingSpace.position; p.y = Settings.EyeHeight; TrackingSpace.position = p;
            }
        }

        public override void ApplyQuality()
        {
            UnityEngine.XR.XRSettings.eyeTextureResolutionScale = Mathf.Clamp(Settings.RenderScale, 0.5f, 2f);
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null) urp.msaaSampleCount = Mathf.Clamp(Settings.Msaa, 1, 8);
        }

        /// <summary>Guarda los parámetros calibrados en el SDK (mismo formato que un QR) y los recarga.</summary>
        public override void ApplyCalibration()
        {
            string uri = ViewerParams.EffectiveUri();
            Settings.LastWrittenUri = uri;
            Api.SaveDeviceParams(uri);
            Api.ReloadDeviceParams();
            Debug.Log("[MRP] Calibración enviada a Cardboard: " + uri);
        }

        public override string RenderSummary()
        {
            var p = ViewerParams.Effective();
            string rot = m_UseArcore ? "" : $"Giro: {RotationSource}" + (m_Sensors != null ? $" · sensor {m_Sensors.RotationHz:F0} Hz" : "") + "\n" +
                (Walk != null ? $"Caminar en el sitio: {(Walk.Enabled ? "SÍ" : "no")} · {Walk.Steps} pasos (no es seguimiento real de posición)\n" : "");
            return rot + $"Render y corrección de lentes: SDK Cardboard 1.36.0 · escala de textura {UnityEngine.XR.XRSettings.eyeTextureResolutionScale:F2} " +
                   $"({UnityEngine.XR.XRSettings.eyeTextureWidth}x{UnityEngine.XR.XRSettings.eyeTextureHeight} por ojo)\nVisor: {p.Model} — {p.Source}" +
                   (m_UseArcore ? "" : "\nPosición: NO hay 6DoF en este modo (solo giro de cabeza)");
        }

        void OnDestroy()
        {
            if (m_UseArcore) Application.onBeforeRender -= ApplyArcorePose;
            else Application.onBeforeRender -= ApplyPhonePose;
            m_Sensors?.Dispose();
        }
    }
}
