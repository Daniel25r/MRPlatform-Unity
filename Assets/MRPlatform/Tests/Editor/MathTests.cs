// Pruebas EditMode (Unity Test Framework / NUnit). También se ejecutan fuera de Unity con
// `dotnet test` (ver tools/mathtests) porque MRP.Math no depende de UnityEngine.
using System;
using System.Collections.Generic;
using NUnit.Framework;
using MRP.MathCore;

namespace MRP.Tests
{
    public class CardboardParamsTests
    {
        // URI de ejemplo copiada literalmente del SDK (Runtime/Api.cs, comentario de SaveDeviceParams).
        const string SampleUri = "https://google.com/cardboard/cfg?p=CgZHb29nbGUSEkNhcmRib2FyZCBJL08gMjAxNR0rGBU9JQHegj0qEAAASEIAAEhCAABIQgAASEJYADUpXA89OggeZnc-Ej6aPlAAYAM";

        [Test]
        public void ParsesOfficialSampleUri()
        {
            var p = CardboardParams.FromUri(SampleUri);
            Assert.AreEqual("Google", p.Vendor);
            Assert.AreEqual("Cardboard I/O 2015", p.Model);
            Assert.AreEqual(4, p.FovDeg.Length);
            Assert.AreEqual(50f, p.FovDeg[0], 1e-4);
            Assert.AreEqual(2, p.Distortion.Length);
            Assert.That(p.ScreenToLens, Is.InRange(0.03f, 0.05f));
            Assert.That(p.InterLens, Is.InRange(0.055f, 0.07f));
            Assert.AreEqual(VerticalAlignment.Bottom, p.Alignment);
            TestContext.WriteLine(p.ToString());
        }

        [Test]
        public void RoundTripProtoUriAndStoredFile()
        {
            var a = CardboardParams.CardboardV1();
            var b = CardboardParams.FromUri(a.ToUri());
            Assert.AreEqual(a.Model, b.Model);
            Assert.AreEqual(a.ScreenToLens, b.ScreenToLens, 1e-7);
            Assert.AreEqual(a.Distortion[1], b.Distortion[1], 1e-7);
            Assert.AreEqual(a.Alignment, b.Alignment);

            byte[] proto = a.ToProto();
            var file = new byte[proto.Length + 8];
            int s = CardboardParams.StreamSentinel;
            file[0] = (byte)(s >> 24); file[1] = (byte)(s >> 16); file[2] = (byte)(s >> 8); file[3] = (byte)s;
            file[4] = 0; file[5] = 0; file[6] = (byte)(proto.Length >> 8); file[7] = (byte)proto.Length;
            Array.Copy(proto, 0, file, 8, proto.Length);
            var c = CardboardParams.FromStoredFile(file);
            Assert.AreEqual(a.InterLens, c.InterLens, 1e-7);
            Assert.AreEqual("QR del visor", c.Source);
        }

        [Test]
        public void RejectsBadSentinel()
        {
            Assert.Throws<FormatException>(() => CardboardParams.FromStoredFile(new byte[] { 1, 2, 3, 4, 0, 0, 0, 0 }));
        }
    }

    public class LensModelTests
    {
        static LensModel V1On(double w, double h) => new LensModel(CardboardParams.CardboardV1(), w, h);

        [Test]
        public void DistortInverseRoundTrip()
        {
            var m = V1On(0.135, 0.063);
            for (double r = 0.05; r < 1.2; r += 0.05)
            {
                m.Distort(r * 0.6, r * 0.8, out double dx, out double dy);
                m.DistortInverse(dx, dy, out double ux, out double uy);
                Assert.AreEqual(r * 0.6, ux, 2e-4);
                Assert.AreEqual(r * 0.8, uy, 2e-4);
            }
        }

        [Test]
        public void FovIsMirroredAndCapped()
        {
            var m = V1On(0.135, 0.063);
            var l = m.Fov(Eye.Left); var r = m.Fov(Eye.Right);
            Assert.AreEqual(l[0], r[1], 1e-12);
            Assert.AreEqual(l[1], r[0], 1e-12);
            foreach (var a in l) Assert.LessOrEqual(a, 40 * Math.PI / 180 + 1e-9);
        }

        [Test]
        public void LensCenterMapsToLensPositionOnScreen()
        {
            double W = 0.135, H = 0.063;
            var m = V1On(W, H);
            m.ViewportParams(Eye.Left, out var s, out var t);
            // El punto de tangente (0,0) es el centro óptico: debe caer a (W-IPD)/2 del borde izquierdo
            double us = (0 + s.xEyeOffset) / s.width;
            Assert.AreEqual((W - 0.06) / 2 / W, us, 1e-6); // 0.06f en float
            double vs = (0 + s.yEyeOffset) / s.height;
            Assert.AreEqual((0.035 - 0.003) / H, vs, 1e-6);
        }

        [Test]
        public void MeshCoversLeftHalfOnlyForLeftEye()
        {
            var m = V1On(0.135, 0.063);
            var mesh = m.BuildMesh(Eye.Left, 20);
            Assert.AreEqual(20 * 20 * 2, mesh.ndc.Length);
            Assert.AreEqual(19 * 19 * 6, mesh.triangles.Length);
            // el centro de la lente izquierda está en la mitad izquierda (ndc x < 0)
            m.ViewportParams(Eye.Left, out var s, out _);
            Assert.Less(2 * (s.xEyeOffset / s.width) - 1, 0);
        }

        /// <summary>Cada vértice de la malla, pasado por la distorsión directa de la lente,
        /// debe caer exactamente en su coordenada de textura (consistencia malla ↔ lente).</summary>
        [Test]
        public void MeshVerticesInvertTheLens()
        {
            var m = V1On(0.1365, 0.0628);
            foreach (Eye e in new[] { Eye.Left, Eye.Right })
            {
                m.ViewportParams(e, out var s, out var t);
                var mesh = m.BuildMesh(e, 40);
                for (int i = 0; i < mesh.uv.Length; i += 2)
                {
                    double sx = (mesh.ndc[i] + 1) / 2 * s.width - s.xEyeOffset;
                    double sy = (mesh.ndc[i + 1] + 1) / 2 * s.height - s.yEyeOffset;
                    m.Distort(sx, sy, out double tx, out double ty);
                    Assert.AreEqual(mesh.uv[i] * t.width - t.xEyeOffset, tx, 1e-3);
                    Assert.AreEqual(mesh.uv[i + 1] * t.height - t.yEyeOffset, ty, 1e-3);
                }
            }
        }

        [Test]
        public void EyeTextureSizeIsBoundedAndPositive()
        {
            var m = V1On(0.135, 0.063);
            double ppm = 400 / 0.0254;
            m.EyeTextureSize(Eye.Left, ppm, ppm, 1.0, 2048, out int w, out int h);
            Assert.That(w, Is.InRange(64, 2048));
            Assert.That(h, Is.InRange(64, 2048));
            TestContext.WriteLine($"textura por ojo {w}x{h}, {m.PixelsPerDegreeAtCenter(ppm):F1} px/grado");
        }
    }

    public class FusionTests
    {
        // Trayectoria sintética de cabeza: giro lateral + cabeceo + algo de alabeo.
        static Quat TrueHead(double t)
        {
            var yaw = Quat.FromAxisAngle(new Vec3(0, 1, 0), 0.9 * Math.Sin(1.3 * t));
            var pitch = Quat.FromAxisAngle(new Vec3(1, 0, 0), 0.5 * Math.Sin(0.9 * t + 1));
            var roll = Quat.FromAxisAngle(new Vec3(0, 0, 1), 0.15 * Math.Sin(2.1 * t));
            return yaw * pitch * roll;
        }

        static void Synthesize(bool mirror, Quat rightSecret, Quat leftSecret, double lag,
                               out List<TimedQuat> arcore, out GyroHistory gyro, double duration = 4)
        {
            gyro = new GyroHistory(2048);
            arcore = new List<TimedQuat>();
            for (double t = 0; t <= duration; t += 1.0 / 200)
            {
                Quat G = leftSecret.Conjugate * TrueHead(t);         // A = L·G
                Quat GR = G * rightSecret.Conjugate;                   // Convert(raw) = mirror(raw)·R = G
                Quat raw = mirror ? GR.MirrorZ : GR;
                gyro.Add(t, raw);
            }
            for (double t = 0.3; t <= duration; t += 1.0 / 30)
                arcore.Add(new TimedQuat(t, TrueHead(t - lag)));       // llega con retraso
        }

        [Test]
        public void SolverRecoversHiddenConventionAndLag()
        {
            var rots = Quat.AxisAlignedRotations();
            Assert.AreEqual(24, rots.Length);
            var R = rots[17];
            var L = Quat.FromAxisAngle(new Vec3(0.3, 1, 0.1), 2.0);
            Synthesize(true, R, L, 0.065, out var ar, out var gy);
            var cal = FusionSolver.Solve(ar, gy);
            TestContext.WriteLine($"{cal.Message} residuo {cal.ResidualDeg:F3}° retraso {cal.LagSec * 1000:F0} ms");
            Assert.IsTrue(cal.Mirror);
            Assert.Less(Quat.Angle(cal.Right, R) * 180 / Math.PI, 0.5);
            Assert.AreEqual(0.065, cal.LagSec, 0.006);
            Assert.Less(cal.ResidualDeg, 0.5);
        }

        [Test]
        public void SolverRefusesWhenMotionIsTooSmall()
        {
            var gy = new GyroHistory();
            var ar = new List<TimedQuat>();
            for (double t = 0; t < 3; t += 0.005) gy.Add(t, Quat.Identity);
            for (double t = 0.3; t < 3; t += 1.0 / 30) ar.Add(new TimedQuat(t, Quat.Identity));
            var cal = FusionSolver.Solve(ar, gy);
            Assert.AreEqual(double.MaxValue, cal.ResidualDeg);
            StringAssert.Contains("mueve", cal.Message);
        }

        [Test]
        public void FilterTracksTruthBetweenArcoreSamples()
        {
            var R = Quat.AxisAlignedRotations()[5];
            var L = Quat.FromAxisAngle(new Vec3(0, 1, 0), 1.0);
            Synthesize(false, R, L, 0.05, out var ar, out var gy, 6);
            var cal = FusionSolver.Solve(ar.GetRange(0, 100), gy);
            var f = new HeadOrientationFilter(cal);
            foreach (var s in ar) f.OnArcoreSample(s.t, s.q, gy);
            // Con el último dato del sensor (t=6) la orientación debe coincidir con la real en t=6.
            var est = f.Predict(gy, 6.0, 0);
            double err = Quat.Angle(est, TrueHead(6.0)) * 180 / Math.PI;
            TestContext.WriteLine($"error {err:F3}°");
            Assert.Less(err, 0.5);
        }

        [Test]
        public void PositionPredictorExtrapolatesWithLimit()
        {
            var p = new PositionPredictor { MaxExtrapolation = 0.04 };
            p.Add(0.0, new Vec3(0, 0, 0));
            p.Add(0.033, new Vec3(0.033, 0, 0)); // 1 m/s
            var a = p.Predict(0.043, 0, true);
            Assert.AreEqual(0.043, a.x, 1e-3);
            var b = p.Predict(1.0, 0, true);      // limitado a 40 ms
            Assert.AreEqual(0.073, b.x, 1e-3);
            Assert.AreEqual(0.033, p.Predict(1.0, 0, false).x, 1e-9);
        }
    }

    public class FrameStatsTests
    {
        [Test]
        public void Percentiles()
        {
            var s = new FrameStats(100);
            for (int i = 1; i <= 100; i++) s.Add(i);
            Assert.AreEqual(50.5, s.Mean, 1e-9);
            Assert.AreEqual(50.5, s.Percentile(50), 1e-9);
            Assert.AreEqual(100, s.Percentile(100), 1e-9);
            Assert.AreEqual(10, s.CountOver(90));
        }
    }
}
