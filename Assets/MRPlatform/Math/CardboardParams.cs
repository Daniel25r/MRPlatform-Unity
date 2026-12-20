// Parámetros ópticos del visor, en el mismo formato que usa el SDK oficial de Google Cardboard
// (mensaje protobuf cardboard.DeviceParams, ver sdk/qrcode/.../cardboard_device.proto).
// Fuente de los valores: el QR de TU visor escaneado en el Modo A (el SDK los guarda en
// <filesDir>/Cardboard/current_device_params con cabecera centinela 0x35587a2b + longitud, big endian).
// Si nunca se ha escaneado un QR se usan los valores oficiales "Cardboard v1" del SDK
// (CardboardV1DeviceParams.java), no valores inventados.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MRP.MathCore
{
    public enum VerticalAlignment { Bottom = 0, Center = 1, Top = 2 }

    public sealed class CardboardParams
    {
        public const int StreamSentinel = 0x35587a2b;

        public string Vendor = "";
        public string Model = "";
        public float ScreenToLens;          // m
        public float InterLens;             // m
        public float[] FovDeg = new float[4]; // izquierdo: exterior, interior, abajo, arriba
        public VerticalAlignment Alignment = VerticalAlignment.Bottom;
        public float TrayToLens;            // m
        public float[] Distortion = new float[0];
        public string Source = "";          // de dónde salieron (QR, por defecto v1, URI...)

        public static CardboardParams CardboardV1()
        {
            return new CardboardParams
            {
                Vendor = "Google, Inc.",
                Model = "Cardboard v1",
                ScreenToLens = 0.042f,
                InterLens = 0.06f,
                FovDeg = new[] { 40f, 40f, 40f, 40f },
                Alignment = VerticalAlignment.Bottom,
                TrayToLens = 0.035f,
                Distortion = new[] { 0.441f, 0.156f },
                Source = "Valores oficiales Cardboard v1 (no se ha escaneado el QR del visor)"
            };
        }

        public CardboardParams Clone()
        {
            var c = (CardboardParams)MemberwiseClone();
            c.FovDeg = (float[])FovDeg.Clone();
            c.Distortion = (float[])Distortion.Clone();
            return c;
        }

        /// <summary>Lee el archivo guardado por el SDK (centinela + longitud + protobuf).</summary>
        public static CardboardParams FromStoredFile(byte[] file)
        {
            if (file == null || file.Length < 8) throw new FormatException("archivo demasiado corto");
            int sentinel = (file[0] << 24) | (file[1] << 16) | (file[2] << 8) | file[3];
            int len = (file[4] << 24) | (file[5] << 16) | (file[6] << 8) | file[7];
            if (sentinel != StreamSentinel) throw new FormatException("centinela incorrecto");
            if (len < 0 || len > file.Length - 8) throw new FormatException("longitud incorrecta");
            var proto = new byte[len];
            Array.Copy(file, 8, proto, 0, len);
            return FromProto(proto);
        }

        /// <summary>Lee una URI https://google.com/cardboard/cfg?p=... (base64 URL-safe sin relleno).</summary>
        public static CardboardParams FromUri(string uri)
        {
            int i = uri.IndexOf("p=", StringComparison.Ordinal);
            if (i < 0) throw new FormatException("la URI no contiene p=");
            string b64 = uri.Substring(i + 2);
            int amp = b64.IndexOf('&');
            if (amp >= 0) b64 = b64.Substring(0, amp);
            b64 = b64.Replace('-', '+').Replace('_', '/');
            while (b64.Length % 4 != 0) b64 += "=";
            return FromProto(Convert.FromBase64String(b64));
        }

        public string ToUri()
        {
            string b64 = Convert.ToBase64String(ToProto()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return "https://google.com/cardboard/cfg?p=" + b64;
        }

        public static CardboardParams FromProto(byte[] b)
        {
            var p = new CardboardParams { FovDeg = new float[0], Distortion = new float[0] };
            var fov = new List<float>();
            var dist = new List<float>();
            bool hasS2L = false, hasIL = false, hasTray = false;
            int pos = 0;
            while (pos < b.Length)
            {
                ulong key = ReadVarint(b, ref pos);
                int field = (int)(key >> 3);
                int wire = (int)(key & 7);
                switch (wire)
                {
                    case 0:
                    {
                        ulong v = ReadVarint(b, ref pos);
                        if (field == 11) p.Alignment = (VerticalAlignment)(int)v;
                        break;
                    }
                    case 1: pos += 8; break;
                    case 5:
                    {
                        float f = ReadFloat(b, ref pos);
                        if (field == 3) { p.ScreenToLens = f; hasS2L = true; }
                        else if (field == 4) { p.InterLens = f; hasIL = true; }
                        else if (field == 6) { p.TrayToLens = f; hasTray = true; }
                        else if (field == 5) fov.Add(f);
                        else if (field == 7) dist.Add(f);
                        break;
                    }
                    case 2:
                    {
                        int len = (int)ReadVarint(b, ref pos);
                        if (len < 0 || pos + len > b.Length) throw new FormatException("campo truncado");
                        if (field == 1) p.Vendor = Encoding.UTF8.GetString(b, pos, len);
                        else if (field == 2) p.Model = Encoding.UTF8.GetString(b, pos, len);
                        else if (field == 5 || field == 7)
                        {
                            int end = pos + len, q = pos;
                            while (q + 4 <= end) (field == 5 ? fov : dist).Add(ReadFloat(b, ref q));
                        }
                        pos += len;
                        break;
                    }
                    default: throw new FormatException("tipo de cable no soportado " + wire);
                }
            }
            var v1 = CardboardV1();
            var missing = new List<string>();
            if (!hasS2L) { p.ScreenToLens = v1.ScreenToLens; missing.Add("screen_to_lens"); }
            if (!hasIL) { p.InterLens = v1.InterLens; missing.Add("inter_lens"); }
            if (!hasTray) { p.TrayToLens = v1.TrayToLens; if (p.Alignment != VerticalAlignment.Center) missing.Add("tray_to_lens"); }
            if (fov.Count < 4) { fov = new List<float>(v1.FovDeg); missing.Add("fov"); }
            p.FovDeg = fov.ToArray();
            p.Distortion = dist.ToArray();
            p.Source = missing.Count == 0 ? "QR del visor" : "QR del visor (faltaban: " + string.Join(", ", missing) + ", se usaron valores v1)";
            return p;
        }

        public byte[] ToProto()
        {
            var ms = new MemoryStream();
            void Key(int f, int w) => WriteVarint(ms, (ulong)((f << 3) | w));
            void Str(int f, string s) { var by = Encoding.UTF8.GetBytes(s ?? ""); Key(f, 2); WriteVarint(ms, (ulong)by.Length); ms.Write(by, 0, by.Length); }
            void Flt(int f, float v) { Key(f, 5); WriteFloat(ms, v); }
            void Packed(int f, float[] a) { Key(f, 2); WriteVarint(ms, (ulong)(a.Length * 4)); foreach (var v in a) WriteFloat(ms, v); }
            Str(1, Vendor); Str(2, Model);
            Flt(3, ScreenToLens); Flt(4, InterLens);
            Packed(5, FovDeg);
            Flt(6, TrayToLens);
            Packed(7, Distortion);
            Key(11, 0); WriteVarint(ms, (ulong)Alignment);
            return ms.ToArray();
        }

        static ulong ReadVarint(byte[] b, ref int pos)
        {
            ulong r = 0; int shift = 0;
            while (true)
            {
                if (pos >= b.Length) throw new FormatException("varint truncado");
                byte c = b[pos++];
                r |= (ulong)(c & 0x7f) << shift;
                if ((c & 0x80) == 0) return r;
                shift += 7;
                if (shift > 63) throw new FormatException("varint inválido");
            }
        }

        static float ReadFloat(byte[] b, ref int pos)
        {
            if (pos + 4 > b.Length) throw new FormatException("float truncado");
            float f = BitConverter.ToSingle(BitConverter.IsLittleEndian ? b : Rev(b, pos), BitConverter.IsLittleEndian ? pos : 0);
            pos += 4;
            return f;
        }

        static byte[] Rev(byte[] b, int pos) => new[] { b[pos + 3], b[pos + 2], b[pos + 1], b[pos] };

        static void WriteVarint(Stream s, ulong v)
        {
            while (v >= 0x80) { s.WriteByte((byte)(v | 0x80)); v >>= 7; }
            s.WriteByte((byte)v);
        }

        static void WriteFloat(Stream s, float f)
        {
            var by = BitConverter.GetBytes(f);
            if (!BitConverter.IsLittleEndian) Array.Reverse(by);
            s.Write(by, 0, 4);
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Visor: {Vendor} {Model}");
            sb.AppendLine($"Origen: {Source}");
            sb.AppendLine($"Pantalla-lente: {ScreenToLens * 1000:F1} mm, separación de lentes: {InterLens * 1000:F1} mm");
            sb.AppendLine($"FOV máx (ext/int/abajo/arriba): {string.Join("/", Array.ConvertAll(FovDeg, f => f.ToString("F0")))}°");
            sb.AppendLine($"Alineación vertical: {Alignment}, bandeja-lente: {TrayToLens * 1000:F1} mm");
            sb.Append($"Distorsión k: {string.Join(", ", Array.ConvertAll(Distortion, f => f.ToString("F3")))}");
            return sb.ToString();
        }
    }
}
