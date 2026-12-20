// Gestión explícita de proveedores XR. Regla: nunca se arrancan dos proveedores a través de
// XRManagerSettings a la vez. Modo A = solo Cardboard. Modo B = solo ARCore.
// Modo C (experimental, para INVESTIGAR el conflicto) = Cardboard por el gestor + ARCore iniciado a
// mano con su propio XRLoader. Si algo falla se registra el error exacto y se deshace todo.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.XR.Management;

namespace MRP.Runtime
{
    public enum XRMode { None, CardboardOnly, ArcoreOnly, CardboardPlusArcore }

    public static class XRProviders
    {
        public static XRMode Active { get; private set; } = XRMode.None;
        public static string LastError { get; private set; } = "";
        public static readonly StringBuilder Log = new StringBuilder();

        static List<XRLoader> s_Original;
        static XRLoader s_ManualArcore;

        static void L(string s) { Log.AppendLine($"{DateTime.Now:HH:mm:ss.fff} {s}"); Debug.Log("[MRP][XR] " + s); }

        static XRManagerSettings Manager
        {
            get
            {
                var gs = XRGeneralSettings.Instance;
                return gs != null ? gs.Manager : null;
            }
        }

        public static string Describe()
        {
            var m = Manager;
            if (m == null) return "XRGeneralSettings no existe en el APK (ejecuta «MR Platform/2. Configurar proyecto»)";
            var sb = new StringBuilder();
            foreach (var l in m.activeLoaders) sb.Append(l != null ? l.GetType().Name : "null").Append(' ');
            return "Proveedores configurados: " + sb;
        }

        static XRLoader Find(string typeName)
        {
            var m = Manager;
            if (m == null) return null;
            if (s_Original == null) s_Original = new List<XRLoader>(m.activeLoaders);
            foreach (var l in s_Original) if (l != null && l.GetType().FullName == typeName) return l;
            return null;
        }

        public static XRLoader CardboardLoader => Find("Google.XR.Cardboard.XRLoader");
        public static XRLoader ArcoreLoader => Find("UnityEngine.XR.ARCore.ARCoreLoader");

        static bool StartOnly(XRLoader loader, string name)
        {
            var m = Manager;
            if (m == null) { LastError = Describe(); L(LastError); return false; }
            if (loader == null) { LastError = $"El proveedor {name} no está marcado en XR Plug-in Management (Android)"; L(LastError); return false; }
            if (m.isInitializationComplete) Stop();
            if (!m.TrySetLoaders(new List<XRLoader> { loader })) { LastError = "TrySetLoaders falló para " + name; L(LastError); return false; }
            L($"Inicializando {name}…");
            m.InitializeLoaderSync();
            if (m.activeLoader == null) { LastError = $"No se pudo inicializar {name} (ver logcat)"; L(LastError); Restore(); return false; }
            m.StartSubsystems();
            L($"{name} activo");
            return true;
        }

        public static bool StartCardboard()
        {
            if (!StartOnly(CardboardLoader, "Cardboard")) return false;
            Active = XRMode.CardboardOnly; return true;
        }

        public static bool StartArcore()
        {
            if (!StartOnly(ArcoreLoader, "ARCore")) return false;
            Active = XRMode.ArcoreOnly; return true;
        }

        public static bool StartCardboardPlusArcore()
        {
            if (!StartOnly(CardboardLoader, "Cardboard")) return false;
            Active = XRMode.CardboardOnly;
            var ar = ArcoreLoader;
            if (ar == null) { LastError = "ARCore no está marcado en XR Plug-in Management"; L(LastError); return false; }
            try
            {
                L("Modo C: inicializando ARCore manualmente junto a Cardboard…");
                if (!ar.Initialize()) { LastError = "ARCoreLoader.Initialize() devolvió false con Cardboard activo"; L(LastError); return false; }
                if (!ar.Start()) { LastError = "ARCoreLoader.Start() devolvió false con Cardboard activo"; L(LastError); ar.Deinitialize(); return false; }
                s_ManualArcore = ar;
                Active = XRMode.CardboardPlusArcore;
                L("Modo C: Cardboard + ARCore iniciados (falta comprobar en el dispositivo que ambos funcionan)");
                return true;
            }
            catch (Exception e)
            {
                LastError = "Excepción iniciando ARCore junto a Cardboard: " + e.Message;
                L(LastError);
                return false;
            }
        }

        public static void Stop()
        {
            var m = Manager;
            if (s_ManualArcore != null)
            {
                try { s_ManualArcore.Stop(); s_ManualArcore.Deinitialize(); L("ARCore manual detenido"); }
                catch (Exception e) { L("Error deteniendo ARCore manual: " + e.Message); }
                s_ManualArcore = null;
            }
            if (m != null && m.isInitializationComplete)
            {
                m.StopSubsystems();
                m.DeinitializeLoader();
                L("Proveedor XR detenido");
            }
            Restore();
            Active = XRMode.None;
        }

        static void Restore()
        {
            var m = Manager;
            if (m != null && s_Original != null) m.TrySetLoaders(new List<XRLoader>(s_Original));
        }
    }
}
