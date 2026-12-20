// Registro de la sesión en un archivo del teléfono, para saber QUÉ pasó cuando la app se cierra
// o se queda en negro. No interpreta nada: guarda los mensajes y errores tal cual.
//  · registro_actual.txt   → esta sesión (se escribe línea a línea).
//  · registro_anterior.txt → la sesión anterior (se copia al arrancar).
//  · sesion_abierta.flag   → existe mientras la app está en primer plano. Si al arrancar sigue ahí,
//    la sesión anterior terminó de golpe (cierre/crash) estando en pantalla.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MRP.Runtime
{
    public static class SessionLog
    {
        const long MaxBytes = 4 * 1024 * 1024;
        static readonly object s_Lock = new object();
        static StreamWriter s_W;
        static long s_Bytes;
        static string s_Dir, s_Cur, s_Prev, s_Flag;

        /// <summary>true si la sesión anterior terminó estando la app en pantalla (cierre inesperado).</summary>
        public static bool PreviousEndedUnexpectedly { get; private set; }
        public static string CurrentPath => s_Cur;
        public static string PreviousPath => s_Prev;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            try
            {
                s_Dir = Application.persistentDataPath;
                s_Cur = Path.Combine(s_Dir, "registro_actual.txt");
                s_Prev = Path.Combine(s_Dir, "registro_anterior.txt");
                s_Flag = Path.Combine(s_Dir, "sesion_abierta.flag");
                PreviousEndedUnexpectedly = File.Exists(s_Flag);
                if (File.Exists(s_Cur)) File.Copy(s_Cur, s_Prev, true);
                s_W = new StreamWriter(s_Cur, false, new UTF8Encoding(false)) { AutoFlush = true };
                Application.logMessageReceivedThreaded += OnLog;
                Write($"=== MR Platform {Application.version} · {DateTime.Now:yyyy-MM-dd HH:mm:ss} · {SystemInfo.deviceModel} · {SystemInfo.operatingSystem} ===");
                if (PreviousEndedUnexpectedly) Write("La sesión anterior terminó de forma inesperada (ver registro_anterior.txt).");
                SetForeground(true);
            }
            catch (Exception e) { Debug.LogWarning("[MRP] No se pudo abrir el registro: " + e.Message); }
        }

        /// <summary>Marca si la app está en primer plano (se llama al pausar/reanudar/salir).</summary>
        public static void SetForeground(bool fg)
        {
            try
            {
                if (s_Flag == null) return;
                if (fg) File.WriteAllText(s_Flag, DateTime.Now.ToString("o"));
                else if (File.Exists(s_Flag)) File.Delete(s_Flag);
            }
            catch (Exception) { }
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            var sb = new StringBuilder();
            sb.Append(DateTime.Now.ToString("HH:mm:ss.fff")).Append(' ');
            if (type != LogType.Log) sb.Append('[').Append(type).Append("] ");
            sb.Append(msg);
            if ((type == LogType.Exception || type == LogType.Error || type == LogType.Assert) && !string.IsNullOrEmpty(stack))
                sb.Append('\n').Append(stack.TrimEnd());
            Write(sb.ToString());
        }

        static void Write(string line)
        {
            lock (s_Lock)
            {
                if (s_W == null || s_Bytes > MaxBytes) return;
                try { s_W.WriteLine(line); s_Bytes += line.Length + 1; }
                catch (Exception) { }
            }
        }

        /// <summary>Últimas líneas de un archivo de registro (para compartirlo sin pasar del límite de Android).</summary>
        public static string Tail(string path, int maxChars)
        {
            try
            {
                if (path == null || !File.Exists(path)) return "(no existe)";
                string text;
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var r = new StreamReader(fs)) text = r.ReadToEnd();
                return text.Length <= maxChars ? text : "…(recortado)…\n" + text.Substring(text.Length - maxChars);
            }
            catch (Exception e) { return "(no se pudo leer: " + e.Message + ")"; }
        }
    }
}
