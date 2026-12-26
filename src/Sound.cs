using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BouncyCastle
{
    internal enum Cue { Boing, Pump, Travel, Hiss, Raspberry, Bang, Patch }
    internal static class Sound
    {
        const int Hz = 24000;
        static readonly float[] lengths = { .52f,.24f,.43f,1,.72f,.55f,.26f };
        static readonly AudioClip[] clips = new AudioClip[lengths.Length];
        static readonly AudioSource[] voices = new AudioSource[20];
        static int next;

        // The game's sliders start at 75%, which takes 3 dB off twice (effects, then master). This gives them back.
        const float Boost = 1.99f;

        /// <summary>Louder samples. Peaks above 0.7 are rounded off instead of clipped.</summary>
        static float[] Loud(float[] samples, float boost)
        {
            var louder = new float[samples.Length];
            for (int i = 0; i < louder.Length; i++)
            {
                float x = samples[i] * boost, size = Math.Abs(x);
                louder[i] = size <= .7f ? x : Math.Sign(x) * (.7f + .3f * (float)Math.Tanh((size - .7f) / .3f));
            }
            return louder;
        }

        static AudioClip Clip(Cue cue)
        {
            int id = (int)cue;
            if (clips[id]) return clips[id];
            var samples = new float[(int)(Hz*lengths[id])];
            var noise = new System.Random(140+id);
            double phase = 0, last = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                double t = (double)i/Hz, u = t/lengths[id], rnd = noise.NextDouble()*2-1;
                double f = cue switch
                {
                    Cue.Boing => 330 + 210*Math.Sqrt(u) + 85*Math.Sin(t*82)*Math.Exp(-2.2*u),
                    Cue.Pump => 120-45*u,
                    Cue.Travel => 72+470*Math.Pow(1-u,4),
                    Cue.Raspberry => 72-40*u+9*Math.Sin(67*t),
                    Cue.Bang => 45+125*Math.Exp(-30*u),
                    Cue.Patch => 820-400*u,
                    _ => 0
                };
                phase += 2*Math.PI*f/Hz;
                double tone = Math.Sin(phase), env = Math.Min(1,t*120)*Math.Pow(1-u,1.5);
                double sample = cue switch
                {
                    Cue.Hiss => (rnd-last)*.17,
                    Cue.Patch => (rnd-last)*(.21+.18*tone)*env,
                    Cue.Bang => (rnd*.65+tone*.38)*Math.Exp(-6*u),
                    Cue.Pump => (.42*tone+.09*rnd)*Math.Sin(Math.PI*u),
                    Cue.Raspberry => Math.Tanh(4*tone)*(.43+.12*rnd)*env,
                    Cue.Travel => (.3*rnd+.58*tone)*env,
                    // A bright plucked spring. The overtones open and close with the wobble.
                    _ => (.25*tone + (.09*Math.Sin(2*phase)+.05*Math.Sin(3*phase))*(1+Math.Cos(t*82)))*Math.Min(1,t*300)*Math.Exp(-2.4*u)*(1-u)
                };
                samples[i] = (float)sample;
                last = rnd;
            }
            var clip = AudioClip.Create(cue.ToString(),samples.Length,1,Hz,false);
            clip.SetData(Loud(samples,Boost),0); clip.hideFlags = HideFlags.HideAndDontSave;
            return clips[id] = clip;
        }

        static AudioSource Source(Transform parent)
        {
            var s = Model.Child(parent,"Castle sound").gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = 1; s.dopplerLevel = 0;
            s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 2; s.maxDistance = 18;
            if (AudioManager.instance && AudioManager.instance.SoundMasterGroup) s.outputAudioMixerGroup = AudioManager.instance.SoundMasterGroup; // follows the game's volume settings
            return s;
        }

        internal static AudioSource Loop(Transform parent)
        {
            var s = Source(parent);
            s.clip = Clip(Cue.Hiss); s.loop = true;
            return s;
        }

        internal static void Play(Cue cue, Vector3 pos, float pitch = 1, float gain = 1)
        {
            if (ModConfig.Volume.Value <= 0) return;
            int index = next++ % voices.Length;
            var s = voices[index];
            if (!s) s = voices[index] = Source(null);
            s.transform.position = pos;
            s.volume = gain * ModConfig.Volume.Value; s.pitch = pitch;
            s.clip = Clip(cue); s.Play();
        }

        internal static void Confetti(Vector3 at)
        {
            var root = Model.Child(null,"Confetti",at);
            var shader = Model.Vinyl.shader;
            var colors = new[] { Color.red, Color.yellow, Color.cyan, Color.green, Color.magenta };
            for (int i = 0; i < 45; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.GetComponent<Collider>().enabled = false;
                go.transform.SetParent(root,false);
                go.transform.localScale = new Vector3(.045f,.012f,.083f);
                var mat = new Material(shader) { color = colors[i%colors.Length] };
                go.GetComponent<Renderer>().sharedMaterial = mat;
                var rb = go.AddComponent<Rigidbody>();
                rb.linearVelocity = UnityEngine.Random.insideUnitSphere*3 + Vector3.up*3;
                rb.angularVelocity = UnityEngine.Random.insideUnitSphere*12;
                Object.Destroy(mat,1.2f);
            }
            Object.Destroy(root.gameObject,1.2f);
        }
    }
}
