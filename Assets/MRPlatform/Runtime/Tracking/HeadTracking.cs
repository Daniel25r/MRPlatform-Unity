// Pose de cabeza para los modos B y C: posición 6DoF de ARCore + orientación fusionada con el
// sensor de rotación del teléfono (GameRotationVector, sin magnetómetro) a frecuencia de pantalla.
// Estados honestos:
//   Calibrando → hay que mover la cabeza; se usa la orientación de ARCore tal cual (a ~30 Hz).
//   Fusionado  → orientación a frecuencia de pantalla con residuo medido ≤ 3°.
//   Sin fusión → el residuo nunca bajó de 3°: se queda la orientación de ARCore (con judder) y se informa.
using System.Collections.Generic;
using System.Threading.Tasks;
using MRP.MathCore;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using XRInputDevice = UnityEngine.XR.InputDevice;
using XRCommonUsages = UnityEngine.XR.CommonUsages;

namespace MRP.Runtime
{
    public enum FusionState { WaitingForArcore, Calibrating, Fused, ArcoreOnly }

    public class HeadTracking : MonoBehaviour
    {
        public FusionState State { get; private set; } = FusionState.WaitingForArcore;
        public string StateNote { get; private set; } = "";
        public bool HasPose { get; private set; }
        public bool PoseTracked { get; private set; }

        // ---- medidas ----
        public float ArcorePoseHz { get; private set; }
        public float SensorHz { get; private set; }
        public double SensorAgeMs { get; private set; } = double.NaN;  // edad de la última muestra del sensor al renderizar
        public double ArcoreLagMs => m_Cal != null ? m_Cal.LagSec * 1000 : double.NaN;
        public double FusionResidualDeg => m_Cal != null && m_Cal.ResidualDeg < 1e6 ? m_Cal.ResidualDeg : double.NaN;
        public double FusionErrorDeg => m_Filter != null ? m_Filter.ErrorDeg : double.NaN;
        public string SensorName { get; private set; } = "ninguno";

        readonly GyroHistory m_Gyro = new GyroHistory(2048);
        readonly List<TimedQuat> m_ArSamples = new List<TimedQuat>();
        readonly PositionPredictor m_Pos = new PositionPredictor();
        FusionCalibration m_Cal;
        HeadOrientationFilter m_Filter;
        Task<FusionCalibration> m_Solving;
        Task<double> m_Refining;
        double m_RefineResidual;
        int m_Attempts;
        double m_LastSolveTime, m_LastRefine;

        AttitudeSensor m_Sensor;
        Vector3 m_LastArPos; Quaternion m_LastArRot; bool m_HaveAr;
        Quaternion m_ArRot = Quaternion.identity;
        int m_ArCount, m_SensorCount; float m_Window;
        double m_LastSensorT;

        void OnEnable()
        {
            FindSensor();
            Application.onBeforeRender += OnBeforeRender;
        }

        void OnDisable()
        {
            Application.onBeforeRender -= OnBeforeRender;
        }

        void FindSensor()
        {
            // Preferimos GameRotationVector (sin brújula: no salta cerca de metales/imanes del visor).
            foreach (var d in InputSystem.devices)
                if (d is AttitudeSensor a && d.layout.Contains("GameRotationVector")) m_Sensor = a;
            if (m_Sensor == null) m_Sensor = AttitudeSensor.current;
            if (m_Sensor == null) { SensorName = "no hay sensor de orientación"; return; }
            if (!m_Sensor.enabled) InputSystem.EnableDevice(m_Sensor);
            try { m_Sensor.samplingFrequency = 200; } catch { /* algunos dispositivos no lo permiten */ }
            SensorName = m_Sensor.layout;
        }

        void SampleSensor()
        {
            if (m_Sensor == null || !m_Sensor.enabled) return;
            double t = m_Sensor.lastUpdateTime;
            if (t <= m_LastSensorT) return;
            m_LastSensorT = t;
            Quaternion q = m_Sensor.attitude.ReadValue();
            if (q.x == 0 && q.y == 0 && q.z == 0 && q.w == 0) return;
            m_Gyro.Add(t, Conv.ToM(q));
            m_SensorCount++;
        }

        static readonly List<XRInputDevice> s_Devices = new List<XRInputDevice>();

        /// <summary>Lee la pose del dispositivo de ARCore. En el Modo C también existe el casco de Cardboard
        /// (HeadMounted, solo rotación); ese se descarta para no confundir 3DoF con 6DoF.</summary>
        static bool TryReadArcorePose(out Vector3 p, out Quaternion r, out bool tracked)
        {
            p = default; r = Quaternion.identity; tracked = false;
            InputDevices.GetDevices(s_Devices);
            for (int pass = 0; pass < 2; pass++)
                foreach (var d in s_Devices)
                {
                    if (!d.isValid) continue;
                    bool hmd = (d.characteristics & InputDeviceCharacteristics.HeadMounted) != 0;
                    if (pass == 0 && hmd) continue;
                    if (pass == 1 && (!hmd || XRProviders.Active != XRMode.ArcoreOnly)) continue;
                    bool ok = (d.TryGetFeatureValue(XRCommonUsages.devicePosition, out p) && d.TryGetFeatureValue(XRCommonUsages.deviceRotation, out r))
                           || (d.TryGetFeatureValue(XRCommonUsages.centerEyePosition, out p) && d.TryGetFeatureValue(XRCommonUsages.centerEyeRotation, out r));
                    if (!ok) continue;
                    if (d.TryGetFeatureValue(XRCommonUsages.trackingState, out InputTrackingState ts))
                        tracked = (ts & InputTrackingState.Position) != 0;
                    else tracked = true;
                    return true;
                }
            return false;
        }

        void PollArcore()
        {
            if (!TryReadArcorePose(out var p, out var r, out bool tracked)) return;
            PoseTracked = tracked;
            if (m_HaveAr && p == m_LastArPos && r == m_LastArRot) return; // misma muestra
            m_HaveAr = true; m_LastArPos = p; m_LastArRot = r;
            if (!tracked) return;
            double t = Time.realtimeSinceStartupAsDouble;
            m_ArCount++;
            HasPose = true;
            m_ArRot = r;
            m_Pos.Add(t, Conv.ToM(p));
            var tq = new TimedQuat(t, Conv.ToM(r));
            m_ArSamples.Add(tq);
            while (m_ArSamples.Count > 0 && t - m_ArSamples[0].t > 4.0) m_ArSamples.RemoveAt(0);
            if (m_Filter != null) m_Filter.OnArcoreSample(t, tq.q, m_Gyro);
            if (State == FusionState.WaitingForArcore) State = m_Sensor != null ? FusionState.Calibrating : FusionState.ArcoreOnly;
        }

        void Update()
        {
            SampleSensor();
            PollArcore();
            HandleCalibration();
            m_Window += Time.unscaledDeltaTime;
            if (m_Window >= 1f)
            {
                ArcorePoseHz = m_ArCount / m_Window; SensorHz = m_SensorCount / m_Window;
                m_ArCount = 0; m_SensorCount = 0; m_Window = 0;
            }
        }

        void HandleCalibration()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (m_Solving != null)
            {
                if (!m_Solving.IsCompleted) return;
                var cal = m_Solving.IsFaulted ? null : m_Solving.Result;
                m_Solving = null;
                if (cal != null && cal.ResidualDeg <= FusionSolver.MaxGoodResidualDeg)
                {
                    m_Cal = cal;
                    m_Filter = new HeadOrientationFilter(cal);
                    State = FusionState.Fused;
                    StateNote = $"fusión OK: residuo {cal.ResidualDeg:F2}°, retraso ARCore {cal.LagSec * 1000:F0} ms, espejo {(cal.Mirror ? "sí" : "no")}";
                    m_LastRefine = now;
                    Debug.Log("[MRP] " + StateNote);
                }
                else
                {
                    m_Attempts += cal != null && cal.ResidualDeg < 1e6 ? 1 : 0;
                    StateNote = cal == null ? "error al calibrar" : cal.Message + (cal.ResidualDeg < 1e6 ? $" (residuo {cal.ResidualDeg:F1}°)" : "");
                    if (m_Attempts >= 4)
                    {
                        State = FusionState.ArcoreOnly;
                        StateNote = "Sin fusión: el sensor no coincide con ARCore (residuo > 3°). Se usa la orientación de ARCore (puede verse a saltos).";
                        Debug.LogWarning("[MRP] " + StateNote);
                    }
                }
                return;
            }

            if (State == FusionState.Calibrating && m_ArSamples.Count >= 60 && now - m_LastSolveTime > 1.5)
            {
                m_LastSolveTime = now;
                var samples = new List<TimedQuat>(m_ArSamples);
                var gyro = m_Gyro.Snapshot();
                m_Solving = Task.Run(() => FusionSolver.Solve(samples, gyro));
            }

            // Re-medir el retraso cada 10 s (varía con la carga y la temperatura).
            if (State == FusionState.Fused)
            {
                if (m_Refining != null && m_Refining.IsCompleted)
                {
                    if (!m_Refining.IsFaulted && m_RefineResidual <= FusionSolver.MaxGoodResidualDeg)
                    {
                        m_Cal.LagSec = m_Refining.Result;
                        m_Cal.ResidualDeg = m_RefineResidual;
                    }
                    m_Refining = null;
                }
                else if (m_Refining == null && now - m_LastRefine > 10 && m_ArSamples.Count >= 60)
                {
                    m_LastRefine = now;
                    var samples = new List<TimedQuat>(m_ArSamples);
                    var gyro = m_Gyro.Snapshot();
                    var cal = m_Cal;
                    m_Refining = Task.Run(() => { double r; double lag = FusionSolver.RefineLag(samples, gyro, cal, out r); m_RefineResidual = r; return lag; });
                }
            }
        }

        void OnBeforeRender()
        {
            // Actualización tardía: se vuelve a leer la última muestra justo antes de dibujar.
            SampleSensor();
            PollArcore();
            if (m_Gyro.Count > 0) SensorAgeMs = (Time.realtimeSinceStartupAsDouble - m_Gyro.Latest.t) * 1000.0;
        }

        /// <summary>Pose del teléfono (cámara de ARCore) en el espacio de tracking para el instante actual.</summary>
        public bool TryGetDevicePose(out Vector3 position, out Quaternion rotation)
        {
            position = default; rotation = Quaternion.identity;
            if (!HasPose) return false;
            double now = Time.realtimeSinceStartupAsDouble;
            double pred = Settings.PredictionMs / 1000.0;
            rotation = State == FusionState.Fused && m_Filter != null
                ? Conv.ToU(m_Filter.Predict(m_Gyro, now, pred))
                : m_ArRot;
            position = Conv.ToU(m_Pos.Predict(now, pred, Settings.PositionExtrapolation));
            return true;
        }

        /// <summary>Pose del centro de los ojos: la del teléfono más el desplazamiento cámara→ojos (ajustable).</summary>
        public bool TryGetHeadPose(out Vector3 position, out Quaternion rotation)
        {
            if (!TryGetDevicePose(out position, out rotation)) return false;
            position += rotation * new Vector3(Settings.EyeOffsetX, Settings.EyeOffsetY, Settings.EyeOffsetZ);
            return true;
        }

        public string Summary() =>
            $"Fusión: {State} {StateNote}\nSensor: {SensorName} {SensorHz:F0} Hz, edad al render {(double.IsNaN(SensorAgeMs) ? "no medida" : SensorAgeMs.ToString("F1") + " ms")}\n" +
            $"Pose ARCore: {ArcorePoseHz:F0} Hz, retraso vs sensor {(double.IsNaN(ArcoreLagMs) ? "no medido" : ArcoreLagMs.ToString("F0") + " ms")}, " +
            $"residuo {(double.IsNaN(FusionResidualDeg) ? "-" : FusionResidualDeg.ToString("F2") + "°")}, error filtrado {(double.IsNaN(FusionErrorDeg) ? "-" : FusionErrorDeg.ToString("F2") + "°")}";
    }

    public static class Conv
    {
        public static Quat ToM(Quaternion q) => new Quat(q.w, q.x, q.y, q.z);
        public static Quaternion ToU(Quat q) => new Quaternion((float)q.x, (float)q.y, (float)q.z, (float)q.w);
        public static Vec3 ToM(Vector3 v) => new Vec3(v.x, v.y, v.z);
        public static Vector3 ToU(Vec3 v) => new Vector3((float)v.x, (float)v.y, (float)v.z);
    }
}
