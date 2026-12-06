using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SantaHeist
{
    /// <summary>
    /// Pierwszoosobowa animacja ucieczki kominem:
    /// 1) Obrót w stronę kominka, zejście nisko na kolana i wczołganie się pod gzyms do paleniska,
    /// 2) Spojrzenie w górę przewodu, chwycenie się rękami krawędzi i płynne podciągnięcie w górę (bez skoku),
    /// 3) Płynna animacja przejścia (kurtyna zsuwająca się z góry w dół ze świątecznym akcentem).
    /// </summary>
    public class ChimneyExitAnimation : MonoBehaviour
    {
        public const float TotalDuration = 2.45f;

        public bool IsFinished { get; private set; }
        public float Elapsed => elapsed;

        /// 0..1 postęp zamykania kurtyny przejścia (zsuwającej się z góry w dół podczas lotu w górę komina).
        public float TransitionProgress { get; private set; }
        /// 0..1 intensywność krawędziowego przyciemnienia (tunel komina).
        public float TunnelVignette { get; private set; }

        FPSController player;
        Transform camPivot;
        Camera mainCam;
        Camera armOverlayCam;
        int viewModelLayer;

        Vector3 startPlayerPos;
        Quaternion startPlayerRot;
        Quaternion targetPlayerRot;
        Vector3 startCamLocalPos;
        Quaternion startCamLocalRot;
        float startPitch;

        Transform armRigRoot;
        Transform rightArmPivot;
        Transform leftArmPivot;

        GameObject smokeRoot;
        ParticleSystem chimneySmokePs;
        AudioSource audioSource;
        readonly List<Object> ownedAssets = new List<Object>();

        AudioClip grabClip;
        AudioClip jumpWhooshClip;
        AudioClip climbScrapeClip;

        float elapsed;
        bool grabPlayed;
        bool jumpPlayed;
        bool scrapePlayed;

        public void Begin(FPSController targetPlayer, Transform chimneyTransform)
        {
            player = targetPlayer;
            camPivot = player != null ? player.cameraPivot : null;
            mainCam = camPivot != null ? camPivot.GetComponent<Camera>() : Camera.main;
            viewModelLayer = LayerMask.NameToLayer("ViewModel");
            if (viewModelLayer < 0) viewModelLayer = 6;

            elapsed = 0f;
            IsFinished = false;
            TransitionProgress = 0f;
            TunnelVignette = 0f;
            grabPlayed = false;
            jumpPlayed = false;
            scrapePlayed = false;

            if (player != null)
            {
                startPlayerPos = player.transform.position;
                startPlayerRot = player.transform.rotation;

                if (chimneyTransform != null)
                {
                    Vector3 toChimney = chimneyTransform.position - startPlayerPos;
                    toChimney.y = 0f;
                    targetPlayerRot = toChimney.sqrMagnitude > 0.01f
                        ? Quaternion.LookRotation(toChimney.normalized, Vector3.up)
                        : startPlayerRot;
                }
                else
                {
                    targetPlayerRot = startPlayerRot;
                }
            }

            if (camPivot != null)
            {
                startCamLocalPos = camPivot.localPosition;
                startCamLocalRot = camPivot.localRotation;
                startPitch = NormalizeAngle(startCamLocalRot.eulerAngles.x);
            }

            BuildAudio();
            BuildGrabbingArms();
            BuildChimneySmoke();
            ApplyFrame(0f);
        }

        public void Skip()
        {
            if (IsFinished) return;
            Finish();
        }

        void Update()
        {
            if (IsFinished) return;

            elapsed += Time.deltaTime;
            float t = elapsed;

            // Szuranie podczas wczołgiwania się pod kominek
            if (!scrapePlayed && t >= 0.42f)
            {
                scrapePlayed = true;
                PlayClip(climbScrapeClip, 0.58f);
            }

            // Chwyt ręką wewnątrz komina po wczołganiu się
            if (!grabPlayed && t >= 1.32f)
            {
                grabPlayed = true;
                PlayClip(grabClip, 0.78f);
                if (chimneySmokePs != null) chimneySmokePs.Emit(12);
            }

            // Podciągnięcie w górę przewodu kominowego (bez skoku)
            if (!jumpPlayed && t >= 1.52f)
            {
                jumpPlayed = true;
                PlayClip(jumpWhooshClip, 0.75f);
                if (chimneySmokePs != null) chimneySmokePs.Play();
            }

            ApplyFrame(t);

            if (t >= TotalDuration)
                Finish();
        }

        void ApplyFrame(float t)
        {
            if (player == null || camPivot == null) return;

            // 1. Płynny obrót gracza w stronę kominka (0.00 -> 0.42 s)
            float turnU = Smooth01(t / 0.42f);
            player.transform.rotation = Quaternion.Slerp(startPlayerRot, targetPlayerRot, turnU);

            float crouchY = Mathf.Min(0.56f, startCamLocalPos.y * 0.34f);
            float camXOffset = 0f;
            float camY;
            float camZOffset;
            float pitch;
            float roll;

            if (t < 0.45f)
            {
                // Etap 1: Zejście nisko na kolana przed otworem kominka
                float u = Smooth01(t / 0.45f);
                camY = Mathf.Lerp(startCamLocalPos.y, crouchY, u);
                camZOffset = Mathf.Lerp(0f, 0.14f, u);
                pitch = Mathf.Lerp(startPitch, 14f, u);
                roll = Mathf.Sin(u * Mathf.PI) * -3.0f;
            }
            else if (t < 1.05f)
            {
                // Etap 2: Wczołganie się nisko pod gzyms do wnętrza paleniska (2 rytmiczne kroki czołgania)
                float u = (t - 0.45f) / 0.60f;
                float crawlEase = Smooth01(u);
                float stride = Mathf.Sin(u * Mathf.PI * 2f);
                camY = crouchY - 0.04f + Mathf.Abs(stride) * 0.032f;
                camXOffset = stride * 0.045f;
                camZOffset = Mathf.Lerp(0.14f, 0.82f, crawlEase);
                // Pod koniec wczołgiwania zadzieramy głowę w górę komina
                float lookUp = Smooth01((u - 0.55f) / 0.45f);
                pitch = Mathf.Lerp(14f, -44f, lookUp);
                roll = stride * 4.2f;
            }
            else if (t < 1.50f)
            {
                // Etap 3: Wewnątrz kominka — spojrzenie w górę przewodu i chwycenie się rękami
                float u = (t - 1.05f) / 0.45f;
                float impact = (t >= 1.32f && t <= 1.48f) ? Mathf.Sin(((t - 1.32f) / 0.16f) * Mathf.PI) : 0f;
                camY = crouchY - 0.04f - impact * 0.02f;
                camZOffset = 0.82f;
                pitch = Mathf.Lerp(-44f, -56f, Smooth01(u)) + impact * 3.5f;
                roll = Mathf.Lerp(0f, -2.0f, Smooth01(u)) + impact * 2.0f;
            }
            else
            {
                // Etap 4: Płynne podciągnięcie się w górę przewodu kominowego (bez skoku!)
                float u = Mathf.Clamp01((t - 1.50f) / (TotalDuration - 1.50f));
                float pullEase = EaseInOutCubic(u);
                camY = Mathf.Lerp(crouchY - 0.04f, startCamLocalPos.y + 1.85f, pullEase);
                camZOffset = 0.82f;
                pitch = Mathf.Lerp(-56f, -68f, Smooth01(u));
                float climbRock = Mathf.Sin(u * Mathf.PI * 2f) * 2.6f;
                roll = climbRock;
            }

            camPivot.localPosition = new Vector3(camXOffset, camY, startCamLocalPos.z + camZOffset);
            camPivot.localRotation = Quaternion.Euler(pitch, 0f, roll);

            // 3. Ręce: czołganie -> sięgnięcie w górę i chwyt -> podciąganie w górę
            UpdateArms(t);

            // 4. Przejście sceny: przyciemnienie tunelu już w palenisku + kurtyna zsuwająca się z góry w dół
            TunnelVignette = Smooth01((t - 0.85f) / 0.85f);
            TransitionProgress = Smooth01((t - 1.62f) / 0.74f);
        }

        void UpdateArms(float t)
        {
            if (rightArmPivot == null || leftArmPivot == null) return;

            if (t < 0.98f)
            {
                // Podczas schodzenia na kolana i wczołgiwania się ręce pracują nisko poniżej kadru
                float crawl = t < 0.45f ? 0f : Mathf.Sin(((t - 0.45f) / 0.53f) * Mathf.PI * 2f);
                rightArmPivot.localPosition = new Vector3(0.32f, -0.44f + crawl * 0.05f, 0.16f + crawl * 0.04f);
                rightArmPivot.localRotation = Quaternion.Euler(44f, -12f, -16f);

                leftArmPivot.localPosition = new Vector3(-0.32f, -0.44f - crawl * 0.05f, 0.16f - crawl * 0.04f);
                leftArmPivot.localRotation = Quaternion.Euler(44f, 12f, 16f);
            }
            else if (t < 1.36f)
            {
                // Sięgnięcie prawą ręką w górę i pewny chwyt krawędzi komina (lewa zaraz za nią)
                float uR = Smooth01((t - 0.98f) / 0.34f);
                float uL = Smooth01((t - 1.08f) / 0.32f);

                rightArmPivot.localPosition = Vector3.Lerp(
                    new Vector3(0.32f, -0.44f, 0.16f),
                    new Vector3(0.16f, 0.14f, 0.44f), uR);
                rightArmPivot.localRotation = Quaternion.Euler(
                    Mathf.Lerp(44f, -14f, uR),
                    Mathf.Lerp(-12f, -18f, uR),
                    Mathf.Lerp(-16f, 12f, uR));

                leftArmPivot.localPosition = Vector3.Lerp(
                    new Vector3(-0.32f, -0.44f, 0.16f),
                    new Vector3(-0.18f, 0.11f, 0.42f), uL);
                leftArmPivot.localRotation = Quaternion.Euler(
                    Mathf.Lerp(44f, -12f, uL),
                    Mathf.Lerp(12f, 18f, uL),
                    Mathf.Lerp(16f, -12f, uL));
            }
            else if (t < 1.52f)
            {
                // Krótkie dociśnięcie chwytu obu rąk przed podciągnięciem
                float snap = Mathf.Sin(((t - 1.36f) / 0.16f) * Mathf.PI) * 0.016f;
                rightArmPivot.localPosition = new Vector3(0.16f, 0.14f - snap, 0.44f);
                rightArmPivot.localRotation = Quaternion.Euler(-14f + snap * 180f, -18f, 12f);

                leftArmPivot.localPosition = new Vector3(-0.18f, 0.11f - snap, 0.42f);
                leftArmPivot.localRotation = Quaternion.Euler(-12f + snap * 180f, 18f, -12f);
            }
            else
            {
                // Płynne podciąganie w górę: ręce zjeżdżają w dół względem wznoszącej się kamery
                float u = Smooth01((t - 1.52f) / 0.72f);
                rightArmPivot.localPosition = Vector3.Lerp(
                    new Vector3(0.16f, 0.14f, 0.44f),
                    new Vector3(0.24f, -0.52f, 0.22f), u);
                rightArmPivot.localRotation = Quaternion.Euler(
                    Mathf.Lerp(-14f, 48f, u), -18f, Mathf.Lerp(12f, -8f, u));

                leftArmPivot.localPosition = Vector3.Lerp(
                    new Vector3(-0.18f, 0.11f, 0.42f),
                    new Vector3(-0.26f, -0.54f, 0.20f), u);
                leftArmPivot.localRotation = Quaternion.Euler(
                    Mathf.Lerp(-12f, 48f, u), 18f, Mathf.Lerp(-12f, 8f, u));
            }
        }

        void Finish()
        {
            IsFinished = true;
            TransitionProgress = 1f;
            TunnelVignette = 1f;
            CleanupVisuals();
        }

        void CleanupVisuals()
        {
            if (mainCam != null && armOverlayCam != null)
            {
                var mainData = mainCam.GetUniversalAdditionalCameraData();
                if (mainData != null && mainData.cameraStack != null)
                    mainData.cameraStack.Remove(armOverlayCam);
            }
            if (armOverlayCam != null)
            {
                Destroy(armOverlayCam.gameObject);
                armOverlayCam = null;
            }
            if (armRigRoot != null)
            {
                Destroy(armRigRoot.gameObject);
                armRigRoot = null;
            }
            if (smokeRoot != null)
            {
                Destroy(smokeRoot);
                smokeRoot = null;
            }
        }

        void OnDestroy()
        {
            CleanupVisuals();
            if (audioSource != null) Destroy(audioSource);
            for (int i = 0; i < ownedAssets.Count; i++)
            {
                if (ownedAssets[i] != null) Destroy(ownedAssets[i]);
            }
            ownedAssets.Clear();
        }

        // =====================================================================
        // GŁADKIE, JEDNOCZĘŚCIOWE RĘCE MIKOŁAJA (BEZ PRZENIKANIA PRZEZ ŚCIANĘ KOMINKA)
        // =====================================================================

        void BuildGrabbingArms()
        {
            if (camPivot == null) return;

            // Overlay Camera na warstwie ViewModel, żeby ręce nigdy nie przenikały przez ścianę kominka
            if (mainCam != null)
            {
                mainCam.cullingMask &= ~(1 << viewModelLayer);
                var camGo = new GameObject("ChimneyArmOverlayCamera");
                camGo.transform.SetParent(camPivot, false);
                armOverlayCam = camGo.AddComponent<Camera>();
                armOverlayCam.cullingMask = 1 << viewModelLayer;
                armOverlayCam.fieldOfView = 56f;
                armOverlayCam.nearClipPlane = 0.01f;
                armOverlayCam.farClipPlane = 3.0f;
                armOverlayCam.clearFlags = CameraClearFlags.Depth;
                armOverlayCam.allowHDR = mainCam.allowHDR;

                var mainData = mainCam.GetUniversalAdditionalCameraData();
                var overlayData = armOverlayCam.GetUniversalAdditionalCameraData();
                overlayData.renderType = CameraRenderType.Overlay;
                overlayData.renderPostProcessing = mainData.renderPostProcessing;
                overlayData.antialiasing = mainData.antialiasing;
                if (!mainData.cameraStack.Contains(armOverlayCam))
                    mainData.cameraStack.Add(armOverlayCam);
            }

            armRigRoot = new GameObject("ChimneyGrabArms").transform;
            armRigRoot.SetParent(camPivot, false);

            var mCoat = MakeLitMat(new Color(0.64f, 0.10f, 0.11f), 0.18f, 0f, new Color(0.30f, 0.04f, 0.05f));
            var mFur = MakeLitMat(new Color(0.92f, 0.90f, 0.86f), 0.08f, 0f, new Color(0.40f, 0.39f, 0.37f));
            var mGlove = MakeLitMat(new Color(0.08f, 0.08f, 0.10f), 0.42f, 0.08f, new Color(0.05f, 0.05f, 0.06f));

            rightArmPivot = BuildSingleGrabArm("RightGrabArm", armRigRoot, +1f, mCoat, mFur, mGlove);
            leftArmPivot = BuildSingleGrabArm("LeftGrabArm", armRigRoot, -1f, mCoat, mFur, mGlove);

            SetLayerRecursive(armRigRoot.gameObject, viewModelLayer);
        }

        Transform BuildSingleGrabArm(string name, Transform parent, float side, Material mCoat, Material mFur, Material mGlove)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);

            // 1. Gładki czerwony rękaw płaszcza biegnący w górę do mankietu
            var sleeveMesh = CreateLoftedMesh(name + "_Sleeve",
                new Vector3(side * 0.06f, -0.42f, -0.20f),
                new Vector3(side * 0.04f, -0.28f, -0.11f),
                new Vector3(side * 0.015f, -0.16f, -0.04f),
                new Vector3(0f, -0.05f, 0f),
                12, 20, false, false,
                (t, ang) =>
                {
                    float fold = 1f + 0.02f * Mathf.Sin(t * 12f + ang * 2f);
                    return new Vector2((0.056f - 0.010f * t) * fold, (0.052f - 0.010f * t) * fold);
                });
            MeshPart("Sleeve", pivot, sleeveMesh, mCoat);

            // 2. Puszysty biały mankiet futerkowy
            var cuffMesh = CreateLoftedMesh(name + "_Cuff",
                new Vector3(0f, -0.070f, -0.008f),
                new Vector3(0f, -0.050f, -0.004f),
                new Vector3(0f, -0.030f, -0.001f),
                new Vector3(0f, -0.010f, 0.002f),
                12, 20, true, true,
                (t, ang) =>
                {
                    float bell = 0.72f + 0.42f * Mathf.Sin(t * Mathf.PI);
                    float fluff = 1f + 0.045f * Mathf.Sin(ang * 7f + t * 4f);
                    return new Vector2(0.050f * bell * fluff, 0.044f * bell * fluff);
                });
            MeshPart("FurCuff", pivot, cuffMesh, mFur);

            // 3. Zaciśnięta / zagięta czarna rękawica łapiąca gzyms komina (gładki hak dłoni)
            var gloveMesh = CreateLoftedMesh(name + "_Glove",
                new Vector3(0f, -0.022f, 0.000f),
                new Vector3(0f,  0.028f, 0.008f),
                new Vector3(0f,  0.072f, 0.036f),
                new Vector3(0f,  0.068f, 0.078f),
                18, 20, false, true,
                (t, ang) =>
                {
                    float dome = t < 0.84f ? 1f : Mathf.Sqrt(Mathf.Max(0.02f, 1f - Mathf.Pow((t - 0.84f) / 0.16f, 2f)));
                    float rx = Mathf.Lerp(0.030f, 0.035f, Mathf.Sin(t * Mathf.PI)) * dome;
                    float rz = Mathf.Lerp(0.024f, 0.015f, t) * dome;
                    return new Vector2(rx, rz);
                });
            MeshPart("Glove", pivot, gloveMesh, mGlove);

            // 4. Zaokrąglony kciuk obejmujący krawędź z boku
            var thumbMesh = CreateLoftedMesh(name + "_Thumb",
                new Vector3(-side * 0.024f, 0.008f, 0.006f),
                new Vector3(-side * 0.042f, 0.034f, 0.016f),
                new Vector3(-side * 0.038f, 0.054f, 0.036f),
                new Vector3(-side * 0.022f, 0.058f, 0.050f),
                16, 16, false, true,
                (t, ang) =>
                {
                    float dome = t < 0.84f ? 1f : Mathf.Sqrt(Mathf.Max(0.02f, 1f - Mathf.Pow((t - 0.84f) / 0.16f, 2f)));
                    return new Vector2(0.015f * dome, 0.013f * dome);
                });
            MeshPart("Thumb", pivot, thumbMesh, mGlove);

            return pivot;
        }

        // =====================================================================
        // LEKKI DYMEK PRZELATUJĄCY W DÓŁ PODCZAS LOTU W GÓRĘ KOMINA
        // =====================================================================

        void BuildChimneySmoke()
        {
            if (camPivot == null) return;
            smokeRoot = new GameObject("ChimneyExitSmoke");
            smokeRoot.transform.SetParent(camPivot, false);
            smokeRoot.transform.localPosition = new Vector3(0f, 0.45f, 0.75f);

            var ps = smokeRoot.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.75f, 0.77f, 0.80f, 0.16f),
                new Color(0.58f, 0.60f, 0.65f, 0.24f));
            main.maxParticles = 70;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = 26f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.65f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(-2.4f, -1.2f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var rend = smokeRoot.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = MakeSoftParticleMat(CreateSoftSmokeTexture(64));
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            chimneySmokePs = ps;
        }

        // =====================================================================
        // PROCEDURALNE AUDIO: CHWYT, PODSKOK / ŚWIST KOMINA, SZURANIE
        // =====================================================================

        void BuildAudio()
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0f;
            audioSource.playOnAwake = false;

            grabClip = CreateGrabClip();
            jumpWhooshClip = CreateJumpWhooshClip();
            climbScrapeClip = CreateScrapeClip();
        }

        void PlayClip(AudioClip clip, float vol)
        {
            if (audioSource != null && clip != null) audioSource.PlayOneShot(clip, vol);
        }

        AudioClip CreateGrabClip()
        {
            const int rate = 44100;
            int n = Mathf.CeilToInt(0.18f * rate);
            var data = new float[n];
            var rng = new System.Random(303);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(160f, 65f, Mathf.Clamp01(t / 0.08f)) * t) * Mathf.Exp(-t * 28f);
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.75f + w * 0.25f;
                data[i] = Mathf.Clamp((thump * 0.7f + lp * Mathf.Exp(-t * 22f) * 0.55f) * 0.9f, -1f, 1f);
            }
            return RegisterClip("ChimneyGrab", data, rate);
        }

        AudioClip CreateJumpWhooshClip()
        {
            const int rate = 44100;
            float dur = 0.85f;
            int n = Mathf.CeilToInt(dur * rate);
            var data = new float[n];
            var rng = new System.Random(505);
            float lp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float u = t / dur;
                float env = Mathf.Sin(Mathf.Pow(u, 0.7f) * Mathf.PI);
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = w - prev * 0.65f;
                prev = w;
                float cutoff = Mathf.Lerp(0.08f, 0.32f, Mathf.Sin(u * Mathf.PI));
                lp = lp * (1f - cutoff) + hp * cutoff;
                float sweep = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(95f, 260f, u) * t) * 0.22f;
                data[i] = Mathf.Clamp((lp * 1.4f + sweep) * env * 0.85f, -1f, 1f);
            }
            return RegisterClip("ChimneyJumpWhoosh", data, rate);
        }

        AudioClip CreateScrapeClip()
        {
            const int rate = 44100;
            float dur = 0.45f;
            int n = Mathf.CeilToInt(dur * rate);
            var data = new float[n];
            var rng = new System.Random(808);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float u = t / dur;
                float env = Mathf.Sin(u * Mathf.PI);
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.78f + w * 0.22f;
                data[i] = Mathf.Clamp(lp * env * 0.48f, -1f, 1f);
            }
            return RegisterClip("ChimneyScrape", data, rate);
        }

        AudioClip RegisterClip(string name, float[] data, int rate)
        {
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            ownedAssets.Add(clip);
            return clip;
        }

        // =====================================================================
        // POMOCNICZE: LOFTING BÉZIERA, MATERIAŁY, TEKSTURA
        // =====================================================================

        Transform MeshPart(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        Mesh CreateLoftedMesh(string meshName, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            int rings, int segs, bool capStart, bool capEnd, System.Func<float, float, Vector2> radiusFn)
        {
            int ringVerts = segs + 1;
            var verts = new List<Vector3>((rings + 1) * ringVerts + 2);
            var uvs = new List<Vector2>((rings + 1) * ringVerts + 2);
            var tris = new List<int>(rings * segs * 6 + segs * 6);

            Vector3 prevTan = BezierTan(p0, p1, p2, p3, 0f);
            Vector3 refAxis = Mathf.Abs(Vector3.Dot(prevTan, Vector3.forward)) > 0.90f ? Vector3.up : Vector3.forward;
            Vector3 b1 = Vector3.Cross(prevTan, refAxis).normalized;
            Vector3 b2 = Vector3.Cross(b1, prevTan).normalized;

            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                Vector3 center = Bezier(p0, p1, p2, p3, t);
                Vector3 tan = BezierTan(p0, p1, p2, p3, t);
                if (r > 0)
                {
                    b1 = Quaternion.FromToRotation(prevTan, tan) * b1;
                    b1 = (b1 - tan * Vector3.Dot(b1, tan)).normalized;
                    b2 = Vector3.Cross(b1, tan).normalized;
                    prevTan = tan;
                }
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float ang = u * Mathf.PI * 2f;
                    Vector2 rad = radiusFn(t, ang);
                    verts.Add(center + b1 * (Mathf.Cos(ang) * rad.x) + b2 * (Mathf.Sin(ang) * rad.y));
                    uvs.Add(new Vector2(u, t));
                }
            }

            for (int r = 0; r < rings; r++)
            {
                int rowA = r * ringVerts;
                int rowB = (r + 1) * ringVerts;
                for (int s = 0; s < segs; s++)
                {
                    int a = rowA + s, b = rowA + s + 1, c = rowB + s, d = rowB + s + 1;
                    tris.Add(a); tris.Add(c); tris.Add(d);
                    tris.Add(a); tris.Add(d); tris.Add(b);
                }
            }

            if (capStart)
            {
                int ci = verts.Count;
                verts.Add(p0);
                uvs.Add(new Vector2(0.5f, 0f));
                for (int s = 0; s < segs; s++) { tris.Add(ci); tris.Add(s); tris.Add(s + 1); }
            }
            if (capEnd)
            {
                int ci = verts.Count;
                verts.Add(p3 + BezierTan(p0, p1, p2, p3, 1f) * 0.0006f);
                uvs.Add(new Vector2(0.5f, 1f));
                int lastRow = rings * ringVerts;
                for (int s = 0; s < segs; s++) { tris.Add(ci); tris.Add(lastRow + s + 1); tris.Add(lastRow + s); }
            }

            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            ownedAssets.Add(mesh);
            return mesh;
        }

        Material MakeLitMat(Color c, float smooth, float metal, Color emission)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            m.SetColor("_BaseColor", c);
            m.SetColor("_Color", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            ownedAssets.Add(m);
            return m;
        }

        Material MakeSoftParticleMat(Texture2D tex)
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
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * a));
            }
            tex.Apply();
            ownedAssets.Add(tex);
            return tex;
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
        }

        static Vector3 Bezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float u = 1f - t;
            return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
        }

        static Vector3 BezierTan(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float u = 1f - t;
            Vector3 d = 3f * u * u * (p1 - p0) + 6f * u * t * (p2 - p1) + 3f * t * t * (p3 - p2);
            return d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.up;
        }

        static float NormalizeAngle(float a) => a > 180f ? a - 360f : a;
        static float Smooth01(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        static float EaseInOutCubic(float x) => x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) * 0.5f;
    }
}
