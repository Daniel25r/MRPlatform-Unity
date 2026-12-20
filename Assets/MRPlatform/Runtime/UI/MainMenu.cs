// Menú 2D (fuera del visor) construido con uGUI + Input System.
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MRP.Runtime
{
    public class MainMenu : MonoBehaviour
    {
        public MRPApp App;
        Canvas m_Canvas;
        Camera m_Cam;
        GameObject m_Home, m_Report;
        Text m_Status, m_ReportText;
        string m_LastReport = "";
        UnityEngine.UI.Button m_BtnB, m_BtnC;

        public void Build()
        {
            var camGo = new GameObject("CamaraMenu");
            camGo.transform.SetParent(transform, false);
            m_Cam = camGo.AddComponent<Camera>();
            m_Cam.clearFlags = CameraClearFlags.SolidColor;
            m_Cam.backgroundColor = new Color(0.04f, 0.05f, 0.07f);
            m_Cam.cullingMask = 0;

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
                DontDestroyOnLoad(es);
            }

            var cgo = new GameObject("Menu2D");
            cgo.transform.SetParent(transform, false);
            m_Canvas = cgo.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            cgo.AddComponent<GraphicRaycaster>();

            m_Home = Panel(cgo.transform, "Inicio");
            Label(m_Home.transform, "MR PLATFORM · Fase 0 — prueba de viabilidad en tu teléfono", new Vector2(0, 470), 46, FontStyle.Bold, new Vector2(1800, 70));
            Label(m_Home.transform, "Mete el teléfono en el visor después de elegir. Dentro: mira un botón 1 s o toca la pantalla para pulsarlo.", new Vector2(0, 405), 28, FontStyle.Normal, new Vector2(1800, 50));
            var big = new Vector2(860, 120);
            Button(m_Home.transform, "Modo A · PRESENCE LAB (VR)\n3DoF · casa virtual a escala real con las lentes de tu visor", new Vector2(-470, 250), () => App.StartMode(AppMode.A), big);
            Button(m_Home.transform, "Modo A + cámara (NUEVO)\nver tu habitación real dentro del visor · 3DoF", new Vector2(470, 250), () => App.StartMode(AppMode.P), big);
            m_BtnB = Button(m_Home.transform, "Modo B · ARCore 6DoF\nestéreo propio con el mismo modelo de lente", new Vector2(-470, 110), () => App.StartMode(AppMode.B), big);
            m_BtnC = Button(m_Home.transform, "Modo C · Cardboard + ARCore (experimental)\ninvestiga si ambos proveedores conviven", new Vector2(470, 110), () => App.StartMode(AppMode.C), big);
            Button(m_Home.transform, "Informe del teléfono\ncapacidades medidas", new Vector2(-470, -30), ShowReport, big);
            Button(m_Home.transform, "Compartir resultados y registro\n(mándamelo por WhatsApp o correo)", new Vector2(470, -30), ShareLatest, big);
            Button(m_Home.transform, "JUGAR: Globos (VR)", new Vector2(-470, -160), () => App.StartGame(false), new Vector2(860, 100));
            Button(m_Home.transform, "JUGAR: Globos en tu cuarto (cámara)", new Vector2(470, -160), () => App.StartGame(true), new Vector2(860, 100));
            Button(m_Home.transform, "Salir", new Vector2(0, -265), () => { Debug.Log("[MRP] Botón: Salir"); Application.Quit(); }, new Vector2(400, 80));
            m_Status = Label(m_Home.transform, "", new Vector2(0, -430), 22, FontStyle.Normal, new Vector2(1800, 220));
            m_Status.alignment = TextAnchor.UpperLeft;

            m_Report = Panel(cgo.transform, "Informe");
            m_ReportText = Scroll(m_Report.transform);
            Button(m_Report.transform, "Compartir", new Vector2(-300, -470), () => AndroidBridge.ShareText("MR Platform — informe del teléfono", m_LastReport), new Vector2(500, 90));
            Button(m_Report.transform, "Volver", new Vector2(300, -470), () => { m_Report.SetActive(false); m_Home.SetActive(true); }, new Vector2(500, 90));
            m_Report.SetActive(false);
        }

        public void Show(string message = null)
        {
            gameObject.SetActive(true);
            m_Cam.enabled = true;
            m_Home.SetActive(true); m_Report.SetActive(false);
            bool ar = MRPApp.ArcoreUsable;
            SetEnabled(m_BtnB, ar, "Modo B · NO DISPONIBLE\ntu teléfono no es compatible con ARCore");
            SetEnabled(m_BtnC, ar, "Modo C · NO DISPONIBLE\ntu teléfono no es compatible con ARCore");
            string crash = "";
            if (SessionLog.PreviousEndedUnexpectedly && !m_CrashShown)
            {
                string why = AndroidBridge.LastExitInfo();
                crash = "LA VEZ ANTERIOR LA APP SE CERRÓ SOLA" + (why != null ? $": {why}" : "") + ". Pulsa «Compartir resultados y registro» y mándamelo.\n";
                m_CrashText = crash;
                m_CrashShown = true;
            }
            else crash = m_CrashText;
            m_Status.text = crash + (string.IsNullOrEmpty(message) ? "" : "AVISO: " + message + "\n") +
                            $"ARCore: {DeviceReport.ArCoreState}\nVisor: {ViewerParams.Effective().Model} — {ViewerParams.Effective().Source}\n{ViewerParams.LoadNote}\n{XRProviders.Describe()}\n" +
                            $"Archivos de resultados: {Application.persistentDataPath}";
        }

        bool m_CrashShown; string m_CrashText = "";

        readonly System.Collections.Generic.Dictionary<UnityEngine.UI.Button, string> m_Labels = new System.Collections.Generic.Dictionary<UnityEngine.UI.Button, string>();

        void SetEnabled(UnityEngine.UI.Button b, bool on, string offLabel)
        {
            if (b == null) return;
            var t = b.GetComponentInChildren<Text>();
            if (t == null) return;
            if (!m_Labels.ContainsKey(b)) m_Labels[b] = t.text;
            b.interactable = on;
            t.text = on ? m_Labels[b] : offLabel;
            t.color = on ? Color.white : new Color(1, 1, 1, 0.5f);
        }

        public void Hide() { gameObject.SetActive(false); }

        void ShowReport()
        {
            Debug.Log("[MRP] Botón: Informe del teléfono");
            m_LastReport = DeviceReport.Build();
            m_ReportText.text = m_LastReport + $"\n\nGuardado en: {DeviceReport.LastPath}";
            m_Home.SetActive(false); m_Report.SetActive(true);
        }

        void ShareLatest()
        {
            Debug.Log("[MRP] Botón: Compartir");
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("MR PLATFORM — resultados y registro");
            try
            {
                var dir = new DirectoryInfo(Application.persistentDataPath);
                var f = dir.GetFiles("resultados_*.txt").OrderByDescending(x => x.LastWriteTime).FirstOrDefault();
                sb.AppendLine(f == null ? "(todavía no hay resultados de la prueba guiada)" : File.ReadAllText(f.FullName));
            }
            catch (Exception e) { sb.AppendLine("(no se pudieron leer los resultados: " + e.Message + ")"); }
            string exit = AndroidBridge.LastExitInfo();
            sb.AppendLine("\n== Último cierre según Android ==\n" + (exit ?? "no disponible"));
            sb.AppendLine("\n== Registro de la sesión anterior ==\n" + SessionLog.Tail(SessionLog.PreviousPath, 30000));
            sb.AppendLine("\n== Registro de esta sesión ==\n" + SessionLog.Tail(SessionLog.CurrentPath, 20000));
            AndroidBridge.ShareText("MR Platform — resultados y registro", sb.ToString());
        }

        // ---------------- ayudantes uGUI ----------------
        static GameObject Panel(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return go;
        }

        static Text Label(Transform parent, string s, Vector2 pos, int size, FontStyle style, Vector2 box)
        {
            var go = new GameObject("Texto", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos; rt.sizeDelta = box;
            var t = go.AddComponent<Text>();
            t.font = UI3D.Font; t.fontSize = size; t.fontStyle = style; t.text = s;
            t.color = Color.white; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        static UnityEngine.UI.Button Button(Transform parent, string label, Vector2 pos, Action onClick, Vector2? size = null)
        {
            var go = new GameObject("Boton", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos; rt.sizeDelta = size ?? new Vector2(860, 140);
            var img = go.AddComponent<Image>();
            img.color = new Color(0.15f, 0.3f, 0.5f);
            var b = go.AddComponent<UnityEngine.UI.Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(() =>
            {
                try { onClick(); }
                catch (Exception e) { Debug.LogException(e); }
            });
            Label(go.transform, label, Vector2.zero, 30, FontStyle.Bold, rt.sizeDelta - new Vector2(20, 10));
            return b;
        }

        static Text Scroll(Transform parent)
        {
            var view = new GameObject("Vista", typeof(RectTransform));
            view.transform.SetParent(parent, false);
            var vrt = view.GetComponent<RectTransform>();
            vrt.anchorMin = new Vector2(0.03f, 0.13f); vrt.anchorMax = new Vector2(0.97f, 0.97f); vrt.offsetMin = vrt.offsetMax = Vector2.zero;
            view.AddComponent<Image>().color = new Color(0, 0, 0, 0.4f);
            view.AddComponent<RectMask2D>();
            var sr = view.AddComponent<ScrollRect>();
            sr.horizontal = false;

            var content = new GameObject("Contenido", typeof(RectTransform));
            content.transform.SetParent(view.transform, false);
            var crt = content.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0, 1); crt.anchorMax = new Vector2(1, 1); crt.pivot = new Vector2(0.5f, 1);
            crt.offsetMin = new Vector2(20, 0); crt.offsetMax = new Vector2(-20, 0);
            var t = content.AddComponent<Text>();
            t.font = UI3D.Font; t.fontSize = 26; t.color = Color.white; t.alignment = TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            var fit = content.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = crt; sr.viewport = vrt;
            return t;
        }
    }
}
