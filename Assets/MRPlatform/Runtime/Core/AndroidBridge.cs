// Acceso a APIs de Android por JNI (AndroidJavaObject). Cada función devuelve null / -1 / false
// cuando no está disponible (Editor, versión de Android antigua o error), nunca un valor inventado.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MRP.Runtime
{
    public struct DisplayInfo
    {
        public int widthPx, heightPx;   // en la orientación actual (horizontal)
        public float xdpi, ydpi;
        public bool valid;
        public double WidthMeters => widthPx / (double)xdpi * 0.0254;
        public double HeightMeters => heightPx / (double)ydpi * 0.0254;
    }

    public struct DisplayModeInfo { public int id, w, h; public float hz; }

    public static class AndroidBridge
    {
        public static bool IsDevice => Application.platform == RuntimePlatform.Android;

        static AndroidJavaObject s_Activity;
        public static AndroidJavaObject Activity
        {
            get
            {
                if (!IsDevice) return null;
                if (s_Activity == null)
                    using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                        s_Activity = up.GetStatic<AndroidJavaObject>("currentActivity");
                return s_Activity;
            }
        }

        static T Try<T>(Func<T> f, T fallback, string what)
        {
            if (!IsDevice) return fallback;
            try { return f(); }
            catch (Exception e) { Debug.LogWarning($"[MRP] JNI {what}: {e.Message}"); return fallback; }
        }

        public static int SdkInt => Try(() => { using (var v = new AndroidJavaClass("android.os.Build$VERSION")) return v.GetStatic<int>("SDK_INT"); }, -1, "SDK_INT");
        public static string Release => Try(() => { using (var v = new AndroidJavaClass("android.os.Build$VERSION")) return v.GetStatic<string>("RELEASE"); }, null, "RELEASE");
        public static string BuildField(string f) => Try(() => { using (var b = new AndroidJavaClass("android.os.Build")) return b.GetStatic<string>(f); }, null, "Build." + f);

        static AndroidJavaObject Display() => Activity.Call<AndroidJavaObject>("getWindowManager").Call<AndroidJavaObject>("getDefaultDisplay");

        public static DisplayInfo GetDisplay()
        {
            return Try(() =>
            {
                using (var dm = new AndroidJavaObject("android.util.DisplayMetrics"))
                {
                    Display().Call("getRealMetrics", dm);
                    return new DisplayInfo
                    {
                        widthPx = dm.Get<int>("widthPixels"),
                        heightPx = dm.Get<int>("heightPixels"),
                        xdpi = dm.Get<float>("xdpi"),
                        ydpi = dm.Get<float>("ydpi"),
                        valid = true
                    };
                }
            }, new DisplayInfo { valid = false }, "DisplayMetrics");
        }

        public static List<DisplayModeInfo> GetDisplayModes()
        {
            return Try(() =>
            {
                var list = new List<DisplayModeInfo>();
                var modes = Display().Call<AndroidJavaObject[]>("getSupportedModes");
                foreach (var m in modes)
                    list.Add(new DisplayModeInfo
                    {
                        id = m.Call<int>("getModeId"),
                        w = m.Call<int>("getPhysicalWidth"),
                        h = m.Call<int>("getPhysicalHeight"),
                        hz = m.Call<float>("getRefreshRate")
                    });
                return list;
            }, new List<DisplayModeInfo>(), "getSupportedModes");
        }

        public static float CurrentRefreshRate => Try(() => Display().Call<float>("getRefreshRate"), -1f, "getRefreshRate");

        /// <summary>Pide al sistema un modo de pantalla (preferredDisplayModeId). El sistema puede ignorarlo;
        /// por eso el HUD muestra siempre la frecuencia MEDIDA.</summary>
        public static void RequestDisplayMode(int modeId)
        {
            if (!IsDevice) return;
            var act = Activity;
            act.Call("runOnUiThread", new AndroidJavaRunnable(() =>
            {
                try
                {
                    var window = act.Call<AndroidJavaObject>("getWindow");
                    var lp = window.Call<AndroidJavaObject>("getAttributes");
                    lp.Set("preferredDisplayModeId", modeId);
                    window.Call("setAttributes", lp);
                }
                catch (Exception e) { Debug.LogWarning("[MRP] preferredDisplayModeId: " + e.Message); }
            }));
        }

        /// <summary>Estado térmico de PowerManager (API 29+): 0 ninguno … 6 apagado. -1 = no disponible.</summary>
        public static int ThermalStatus => SdkInt >= 29 ? Try(() => Power().Call<int>("getCurrentThermalStatus"), -1, "thermal") : -1;

        /// <summary>Margen térmico previsto a 10 s (API 30+). 1.0 = límite. NaN = no disponible.</summary>
        public static float ThermalHeadroom => SdkInt >= 30 ? Try(() => Power().Call<float>("getThermalHeadroom", 10), float.NaN, "headroom") : float.NaN;

        static AndroidJavaObject Power() => Activity.Call<AndroidJavaObject>("getSystemService", "power");

        /// <summary>Temperatura de la batería en °C (intent ACTION_BATTERY_CHANGED). NaN = no disponible.</summary>
        public static float BatteryTemperatureC => Try(() =>
        {
            using (var filter = new AndroidJavaObject("android.content.IntentFilter", "android.intent.action.BATTERY_CHANGED"))
            {
                // registerReceiver(null, filter) devuelve el último intent «sticky». Se llama por JNI
                // con firma explícita porque un null no permite deducir el tipo BroadcastReceiver.
                var act = Activity;
                IntPtr cls = AndroidJNI.GetObjectClass(act.GetRawObject());
                IntPtr mid = AndroidJNI.GetMethodID(cls, "registerReceiver",
                    "(Landroid/content/BroadcastReceiver;Landroid/content/IntentFilter;)Landroid/content/Intent;");
                var args = new jvalue[2];
                args[0].l = IntPtr.Zero;
                args[1].l = filter.GetRawObject();
                IntPtr res = AndroidJNI.CallObjectMethod(act.GetRawObject(), mid, args);
                AndroidJNI.DeleteLocalRef(cls);
                if (res == IntPtr.Zero) return float.NaN;
                using (var intent = new AndroidJavaObject(res))
                {
                    AndroidJNI.DeleteLocalRef(res);
                    int t = intent.Call<int>("getIntExtra", "temperature", int.MinValue);
                    return t == int.MinValue ? float.NaN : t / 10f;
                }
            }
        }, float.NaN, "battery");

        public static long ElapsedRealtimeNanos => Try(() => { using (var c = new AndroidJavaClass("android.os.SystemClock")) return c.CallStatic<long>("elapsedRealtimeNanos"); }, -1L, "elapsedRealtimeNanos");

        public static string FilesDir => Try(() => Activity.Call<AndroidJavaObject>("getFilesDir").Call<string>("getAbsolutePath"), null, "getFilesDir");

        /// <summary>Disponibilidad de ARCore según com.google.ar.core.ArCoreApk (incluido por el paquete ARCore).</summary>
        public static string ArCoreAvailability => Try(() =>
        {
            using (var cls = new AndroidJavaClass("com.google.ar.core.ArCoreApk"))
            {
                var inst = cls.CallStatic<AndroidJavaObject>("getInstance");
                var av = inst.Call<AndroidJavaObject>("checkAvailability", Activity);
                return av.Call<string>("name");
            }
        }, null, "ArCoreApk");

        public struct CameraInfo { public string id; public string facing; public int hwLevel; public bool logicalMulti; public bool depthOutput; }

        public static List<CameraInfo> Cameras()
        {
            return Try(() =>
            {
                var list = new List<CameraInfo>();
                var mgr = Activity.Call<AndroidJavaObject>("getSystemService", "camera");
                var ids = mgr.Call<string[]>("getCameraIdList");
                using (var cc = new AndroidJavaClass("android.hardware.camera2.CameraCharacteristics"))
                {
                    var kFacing = cc.GetStatic<AndroidJavaObject>("LENS_FACING");
                    var kLevel = cc.GetStatic<AndroidJavaObject>("INFO_SUPPORTED_HARDWARE_LEVEL");
                    var kCaps = cc.GetStatic<AndroidJavaObject>("REQUEST_AVAILABLE_CAPABILITIES");
                    foreach (var id in ids)
                    {
                        var ch = mgr.Call<AndroidJavaObject>("getCameraCharacteristics", id);
                        var info = new CameraInfo { id = id, facing = "?", hwLevel = -1 };
                        var f = ch.Call<AndroidJavaObject>("get", kFacing);
                        if (f != null) { int v = f.Call<int>("intValue"); info.facing = v == 0 ? "frontal" : v == 1 ? "trasera" : "externa"; }
                        var l = ch.Call<AndroidJavaObject>("get", kLevel);
                        if (l != null) info.hwLevel = l.Call<int>("intValue");
                        var caps = ch.Call<AndroidJavaObject>("get", kCaps);
                        if (caps != null)
                        {
                            int[] arr = AndroidJNIHelper.ConvertFromJNIArray<int[]>(caps.GetRawObject());
                            foreach (var c in arr) { if (c == 11) info.logicalMulti = true; if (c == 8) info.depthOutput = true; }
                        }
                        list.Add(info);
                    }
                }
                return list;
            }, new List<CameraInfo>(), "cameras");
        }

        /// <summary>Último motivo de cierre del proceso según Android (ApplicationExitInfo, API 30+). null si no hay dato.</summary>
        public static string LastExitInfo() => SdkInt < 30 ? null : Try(() =>
        {
            var am = Activity.Call<AndroidJavaObject>("getSystemService", "activity");
            string pkg = Activity.Call<string>("getPackageName");
            var list = am.Call<AndroidJavaObject>("getHistoricalProcessExitReasons", pkg, 0, 1);
            if (list == null || list.Call<int>("size") == 0) return null;
            var info = list.Call<AndroidJavaObject>("get", 0);
            int reason = info.Call<int>("getReason");
            string desc = info.Call<string>("getDescription");
            long ts = info.Call<long>("getTimestamp");
            int status = info.Call<int>("getStatus");
            string[] names = { "UNKNOWN", "EXIT_SELF", "SIGNALED", "LOW_MEMORY", "CRASH (Java)", "CRASH_NATIVE", "ANR",
                               "INITIALIZATION_FAILURE", "PERMISSION_CHANGE", "EXCESSIVE_RESOURCE_USAGE", "USER_REQUESTED",
                               "USER_STOPPED", "DEPENDENCY_DIED", "OTHER", "FREEZER", "PACKAGE_STATE_CHANGE", "PACKAGE_UPDATED" };
            string name = reason >= 0 && reason < names.Length ? names[reason] : reason.ToString();
            var when = DateTimeOffset.FromUnixTimeMilliseconds(ts).ToLocalTime();
            return $"{name} (código {reason}, estado {status}) a las {when:HH:mm:ss} del {when:dd/MM}" + (string.IsNullOrEmpty(desc) ? "" : " · " + desc);
        }, null, "ApplicationExitInfo");

        /// <summary>
        /// Campo de visión de la primera cámara trasera, calculado con datos de Camera2:
        /// LENS_INFO_AVAILABLE_FOCAL_LENGTHS y SENSOR_INFO_PHYSICAL_SIZE (ambos obligatorios en Camera2).
        /// </summary>
        public static bool BackCameraFov(out float hFovDeg, out float vFovDeg, out string detail)
        {
            float h = 0, v = 0; string d = null;
            bool ok = Try(() =>
            {
                var mgr = Activity.Call<AndroidJavaObject>("getSystemService", "camera");
                var ids = mgr.Call<string[]>("getCameraIdList");
                using (var cc = new AndroidJavaClass("android.hardware.camera2.CameraCharacteristics"))
                {
                    var kFacing = cc.GetStatic<AndroidJavaObject>("LENS_FACING");
                    var kFocal = cc.GetStatic<AndroidJavaObject>("LENS_INFO_AVAILABLE_FOCAL_LENGTHS");
                    var kSize = cc.GetStatic<AndroidJavaObject>("SENSOR_INFO_PHYSICAL_SIZE");
                    foreach (var id in ids)
                    {
                        var ch = mgr.Call<AndroidJavaObject>("getCameraCharacteristics", id);
                        var f = ch.Call<AndroidJavaObject>("get", kFacing);
                        if (f == null || f.Call<int>("intValue") != 1) continue;
                        var focals = ch.Call<AndroidJavaObject>("get", kFocal);
                        var size = ch.Call<AndroidJavaObject>("get", kSize);
                        if (focals == null || size == null) continue;
                        float[] fl = AndroidJNIHelper.ConvertFromJNIArray<float[]>(focals.GetRawObject());
                        if (fl == null || fl.Length == 0 || fl[0] <= 0) continue;
                        float sw = size.Call<float>("getWidth"), sh = size.Call<float>("getHeight");
                        h = 2f * Mathf.Atan(sw / (2f * fl[0])) * Mathf.Rad2Deg;
                        v = 2f * Mathf.Atan(sh / (2f * fl[0])) * Mathf.Rad2Deg;
                        d = $"cámara {id}: focal {fl[0]:F2} mm, sensor {sw:F2}×{sh:F2} mm → FOV {h:F1}°×{v:F1}° (Camera2)";
                        return true;
                    }
                }
                return false;
            }, false, "BackCameraFov");
            hFovDeg = h; vFovDeg = v; detail = d ?? "Camera2 no dio focal/tamaño del sensor de la cámara trasera";
            return ok;
        }

        public struct SensorInfo { public string name; public int type; public float maxHz; public string vendor; }

        public static List<SensorInfo> Sensors()
        {
            return Try(() =>
            {
                var list = new List<SensorInfo>();
                var sm = Activity.Call<AndroidJavaObject>("getSystemService", "sensor");
                var all = sm.Call<AndroidJavaObject>("getSensorList", -1);
                int n = all.Call<int>("size");
                for (int i = 0; i < n; i++)
                {
                    var s = all.Call<AndroidJavaObject>("get", i);
                    int minDelayUs = s.Call<int>("getMinDelay");
                    list.Add(new SensorInfo
                    {
                        name = s.Call<string>("getName"),
                        vendor = s.Call<string>("getVendor"),
                        type = s.Call<int>("getType"),
                        maxHz = minDelayUs > 0 ? 1e6f / minDelayUs : 0
                    });
                }
                return list;
            }, new List<SensorInfo>(), "sensors");
        }

        /// <summary>Comparte un texto (WhatsApp, correo…) con el selector de Android.</summary>
        public static void ShareText(string subject, string text)
        {
            if (!IsDevice) { Debug.Log("[MRP] (Editor) Compartir:\n" + text); return; }
            try
            {
                using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND"))
                {
                    intent.Call<AndroidJavaObject>("setType", "text/plain");
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.SUBJECT", subject);
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", text);
                    using (var cls = new AndroidJavaClass("android.content.Intent"))
                    {
                        var chooser = cls.CallStatic<AndroidJavaObject>("createChooser", intent, subject);
                        Activity.Call("startActivity", chooser);
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[MRP] Compartir: " + e.Message); }
        }

        // ---- Medidas del propio proceso (Linux /proc) ----
        static long s_LastCpuTicks = -1; static double s_LastCpuWall;

        /// <summary>CPU del proceso en % de UN núcleo desde la última llamada (puede superar 100). -1 = no disponible.</summary>
        public static float ProcessCpuPercent()
        {
            try
            {
                string stat = File.ReadAllText("/proc/self/stat");
                int close = stat.LastIndexOf(')');
                var parts = stat.Substring(close + 2).Split(' ');
                long ticks = long.Parse(parts[11]) + long.Parse(parts[12]); // utime + stime (campos 14 y 15)
                double now = Time.realtimeSinceStartupAsDouble;
                float r = -1;
                if (s_LastCpuTicks >= 0 && now > s_LastCpuWall)
                    r = (float)((ticks - s_LastCpuTicks) / 100.0 / (now - s_LastCpuWall) * 100.0); // CLK_TCK = 100 en Android
                s_LastCpuTicks = ticks; s_LastCpuWall = now;
                return r;
            }
            catch { return -1; }
        }

        /// <summary>Memoria residente del proceso (MB) de /proc/self/status. -1 = no disponible.</summary>
        public static float ProcessRssMb()
        {
            try
            {
                foreach (var line in File.ReadAllLines("/proc/self/status"))
                    if (line.StartsWith("VmRSS:"))
                        return long.Parse(line.Substring(6).Trim().Split(' ')[0]) / 1024f;
            }
            catch { }
            return -1;
        }
    }
}
