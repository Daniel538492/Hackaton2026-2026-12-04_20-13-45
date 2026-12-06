using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SantaHeist
{
    /// <summary>
    /// Pierwszoosobowa animacja pojawienia się Mikołaja na mapie po zjechaniu kominem:
    /// otwieranie powiek (z mrugnięciem), wstawanie z kolan z naturalnym przeniesieniem ciężaru,
    /// chmura kurzu/sadzy unosząca się w powietrzu oraz realistyczny kaszel z drżeniem kamery.
    /// </summary>
    public class ChimneySpawnAnimation : MonoBehaviour
    {
        public const float TotalDuration = 4.05f;

        public bool IsFinished { get; private set; }
        public float Elapsed => elapsed;
        /// 0 = oczy w pełni otwarte, 1 = oczy zamknięte.
        public float EyelidClosure { get; private set; } = 1f;
        /// 0..1 natężenie mgiełki kurzu przed oczami.
        public float DustHaze { get; private set; } = 0.55f;
        /// Krótki napis podczas kaszlu (opcjonalny, pusty poza momentem kaszlu).
        public string Caption { get; private set; }

        FPSController player;
        Transform camPivot;
        float standEyeY;
        float kneelEyeY = 0.72f;
        float elapsed;

        bool thudPlayed;
        bool cough1Played;
        bool rustlePlayed;
        bool cough2Played;

        GameObject dustRoot;
        ParticleSystem sootCloudPs;
        ParticleSystem dustMotesPs;
        ParticleSystem coughPuffPs;

        AudioSource audioSource;
        readonly List<Object> ownedAssets = new List<Object>();
        AudioClip thudClip;
        AudioClip coughMainClip;
        AudioClip coughShortClip;
        AudioClip rustleClip;

        public void Begin(FPSController targetPlayer)
        {
            player = targetPlayer;
            camPivot = player != null ? player.cameraPivot : null;
            standEyeY = player != null ? player.standHeight - player.eyeBelowTop : 1.65f;
            kneelEyeY = Mathf.Min(0.72f, standEyeY * 0.44f);
            elapsed = 0f;
            IsFinished = false;
            EyelidClosure = 1f;
            DustHaze = 0.55f;
            Caption = null;

            thudPlayed = false;
            cough1Played = false;
            rustlePlayed = false;
            cough2Played = false;

            BuildAudio();
            SpawnDustParticles();
            ApplyPose(0f);
        }

        public void Skip()
        {
            if (IsFinished) return;
            Finish(immediateCleanup: false);
        }

        void Update()
        {
            if (IsFinished) return;

            elapsed += Time.deltaTime;
            float t = elapsed;

            // --- Zdarzenia dźwiękowe i cząsteczkowe ---
            if (!thudPlayed && t >= 0.04f)
            {
                thudPlayed = true;
                PlayClip(thudClip, 0.55f);
            }

            if (!cough1Played && t >= 0.90f)
            {
                cough1Played = true;
                PlayClip(coughMainClip, 0.85f);
                EmitCoughPuff();
            }

            if (!rustlePlayed && t >= 1.50f)
            {
                rustlePlayed = true;
                PlayClip(rustleClip, 0.45f);
            }

            if (!cough2Played && t >= 2.28f)
            {
                cough2Played = true;
                PlayClip(coughShortClip, 0.65f);
                EmitCoughPuff();
            }

            // --- Napisy przy kaszlu ---
            if (t >= 0.88f && t < 2.15f)
                Caption = "*Khe, khe!*";
            else if (t >= 2.25f && t < 3.15f)
                Caption = "*Khm!* Ale się zakurzyło w tym kominie…";
            else
                Caption = null;

            ApplyPose(t);

            if (t >= TotalDuration)
                Finish(immediateCleanup: false);
        }

        void ApplyPose(float t)
        {
            // 1. Powieki: zamknięte -> powolne uchylenie -> mrugnięcie w kurzu -> pełne otwarcie
            if (t < 0.30f)
            {
                EyelidClosure = 1f;
            }
            else if (t < 0.78f)
            {
                float u = Smooth01((t - 0.30f) / 0.48f);
                EyelidClosure = Mathf.Lerp(1f, 0.40f, u);
            }
            else if (t < 0.94f)
            {
                float u = Smooth01((t - 0.78f) / 0.16f);
                EyelidClosure = Mathf.Lerp(0.40f, 0.86f, u);
            }
            else if (t < 1.48f)
            {
                float u = Smooth01((t - 0.94f) / 0.54f);
                EyelidClosure = Mathf.Lerp(0.86f, 0f, u);
            }
            else
            {
                EyelidClosure = 0f;
            }

            // 2. Mgiełka kurzu przed oczami powoli opada
            DustHaze = Mathf.Lerp(0.50f, 0f, Smooth01((t - 0.55f) / 3.25f));

            if (camPivot == null) return;

            // 3. Wstawanie z kolan (dwuetapowe, z lekkim ugięciem przy podparciu i kołysaniem)
            float eyeY;
            float basePitch;
            float baseRoll;
            float lateralX = 0f;

            if (t < 1.38f)
            {
                // Na kolanach – lekko pochylona głowa, drobny oddech
                eyeY = kneelEyeY + Mathf.Sin(t * 2.4f) * 0.012f;
                basePitch = Mathf.Lerp(26f, 20f, Smooth01(t / 1.38f));
                baseRoll = Mathf.Lerp(-4.5f, -2.5f, Smooth01(t / 1.38f));
            }
            else if (t < 2.02f)
            {
                // Etap 1: zaparcie się ręką/butem (krótki przysiad w dół) i podniesienie do pół-przysiadu
                float u = (t - 1.38f) / 0.64f;
                float dip = -Mathf.Sin(Mathf.Clamp01(u * 2.2f) * Mathf.PI) * 0.055f;
                float rise = Smooth01(Mathf.Clamp01((u - 0.18f) / 0.82f));
                eyeY = Mathf.Lerp(kneelEyeY, Mathf.Lerp(kneelEyeY, standEyeY, 0.52f), rise) + dip;
                basePitch = Mathf.Lerp(20f, 12f, rise);
                baseRoll = Mathf.Lerp(-2.5f, -5.8f, Mathf.Sin(u * Mathf.PI));
                lateralX = -Mathf.Sin(u * Mathf.PI) * 0.06f;
            }
            else if (t < 2.98f)
            {
                // Etap 2: wyprostowanie do pełnej wysokości z przeniesieniem ciężaru na drugą nogę
                float u = (t - 2.02f) / 0.96f;
                float midY = Mathf.Lerp(kneelEyeY, standEyeY, 0.52f);
                float rise = Smooth01(u);
                float settle = Mathf.Sin(u * Mathf.PI) * 0.025f;
                eyeY = Mathf.Lerp(midY, standEyeY, rise) + settle;
                basePitch = Mathf.Lerp(12f, 0f, rise);
                baseRoll = Mathf.Sin(u * Mathf.PI) * 3.8f;
                lateralX = Mathf.Sin(u * Mathf.PI) * 0.045f;
            }
            else
            {
                // Stoi wyprostowany – lekkie ustabilizowanie
                float u = Smooth01((t - 2.98f) / (TotalDuration - 2.98f));
                eyeY = standEyeY + Mathf.Sin(u * Mathf.PI) * 0.008f;
                basePitch = 0f;
                baseRoll = 0f;
            }

            // 4. Rozglądanie się na boki pod koniec wstawania (powrót płynnie do 0°)
            float yaw = 0f;
            if (t >= 2.85f && t < TotalDuration)
            {
                float u = (t - 2.85f) / (TotalDuration - 2.85f);
                // Szybkie spojrzenie w lewo (-13°), potem w prawo (+10°), powrót na wprost (0°)
                yaw = -13f * Mathf.Sin(Mathf.Clamp01(u / 0.55f) * Mathf.PI)
                      + 10f * Mathf.Sin(Mathf.Clamp01((u - 0.40f) / 0.60f) * Mathf.PI);
            }

            // 5. Fizyczne wstrząsy kamery podczas kaszlu (3 impulsy: khe-khe + khm)
            float coughPitch = 0f;
            float coughY = 0f;
            float coughRoll = 0f;
            AddCoughImpulse(t, 0.92f, 0.24f, 6.2f, -0.042f, 1.8f, ref coughPitch, ref coughY, ref coughRoll);
            AddCoughImpulse(t, 1.24f, 0.26f, 7.0f, -0.048f, -2.1f, ref coughPitch, ref coughY, ref coughRoll);
            AddCoughImpulse(t, 2.30f, 0.22f, 3.8f, -0.026f, 1.2f, ref coughPitch, ref coughY, ref coughRoll);

            camPivot.localPosition = new Vector3(lateralX, eyeY + coughY, 0f);
            camPivot.localRotation = Quaternion.Euler(basePitch + coughPitch, yaw, baseRoll + coughRoll);
        }

        static void AddCoughImpulse(float t, float start, float dur, float pitchAmt, float yAmt, float rollAmt,
            ref float pitch, ref float y, ref float roll)
        {
            if (t < start || t > start + dur) return;
            float u = (t - start) / dur;
            // Szybkie szarpnięcie w przód i miękki powrót
            float shape = Mathf.Sin(Mathf.Pow(u, 0.55f) * Mathf.PI);
            float tremor = 1f + 0.15f * Mathf.Sin(u * 26f);
            pitch += pitchAmt * shape * tremor;
            y += yAmt * shape;
            roll += rollAmt * shape;
        }

        bool assetsHandedOff;

        void Finish(bool immediateCleanup)
        {
            IsFinished = true;
            EyelidClosure = 0f;
            DustHaze = 0f;
            Caption = null;

            if (camPivot != null)
            {
                camPivot.localPosition = new Vector3(0f, standEyeY, 0f);
                camPivot.localRotation = Quaternion.identity;
            }

            if (dustRoot != null)
            {
                if (immediateCleanup)
                {
                    Destroy(dustRoot);
                }
                else
                {
                    // Pozwól pozostałemu dymkowi naturalnie rozpłynąć się w powietrzu —
                    // nie niszcz materiałów/tekstur w OnDestroy, tylko dopiero razem z dustRoot!
                    StopEmitting(sootCloudPs);
                    StopEmitting(dustMotesPs);
                    StopEmitting(coughPuffPs);
                    dustRoot.transform.SetParent(null, true);
                    assetsHandedOff = true;
                    const float lingerSec = 5.5f;
                    Destroy(dustRoot, lingerSec);
                    for (int i = 0; i < ownedAssets.Count; i++)
                    {
                        if (ownedAssets[i] != null) Destroy(ownedAssets[i], lingerSec);
                    }
                    ownedAssets.Clear();
                }
                dustRoot = null;
            }
        }

        static void StopEmitting(ParticleSystem ps)
        {
            if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        void OnDestroy()
        {
            if (dustRoot != null) Destroy(dustRoot);
            if (audioSource != null) Destroy(audioSource);
            if (!assetsHandedOff)
            {
                for (int i = 0; i < ownedAssets.Count; i++)
                {
                    if (ownedAssets[i] != null) Destroy(ownedAssets[i]);
                }
                ownedAssets.Clear();
            }
        }

        // =====================================================================
        // CZĄSTECZKI LEKKIEGO DYMKA I DROBINEK KURZU W POWIETRZU
        // =====================================================================

        void SpawnDustParticles()
        {
            if (player == null) return;

            dustRoot = new GameObject("ChimneySpawnDust");
            dustRoot.transform.position = player.transform.position;
            dustRoot.transform.rotation = player.transform.rotation;

            var softTex = CreateSoftSmokeTexture(64);
            var smokeMat = MakeParticleMat(softTex);

            // 1. Lekki, półprzezroczysty dymek kominowy unoszący się wokół Mikołaja
            sootCloudPs = CreateParticleObj("LightChimneySmoke", dustRoot.transform, new Vector3(0f, 0.45f, 0.55f), smokeMat);
            var sm = sootCloudPs.main;
            sm.loop = true;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.8f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
            sm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            sm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.76f, 0.78f, 0.82f, 0.14f),
                new Color(0.64f, 0.66f, 0.70f, 0.22f));
            sm.gravityModifier = -0.02f;
            sm.maxParticles = 90;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;

            var sem = sootCloudPs.emission;
            sem.rateOverTime = 14f;
            sem.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });

            var ssh = sootCloudPs.shape;
            ssh.shapeType = ParticleSystemShapeType.Sphere;
            ssh.radius = 0.95f;

            var svel = sootCloudPs.velocityOverLifetime;
            svel.enabled = true;
            svel.y = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);

            var snoise = sootCloudPs.noise;
            snoise.enabled = true;
            snoise.strength = 0.16f;
            snoise.frequency = 0.55f;
            snoise.scrollSpeed = 0.25f;

            var scol = sootCloudPs.colorOverLifetime;
            scol.enabled = true;
            scol.color = FadeGradient(0.16f, 0.65f);

            var ssize = sootCloudPs.sizeOverLifetime;
            ssize.enabled = true;
            ssize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.65f, 1f, 2.1f));
            sootCloudPs.Play();

            // 2. Drobne, delikatne pyłki kurzu unoszące się w powietrzu
            dustMotesPs = CreateParticleObj("FloatingDustMotes", dustRoot.transform, new Vector3(0f, 1.10f, 0.70f), smokeMat);
            var mm = dustMotesPs.main;
            mm.loop = true;
            mm.prewarm = true;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(3.0f, 5.2f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.12f);
            mm.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.032f);
            mm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.90f, 0.88f, 0.84f, 0.35f),
                new Color(0.75f, 0.76f, 0.80f, 0.48f));
            mm.maxParticles = 140;
            mm.simulationSpace = ParticleSystemSimulationSpace.World;

            var mem = dustMotesPs.emission;
            mem.rateOverTime = 24f;
            mem.SetBursts(new[] { new ParticleSystem.Burst(0f, 55) });

            var msh = dustMotesPs.shape;
            msh.shapeType = ParticleSystemShapeType.Sphere;
            msh.radius = 2.0f;

            var mnoise = dustMotesPs.noise;
            mnoise.enabled = true;
            mnoise.strength = 0.22f;
            mnoise.frequency = 0.5f;

            var mcol = dustMotesPs.colorOverLifetime;
            mcol.enabled = true;
            mcol.color = FadeGradient(0.18f, 0.70f);
            dustMotesPs.Play();

            // 3. Subtelny obłoczek dymku wydmuchiwany przy kaszlu
            coughPuffPs = CreateParticleObj("CoughSmokePuff", dustRoot.transform, Vector3.zero, smokeMat);
            var cm = coughPuffPs.main;
            cm.loop = false;
            cm.playOnAwake = false;
            cm.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
            cm.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            cm.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
            cm.startColor = new Color(0.80f, 0.82f, 0.86f, 0.20f);
            cm.gravityModifier = -0.02f;
            cm.maxParticles = 30;
            cm.simulationSpace = ParticleSystemSimulationSpace.World;

            var cem = coughPuffPs.emission;
            cem.rateOverTime = 0f;

            var csh = coughPuffPs.shape;
            csh.shapeType = ParticleSystemShapeType.Cone;
            csh.angle = 22f;
            csh.radius = 0.05f;

            var ccol = coughPuffPs.colorOverLifetime;
            ccol.enabled = true;
            ccol.color = FadeGradient(0.10f, 0.55f);

            var csize = coughPuffPs.sizeOverLifetime;
            csize.enabled = true;
            csize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 2.4f));
        }

        void EmitCoughPuff()
        {
            if (coughPuffPs == null || camPivot == null) return;
            coughPuffPs.transform.position = camPivot.position + camPivot.forward * 0.28f - camPivot.up * 0.08f;
            coughPuffPs.transform.rotation = camPivot.rotation;
            coughPuffPs.Emit(8);
        }

        ParticleSystem CreateParticleObj(string objName, Transform parent, Vector3 localPos, Material mat)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return ps;
        }

        Material MakeParticleMat(Texture2D tex)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default");
            var m = new Material(shader);
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_MainTex", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetColor("_Color", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            ownedAssets.Add(m);
            return m;
        }

        Texture2D CreateSoftSmokeTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - dist);
                // Miękkie, mgliste rozmycie dymku (bez twardych krawędzi)
                a = a * a * a * (0.85f + 0.15f * Mathf.Sin(dx * 5.2f) * Mathf.Cos(dy * 5.2f));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
            }
            tex.Apply();
            ownedAssets.Add(tex);
            return tex;
        }

        static Gradient FadeGradient(float fadeInEnd, float fadeOutStart)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, fadeInEnd),
                    new GradientAlphaKey(1f, fadeOutStart),
                    new GradientAlphaKey(0f, 1f)
                });
            return g;
        }

        // =====================================================================
        // PROCEDURALNE AUDIO: KASZEL MIKOŁAJA, TUPNIĘCIE Z KOMINA, SZELEST
        // =====================================================================

        void BuildAudio()
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0f;
            audioSource.playOnAwake = false;

            thudClip = CreateThudClip();
            coughMainClip = CreateCoughClip("SantaCoughMain", doubleCough: true);
            coughShortClip = CreateCoughClip("SantaCoughShort", doubleCough: false);
            rustleClip = CreateRustleClip();
        }

        void PlayClip(AudioClip clip, float vol)
        {
            if (audioSource != null && clip != null)
                audioSource.PlayOneShot(clip, vol);
        }

        AudioClip CreateThudClip()
        {
            const int rate = 44100;
            float dur = 0.32f;
            int n = Mathf.CeilToInt(dur * rate);
            var data = new float[n];
            var rng = new System.Random(101);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float f = Mathf.Lerp(115f, 38f, Mathf.Clamp01(t / 0.14f));
                float body = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 16f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.85f + white * 0.15f;
                float soot = lp * Mathf.Exp(-t * 11f) * 0.55f;
                data[i] = Mathf.Clamp((body * 0.75f + soot) * 0.85f, -1f, 1f);
            }
            return RegisterClip("ChimneyThud", data, rate);
        }

        AudioClip CreateCoughClip(string name, bool doubleCough)
        {
            const int rate = 44100;
            float dur = doubleCough ? 0.72f : 0.34f;
            int n = Mathf.CeilToInt(dur * rate);
            var data = new float[n];
            var rng = new System.Random(doubleCough ? 777 : 999);

            // Jedno- lub dwu-pulsowy chropowaty kaszel z męskim tonem krtaniowym + szumem powietrza
            void AddBurst(float startSec, float lenSec, float baseFreq, float gain)
            {
                int i0 = Mathf.FloorToInt(startSec * rate);
                int count = Mathf.FloorToInt(lenSec * rate);
                float bp1 = 0f, bp2 = 0f, prev = 0f;
                for (int j = 0; j < count; j++)
                {
                    int idx = i0 + j;
                    if (idx < 0 || idx >= n) continue;
                    float t = j / (float)rate;
                    float u = t / lenSec;

                    // Ostra eksplozja glottalna + chropowaty wydech
                    float attack = Mathf.Clamp01(t / 0.016f);
                    float decay = Mathf.Exp(-u * 4.4f);
                    float env = attack * decay;

                    // Niski głos Mikołaja (chropowaty impuls krtaniowy ~105–135 Hz)
                    float pitchF = Mathf.Lerp(baseFreq * 1.18f, baseFreq * 0.78f, u);
                    float glottal = Mathf.Sin(2f * Mathf.PI * pitchF * t) * 0.55f
                                  + Mathf.Sin(2f * Mathf.PI * pitchF * 2.03f * t) * 0.35f
                                  + Mathf.Sin(2f * Mathf.PI * pitchF * 3.11f * t) * 0.20f;
                    float rasp = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 34f * t);

                    // Szum oddechu przefiltrowany pasmowo (efekt "khe!")
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float hp = white - prev * 0.72f;
                    prev = white;
                    bp1 = bp1 * 0.72f + hp * 0.28f;
                    bp2 = bp2 * 0.55f + bp1 * 0.45f;

                    // Formantowy rezonans gardła (~520 Hz i ~1150 Hz)
                    float throat = bp2 * (0.75f + 0.35f * Mathf.Sin(2f * Mathf.PI * 520f * t));
                    float sample = (glottal * rasp * 0.48f + throat * 1.55f) * env * gain;
                    data[idx] += sample;
                }
            }

            if (doubleCough)
            {
                AddBurst(0.00f, 0.25f, 118f, 0.92f);
                AddBurst(0.32f, 0.34f, 106f, 1.00f);
            }
            else
            {
                AddBurst(0.00f, 0.28f, 114f, 0.78f);
            }

            for (int i = 0; i < n; i++)
                data[i] = Mathf.Clamp((float)System.Math.Tanh(data[i] * 1.35f) * 0.9f, -1f, 1f);

            return RegisterClip(name, data, rate);
        }

        AudioClip CreateRustleClip()
        {
            const int rate = 44100;
            float dur = 0.65f;
            int n = Mathf.CeilToInt(dur * rate);
            var data = new float[n];
            var rng = new System.Random(424);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float u = t / dur;
                float env = Mathf.Sin(u * Mathf.PI) * (0.6f + 0.4f * Mathf.Sin(u * Mathf.PI * 3f));
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.80f + white * 0.20f;
                data[i] = Mathf.Clamp(lp * env * 0.42f, -1f, 1f);
            }
            return RegisterClip("ClothRustle", data, rate);
        }

        AudioClip RegisterClip(string name, float[] data, int rate)
        {
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            ownedAssets.Add(clip);
            return clip;
        }

        static float Smooth01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }
    }
}
