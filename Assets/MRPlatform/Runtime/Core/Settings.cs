// Ajustes persistentes. Cada valor aquí está conectado a un sistema real (ver dónde se lee
// en cada comentario); ninguno es decorativo.
using UnityEngine;

namespace MRP.Runtime
{
    public static class Settings
    {
        static float F(string k, float d) => PlayerPrefs.GetFloat("mrp." + k, d);
        static void SF(string k, float v) { PlayerPrefs.SetFloat("mrp." + k, v); PlayerPrefs.Save(); }
        static int I(string k, int d) => PlayerPrefs.GetInt("mrp." + k, d);
        static void SI(string k, int v) { PlayerPrefs.SetInt("mrp." + k, v); PlayerPrefs.Save(); }

        /// <summary>Escala de la textura por ojo (StereoRig) / XRSettings.eyeTextureResolutionScale (Cardboard).</summary>
        public static float RenderScale { get => F("renderScale", 1.0f); set => SF("renderScale", value); }
        /// <summary>Muestras MSAA (RenderTexture por ojo / asset URP en Cardboard).</summary>
        public static int Msaa { get => I("msaa", 2); set => SI("msaa", value); }
        /// <summary>FPS objetivo (Application.targetFrameRate + modo de pantalla preferido). 0 = el máximo del panel.</summary>
        public static int TargetHz { get => I("targetHz", 0); set => SI("targetHz", value); }
        /// <summary>Predicción de movimiento en ms (HeadTracking, modos B y C).</summary>
        public static int PredictionMs { get => I("predMs", 10); set => SI("predMs", value); }
        /// <summary>Extrapolar la posición de ARCore entre muestras (HeadTracking).</summary>
        public static bool PositionExtrapolation { get => I("posExtrap", 1) == 1; set => SI("posExtrap", value ? 1 : 0); }
        /// <summary>Sombras del sol (luz direccional del mundo).</summary>
        public static bool Shadows { get => I("shadows", 1) == 1; set => SI("shadows", value ? 1 : 0); }
        /// <summary>Altura de los ojos al recentrar (m). Supuesto ajustable: el teléfono no mide la altura del suelo en esta fase.</summary>
        public static bool WalkInPlace { get => I("walkInPlace", 1) == 1; set => SI("walkInPlace", value ? 1 : 0); }
        public static float EyeHeight { get => F("eyeHeight", 1.60f); set => SF("eyeHeight", value); }

        // ---- Calibración óptica: deltas sobre los parámetros del QR del visor ----
        public static float DInterLensMm { get => F("dIL", 0); set => SF("dIL", value); }
        public static float DScreenToLensMm { get => F("dS2L", 0); set => SF("dS2L", value); }
        public static float DTrayToLensMm { get => F("dTray", 0); set => SF("dTray", value); }
        public static float DK1 { get => F("dK1", 0); set => SF("dK1", value); }
        public static float DK2 { get => F("dK2", 0); set => SF("dK2", value); }
        /// <summary>Corrección del tamaño físico de pantalla (si xdpi del sistema es incorrecto).</summary>
        public static float ScreenScale { get => F("screenScale", 1); set => SF("screenScale", value); }

        // ---- Desplazamiento cámara trasera → centro de los ojos (marco del teléfono, m) ----
        // Supuesto: los ojos están detrás de la pantalla. X/Y dependen de dónde esté la cámara
        // de TU modelo; por eso son ajustables con la prueba «el objeto no se desliza al girar».
        public static float EyeOffsetX { get => F("eyeX", 0f); set => SF("eyeX", value); }
        public static float EyeOffsetY { get => F("eyeY", 0f); set => SF("eyeY", value); }
        public static float EyeOffsetZ { get => F("eyeZ", -0.07f); set => SF("eyeZ", value); }

        public static string QrBaseUri { get => PlayerPrefs.GetString("mrp.qrBase", ""); set { PlayerPrefs.SetString("mrp.qrBase", value); PlayerPrefs.Save(); } }
        public static string LastWrittenUri { get => PlayerPrefs.GetString("mrp.lastWritten", ""); set { PlayerPrefs.SetString("mrp.lastWritten", value); PlayerPrefs.Save(); } }

        public static void ResetCalibration()
        {
            DInterLensMm = 0; DScreenToLensMm = 0; DTrayToLensMm = 0; DK1 = 0; DK2 = 0; ScreenScale = 1;
        }

        public static string Describe() =>
            $"escala render {RenderScale:F2}, MSAA {Msaa}x, Hz objetivo {(TargetHz == 0 ? "máx" : TargetHz.ToString())}, " +
            $"predicción {PredictionMs} ms, extrapolar posición {(PositionExtrapolation ? "sí" : "no")}, sombras {(Shadows ? "sí" : "no")}, " +
            $"altura ojos {EyeHeight:F2} m, calibración ΔIPD {DInterLensMm:+0.0;-0.0} mm ΔS2L {DScreenToLensMm:+0.0;-0.0} mm ΔV {DTrayToLensMm:+0.0;-0.0} mm " +
            $"Δk1 {DK1:+0.000;-0.000} Δk2 {DK2:+0.000;-0.000} pantalla×{ScreenScale:F3}, ojos({EyeOffsetX:F3},{EyeOffsetY:F3},{EyeOffsetZ:F3}) m";
    }
}
