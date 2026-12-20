// Prueba guiada dentro del visor (sección 2.2 y 5 del protocolo). Las respuestas las da el usuario
// con la mirada; cada respuesta se guarda con las medidas del momento (FPS, tracking, fusión…).
// Es la evidencia de «HEADSET TESTED»: sin estas respuestas, la validación física queda PENDIENTE.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MRP.Runtime
{
    public class GuidedTest
    {
        public class Question
        {
            public string Id, Text, How;
            public bool Needs6DoF;
            public float MinSessionSeconds;
        }

        public class AnswerRecord
        {
            public string Id, Question, Answer, Metrics;
            public DateTime Time;
        }

        static readonly Question[] All =
        {
            new Question { Id = "imagen_unica", Text = "Al mirar la taza de la mesa, ¿ves UNA sola imagen nítida (no doble)?", How = "Mira la taza azul 1 s. Si ves dos tazas, contesta No." },
            new Question { Id = "lentes_centradas", Text = "Cierra un ojo y luego el otro: ¿cada ojo ve la imagen centrada en su lente, sin cortes grandes?", How = "Alterna los ojos mirando al frente." },
            new Question { Id = "estereo", Text = "En el atril de puntos (a tu derecha), ¿ves un cuadrado flotando delante del fondo?", How = "Míralo con los dos ojos 3–5 s. Con un ojo cerrado casi no debería verse." },
            new Question { Id = "escala", Text = "¿La habitación, la mesa y la silla parecen de tamaño real?", How = "Compara con tu cuerpo: la mesa debería llegarte a la cadera." },
            new Question { Id = "giro_estable", Text = "Gira la cabeza despacio a izquierda y derecha mirando el cubo de 10 cm: ¿se queda quieto sobre la mesa?", How = "El cubo no debe deslizarse ni ir contigo." },
            new Question { Id = "arriba_abajo_roll", Text = "Mira arriba, abajo e inclina la cabeza: ¿la habitación sigue estable y nivelada?", How = "El horizonte de las ventanas no debe inclinarse por sí solo." },
            new Question { Id = "retraso", Text = "Gira la cabeza RÁPIDO: ¿notas que el mundo se arrastra o llega tarde?", How = "Sí = hay retraso visible. No = responde al instante." },
            new Question { Id = "temblor", Text = "Quieto, mirando el reloj de la pared: ¿la imagen tiembla o salta?", How = "Sí = tiembla. No = estable." },
            new Question { Id = "acercarse", Text = "Da un paso hacia la mesa y vuelve: ¿te acercas y alejas de verdad?", How = "Con luz y espacio libre. La mesa debe crecer al acercarte.", Needs6DoF = true },
            new Question { Id = "rodear", Text = "Rodea un poco la escultura dorada: ¿la ves desde otro ángulo sin saltos?", How = "Muévete despacio; mira detrás del pedestal.", Needs6DoF = true },
            new Question { Id = "nitidez_texto", Text = "¿Lees este texto con nitidez suficiente?", How = "Si tienes que esforzarte, contesta Más o menos." },
            new Question { Id = "sonido", Text = "Con auriculares: ¿el tic-tac viene del reloj y los pájaros de la ventana?", How = "Gira la cabeza: el sonido debe cambiar de lado." },
            new Question { Id = "fluidez_5min", Text = "Tras 5 minutos: ¿sigue igual de fluido? (contesta No si se volvió lento)", How = "Espera a los 5 min de sesión.", MinSessionSeconds = 300 },
            new Question { Id = "calor", Text = "¿El teléfono está demasiado caliente para seguir?", How = "Sí = demasiado caliente." },
            new Question { Id = "comodidad", Text = "¿Sientes mareo, fatiga visual o incomodidad?", How = "Sí = hay molestias (dinos cuáles al enviar los resultados)." },
        };

        readonly List<Question> m_Questions = new List<Question>();
        public readonly List<AnswerRecord> Answers = new List<AnswerRecord>();
        public int Index { get; private set; }
        public int Count => m_Questions.Count;
        public bool Done => Index >= m_Questions.Count;
        public Question Current => m_Questions[Index];

        public void Begin(bool has6DoF)
        {
            m_Questions.Clear(); Answers.Clear(); Index = 0;
            foreach (var q in All) if (!q.Needs6DoF || has6DoF) m_Questions.Add(q);
        }

        public void Record(string answer, PerfMonitor perf, VRRig rig)
        {
            var q = Current;
            Answers.Add(new AnswerRecord
            {
                Id = q.Id, Question = q.Text, Answer = answer, Time = DateTime.Now,
                Metrics = $"fps {perf.Frames.Fps:F1}, p95 {perf.Frames.Percentile(95):F1} ms, térmico {perf.ThermalText}" +
                          (perf.Tracking != null ? $", fusión {perf.Tracking.State}, pose ARCore {perf.Tracking.ArcorePoseHz:F0} Hz" : "")
            });
            Debug.Log($"[MRP] Prueba {q.Id}: {answer}");
            Index++;
        }
    }

    public static class ResultsLog
    {
        public static string Save(string mode, PerfMonitor perf, VRRig rig, GuidedTest test)
        {
            var sb = new StringBuilder();
            sb.AppendLine("MR PLATFORM — RESULTADOS DE PRUEBA FÍSICA (Fase 0)");
            sb.AppendLine($"Fecha: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Dispositivo: {AndroidBridge.BuildField("MANUFACTURER")} {AndroidBridge.BuildField("MODEL") ?? SystemInfo.deviceModel} · Android {AndroidBridge.Release} (API {AndroidBridge.SdkInt})");
            sb.AppendLine($"Unity {Application.unityVersion} · app {Application.version} · modo: {mode}");
            sb.AppendLine($"Ajustes: {Settings.Describe()}");
            sb.AppendLine();
            sb.AppendLine("== Render ==");
            sb.AppendLine(rig.RenderSummary());
            sb.AppendLine();
            sb.AppendLine("== Rendimiento medido ==");
            sb.AppendLine(perf.Summary());
            sb.AppendLine(perf.Hud());
            sb.AppendLine();
            sb.AppendLine("== Respuestas del usuario dentro del visor ==");
            foreach (var a in test.Answers)
                sb.AppendLine($"[{a.Time:HH:mm:ss}] {a.Id}: {a.Answer}  — «{a.Question}»  ({a.Metrics})");
            if (test.Answers.Count == 0) sb.AppendLine("(sin respuestas)");
            sb.AppendLine();
            sb.AppendLine("== Registro XR ==");
            sb.AppendLine(XRProviders.Log.ToString());
            string path = Path.Combine(Application.persistentDataPath, $"resultados_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
            File.WriteAllText(path, sb.ToString());
            Debug.Log("[MRP] Resultados guardados: " + path + "\n" + sb);
            return path;
        }
    }
}
