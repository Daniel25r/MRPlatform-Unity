// Modelo de lente portado línea a línea del SDK oficial de Google Cardboard
// (sdk/lens_distortion.cc, sdk/distortion_mesh.cc, sdk/polynomial_radial_distortion.cc).
// Se usa en el Modo B (estéreo propio con ARCore 6DoF) para que la corrección de lentes
// sea la misma que aplica Cardboard en el Modo A con los mismos parámetros del QR.
using System;

namespace MRP.MathCore
{
    public enum Eye { Left = 0, Right = 1 }

    public struct Viewport
    {
        public double width, height, xEyeOffset, yEyeOffset; // unidades de tangente
    }

    public sealed class DistortionMeshData
    {
        public float[] ndc;      // x,y en [-1,1] de la pantalla COMPLETA
        public float[] uv;       // u,v en [0,1] de la textura del ojo (v=0 abajo)
        public int[] triangles;
        public int resolution;
    }

    public sealed class LensModel
    {
        public const double DefaultBorderSizeMeters = 0.003; // igual que el SDK

        public readonly CardboardParams P;
        public readonly double ScreenWidthM, ScreenHeightM;
        readonly double[] fovLeft; // rad: exterior(izq), interior(der), abajo, arriba

        public LensModel(CardboardParams p, double screenWidthMeters, double screenHeightMeters)
        {
            if (p.ScreenToLens <= 0) throw new ArgumentException("screen_to_lens debe ser > 0");
            P = p;
            ScreenWidthM = screenWidthMeters;
            ScreenHeightM = screenHeightMeters;
            fovLeft = CalculateFov();
        }

        // ---- polinomio radial ----
        public double DistortionFactor(double r2)
        {
            double rf = 1.0, f = 1.0;
            foreach (float k in P.Distortion) { rf *= r2; f += k * rf; }
            return f;
        }

        public double DistortRadius(double r) => r * DistortionFactor(r * r);

        public void Distort(double x, double y, out double dx, out double dy)
        {
            double f = DistortionFactor(x * x + y * y);
            dx = f * x; dy = f * y;
        }

        public void DistortInverse(double x, double y, out double ux, out double uy)
        {
            double radius = Math.Sqrt(x * x + y * y);
            if (radius < 1e-7) { ux = 0; uy = 0; return; }
            double r0 = radius / 2.0, r1 = radius / 3.0, r2;
            double dr0 = radius - DistortRadius(r0), dr1;
            int guard = 0;
            while (Math.Abs(r1 - r0) > 0.0001 && guard++ < 100)
            {
                dr1 = radius - DistortRadius(r1);
                if (Math.Abs(dr1 - dr0) < 1e-15) break;
                r2 = r1 - dr1 * ((r1 - r0) / (dr1 - dr0));
                r0 = r1; r1 = r2; dr0 = dr1;
            }
            ux = (r1 / radius) * x; uy = (r1 / radius) * y;
        }

        // ---- campo de visión ----
        public double YEyeOffsetMeters()
        {
            switch (P.Alignment)
            {
                case VerticalAlignment.Bottom: return P.TrayToLens - DefaultBorderSizeMeters;
                case VerticalAlignment.Top: return ScreenHeightM - P.TrayToLens - DefaultBorderSizeMeters;
                default: return ScreenHeightM / 2.0;
            }
        }

        double[] CalculateFov()
        {
            double d2r = Math.PI / 180.0;
            double e = P.ScreenToLens;
            double outer = (ScreenWidthM - P.InterLens) / 2.0;
            double inner = P.InterLens / 2.0;
            double bottom = YEyeOffsetMeters();
            double top = ScreenHeightM - bottom;
            double outerA = Math.Atan(DistortRadius(outer / e));
            double innerA = Math.Atan(DistortRadius(inner / e));
            double bottomA = Math.Atan(DistortRadius(bottom / e));
            double topA = Math.Atan(DistortRadius(top / e));
            return new[]
            {
                Math.Min(outerA, P.FovDeg[0] * d2r),
                Math.Min(innerA, P.FovDeg[1] * d2r),
                Math.Min(bottomA, P.FovDeg[2] * d2r),
                Math.Min(topA, P.FovDeg[3] * d2r),
            };
        }

        /// <summary>FOV del ojo en radianes: izquierda, derecha, abajo, arriba (el ojo derecho es espejo).</summary>
        public double[] Fov(Eye eye)
        {
            if (eye == Eye.Left) return (double[])fovLeft.Clone();
            return new[] { fovLeft[1], fovLeft[0], fovLeft[2], fovLeft[3] };
        }

        /// <summary>Planos del frustum a distancia 1 (tangentes): left(neg), right, bottom(neg), top.</summary>
        public void FrustumTangents(Eye eye, out double l, out double r, out double b, out double t)
        {
            var f = Fov(eye);
            l = -Math.Tan(f[0]); r = Math.Tan(f[1]); b = -Math.Tan(f[2]); t = Math.Tan(f[3]);
        }

        public void ViewportParams(Eye eye, out Viewport screen, out Viewport texture)
        {
            var fov = Fov(eye);
            double e = P.ScreenToLens;
            screen.width = ScreenWidthM / e;
            screen.height = ScreenHeightM / e;
            screen.xEyeOffset = eye == Eye.Left
                ? ((ScreenWidthM - P.InterLens) / 2.0) / e
                : ((ScreenWidthM + P.InterLens) / 2.0) / e;
            screen.yEyeOffset = YEyeOffsetMeters() / e;
            texture.width = Math.Tan(fov[0]) + Math.Tan(fov[1]);
            texture.height = Math.Tan(fov[2]) + Math.Tan(fov[3]);
            texture.xEyeOffset = Math.Tan(fov[0]);
            texture.yEyeOffset = Math.Tan(fov[2]);
        }

        /// <summary>Malla de distorsión (igual que DistortionMesh del SDK) pero con lista de triángulos.</summary>
        public DistortionMeshData BuildMesh(Eye eye, int resolution = 40)
        {
            ViewportParams(eye, out var s, out var t);
            int n = resolution;
            var ndc = new float[n * n * 2];
            var uv = new float[n * n * 2];
            for (int row = 0; row < n; row++)
                for (int col = 0; col < n; col++)
                {
                    double ut = (double)col / (n - 1), vt = (double)row / (n - 1);
                    double px = ut * t.width - t.xEyeOffset;
                    double py = vt * t.height - t.yEyeOffset;
                    DistortInverse(px, py, out double sx, out double sy);
                    double us = (sx + s.xEyeOffset) / s.width;
                    double vs = (sy + s.yEyeOffset) / s.height;
                    int i = (row * n + col) * 2;
                    ndc[i] = (float)(2 * us - 1); ndc[i + 1] = (float)(2 * vs - 1);
                    uv[i] = (float)ut; uv[i + 1] = (float)vt;
                }
            var tris = new int[(n - 1) * (n - 1) * 6];
            int k = 0;
            for (int row = 0; row < n - 1; row++)
                for (int col = 0; col < n - 1; col++)
                {
                    int a = row * n + col, b = a + 1, c = a + n, d = c + 1;
                    // sentido horario visto desde -Z (convención de Unity para caras frontales)
                    tris[k++] = a; tris[k++] = c; tris[k++] = b;
                    tris[k++] = b; tris[k++] = c; tris[k++] = d;
                }
            return new DistortionMeshData { ndc = ndc, uv = uv, triangles = tris, resolution = n };
        }

        /// <summary>Tamaño de textura por ojo para conservar la densidad de píxeles física
        /// en el centro de la lente (donde la distorsión es ~1). scale=1 → 1 píxel de textura por píxel físico.</summary>
        public void EyeTextureSize(Eye eye, double pxPerMeterX, double pxPerMeterY, double scale, int maxSize, out int w, out int h)
        {
            ViewportParams(eye, out _, out var t);
            double ww = t.width * P.ScreenToLens * pxPerMeterX * scale;
            double hh = t.height * P.ScreenToLens * pxPerMeterY * scale;
            double lim = Math.Max(ww, hh) > maxSize ? maxSize / Math.Max(ww, hh) : 1.0;
            w = Math.Max(64, (int)Math.Round(ww * lim));
            h = Math.Max(64, (int)Math.Round(hh * lim));
        }

        /// <summary>Densidad angular en el centro: píxeles físicos por grado.</summary>
        public double PixelsPerDegreeAtCenter(double pxPerMeterX) => P.ScreenToLens * pxPerMeterX * Math.PI / 180.0;
    }
}
