// Núcleo de la app Fase 0: arranque, menú, y entrada/salida de cada modo VR.
using System.Collections;
using Google.XR.Cardboard;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MRP.Runtime
{
    public enum AppMode { Menu, A, B, C, P }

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
        Passthrough m_Pass;
        BalloonGame m_Game;
        bool m_PendingGame;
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

        /// <summary>ARCore solo se intenta si el propio Google dice que este teléfono lo soporta.</summary>
        public static bool ArcoreUsable => DeviceReport.ArCoreState != null && DeviceReport.ArCoreState.StartsWith("SUPPORTED");

        /// <summary>Desde el menú 2D: entra al Modo A (o A + cámara) y empieza el juego directamente.</summary>
        public void StartGame(bool withCamera)
        {
            if (m_Busy || Mode != AppMode.Menu) return;
            m_PendingGame = true;
            StartMode(withCamera ? AppMode.P : AppMode.A);
        }

        /// <summary>Empieza (o reinicia) el juego de globos dentro del modo actual.</summary>
        public void LaunchGame()
        {
            if (Mode == AppMode.Menu || m_Rig == null || m_ModeRoot == null) return;
            if (m_Game != null) Destroy(m_Game);
            m_Game = m_ModeRoot.AddComponent<BalloonGame>();
            m_Game.Head = m_Rig.Head;
            m_Game.Closed = () => { if (m_Game != null) Destroy(m_Game); m_Game = null; if (m_Panel != null) m_Panel.gameObject.SetActive(true); };
            if (m_Panel != null) m_Panel.gameObject.SetActive(false); // el panel no estorba mientras juegas
        }

        public void StartMode(AppMode mode)
        {
            Debug.Log("[MRP] Botón: modo " + mode);
            if (m_Busy || Mode != AppMode.Menu) return;
            if ((mode == AppMode.B || mode == AppMode.C) && !ArcoreUsable)
            {
                m_Menu.Show($"El Modo {mode} necesita ARCore y Google dice que este teléfono NO es compatible ({DeviceReport.ArCoreState}). No se intenta para no cerrar la app.");
                return;
            }
            StartCoroutine(StartModeRoutine(mode));
        }

        IEnumerator StartModeRoutine(AppMode mode)
        {
            m_Busy = true;
            if (mode == AppMode.P)
            {
                bool granted = false;
                yield return Passthrough.EnsureCameraPermission(g => granted = g);
                if (!granted)
                {
                    m_Menu.Show("Sin permiso de cámara no se puede ver el mundo real. Actívalo en Ajustes → Apps → MR Platform → Permisos.");
                    m_Busy = false;
                    yield break;
                }
            }
            m_Menu.Hide();
            yield return null;
            string error = null;
            m_ModeRoot = new GameObject("Modo_" + mode);

            if (mode == AppMode.A || mode == AppMode.P)
            {
                if (!XRProviders.StartCardboard()) error = XRProviders.LastError;
                else
                {
                    var rig = m_ModeRoot.AddComponent<CardboardRig>();
                    rig.Init(null, mode == AppMode.P);
                    rig.CloseRequested += ReturnToMenu;
                    m_Rig = rig;
                    if (mode == AppMode.P)
                    {
                        m_Pass = m_ModeRoot.AddComponent<Passthrough>();
                        if (!m_Pass.Begin(rig.Head)) error = m_Pass.Status;
                        else m_World.gameObject.SetActive(false); // en passthrough se ve tu habitación, no el mundo virtual
                    }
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
                m_PendingGame = false;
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
            if (m_Pass != null) m_Panel.ExtraInfo = "Passthrough: " + m_Pass.Detail;
            Debug.Log("[MRP] Modo activo: " + m_Rig.ModeName);
            m_Busy = false;
            if (m_PendingGame) { m_PendingGame = false; LaunchGame(); }
        }

        void Update()
        {
            if (Mode == AppMode.Menu || m_Rig == null) return;

            // Botón «atrás» de Android (llega como Escape): salida de emergencia al menú desde cualquier modo.
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { Debug.Log("[MRP] Botón atrás de Android"); ReturnToMenu(); return; }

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
            m_ModeRoot = null; m_Rig = null; m_Panel = null; m_Gaze = null; m_Tracking = null; m_Arcore = null; m_Pass = null; m_Game = null;
            if (m_World != null) m_World.gameObject.SetActive(true);
            XRProviders.Stop();
        }

        void OnApplicationPause(bool paused)
        {
            Debug.Log(paused ? "[MRP] App en segundo plano" : "[MRP] App en primer plano");
            SessionLog.SetForeground(!paused);
        }

        void OnApplicationQuit()
        {
            Debug.Log("[MRP] Salida normal");
            XRProviders.Stop();
            SessionLog.SetForeground(false);
        }
    }
}
