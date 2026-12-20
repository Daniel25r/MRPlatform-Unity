// Núcleo de la app Fase 0: arranque, menú, y entrada/salida de cada modo VR.
using System.Collections;
using Google.XR.Cardboard;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MRP.Runtime
{
    public enum AppMode { Menu, A, B, C }

    public static class MRPBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Object.FindAnyObjectByType<MRPApp>() != null) return;
            var go = new GameObject("MRPApp");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<MRPApp>();
        }
    }

    public class MRPApp : MonoBehaviour
    {
        public AppMode Mode { get; private set; } = AppMode.Menu;
        MainMenu m_Menu;
        WorldBuilder m_World;
        PerfMonitor m_Perf;
        VRRig m_Rig;
        VRPanel m_Panel;
        GazePointer m_Gaze;
        HeadTracking m_Tracking;
        ArcoreSession m_Arcore;
        GameObject m_ModeRoot;
        bool m_Busy;
        float m_TouchStart = -1;

        void Start()
        {
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Application.runInBackground = false;
            Debug.Log($"[MRP] Inicio · {SystemInfo.deviceModel} · {SystemInfo.operatingSystem} · Unity {Application.unityVersion}");

            ViewerParams.Reload();
            m_Perf = gameObject.AddComponent<PerfMonitor>();
            m_Perf.SetTarget(FrameRate.Apply());

            m_World = new GameObject("Mundo").AddComponent<WorldBuilder>();
            DontDestroyOnLoad(m_World.gameObject);
            m_World.Build();

            m_Menu = new GameObject("Menu").AddComponent<MainMenu>();
            DontDestroyOnLoad(m_Menu.gameObject);
            m_Menu.App = this;
            m_Menu.Build();
            StartCoroutine(InitialChecks());
        }

        IEnumerator InitialChecks()
        {
            yield return DeviceReport.CheckArCore();
            m_Menu.Show();
        }

        public void StartMode(AppMode mode)
        {
            if (m_Busy || Mode != AppMode.Menu) return;
            StartCoroutine(StartModeRoutine(mode));
        }

        IEnumerator StartModeRoutine(AppMode mode)
        {
            m_Busy = true;
            m_Menu.Hide();
            yield return null;
            string error = null;
            m_ModeRoot = new GameObject("Modo_" + mode);

            if (mode == AppMode.A)
            {
                if (!XRProviders.StartCardboard()) error = XRProviders.LastError;
                else
                {
                    var rig = m_ModeRoot.AddComponent<CardboardRig>();
                    rig.Init(null);
                    rig.CloseRequested += ReturnToMenu;
                    m_Rig = rig;
                }
            }
            else
            {
                bool ok = mode == AppMode.B ? XRProviders.StartArcore() : XRProviders.StartCardboardPlusArcore();
                if (!ok) error = XRProviders.LastError;
                else
                {
                    m_Arcore = m_ModeRoot.AddComponent<ArcoreSession>();
                    if (!m_Arcore.Begin(XRProviders.ArcoreLoader)) error = m_Arcore.Status;
                    else
                    {
                        m_Tracking = m_ModeRoot.AddComponent<HeadTracking>();
                        if (mode == AppMode.B)
                        {
                            var rig = m_ModeRoot.AddComponent<StereoRig>();
                            rig.Init(m_Tracking);
                            m_Rig = rig;
                        }
                        else
                        {
                            var rig = m_ModeRoot.AddComponent<CardboardRig>();
                            rig.Init(m_Tracking);
                            rig.CloseRequested += ReturnToMenu;
                            m_Rig = rig;
                        }
                    }
                }
            }

            if (error != null)
            {
                Debug.LogError("[MRP] No se pudo iniciar el modo " + mode + ": " + error);
                Cleanup();
                m_Menu.Show($"Modo {mode}: {error}");
                m_Busy = false;
                yield break;
            }

            Mode = mode;
            m_Perf.ModeName = m_Rig.ModeName;
            m_Perf.Tracking = m_Tracking;
            m_Perf.Arcore = m_Arcore;
            m_Gaze = m_ModeRoot.AddComponent<GazePointer>();
            m_Gaze.Head = m_Rig.Head;
            m_Panel = new GameObject("PanelVR").AddComponent<VRPanel>();
            m_Panel.transform.SetParent(m_ModeRoot.transform, false);
            m_Panel.App = this; m_Panel.Rig = m_Rig; m_Panel.Perf = m_Perf; m_Panel.World = m_World;
            m_Panel.Build();
            Debug.Log("[MRP] Modo activo: " + m_Rig.ModeName);
            m_Busy = false;
        }

        void Update()
        {
            if (Mode == AppMode.Menu || m_Rig == null) return;

            if (Mode == AppMode.B)
            {
                // Modo B: toque corto = pulsar lo que miras (o recentrar); toque largo (1.2 s) = menú.
                var ts = Touchscreen.current;
                if (ts == null) return;
                var t = ts.primaryTouch;
                if (t.press.wasPressedThisFrame) m_TouchStart = Time.unscaledTime;
                if (m_TouchStart >= 0 && t.press.isPressed && Time.unscaledTime - m_TouchStart > 1.2f) { m_TouchStart = -1; ReturnToMenu(); return; }
                if (t.press.wasReleasedThisFrame && m_TouchStart >= 0)
                {
                    m_TouchStart = -1;
                    if (!m_Gaze.ClickNow()) m_Rig.Recenter();
                }
            }
            else
            {
                // Modos A/C: el gatillo de Cardboard (toque en pantalla) pulsa lo que miras o recentra.
                if (Api.IsTriggerPressed && !m_Gaze.ClickNow()) m_Rig.Recenter();
            }
        }

        public void ReturnToMenu()
        {
            if (Mode == AppMode.Menu) return;
            Debug.Log("[MRP] Volviendo al menú");
            Cleanup();
            Mode = AppMode.Menu;
            m_Perf.ModeName = "menú"; m_Perf.Tracking = null; m_Perf.Arcore = null;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            m_Menu.Show();
        }

        void Cleanup()
        {
            if (m_ModeRoot != null) DestroyImmediate(m_ModeRoot);
            m_ModeRoot = null; m_Rig = null; m_Panel = null; m_Gaze = null; m_Tracking = null; m_Arcore = null;
            XRProviders.Stop();
        }

        void OnApplicationQuit() => XRProviders.Stop();
    }
}
