// Viñeta de confort: mientras te mueves de forma artificial (caminar en el sitio), los bordes de la
// vista se oscurecen y el campo visible se estrecha. Reduce el conflicto entre lo que ven los ojos y
// lo que siente el oído interno (la causa principal del mareo en VR). Se usan cuatro marcos negros
// opacos pegados a la cabeza (no hace falta transparencia). Quieto → la vista queda completa.
using UnityEngine;

namespace MRP.Runtime
{
    public class ComfortVignette : MonoBehaviour
    {
        public Transform Head;
        public System.Func<bool> IsMoving;
        public float OpenHalfAngle = 70f;   // quieto: fuera del campo de visión del visor
        public float MovingHalfAngle = 32f; // en movimiento: ventana central de ~64°
        const float Dist = 0.25f;

        Transform m_Root, m_L, m_R, m_T, m_B;
        float m_Angle;

        void Start()
        {
            m_Angle = OpenHalfAngle;
            m_Root = new GameObject("VinetaConfort").transform;
            m_Root.SetParent(Head, false);
            var mat = Mats.Unlit("vinetaNegra", Color.black);
            m_L = Frame(mat); m_R = Frame(mat); m_T = Frame(mat); m_B = Frame(mat);
            Apply();
        }

        Transform Frame(Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            go.transform.SetParent(m_Root, false);
            return go.transform;
        }

        void LateUpdate()
        {
            bool moving = IsMoving != null && IsMoving();
            float target = moving ? MovingHalfAngle : OpenHalfAngle;
            // Se cierra rápido al empezar a moverte y se abre despacio al parar.
            float speed = target < m_Angle ? 120f : 45f;
            float a = Mathf.MoveTowards(m_Angle, target, speed * Time.unscaledDeltaTime);
            if (!Mathf.Approximately(a, m_Angle)) { m_Angle = a; Apply(); }
        }

        void Apply()
        {
            float e = Dist * Mathf.Tan(m_Angle * Mathf.Deg2Rad); // borde interior de la ventana
            const float S = 2f; // tamaño de cada marco (sobra para tapar todo hacia fuera)
            m_L.localPosition = new Vector3(-e - S / 2, 0, Dist); m_L.localScale = new Vector3(S, S * 2, 1);
            m_R.localPosition = new Vector3(e + S / 2, 0, Dist);  m_R.localScale = new Vector3(S, S * 2, 1);
            m_T.localPosition = new Vector3(0, e + S / 2, Dist);  m_T.localScale = new Vector3(S * 2, S, 1);
            m_B.localPosition = new Vector3(0, -e - S / 2, Dist); m_B.localScale = new Vector3(S * 2, S, 1);
            m_Root.gameObject.SetActive(m_Angle < OpenHalfAngle - 0.5f);
        }
    }
}
