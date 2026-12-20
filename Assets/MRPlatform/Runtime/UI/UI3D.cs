// Interfaz 3D en el mundo (paneles anclados al mundo, botones por mirada). Nada aquí sigue a la cabeza
// salvo el retículo de la mirada, que por definición marca hacia dónde miras.
using System;
using UnityEngine;

namespace MRP.Runtime
{
    public static class UI3D
    {
        public const int GazeLayer = 27;
        static Font s_Font;
        public static Font Font => s_Font != null ? s_Font : (s_Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static TextMesh Text(Transform parent, string s, Vector3 localPos, float lineHeight, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var go = new GameObject("Texto");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = Font;
            tm.fontSize = 96;
            tm.characterSize = lineHeight / (tm.fontSize * 0.1f);
            tm.anchor = anchor;
            tm.alignment = anchor == TextAnchor.UpperLeft || anchor == TextAnchor.MiddleLeft || anchor == TextAnchor.LowerLeft ? TextAlignment.Left : TextAlignment.Center;
            tm.color = color;
            tm.richText = false;
            tm.text = s;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Font.material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return tm;
        }

        public static Transform Quad(Transform parent, Vector3 localPos, Vector2 size, Material mat, string name = "Fondo")
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(size.x, size.y, 1);
            // Quad de Unity mira a -Z; los paneles se orientan para que su -Z apunte al usuario.
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        public static GazeButton Button(Transform parent, string label, Vector3 localPos, Vector2 size, Action onClick)
        {
            var go = new GameObject("Boton_" + label);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.layer = GazeLayer;
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(size.x, size.y, 0.02f);
            var b = go.AddComponent<GazeButton>();
            b.Build(label, size, onClick);
            return b;
        }

        /// <summary>Orienta un objeto «tipo panel» (contenido hacia -Z) para que mire a un punto.</summary>
        public static void FaceTowards(Transform t, Vector3 viewer)
        {
            Vector3 dir = t.position - viewer; dir.y = 0;
            if (dir.sqrMagnitude < 1e-6f) return;
            t.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }
    }

    public class GazeButton : MonoBehaviour
    {
        public Action OnClick;
        public bool Interactable = true;
        TextMesh m_Label;
        Transform m_Fill;
        Material m_Bg;
        Vector2 m_Size;
        static readonly Color Normal = new Color(0.16f, 0.18f, 0.22f), Hover = new Color(0.22f, 0.38f, 0.62f), Disabled = new Color(0.12f, 0.12f, 0.12f);

        public void Build(string label, Vector2 size, Action onClick)
        {
            m_Size = size; OnClick = onClick;
            m_Bg = new Material(Resources.Load<Material>("MRP/Unlit"));
            m_Bg.SetColor("_BaseColor", Normal);
            UI3D.Quad(transform, Vector3.zero, size, m_Bg);
            var fillMat = Mats.Unlit("btnFill", new Color(0.35f, 0.7f, 1f));
            m_Fill = UI3D.Quad(transform, new Vector3(-size.x / 2, -size.y / 2 + 0.004f, -0.002f), new Vector2(0.0001f, 0.008f), fillMat, "Progreso");
            m_Label = UI3D.Text(transform, label, new Vector3(0, 0, -0.003f), Mathf.Min(size.y * 0.42f, 0.03f), Color.white);
        }

        public void SetLabel(string s) { if (m_Label != null) m_Label.text = s; }

        public void SetHover(bool on, float progress)
        {
            if (m_Bg == null) return;
            m_Bg.SetColor("_BaseColor", !Interactable ? Disabled : on ? Hover : Normal);
            float w = Mathf.Clamp01(progress) * m_Size.x;
            m_Fill.localScale = new Vector3(Mathf.Max(0.0001f, w), 0.008f, 1);
            m_Fill.localPosition = new Vector3(-m_Size.x / 2 + w / 2, -m_Size.y / 2 + 0.004f, -0.002f);
        }

        public void Click()
        {
            if (!Interactable) return;
            Debug.Log("[MRP] Botón: " + (m_Label != null ? m_Label.text : name));
            OnClick?.Invoke();
        }
    }

    /// <summary>Mirada: rayo desde el centro de los ojos. Selección por permanencia (1.1 s) o toque/gatillo.</summary>
    public class GazePointer : MonoBehaviour
    {
        public Transform Head;
        public const float Dwell = 1.1f;
        GazeButton m_Current;
        float m_Timer;
        Transform m_Reticle;

        void Start()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Reticulo";
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = Mats.Unlit("reticle", new Color(1f, 1f, 1f));
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Reticle = go.transform;
            m_Reticle.SetParent(transform, false);
        }

        void LateUpdate()
        {
            if (Head == null) return;
            var ray = new Ray(Head.position, Head.forward);
            float dist = 2.5f;
            GazeButton hit = null;
            if (Physics.Raycast(ray, out var h, 10f, 1 << UI3D.GazeLayer, QueryTriggerInteraction.Collide))
            {
                hit = h.collider.GetComponentInParent<GazeButton>();
                dist = h.distance - 0.01f;
            }
            if (hit != m_Current)
            {
                if (m_Current != null) m_Current.SetHover(false, 0);
                m_Current = hit; m_Timer = 0;
            }
            if (m_Current != null)
            {
                m_Timer += Time.unscaledDeltaTime;
                m_Current.SetHover(true, m_Timer / Dwell);
                if (m_Timer >= Dwell) { m_Current.Click(); m_Timer = -0.8f; }
            }
            m_Reticle.position = Head.position + Head.forward * dist;
            float s = Mathf.Max(0.004f, dist * (m_Current != null ? 0.012f : 0.008f));
            m_Reticle.localScale = new Vector3(s, s, s);
        }

        /// <summary>Clic inmediato sobre lo que se mira (toque de pantalla / gatillo del visor).</summary>
        public bool ClickNow()
        {
            if (m_Current == null) return false;
            m_Current.Click(); m_Timer = -0.8f;
            return true;
        }
    }
}
