using System;
using UnityEngine;

namespace SantaHeist
{
    /// Proceduralne efekty dźwiękowe (bez plików audio). Do podmiany na prawdziwe klipy później.
    public static class Sfx
    {
        const int Rate = 44100;
        static AudioClip creak, squeak, crash, siren, pickup, alert, huh, caught, win, drop;
        static AudioSource ui;
        static readonly System.Random Rng = new System.Random(7);

        public static AudioClip Creak => creak ? creak : creak = Make("Creak", 0.35f, t =>
        {
            float f = Mathf.Lerp(190f, 110f, t / 0.35f);
            float saw = 2f * ((t * f) % 1f) - 1f;
            float trem = 0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * 28f);
            return saw * trem * Env(t, 0.02f, 0.35f) * 0.5f;
        });

        public static AudioClip Squeak => squeak ? squeak : squeak = Make("Squeak", 0.28f, t =>
        {
            float f = t < 0.1f ? Mathf.Lerp(1300f, 2300f, t / 0.1f) : Mathf.Lerp(2300f, 1200f, (t - 0.1f) / 0.18f);
            return Mathf.Sin(2f * Mathf.PI * f * t) * Env(t, 0.01f, 0.28f) * 0.5f;
        });

        public static AudioClip Crash => crash ? crash : crash = Make("Crash", 0.7f, t =>
        {
            float noise = (float)(Rng.NextDouble() * 2 - 1);
            float ring = Mathf.Sin(2f * Mathf.PI * 3100f * t) * 0.3f + Mathf.Sin(2f * Mathf.PI * 4700f * t) * 0.2f;
            return (noise * 0.7f + ring) * Mathf.Exp(-t * 7f) * 0.8f;
        });

        public static AudioClip Siren => siren ? siren : siren = Make("Siren", 1.6f, t =>
        {
            float f = ((int)(t / 0.2f) % 2 == 0) ? 760f : 980f;
            float sq = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t));
            return sq * 0.18f * Env(t, 0.02f, 1.6f);
        });

        public static AudioClip Pickup => pickup ? pickup : pickup = Make("Pickup", 0.18f, t =>
            Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(600f, 1250f, t / 0.18f) * t) * Env(t, 0.005f, 0.18f) * 0.45f);

        public static AudioClip Alert => alert ? alert : alert = Make("Alert", 0.3f, t =>
        {
            bool on = t < 0.09f || (t > 0.14f && t < 0.24f);
            return on ? Mathf.Sin(2f * Mathf.PI * 920f * t) * 0.45f : 0f;
        });

        public static AudioClip Huh => huh ? huh : huh = Make("Huh", 0.35f, t =>
            Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(280f, 460f, t / 0.35f) * t) * Env(t, 0.03f, 0.35f) * 0.4f);

        public static AudioClip Caught => caught ? caught : caught = Make("Caught", 0.9f, t =>
        {
            float f = Mathf.Lerp(420f, 90f, t / 0.9f);
            return Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * 0.2f * Env(t, 0.01f, 0.9f);
        });

        public static AudioClip Win => win ? win : win = Make("Win", 0.6f, t =>
        {
            float[] notes = { 523f, 659f, 784f, 1046f };
            int i = Mathf.Min(3, (int)(t / 0.15f));
            float lt = t - i * 0.15f;
            return Mathf.Sin(2f * Mathf.PI * notes[i] * t) * Mathf.Exp(-lt * 8f) * 0.4f;
        });

        public static AudioClip Drop => drop ? drop : drop = Make("Drop", 0.7f, t =>
            (Mathf.Sin(2f * Mathf.PI * 880f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1320f * t)) * Mathf.Exp(-t * 5f) * 0.3f);

        public static void Play(AudioClip clip, Vector3 position, float volume = 1f)
        {
            if (clip) AudioSource.PlayClipAtPoint(clip, position, volume);
        }

        public static void PlayUI(AudioClip clip, float volume = 1f)
        {
            if (!clip) return;
            if (!ui)
            {
                var go = new GameObject("SfxUI");
                ui = go.AddComponent<AudioSource>();
                ui.spatialBlend = 0f;
            }
            ui.PlayOneShot(clip, volume);
        }

        static float Env(float t, float attack, float length)
        {
            float a = Mathf.Clamp01(t / attack);
            float r = Mathf.Clamp01((length - t) / (length * 0.4f));
            return a * r;
        }

        static AudioClip Make(string name, float length, Func<float, float> wave)
        {
            int n = Mathf.CeilToInt(length * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
