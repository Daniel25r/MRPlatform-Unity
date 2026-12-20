// Parámetros del visor efectivos = parámetros del QR (guardados por el SDK de Cardboard) + deltas
// de la herramienta de calibración. Se usan en el Modo B (StereoRig) y, si el usuario pulsa
// «Aplicar a Cardboard», también en el Modo A mediante Api.SaveDeviceParams(uri).
using System;
using System.IO;
using MRP.MathCore;
using UnityEngine;

namespace MRP.Runtime
{
    public static class ViewerParams
    {
        public static CardboardParams Base { get; private set; }
        public static string LoadNote { get; private set; } = "";

        /// <summary>Relee el archivo del SDK. Si cambió por un escaneo nuevo, se toma como nueva base y se
        /// reinician los deltas (la calibración anterior era para otro visor).</summary>
        public static void Reload()
        {
            CardboardParams fromFile = null;
            string dir = AndroidBridge.FilesDir;
            if (!string.IsNullOrEmpty(dir))
            {
                string path = Path.Combine(dir, "Cardboard", "current_device_params");
                try
                {
                    if (File.Exists(path)) fromFile = CardboardParams.FromStoredFile(File.ReadAllBytes(path));
                }
                catch (Exception e) { LoadNote = "No se pudo leer el QR guardado: " + e.Message; }
            }

            if (fromFile != null)
            {
                string uri = fromFile.ToUri();
                if (uri != Settings.LastWrittenUri && uri != Settings.QrBaseUri)
                {
                    Settings.QrBaseUri = uri;
                    Settings.ResetCalibration();
                    LoadNote = "Nuevo QR detectado: calibración reiniciada";
                }
            }

            if (!string.IsNullOrEmpty(Settings.QrBaseUri))
            {
                try { Base = CardboardParams.FromUri(Settings.QrBaseUri); }
                catch (Exception e) { LoadNote = "QR guardado inválido: " + e.Message; Base = null; }
            }
            if (Base == null)
            {
                Base = CardboardParams.CardboardV1();
                if (string.IsNullOrEmpty(LoadNote)) LoadNote = "Sin QR escaneado: entra al Modo A y escanea el QR de tu visor (icono de engranaje)";
            }
            Debug.Log("[MRP] Visor:\n" + Base + "\n" + LoadNote);
        }

        public static CardboardParams Effective()
        {
            if (Base == null) Reload();
            var p = Base.Clone();
            p.InterLens += Settings.DInterLensMm / 1000f;
            p.ScreenToLens = Mathf.Max(0.02f, p.ScreenToLens + Settings.DScreenToLensMm / 1000f);
            p.TrayToLens += Settings.DTrayToLensMm / 1000f;
            if (p.Distortion.Length < 2) Array.Resize(ref p.Distortion, 2);
            p.Distortion[0] += Settings.DK1;
            p.Distortion[1] += Settings.DK2;
            bool calibrated = Settings.DInterLensMm != 0 || Settings.DScreenToLensMm != 0 || Settings.DTrayToLensMm != 0 || Settings.DK1 != 0 || Settings.DK2 != 0;
            if (calibrated) p.Source = Base.Source + " + calibración manual";
            return p;
        }

        public static string EffectiveUri() => Effective().ToUri();

        /// <summary>Pantalla física en metros (horizontal), con la corrección de escala del usuario.</summary>
        public static bool ScreenMeters(out double w, out double h, out DisplayInfo d)
        {
            d = AndroidBridge.GetDisplay();
            if (!d.valid)
            {
                // Editor / fallo de JNI: se usa Screen.dpi si existe; se marca como no medido.
                float dpi = Screen.dpi > 0 ? Screen.dpi : 400;
                d = new DisplayInfo { widthPx = Mathf.Max(Screen.width, Screen.height), heightPx = Mathf.Min(Screen.width, Screen.height), xdpi = dpi, ydpi = dpi, valid = false };
            }
            int wp = Mathf.Max(d.widthPx, d.heightPx), hp = Mathf.Min(d.widthPx, d.heightPx);
            float xdpi = d.widthPx >= d.heightPx ? d.xdpi : d.ydpi;
            float ydpi = d.widthPx >= d.heightPx ? d.ydpi : d.xdpi;
            w = wp / (double)xdpi * 0.0254 * Settings.ScreenScale;
            h = hp / (double)ydpi * 0.0254 * Settings.ScreenScale;
            return d.valid;
        }
    }
}
