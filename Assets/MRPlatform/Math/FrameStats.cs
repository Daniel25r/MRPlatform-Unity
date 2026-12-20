// Estadísticas de tiempo de fotograma medidas (no estimadas).
using System;

namespace MRP.MathCore
{
    public sealed class FrameStats
    {
        readonly double[] ring;
        int count, next;
        public FrameStats(int capacity = 600) { ring = new double[capacity]; }
        public int Count => count;

        public void Add(double ms)
        {
            ring[next] = ms; next = (next + 1) % ring.Length;
            if (count < ring.Length) count++;
        }

        public void Clear() { count = 0; next = 0; }

        public double Mean
        {
            get
            {
                if (count == 0) return 0;
                double s = 0; for (int i = 0; i < count; i++) s += ring[i];
                return s / count;
            }
        }

        public double Fps => Mean > 0 ? 1000.0 / Mean : 0;

        public double Percentile(double p)
        {
            if (count == 0) return 0;
            var a = new double[count];
            Array.Copy(ring, a, count);
            Array.Sort(a);
            double idx = Math.Max(0, Math.Min(count - 1, p / 100.0 * (count - 1)));
            int lo = (int)Math.Floor(idx), hi = (int)Math.Ceiling(idx);
            return a[lo] + (a[hi] - a[lo]) * (idx - lo);
        }

        /// <summary>Fotogramas que tardaron más de 1.5 periodos del objetivo (saltos visibles).</summary>
        public int CountOver(double ms)
        {
            int n = 0; for (int i = 0; i < count; i++) if (ring[i] > ms) n++;
            return n;
        }
    }
}
