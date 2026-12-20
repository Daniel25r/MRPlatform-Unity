// Texturas, mallas y materiales generados por código (sin assets externos ni licencias de terceros).
using System.Collections.Generic;
using UnityEngine;

namespace MRP.Runtime
{
    public static class Tex
    {
        static Texture2D New(int size, string name)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            return t;
        }

        static Texture2D Done(Texture2D t, Color[] px) { t.SetPixels(px); t.Apply(true, true); return t; }

        static float Fbm(float x, float y, int oct = 4)
        {
            float a = 0.5f, s = 0;
            for (int i = 0; i < oct; i++) { s += a * Mathf.PerlinNoise(x, y); x *= 2.03f; y *= 2.03f; a *= 0.5f; }
            return s;
        }

        /// <summary>Tarima: 1 textura = 1 m × 1 m, tablas de 12.5 cm.</summary>
        public static Texture2D WoodFloor()
        {
            const int N = 1024; var t = New(N, "Tarima"); var px = new Color[N * N];
            var rnd = new System.Random(7);
            int planks = 8; var tone = new float[planks * 4]; var off = new float[planks * 4];
            for (int i = 0; i < tone.Length; i++) { tone[i] = 0.8f + (float)rnd.NextDouble() * 0.35f; off[i] = (float)rnd.NextDouble() * 50; }
            for (int y = 0; y < N; y++)
            {
                int row = y * planks / N;
                float vy = (y % (N / planks)) / (float)(N / planks);
                for (int x = 0; x < N; x++)
                {
                    float shift = (row % 2) * 0.5f;
                    float u = x / (float)N + shift; int seg = (int)Mathf.Floor(u * 2) & 3; float su = u * 2 - Mathf.Floor(u * 2);
                    int id = row * 4 + seg;
                    float grain = Fbm(su * 2 + off[id], vy * 40 + off[id], 3);
                    float ring = 0.5f + 0.5f * Mathf.Sin((vy * 30 + grain * 6) * 1.7f);
                    float k = tone[id] * (0.75f + 0.25f * ring) * (0.85f + 0.3f * grain);
                    Color c = new Color(0.55f * k, 0.36f * k, 0.21f * k);
                    if (vy < 0.03f || vy > 0.97f || su < 0.004f || su > 0.996f) c *= 0.45f;
                    px[y * N + x] = c;
                }
            }
            return Done(t, px);
        }

        public static Texture2D Plaster(Color baseColor, float amount, string name)
        {
            const int N = 512; var t = New(N, name); var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float n = Fbm(x * 0.02f, y * 0.02f, 5) - 0.5f;
                    px[y * N + x] = baseColor * (1 + n * amount);
                }
            return Done(t, px);
        }

        public static Texture2D Fabric(Color a, Color b, string name)
        {
            const int N = 256; var t = New(N, name); var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    bool warp = ((x / 2) + (y / 2)) % 2 == 0;
                    float n = Mathf.PerlinNoise(x * 0.3f, y * 0.3f) * 0.15f;
                    px[y * N + x] = Color.Lerp(a, b, warp ? 0.35f : 0.65f) * (0.92f + n);
                }
            return Done(t, px);
        }

        public static Texture2D Rug()
        {
            const int N = 512; var t = New(N, "Alfombra"); var px = new Color[N * N];
            Color red = new Color(0.45f, 0.1f, 0.08f), cream = new Color(0.85f, 0.78f, 0.62f), blue = new Color(0.12f, 0.18f, 0.35f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float edge = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
                    Color c = red;
                    if (edge < 0.06f) c = blue; else if (edge < 0.08f) c = cream;
                    else
                    {
                        float d = Mathf.Abs(u - 0.5f) + Mathf.Abs(v - 0.5f);
                        if (Mathf.Repeat(d * 12, 1) < 0.18f) c = cream;
                        if (d < 0.08f) c = blue;
                    }
                    c *= 0.9f + Mathf.PerlinNoise(x * 0.5f, y * 0.5f) * 0.2f;
                    px[y * N + x] = c;
                }
            return Done(t, px);
        }

        public static Texture2D Grass()
        {
            const int N = 512; var t = New(N, "Hierba"); var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float n = Fbm(x * 0.05f, y * 0.05f, 5);
                    float blade = Mathf.PerlinNoise(x * 0.9f, y * 0.25f);
                    px[y * N + x] = new Color(0.20f + 0.12f * n, 0.38f + 0.2f * n * blade, 0.12f + 0.06f * n);
                }
            return Done(t, px);
        }

        /// <summary>Puntos aleatorios para el estereograma (misma semilla en fondo y cuadrado).</summary>
        public static Texture2D RandomDots(int seed)
        {
            const int N = 256; var t = New(N, "Puntos" + seed); var px = new Color[N * N];
            var r = new System.Random(seed);
            for (int y = 0; y < N; y += 2)
                for (int x = 0; x < N; x += 2)
                {
                    Color c = r.NextDouble() < 0.5 ? Color.black : Color.white;
                    px[y * N + x] = c; px[y * N + x + 1] = c; px[(y + 1) * N + x] = c; px[(y + 1) * N + x + 1] = c;
                }
            t.filterMode = FilterMode.Bilinear;
            return Done(t, px);
        }

        public static Texture2D Checker(Color a, Color b, int cells, string name)
        {
            const int N = 256; var t = New(N, name); var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                    px[y * N + x] = ((x * cells / N) + (y * cells / N)) % 2 == 0 ? a : b;
            return Done(t, px);
        }

        public static Texture2D Painting()
        {
            const int N = 512; var t = New(N, "Cuadro"); var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float hill = 0.35f + 0.08f * Mathf.Sin(u * 7) + 0.05f * Mathf.Sin(u * 17 + 1);
                    Color sky = Color.Lerp(new Color(0.95f, 0.7f, 0.45f), new Color(0.3f, 0.45f, 0.75f), v);
                    Color c = v < hill ? Color.Lerp(new Color(0.15f, 0.3f, 0.15f), new Color(0.3f, 0.45f, 0.2f), v / hill) : sky;
                    float sun = Vector2.Distance(new Vector2(u, v), new Vector2(0.7f, 0.62f));
                    if (sun < 0.07f && v >= hill) c = new Color(1f, 0.9f, 0.6f);
                    c *= 0.9f + 0.2f * Mathf.PerlinNoise(x * 0.08f, y * 0.08f);
                    px[y * N + x] = c;
                }
            t.wrapMode = TextureWrapMode.Clamp;
            return Done(t, px);
        }

        public static Texture2D ClockFace()
        {
            const int N = 512; var t = New(N, "Reloj"); var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = x - N / 2f, dy = y - N / 2f, r = Mathf.Sqrt(dx * dx + dy * dy) / (N / 2f);
                    Color c = new Color(0.96f, 0.95f, 0.9f);
                    if (r > 0.92f) c = new Color(0.15f, 0.12f, 0.1f);
                    float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    float m = Mathf.Repeat(ang, 6f);
                    float h = Mathf.Repeat(ang, 30f);
                    if (r > 0.78f && r < 0.88f && (m < 0.8f || m > 5.2f)) c = new Color(0.2f, 0.2f, 0.2f);
                    if (r > 0.70f && r < 0.88f && (h < 1.6f || h > 28.4f)) c = Color.black;
                    px[y * N + x] = r > 1 ? new Color(0, 0, 0, 0) : c;
                }
            t.wrapMode = TextureWrapMode.Clamp;
            return Done(t, px);
        }
    }

    public static class MeshGen
    {
        /// <summary>Caja con UV en metros (la textura se repite cada metro) para que la escala sea coherente.</summary>
        public static Mesh Box(Vector3 size, float uvScale = 1f)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
            Vector3 h = size * 0.5f;
            void Face(Vector3 normal, Vector3 up, float w, float hgt, float depth)
            {
                Vector3 right = Vector3.Cross(normal, up); // derecha vista desde fuera (Unity es zurdo)
                Vector3 c = normal * depth;
                int b = v.Count;
                v.Add(c - right * w / 2 - up * hgt / 2); v.Add(c + right * w / 2 - up * hgt / 2);
                v.Add(c + right * w / 2 + up * hgt / 2); v.Add(c - right * w / 2 + up * hgt / 2);
                for (int i = 0; i < 4; i++) n.Add(normal);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(w * uvScale, 0)); uv.Add(new Vector2(w * uvScale, hgt * uvScale)); uv.Add(new Vector2(0, hgt * uvScale));
                tr.Add(b); tr.Add(b + 2); tr.Add(b + 1); tr.Add(b); tr.Add(b + 3); tr.Add(b + 2);
            }
            Face(Vector3.forward, Vector3.up, size.x, size.y, h.z);
            Face(Vector3.back, Vector3.up, size.x, size.y, h.z);
            Face(Vector3.right, Vector3.up, size.z, size.y, h.x);
            Face(Vector3.left, Vector3.up, size.z, size.y, h.x);
            Face(Vector3.up, Vector3.forward, size.x, size.z, h.y);
            Face(Vector3.down, Vector3.back, size.x, size.z, h.y);
            var m = new Mesh { name = "Box" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tr, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        public static Mesh Cylinder(float radius, float height, int seg = 32, float topRadius = -1)
        {
            if (topRadius < 0) topRadius = radius;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2; float c = Mathf.Cos(a), s = Mathf.Sin(a);
                v.Add(new Vector3(c * radius, 0, s * radius)); v.Add(new Vector3(c * topRadius, height, s * topRadius));
                Vector3 nn = new Vector3(c, (radius - topRadius) / height, s).normalized; n.Add(nn); n.Add(nn);
                uv.Add(new Vector2(i / (float)seg * 2 * Mathf.PI * radius, 0)); uv.Add(new Vector2(i / (float)seg * 2 * Mathf.PI * radius, height));
                if (i < seg) { int b = i * 2; tr.Add(b); tr.Add(b + 1); tr.Add(b + 2); tr.Add(b + 1); tr.Add(b + 3); tr.Add(b + 2); }
            }
            for (int cap = 0; cap < 2; cap++)
            {
                float y = cap == 0 ? 0 : height, r = cap == 0 ? radius : topRadius;
                int center = v.Count; v.Add(new Vector3(0, y, 0)); n.Add(cap == 0 ? Vector3.down : Vector3.up); uv.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2;
                    v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r)); n.Add(cap == 0 ? Vector3.down : Vector3.up);
                    uv.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
                    if (i < seg)
                    {
                        if (cap == 0) { tr.Add(center); tr.Add(center + 1 + i); tr.Add(center + 2 + i); }
                        else { tr.Add(center); tr.Add(center + 2 + i); tr.Add(center + 1 + i); }
                    }
                }
            }
            var m = new Mesh { name = "Cyl" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tr, 0); m.RecalculateBounds();
            return m;
        }
    }

    public static class Mats
    {
        static Material s_Lit, s_Emissive, s_Unlit;
        static readonly Dictionary<string, Material> s_Cache = new Dictionary<string, Material>();

        static Material Base(ref Material cache, string path)
        {
            if (cache == null)
            {
                cache = Resources.Load<Material>(path);
                if (cache == null) Debug.LogError("[MRP] Falta el material " + path + " (ejecuta «MR Platform/2. Configurar proyecto»)");
            }
            return cache;
        }

        public static Material Lit(string key, Color color, Texture tex = null, float smooth = 0.25f, float metallic = 0f, float tiling = 1f)
        {
            if (s_Cache.TryGetValue(key, out var m)) return m;
            m = new Material(Base(ref s_Lit, "MRP/Lit")) { name = key };
            m.SetColor("_BaseColor", color);
            if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling)); }
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metallic);
            s_Cache[key] = m;
            return m;
        }

        public static Material Emissive(string key, Color color, Color emission)
        {
            if (s_Cache.TryGetValue(key, out var m)) return m;
            m = new Material(Base(ref s_Emissive, "MRP/LitEmissive")) { name = key };
            m.SetColor("_BaseColor", color);
            m.SetColor("_EmissionColor", emission);
            s_Cache[key] = m;
            return m;
        }

        public static Material Unlit(string key, Color color, Texture tex = null)
        {
            if (s_Cache.TryGetValue(key, out var m)) return m;
            m = new Material(Base(ref s_Unlit, "MRP/Unlit")) { name = key };
            m.SetColor("_BaseColor", color);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            s_Cache[key] = m;
            return m;
        }
    }
}
