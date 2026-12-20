// Fusión de orientación: giroscopio/vector de rotación del teléfono (alta frecuencia, sin
// posición, deriva en yaw) + pose de ARCore (posición 6DoF, ~30 Hz ligada a la cámara, con retraso).
//
// Problema: si se usa solo la pose de ARCore, la imagen gira a saltos de 30 Hz en una pantalla
// de 60+ Hz (judder). Solución: orientación = L · conv(giroscopio), donde L se aprende y se
// corrige continuamente con ARCore, y conv() convierte del marco del sensor Android al de ARCore.
//
// Lo que NO se supone: no se asume la convención de ejes del sensor. Se MIDE: con unos segundos
// de movimiento se prueban las 48 combinaciones (con/sin espejo × 24 rotaciones de ejes) y los
// retrasos de 0 a 200 ms, y se elige la que hace L constante. El residuo resultante (grados) es la
// calidad medida de la fusión y el retraso elegido es el retraso medido de ARCore respecto al giroscopio.
using System;
using System.Collections.Generic;

namespace MRP.MathCore
{
    public struct TimedQuat
    {
        public double t; public Quat q;
        public TimedQuat(double t, Quat q) { this.t = t; this.q = q; }
    }

    public sealed class GyroHistory
    {
        readonly TimedQuat[] buf;
        int count, head; // head = índice del más reciente
        public GyroHistory(int capacity = 1024) { buf = new TimedQuat[capacity]; }
        public int Count => count;

        public void Add(double t, Quat q)
        {
            if (count > 0 && t <= buf[head].t) return; // misma muestra o desordenada
            head = (head + 1) % buf.Length;
            buf[head] = new TimedQuat(t, q.Normalized);
            if (count < buf.Length) count++;
        }

        public TimedQuat Latest => buf[head];

        /// <summary>Copia independiente (para resolver la calibración en otro hilo).</summary>
        public GyroHistory Snapshot()
        {
            var c = new GyroHistory(buf.Length);
            for (int i = count - 1; i >= 0; i--) c.Add(Get(i).t, Get(i).q);
            return c;
        }
        public TimedQuat Get(int ago) => buf[(head - ago + buf.Length * 4) % buf.Length];

        /// <summary>Orientación interpolada en el instante t. false si t queda fuera del historial.</summary>
        public bool TrySample(double t, out Quat q)
        {
            q = Quat.Identity;
            if (count == 0) return false;
            if (t >= buf[head].t) { q = buf[head].q; return t - buf[head].t < 0.05; }
            for (int i = 0; i < count - 1; i++)
            {
                var newer = Get(i); var older = Get(i + 1);
                if (older.t <= t)
                {
                    double span = newer.t - older.t;
                    double a = span > 1e-9 ? (t - older.t) / span : 0;
                    q = Quat.Slerp(older.q, newer.q, a);
                    return true;
                }
            }
            return false;
        }
    }

    public sealed class FusionCalibration
    {
        public bool Mirror;
        public Quat Right = Quat.Identity;
        public double LagSec;
        public Quat Left = Quat.Identity;
        public double ResidualDeg;
        public double MotionDeg;
        public double AxisSpreadDeg;
        public int Samples;
        public string Message = "";

        public Quat Convert(Quat raw) => ((Mirror ? raw.MirrorZ : raw) * Right).Normalized;
    }

    public static class FusionSolver
    {
        public const double MinMotionDeg = 25;
        public const double MinAxisSpreadDeg = 35;
        public const double MaxGoodResidualDeg = 3.0;

        static readonly Quat[] Rots = Quat.AxisAlignedRotations();

        /// <summary>
        /// arcore: muestras de orientación de ARCore con su instante de llegada.
        /// gyro: historial del sensor de orientación (crudo).
        /// </summary>
        public static FusionCalibration Solve(IList<TimedQuat> arcore, GyroHistory gyro, double maxLag = 0.2, double lagStep = 0.005)
        {
            var res = new FusionCalibration { ResidualDeg = double.MaxValue, Samples = arcore.Count };
            if (arcore.Count < 20) { res.Message = "faltan muestras de ARCore"; return res; }

            // ¿Hubo suficiente movimiento y en más de un eje?
            double motion = 0;
            var axes = new List<Vec3>();
            for (int i = 1; i < arcore.Count; i++)
            {
                double ang = Quat.Angle(arcore[0].q, arcore[i].q) * 180 / Math.PI;
                motion = Math.Max(motion, ang);
                (arcore[0].q.Conjugate * arcore[i].q).ToAxisAngle(out var ax, out var rad);
                if (rad * 180 / Math.PI > 10) axes.Add(ax);
            }
            double spread = 0;
            for (int i = 0; i < axes.Count; i++)
                for (int j = i + 1; j < axes.Count; j++)
                {
                    double c = Math.Abs(Vec3.Dot(axes[i], axes[j]));
                    spread = Math.Max(spread, Math.Acos(Math.Min(1, c)) * 180 / Math.PI);
                }
            res.MotionDeg = motion; res.AxisSpreadDeg = spread;
            if (motion < MinMotionDeg || spread < MinAxisSpreadDeg)
            {
                res.Message = "mueve más la cabeza: a los lados Y arriba/abajo";
                return res;
            }

            var raw = new Quat[arcore.Count];
            var gyroAt = new Quat[arcore.Count];
            var valid = new bool[arcore.Count];
            for (double lag = 0; lag <= maxLag + 1e-9; lag += lagStep)
            {
                // La muestra cruda del sensor no depende de la convención: se interpola una vez por retraso.
                int n = 0;
                for (int i = 0; i < arcore.Count; i++)
                {
                    valid[i] = gyro.TrySample(arcore[i].t - lag, out raw[i]);
                    if (valid[i]) n++;
                }
                if (n < 15) continue;
                for (int m = 0; m < 2; m++)
                    for (int r = 0; r < Rots.Length; r++)
                    {
                        var cal = new FusionCalibration { Mirror = m == 1, Right = Rots[r], LagSec = lag };
                        for (int i = 0; i < arcore.Count; i++)
                            if (valid[i]) gyroAt[i] = cal.Convert(raw[i]);
                        double rms = Residual(arcore, gyroAt, valid, out var lMean);
                        if (rms < res.ResidualDeg)
                        {
                            res.ResidualDeg = rms; res.Mirror = cal.Mirror; res.Right = cal.Right;
                            res.LagSec = lag; res.Left = lMean;
                        }
                    }
            }
            res.Message = res.ResidualDeg <= MaxGoodResidualDeg ? "fusión calibrada" : "residuo alto: se usará ARCore sin fusión";
            return res;
        }

        static double Residual(IList<TimedQuat> arcore, Quat[] g, bool[] valid, out Quat mean)
        {
            Quat refL = Quat.Identity; bool haveRef = false;
            double sw = 0, sx = 0, sy = 0, sz = 0;
            int n = 0;
            for (int i = 0; i < arcore.Count; i++)
            {
                if (!valid[i]) continue;
                Quat L = arcore[i].q * g[i].Conjugate;
                if (!haveRef) { refL = L; haveRef = true; }
                if (Quat.Dot(L, refL) < 0) L = new Quat(-L.w, -L.x, -L.y, -L.z);
                sw += L.w; sx += L.x; sy += L.y; sz += L.z; n++;
            }
            mean = new Quat(sw, sx, sy, sz).Normalized;
            double acc = 0;
            for (int i = 0; i < arcore.Count; i++)
            {
                if (!valid[i]) continue;
                Quat L = arcore[i].q * g[i].Conjugate;
                double a = Quat.Angle(L, mean) * 180 / Math.PI;
                acc += a * a;
            }
            return Math.Sqrt(acc / Math.Max(1, n));
        }

        /// <summary>Vuelve a buscar solo el retraso con la convención ya elegida.</summary>
        public static double RefineLag(IList<TimedQuat> arcore, GyroHistory gyro, FusionCalibration cal, out double residual, double maxLag = 0.2, double step = 0.005)
        {
            double best = cal.LagSec; residual = double.MaxValue;
            var g = new Quat[arcore.Count]; var valid = new bool[arcore.Count];
            for (double lag = 0; lag <= maxLag + 1e-9; lag += step)
            {
                int n = 0;
                for (int i = 0; i < arcore.Count; i++)
                {
                    valid[i] = gyro.TrySample(arcore[i].t - lag, out var q);
                    if (valid[i]) { g[i] = cal.Convert(q); n++; }
                }
                if (n < 15) continue;
                double r = Residual(arcore, g, valid, out _);
                if (r < residual) { residual = r; best = lag; }
            }
            return best;
        }
    }

    /// <summary>Filtro en ejecución: orientación a frecuencia de pantalla con corrección de deriva desde ARCore.</summary>
    public sealed class HeadOrientationFilter
    {
        public FusionCalibration Cal;
        public double CorrectionGain = 0.04; // por muestra de ARCore (~30 Hz → τ ≈ 0.8 s)
        public double ErrorDeg;              // discrepancia filtrada fusión vs ARCore (medida)
        Quat L;
        bool init;

        public HeadOrientationFilter(FusionCalibration cal) { Cal = cal; L = cal.Left; init = true; }

        public void OnArcoreSample(double tArrival, Quat arcore, GyroHistory gyro)
        {
            if (!gyro.TrySample(tArrival - Cal.LagSec, out var raw)) return;
            Quat target = (arcore * Cal.Convert(raw).Conjugate).Normalized;
            if (!init) { L = target; init = true; }
            double err = Quat.Angle(L, target) * 180 / Math.PI;
            ErrorDeg = ErrorDeg * 0.9 + err * 0.1;
            // Saltos grandes (relocalización de ARCore) se aceptan de inmediato.
            L = err > 15 ? target : Quat.Slerp(L, target, CorrectionGain);
        }

        /// <summary>Orientación para el instante tNow+predict usando las dos últimas muestras del sensor.</summary>
        public Quat Predict(GyroHistory gyro, double tNow, double predictSec, double maxExtrapolation = 0.05)
        {
            if (gyro.Count == 0) return L;
            var a = gyro.Latest;
            Quat g = Cal.Convert(a.q);
            if (gyro.Count >= 2 && predictSec + (tNow - a.t) > 0)
            {
                var b = gyro.Get(1);
                double dt = a.t - b.t;
                if (dt > 1e-4 && dt < 0.1)
                {
                    Quat delta = Cal.Convert(b.q).Conjugate * g; // en marco del cuerpo
                    delta.ToAxisAngle(out var axis, out var rad);
                    double ahead = Math.Min(maxExtrapolation, Math.Max(0, tNow - a.t + predictSec));
                    g = g * Quat.FromAxisAngle(axis, rad / dt * ahead);
                }
            }
            return (L * g).Normalized;
        }
    }

    /// <summary>Extrapolación de la posición de ARCore entre muestras (velocidad suavizada, límite de tiempo).</summary>
    public sealed class PositionPredictor
    {
        Vec3 last, vel; double tLast = -1; bool hasVel;
        public double MaxExtrapolation = 0.04;
        public Vec3 Last => last;

        public void Add(double t, Vec3 p)
        {
            if (tLast >= 0)
            {
                double dt = t - tLast;
                if (dt > 0.005 && dt < 0.2)
                {
                    Vec3 v = (p - last) * (1.0 / dt);
                    vel = hasVel ? vel * 0.5 + v * 0.5 : v;
                    hasVel = true;
                }
                else if (dt >= 0.2) { hasVel = false; vel = new Vec3(0, 0, 0); }
            }
            last = p; tLast = t;
        }

        public Vec3 Predict(double tNow, double predictSec, bool enabled)
        {
            if (!enabled || !hasVel || tLast < 0) return last;
            double ahead = Math.Min(MaxExtrapolation, Math.Max(0, tNow - tLast + predictSec));
            return last + vel * ahead;
        }
    }
}
