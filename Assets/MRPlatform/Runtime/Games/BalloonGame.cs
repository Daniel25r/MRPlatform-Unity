// Juego «Globos» (3DoF): aparecen globos a tu alrededor; se revientan mirándolos (1.1 s) o tocando la
// pantalla / gatillo del visor mientras los miras. 60 s por partida. Funciona en Modo A (mundo virtual)
// y en Modo A + cámara (globos sobre la imagen de tu habitación).
using System.Collections.Generic;
using UnityEngine;

namespace MRP.Runtime
{
    public class BalloonGame : MonoBehaviour
    {
        public const float RoundSeconds = 60f;
        const int Alive = 4;
        static readonly Color[] Colors =
        {
            new Color(0.95f, 0.2f, 0.25f), new Color(0.2f, 0.6f, 1f), new Color(1f, 0.8f, 0.15f),
            new Color(0.3f, 0.85f, 0.4f), new Color(0.75f, 0.35f, 0.95f)
        };

        public Transform Head;
        public System.Action Closed;

        readonly List<Transform> m_Balloons = new List<Transform>();
        readonly Dictionary<Transform, float> m_Born = new Dictionary<Transform, float>();
        Transform m_Root, m_EndMenu;
        TextMesh m_Hud;
        AudioSource m_Audio;
        AudioClip m_Pop;
        float m_Left, m_Yaw0;
        int m_Score, m_Missed, m_Best;
        bool m_Playing;

        void Start()
        {
            m_Root = new GameObject("Juego_Globos").transform;
            m_Root.SetParent(transform, false);
            // Luz propia: en Modo A + cámara el mundo virtual (y su sol) está apagado.
            var lg = new GameObject("LuzJuego"); lg.transform.SetParent(m_Root, false);
            lg.transform.rotation = Quaternion.Euler(40, -30, 0);
            var light = lg.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 0.6f; light.shadows = LightShadows.None;
            m_Hud = UI3D.Text(Head, "", new Vector3(0, 0.28f, 1.4f), 0.05f, new Color(1f, 1f, 0.85f));
            m_Audio = gameObject.AddComponent<AudioSource>();
            m_Audio.spatialBlend = 0f;
            m_Pop = MakePopClip();
            m_Best = PlayerPrefs.GetInt("mrp_globos_record", 0);
            NewRound();
        }

        void NewRound()
        {
            ClearBalloons();
            if (m_EndMenu != null) Destroy(m_EndMenu.gameObject);
            Vector3 f = Head.forward; f.y = 0;
            m_Yaw0 = f.sqrMagnitude > 1e-4f ? Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg : 0;
            m_Score = 0; m_Missed = 0; m_Left = RoundSeconds; m_Playing = true;
            Debug.Log("[MRP] Juego Globos: nueva partida");
        }

        void Update()
        {
            if (Head == null) return;
            if (!m_Playing) { m_Hud.text = ""; return; }
            m_Left -= Time.deltaTime;
            if (m_Left <= 0) { EndRound(); return; }

            for (int i = m_Balloons.Count - 1; i >= 0; i--)
            {
                var b = m_Balloons[i];
                if (b == null) { m_Balloons.RemoveAt(i); continue; }
                b.position += Vector3.up * (0.18f * Time.deltaTime);
                b.localRotation = Quaternion.Euler(0, 0, Mathf.Sin((Time.time + i) * 2f) * 6f);
                if (Time.time - m_Born[b] > 9f) { m_Missed++; m_Born.Remove(b); Destroy(b.gameObject); m_Balloons.RemoveAt(i); }
            }
            while (m_Balloons.Count < Alive) Spawn();
            m_Hud.text = $"Globos: {m_Score}    Tiempo: {Mathf.CeilToInt(m_Left)} s";
        }

        void Spawn()
        {
            float yaw = m_Yaw0 + Random.Range(-75f, 75f);
            float pitch = Random.Range(-12f, 28f);
            float dist = Random.Range(2.2f, 3.8f);
            Vector3 dir = Quaternion.Euler(-pitch, yaw, 0) * Vector3.forward;
            var go = new GameObject("Globo");
            go.layer = UI3D.GazeLayer;
            go.transform.SetParent(m_Root, false);
            go.transform.position = Head.position + dir * dist;
            var col = go.AddComponent<SphereCollider>(); col.radius = 0.2f;

            var color = Colors[Random.Range(0, Colors.Length)];
            var mat = Mats.Lit("globo" + color, color, null, 0.8f);
            var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(go.transform, false);
            body.transform.localScale = new Vector3(0.32f, 0.4f, 0.32f);
            body.GetComponent<MeshRenderer>().sharedMaterial = mat;
            var knot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(knot.GetComponent<Collider>());
            knot.transform.SetParent(go.transform, false);
            knot.transform.localPosition = new Vector3(0, -0.21f, 0);
            knot.transform.localScale = Vector3.one * 0.05f;
            knot.GetComponent<MeshRenderer>().sharedMaterial = mat;
            var str = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(str.GetComponent<Collider>());
            str.transform.SetParent(go.transform, false);
            str.transform.localPosition = new Vector3(0, -0.45f, 0);
            str.transform.localScale = new Vector3(0.006f, 0.45f, 0.006f);
            str.GetComponent<MeshRenderer>().sharedMaterial = Mats.Unlit("cuerda", new Color(0.9f, 0.9f, 0.9f));

            var gb = go.AddComponent<GazeButton>();
            var t = go.transform;
            gb.OnClick = () => Pop(t);
            m_Balloons.Add(t);
            m_Born[t] = Time.time;
        }

        void Pop(Transform b)
        {
            if (!m_Playing || b == null) return;
            m_Score++;
            m_Audio.PlayOneShot(m_Pop, 0.8f);
            m_Balloons.Remove(b); m_Born.Remove(b);
            Destroy(b.gameObject);
        }

        void EndRound()
        {
            m_Playing = false;
            ClearBalloons();
            bool record = m_Score > m_Best;
            if (record) { m_Best = m_Score; PlayerPrefs.SetInt("mrp_globos_record", m_Best); PlayerPrefs.Save(); }
            Debug.Log($"[MRP] Juego Globos: fin, {m_Score} globos, {m_Missed} escapados, récord {m_Best}");

            m_EndMenu = new GameObject("FinDelJuego").transform;
            m_EndMenu.SetParent(m_Root, false);
            Vector3 f = Head.forward; f.y = 0; if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            m_EndMenu.position = Head.position + f.normalized * 1.3f;
            UI3D.FaceTowards(m_EndMenu, Head.position);
            UI3D.Quad(m_EndMenu, new Vector3(0, 0, 0.002f), new Vector2(0.7f, 0.42f), Mats.Unlit("finFondo", new Color(0.05f, 0.06f, 0.08f)));
            UI3D.Text(m_EndMenu, (record ? "¡NUEVO RÉCORD!\n" : "¡Se acabó el tiempo!\n") + $"Reventaste {m_Score} globos\nRécord: {m_Best}",
                new Vector3(0, 0.08f, -0.001f), 0.045f, Color.white);
            UI3D.Button(m_EndMenu, "Otra vez", new Vector3(-0.17f, -0.14f, -0.004f), new Vector2(0.3f, 0.08f), NewRound);
            UI3D.Button(m_EndMenu, "Terminar", new Vector3(0.17f, -0.14f, -0.004f), new Vector2(0.3f, 0.08f), () => Closed?.Invoke());
        }

        void ClearBalloons()
        {
            foreach (var b in m_Balloons) if (b != null) Destroy(b.gameObject);
            m_Balloons.Clear(); m_Born.Clear();
        }

        static AudioClip MakePopClip()
        {
            const int rate = 44100; int n = rate / 12;
            var data = new float[n];
            var rng = new System.Random(7);
            for (int i = 0; i < n; i++)
            {
                float env = Mathf.Exp(-i / (rate * 0.012f));
                data[i] = ((float)rng.NextDouble() * 2f - 1f) * env * 0.9f;
            }
            var clip = AudioClip.Create("pop", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        void OnDestroy()
        {
            if (m_Hud != null) Destroy(m_Hud.gameObject);
        }
    }
}
