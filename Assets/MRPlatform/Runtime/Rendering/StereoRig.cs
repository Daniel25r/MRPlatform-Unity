// Modo B: render estéreo propio con pose 6DoF de ARCore.
//  · Dos cámaras (ojo izq./der.) separadas por la distancia entre lentes del visor, con frustums
//    asimétricos calculados con el modelo de lente de Cardboard (MRP.MathCore.LensModel).
//  · Cada ojo dibuja a una RenderTexture con la densidad de píxeles física del centro de la lente.
//  · Una cámara ortográfica compone ambas texturas en pantalla con la malla de distorsión inversa
//    (la misma malla que genera el SDK oficial para esos parámetros).
using MRP.MathCore;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MRP.Runtime
{
    public class StereoRig : VRRig
    {
        public const int LayerLeftOnly = 28, LayerRightOnly = 29, LayerCompositor = 30;

        public delegate bool PoseSource(out Vector3 position, out Quaternion rotation);
        PoseSource m_Pose;
        PhoneSensors m_Sensors;
        bool m_Phone, m_Passthrough;
        public string RotationSource { get; private set; } = "ninguna";
        Camera m_Left, m_Right, m_Comp;
        RenderTexture m_RtL, m_RtR;
        MeshFilter m_MeshL, m_MeshR;
        Material m_MatL, m_MatR;
        LensModel m_Lens;
        string m_Info = "";
        bool m_Recentered;

        public override string ModeName => !m_Phone ? "Modo B · ARCore 6DoF + estéreo propio"
            : m_Passthrough ? "Modo A + cámara · mundo real 3DoF (prototipo)" : "Modo A · PRESENCE LAB 3DoF";
        public override bool Has6DoF => !m_Phone;

        /// <summary>
        /// Modo A sin plugin de Cardboard: estéreo propio + giro del sensor de Android leído directamente.
        /// En el teléfono real el plugin no entregaba el giro, cerraba la app al entrar y dejaba la pantalla
        /// negra al salir; aquí no se inicia ningún proveedor XR.
        /// </summary>
        public void InitPhone(bool passthrough)
        {
            m_Phone = true; m_Passthrough = passthrough;
            m_Sensors = new PhoneSensors();
            if (!m_Sensors.Start(true)) RotationSource = "NINGUNA: no se encontró sensor de rotación";
            Setup(PhonePose);
            if (passthrough)
            {
                m_Left.clearFlags = m_Right.clearFlags = CameraClearFlags.SolidColor;
                m_Left.backgroundColor = m_Right.backgroundColor = Color.black;
            }
            else
            {
                Walk = gameObject.AddComponent<WalkInPlace>();
                Walk.Sensors = m_Sensors; Walk.Head = Head; Walk.TrackingSpace = TrackingSpace;
                Walk.Enabled = Settings.WalkInPlace;
                var vig = gameObject.AddComponent<ComfortVignette>();
                var w = Walk; vig.Head = Head; vig.IsMoving = () => w != null && w.Moving;
            }
        }

        // Modelo de cuello (el mismo concepto que usa Cardboard): los ojos están 7.5 cm por encima y 8 cm por
        // delante del pivote del cuello, así al girar la cabeza los ojos se desplazan un poco como en la vida
        // real. NO es 6DoF: no sigue tu posición, solo da el paralaje natural del giro.
        static readonly Vector3 NeckToEyes = new Vector3(0, 0.075f, 0.08f);

        bool PhonePose(out Vector3 p, out Quaternion q)
        {
            p = Vector3.zero;
            if (m_Sensors == null || !m_Sensors.TryGetCameraRotation(out q)) { q = Quaternion.identity; return false; }
            RotationSource = "sensor Android: " + m_Sensors.RotationSensorName;
            p = q * NeckToEyes - NeckToEyes;
            return true;
        }
        public override bool SupportsLiveCalibration => true;

        public void Init(HeadTracking tracking) => Setup(tracking.TryGetHeadPose);

        void Setup(PoseSource pose)
        {
            m_Pose = pose;
            TrackingSpace = new GameObject("TrackingSpace").transform;
            TrackingSpace.SetParent(transform, false);
            Head = new GameObject("Head").transform;
            Head.SetParent(TrackingSpace, false);
            Head.gameObject.AddComponent<AudioListener>();

            m_Left = MakeEyeCamera("OjoIzquierdo", LayerRightOnly, -2);
            m_Right = MakeEyeCamera("OjoDerecho", LayerLeftOnly, -1);

            var compGo = new GameObject("Compositor");
            compGo.transform.SetParent(transform, false);
            compGo.transform.position = new Vector3(0, -500, 0);
            m_Comp = compGo.AddComponent<Camera>();
            m_Comp.clearFlags = CameraClearFlags.SolidColor;
            m_Comp.backgroundColor = Color.black;
            m_Comp.cullingMask = 1 << LayerCompositor;
            m_Comp.orthographic = true;
            m_Comp.nearClipPlane = 0.1f; m_Comp.farClipPlane = 10f;
            m_Comp.depth = 0;
            m_Comp.allowHDR = false; m_Comp.allowMSAA = false;
            var cd = compGo.AddComponent<UniversalAdditionalCameraData>();
            cd.renderShadows = false; cd.renderPostProcessing = false;

            m_MeshL = MakeMeshObject("MallaIzquierda", out m_MatL);
            m_MeshR = MakeMeshObject("MallaDerecha", out m_MatR);
            Rebuild();
            Application.onBeforeRender += ApplyPose;
        }

        Camera MakeEyeCamera(string name, int hiddenLayer, int depth)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Head, false);
            var c = go.AddComponent<Camera>();
            c.cullingMask = ~((1 << hiddenLayer) | (1 << LayerCompositor));
            c.clearFlags = CameraClearFlags.Skybox;
            c.nearClipPlane = 0.03f; c.farClipPlane = 1500f;
            c.depth = depth;
            c.allowHDR = false; c.allowMSAA = true;
            var cd = go.AddComponent<UniversalAdditionalCameraData>();
            cd.renderShadows = true; cd.renderPostProcessing = false;
            return c;
        }

        MeshFilter MakeMeshObject(string name, out Material mat)
        {
            var go = new GameObject(name);
            go.layer = LayerCompositor;
            go.transform.SetParent(m_Comp.transform, false);
            go.transform.localPosition = new Vector3(0, 0, 1);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mat = new Material(Resources.Load<Material>("MRP/Unlit"));
            mat.SetColor("_BaseColor", Color.white);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mf;
        }

        /// <summary>Recalcula lente, frustums, texturas y mallas con los parámetros actuales.</summary>
        public void Rebuild()
        {
            var p = ViewerParams.Effective();
            bool measured = ViewerParams.ScreenMeters(out double w, out double h, out var d);
            m_Lens = new LensModel(p, w, h);
            float ipd = p.InterLens;
            m_Left.transform.localPosition = new Vector3(-ipd / 2, 0, 0);
            m_Right.transform.localPosition = new Vector3(ipd / 2, 0, 0);

            int wp = Mathf.Max(d.widthPx, d.heightPx), hp = Mathf.Min(d.widthPx, d.heightPx);
            double ppmX = wp / w, ppmY = hp / h; // píxeles físicos por metro (con la corrección de escala)
            int msaa = Mathf.Clamp(Settings.Msaa, 1, 8);

            SetupEye(Eye.Left, m_Left, ref m_RtL, m_MeshL, m_MatL, ppmX, ppmY, msaa);
            SetupEye(Eye.Right, m_Right, ref m_RtR, m_MeshR, m_MatR, ppmX, ppmY, msaa);

            m_Comp.projectionMatrix = Matrix4x4.Ortho(-1, 1, -1, 1, 0.1f, 10f);

            var f = m_Lens.Fov(Eye.Left);
            float r2d = Mathf.Rad2Deg;
            m_Info = $"Pantalla {wp}x{hp} px, {w * 1000:F1}x{h * 1000:F1} mm ({(measured ? "medido con DisplayMetrics" : "NO medido: valor del Editor")})\n" +
                     $"Por ojo: FOV izq {f[0] * r2d:F1}° der {f[1] * r2d:F1}° abajo {f[2] * r2d:F1}° arriba {f[3] * r2d:F1}° " +
                     $"(H {(f[0] + f[1]) * r2d:F1}°, V {(f[2] + f[3]) * r2d:F1}°)\n" +
                     $"Textura por ojo {m_RtL.width}x{m_RtL.height} MSAA {msaa}x · {m_Lens.PixelsPerDegreeAtCenter(ppmX):F1} px físicos/grado en el centro\n" +
                     $"IPD (= separación de lentes) {ipd * 1000:F1} mm · {p.Model} — {p.Source}";
            Debug.Log("[MRP] StereoRig:\n" + m_Info);
        }

        void SetupEye(Eye eye, Camera cam, ref RenderTexture rt, MeshFilter mf, Material mat, double ppmX, double ppmY, int msaa)
        {
            m_Lens.FrustumTangents(eye, out double l, out double r, out double b, out double t);
            float n = cam.nearClipPlane;
            cam.projectionMatrix = Matrix4x4.Frustum((float)(l * n), (float)(r * n), (float)(b * n), (float)(t * n), n, cam.farClipPlane);

            m_Lens.EyeTextureSize(eye, ppmX, ppmY, Settings.RenderScale, 2048, out int tw, out int th);
            if (rt == null || rt.width != tw || rt.height != th || rt.antiAliasing != msaa)
            {
                if (rt != null) { cam.targetTexture = null; rt.Release(); Destroy(rt); }
                rt = new RenderTexture(tw, th, 24, RenderTextureFormat.ARGB32)
                {
                    name = "RT_" + eye, antiAliasing = msaa, useMipMap = false,
                    filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                };
                rt.Create();
                cam.targetTexture = rt;
            }
            mat.SetTexture("_BaseMap", rt);

            var data = m_Lens.BuildMesh(eye, 40);
            var verts = new Vector3[data.ndc.Length / 2];
            var uvs = new Vector2[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                verts[i] = new Vector3(data.ndc[i * 2], data.ndc[i * 2 + 1], 0);
                uvs[i] = new Vector2(data.uv[i * 2], data.uv[i * 2 + 1]);
            }
            var mesh = mf.sharedMesh != null ? mf.sharedMesh : new Mesh { name = "Distorsion_" + eye };
            mesh.Clear();
            mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = data.triangles;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(4, 4, 4));
            mf.sharedMesh = mesh;
        }

        void ApplyPose()
        {
            if (m_Pose == null || !m_Pose(out var p, out var q)) return;
            Head.localPosition = p;
            Head.localRotation = q;
            if (!m_Recentered) { m_Recentered = true; Recenter(); }
        }

        void LateUpdate() { m_Sensors?.Tick(Time.unscaledDeltaTime); ApplyPose(); }

        public override void Recenter()
        {
            if (!m_Phone) { PlaceTrackingSpace(TrackingSpace, Head); return; }
            // 3DoF: solo se gira el espacio (lo que miras pasa a ser el frente); la posición se conserva
            // (la que dejó caminar en el sitio).
            Vector3 f = Head.localRotation * Vector3.forward;
            float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            var pos = TrackingSpace.position;
            if (!m_Recentered) pos = new Vector3(0, Settings.EyeHeight, 0);
            pos.y = Settings.EyeHeight;
            TrackingSpace.rotation = Quaternion.Euler(0, -yaw, 0);
            TrackingSpace.position = pos;
        }

        public override void ApplyQuality() => Rebuild();
        public override void ApplyCalibration() => Rebuild();
        public override string RenderSummary()
        {
            if (!m_Phone) return m_Info;
            return $"Giro: {RotationSource} · {(m_Sensors != null ? m_Sensors.RotationHz : 0):F0} Hz (sin plugin Cardboard)\n" +
                   (Walk != null ? $"Caminar en el sitio: {(Walk.Enabled ? "SÍ" : "no")} · {Walk.Steps} pasos (no es seguimiento real de posición)\n" : "") +
                   m_Info;
        }

        void OnDestroy()
        {
            Application.onBeforeRender -= ApplyPose;
            m_Sensors?.Dispose();
            if (m_RtL != null) { m_RtL.Release(); Destroy(m_RtL); }
            if (m_RtR != null) { m_RtR.Release(); Destroy(m_RtR); }
        }
    }
}
