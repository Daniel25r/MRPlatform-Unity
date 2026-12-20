// Sensores del teléfono a través del giroscopio integrado de Unity (Input.gyro), sin puentes JNI propios.
// v0.4/v0.5 usaban un AndroidJavaProxy hecho a mano y la app empezó a cerrarse al entrar en VR justo en esa
// versión; esta implementación no toca Java en cada muestra.
//  · Input.gyro.attitude = vector de rotación de Android (mano derecha): lleva del sistema del teléfono
//    (X derecha, Y arriba, Z saliendo de la pantalla, en vertical) al mundo (X este, Y norte, Z arriba).
//  · Input.gyro.userAcceleration = aceleración sin gravedad, en g (se pasa a m/s²).
using System;
using UnityEngine;

namespace MRP.Runtime
{
    public class PhoneSensors : IDisposable
    {
        public string RotationSensorName { get; private set; } = "ninguno";
        public float RotationHz { get; private set; }
        public float LinearAccelHz => RotationHz;

        Quaternion m_Last;
        int m_Changes;
        float m_Window;
        bool m_Started, m_SeenData;

        public bool Start(bool withAccel)
        {
            if (!SystemInfo.supportsGyroscope)
            {
                RotationSensorName = "NINGUNO: el teléfono dice que no tiene giroscopio";
                Debug.LogWarning("[MRP] " + RotationSensorName);
                return false;
            }
            Input.gyro.enabled = true;
            Input.gyro.updateInterval = 1f / 120f; // Android lo limita a lo que soporte el sensor
            m_Started = true;
            RotationSensorName = "giroscopio del teléfono (Input.gyro)";
            Debug.Log("[MRP] Sensores: " + RotationSensorName);
            return true;
        }

        /// <summary>Medir la frecuencia real de muestras nuevas (llamar cada frame).</summary>
        public void Tick(float dt)
        {
            if (!m_Started) return;
            var q = Input.gyro.attitude;
            if (q != m_Last) { m_Changes++; m_Last = q; }
            m_Window += dt;
            if (m_Window >= 1f) { RotationHz = m_Changes / m_Window; m_Changes = 0; m_Window = 0; }
        }

        public Vector3 LinearAccel => m_Started ? Input.gyro.userAcceleration * 9.81f : Vector3.zero;

        /// <summary>
        /// Orientación de la cámara de Unity con el teléfono en horizontal (LandscapeLeft), en el mundo de
        /// Unity (X este, Y arriba, Z norte). Se giran los ejes de la pantalla con el cuaternión de Android y
        /// se pasan a Unity cambiando Y↔Z. (Equivale al conocido Euler(90,0,0)·(x,y,−z,−w), más el giro de
        /// 90° de la pantalla horizontal.)
        /// </summary>
        public bool TryGetCameraRotation(out Quaternion q)
        {
            q = Quaternion.identity;
            if (!m_Started) return false;
            var a = Input.gyro.attitude;
            if (!m_SeenData)
            {
                if (a.x == 0 && a.y == 0 && a.z == 0 && (a.w == 0 || a.w == 1)) return false; // aún sin datos
                m_SeenData = true;
            }
            // LandscapeLeft: arriba del teléfono a la izquierda → derecha de pantalla = −Y, arriba = +X, frente = −Z.
            Vector3 fwd = Rotate(a.x, a.y, a.z, a.w, new Vector3(0, 0, -1));
            Vector3 up = Rotate(a.x, a.y, a.z, a.w, new Vector3(1, 0, 0));
            q = Quaternion.LookRotation(new Vector3(fwd.x, fwd.z, fwd.y), new Vector3(up.x, up.z, up.y));
            return true;
        }

        static Vector3 Rotate(float x, float y, float z, float w, Vector3 v)
        {
            var u = new Vector3(x, y, z);
            var t = 2f * Vector3.Cross(u, v);
            return v + w * t + Vector3.Cross(u, t);
        }

        public void Dispose() { }
    }
}
