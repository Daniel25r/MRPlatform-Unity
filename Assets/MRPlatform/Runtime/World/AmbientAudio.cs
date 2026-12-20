// Sonido ambiental sintetizado (sin archivos externos):
//  · tono de habitación (ruido marrón suave, no posicional)
//  · tic-tac del reloj de pared (posicional 3D)
//  · pájaros fuera de la ventana (posicional 3D)
//  · zumbido leve de la lámpara del pasillo (posicional 3D)
// Limitación documentada: Unity sin plugin espacializador hace panorámica + atenuación por distancia,
// no HRTF. Se oye mejor con auriculares.
using UnityEngine;

namespace MRP.Runtime
{
    public class AmbientAudio : MonoBehaviour
    {
        const int Rate = 44100;

        public void Build(Vector3 clockPos, Vector3 birdsPos, Vector3 corridorPos)
        {
            AudioSettings.GetConfiguration(); // fuerza la inicialización del audio antes de crear clips
            Source("TonoHabitacion", Vector3.zero, RoomTone(), 0.05f, false);
            Source("Reloj", clockPos, Tick(), 0.35f, true, 0.4f, 12f);
            Source("Pajaros", birdsPos, Birds(), 0.6f, true, 1.5f, 40f);
            Source("ZumbidoPasillo", corridorPos, Hum(), 0.08f, true, 0.5f, 8f);
        }

        void Source(string name, Vector3 pos, AudioClip clip, float vol, bool spatial, float min = 1, float max = 20)
        {
            var go = new GameObject("Audio_" + name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            var a = go.AddComponent<AudioSource>();
            a.clip = clip; a.loop = true; a.volume = vol; a.playOnAwake = false;
            a.spatialBlend = spatial ? 1f : 0f;
            a.rolloffMode = AudioRolloffMode.Logarithmic;
            a.minDistance = min; a.maxDistance = max;
            a.dopplerLevel = 0; a.spread = 0;
            a.Play();
        }

        static AudioClip Make(string name, float[] data)
        {
            var c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        static AudioClip RoomTone()
        {
            int n = Rate * 8; var d = new float[n]; var r = new System.Random(1);
            float b = 0;
            for (int i = 0; i < n; i++)
            {
                b = (b + 0.02f * (float)(r.NextDouble() * 2 - 1)) * 0.998f;
                d[i] = b * 3f;
            }
            // fundido cruzado para que el bucle no haga clic
            int f = Rate / 4;
            for (int i = 0; i < f; i++) { float t = i / (float)f; d[i] = d[i] * t + d[n - f + i] * (1 - t); }
            return Make("tono", d);
        }

        static AudioClip Tick()
        {
            int n = Rate; var d = new float[n]; var r = new System.Random(2);
            void Click(int at, float freq, float amp)
            {
                for (int i = 0; i < Rate / 60 && at + i < n; i++)
                {
                    float t = i / (float)Rate;
                    d[at + i] += amp * Mathf.Exp(-t * 900) * (Mathf.Sin(2 * Mathf.PI * freq * t) * 0.6f + (float)(r.NextDouble() * 2 - 1) * 0.4f);
                }
            }
            Click(0, 3200, 0.9f);
            return Make("tic", d);
        }

        static AudioClip Birds()
        {
            int n = Rate * 9; var d = new float[n]; var r = new System.Random(3);
            int chirps = 7;
            for (int c = 0; c < chirps; c++)
            {
                int start = (int)(r.NextDouble() * (n - Rate));
                float f0 = 2600 + (float)r.NextDouble() * 1800, f1 = f0 + 900 + (float)r.NextDouble() * 1200;
                int notes = 2 + r.Next(4);
                for (int k = 0; k < notes; k++)
                {
                    int len = (int)(Rate * (0.06 + r.NextDouble() * 0.07));
                    int at = start + k * (int)(len * 1.4f);
                    double phase = 0;
                    for (int i = 0; i < len && at + i < n; i++)
                    {
                        float t = i / (float)len;
                        float f = Mathf.Lerp(f0, f1, Mathf.Sin(t * Mathf.PI));
                        phase += 2 * Mathf.PI * f / Rate;
                        d[at + i] += 0.35f * Mathf.Sin(t * Mathf.PI) * (float)System.Math.Sin(phase);
                    }
                }
            }
            return Make("pajaros", d);
        }

        static AudioClip Hum()
        {
            int n = Rate * 2; var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = 0.5f * Mathf.Sin(2 * Mathf.PI * 100 * t) + 0.2f * Mathf.Sin(2 * Mathf.PI * 200 * t);
            }
            return Make("zumbido", d);
        }
    }
}
