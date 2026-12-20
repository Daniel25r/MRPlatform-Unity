// «Caminar en el sitio»: cada paso que das (el rebote de la cabeza, medido con el acelerómetro lineal
// del teléfono) te hace avanzar ~0.6 m hacia donde miras. NO es seguimiento real de posición (eso
// necesita ARCore, y este teléfono no es compatible): no sabe si caminas de lado o hacia atrás, y no
// detecta dónde estás en tu cuarto. Estado: PROTOTYPE, PENDING DEVICE TEST.
using UnityEngine;

namespace MRP.Runtime
{
    public class WalkInPlace : MonoBehaviour
    {
        public PhoneSensors Sensors;
        public Transform Head, TrackingSpace;
        public bool Enabled = true;
        public float StepLength = 0.6f;
        public float Threshold = 1.6f;   // m/s² de aceleración lineal para contar un paso
        // Límite exterior de seguridad (salón + pasillo + estudio). Las paredes las paran las colisiones.
        public Vector2 Min = new Vector2(-9.0f, -3.8f), Max = new Vector2(2.8f, 5.9f);
        const float BodyRadius = 0.22f;

        public int Steps { get; private set; }
        /// <summary>true mientras se está desplazando (para la viñeta de confort).</summary>
        public bool Moving => m_Pending.sqrMagnitude > 1e-6f || Time.unscaledTime - m_MoveEnd < 0.25f;
        float m_MoveEnd = -10;
        float m_LastStep = -10, m_PrevStep = -10, m_Smoothed, m_Peak;
        bool m_Above;
        Vector3 m_Pending;

        void Update()
        {
            if (Sensors == null || Head == null || TrackingSpace == null) return;
            float a = Sensors.LinearAccel.magnitude;
            m_Smoothed = Mathf.Lerp(m_Smoothed, a, 0.5f);
            float now = Time.unscaledTime;
            if (!m_Above && m_Smoothed > Threshold) { m_Above = true; m_Peak = m_Smoothed; }
            else if (m_Above)
            {
                m_Peak = Mathf.Max(m_Peak, m_Smoothed);
                if (m_Smoothed < Threshold * 0.6f)
                {
                    m_Above = false;
                    if (now - m_LastStep > 0.3f) OnStep(now);
                }
            }

            // Avance suave del paso pendiente (≈0.35 s por paso).
            if (m_Pending.sqrMagnitude > 1e-6f)
            {
                Vector3 d = Vector3.MoveTowards(Vector3.zero, m_Pending, StepLength / 0.35f * Time.deltaTime);
                m_Pending -= d;
                if (Blocked(d)) { m_Pending = Vector3.zero; d = Vector3.zero; }
                var p = TrackingSpace.position + d;
                p.x = Mathf.Clamp(p.x, Min.x, Max.x); p.z = Mathf.Clamp(p.z, Min.y, Max.y);
                TrackingSpace.position = p;
                m_MoveEnd = Time.unscaledTime;
            }
        }

        /// <summary>¿Choca el cuerpo (cápsula de 0.3 m a la altura de la cabeza) con paredes o muebles?</summary>
        bool Blocked(Vector3 delta)
        {
            float dist = delta.magnitude;
            if (dist < 1e-5f) return false;
            Vector3 head = Head.position;
            Vector3 feet = new Vector3(head.x, 0.35f, head.z); // por encima del suelo y de las alfombras
            Vector3 top = new Vector3(head.x, head.y - 0.1f, head.z);
            int mask = ~(1 << UI3D.GazeLayer);
            return Physics.CapsuleCast(feet, top, BodyRadius, delta / dist, dist + 0.05f, mask, QueryTriggerInteraction.Ignore);
        }

        void OnStep(float now)
        {
            // Hacen falta dos pasos seguidos (< 1.3 s) para empezar a moverse: girar la cabeza no camina.
            bool walking = now - m_LastStep < 1.3f && now - m_PrevStep < 2.6f;
            m_PrevStep = m_LastStep; m_LastStep = now;
            if (!Enabled || !walking) return;
            Vector3 f = Head.forward; f.y = 0;
            if (f.sqrMagnitude < 1e-4f) return;
            m_Pending += f.normalized * StepLength;
            Steps++;
        }
    }
}
