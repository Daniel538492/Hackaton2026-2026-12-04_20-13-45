using UnityEngine;

namespace SantaHeist
{
    /// Adaptacyjna muzyka w tle podczas rozgrywki:
    /// - Skradanie po domu: wyraźnie świąteczna, ale tajemnicza i mroczna (D-moll w stylu „Carol of the Bells” / „Tańca Cukrowej Wróżki”:
    ///   celesta/pozytywka, subtelne dzwoneczki sań, skradankowy bas pizzicato — świąteczna, ale nie wesoła jak w Main Menu).
    /// - Pościg / Alarm: bardzo dramatyczna, filmowa ucieczka (168 BPM, potężne kotły/sub-bas, molowe akordy smyczkowo-dęte,
    ///   gorączkowe ostinato dzwonków i napędzająca perkusja).
    /// Szanuje ustawienia muzyki z Main Menu (PlayerPrefs: CC_MenuMusicEnabled, CC_MenuMusicVol).
    public class MusicManager : MonoBehaviour
    {
        public static MusicManager I { get; private set; }

        const string PrefMusicEnabled = "CC_MenuMusicEnabled";
        const string PrefMusicVolume = "CC_MenuMusicVol";

        [Header("Głośność i przejścia")]
        public float baseMusicScale = 0.40f;
        public float chaseFadeInSpeed = 4.5f;
        public float chaseFadeOutSpeed = 0.65f;
        public float masterFadeSpeed = 2.2f;

        AudioSource stealthSrc;
        AudioSource chaseSrc;
        AudioClip stealthClip;
        AudioClip chaseClip;

        float chaseBlend;   // 0 = skradanie, 1 = pościg
        float masterBlend;  // 0 = wyciszone, 1 = aktywne
        float chaseHold;    // krótkie podtrzymanie napięcia po zgubieniu pościgu

        void Awake()
        {
            if (I != null && I != this)
            {
                Destroy(this);
                return;
            }
            I = this;

            stealthClip = BuildStealthChristmasLoop("Music_StealthChristmasMinor");
            chaseClip = BuildDramaticChaseLoop("Music_DramaticChase");

            stealthSrc = CreateSource("Music_Stealth", stealthClip);
            chaseSrc = CreateSource("Music_Chase", chaseClip);

            stealthSrc.Play();
            chaseSrc.Play();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            if (stealthClip) Destroy(stealthClip);
            if (chaseClip) Destroy(chaseClip);
        }

        AudioSource CreateSource(string label, AudioClip clip)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            return src;
        }

        void Update()
        {
            var gm = GameManager.I;
            bool enabledPref = PlayerPrefs.GetInt(PrefMusicEnabled, 1) == 1;
            float volPref = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMusicVolume, 0.6f));
            float dt = Time.unscaledDeltaTime;

            if (!enabledPref || volPref <= 0.001f || gm == null)
            {
                stealthSrc.volume = 0f;
                chaseSrc.volume = 0f;
                return;
            }

            float targetMaster;
            switch (gm.State)
            {
                case GameState.Playing:
                    targetMaster = gm.Paused ? 0.30f : 1.0f;
                    break;
                case GameState.Intro:
                case GameState.Title:
                case GameState.HouseDone:
                    targetMaster = 0.55f;
                    break;
                default: // Cutscene, GameOver, Victory
                    targetMaster = 0f;
                    break;
            }

            bool dangerNow = gm.State == GameState.Playing && !gm.Paused &&
                             (Resident.AnyChasing || gm.AlarmFlash > 0.25f || SecurityCamera.MaxDetection > 0.72f);

            if (dangerNow) chaseHold = 2.0f;
            else chaseHold = Mathf.Max(0f, chaseHold - dt);

            float targetChase = (gm.State == GameState.Playing && (dangerNow || chaseHold > 0f)) ? 1f : 0f;

            masterBlend = Mathf.MoveTowards(masterBlend, targetMaster, masterFadeSpeed * dt);
            float chaseSpeed = targetChase > chaseBlend ? chaseFadeInSpeed : chaseFadeOutSpeed;
            chaseBlend = Mathf.MoveTowards(chaseBlend, targetChase, chaseSpeed * dt);

            float totalVol = volPref * baseMusicScale * masterBlend;
            stealthSrc.volume = totalVol * (1f - chaseBlend * 0.95f);
            chaseSrc.volume = totalVol * chaseBlend * 1.38f;
        }

        // =====================================================================
        // 1. ŚWIĄTECZNA SKRADANKA (D-MOLL, WALC/3-4 W STYLU "CAROL OF THE BELLS" + CUKROWA WRÓŻKA)
        //    Wyraźnie świąteczna (celesta + delikatne janczary), ale tajemnicza i nie wesoła!
        // =====================================================================

        static AudioClip BuildStealthChristmasLoop(string name)
        {
            const int rate = 44100;
            // 48 kroków (8 taktów po 6 ósemek w metrum 6/8 — kołyszący, tajemniczy zimowy puls)
            const float step = 0.24f;
            const int totalSteps = 48; // 11.52 s płynnej pętli
            int samples = Mathf.CeilToInt(totalSteps * step * rate);
            var data = new float[samples];

            // Molowy motyw świąteczny na celescie/pozytywce (klimat Carol of the Bells + Sugar Plum Fairy w D-moll)
            float[] melody =
            {
                // Takt 1–2 (Dm): F5-E5-F5-D5 (klasyczna zimowa figura molowa)
                698.46f, 0f, 659.25f, 698.46f, 587.33f, 0f,
                698.46f, 0f, 659.25f, 698.46f, 587.33f, 0f,
                // Takt 3–4 (Dm -> C/Bb): A5-G5-A5-F5 | G5-F5-E5-D5
                880.00f, 0f, 783.99f, 880.00f, 698.46f, 0f,
                783.99f, 0f, 698.46f, 659.25f, 587.33f, 0f,
                // Takt 5–6 (Gm -> Dm): Bb5-A5-G5-F5 | A5-G5-F5-E5
                932.33f, 0f, 880.00f, 783.99f, 698.46f, 0f,
                880.00f, 0f, 783.99f, 698.46f, 659.25f, 0f,
                // Takt 7–8 (A7 -> Dm): F5-E5-C#5-E5 | D5 (ciche zawieszenie w ciemności)
                698.46f, 0f, 659.25f, 554.37f, 659.25f, 0f,
                587.33f, 0f, 440.00f, 587.33f, 0f, 0f
            };

            // Kontrapunkt / harfa świąteczna (delikatne rozłożone akordy w tle)
            float[] harp =
            {
                293.66f, 349.23f, 440.00f, 293.66f, 349.23f, 440.00f, // Dm
                293.66f, 349.23f, 440.00f, 293.66f, 349.23f, 440.00f, // Dm
                261.63f, 329.63f, 392.00f, 261.63f, 329.63f, 392.00f, // C (ciemny zjazd)
                233.08f, 293.66f, 349.23f, 233.08f, 293.66f, 349.23f, // Bb
                196.00f, 233.08f, 293.66f, 196.00f, 233.08f, 293.66f, // Gm
                293.66f, 349.23f, 440.00f, 293.66f, 349.23f, 440.00f, // Dm
                220.00f, 277.18f, 329.63f, 220.00f, 277.18f, 329.63f, // A7 (napięcie!)
                293.66f, 349.23f, 440.00f, 349.23f, 293.66f, 0f       // Dm
            };

            // Skradankowy bas pizzicato (na 1 i 4 w każdym takcie 6/8)
            float[] barBass = { 73.42f, 73.42f, 65.41f, 58.27f, 98.00f, 73.42f, 55.00f, 73.42f }; // D2 D2 C2 Bb1 G2 D2 A1 D2

            // Cichy, ciepły zimowy pad molowy pod akordami
            for (int bar = 0; bar < 8; bar++)
            {
                AddLoopPad(data, rate, bar * 6 * step, 6 * step, barBass[bar] * 2f, 0.065f);
            }

            var rng = new System.Random(2412);
            for (int i = 0; i < totalSteps; i++)
            {
                float t0 = i * step;
                int bar = i / 6;
                int beatInBar = i % 6;

                // Bas pizzicato skradający się na palcach
                if (beatInBar == 0)
                    AddLoopPluck(data, rate, t0, 0.55f, barBass[bar], 0.26f);
                else if (beatInBar == 3)
                    AddLoopPluck(data, rate, t0, 0.42f, barBass[bar] * 1.5f, 0.16f);

                // Harfa / delikatny akompaniament
                if (harp[i] > 0f)
                    AddLoopBell(data, rate, t0, 0.85f, harp[i], 5.2f, 0.075f);

                // Główna świąteczna molowa pozytywka / celesta
                if (melody[i] > 0f)
                    AddLoopBell(data, rate, t0, 1.30f, melody[i], 3.4f, 0.19f);

                // Bardzo dyskretne, ciche dzwoneczki sań (janczary) na „4” w takcie — od razu budują klimat Świąt!
                if (beatInBar == 3)
                    AddLoopSleighBell(data, rate, t0, 0.14f, 0.055f, rng);
            }

            for (int i = 0; i < samples; i++) data[i] = Mathf.Clamp(data[i], -0.95f, 0.95f);
            var clip = AudioClip.Create(name, samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // =====================================================================
        // 2. BARDZO DRAMATYCZNY POŚCIG (168 BPM — POTĘŻNE KOTŁY, SMYCZKI/BRASS, PANIKA!)
        // =====================================================================

        static AudioClip BuildDramaticChaseLoop(string name)
        {
            const int rate = 44100;
            const float step = 0.178f; // ósemka przy ~168 BPM (szybko i intensywnie!)
            const int totalSteps = 32; // 5.70 s dramatycznej, napędzającej pętli
            int samples = Mathf.CeilToInt(totalSteps * step * rate);
            var data = new float[samples];

            // Potężne, agresywne basowe ostinato (D-moll + frygijskie Eb dla maksymalnego dramatyzmu!)
            float[] chaseBass =
            {
                73.42f, 73.42f, 73.42f, 87.31f, 73.42f, 73.42f, 77.78f, 73.42f,  // Dm -> Eb!
                73.42f, 73.42f, 87.31f, 98.00f, 103.83f, 98.00f, 87.31f, 77.78f, // wznoszenie na tryton Ab!
                58.27f, 58.27f, 58.27f, 73.42f, 58.27f, 58.27f, 87.31f, 73.42f,  // Bb
                55.00f, 55.00f, 69.30f, 82.41f, 110.00f, 103.83f, 87.31f, 77.78f // A7 -> powrót w D!
            };

            // Gorączkowy, dramatyczny motyw świątecznej paniki (jak przyspieszone, mroczne Carol of the Bells!)
            float[] panicMelody =
            {
                698.46f, 659.25f, 698.46f, 587.33f, 698.46f, 659.25f, 698.46f, 587.33f,
                880.00f, 830.61f, 880.00f, 698.46f, 932.33f, 880.00f, 783.99f, 698.46f,
                932.33f, 880.00f, 932.33f, 698.46f, 1174.66f, 1108.73f, 1174.66f, 880.00f,
                1108.73f, 880.00f, 659.25f, 880.00f, 1108.73f, 1174.66f, 1244.51f, 1108.73f
            };

            // Dramatyczne akordy orkiestrowe (ciężkie smyczki / dęte blaszane — staby co 4 i 8 kroków!)
            float[][] brassChords =
            {
                new[] { 146.83f, 174.61f, 220.00f }, // Dm
                new[] { 155.56f, 196.00f, 233.08f }, // Eb (dramatyczne napięcie frygijskie!)
                new[] { 146.83f, 174.61f, 207.65f }, // D dim / tryton!
                new[] { 146.83f, 174.61f, 220.00f }, // Dm
                new[] { 116.54f, 146.83f, 174.61f }, // Bb
                new[] { 116.54f, 155.56f, 196.00f }, // Gm/Bb
                new[] { 110.00f, 138.59f, 164.81f }, // A major (dominanta!)
                new[] { 110.00f, 155.56f, 196.00f }  // A7b9 (kulminacja napięcia!)
            };

            var rng = new System.Random(91124);
            for (int i = 0; i < totalSteps; i++)
            {
                float t0 = i * step;

                // Ciężkie orkiestrowe uderzenie dętych/smyczków co 4 kroki (mocny akcent dramatyczny!)
                if (i % 4 == 0)
                {
                    var chord = brassChords[(i / 4) % brassChords.Length];
                    for (int c = 0; c < chord.Length; c++)
                        AddLoopBrassStab(data, rate, t0, step * 3.4f, chord[c], 0.145f);
                }

                // Agresywny, warczący bas
                AddLoopGrowlBass(data, rate, t0, step * 1.15f, chaseBass[i], (i % 2 == 0) ? 0.30f : 0.21f);

                // Gorączkowe dzwonki + podwojenie w oktawie na mocnych uderzeniach
                AddLoopBell(data, rate, t0, 0.34f, panicMelody[i], 10.5f, (i % 4 == 0) ? 0.22f : 0.14f);

                // Potężne kotły / stopa na 1, 3 i dramatyczne podwójne uderzenia (galop ucieczki!)
                if (i % 4 == 0 || i % 8 == 3 || i % 8 == 6)
                    AddLoopTimpaniKick(data, rate, t0, 0.22f, (i % 4 == 0) ? 0.44f : 0.30f);

                // Ostry werbel + przyspieszający werbel na końcu frazy (takt 8)
                if (i % 4 == 2 || i >= 28)
                    AddLoopSnare(data, rate, t0, 0.11f, (i >= 28) ? 0.24f : 0.20f, rng);

                // Szybkie, nerwowe dzwoneczki sań / hi-hat napędzające tempo!
                AddLoopSleighBell(data, rate, t0, 0.06f, (i % 2 == 1) ? 0.09f : 0.045f, rng);
            }

            // Miękka kompresja (tanh) dla filmowego, soczystego uderzenia bez przesterów
            for (int i = 0; i < samples; i++)
                data[i] = (float)System.Math.Tanh(data[i] * 1.15f) * 0.92f;

            var clip = AudioClip.Create(name, samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // =====================================================================
        // SYNTEZATORY INSTRUMENTÓW (Z ZAWIJANIEM PĘTLI % data.Length)
        // =====================================================================

        static void AddLoopBell(float[] data, int rate, float startSec, float durSec, float freq, float decay, float amp)
        {
            int start = Mathf.FloorToInt(startSec * rate);
            int len = Mathf.FloorToInt(durSec * rate);
            int total = data.Length;
            for (int j = 0; j < len; j++)
            {
                int idx = (start + j) % total;
                float s = j / (float)rate;
                float env = Mathf.Min(1f, s / 0.005f) * Mathf.Exp(-s * decay);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * s) * 0.72f +
                             Mathf.Sin(2f * Mathf.PI * freq * 2f * s) * 0.20f +
                             Mathf.Sin(2f * Mathf.PI * freq * 3f * s) * 0.08f;
                data[idx] += tone * env * amp;
            }
        }

        static void AddLoopPluck(float[] data, int rate, float startSec, float durSec, float freq, float amp)
        {
            int start = Mathf.FloorToInt(startSec * rate);
            int len = Mathf.FloorToInt(durSec * rate);
            int total = data.Length;
            for (int j = 0; j < len; j++)
            {
                int idx = (start + j) % total;
                float s = j / (float)rate;
                float env = Mathf.Min(1f, s / 0.005f) * Mathf.Exp(-s * 9.5f);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * s) * 0.76f +
                             Mathf.Sin(2f * Mathf.PI * freq * 2f * s) * 0.24f;
                data[idx] += tone * env * amp;
            }
        }

        /// Bogaty, dramatyczny akord smyczkowo-dęty (wieloharmoniczna piła z miękkim filtrem).
        static void AddLoopBrassStab(float[] data, int rate, float startSec, float durSec, float freq, float amp)
        {
            int start = Mathf.FloorToInt(startSec * rate);
            int len = Mathf.FloorToInt(durSec * rate);
            int total = data.Length;
            for (int j = 0; j < len; j++)
            {
                int idx = (start + j) % total;
                float s = j / (float)rate;
                float env = Mathf.Min(1f, s / 0.025f) * Mathf.Exp(-s * 2.6f) * Mathf.Clamp01((durSec - s) / 0.06f);
                float w = Mathf.Sin(2f * Mathf.PI * freq * s) * 0.48f +
                          Mathf.Sin(2f * Mathf.PI * freq * 2f * s) * 0.26f +
                          Mathf.Sin(2f * Mathf.PI * freq * 3f * s) * 0.14f +
                          Mathf.Sin(2f * Mathf.PI * freq * 4f * s) * 0.08f +
                          Mathf.Sin(2f * Mathf.PI * freq * 5f * s) * 0.04f;
                data[idx] += w * env * amp;
            }
        }

        /// Agresywny, dramatyczny bas pościgowy z lekkim przesterowaniem harmonicznym.
        static void AddLoopGrowlBass(float[] data, int rate, float startSec, float durSec, float freq, float amp)
        {
            int start = Mathf.FloorToInt(startSec * rate);
            int len = Mathf.FloorToInt(durSec * rate);
            int total = data.Length;
            for (int j = 0; j < len; j++)
            {
                int idx = (start + j) % total;
                float s = j / (float)rate;
                float env = Mathf.Min(1f, s / 0.005f) * Mathf.Exp(-s * 7.5f);
                float w = Mathf.Sin(2f * Mathf.PI * freq * s) * 0.62f +
                          Mathf.Sin(2f * Mathf.PI * freq * 2f * s) * 0.26f +
                          Mathf.Sin(2f * Mathf.PI * freq * 3f * s) * 0.12f;
                data[idx] += w * env * amp;
            }
        }

        static void AddLoopPad(float[] data, int rate, float startSec, float durSec, float freq, float amp)
        {
            int start = Mathf.FloorToInt(startSec * rate);
            int len = Mathf.FloorToInt(durSec * rate);
            int total = data.Length;
            for (int j = 0; j < len; j++)
            {
                int idx = (start + j) % total;
                float s = j / (float)rate;
                float env = Mathf.Clamp01(s / 0.30f) * Mathf.Clamp01((durSec - s) / 0.40f);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * s) * 0.75f +
                             Mathf.Sin(2f * Mathf.PI * freq * 1.5f * s) * 0.25f;
                data[idx] += tone * env * amp;
            }
        }

        /// Potężny kocioł orkiestrowy / sub-stopa (daje filmowy ciężar pościgu).
        static void AddLoopTimpaniKick(float[] data, int rate, float startSec, float durSec, float amp)
        {
            int start = Mathf.FloorToInt(startSec * rate);
            int len = Mathf.FloorToInt(durSec * rate);
            int total = data.Length;
            float phase = 0f;
            for (int j = 0; j < len; j++)
            {
                int idx = (start + j) % total;
                float s = j / (float)rate;
                float f = Mathf.Lerp(155f, 46f, Mathf.Clamp01(s / 0.085f));
                phase += 2f * Mathf.PI * f / rate;
                float env = Mathf.Min(1f, s / 0.003f) * Mathf.Exp(-s * 14f);
                data[idx] += Mathf.Sin(phase) * env * amp;
            }
        }

        static void AddLoopSnare(float[] data, int rate, float startSec, float durSec, float amp, System.Random rng)
        {
            int start = Mathf.FloorToInt(startSec * rate);
            int len = Mathf.FloorToInt(durSec * rate);
            int total = data.Length;
            for (int j = 0; j < len; j++)
            {
                int idx = (start + j) % total;
                float s = j / (float)rate;
                float noise = (float)(rng.NextDouble() * 2 - 1);
                float body = Mathf.Sin(2f * Mathf.PI * 195f * s) * Mathf.Exp(-s * 28f);
                float env = Mathf.Exp(-s * 24f);
                data[idx] += (noise * 0.68f + body * 0.32f) * env * amp;
            }
        }

        /// Świąteczne dzwoneczki sań (janczary): delikatny metaliczny połysk wysokich częstotliwości!
        static void AddLoopSleighBell(float[] data, int rate, float startSec, float durSec, float amp, System.Random rng)
        {
            int start = Mathf.FloorToInt(startSec * rate);
            int len = Mathf.FloorToInt(durSec * rate);
            int total = data.Length;
            float prev = 0f;
            for (int j = 0; j < len; j++)
            {
                int idx = (start + j) % total;
                float s = j / (float)rate;
                float w = (float)(rng.NextDouble() * 2 - 1);
                float hp = w - prev * 0.90f;
                prev = w;
                float jingle = (Mathf.Sin(2f * Mathf.PI * 5280f * s) +
                                Mathf.Sin(2f * Mathf.PI * 6640f * s) * 0.7f +
                                Mathf.Sin(2f * Mathf.PI * 7910f * s) * 0.5f) * 0.25f;
                float env = Mathf.Min(1f, s / 0.008f) * Mathf.Exp(-s * 32f);
                data[idx] += (hp * 0.55f + jingle * 0.45f) * env * amp;
            }
        }
    }
}
