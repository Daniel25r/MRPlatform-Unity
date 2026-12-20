// Panel de control dentro del visor, anclado al MUNDO (no sigue la cabeza). Se maneja con la mirada
// (1.1 s) o tocando la pantalla / gatillo del visor mientras miras un botón.
// Pestañas: Principal (HUD medido) · Prueba guiada · Calibración de lentes · Calidad.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MRP.Runtime
{
    public class VRPanel : MonoBehaviour
    {
        public MRPApp App;
        public VRRig Rig;
        public PerfMonitor Perf;
        public WorldBuilder World;
        /// <summary>Línea extra para el HUD (p. ej. datos del passthrough).</summary>
        public string ExtraInfo = "";

        Transform m_Content;
        TextMesh m_Title, m_Body;
        float m_HudTimer;
        enum Page { Main, Test, Calib, Quality }
        Page m_Page;
        readonly GuidedTest m_Test = new GuidedTest();

        static readonly Vector2 Size = new Vector2(1.0f, 0.72f);

        public void Build()
        {
            var bg = UI3D.Quad(transform, new Vector3(0, 0, 0.002f), Size, Mats.Unlit("panelBg", new Color(0.05f, 0.06f, 0.08f)));
            m_Title = UI3D.Text(transform, "", new Vector3(-Size.x / 2 + 0.03f, Size.y / 2 - 0.035f, -0.001f), 0.032f, new Color(0.75f, 0.88f, 1f), TextAnchor.UpperLeft);
            m_Body = UI3D.Text(transform, "", new Vector3(-Size.x / 2 + 0.03f, Size.y / 2 - 0.09f, -0.001f), 0.019f, new Color(0.92f, 0.92f, 0.92f), TextAnchor.UpperLeft);
            PlaceInFrontOfStart();
            ShowMain();
        }

        /// <summary>Panel a la izquierda-delante del punto de inicio, a 1.2 m, mirando al usuario.</summary>
        public void PlaceInFrontOfStart()
        {
            Vector3 eye = new Vector3(0, Settings.EyeHeight, 0);
            transform.position = eye + new Vector3(-0.75f, -0.15f, 0.95f);
            UI3D.FaceTowards(transform, eye);
        }

        /// <summary>Lleva el panel delante de donde miras ahora (sigue anclado al mundo después).</summary>
        public void PlaceWhereLooking()
        {
            var h = Rig.Head;
            Vector3 f = h.forward; f.y = 0; if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            transform.position = h.position + f.normalized * 1.1f + Vector3.down * 0.1f;
            UI3D.FaceTowards(transform, h.position);
        }

        void ClearContent()
        {
            if (m_Content != null) Destroy(m_Content.gameObject);
            m_Content = new GameObject("Contenido").transform;
            m_Content.SetParent(transform, false);
        }

        GazeButton Btn(string label, float x, float y, float w, Action a, float h = 0.065f)
            => UI3D.Button(m_Content, label, new Vector3(x, y, -0.004f), new Vector2(w, h), a);

        // ------------------------------------------------------------- principal
        void ShowMain()
        {
            m_Page = Page.Main;
            ClearContent();
            m_Title.text = Rig.ModeName;
            float y = -Size.y / 2 + 0.05f;
            float w = 0.13f, x0 = -Size.x / 2 + 0.025f + w / 2, dx = w + 0.007f;
            Btn("JUGAR", x0, y, w, () => App.LaunchGame());
            Btn("Recentrar", x0 + dx, y, w, () => Rig.Recenter());
            Btn("Prueba", x0 + dx * 2, y, w, ShowTest);
            Btn("Calibrar", x0 + dx * 3, y, w, ShowCalib);
            Btn("Calidad", x0 + dx * 4, y, w, ShowQuality);
            var walkRig = Rig as CardboardRig;
            if (walkRig != null && walkRig.Walk != null)
            {
                GazeButton wb = null;
                wb = Btn(WalkLabel(walkRig), x0 + dx * 5, y + 0.075f, w, () =>
                {
                    Settings.WalkInPlace = !Settings.WalkInPlace;
                    walkRig.Walk.Enabled = Settings.WalkInPlace;
                    wb.SetLabel(WalkLabel(walkRig));
                });
            }
            Btn("Panel aquí", x0 + dx * 5, y, w, PlaceWhereLooking);
            Btn("Menú", x0 + dx * 6, y, w, () => App.ReturnToMenu());
            UpdateHud();
        }

        static string WalkLabel(CardboardRig r) => r.Walk.Enabled ? "Caminar: SÍ" : "Caminar: no";

        void UpdateHud()
        {
            if (m_Page != Page.Main) return;
            m_Body.text = Wrap(Perf.Hud() + "\n" + Rig.RenderSummary() + (string.IsNullOrEmpty(ExtraInfo) ? "" : "\n" + ExtraInfo), 84);
        }

        void Update()
        {
            m_HudTimer += Time.unscaledDeltaTime;
            if (m_HudTimer > 0.5f) { m_HudTimer = 0; if (m_Page == Page.Main) UpdateHud(); else if (m_Page == Page.Test) RefreshTest(); }
        }

        // ------------------------------------------------------------- prueba guiada
        void ShowTest()
        {
            m_Page = Page.Test;
            m_Test.Begin(Rig.Has6DoF);
            ClearContent();
            m_Title.text = "Prueba guiada en el visor";
            float y = -Size.y / 2 + 0.05f;
            Btn("Sí", -0.36f, y, 0.15f, () => Answer("Sí"));
            Btn("No", -0.2f, y, 0.15f, () => Answer("No"));
            Btn("Más o menos", -0.02f, y, 0.19f, () => Answer("Más o menos"));
            Btn("Saltar", 0.16f, y, 0.15f, () => Answer("Saltada"));
            Btn("Salir", 0.34f, y, 0.15f, ShowMain);
            RefreshTest();
        }

        void Answer(string a)
        {
            if (m_Test.Done) return;
            m_Test.Record(a, Perf, Rig);
            if (m_Test.Done) FinishTest(); else RefreshTest();
        }

        void RefreshTest()
        {
            if (m_Test.Done) return;
            var q = m_Test.Current;
            string wait = q.MinSessionSeconds > 0 && Perf.SessionSeconds < q.MinSessionSeconds
                ? $"\n\n(Espera a los {q.MinSessionSeconds / 60:F0} min de sesión: faltan {(q.MinSessionSeconds - Perf.SessionSeconds):F0} s. Puedes contestar las demás antes con «Saltar» y volver luego.)" : "";
            m_Body.text = Wrap($"Pregunta {m_Test.Index + 1} de {m_Test.Count}\n\n{q.Text}\n\nCómo: {q.How}{wait}", 70);
        }

        void FinishTest()
        {
            string path = ResultsLog.Save(Rig.ModeName, Perf, Rig, m_Test);
            ClearContent();
            m_Title.text = "Prueba terminada";
            m_Body.text = Wrap($"Resultados guardados en:\n{path}\n\nPuedes compartirlos (WhatsApp/correo) con el botón de abajo y enviármelos. " +
                               "Estos resultados son tu prueba física real dentro del visor.", 70);
            float y = -Size.y / 2 + 0.05f;
            Btn("Compartir", -0.2f, y, 0.25f, () => AndroidBridge.ShareText("MR Platform — resultados Fase 0", File.ReadAllText(path)));
            Btn("Volver", 0.12f, y, 0.25f, ShowMain);
        }

        // ------------------------------------------------------------- calibración
        void ShowCalib()
        {
            m_Page = Page.Calib;
            ClearContent();
            m_Title.text = "Calibración de lentes (sobre el QR del visor)";
            var rows = new List<(string name, Func<string> val, Action<int> step)>
            {
                ("Separación lentes (IPD)", () => $"{ViewerParams.Effective().InterLens * 1000:F1} mm", s => Settings.DInterLensMm += 0.5f * s),
                ("Distancia pantalla-lente", () => $"{ViewerParams.Effective().ScreenToLens * 1000:F1} mm", s => Settings.DScreenToLensMm += 0.5f * s),
                ("Altura del centro óptico", () => $"{ViewerParams.Effective().TrayToLens * 1000:F1} mm", s => Settings.DTrayToLensMm += 0.5f * s),
                ("Distorsión k1", () => $"{ViewerParams.Effective().Distortion[0]:F3}", s => Settings.DK1 += 0.01f * s),
                ("Distorsión k2", () => $"{ViewerParams.Effective().Distortion[1]:F3}", s => Settings.DK2 += 0.01f * s),
                ("Tamaño pantalla", () => $"×{Settings.ScreenScale:F3}", s => Settings.ScreenScale += 0.005f * s),
            };
            if (Rig.Has6DoF)
            {
                rows.Add(("Ojos: delante/detrás", () => $"{Settings.EyeOffsetZ * 100:F1} cm", s => Settings.EyeOffsetZ += 0.005f * s));
                rows.Add(("Ojos: izquierda/derecha", () => $"{Settings.EyeOffsetX * 100:F1} cm", s => Settings.EyeOffsetX += 0.005f * s));
                rows.Add(("Ojos: arriba/abajo", () => $"{Settings.EyeOffsetY * 100:F1} cm", s => Settings.EyeOffsetY += 0.005f * s));
            }
            float y = Size.y / 2 - 0.11f;
            var labels = new List<(TextMesh t, Func<string> v, string n)>();
            foreach (var r in rows)
            {
                var row = r;
                var t = UI3D.Text(m_Content, "", new Vector3(-Size.x / 2 + 0.03f, y, -0.004f), 0.022f, Color.white, TextAnchor.MiddleLeft);
                labels.Add((t, row.val, row.name));
                bool live = Rig is StereoRig; // en Cardboard se aplica con el botón (reinicia la distorsión del SDK)
                Btn("−", 0.30f, y, 0.07f, () => { row.step(-1); if (live) Rig.ApplyCalibration(); Refresh(); }, 0.05f);
                Btn("+", 0.40f, y, 0.07f, () => { row.step(+1); if (live) Rig.ApplyCalibration(); Refresh(); }, 0.05f);
                y -= 0.058f;
            }
            void Refresh() { foreach (var l in labels) l.t.text = $"{l.n}: {l.v()}"; }
            Refresh();
            m_Body.text = "";
            float by = -Size.y / 2 + 0.05f;
            if (!(Rig is StereoRig)) Btn("Aplicar a Cardboard", -0.3f, by, 0.3f, () => Rig.ApplyCalibration());
            Btn("Restaurar QR", 0.02f, by, 0.22f, () => { Settings.ResetCalibration(); Rig.ApplyCalibration(); Refresh(); });
            Btn("Volver", 0.3f, by, 0.18f, ShowMain);
        }

        // ------------------------------------------------------------- calidad
        void ShowQuality()
        {
            m_Page = Page.Quality;
            ClearContent();
            m_Title.text = "Calidad y rendimiento (cada cambio se mide en el HUD)";
            var rates = FrameRate.SupportedRates();
            var rows = new List<(string name, Func<string> val, Action<int> step)>
            {
                ("Escala de render por ojo", () => $"{Settings.RenderScale:F2}", s => { Settings.RenderScale = Mathf.Clamp(Settings.RenderScale + 0.1f * s, 0.5f, 1.6f); Rig.ApplyQuality(); }),
                ("Antialiasing MSAA", () => $"{Settings.Msaa}x", s => { int[] v = { 1, 2, 4 }; int i = Mathf.Clamp(Array.IndexOf(v, Settings.Msaa) + s, 0, 2); Settings.Msaa = v[i]; Rig.ApplyQuality(); }),
                ("FPS objetivo (modos reales del panel)", () => Settings.TargetHz == 0 ? $"máx ({rates[rates.Count - 1]})" : Settings.TargetHz.ToString(),
                    s => { var opts = new List<int> { 0 }; opts.AddRange(rates); int i = Mathf.Clamp(opts.IndexOf(Settings.TargetHz) + s, 0, opts.Count - 1); Settings.TargetHz = opts[i]; Perf.SetTarget(FrameRate.Apply()); }),
                ("Sombras del sol", () => Settings.Shadows ? "sí" : "no", s => { Settings.Shadows = !Settings.Shadows; World.SetShadows(Settings.Shadows); }),
                ("Altura de ojos (recentrar)", () => $"{Settings.EyeHeight:F2} m", s => { Settings.EyeHeight = Mathf.Clamp(Settings.EyeHeight + 0.05f * s, 1.0f, 2.0f); Rig.Recenter(); }),
            };
            if (Rig.Has6DoF)
            {
                rows.Add(("Predicción de movimiento", () => $"{Settings.PredictionMs} ms", s => Settings.PredictionMs = Mathf.Clamp(Settings.PredictionMs + 10 * s, 0, 50)));
                rows.Add(("Extrapolar posición ARCore", () => Settings.PositionExtrapolation ? "sí" : "no", s => Settings.PositionExtrapolation = !Settings.PositionExtrapolation));
            }
            float y = Size.y / 2 - 0.11f;
            var labels = new List<(TextMesh t, Func<string> v, string n)>();
            foreach (var r in rows)
            {
                var row = r;
                var t = UI3D.Text(m_Content, "", new Vector3(-Size.x / 2 + 0.03f, y, -0.004f), 0.022f, Color.white, TextAnchor.MiddleLeft);
                labels.Add((t, row.val, row.name));
                Btn("−", 0.30f, y, 0.07f, () => { row.step(-1); Refresh(); }, 0.05f);
                Btn("+", 0.40f, y, 0.07f, () => { row.step(+1); Refresh(); }, 0.05f);
                y -= 0.065f;
            }
            void Refresh() { foreach (var l in labels) l.t.text = $"{l.n}: {l.v()}"; }
            Refresh();
            m_Body.text = "";
            Btn("Volver", 0.3f, -Size.y / 2 + 0.05f, 0.18f, ShowMain);
        }

        static string Wrap(string s, int width)
        {
            var sb = new StringBuilder();
            foreach (var para in s.Split('\n'))
            {
                int col = 0;
                foreach (var word in para.Split(' '))
                {
                    if (col + word.Length > width && col > 0) { sb.Append('\n'); col = 0; }
                    if (col > 0) { sb.Append(' '); col++; }
                    sb.Append(word); col += word.Length;
                }
                sb.Append('\n');
            }
            return sb.ToString().TrimEnd('\n');
        }
    }
}
