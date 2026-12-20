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
            Button(m_Home.transform, "Modo A · Cardboard\n3DoF · lentes oficiales con el QR de tu visor", new Vector2(-470, 230), () => App.StartMode(AppMode.A));
            Button(m_Home.transform, "Modo B · ARCore 6DoF\nestéreo propio con el mismo modelo de lente", new Vector2(470, 230), () => App.StartMode(AppMode.B));
            Button(m_Home.transform, "Modo C · Cardboard + ARCore (experimental)\ninvestiga si ambos proveedores conviven", new Vector2(-470, 60), () => App.StartMode(AppMode.C));
            Button(m_Home.transform, "Informe del teléfono\ncapacidades medidas", new Vector2(470, 60), ShowReport);
            Button(m_Home.transform, "Compartir últimos resultados", new Vector2(-470, -110), ShareLatest);
            Button(m_Home.transform, "Salir", new Vector2(470, -110), Application.Quit);
            m_Status = Label(m_Home.transform, "", new Vector2(0, -330), 26, FontStyle.Normal, new Vector2(1800, 260));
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
            m_Status.text = (string.IsNullOrEmpty(message) ? "" : "AVISO: " + message + "\n\n") +
                            $"ARCore: {DeviceReport.ArCoreState}\nVisor: {ViewerParams.Effective().Model} — {ViewerParams.Effective().Source}\n{ViewerParams.LoadNote}\n{XRProviders.Describe()}\n" +
                            $"Archivos de resultados: {Application.persistentDataPath}";
        }

        public void Hide() { gameObject.SetActive(false); }

        void ShowReport()
        {
            m_LastReport = DeviceReport.Build();
            m_ReportText.text = m_LastReport + $"\n\nGuardado en: {DeviceReport.LastPath}";
            m_Home.SetActive(false); m_Report.SetActive(true);
        }

        void ShareLatest()
        {
            var dir = new DirectoryInfo(Application.persistentDataPath);
            var f = dir.GetFiles("resultados_*.txt").OrderByDescending(x => x.LastWriteTime).FirstOrDefault();
            if (f == null) { Show("Todavía no hay resultados: haz la «Prueba guiada» dentro de un modo VR."); return; }
            AndroidBridge.ShareText("MR Platform — resultados Fase 0", File.ReadAllText(f.FullName));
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

        static void Button(Transform parent, string label, Vector2 pos, Action onClick, Vector2? size = null)
        {
            var go = new GameObject("Boton", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos; rt.sizeDelta = size ?? new Vector2(860, 140);
            var img = go.AddComponent<Image>();
            img.color = new Color(0.15f, 0.3f, 0.5f);
            var b = go.AddComponent<UnityEngine.UI.Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(() => onClick());
            var t = Label(go.transform, label, Vector2.zero, 32, FontStyle.Bold, rt.sizeDelta - new Vector2(20, 10));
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
