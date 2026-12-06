using System;
using UnityEngine;

namespace SantaHeist
{
    /// Proceduralne efekty dźwiękowe spójne stylistycznie z Main Menu (ciepłe harmoniczne dzwoneczki/pozytywka + organiczne dźwięki domu).
    /// Szanuje ustawienie głośności SFX z Main Menu (PlayerPrefs "CC_MenuSfxVol").
    public static class Sfx
    {
        const int Rate = 44100;
        const string PrefSfxVolume = "CC_MenuSfxVol";

        static AudioClip creak, squeak, crash, siren, pickup, alert, huh, caught, win, drop;
        static AudioSource ui;
        static readonly System.Random Rng = new System.Random(7);

        public static float MasterVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfxVolume, 0.8f));

        // ------------------------------------------------------------------ Świąteczne / UI (styl pozytywki z Main Menu)

        /// Ciepły, dwudźwiękowy dzwoneczek pozytywki przy kradzieży przedmiotu.
        public static AudioClip Pickup => pickup ? pickup : pickup = Make("Pickup", 0.34f, t =>
        {
            float s = 0f;
            s += Bell(t, 0.00f, 783.99f, 11f) * 0.42f; // G5
            s += Bell(t, 0.06f, 1174.66f, 9f) * 0.48f; // D6
            return s;
        });

        /// Świąteczny akord arpeggio przy zostawianiu prezentów pod choinką (jak akord startu z Main Menu).
        public static AudioClip Drop => drop ? drop : drop = Make("Drop", 0.85f, t =>
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f }; // C5 E5 G5 C6
            float s = 0f;
            for (int i = 0; i < notes.Length; i++)
                s += Bell(t, i * 0.065f, notes[i], 5.8f) * 0.30f;
            return s;
        });

        /// Radosna fanfara pozytywki po ucieczce kominem.
        public static AudioClip Win => win ? win : win = Make("Win", 1.05f, t =>
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f, 1318.51f }; // C5 E5 G5 C6 E6
            float s = 0f;
            for (int i = 0; i < notes.Length; i++)
                s += Bell(t, i * 0.09f, notes[i], 4.8f) * 0.28f;
            // Ciepły bas C4 pod akordem
            s += Mathf.Sin(2f * Mathf.PI * 261.63f * t) * Mathf.Min(1f, t / 0.02f) * Mathf.Exp(-t * 3.0f) * 0.22f;
            return s;
        });

        /// Dramatyczny, opadający molowy akord dzwonków z niskim uderzeniem przy złapaniu Mikołaja.
        public static AudioClip Caught => caught ? caught : caught = Make("Caught", 1.15f, t =>
        {
            float s = 0f;
            s += Bell(t, 0.00f, 392.00f, 5.5f) * 0.34f; // G4
            s += Bell(t, 0.14f, 349.23f, 5.0f) * 0.34f; // F4
            s += Bell(t, 0.28f, 311.13f, 4.2f) * 0.36f; // Eb4
            s += Bell(t, 0.44f, 261.63f, 2.8f) * 0.42f; // C4
            // Niskie mroczne uderzenie basowe
            float bassF = Mathf.Lerp(130f, 68f, Mathf.Clamp01(t / 0.9f));
            s += Mathf.Sin(2f * Mathf.PI * bassF * t) * Mathf.Min(1f, t / 0.015f) * Mathf.Exp(-t * 2.6f) * 0.40f;
            return s;
        });

        // ------------------------------------------------------------------ Skradanie / Domownicy / Alarmy

        /// Napięty, muzyczny stinger (molowa sekunda na dzwonkach), gdy domownik zauważy Mikołaja.
        public static AudioClip Alert => alert ? alert : alert = Make("Alert", 0.46f, t =>
        {
            float s = 0f;
            s += Bell(t, 0.00f, 622.25f, 10f) * 0.42f; // Eb5
            s += Bell(t, 0.08f, 659.25f, 8.5f) * 0.46f; // E5 (napięty półton)
            s += Mathf.Sin(2f * Mathf.PI * 155.56f * t) * Mathf.Min(1f, t / 0.01f) * Mathf.Exp(-t * 7f) * 0.25f;
            return s;
        });

        /// Delikatne, zaciekawione dwudźwiękowe „hmm?” (ciepła marimba/dzwonek), gdy domownik coś usłyszy.
        public static AudioClip Huh => huh ? huh : huh = Make("Huh", 0.36f, t =>
        {
            float s = 0f;
            s += Bell(t, 0.00f, 349.23f, 14f) * 0.36f; // F4
            s += Bell(t, 0.11f, 440.00f, 11f) * 0.38f; // A4
            return s;
        });

        /// Alarm kamery / lasera – wyraźny, ale miękko wygładzony (bez ostrej piły) z metalicznym podźwiękiem.
        public static AudioClip Siren => siren ? siren : siren = Make("Siren", 1.55f, t =>
        {
            float cycle = (t % 0.36f) / 0.36f;
            float f = cycle < 0.5f ? 784f : 587.33f; // G5 / D5
            float pulse = Mathf.Sin(Mathf.PI * ((t % 0.18f) / 0.18f));
            float tone = Mathf.Sin(2f * Mathf.PI * f * t) * 0.65f +
                         Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.22f +
                         Mathf.Sin(2f * Mathf.PI * f * 0.5f * t) * 0.13f;
            return tone * (0.35f + 0.65f * pulse) * Env(t, 0.02f, 1.55f) * 0.34f;
        });

        // ------------------------------------------------------------------ Rekwizyty w domu (organiczne + harmoniczne)

        /// Skrzypienie drewnianej deski (ciepłe wieloharmoniczne tarcie drewna).
        public static AudioClip Creak => creak ? creak : creak = Make("Creak", 0.42f, t =>
        {
            float u = t / 0.42f;
            float f = Mathf.Lerp(215f, 128f, u) + Mathf.Sin(t * 42f) * 14f;
            float wood = Mathf.Sin(2f * Mathf.PI * f * t) * 0.55f +
                         Mathf.Sin(2f * Mathf.PI * f * 2.02f * t) * 0.28f +
                         Mathf.Sin(2f * Mathf.PI * f * 3.11f * t) * 0.17f;
            float grain = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 26f * t);
            return wood * grain * Env(t, 0.025f, 0.42f) * 0.45f;
        });

        /// Gumowa piszcząca zabawka (miękka, sprężysta z dwoma harmonicznymi).
        public static AudioClip Squeak => squeak ? squeak : squeak = Make("Squeak", 0.30f, t =>
        {
            float f = t < 0.11f
                ? Mathf.Lerp(1150f, 2150f, t / 0.11f)
                : Mathf.Lerp(2150f, 1080f, (t - 0.11f) / 0.19f);
            float tone = Mathf.Sin(2f * Mathf.PI * f * t) * 0.72f +
                         Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.28f;
            return tone * Env(t, 0.012f, 0.30f) * 0.36f;
        });

        /// Rozbicie wazonu (warstwowy trzask + krystaliczne odłamki ceramiki).
        public static AudioClip Crash => crash ? crash : crash = Make("Crash", 0.75f, t =>
        {
            float noise = (float)(Rng.NextDouble() * 2 - 1);
            float shards =
                Bell(t, 0.00f, 2637f, 14f) * 0.28f +
                Bell(t, 0.03f, 3520f, 12f) * 0.22f +
                Bell(t, 0.07f, 4186f, 15f) * 0.18f +
                Bell(t, 0.13f, 2960f, 13f) * 0.16f;
            float impact = noise * Mathf.Exp(-t * 9.5f) * 0.52f;
            return (impact + shards) * 0.85f;
        });

        // ------------------------------------------------------------------ Odtwarzanie

        public static void Play(AudioClip clip, Vector3 position, float volume = 1f)
        {
            float v = volume * MasterVolume;
            if (clip && v > 0.001f) AudioSource.PlayClipAtPoint(clip, position, v);
        }

        public static void PlayUI(AudioClip clip, float volume = 1f)
        {
            float v = volume * MasterVolume;
            if (!clip || v <= 0.001f) return;
            if (!ui)
            {
                var go = new GameObject("SfxUI");
                ui = go.AddComponent<AudioSource>();
                ui.spatialBlend = 0f;
            }
            ui.PlayOneShot(clip, v);
        }

        /// Synteza pojedynczej nuty dzwonka/pozytywki w stylu MainMenuController (3 harmoniczne + miękki atak).
        static float Bell(float t, float delay, float freq, float decay)
        {
            float nt = t - delay;
            if (nt < 0f) return 0f;
            float env = Mathf.Min(1f, nt / 0.006f) * Mathf.Exp(-nt * decay);
            return (Mathf.Sin(2f * Mathf.PI * freq * nt) * 0.72f +
                    Mathf.Sin(2f * Mathf.PI * freq * 2f * nt) * 0.20f +
                    Mathf.Sin(2f * Mathf.PI * freq * 3f * nt) * 0.08f) * env;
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
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate), -0.95f, 0.95f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
