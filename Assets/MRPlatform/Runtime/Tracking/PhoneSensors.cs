// Lectura directa de los sensores de Android (SensorManager) con un AndroidJavaProxy, sin capas
// intermedias: así sabemos exactamente qué datos llegan.
//  · Orientación: TYPE_GAME_ROTATION_VECTOR (15, sin brújula, no deriva por imanes cercanos);
//    si no existe, TYPE_ROTATION_VECTOR (11).
//  · Aceleración lineal: TYPE_LINEAR_ACCELERATION (10) para detectar pasos al caminar en el sitio.
// Convenciones de Android: el vector de rotación lleva del sistema del teléfono (X derecha, Y arriba,
// Z saliendo de la pantalla, en vertical) al mundo ENU (X este, Y norte, Z arriba).
using System;
using UnityEngine;

namespace MRP.Runtime
{
    public class PhoneSensors : IDisposable
    {
        public string RotationSensorName { get; private set; } = "ninguno";
        public bool HasRotation => m_HaveRot;
        public float RotationHz { get; private set; }
        public float LinearAccelHz { get; private set; }

        readonly object m_Lock = new object();
        float m_Qx, m_Qy, m_Qz, m_Qw; bool m_HaveRot;
        Vector3 m_Accel; long m_AccelCount, m_RotCount;
        float m_HzWindow; long m_LastRot, m_LastAccel;
        AndroidJavaObject m_Manager;
        Listener m_Listener;

        class Listener : AndroidJavaProxy
        {
            readonly PhoneSensors m_Owner;
            public Listener(PhoneSensors o) : base("android.hardware.SensorEventListener") { m_Owner = o; }
            void onAccuracyChanged(AndroidJavaObject sensor, int accuracy) { }
            void onSensorChanged(AndroidJavaObject ev)
            {
                try
                {
                    float[] v = ev.Get<float[]>("values");
                    int type;
                    using (var s = ev.Get<AndroidJavaObject>("sensor")) type = s.Call<int>("getType");
                    m_Owner.OnSample(type, v);
                }
                catch (Exception) { }
                finally { ev.Dispose(); }
            }
        }

        public bool Start(bool withAccel)
        {
            if (!AndroidBridge.IsDevice) return false;
            try
            {
                m_Manager = AndroidBridge.Activity.Call<AndroidJavaObject>("getSystemService", "sensor");
                m_Listener = new Listener(this);
                var rot = m_Manager.Call<AndroidJavaObject>("getDefaultSensor", 15);
                if (rot == null) rot = m_Manager.Call<AndroidJavaObject>("getDefaultSensor", 11);
                if (rot != null)
                {
                    RotationSensorName = rot.Call<string>("getName") + (rot.Call<int>("getType") == 15 ? " (Game Rotation Vector)" : " (Rotation Vector)");
                    m_Manager.Call<bool>("registerListener", m_Listener, rot, 0); // SENSOR_DELAY_FASTEST
                }
                if (withAccel)
                {
                    var acc = m_Manager.Call<AndroidJavaObject>("getDefaultSensor", 10);
                    if (acc != null) m_Manager.Call<bool>("registerListener", m_Listener, acc, 1); // SENSOR_DELAY_GAME
                }
                Debug.Log("[MRP] Sensores Android: " + RotationSensorName);
                return rot != null;
            }
            catch (Exception e) { Debug.LogWarning("[MRP] Sensores Android: " + e.Message); return false; }
        }

        void OnSample(int type, float[] v)
        {
            if (v == null) return;
            lock (m_Lock)
            {
                if ((type == 15 || type == 11) && v.Length >= 3)
                {
                    m_Qx = v[0]; m_Qy = v[1]; m_Qz = v[2];
                    m_Qw = v.Length >= 4 ? v[3] : Mathf.Sqrt(Mathf.Max(0, 1 - v[0] * v[0] - v[1] * v[1] - v[2] * v[2]));
                    m_HaveRot = true; m_RotCount++;
                }
                else if (type == 10 && v.Length >= 3) { m_Accel = new Vector3(v[0], v[1], v[2]); m_AccelCount++; }
            }
        }

        /// <summary>Medir frecuencias reales (llamar cada frame).</summary>
        public void Tick(float dt)
        {
            m_HzWindow += dt;
            if (m_HzWindow < 1f) return;
            lock (m_Lock)
            {
                RotationHz = (m_RotCount - m_LastRot) / m_HzWindow; m_LastRot = m_RotCount;
                LinearAccelHz = (m_AccelCount - m_LastAccel) / m_HzWindow; m_LastAccel = m_AccelCount;
            }
            m_HzWindow = 0;
        }

        public Vector3 LinearAccel { get { lock (m_Lock) return m_Accel; } }

        /// <summary>
        /// Orientación de la cámara de Unity con el teléfono en horizontal (LandscapeLeft) para Unity
        /// (X este, Y arriba, Z norte). Se rotan los ejes de la pantalla con el cuaternión de Android
        /// (en ENU, mano derecha) y se pasan a Unity cambiando Y↔Z; así no se mezclan convenciones.
        /// </summary>
        public bool TryGetCameraRotation(out Quaternion q)
        {
            float x, y, z, w;
            lock (m_Lock) { if (!m_HaveRot) { q = Quaternion.identity; return false; } x = m_Qx; y = m_Qy; z = m_Qz; w = m_Qw; }
            // LandscapeLeft: la parte de arriba del teléfono queda a la izquierda.
            //   derecha de la pantalla = -Y del teléfono, arriba de la pantalla = +X, mirar hacia delante = -Z.
            Vector3 fwd = Rotate(x, y, z, w, new Vector3(0, 0, -1));
            Vector3 up = Rotate(x, y, z, w, new Vector3(1, 0, 0));
            q = Quaternion.LookRotation(new Vector3(fwd.x, fwd.z, fwd.y), new Vector3(up.x, up.z, up.y));
            return true;
        }

        static Vector3 Rotate(float x, float y, float z, float w, Vector3 v)
        {
            // v' = v + 2w(u×v) + 2u×(u×v), u = (x,y,z): fórmula estándar de mano derecha.
            var u = new Vector3(x, y, z);
            var t = 2f * Vector3.Cross(u, v);
            return v + w * t + Vector3.Cross(u, t);
        }

        public void Dispose()
        {
            try { if (m_Manager != null && m_Listener != null) m_Manager.Call("unregisterListener", m_Listener); }
            catch (Exception) { }
            m_Manager?.Dispose(); m_Manager = null; m_Listener = null;
        }
    }
}
