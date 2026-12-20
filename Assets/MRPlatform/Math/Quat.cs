// MR Platform — matemática pura (sin UnityEngine) para poder probarla fuera de Unity.
// Cuaterniones de Hamilton (w, x, y, z). La rotación de un vector es v' = q v q*,
// la misma fórmula que usa UnityEngine.Quaternion, así que la conversión es 1:1.
using System;

namespace MRP.MathCore
{
    public struct Vec3
    {
        public double x, y, z;
        public Vec3(double x, double y, double z) { this.x = x; this.y = y; this.z = z; }
        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vec3 operator *(Vec3 a, double s) => new Vec3(a.x * s, a.y * s, a.z * s);
        public double Length => Math.Sqrt(x * x + y * y + z * z);
        public Vec3 Normalized { get { double l = Length; return l > 1e-12 ? this * (1.0 / l) : new Vec3(0, 0, 0); } }
        public static double Dot(Vec3 a, Vec3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public override string ToString() => $"({x:F4}, {y:F4}, {z:F4})";
    }

    public struct Quat
    {
        public double w, x, y, z;
        public Quat(double w, double x, double y, double z) { this.w = w; this.x = x; this.y = y; this.z = z; }
        public static readonly Quat Identity = new Quat(1, 0, 0, 0);

        public static Quat operator *(Quat a, Quat b) => new Quat(
            a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z,
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
            a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
            a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w);

        public Quat Conjugate => new Quat(w, -x, -y, -z);

        public Quat Normalized
        {
            get
            {
                double n = Math.Sqrt(w * w + x * x + y * y + z * z);
                return n > 1e-12 ? new Quat(w / n, x / n, y / n, z / n) : Identity;
            }
        }

        public static double Dot(Quat a, Quat b) => a.w * b.w + a.x * b.x + a.y * b.y + a.z * b.z;

        public Vec3 Rotate(Vec3 v)
        {
            Quat p = new Quat(0, v.x, v.y, v.z);
            Quat r = this * p * Conjugate;
            return new Vec3(r.x, r.y, r.z);
        }

        public static Quat FromAxisAngle(Vec3 axis, double radians)
        {
            Vec3 a = axis.Normalized;
            double s = Math.Sin(radians * 0.5);
            return new Quat(Math.Cos(radians * 0.5), a.x * s, a.y * s, a.z * s);
        }

        /// <summary>Ángulo de rotación (rad, 0..π) y eje.</summary>
        public void ToAxisAngle(out Vec3 axis, out double radians)
        {
            Quat q = Normalized;
            if (q.w < 0) q = new Quat(-q.w, -q.x, -q.y, -q.z);
            double s = Math.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z);
            radians = 2.0 * Math.Atan2(s, q.w);
            axis = s > 1e-12 ? new Vec3(q.x / s, q.y / s, q.z / s) : new Vec3(1, 0, 0);
        }

        /// <summary>Ángulo (rad) entre dos orientaciones.</summary>
        public static double Angle(Quat a, Quat b)
        {
            double d = Math.Abs(Dot(a.Normalized, b.Normalized));
            if (d > 1) d = 1;
            return 2.0 * Math.Acos(d);
        }

        public static Quat Slerp(Quat a, Quat b, double t)
        {
            double d = Dot(a, b);
            if (d < 0) { b = new Quat(-b.w, -b.x, -b.y, -b.z); d = -d; }
            if (d > 0.9995)
                return new Quat(a.w + (b.w - a.w) * t, a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t).Normalized;
            double th = Math.Acos(d);
            double s = Math.Sin(th);
            double wa = Math.Sin((1 - t) * th) / s, wb = Math.Sin(t * th) / s;
            return new Quat(a.w * wa + b.w * wb, a.x * wa + b.x * wb, a.y * wa + b.y * wb, a.z * wa + b.z * wb);
        }

        /// <summary>Reflexión del eje Z en marco de mundo y de cuerpo: M·R·M con M = diag(1,1,-1).
        /// Convierte entre sistemas diestro (Android) y zurdo (Unity).</summary>
        public Quat MirrorZ => new Quat(w, -x, -y, z);

        public override string ToString() => $"(w {w:F4}, x {x:F4}, y {y:F4}, z {z:F4})";

        /// <summary>Las 24 rotaciones que llevan ejes coordenados a ejes coordenados.</summary>
        public static Quat[] AxisAlignedRotations()
        {
            var list = new System.Collections.Generic.List<Quat>();
            int[][] perms = { new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 } };
            foreach (var p in perms)
                for (int s = 0; s < 8; s++)
                {
                    double[,] m = new double[3, 3];
                    for (int r = 0; r < 3; r++) m[r, p[r]] = ((s >> r) & 1) == 1 ? -1 : 1;
                    double det = m[0, 0] * (m[1, 1] * m[2, 2] - m[1, 2] * m[2, 1])
                               - m[0, 1] * (m[1, 0] * m[2, 2] - m[1, 2] * m[2, 0])
                               + m[0, 2] * (m[1, 0] * m[2, 1] - m[1, 1] * m[2, 0]);
                    if (det > 0) list.Add(FromMatrix(m));
                }
            return list.ToArray();
        }

        public static Quat FromMatrix(double[,] m)
        {
            double tr = m[0, 0] + m[1, 1] + m[2, 2];
            Quat q;
            if (tr > 0)
            {
                double s = Math.Sqrt(tr + 1.0) * 2;
                q = new Quat(0.25 * s, (m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s);
            }
            else if (m[0, 0] > m[1, 1] && m[0, 0] > m[2, 2])
            {
                double s = Math.Sqrt(1.0 + m[0, 0] - m[1, 1] - m[2, 2]) * 2;
                q = new Quat((m[2, 1] - m[1, 2]) / s, 0.25 * s, (m[0, 1] + m[1, 0]) / s, (m[0, 2] + m[2, 0]) / s);
            }
            else if (m[1, 1] > m[2, 2])
            {
                double s = Math.Sqrt(1.0 + m[1, 1] - m[0, 0] - m[2, 2]) * 2;
                q = new Quat((m[0, 2] - m[2, 0]) / s, (m[0, 1] + m[1, 0]) / s, 0.25 * s, (m[1, 2] + m[2, 1]) / s);
            }
            else
            {
                double s = Math.Sqrt(1.0 + m[2, 2] - m[0, 0] - m[1, 1]) * 2;
                q = new Quat((m[1, 0] - m[0, 1]) / s, (m[0, 2] + m[2, 0]) / s, (m[1, 2] + m[2, 1]) / s, 0.25 * s);
            }
            return q.Normalized;
        }
    }
}
