// Passthrough 3DoF: imagen de la cámara trasera dentro del visor (Modo A + cámara).
// Qué es y qué NO es:
//  · La imagen va pegada a la cabeza, igual que la cámara va pegada al teléfono: al girar la cabeza
//    ves girar el mundo real como lo vería la cámara.
//  · Su tamaño angular sale del FOV real de la cámara (Camera2: focal y tamaño del sensor), así los
//    objetos se ven a su tamaño real en el centro. No hay profundidad: es UNA cámara, la misma imagen
//    va a los dos ojos, colocada a una distancia fija (se ve plana, como una pantalla grande).
//  · Latencia: la de WebCamTexture (no medida todavía). Estado: PROTOTYPE, PENDING DEVICE TEST.
using System.Collections;
using UnityEngine;

namespace MRP.Runtime
{
    public class Passthrough : MonoBehaviour
    {
        public const float Distance = 2.0f;
        public string Status { get; private set; } = "sin iniciar";
        public string Detail { get; private set; } = "";
        public bool Running => m_Tex != null && m_Tex.isPlaying;

        WebCamTexture m_Tex;
        Transform m_Quad;
        Material m_Mat;
        float m_HFov;
        int m_LastW, m_LastH, m_LastRot;
        bool m_LastMirror;

        /// <summary>Pide permiso de cámara (si falta). Debe llamarse ANTES de entrar al visor.</summary>
        public static IEnumerator EnsureCameraPermission(System.Action<bool> done)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            const string cam = UnityEngine.Android.Permission.Camera;
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(cam))
            {
                bool answered = false;
                var cb = new UnityEngine.Android.PermissionCallbacks();
                cb.PermissionGranted += _ => answered = true;
                cb.PermissionDenied += _ => answered = true;
                cb.PermissionDeniedAndDontAskAgain += _ => answered = true;
                UnityEngine.Android.Permission.RequestUserPermission(cam, cb);
                float t0 = Time.realtimeSinceStartup;
                while (!answered && Time.realtimeSinceStartup - t0 < 60f) yield return null;
            }
            done(UnityEngine.Android.Permission.HasUserAuthorizedPermission(cam));
#else
            yield return null;
            done(true);
#endif
        }

        /// <summary>Arranca la cámara trasera y coloca la imagen delante de <paramref name="head"/>.</summary>
        public bool Begin(Transform head)
        {
            if (!AndroidBridge.BackCameraFov(out m_HFov, out _, out string fovDetail))
            {
                Status = "No se pudo leer el FOV real de la cámara trasera: " + fovDetail;
                return false;
            }
            string device = null;
            foreach (var d in WebCamTexture.devices) if (!d.isFrontFacing) { device = d.name; break; }
            if (device == null) { Status = "No hay cámara trasera en WebCamTexture.devices"; return false; }

            m_Tex = new WebCamTexture(device, 1280, 720, 30);
            m_Tex.Play();
            if (!m_Tex.isPlaying) { Status = "La cámara no arrancó (¿permiso denegado o en uso?)"; return false; }

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "PassthroughCamara";
            var col = go.GetComponent<Collider>(); if (col != null) Destroy(col);
            m_Quad = go.transform;
            m_Quad.SetParent(head, false);
            m_Quad.localPosition = new Vector3(0, 0, Distance);
            m_Mat = new Material(Resources.Load<Material>("MRP/Unlit")) { name = "Passthrough" };
            m_Mat.SetColor("_BaseColor", Color.white);
            m_Mat.SetTexture("_BaseMap", m_Tex);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = m_Mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            m_Quad.localScale = Vector3.zero; // hasta que llegue el primer fotograma con su tamaño real
            Status = "cámara iniciada";
            Detail = $"{device} · {fovDetail}";
            Debug.Log("[MRP] Passthrough: " + Detail);
            return true;
        }

        void LateUpdate()
        {
            if (m_Tex == null || m_Quad == null || m_Tex.width <= 16) return;
            int rot = m_Tex.videoRotationAngle; bool mirror = m_Tex.videoVerticallyMirrored;
            if (m_Tex.width == m_LastW && m_Tex.height == m_LastH && rot == m_LastRot && mirror == m_LastMirror) return;
            m_LastW = m_Tex.width; m_LastH = m_Tex.height; m_LastRot = rot; m_LastMirror = mirror;

            // La salida 16:9 recorta el sensor 4:3 por arriba/abajo: el ancho (FOV horizontal) se conserva.
            float w = 2f * Distance * Mathf.Tan(m_HFov * 0.5f * Mathf.Deg2Rad);
            float h = w * m_Tex.height / m_Tex.width;
            // El ancho de la textura sigue al eje X del quad; la rotación del vídeo se compensa girándolo.
            m_Quad.localRotation = Quaternion.Euler(0, 0, -rot);
            m_Quad.localScale = new Vector3(w, h * (mirror ? -1 : 1), 1);
            Status = $"cámara {m_Tex.width}×{m_Tex.height}, rotación {rot}°";
            Debug.Log("[MRP] Passthrough: " + Status);
        }

        void OnDestroy()
        {
            if (m_Tex != null) { m_Tex.Stop(); Destroy(m_Tex); }
            if (m_Mat != null) Destroy(m_Mat);
        }
    }
}
