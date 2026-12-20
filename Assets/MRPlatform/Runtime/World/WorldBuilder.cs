// MR PLATFORM — PRESENCE LAB
// Salón de 6 × 8 × 2.8 m + pasillo de 6 m + estudio de 3.6 × 3.8 m, a escala real (1 unidad = 1 m),
// con geometría 3D de verdad: paredes con grosor y colisión (no se atraviesan al caminar en el sitio),
// ventanas con paisaje exterior en 3D, puertas, muebles, objetos a 0.5 m–400 m, luz solar con sombras,
// lámparas, sonido espacial y una rosa de orientación en el suelo para comprobar que el mundo no se
// mueve al girar la cabeza.
// El usuario empieza en (0, altura de ojos, 0) mirando a +Z (las ventanas).
using UnityEngine;
using UnityEngine.Rendering;

namespace MRP.Runtime
{
    public class WorldBuilder : MonoBehaviour
    {
        public Light Sun { get; private set; }
        public Transform ReferenceCube { get; private set; }
        public Transform Sculpture { get; private set; }
        Transform m_Root;
        Transform m_ClockHour, m_ClockMin, m_ClockSec;

        const float W = 6f, D = 8f, H = 2.8f, T = 0.15f; // ancho, fondo, alto, grosor de pared

        public void Build()
        {
            m_Root = new GameObject("MR PLATFORM — PRESENCE LAB").transform;
            m_Root.SetParent(transform, false);

            var floorTex = Tex.WoodFloor();
            var wallTex = Tex.Plaster(new Color(0.86f, 0.82f, 0.74f), 0.12f, "Pared");
            var ceilTex = Tex.Plaster(new Color(0.95f, 0.95f, 0.93f), 0.05f, "Techo");
            var mFloor = Mats.Lit("suelo", Color.white, floorTex, 0.35f);
            var mWall = Mats.Lit("pared", Color.white, wallTex, 0.1f);
            var mWallAccent = Mats.Lit("paredAcento", new Color(0.55f, 0.65f, 0.62f), wallTex, 0.1f);
            var mCeil = Mats.Lit("techo", Color.white, ceilTex, 0.05f);
            var mTrim = Mats.Lit("moldura", new Color(0.95f, 0.94f, 0.9f), null, 0.4f);
            var mWood = Mats.Lit("madera", new Color(1f, 0.85f, 0.7f), floorTex, 0.45f, 0, 0.5f);
            var mDarkWood = Mats.Lit("maderaOscura", new Color(0.55f, 0.42f, 0.32f), floorTex, 0.4f, 0, 0.5f);

            // ---- suelo y techo ----
            Box("Suelo", new Vector3(0, -0.05f, 0), new Vector3(W, 0.1f, D), mFloor);
            Box("Techo", new Vector3(0, H + 0.05f, 0), new Vector3(W, 0.1f, D), mCeil);

            // ---- pared frontal (z = +4) con dos ventanas de 1.2 × 1.3 m, alféizar a 0.9 m ----
            float zF = D / 2 + T / 2;
            Box("ParedFrontal_Baja", new Vector3(0, 0.45f, zF), new Vector3(W + 2 * T, 0.9f, T), mWallAccent);
            Box("ParedFrontal_Alta", new Vector3(0, 2.5f, zF), new Vector3(W + 2 * T, 0.6f, T), mWallAccent);
            Box("ParedFrontal_Izq", new Vector3(-2.5f - T / 2, 1.55f, zF), new Vector3(1.0f + T, 1.3f, T), mWallAccent);
            Box("ParedFrontal_Centro", new Vector3(0, 1.55f, zF), new Vector3(1.6f, 1.3f, T), mWallAccent);
            Box("ParedFrontal_Der", new Vector3(2.5f + T / 2, 1.55f, zF), new Vector3(1.0f + T, 1.3f, T), mWallAccent);
            WindowFrame(new Vector3(-1.4f, 1.55f, zF), mTrim);
            WindowFrame(new Vector3(1.4f, 1.55f, zF), mTrim);

            // ---- pared trasera (z = -4) ----
            Box("ParedTrasera", new Vector3(0, H / 2, -D / 2 - T / 2), new Vector3(W + 2 * T, H, T), mWall);

            // ---- pared derecha (x = +3) ----
            Box("ParedDerecha", new Vector3(W / 2 + T / 2, H / 2, 0), new Vector3(T, H, D), mWall);

            // ---- pared izquierda (x = -3) con puerta de 0.9 × 2.1 m en z ∈ [1.05, 1.95] ----
            float xL = -W / 2 - T / 2;
            Box("ParedIzq_A", new Vector3(xL, H / 2, (-D / 2 + 1.05f) / 2), new Vector3(T, H, 1.05f + D / 2), mWall);
            Box("ParedIzq_B", new Vector3(xL, H / 2, (1.95f + D / 2) / 2), new Vector3(T, H, D / 2 - 1.95f), mWall);
            Box("ParedIzq_Dintel", new Vector3(xL, (2.1f + H) / 2, 1.5f), new Vector3(T, H - 2.1f, 0.9f), mWall);
            Box("Marco_Puerta_A", new Vector3(xL + 0.09f, 1.05f, 1.02f), new Vector3(0.04f, 2.1f, 0.06f), mTrim);
            Box("Marco_Puerta_B", new Vector3(xL + 0.09f, 1.05f, 1.98f), new Vector3(0.04f, 2.1f, 0.06f), mTrim);
            Box("Marco_Puerta_Arriba", new Vector3(xL + 0.09f, 2.13f, 1.5f), new Vector3(0.04f, 0.06f, 1.02f), mTrim);
            // Hoja de la puerta abierta 75° hacia dentro, con bisagra en z = 1.95
            var hinge = new GameObject("Bisagra").transform; hinge.SetParent(m_Root, false);
            hinge.localPosition = new Vector3(-W / 2, 0, 1.95f);
            hinge.localRotation = Quaternion.Euler(0, -75, 0);
            var door = Box("Puerta", Vector3.zero, new Vector3(0.04f, 2.08f, 0.88f), mDarkWood, hinge);
            door.localPosition = new Vector3(0.02f, 1.04f, -0.44f);
            var handle = Sphere("Manilla", Vector3.zero, 0.05f, Mats.Lit("metal", new Color(0.8f, 0.75f, 0.6f), null, 0.85f, 1f), hinge);
            handle.localPosition = new Vector3(0.07f, 1.0f, -0.8f);

            // ---- pasillo de 6 m tras la puerta (profundidad lejana) ----
            Box("Pasillo_Suelo", new Vector3(-6.1f, -0.05f, 1.5f), new Vector3(6f, 0.1f, 1.2f), mFloor);
            Box("Pasillo_Techo", new Vector3(-6.1f, 2.45f, 1.5f), new Vector3(6f, 0.1f, 1.2f), mCeil);
            Box("Pasillo_ParedA", new Vector3(-6.1f, 1.2f, 0.85f), new Vector3(6f, 2.4f, 0.1f), mWall);
            // Pared B del pasillo con la puerta del estudio (x ∈ [-8.3, -7.4], 2.1 m de alto)
            Box("Pasillo_ParedB_A", new Vector3(-8.7f, 1.2f, 2.15f), new Vector3(0.8f, 2.4f, 0.1f), mWall);
            Box("Pasillo_ParedB_B", new Vector3(-5.25f, 1.2f, 2.15f), new Vector3(4.3f, 2.4f, 0.1f), mWall);
            Box("Pasillo_ParedB_Dintel", new Vector3(-7.85f, 2.25f, 2.15f), new Vector3(0.9f, 0.3f, 0.1f), mWall);
            Box("Pasillo_Fondo", new Vector3(-9.15f, 1.2f, 1.5f), new Vector3(0.1f, 2.4f, 1.4f), mWallAccent);
            Box("Pasillo_Cuadro", new Vector3(-9.08f, 1.5f, 1.5f), new Vector3(0.03f, 0.6f, 0.8f), Mats.Lit("cuadro", Color.white, Tex.Painting(), 0.2f));
            PointLight("LuzPasillo", new Vector3(-7.5f, 2.3f, 1.5f), new Color(1f, 0.85f, 0.65f), 1.1f, 5f);
            Emissive("PlafonPasillo", new Vector3(-7.5f, 2.38f, 1.5f), new Vector3(0.3f, 0.03f, 0.3f));

            // ---- zócalos ----
            Box("Zocalo_Trasero", new Vector3(0, 0.05f, -D / 2 + 0.01f), new Vector3(W, 0.1f, 0.02f), mTrim);
            Box("Zocalo_Derecho", new Vector3(W / 2 - 0.01f, 0.05f, 0), new Vector3(0.02f, 0.1f, D), mTrim);
            Box("Zocalo_Frontal", new Vector3(0, 0.05f, D / 2 - 0.01f), new Vector3(W, 0.1f, 0.02f), mTrim);

            // ---- alfombra ----
            Box("Alfombra", new Vector3(0, 0.005f, 0.8f), new Vector3(2.4f, 0.01f, 1.7f), Mats.Lit("alfombra", Color.white, Tex.Rug(), 0.05f));

            // ---- mesa delante del usuario (tablero a 0.75 m) con objetos de referencia ----
            Vector3 tablePos = new Vector3(0, 0, 0.9f);
            Box("Mesa_Tablero", tablePos + new Vector3(0, 0.735f, 0), new Vector3(1.2f, 0.03f, 0.7f), mWood);
            foreach (var sx in new[] { -0.55f, 0.55f })
                foreach (var sz in new[] { -0.3f, 0.3f })
                    Box("Mesa_Pata", tablePos + new Vector3(sx, 0.36f, sz), new Vector3(0.04f, 0.72f, 0.04f), mWood);
            // Cubo de referencia de 10 cm con cuadrícula de 2 cm y etiqueta
            ReferenceCube = Box("Cubo_10cm", tablePos + new Vector3(0, 0.8f, -0.05f), new Vector3(0.1f, 0.1f, 0.1f),
                Mats.Lit("cuboRef", Color.white, Tex.Checker(new Color(0.95f, 0.95f, 0.95f), new Color(0.9f, 0.35f, 0.1f), 5, "Cuadricula"), 0.3f, 0, 10f));
            UI3D.Text(ReferenceCube, "10 cm", new Vector3(0, 0.09f, 0), 0.025f, new Color(0.1f, 0.1f, 0.1f)).transform.localRotation = Quaternion.identity;
            // Taza
            var mug = Cylinder("Taza", tablePos + new Vector3(-0.35f, 0.75f, -0.12f), 0.04f, 0.095f, Mats.Lit("ceramica", new Color(0.15f, 0.35f, 0.6f), null, 0.75f));
            Cylinder("Cafe", tablePos + new Vector3(-0.35f, 0.835f, -0.12f), 0.035f, 0.003f, Mats.Lit("cafe", new Color(0.18f, 0.09f, 0.04f), null, 0.9f));
            // Libros apilados
            Color[] bookColors = { new Color(0.6f, 0.1f, 0.1f), new Color(0.1f, 0.3f, 0.2f), new Color(0.15f, 0.2f, 0.45f) };
            for (int i = 0; i < 3; i++)
            {
                var bk = Box("Libro", tablePos + new Vector3(0.35f, 0.765f + i * 0.032f, 0.05f), new Vector3(0.22f, 0.03f, 0.16f), Mats.Lit("libro" + i, bookColors[i], null, 0.3f));
                bk.localRotation = Quaternion.Euler(0, i * 9 - 9, 0);
            }
            // Naranja (esfera de 8 cm)
            Sphere("Naranja", tablePos + new Vector3(0.2f, 0.79f, -0.2f), 0.08f, Mats.Lit("naranja", new Color(0.95f, 0.5f, 0.05f), null, 0.5f));
            // Silla al otro lado de la mesa
            Chair(new Vector3(0, 0, 1.55f), 180, mWood);

            // ---- escultura sobre pedestal (para rodearla en 6DoF) ----
            var ped = Box("Pedestal", new Vector3(1.6f, 0.5f, 2.0f), new Vector3(0.4f, 1.0f, 0.4f), mTrim);
            Sculpture = new GameObject("Escultura").transform; Sculpture.SetParent(m_Root, false);
            Sculpture.localPosition = new Vector3(1.6f, 1.0f, 2.0f);
            var mGold = Mats.Lit("oro", new Color(0.9f, 0.7f, 0.3f), null, 0.8f, 1f);
            var mBlue = Mats.Lit("azulEsc", new Color(0.2f, 0.4f, 0.8f), null, 0.6f);
            for (int i = 0; i < 5; i++)
            {
                var c = Box("Bloque", Vector3.zero, new Vector3(0.18f - i * 0.025f, 0.08f, 0.18f - i * 0.025f), i % 2 == 0 ? mGold : mBlue, Sculpture);
                c.localPosition = new Vector3(0, 0.04f + i * 0.08f, 0); c.localRotation = Quaternion.Euler(0, i * 18, 0);
            }
            var top = Sphere("Remate", Vector3.zero, 0.09f, mGold, Sculpture); top.localPosition = new Vector3(0, 0.46f, 0);

            // ---- sofá junto a la pared trasera ----
            var fabric = Mats.Lit("tela", Color.white, Tex.Fabric(new Color(0.35f, 0.38f, 0.42f), new Color(0.25f, 0.27f, 0.3f), "Tela"), 0.05f, 0, 4f);
            Box("Sofa_Base", new Vector3(0, 0.22f, -3.45f), new Vector3(2.2f, 0.44f, 0.9f), fabric);
            Box("Sofa_Respaldo", new Vector3(0, 0.62f, -3.83f), new Vector3(2.2f, 0.5f, 0.2f), fabric);
            Box("Sofa_BrazoI", new Vector3(-1.05f, 0.55f, -3.45f), new Vector3(0.18f, 0.3f, 0.9f), fabric);
            Box("Sofa_BrazoD", new Vector3(1.05f, 0.55f, -3.45f), new Vector3(0.18f, 0.3f, 0.9f), fabric);
            Box("Cojin1", new Vector3(-0.5f, 0.52f, -3.4f), new Vector3(0.9f, 0.15f, 0.7f), fabric);
            Box("Cojin2", new Vector3(0.5f, 0.52f, -3.4f), new Vector3(0.9f, 0.15f, 0.7f), fabric);
            // Lámpara de pie
            Cylinder("Lampara_Pie", new Vector3(-1.6f, 0, -3.5f), 0.015f, 1.5f, Mats.Lit("negro", new Color(0.08f, 0.08f, 0.08f), null, 0.5f));
            Cylinder("Lampara_Base", new Vector3(-1.6f, 0, -3.5f), 0.15f, 0.02f, Mats.Lit("negro", Color.black));
            var shade = Cylinder("Lampara_Pantalla", new Vector3(-1.6f, 1.45f, -3.5f), 0.22f, 0.25f, Mats.Emissive("pantallaLamp", new Color(1f, 0.95f, 0.85f), new Color(1.2f, 0.9f, 0.6f)), 0.14f);
            PointLight("LuzLampara", new Vector3(-1.6f, 1.5f, -3.5f), new Color(1f, 0.82f, 0.6f), 1.2f, 4.5f);

            // ---- estantería con libros en la pared derecha (fondo) ----
            Vector3 shelf = new Vector3(W / 2 - 0.2f, 0, -2.2f);
            Box("Estanteria_Lat1", shelf + new Vector3(0, 1.0f, -0.6f), new Vector3(0.35f, 2.0f, 0.03f), mDarkWood);
            Box("Estanteria_Lat2", shelf + new Vector3(0, 1.0f, 0.6f), new Vector3(0.35f, 2.0f, 0.03f), mDarkWood);
            var rnd = new System.Random(3);
            for (int s = 0; s < 5; s++)
            {
                float y = 0.05f + s * 0.45f;
                Box("Estante", shelf + new Vector3(0, y, 0), new Vector3(0.35f, 0.025f, 1.2f), mDarkWood);
                if (s == 4) break;
                float z = -0.56f;
                while (z < 0.5f)
                {
                    float th = 0.025f + (float)rnd.NextDouble() * 0.03f, hh = 0.22f + (float)rnd.NextDouble() * 0.12f;
                    var col = Color.HSVToRGB((float)rnd.NextDouble(), 0.4f + (float)rnd.NextDouble() * 0.4f, 0.3f + (float)rnd.NextDouble() * 0.4f);
                    Box("Libro", shelf + new Vector3(0.02f, y + 0.0125f + hh / 2, z + th / 2), new Vector3(0.22f, hh, th), Mats.Lit("lib" + (int)(z * 100) + s, col, null, 0.25f));
                    z += th + 0.004f;
                }
            }

            // ---- planta en maceta ----
            Cylinder("Maceta", new Vector3(-2.4f, 0, 3.4f), 0.2f, 0.4f, Mats.Lit("barro", new Color(0.6f, 0.3f, 0.18f), null, 0.2f), 0.24f);
            var leaf = Mats.Lit("hoja", new Color(0.18f, 0.45f, 0.15f), null, 0.4f);
            for (int i = 0; i < 7; i++)
            {
                var l = Sphere("Hoja", new Vector3(-2.4f + Mathf.Cos(i) * 0.15f, 0.65f + (i % 3) * 0.18f, 3.4f + Mathf.Sin(i) * 0.15f), 0.28f, leaf);
                l.localScale = new Vector3(0.28f, 0.42f, 0.2f); l.localRotation = Quaternion.Euler(i * 20, i * 50, 0);
            }

            // ---- cuadro en la pared derecha y reloj (con la hora real del teléfono) ----
            Box("Cuadro", new Vector3(W / 2 - 0.02f, 1.55f, 1.4f), new Vector3(0.03f, 0.7f, 1.0f), Mats.Lit("cuadroGrande", Color.white, Tex.Painting(), 0.15f))
                .localRotation = Quaternion.identity;
            BuildClock(new Vector3(-W / 2 + 0.02f, 2.05f, -1.5f));

            // ---- prueba de visión estéreo (estereograma de puntos aleatorios) en un atril a la derecha ----
            BuildStereogram(new Vector3(1.9f, 1.35f, 0.3f));

            // ---- marcas de distancia en el suelo desde el punto de inicio ----
            for (int m = 1; m <= 3; m++)
            {
                var label = UI3D.Text(m_Root, m + " m", new Vector3(-0.9f, 0.012f, m), 0.08f, new Color(0.1f, 0.1f, 0.1f, 0.85f));
                label.transform.localRotation = Quaternion.Euler(90, 0, 0);
            }

            // ---- lámpara de techo ----
            Cylinder("Lampara_Techo", new Vector3(0, H - 0.25f, 0.5f), 0.25f, 0.2f, Mats.Emissive("lampTecho", new Color(1, 0.97f, 0.9f), new Color(1.4f, 1.2f, 0.9f)), 0.08f);
            Cylinder("Cable", new Vector3(0, H - 0.05f, 0.5f), 0.005f, 0.05f, Mats.Lit("negro", Color.black));
            PointLight("LuzTecho", new Vector3(0, H - 0.35f, 0.5f), new Color(1f, 0.92f, 0.8f), 1.3f, 7f);

            BuildStudy(mFloor, mWall, mWallAccent, mCeil, mTrim, mWood, mDarkWood);
            BuildCompass();
            BuildOutdoors();
            BuildLighting();
            gameObject.AddComponent<AmbientAudio>().Build(new Vector3(-W / 2 + 0.05f, 2.05f, -1.5f), new Vector3(1.4f, 2.2f, 9f), new Vector3(-8.5f, 1.5f, 1.5f));
            Debug.Log("[MRP] Mundo PRESENCE LAB construido");
        }

        /// <summary>Segundo cuarto: estudio al fondo del pasillo (x ∈ [-9.1, -5.5], z ∈ [2.2, 6.0]).</summary>
        void BuildStudy(Material mFloor, Material mWall, Material mAccent, Material mCeil, Material mTrim, Material mWood, Material mDark)
        {
            const float x0 = -9.1f, x1 = -5.5f, z0 = 2.2f, z1 = 6.0f, h = 2.6f, t = 0.12f;
            float cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, w = x1 - x0, d = z1 - z0;
            Box("Estudio_Suelo", new Vector3(cx, -0.05f, cz), new Vector3(w, 0.1f, d), mFloor);
            Box("Estudio_Techo", new Vector3(cx, h + 0.05f, cz), new Vector3(w, 0.1f, d), mCeil);
            Box("Estudio_ParedOeste", new Vector3(x0 - t / 2, h / 2, cz), new Vector3(t, h, d + 0.1f), mWall);
            Box("Estudio_ParedEste", new Vector3(x1 + t / 2, h / 2, cz), new Vector3(t, h, d + 0.1f), mWall);
            Box("Estudio_FranjaSur", new Vector3(cx, 2.5f, 2.15f), new Vector3(w, 0.2f, 0.1f), mWall); // sobre la pared del pasillo (2.4 → 2.6 m)
            // Pared norte con ventana de 1.2 × 1.3 m (alféizar a 0.9 m) centrada en x = -7.3
            float zN = z1 + t / 2, wx = -7.3f;
            Box("Estudio_Norte_Baja", new Vector3(cx, 0.45f, zN), new Vector3(w + 2 * t, 0.9f, t), mAccent);
            Box("Estudio_Norte_Alta", new Vector3(cx, (2.2f + h) / 2, zN), new Vector3(w + 2 * t, h - 2.2f, t), mAccent);
            Box("Estudio_Norte_Izq", new Vector3((x0 - t + wx - 0.6f) / 2, 1.55f, zN), new Vector3(wx - 0.6f - (x0 - t), 1.3f, t), mAccent);
            Box("Estudio_Norte_Der", new Vector3((wx + 0.6f + x1 + t) / 2, 1.55f, zN), new Vector3(x1 + t - (wx + 0.6f), 1.3f, t), mAccent);
            WindowFrame(new Vector3(wx, 1.55f, zN), mTrim);
            // Marco de la puerta (lado estudio)
            Box("Estudio_MarcoA", new Vector3(-8.32f, 1.05f, 2.22f), new Vector3(0.06f, 2.1f, 0.04f), mTrim);
            Box("Estudio_MarcoB", new Vector3(-7.38f, 1.05f, 2.22f), new Vector3(0.06f, 2.1f, 0.04f), mTrim);
            Box("Estudio_MarcoArriba", new Vector3(-7.85f, 2.13f, 2.22f), new Vector3(1.0f, 0.06f, 0.04f), mTrim);

            // Escritorio bajo la ventana con monitor, teclado y lámpara
            Vector3 desk = new Vector3(-7.3f, 0, 5.55f);
            Box("Escritorio", desk + new Vector3(0, 0.74f, 0), new Vector3(1.4f, 0.04f, 0.65f), mWood);
            foreach (var sx in new[] { -0.65f, 0.65f })
                Box("Escritorio_Lateral", desk + new Vector3(sx, 0.36f, 0), new Vector3(0.04f, 0.72f, 0.6f), mWood);
            var black = Mats.Lit("plasticoNegro", new Color(0.06f, 0.06f, 0.07f), null, 0.6f);
            Box("Monitor_Pie", desk + new Vector3(0, 0.83f, 0.12f), new Vector3(0.06f, 0.14f, 0.06f), black);
            Box("Monitor", desk + new Vector3(0, 1.08f, 0.12f), new Vector3(0.62f, 0.37f, 0.03f), black);
            Box("Monitor_Pantalla", desk + new Vector3(0, 1.08f, 0.104f), new Vector3(0.58f, 0.33f, 0.002f),
                Mats.Emissive("pantallaMonitor", new Color(0.1f, 0.2f, 0.35f), new Color(0.25f, 0.5f, 0.9f)));
            Box("Teclado", desk + new Vector3(0, 0.77f, -0.12f), new Vector3(0.44f, 0.02f, 0.14f), black);
            Cylinder("Lampara_Escritorio", desk + new Vector3(0.5f, 0.76f, 0.15f), 0.008f, 0.4f, black);
            Cylinder("Lampara_Escritorio_Pantalla", desk + new Vector3(0.5f, 1.12f, 0.15f), 0.09f, 0.1f,
                Mats.Emissive("pantallaLamp", new Color(1f, 0.95f, 0.85f), new Color(1.2f, 0.9f, 0.6f)), 0.04f);
            PointLight("LuzEscritorio", desk + new Vector3(0.5f, 1.05f, 0.1f), new Color(1f, 0.85f, 0.65f), 0.8f, 2.5f);
            Chair(desk + new Vector3(0, 0, -0.6f), 0, mDark);
            // Butaca, estantería baja, alfombra y planta
            var fabric = Mats.Lit("telaVerde", Color.white, Tex.Fabric(new Color(0.3f, 0.42f, 0.36f), new Color(0.22f, 0.32f, 0.27f), "TelaVerde"), 0.05f, 0, 3f);
            Box("Butaca_Base", new Vector3(-8.55f, 0.22f, 3.2f), new Vector3(0.8f, 0.44f, 0.8f), fabric);
            Box("Butaca_Respaldo", new Vector3(-8.88f, 0.65f, 3.2f), new Vector3(0.16f, 0.6f, 0.8f), fabric);
            Box("Estanteria_Baja", new Vector3(-5.75f, 0.45f, 3.6f), new Vector3(0.35f, 0.9f, 1.4f), mDark);
            for (int i = 0; i < 6; i++)
                Box("Libro", new Vector3(-5.8f, 0.92f + 0.11f, 3.1f + i * 0.08f), new Vector3(0.22f, 0.22f + (i % 3) * 0.03f, 0.05f),
                    Mats.Lit("libE" + i, Color.HSVToRGB(i / 6f, 0.5f, 0.55f), null, 0.25f));
            Box("Alfombra_Estudio", new Vector3(-7.4f, 0.005f, 4.0f), new Vector3(1.8f, 0.01f, 1.4f), Mats.Lit("alfombra", Color.white, Tex.Rug(), 0.05f));
            Cylinder("Maceta_Estudio", new Vector3(-8.75f, 0, 5.65f), 0.16f, 0.35f, Mats.Lit("barro", new Color(0.6f, 0.3f, 0.18f), null, 0.2f), 0.2f);
            var leaf = Mats.Lit("hoja", new Color(0.18f, 0.45f, 0.15f), null, 0.4f);
            for (int i = 0; i < 5; i++)
            {
                var l = Sphere("Hoja", new Vector3(-8.75f + Mathf.Cos(i * 1.3f) * 0.12f, 0.55f + (i % 3) * 0.15f, 5.65f + Mathf.Sin(i * 1.3f) * 0.12f), 0.24f, leaf);
                l.localScale = new Vector3(0.24f, 0.36f, 0.18f); l.localRotation = Quaternion.Euler(i * 25, i * 60, 0);
            }
            Box("Cuadro_Estudio", new Vector3(-5.52f, 1.6f, 4.9f), new Vector3(0.03f, 0.5f, 0.7f), Mats.Lit("cuadro", Color.white, Tex.Painting(), 0.2f));
            Cylinder("Lampara_Techo_Estudio", new Vector3(cx, h - 0.2f, cz), 0.2f, 0.16f, Mats.Emissive("lampTecho", new Color(1, 0.97f, 0.9f), new Color(1.4f, 1.2f, 0.9f)), 0.07f);
            PointLight("LuzTechoEstudio", new Vector3(cx, h - 0.3f, cz), new Color(1f, 0.92f, 0.8f), 1.1f, 5.5f);
        }

        /// <summary>
        /// Rosa de orientación en el suelo alrededor del punto de inicio (radio 0.45 m): 12 marcas y N/E/S/O.
        /// Sirve para comprobar en el visor que el mundo se queda quieto al girar la cabeza.
        /// </summary>
        void BuildCompass()
        {
            var mark = Mats.Lit("rosaMarca", new Color(0.12f, 0.12f, 0.14f), null, 0.3f);
            var north = Mats.Lit("rosaNorte", new Color(0.85f, 0.15f, 0.12f), null, 0.3f);
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30f;
                var m = Box("Rosa_Marca", Vector3.zero, new Vector3(0.015f, 0.004f, i % 3 == 0 ? 0.12f : 0.06f), i == 0 ? north : mark);
                Vector3 dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                m.localPosition = dir * 0.45f + new Vector3(0, 0.012f, 0);
                m.localRotation = Quaternion.Euler(0, a, 0);
            }
            string[] names = { "N", "E", "S", "O" };
            for (int i = 0; i < 4; i++)
            {
                Vector3 dir = Quaternion.Euler(0, i * 90f, 0) * Vector3.forward;
                var t = UI3D.Text(m_Root, names[i], dir * 0.62f + new Vector3(0, 0.013f, 0), 0.09f, i == 0 ? new Color(0.85f, 0.15f, 0.12f) : new Color(0.12f, 0.12f, 0.14f));
                t.transform.localRotation = Quaternion.Euler(90, i * 90f, 0);
            }
        }

        void WindowFrame(Vector3 c, Material trim)
        {
            float w = 1.2f, h = 1.3f, f = 0.06f;
            Box("Marco_Arriba", c + new Vector3(0, h / 2 - f / 2, 0), new Vector3(w, f, T + 0.04f), trim);
            Box("Marco_Abajo", c + new Vector3(0, -h / 2 + f / 2, 0), new Vector3(w, f, T + 0.04f), trim);
            Box("Marco_Izq", c + new Vector3(-w / 2 + f / 2, 0, 0), new Vector3(f, h, T + 0.04f), trim);
            Box("Marco_Der", c + new Vector3(w / 2 - f / 2, 0, 0), new Vector3(f, h, T + 0.04f), trim);
            Box("Parteluz_V", c, new Vector3(0.035f, h, 0.04f), trim);
            Box("Parteluz_H", c + new Vector3(0, 0.15f, 0), new Vector3(w, 0.035f, 0.04f), trim);
            Box("Alfeizar", c + new Vector3(0, -h / 2 - 0.02f, -0.1f), new Vector3(w + 0.1f, 0.04f, 0.25f), trim);
        }

        void Chair(Vector3 p, float yaw, Material m)
        {
            var root = new GameObject("Silla").transform; root.SetParent(m_Root, false);
            root.localPosition = p; root.localRotation = Quaternion.Euler(0, yaw, 0);
            Box("Asiento", new Vector3(0, 0.45f, 0), new Vector3(0.45f, 0.04f, 0.45f), m, root);
            Box("Respaldo", new Vector3(0, 0.75f, 0.21f), new Vector3(0.45f, 0.5f, 0.03f), m, root);
            foreach (var sx in new[] { -0.2f, 0.2f })
                foreach (var sz in new[] { -0.2f, 0.2f })
                    Box("Pata", new Vector3(sx, 0.22f, sz), new Vector3(0.035f, 0.44f, 0.035f), m, root);
        }

        void BuildClock(Vector3 p)
        {
            var clock = new GameObject("Reloj").transform; clock.SetParent(m_Root, false);
            clock.localPosition = p;
            clock.localRotation = Quaternion.Euler(0, -90, 0); // la cara (-Z local) mira a +X, hacia la habitación
            var face = UI3D.Quad(clock, Vector3.zero, new Vector2(0.34f, 0.34f), Mats.Lit("esfera", Color.white, Tex.ClockFace(), 0.6f), "Esfera");
            face.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
            face.GetComponent<MeshRenderer>().receiveShadows = true;
            var handMat = Mats.Lit("aguja", new Color(0.05f, 0.05f, 0.05f), null, 0.5f);
            m_ClockHour = Hand(clock, 0.09f, 0.012f, -0.004f, handMat);
            m_ClockMin = Hand(clock, 0.13f, 0.008f, -0.006f, handMat);
            m_ClockSec = Hand(clock, 0.14f, 0.003f, -0.008f, Mats.Lit("agujaRoja", new Color(0.8f, 0.1f, 0.1f), null, 0.5f));
        }

        Transform Hand(Transform clock, float len, float width, float z, Material m)
        {
            var pivot = new GameObject("Aguja").transform; pivot.SetParent(clock, false);
            pivot.localPosition = new Vector3(0, 0, z);
            Box("Barra", new Vector3(0, len / 2 - 0.015f, 0), new Vector3(width, len, 0.003f), m, pivot);
            return pivot;
        }

        void BuildStereogram(Vector3 p)
        {
            // Atril con un estereograma de puntos aleatorios. Fondo y cuadrado usan los MISMOS puntos,
            // escalados para que su tamaño angular coincida desde el punto de inicio: con un solo ojo el
            // cuadrado casi desaparece; con los dos ojos (estéreo correcto) se ve flotar 0.5 m delante.
            // A ~2.1 m, 0.5 m de diferencia dan ≈0.5° de disparidad (≈6 px físicos en un visor típico).
            var root = new GameObject("Estereograma").transform; root.SetParent(m_Root, false);
            root.localPosition = p;
            Vector3 start = new Vector3(0, 1.6f, 0);
            UI3D.FaceTowards(root, start);
            var dots = Tex.RandomDots(1234);
            UI3D.Quad(root, Vector3.zero, new Vector2(1.0f, 1.0f), Mats.Unlit("rdsFondo", Color.white, dots), "Fondo");
            float dist = Vector3.Distance(start, p);
            const float depth = 0.5f;
            float k = (dist - depth) / dist;
            var mat = new Material(Mats.Unlit("rdsFondo", Color.white, dots)) { name = "rdsCuadrado" };
            mat.SetTextureScale("_BaseMap", new Vector2(0.35f, 0.35f));
            mat.SetTextureOffset("_BaseMap", new Vector2(0.325f, 0.325f));
            UI3D.Quad(root, new Vector3(0, 0, -depth), new Vector2(0.35f * k, 0.35f * k), mat, "Cuadrado");
            UI3D.Text(root, "Prueba estéreo: ¿ves un cuadrado flotando?", new Vector3(0, -0.6f, -0.005f), 0.045f, new Color(0.15f, 0.15f, 0.15f));
            var legMat = Mats.Lit("maderaOscura", Color.white);
            foreach (var sx in new[] { -0.45f, 0.45f })
            {
                var leg = Box("Atril_Pata", Vector3.zero, new Vector3(0.04f, p.y + 0.5f, 0.04f), legMat, root);
                leg.localPosition = new Vector3(sx, -(p.y + 0.5f) / 2 + 0.5f, 0.03f);
            }
            Box("Atril_Marco", Vector3.zero, new Vector3(1.06f, 1.06f, 0.02f), legMat, root).localPosition = new Vector3(0, 0, 0.015f);
        }

        void BuildOutdoors()
        {
            var grass = Mats.Lit("hierba", Color.white, Tex.Grass(), 0.1f, 0, 0.25f);
            Box("Terreno", new Vector3(0, -0.15f, 0), new Vector3(800, 0.1f, 800), grass);
            var trunk = Mats.Lit("tronco", new Color(0.35f, 0.25f, 0.18f), null, 0.15f);
            var leaves = Mats.Lit("copa", new Color(0.16f, 0.36f, 0.14f), null, 0.2f);
            var rnd = new System.Random(11);
            for (int i = 0; i < 26; i++)
            {
                float ang = (float)(rnd.NextDouble() * 2.4 - 1.2);
                float dist = 9 + (float)rnd.NextDouble() * 45;
                Vector3 b = new Vector3(Mathf.Sin(ang) * dist, -0.1f, 4 + Mathf.Cos(ang) * dist);
                float hgt = 3 + (float)rnd.NextDouble() * 5;
                Cylinder("Tronco", b, 0.15f + hgt * 0.015f, hgt * 0.5f, trunk);
                var crown = Sphere("Copa", b + new Vector3(0, hgt * 0.7f, 0), hgt * 0.55f, leaves);
                crown.localScale = new Vector3(hgt * 0.5f, hgt * 0.65f, hgt * 0.5f);
            }
            var hill = Mats.Lit("colina", new Color(0.3f, 0.45f, 0.25f), null, 0.05f);
            var far = Mats.Lit("montaña", new Color(0.45f, 0.55f, 0.68f), null, 0.0f);
            for (int i = 0; i < 6; i++)
            {
                var h = Sphere("Colina", new Vector3(-150 + i * 60, -18, 120 + (i % 2) * 40), 1, hill);
                h.localScale = new Vector3(90, 40 + (i % 3) * 10, 60);
            }
            for (int i = 0; i < 5; i++)
            {
                var m = Sphere("Montaña", new Vector3(-300 + i * 150, -60, 420), 1, far);
                m.localScale = new Vector3(260, 200 + (i % 2) * 80, 120);
            }
        }

        void BuildLighting()
        {
            var sky = Resources.Load<Material>("MRP/Sky");
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.46f, 0.52f);
            RenderSettings.ambientEquatorColor = new Color(0.34f, 0.32f, 0.3f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.16f, 0.14f);
            RenderSettings.fog = false;

            var go = new GameObject("Sol");
            go.transform.SetParent(m_Root, false);
            go.transform.rotation = Quaternion.Euler(30, 160, 0); // entra por las ventanas (+Z) hacia el suelo
            Sun = go.AddComponent<Light>();
            Sun.type = LightType.Directional;
            Sun.color = new Color(1f, 0.93f, 0.8f);
            Sun.intensity = 1.8f;
            Sun.shadowStrength = 0.9f;
            RenderSettings.sun = Sun;
            SetShadows(Settings.Shadows);

            var urp = GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp != null) urp.shadowDistance = 12f; // solo la habitación: sombras más nítidas
        }

        public void SetShadows(bool on)
        {
            if (Sun != null) Sun.shadows = on ? LightShadows.Soft : LightShadows.None;
        }

        void Update()
        {
            if (m_ClockSec == null) return;
            var now = System.DateTime.Now;
            float s = now.Second + now.Millisecond / 1000f, m = now.Minute + s / 60f, h = (now.Hour % 12) + m / 60f;
            // Visto de frente (mirando hacia +Z local) un ángulo positivo sobre Z gira en sentido antihorario
            // en Unity, así que se usa negativo para que las agujas vayan como en un reloj real.
            m_ClockSec.localRotation = Quaternion.Euler(0, 0, -s * 6f);
            m_ClockMin.localRotation = Quaternion.Euler(0, 0, -m * 6f);
            m_ClockHour.localRotation = Quaternion.Euler(0, 0, -h * 30f);
        }

        // ---------- ayudantes ----------
        Transform Box(string name, Vector3 pos, Vector3 size, Material m, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : m_Root, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = MeshGen.Box(size);
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m;
            go.isStatic = parent == null;
            // Colisión real: al caminar en el sitio no se atraviesan paredes ni muebles.
            go.AddComponent<BoxCollider>().size = size;
            return go.transform;
        }

        Transform Sphere(string name, Vector3 pos, float diameter, Material m, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent != null ? parent : m_Root, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * diameter;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go.transform;
        }

        Transform Cylinder(string name, Vector3 basePos, float radius, float height, Material m, float topRadius = -1)
        {
            var go = new GameObject(name);
            go.transform.SetParent(m_Root, false);
            go.transform.localPosition = basePos;
            go.AddComponent<MeshFilter>().sharedMesh = MeshGen.Cylinder(radius, height, 32, topRadius);
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return go.transform;
        }

        void Emissive(string name, Vector3 pos, Vector3 size) => Box(name, pos, size, Mats.Emissive("plafon", Color.white, new Color(1.3f, 1.15f, 0.9f)));

        void PointLight(string name, Vector3 pos, Color c, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(m_Root, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range;
            l.shadows = LightShadows.None;
        }
    }
}
