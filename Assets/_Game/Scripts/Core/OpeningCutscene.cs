using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SantaHeist
{
    /// Reżyserowana 5-ujęciowa animacja otwierająca (18 s) w ciemnej kanciapie przy kominku:
    /// 1) 0–4s: Zbliżenie na zmęczonego, skacowanego Mikołaja z papierosem i dymem (ParticleSystem).
    /// 2) 4–7s: Cięcie na zegarek (23:55) i biurko z butelkami; Mikołaj powoli podnosi głowę.
    /// 3) 7–10s: Szybki whip pan / zoom na kalendarz "24" + camera shake w momencie szoku.
    /// 4) 10–14s: Ujęcie z dołu jadące w górę przytłaczającego stosu listów od dzieci.
    /// 5) 14–18s: Zbliżenie na pusty portfel na biurku, chwila ciszy i fade to black do gry.
    public class OpeningCutscene : MonoBehaviour
    {
        static readonly Vector3 StageOrigin = new Vector3(0f, -120f, 0f);
        const float Duration = 18.0f;
        /// Siła wszystkich świateł intra. Kolega ustawiał je na Linuksie (OpenGL, mniej świateł = ciemniej);
        /// na Metal/DX/Vulkan wychodziło przejaskrawione. 1 = oryginał.
        const float LightScale = 0.55f;

        public bool IsFinished { get; private set; }
        public string Subtitle { get; private set; }
        public float FadeAlpha { get; private set; } = 1f;
        public float Elapsed => t;

        Transform stage;
        Camera cutsceneCam;
        Camera disabledPlayerCam;
        AudioSource audioSrc;

        // Post-processing (URP Global Volume)
        Volume postVolume;
        DepthOfField dof;

        // Światła
        Light fireLight;
        Light fireKeyDirLight;
        Light deskLight;
        readonly List<Light> disabledSceneLights = new List<Light>();

        // Kości gotowego modelu Mikołaja (Santa_Claus_LW)
        Transform santaRoot;
        Transform boneHips, boneSpine, boneChest, boneNeck, boneHead;
        Transform boneLUpLeg, boneLLeg, boneRUpLeg, boneRLeg;
        Transform boneLArm, boneLFore, boneLHand;
        Transform boneRArm, boneRFore, boneRHand;

        Quaternion baseHips, baseSpine, baseChest, baseNeck, baseHead;
        Quaternion baseLUpLeg, baseLLeg, baseRUpLeg, baseRLeg;
        Quaternion baseLArm, baseLFore, baseRArm, baseRFore;

        // Papieros + prawdziwy ParticleSystem dymu
        Transform cigarette;
        Material emberMat;
        ParticleSystem cigSmokePS;
        ParticleSystem walletDustPS;
        bool cigaretteDropped;
        bool walletDustPlayed;
        Vector3 cigVel, cigAngVel;

        // Punkty kluczowe do kadrowania i Depth of Field
        Transform watchPivot;
        Transform calendarCenter;
        Transform lettersBottom;
        Transform lettersTop;
        Transform walletCenter;
        Transform walletFlap;
        Transform deskBottlesCenter;

        readonly List<UnityEngine.Object> createdAssets = new List<UnityEngine.Object>();

        // Zapisane ustawienia renderowania (przywracane po cutscence)
        Color savedAmbient;
        bool savedFog;
        bool savedRenderState;

        // Czas i dźwięki
        float t;
        AudioSource musicSrc;
        bool sfxInhale, sfxExhale, sfxTick1, sfxTick2, sfxTick3, sfxShock, sfxSigh;
        AudioClip clipInhale, clipExhale, clipTick, clipShock, clipSigh;
        AudioClip clipCutsceneMusic;

        public void Begin(Camera playerCamera)
        {
            disabledPlayerCam = playerCamera;
            if (disabledPlayerCam != null) disabledPlayerCam.enabled = false;

            savedAmbient = RenderSettings.ambientLight;
            savedFog = RenderSettings.fog;
            savedRenderState = true;
            // Ciemny, klimatyczny nastrój noir/kaca (niski ambient, czytelna twarz od ognia i lampki)
            RenderSettings.ambientLight = new Color(0.06f, 0.07f, 0.11f);
            RenderSettings.fog = false;

            // Tymczasowo wyłącz główne światło kierunkowe sceny gry (Moonlight), żeby nie zalewało kanciapy granatem
            disabledSceneLights.Clear();
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l != null && l.enabled && l.type == LightType.Directional)
                {
                    l.enabled = false;
                    disabledSceneLights.Add(l);
                }
            }

            BuildAudio();
            BuildStage();
            UpdateAnimation(0f);
        }

        public void Skip()
        {
            Finish();
        }

        void Update()
        {
            if (IsFinished) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            t += dt;

            UpdateAnimation(dt);

            if (t >= Duration)
                Finish();
        }

        void Finish()
        {
            if (IsFinished) return;
            IsFinished = true;
            // Zostaw pełną czerń na klatkę przejściową, zanim GameManager przełączy stan na Spawning (zero mignięcia pokoju!)
            FadeAlpha = 1f;
            Subtitle = null;
            Cleanup();
        }

        void OnDestroy()
        {
            Cleanup();
        }

        void Cleanup()
        {
            if (savedRenderState)
            {
                RenderSettings.ambientLight = savedAmbient;
                RenderSettings.fog = savedFog;
                savedRenderState = false;
            }
            for (int i = 0; i < disabledSceneLights.Count; i++)
            {
                if (disabledSceneLights[i] != null) disabledSceneLights[i].enabled = true;
            }
            disabledSceneLights.Clear();
            if (disabledPlayerCam != null)
            {
                disabledPlayerCam.enabled = true;
                disabledPlayerCam = null;
            }
            if (stage != null)
            {
                Destroy(stage.gameObject);
                stage = null;
            }
            for (int i = 0; i < createdAssets.Count; i++)
            {
                if (createdAssets[i] != null) Destroy(createdAssets[i]);
            }
            createdAssets.Clear();
        }

        // =====================================================================
        // BUDOWA SCENY Z GOTOWYCH ASSETÓW + OŚWIETLENIE NOIR + POST-PROCESSING
        // =====================================================================

        void BuildStage()
        {
            var assets = Resources.Load<OpeningCutsceneAssets>("OpeningCutsceneAssets");

            stage = new GameObject("OpeningCutsceneStage").transform;
            stage.position = StageOrigin;

            audioSrc = stage.gameObject.AddComponent<AudioSource>();
            audioSrc.spatialBlend = 0f;
            audioSrc.volume = 0.85f;

            musicSrc = stage.gameObject.AddComponent<AudioSource>();
            musicSrc.spatialBlend = 0f;
            musicSrc.loop = false;
            musicSrc.clip = clipCutsceneMusic;
            bool musicOn = PlayerPrefs.GetInt("CC_MenuMusicEnabled", 1) == 1;
            float musicVol = Mathf.Clamp01(PlayerPrefs.GetFloat("CC_MenuMusicVol", 0.6f));
            musicSrc.volume = musicOn ? musicVol * 0.50f : 0f;
            if (musicOn && clipCutsceneMusic != null) musicSrc.Play();

            // Materiały URP/Lit dla pokoju i rekwizytów bez gotowych prefabów
            var mFloor = MakeMat(new Color(0.18f, 0.12f, 0.08f), 0.18f);
            var mWall = MakeMat(new Color(0.24f, 0.22f, 0.19f), 0.08f);
            var mWoodDark = MakeMat(new Color(0.14f, 0.09f, 0.05f), 0.15f);
            var mMetal = MakeMat(new Color(0.55f, 0.56f, 0.60f), 0.65f, 0.8f);
            var mGold = MakeMat(new Color(0.92f, 0.74f, 0.22f), 0.72f, 0.85f);
            var mDark = MakeMat(new Color(0.06f, 0.06f, 0.07f), 0.3f);
            var mAsh = MakeMat(new Color(0.28f, 0.28f, 0.30f), 0.1f);
            var mPaper = MakeMat(new Color(0.92f, 0.88f, 0.80f), 0.08f);
            var mPaperAlt = MakeMat(new Color(0.84f, 0.80f, 0.71f), 0.08f);
            var mFilter = MakeMat(new Color(0.82f, 0.52f, 0.22f), 0.15f);
            var mCigPaper = MakeMat(new Color(0.93f, 0.92f, 0.88f), 0.08f);
            var mLeather = MakeMat(new Color(0.22f, 0.11f, 0.06f), 0.35f);
            var mLeatherInner = MakeMat(new Color(0.14f, 0.07f, 0.04f), 0.2f);
            var mNightWindow = MakeUnlitMat(new Color(0.05f, 0.11f, 0.24f));

            emberMat = MakeMat(new Color(1f, 0.25f, 0.04f), 0.1f, 0f, new Color(3.2f, 0.65f, 0.08f));

            // ----------------------------------------------------------------- Pokój (kanciapa przy kominku)
            var room = Group("Room", stage);
            Part(PrimitiveType.Cube, "Floor", room, new Vector3(0f, -0.05f, 0f), new Vector3(5.6f, 0.1f, 4.8f), mFloor);
            Part(PrimitiveType.Cube, "Ceiling", room, new Vector3(0f, 3.05f, 0f), new Vector3(5.6f, 0.1f, 4.8f), mWoodDark);
            Part(PrimitiveType.Cube, "BackWall", room, new Vector3(0f, 1.5f, 2.2f), new Vector3(5.6f, 3.1f, 0.12f), mWall);
            Part(PrimitiveType.Cube, "LeftWall", room, new Vector3(-2.6f, 1.5f, 0f), new Vector3(0.12f, 3.1f, 4.8f), mWall);
            Part(PrimitiveType.Cube, "RightWall", room, new Vector3(2.6f, 1.5f, 0f), new Vector3(0.12f, 3.1f, 4.8f), mWall);
            Part(PrimitiveType.Cube, "FrontWall", room, new Vector3(0f, 1.5f, -2.35f), new Vector3(5.6f, 3.1f, 0.12f), mWall);
            Part(PrimitiveType.Cube, "Wainscot", room, new Vector3(0f, 0.48f, 2.12f), new Vector3(5.4f, 0.96f, 0.04f), mWoodDark);
            Part(PrimitiveType.Cube, "Beam", room, new Vector3(0f, 2.85f, 0.4f), new Vector3(5.4f, 0.2f, 0.2f), mWoodDark);

            // Okno z zimnym światłem księżyca (po prawej/tylnej ścianie)
            var win = Group("Window", room, new Vector3(1.55f, 1.72f, 2.11f));
            Part(PrimitiveType.Cube, "Glass", win, Vector3.zero, new Vector3(0.95f, 1.05f, 0.03f), mNightWindow);
            Part(PrimitiveType.Cube, "FT", win, new Vector3(0f, 0.54f, -0.02f), new Vector3(1.06f, 0.08f, 0.06f), mWoodDark);
            Part(PrimitiveType.Cube, "FB", win, new Vector3(0f, -0.54f, -0.02f), new Vector3(1.06f, 0.08f, 0.09f), mWoodDark);
            Part(PrimitiveType.Cube, "FL", win, new Vector3(-0.49f, 0f, -0.02f), new Vector3(0.08f, 1.12f, 0.06f), mWoodDark);
            Part(PrimitiveType.Cube, "FR", win, new Vector3(0.49f, 0f, -0.02f), new Vector3(0.08f, 1.12f, 0.06f), mWoodDark);
            Part(PrimitiveType.Cube, "CV", win, new Vector3(0f, 0f, -0.02f), new Vector3(0.045f, 1.05f, 0.04f), mWoodDark);
            Part(PrimitiveType.Cube, "CH", win, new Vector3(0f, 0f, -0.02f), new Vector3(0.95f, 0.045f, 0.04f), mWoodDark);

            // Kalendarz "24" na tylnej ścianie (wyraźny, dobrze oświetlony do Ujęcia 3!)
            var calMat = MakeTexturedLitMat(CreateCalendarTexture());
            var cal = Group("Calendar", room, new Vector3(0.62f, 1.78f, 2.10f));
            Part(PrimitiveType.Cube, "Back", cal, Vector3.zero, new Vector3(0.48f, 0.62f, 0.025f), mWoodDark);
            var calFace = Part(PrimitiveType.Quad, "Face", cal, new Vector3(0f, 0f, -0.016f), new Vector3(0.44f, 0.58f, 1f), calMat);
            calendarCenter = calFace;

            // ----------------------------------------------------------------- Kominek / piec (Polyart + ogień!)
            var fireplaceRoot = Group("FireplaceArea", stage, new Vector3(-1.55f, 0f, 1.35f));
            fireplaceRoot.localRotation = Quaternion.Euler(0f, 38f, 0f);
            if (assets != null && assets.stovePrefab != null)
            {
                var stove = SpawnPrefab(assets.stovePrefab, fireplaceRoot, Vector3.zero, Quaternion.identity, Vector3.one * 0.72f);
                if (assets.stoveWreathPrefab != null)
                    SpawnPrefab(assets.stoveWreathPrefab, stove.transform, Vector3.zero, Quaternion.identity, Vector3.one);
            }
            if (assets != null && assets.firePrefab != null)
            {
                SpawnPrefab(assets.firePrefab, fireplaceRoot, new Vector3(0f, 0.34f, -0.35f), Quaternion.identity, Vector3.one * 0.65f);
            }
            if (assets != null && assets.sockPrefab != null)
            {
                SpawnPrefab(assets.sockPrefab, fireplaceRoot, new Vector3(0.45f, 1.08f, -0.46f), Quaternion.Euler(0f, 180f, -8f), Vector3.one * 0.34f);
            }

            // Dywan na podłodze + worek Mikołaja w kącie
            if (assets != null && assets.rugPrefab != null)
                SpawnPrefab(assets.rugPrefab, stage, new Vector3(0f, 0.01f, 0.3f), Quaternion.identity, new Vector3(1.4f, 1f, 1.4f));
            if (assets != null && assets.bagPrefab != null)
                SpawnPrefab(assets.bagPrefab, stage, new Vector3(-1.35f, 0f, -0.15f), Quaternion.Euler(0f, 25f, 0f), Vector3.one * 0.36f);

            // ----------------------------------------------------------------- Stół i krzesło (Polyart)
            var desk = Group("Desk", stage, new Vector3(0f, 0f, -0.05f));
            float deskTopY = 0.77f;
            if (assets != null && assets.tablePrefab != null)
            {
                SpawnPrefab(assets.tablePrefab, desk, Vector3.zero, Quaternion.identity, new Vector3(0.95f, 0.90f, 0.62f));
            }
            else
            {
                Part(PrimitiveType.Cube, "Top", desk, new Vector3(0f, 0.74f, 0f), new Vector3(1.95f, 0.07f, 0.90f), mWoodDark);
            }

            if (assets != null && assets.chairPrefab != null)
            {
                SpawnPrefab(assets.chairPrefab, stage, new Vector3(-0.18f, 0f, 0.72f), Quaternion.Euler(0f, 180f, 0f), Vector3.one * 1.05f);
            }

            // ----------------------------------------------------------------- Rekwizyty na biurku (butelki, popielniczka, kubek, świeczka)
            deskBottlesCenter = Group("DeskBottles", desk, new Vector3(-0.52f, deskTopY + 0.10f, -0.05f));
            if (assets != null && assets.bottlePrefab != null)
            {
                SpawnPrefab(assets.bottlePrefab, desk, new Vector3(-0.62f, deskTopY, -0.08f), Quaternion.Euler(0f, 15f, 0f), Vector3.one * 1.15f);
                SpawnPrefab(assets.bottlePrefab, desk, new Vector3(-0.46f, deskTopY + 0.045f, 0.14f), Quaternion.Euler(0f, 42f, 90f), Vector3.one * 1.1f);
                SpawnPrefab(assets.bottlePrefab, stage, new Vector3(-0.98f, 0.045f, -0.58f), Quaternion.Euler(0f, -28f, 90f), Vector3.one * 1.15f);
            }
            if (assets != null && assets.mugPrefab != null)
                SpawnPrefab(assets.mugPrefab, desk, new Vector3(-0.34f, deskTopY, -0.24f), Quaternion.Euler(0f, 35f, 0f), Vector3.one * 1.15f);
            if (assets != null && assets.candlePrefab != null)
                SpawnPrefab(assets.candlePrefab, desk, new Vector3(-0.78f, deskTopY, 0.22f), Quaternion.identity, Vector3.one * 1.35f);

            // Popielniczka z petami
            var ashtray = Group("Ashtray", desk, new Vector3(-0.26f, deskTopY, -0.06f));
            Part(PrimitiveType.Cylinder, "Rim", ashtray, new Vector3(0f, 0.018f, 0f), new Vector3(0.14f, 0.018f, 0.14f), mMetal);
            Part(PrimitiveType.Cylinder, "Ash", ashtray, new Vector3(0f, 0.030f, 0f), new Vector3(0.10f, 0.008f, 0.10f), mAsh);
            Part(PrimitiveType.Cylinder, "Butt1", ashtray, new Vector3(0.02f, 0.039f, 0.01f), new Vector3(0.011f, 0.022f, 0.011f), mFilter)
                .localRotation = Quaternion.Euler(84f, 20f, 0f);
            Part(PrimitiveType.Cylinder, "Butt2", ashtray, new Vector3(-0.02f, 0.039f, -0.01f), new Vector3(0.011f, 0.020f, 0.011f), mCigPaper)
                .localRotation = Quaternion.Euler(85f, -60f, 0f);

            // ----------------------------------------------------------------- PUSTY PORTFEL na biurku (Ujęcie 5!)
            var walletRoot = Group("EmptyWallet", desk, new Vector3(0.06f, deskTopY + 0.006f, -0.22f));
            walletRoot.localRotation = Quaternion.Euler(0f, -18f, 0f);
            // Dolna część otwartego skórzanego portfela
            Part(PrimitiveType.Cube, "WalletBase", walletRoot, new Vector3(0f, 0.006f, 0f), new Vector3(0.20f, 0.012f, 0.12f), mLeather);
            // Wnętrze (pusta przegródka na banknoty + puste sloty na karty!)
            Part(PrimitiveType.Cube, "InnerPocket", walletRoot, new Vector3(0f, 0.013f, 0.006f), new Vector3(0.185f, 0.004f, 0.095f), mLeatherInner);
            Part(PrimitiveType.Cube, "Divider", walletRoot, new Vector3(0f, 0.016f, -0.005f), new Vector3(0.18f, 0.005f, 0.008f), mLeather);
            Part(PrimitiveType.Cube, "Slot1", walletRoot, new Vector3(-0.048f, 0.015f, -0.026f), new Vector3(0.078f, 0.004f, 0.040f), mLeather);
            Part(PrimitiveType.Cube, "Slot2", walletRoot, new Vector3(0.048f, 0.015f, -0.026f), new Vector3(0.078f, 0.004f, 0.040f), mLeather);
            // Pusta zgięta górna klapka portfela (otwarta, żeby było widać pustkę w środku!)
            walletFlap = Group("WalletFlap", walletRoot, new Vector3(0f, 0.012f, 0.058f));
            walletFlap.localRotation = Quaternion.Euler(-118f, 0f, 0f);
            Part(PrimitiveType.Cube, "FlapMesh", walletFlap, new Vector3(0f, 0.005f, -0.055f), new Vector3(0.20f, 0.010f, 0.115f), mLeather);
            Part(PrimitiveType.Cube, "FlapInner", walletFlap, new Vector3(0f, -0.001f, -0.055f), new Vector3(0.185f, 0.004f, 0.10f), mLeatherInner);
            // Pusta kieszonka z napisem "0 ZŁ" / pusta karteczka w przegródce
            var emptyNoteMat = MakeTexturedLitMat(CreateEmptyWalletNoteTexture());
            var emptyNote = Part(PrimitiveType.Quad, "EmptyTag", walletRoot, new Vector3(0.046f, 0.019f, -0.024f), new Vector3(0.068f, 0.036f, 1f), emptyNoteMat);
            emptyNote.localRotation = Quaternion.Euler(90f, 8f, 0f);

            walletCenter = Group("WalletFocus", walletRoot, new Vector3(0f, 0.035f, 0f));
            walletDustPS = BuildWalletDustParticles(walletCenter);

            // ----------------------------------------------------------------- PRZYTŁACZAJĄCY STOS LISTÓW OD DZIECI (Ujęcie 4!)
            var letterMat = MakeTexturedLitMat(CreateEnvelopeTexture());
            var lettersRoot = Group("LettersStack", desk, new Vector3(0.62f, deskTopY, 0.02f));
            lettersBottom = Group("LettersBottom", lettersRoot, new Vector3(0f, 0.08f, 0f));

            var rng = new System.Random(2412);
            int mainCount = 34;
            for (int i = 0; i < mainCount; i++)
            {
                float y = 0.011f + i * 0.022f;
                float leanX = Mathf.Sin(i * 0.20f) * 0.024f;
                float leanZ = Mathf.Cos(i * 0.17f) * 0.018f;
                float yaw = (float)(rng.NextDouble() * 26.0 - 13.0);
                var env = Part(PrimitiveType.Cube, "Letter_" + i, lettersRoot,
                    new Vector3(leanX, y, leanZ), new Vector3(0.25f, 0.019f, 0.17f), i % 3 == 0 ? mPaperAlt : mPaper);
                env.localRotation = Quaternion.Euler(0f, yaw, 0f);
                if (i == mainCount - 1 || i % 3 == 0)
                {
                    var seal = Part(PrimitiveType.Quad, "Seal", env, new Vector3(0f, 0.54f, 0f), new Vector3(0.95f, 0.95f, 1f), letterMat);
                    seal.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }
            }
            lettersTop = Group("LettersTop", lettersRoot, new Vector3(0f, mainCount * 0.022f, 0f));

            // Druga kolumna listów tuż obok
            for (int i = 0; i < 18; i++)
            {
                float y = 0.011f + i * 0.022f;
                float yaw = (float)(rng.NextDouble() * 34.0 - 17.0);
                var env = Part(PrimitiveType.Cube, "LetterB_" + i, lettersRoot,
                    new Vector3(0.24f + Mathf.Sin(i * 0.35f) * 0.014f, y, 0.08f),
                    new Vector3(0.23f, 0.019f, 0.15f), i % 2 == 0 ? mPaper : mPaperAlt);
                env.localRotation = Quaternion.Euler(0f, yaw, 0f);
                if (i == 17)
                {
                    var seal = Part(PrimitiveType.Quad, "Seal", env, new Vector3(0f, 0.54f, 0f), new Vector3(0.95f, 0.95f, 1f), letterMat);
                    seal.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }
            }

            // Rozsypane koperty na biurku
            Vector3[] scattered = { new Vector3(0.30f, deskTopY + 0.008f, -0.22f), new Vector3(0.42f, deskTopY + 0.008f, -0.30f) };
            for (int i = 0; i < scattered.Length; i++)
            {
                var env = Part(PrimitiveType.Cube, "Scattered_" + i, desk, scattered[i], new Vector3(0.22f, 0.014f, 0.15f), mPaper);
                env.localRotation = Quaternion.Euler(0f, -20f + i * 42f, 0f);
                var seal = Part(PrimitiveType.Quad, "Seal", env, new Vector3(0f, 0.55f, 0f), new Vector3(0.95f, 0.95f, 1f), letterMat);
                seal.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

            // ----------------------------------------------------------------- GOTOWY MODEL MIKOŁAJA (Santa_Claus_LW)
            BuildSanta(assets, mFilter, mCigPaper, mDark, mGold);

            // ----------------------------------------------------------------- OŚWIETLENIE NOIR (KONTRAST ZIMNY KSIĘŻYC vs CIEPŁY KOMINEK)
            // 0) Główne ciepłe światło kierunkowe z kierunku kominka i biurka (bez cienia dachu kanciapy — ciepłe światło na twarz, stół i portfel!)
            var keyGo = new GameObject("FireplaceKeyDirectional");
            keyGo.transform.SetParent(stage, false);
            keyGo.transform.rotation = Quaternion.Euler(28f, 38f, 0f);
            fireKeyDirLight = keyGo.AddComponent<Light>();
            fireKeyDirLight.type = LightType.Directional;
            fireKeyDirLight.color = new Color(1.0f, 0.58f, 0.26f);
            fireKeyDirLight.intensity = 1.25f * LightScale;
            fireKeyDirLight.shadows = LightShadows.None;

            // 1) Zimne niebieskie światło księżyca przez okno (Spot Light z miękkimi cieniami na tył i prawą stronę)
            var moonGo = new GameObject("MoonSpotLight");
            moonGo.transform.SetParent(stage, false);
            moonGo.transform.localPosition = new Vector3(1.65f, 2.25f, 1.90f);
            moonGo.transform.LookAt(StageOrigin + new Vector3(0.35f, 1.10f, 0.45f));
            var moonSpot = moonGo.AddComponent<Light>();
            moonSpot.type = LightType.Spot;
            moonSpot.color = new Color(0.28f, 0.58f, 1.0f);
            moonSpot.intensity = 18f * LightScale;
            moonSpot.range = 9f;
            moonSpot.spotAngle = 62f;
            moonSpot.innerSpotAngle = 26f;
            moonSpot.shadows = LightShadows.Soft;
            moonSpot.shadowStrength = 0.8f;
            moonSpot.GetUniversalAdditionalLightData();

            // 2) Ciepłe, migoczące światło kominka (bliskie ciepło przy palenisku)
            var fireGo = new GameObject("FireplaceLight");
            fireGo.transform.SetParent(fireplaceRoot, false);
            fireGo.transform.localPosition = new Vector3(0.28f, 0.95f, -0.95f);
            fireLight = fireGo.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1.0f, 0.46f, 0.14f);
            fireLight.intensity = 14f * LightScale;
            fireLight.range = 7f;
            fireLight.shadows = LightShadows.None;
            fireLight.GetUniversalAdditionalLightData();

            // 3) Ciepła, przygaszona lampka/świeczka nad stołem (twarz Mikołaja, butelki, zegarek, pusty portfel)
            var deskLightGo = new GameObject("DeskWarmLight");
            deskLightGo.transform.SetParent(stage, false);
            deskLightGo.transform.localPosition = new Vector3(-0.22f, 1.32f, -0.52f);
            deskLight = deskLightGo.AddComponent<Light>();
            deskLight.type = LightType.Point;
            deskLight.color = new Color(1.0f, 0.74f, 0.42f);
            deskLight.intensity = 8f * LightScale;
            deskLight.range = 5.5f;
            deskLight.shadows = LightShadows.None;
            deskLight.GetUniversalAdditionalLightData();

            // ----------------------------------------------------------------- KAMERA + URP GLOBAL VOLUME (POST-PROCESSING)
            var camGo = new GameObject("CutsceneCamera");
            camGo.transform.SetParent(stage, false);
            cutsceneCam = camGo.AddComponent<Camera>();
            cutsceneCam.clearFlags = CameraClearFlags.SolidColor;
            cutsceneCam.backgroundColor = new Color(0.02f, 0.025f, 0.04f);
            cutsceneCam.fieldOfView = 38f;
            cutsceneCam.nearClipPlane = 0.04f;
            cutsceneCam.farClipPlane = 25f;
            cutsceneCam.depth = 50f;

            var urpCam = cutsceneCam.GetUniversalAdditionalCameraData();
            urpCam.renderPostProcessing = true;
            urpCam.volumeLayerMask = ~0;

            BuildPostProcessingVolume();
        }

        void BuildSanta(OpeningCutsceneAssets assets, Material mFilter, Material mCigPaper, Material mDark, Material mGold)
        {
            santaRoot = Group("SantaRoot", stage, new Vector3(-0.18f, -0.02f, 0.62f));
            santaRoot.localRotation = Quaternion.Euler(0f, 180f, 0f);

            if (assets != null && assets.santaPrefab != null)
            {
                var inst = SpawnPrefab(assets.santaPrefab, santaRoot, Vector3.zero, Quaternion.identity, Vector3.one * 0.62f);
                var anim = inst.GetComponentInChildren<Animator>();
                if (anim != null && anim.isHuman)
                {
                    boneHips = anim.GetBoneTransform(HumanBodyBones.Hips);
                    boneSpine = anim.GetBoneTransform(HumanBodyBones.Spine);
                    boneChest = anim.GetBoneTransform(HumanBodyBones.Chest);
                    boneNeck = anim.GetBoneTransform(HumanBodyBones.Neck);
                    boneHead = anim.GetBoneTransform(HumanBodyBones.Head);
                    boneLUpLeg = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                    boneLLeg = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                    boneRUpLeg = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                    boneRLeg = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                    boneLArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                    boneLFore = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                    boneLHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
                    boneRArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                    boneRFore = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                    boneRHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
                    anim.enabled = false;

                    // Zapisz bazowe lokalne rotacje T-pose
                    if (boneHips) baseHips = boneHips.localRotation;
                    if (boneSpine) baseSpine = boneSpine.localRotation;
                    if (boneChest) baseChest = boneChest.localRotation;
                    if (boneNeck) baseNeck = boneNeck.localRotation;
                    if (boneHead) baseHead = boneHead.localRotation;
                    if (boneLUpLeg) baseLUpLeg = boneLUpLeg.localRotation;
                    if (boneLLeg) baseLLeg = boneLLeg.localRotation;
                    if (boneRUpLeg) baseRUpLeg = boneRUpLeg.localRotation;
                    if (boneRLeg) baseRLeg = boneRLeg.localRotation;
                    if (boneLArm) baseLArm = boneLArm.localRotation;
                    if (boneLFore) baseLFore = boneLFore.localRotation;
                    if (boneRArm) baseRArm = boneRArm.localRotation;
                    if (boneRFore) baseRFore = boneRFore.localRotation;

                    // Obniż biodra żeby siedział na krześle
                    if (boneHips) boneHips.localPosition += new Vector3(0f, -0.34f, 0.05f);
                }
            }

            // Papieros w prawej dłoni Mikołaja + miękki ParticleSystem dymu
            Transform cigParent = boneRHand != null ? boneRHand : santaRoot;
            cigarette = Group("Cigarette", cigParent, boneRHand != null ? new Vector3(0f, 0.14f, 0.04f) : new Vector3(0.32f, 1.05f, 0.35f));
            cigarette.localRotation = Quaternion.Euler(0f, 0f, 20f);
            float invScale = boneRHand != null ? (1f / 0.62f) : 1f;
            cigarette.localScale = Vector3.one * invScale;
            Part(PrimitiveType.Cylinder, "Filter", cigarette, new Vector3(0f, -0.032f, 0f), new Vector3(0.013f, 0.015f, 0.013f), mFilter);
            Part(PrimitiveType.Cylinder, "Body", cigarette, new Vector3(0f, 0.014f, 0f), new Vector3(0.012f, 0.034f, 0.012f), mCigPaper);
            var ember = Part(PrimitiveType.Cylinder, "Ember", cigarette, new Vector3(0f, 0.052f, 0f), new Vector3(0.0125f, 0.008f, 0.0125f), emberMat);
            cigSmokePS = BuildCigaretteSmokeParticles(ember);

            // Zegarek na lewym nadgarstku Mikołaja z wyraźną tarczą 23:55
            Transform watchParent = boneLFore != null ? boneLFore : santaRoot;
            watchPivot = Group("Watch", watchParent, boneLFore != null ? new Vector3(0f, 0.36f, 0f) : new Vector3(-0.32f, 1.05f, 0.35f));
            watchPivot.localScale = Vector3.one * invScale;
            var watchFaceMat = MakeTexturedLitMat(CreateWatchFaceTexture());
            Part(PrimitiveType.Cylinder, "Strap", watchPivot, Vector3.zero, new Vector3(0.115f, 0.022f, 0.115f), mDark);
            var bezel = Part(PrimitiveType.Cylinder, "Bezel", watchPivot, new Vector3(0f, 0f, -0.052f), new Vector3(0.088f, 0.014f, 0.088f), mGold);
            bezel.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var dial = Part(PrimitiveType.Quad, "Dial", watchPivot, new Vector3(0f, 0f, -0.068f), new Vector3(0.076f, 0.076f, 1f), watchFaceMat);
            dial.localRotation = Quaternion.identity;
        }

        void BuildPostProcessingVolume()
        {
            var volGo = new GameObject("CutscenePostVolume");
            volGo.transform.SetParent(stage, false);
            postVolume = volGo.AddComponent<Volume>();
            postVolume.isGlobal = true;
            postVolume.priority = 100f;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            createdAssets.Add(profile);

            // 1. Delikatny Bloom (żar papierosa, ogień kominka, świeczka)
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 0.85f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.3f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.65f;

            // 2. Wyraźna Vignette (klimat noir/kaca)
            var vig = profile.Add<Vignette>(true);
            vig.intensity.overrideState = true;
            vig.intensity.value = 0.44f;
            vig.smoothness.overrideState = true;
            vig.smoothness.value = 0.45f;
            vig.color.overrideState = true;
            vig.color.value = new Color(0.02f, 0.03f, 0.06f);

            // 3. Depth of Field (Bokeh – rozmyte tło przy zbliżeniach!)
            dof = profile.Add<DepthOfField>(true);
            dof.mode.overrideState = true;
            dof.mode.value = DepthOfFieldMode.Bokeh;
            dof.focusDistance.overrideState = true;
            dof.focusDistance.value = 1.2f;
            dof.focalLength.overrideState = true;
            dof.focalLength.value = 50f;
            dof.aperture.overrideState = true;
            dof.aperture.value = 4.5f;

            // 4. Color Adjustments (lekko obniżona saturacja, filmowy kontrast)
            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = -28f; // komiksowy filtr gry i tak podbija nasycenie
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 14f;
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.15f;

            // 5. Subtelnie chłodne cienie (LiftGammaGain — bez zalewania sceny granatem)
            var lgg = profile.Add<LiftGammaGain>(true);
            lgg.lift.overrideState = true;
            lgg.lift.value = new Vector4(0.98f, 0.99f, 1.02f, -0.01f);

            postVolume.profile = profile;
        }

        // =====================================================================
        // PARTICLE SYSTEM: MIĘKKI DYM Z PAPIEROSA + PYŁEK Z PUSTEGO PORTFELA
        // =====================================================================

        ParticleSystem BuildCigaretteSmokeParticles(Transform parent)
        {
            var go = new GameObject("CigaretteSmokePS");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.5f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.13f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.045f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.78f, 0.82f, 0.88f, 0.24f);
            main.gravityModifier = -0.025f;
            main.maxParticles = 60;

            var emission = ps.emission;
            emission.rateOverTime = 9f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.004f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 4.2f));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.78f, 0.82f, 0.90f), 0f), new GradientColorKey(new Color(0.68f, 0.74f, 0.84f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.32f, 0.15f), new GradientAlphaKey(0.18f, 0.65f), new GradientAlphaKey(0f, 1f) }
            );
            colOverLife.color = grad;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.07f;
            noise.frequency = 0.65f;
            noise.scrollSpeed = 0.2f;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.material = MakeSoftParticleMat(CreateSoftSmokeTexture());
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        ParticleSystem BuildWalletDustParticles(Transform parent)
        {
            var go = new GameObject("WalletDustPS");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 2.0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
            main.startColor = new Color(0.85f, 0.80f, 0.72f, 0.25f);
            main.gravityModifier = -0.015f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0.1f, 8) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.12f, 0.02f, 0.06f);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.88f, 0.84f, 0.75f), 0f), new GradientColorKey(new Color(0.7f, 0.7f, 0.75f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.35f, 0.2f), new GradientAlphaKey(0f, 1f) }
            );
            colOverLife.color = grad;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.material = MakeSoftParticleMat(CreateSoftSmokeTexture());
            return ps;
        }

        // =====================================================================
        // REŻYSERIA 5 UJĘĆ (0–18 s) + ANIMACJA KOŚCI MIKOŁAJA
        // =====================================================================

        void UpdateAnimation(float dt)
        {
            // Migotanie ognia z kominka i świeczki
            float flick = Mathf.Sin(t * 13.7f) * 0.5f + Mathf.Sin(t * 23.1f) * 0.35f + Mathf.Cos(t * 7.3f) * 0.35f;
            if (fireKeyDirLight != null)
                fireKeyDirLight.intensity = (1.22f + flick * 0.14f) * LightScale;
            if (fireLight != null)
                fireLight.intensity = (14.0f + flick * 2.4f) * LightScale;
            if (deskLight != null)
                deskLight.intensity = (8.0f + Mathf.Sin(t * 9.5f) * 0.4f) * LightScale;

            // Fade In (0..0.9s) & Fade Out (16.6..18.0s)
            if (t < 0.9f)
                FadeAlpha = 1f - EaseInOut(t / 0.9f);
            else if (t > 16.6f)
                FadeAlpha = EaseInOut((t - 16.6f) / 1.4f);
            else
                FadeAlpha = 0f;

            // Napisy dopasowane do 5 ujęć
            if (t < 0.4f) Subtitle = null;
            else if (t < 4.0f) Subtitle = "24 grudnia... Głowa pęka po wczorajszej imprezie z elfami...";
            else if (t < 7.0f) Subtitle = "Zaraz... która w ogóle jest godzina?";
            else if (t < 10.0f) Subtitle = "<color=#ff5a4a><b>23:55?! 24 GRUDNIA?! WIGILIA?! TO JUŻ?!</b></color>";
            else if (t < 14.0f) Subtitle = "Cały stos listów od dzieci... a ja nie mam ani jednego prezentu!";
            else if (t < 16.1f) Subtitle = "W portfelu też pusto... ani grosza.";
            else if (t < 17.5f) Subtitle = "<color=#ffd54a>Trudno... trzeba będzie pożyczyć po sąsiedzku.</color>";
            else Subtitle = null;

            // Płynne wyciszenie muzyki przy końcu cutscenki
            float audioFade = 1f - FadeAlpha;
            if (musicSrc != null && PlayerPrefs.GetInt("CC_MenuMusicEnabled", 1) == 1)
                musicSrc.volume = Mathf.Clamp01(PlayerPrefs.GetFloat("CC_MenuMusicVol", 0.6f)) * 0.50f * audioFade;

            // Dźwięki
            if (t >= 1.2f && !sfxInhale) { sfxInhale = true; PlayClip(clipInhale, 0.55f); }
            if (t >= 2.5f && !sfxExhale) { sfxExhale = true; PlayClip(clipExhale, 0.60f); }
            if (t >= 4.4f && !sfxTick1) { sfxTick1 = true; PlayClip(clipTick, 0.70f); }
            if (t >= 5.4f && !sfxTick2) { sfxTick2 = true; PlayClip(clipTick, 0.80f); }
            if (t >= 6.3f && !sfxTick3) { sfxTick3 = true; PlayClip(clipTick, 0.90f); }
            if (t >= 7.10f && !sfxShock) { sfxShock = true; PlayClip(clipShock, 0.92f); }
            if (t >= 14.3f && !sfxSigh) { sfxSigh = true; PlayClip(clipSigh, 0.68f); }

            // ----------------------------------------------------------------- Pozowanie Mikołaja (kości humanoida)
            PoseSanta(dt);

            // Upuszczenie papierosa przy szoku (7.25s)
            if (t >= 7.25f && !cigaretteDropped && cigarette != null)
            {
                cigaretteDropped = true;
                cigarette.SetParent(stage, true);
                cigVel = new Vector3(0.12f, 0.35f, -0.22f);
                cigAngVel = new Vector3(360f, 220f, 300f);
            }
            if (cigaretteDropped && cigarette != null && dt > 0f)
            {
                float deskY = StageOrigin.y + 0.785f;
                if (cigarette.position.y > deskY || cigVel.y > 0f)
                {
                    cigVel.y -= 9.8f * dt;
                    cigarette.position += cigVel * dt;
                    cigarette.Rotate(cigAngVel * dt, Space.Self);
                    if (cigarette.position.y <= deskY)
                    {
                        var p = cigarette.position;
                        p.y = deskY;
                        cigarette.position = p;
                        cigVel = Vector3.zero;
                        cigAngVel = Vector3.zero;
                        cigarette.rotation = Quaternion.Euler(88f, 35f, 0f);
                    }
                }
            }

            // Pyłek z pustego portfela w Ujęciu 5
            if (t >= 14.35f && !walletDustPlayed && walletDustPS != null)
            {
                walletDustPlayed = true;
                walletDustPS.Play();
            }

            // ----------------------------------------------------------------- Reżyseria kamery (5 ujęć)
            UpdateDirectedCamera();
        }

        void PoseSanta(float dt)
        {
            if (boneHips == null) return;

            // Reset do T-pose przed nałożeniem rotacji
            boneHips.localRotation = baseHips;
            if (boneSpine) boneSpine.localRotation = baseSpine;
            if (boneChest) boneChest.localRotation = baseChest;
            if (boneNeck) boneNeck.localRotation = baseNeck;
            if (boneHead) boneHead.localRotation = baseHead;
            if (boneLUpLeg) boneLUpLeg.localRotation = baseLUpLeg;
            if (boneLLeg) boneLLeg.localRotation = baseLLeg;
            if (boneRUpLeg) boneRUpLeg.localRotation = baseRUpLeg;
            if (boneRLeg) boneRLeg.localRotation = baseRLeg;
            if (boneLArm) boneLArm.localRotation = baseLArm;
            if (boneLFore) boneLFore.localRotation = baseLFore;
            if (boneRArm) boneRArm.localRotation = baseRArm;
            if (boneRFore) boneRFore.localRotation = baseRFore;

            Vector3 rAxis = santaRoot.right;
            Vector3 uAxis = santaRoot.up;
            Vector3 fAxis = santaRoot.forward;

            // Siedząca poza nóg
            RotateWorld(boneLUpLeg, rAxis, -88f);
            RotateWorld(boneLLeg, rAxis, 86f);
            RotateWorld(boneRUpLeg, rAxis, -88f);
            RotateWorld(boneRLeg, rAxis, 86f);

            float breathe = Mathf.Sin(t * 2.0f);
            float sway = Mathf.Sin(t * 1.1f) * 2.8f;

            // Wartości animowane
            float slouch = 14f + breathe * 1.5f;
            float headPitch = 20f + Mathf.Sin(t * 1.4f) * 2.5f;
            float headYaw = Mathf.Sin(t * 0.7f) * 4f;
            float emberGlow = 1.0f;

            // Domyślne opuszczenie ramion z T-pose w dół ku biurku
            float rArmDown = 62f, rArmFwd = 28f, rForeBend = 58f;
            float lArmDown = 64f, lArmFwd = 26f, lForeBend = 52f;

            if (t < 4.0f)
            {
                // Ujęcie 1: Kac + zaciągnięcie się papierosem (1.1..2.5s)
                float puff = SmoothWindow(t, 1.0f, 1.6f, 2.2f, 2.9f);
                rArmDown = Mathf.Lerp(62f, 44f, puff);
                rArmFwd = Mathf.Lerp(28f, 62f, puff);
                rForeBend = Mathf.Lerp(58f, 92f, puff);
                headPitch = Mathf.Lerp(headPitch, 8f, puff);
                emberGlow = Mathf.Lerp(1.0f, 3.8f, puff);
            }
            else if (t < 7.0f)
            {
                // Ujęcie 2: Patrzy na zegarek, potem powoli podnosi głowę!
                float liftWatch = EaseInOut(Mathf.Clamp01((t - 4.0f) / 1.1f));
                float raiseHead = EaseInOut(Mathf.Clamp01((t - 5.2f) / 1.5f));
                lArmDown = Mathf.Lerp(64f, 48f, liftWatch);
                lArmFwd = Mathf.Lerp(26f, 58f, liftWatch);
                lForeBend = Mathf.Lerp(52f, 78f, liftWatch);
                headPitch = Mathf.Lerp(24f, -4f, raiseHead);
                headYaw = Mathf.Lerp(-14f, 12f, raiseHead);
                slouch = Mathf.Lerp(14f, 4f, raiseHead);
            }
            else if (t < 14.0f)
            {
                // Ujęcie 3–4: Szok! Wyprostowany, ręce w górze / przy głowie, głowa zwrócona na kalendarz/listy
                float shock = EaseInOut(Mathf.Clamp01((t - 7.0f) / 0.35f));
                slouch = Mathf.Lerp(4f, -6f, shock);
                headPitch = Mathf.Lerp(-4f, -8f, shock);
                headYaw = Mathf.Lerp(12f, -26f, EaseInOut(Mathf.Clamp01((t - 9.5f) / 1.2f)));
                rArmDown = Mathf.Lerp(62f, 18f, shock);
                rArmFwd = Mathf.Lerp(28f, 52f, shock);
                rForeBend = Mathf.Lerp(58f, 95f, shock);
                lArmDown = Mathf.Lerp(48f, 18f, shock);
                lArmFwd = Mathf.Lerp(58f, 52f, shock);
                lForeBend = Mathf.Lerp(78f, 95f, shock);
            }
            else
            {
                // Ujęcie 5: Rezygnacja — pochyla się smutno nad pustym portfelem
                float slump = EaseInOut(Mathf.Clamp01((t - 14.0f) / 1.1f));
                slouch = Mathf.Lerp(-6f, 22f, slump);
                headPitch = Mathf.Lerp(-8f, 34f, slump);
                headYaw = Mathf.Lerp(-26f, 4f, slump);
                rArmDown = Mathf.Lerp(18f, 58f, slump);
                rArmFwd = Mathf.Lerp(52f, 36f, slump);
                lArmDown = Mathf.Lerp(18f, 58f, slump);
                lArmFwd = Mathf.Lerp(52f, 36f, slump);
            }

            // Aplikacja rotacji kręgosłupa, głowy i rąk
            RotateWorld(boneSpine, rAxis, slouch * 0.55f);
            RotateWorld(boneChest, rAxis, slouch * 0.45f);
            RotateWorld(boneChest, fAxis, sway * 0.5f);
            RotateWorld(boneHead, rAxis, headPitch);
            RotateWorld(boneHead, uAxis, headYaw);
            RotateWorld(boneHead, fAxis, sway * 0.6f);

            // Prawe ramię (w T-pose sterczy w +rAxis, więc obrót wokół +fAxis opuszcza je w dół, wokół -uAxis wysuwa do przodu)
            RotateWorld(boneRArm, fAxis, -rArmDown);
            RotateWorld(boneRArm, uAxis, -rArmFwd);
            RotateWorld(boneRFore, uAxis, -rForeBend);

            // Lewe ramię (w T-pose sterczy w -rAxis, więc obrót wokół -fAxis opuszcza je w dół, wokół +uAxis wysuwa do przodu)
            RotateWorld(boneLArm, fAxis, lArmDown);
            RotateWorld(boneLArm, uAxis, lArmFwd);
            RotateWorld(boneLFore, uAxis, lForeBend);

            if (emberMat != null)
                emberMat.SetColor("_EmissionColor", new Color(2.4f, 0.55f, 0.06f) * emberGlow);
        }

        void UpdateDirectedCamera()
        {
            Vector3 headPos = boneHead != null ? boneHead.position + new Vector3(0f, 0.08f, 0f) : StageOrigin + new Vector3(-0.18f, 1.32f, 0.55f);
            Vector3 watchPos = watchPivot != null ? watchPivot.position : StageOrigin + new Vector3(-0.42f, 0.92f, 0.15f);
            Vector3 calPos = calendarCenter != null ? calendarCenter.position : StageOrigin + new Vector3(0.62f, 1.78f, 2.08f);
            Vector3 letBot = lettersBottom != null ? lettersBottom.position : StageOrigin + new Vector3(0.62f, 0.85f, -0.03f);
            Vector3 letTop = lettersTop != null ? lettersTop.position : StageOrigin + new Vector3(0.62f, 1.55f, -0.03f);
            Vector3 walPos = walletCenter != null ? walletCenter.position : StageOrigin + new Vector3(0.06f, 0.81f, -0.27f);
            Vector3 botPos = deskBottlesCenter != null ? deskBottlesCenter.position : StageOrigin + new Vector3(-0.52f, 0.87f, -0.10f);

            Vector3 camPos;
            Vector3 lookTarget;
            float fov;
            float roll = 0f;
            float focusDist;

            if (t < 4.0f)
            {
                // UJĘCIE 1 (0–4s): Zbliżenie na zmęczoną twarz Mikołaja przy biurku i kominku, powolny najazd (EaseInOut)
                float u = EaseInOut(t / 4.0f);
                Vector3 p0 = headPos + new Vector3(0.24f, 0.04f, -1.18f);
                Vector3 p1 = headPos + new Vector3(0.14f, 0.01f, -0.86f);
                camPos = Vector3.Lerp(p0, p1, u);
                lookTarget = headPos + new Vector3(-0.04f, -0.04f, 0f);
                fov = Mathf.Lerp(38f, 34f, u);
                focusDist = Vector3.Distance(camPos, headPos);
            }
            else if (t < 7.0f)
            {
                // UJĘCIE 2 (4–7s): Cięcie na biurko z butelkami, popielniczką i ręką Mikołaja; powolny ruch w górę gdy podnosi głowę
                float u = EaseInOut((t - 4.0f) / 3.0f);
                Vector3 p0 = botPos + new Vector3(0.08f, 0.28f, -0.78f);
                Vector3 p1 = botPos + new Vector3(0.28f, 0.42f, -0.92f);
                camPos = Vector3.Lerp(p0, p1, u);
                lookTarget = Vector3.Lerp(botPos + new Vector3(0.10f, 0.02f, 0.06f), Vector3.Lerp(botPos, headPos, 0.65f), u);
                fov = Mathf.Lerp(38f, 35f, u);
                focusDist = Vector3.Distance(camPos, Vector3.Lerp(botPos, headPos, u * 0.55f));
            }
            else if (t < 10.0f)
            {
                // UJĘCIE 3 (7–10s): Szybki whip pan / dynamiczny zoom na kalendarz "24" + krótkie trzęsienie kamery (camera shake)!
                float whip = EaseOutCubic(Mathf.Clamp01((t - 7.0f) / 0.52f));
                float drift = EaseInOut(Mathf.Clamp01((t - 7.52f) / 2.48f));

                Vector3 pStart = headPos + new Vector3(-0.05f, 0.06f, -1.05f);
                Vector3 pCal = calPos + new Vector3(-0.05f, -0.02f, -1.02f);
                Vector3 pCalClose = calPos + new Vector3(-0.02f, 0f, -0.76f);

                camPos = whip < 1f ? Vector3.Lerp(pStart, pCal, whip) : Vector3.Lerp(pCal, pCalClose, drift);
                lookTarget = Vector3.Lerp(headPos, calPos, whip);
                fov = whip < 1f ? Mathf.Lerp(40f, 34f, whip) : Mathf.Lerp(34f, 30f, drift);

                // Krótkie, mocne trzęsienie kamery w momencie szoku (7.25..8.2s)
                if (t >= 7.20f)
                {
                    float st = t - 7.20f;
                    float amp = Mathf.Exp(-st * 4.8f) * 0.032f;
                    camPos += new Vector3(Mathf.Sin(t * 78f) * amp, Mathf.Cos(t * 92f) * amp * 0.8f, 0f);
                    roll = Mathf.Sin(t * 58f) * amp * 95f;
                }
                focusDist = Vector3.Distance(camPos, calPos);
            }
            else if (t < 14.0f)
            {
                // UJĘCIE 4 (10–14s): Ujęcie z dołu na przytłaczający stos listów (kamera powoli jedzie w górę stosu!)
                float u = EaseInOut((t - 10.0f) / 4.0f);
                Vector3 p0 = letBot + new Vector3(-0.22f, 0.04f, -0.72f);
                Vector3 p1 = letTop + new Vector3(-0.18f, 0.14f, -0.82f);
                camPos = Vector3.Lerp(p0, p1, u);
                lookTarget = Vector3.Lerp(letBot + new Vector3(0.02f, 0.12f, 0f), letTop + new Vector3(0f, -0.05f, 0f), u);
                fov = Mathf.Lerp(40f, 36f, u);
                focusDist = Vector3.Distance(camPos, Vector3.Lerp(letBot, letTop, u));
            }
            else
            {
                // UJĘCIE 5 (14–18s): Zbliżenie na pusty portfel na biurku, chwila ciszy i fade to black
                float u = EaseInOut(Mathf.Clamp01((t - 14.0f) / 3.2f));
                Vector3 p0 = walPos + new Vector3(-0.08f, 0.36f, -0.52f);
                Vector3 p1 = walPos + new Vector3(-0.02f, 0.24f, -0.34f);
                camPos = Vector3.Lerp(p0, p1, u);
                lookTarget = walPos + new Vector3(0f, 0.01f, 0f);
                fov = Mathf.Lerp(34f, 29f, u);
                focusDist = Vector3.Distance(camPos, walPos);
            }

            cutsceneCam.transform.position = camPos;
            cutsceneCam.transform.LookAt(lookTarget, Vector3.up);
            if (Mathf.Abs(roll) > 0.01f)
                cutsceneCam.transform.Rotate(0f, 0f, roll, Space.Self);
            cutsceneCam.fieldOfView = fov;

            // Dynamiczne ostrzenie Depth of Field na obiekt w centrum kadru
            if (dof != null)
                dof.focusDistance.value = Mathf.Max(0.25f, focusDist);
        }

        // =====================================================================
        // PROCEDURALNE TEKSTURY (DYM, ZEGAREK 23:55, KOPERTY, KALENDARZ "24", PORTFEL)
        // =====================================================================

        Texture2D CreateSoftSmokeTexture()
        {
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            Vector2 c = new Vector2(S * 0.5f, S * 0.5f);
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c) / (S * 0.48f);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a); // miękki radialny gradient bez ostrych krawędzi
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            createdAssets.Add(tex);
            return tex;
        }

        Texture2D CreateWatchFaceTexture()
        {
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            Vector2 c = new Vector2(S * 0.5f, S * 0.5f);
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c);
                    Color col = new Color(0.95f, 0.94f, 0.88f, 1f);
                    if (d > 58f) col = new Color(0.76f, 0.58f, 0.16f, 1f);
                    else if (d > 53f) col = new Color(0.14f, 0.11f, 0.08f, 1f);
                    tex.SetPixel(x, y, col);
                }
            }
            for (int h = 0; h < 12; h++)
            {
                float ang = (90f - h * 30f) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                DrawLine(tex, c + dir * 40f, c + dir * 50f, h == 0 ? new Color(0.88f, 0.12f, 0.10f) : new Color(0.12f, 0.12f, 0.14f), h % 3 == 0 ? 3 : 2);
            }
            // 23:55
            float hAng = 93f * Mathf.Deg2Rad;
            DrawLine(tex, c, c + new Vector2(Mathf.Cos(hAng), Mathf.Sin(hAng)) * 28f, new Color(0.08f, 0.08f, 0.1f), 4);
            float mAng = 120f * Mathf.Deg2Rad;
            DrawLine(tex, c, c + new Vector2(Mathf.Cos(mAng), Mathf.Sin(mAng)) * 42f, new Color(0.86f, 0.10f, 0.10f), 3);
            DrawDisc(tex, c, 4.5f, new Color(0.1f, 0.1f, 0.1f));
            tex.Apply();
            createdAssets.Add(tex);
            return tex;
        }

        Texture2D CreateEnvelopeTexture()
        {
            const int W = 128, H = 96;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    bool border = x < 4 || x >= W - 4 || y < 4 || y >= H - 4;
                    Color col = border
                        ? ((x + y) / 8 % 2 == 0 ? new Color(0.80f, 0.16f, 0.16f) : new Color(0.16f, 0.34f, 0.76f))
                        : new Color(0.94f, 0.91f, 0.84f);
                    tex.SetPixel(x, y, col);
                }
            }
            Color line = new Color(0.70f, 0.66f, 0.56f);
            DrawLine(tex, new Vector2(4, H - 4), new Vector2(W * 0.5f, H * 0.44f), line, 2);
            DrawLine(tex, new Vector2(W - 4, H - 4), new Vector2(W * 0.5f, H * 0.44f), line, 2);
            DrawDisc(tex, new Vector2(W * 0.5f, H * 0.44f), 9f, new Color(0.80f, 0.12f, 0.12f));
            Color ink = new Color(0.24f, 0.27f, 0.35f);
            DrawLine(tex, new Vector2(20, 26), new Vector2(82, 26), ink, 2);
            DrawLine(tex, new Vector2(20, 17), new Vector2(68, 17), ink, 2);
            tex.Apply();
            createdAssets.Add(tex);
            return tex;
        }

        Texture2D CreateCalendarTexture()
        {
            const int W = 96, H = 128;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    Color col = y > H - 30 ? new Color(0.76f, 0.10f, 0.10f) : new Color(0.94f, 0.92f, 0.86f);
                    tex.SetPixel(x, y, col);
                }
            }
            Color red = new Color(0.82f, 0.08f, 0.08f);
            // "2"
            DrawLine(tex, new Vector2(16, 78), new Vector2(40, 78), red, 5);
            DrawLine(tex, new Vector2(40, 78), new Vector2(40, 56), red, 5);
            DrawLine(tex, new Vector2(40, 56), new Vector2(16, 56), red, 5);
            DrawLine(tex, new Vector2(16, 56), new Vector2(16, 30), red, 5);
            DrawLine(tex, new Vector2(16, 30), new Vector2(42, 30), red, 5);
            // "4"
            DrawLine(tex, new Vector2(56, 78), new Vector2(56, 52), red, 5);
            DrawLine(tex, new Vector2(56, 52), new Vector2(78, 52), red, 5);
            DrawLine(tex, new Vector2(74, 78), new Vector2(74, 28), red, 5);
            tex.Apply();
            createdAssets.Add(tex);
            return tex;
        }

        Texture2D CreateEmptyWalletNoteTexture()
        {
            const int W = 96, H = 56;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    tex.SetPixel(x, y, new Color(0.86f, 0.82f, 0.70f));

            // Czerwone "0$" na zmiętym paragonie w pustym portfelu
            Color ink = new Color(0.62f, 0.12f, 0.12f);
            // "0"
            DrawLine(tex, new Vector2(22, 42), new Vector2(38, 42), ink, 3);
            DrawLine(tex, new Vector2(38, 42), new Vector2(38, 14), ink, 3);
            DrawLine(tex, new Vector2(38, 14), new Vector2(22, 14), ink, 3);
            DrawLine(tex, new Vector2(22, 14), new Vector2(22, 42), ink, 3);
            // "$"
            DrawLine(tex, new Vector2(56, 44), new Vector2(56, 12), ink, 2);
            DrawLine(tex, new Vector2(64, 40), new Vector2(48, 40), ink, 3);
            DrawLine(tex, new Vector2(48, 40), new Vector2(48, 28), ink, 3);
            DrawLine(tex, new Vector2(48, 28), new Vector2(64, 28), ink, 3);
            DrawLine(tex, new Vector2(64, 28), new Vector2(64, 16), ink, 3);
            DrawLine(tex, new Vector2(64, 16), new Vector2(48, 16), ink, 3);
            tex.Apply();
            createdAssets.Add(tex);
            return tex;
        }

        static void DrawLine(Texture2D tex, Vector2 a, Vector2 b, Color col, int thickness)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(a, b) * 2f);
            int half = thickness / 2;
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, steps == 0 ? 0f : i / (float)steps);
                int cx = Mathf.RoundToInt(p.x), cy = Mathf.RoundToInt(p.y);
                for (int dx = -half; dx <= half; dx++)
                    for (int dy = -half; dy <= half; dy++)
                    {
                        int px = cx + dx, py = cy + dy;
                        if (px >= 0 && px < tex.width && py >= 0 && py < tex.height)
                            tex.SetPixel(px, py, col);
                    }
            }
        }

        static void DrawDisc(Texture2D tex, Vector2 center, float radius, Color col)
        {
            int r = Mathf.CeilToInt(radius);
            int cx = Mathf.RoundToInt(center.x), cy = Mathf.RoundToInt(center.y);
            for (int dx = -r; dx <= r; dx++)
                for (int dy = -r; dy <= r; dy++)
                    if (dx * dx + dy * dy <= radius * radius)
                    {
                        int px = cx + dx, py = cy + dy;
                        if (px >= 0 && px < tex.width && py >= 0 && py < tex.height)
                            tex.SetPixel(px, py, col);
                    }
        }

        // =====================================================================
        // DŹWIĘKI
        // =====================================================================

        void BuildAudio()
        {
            var rng = new System.Random(1337);

            // 1. Zaciągnięcie się papierosem (miękki szum oddechu + delikatny skwierk żaru)
            float lpIn = 0f;
            clipInhale = MakeClip("CutsceneInhale", 0.80f, s =>
            {
                float w = (float)(rng.NextDouble() * 2 - 1);
                lpIn = lpIn * 0.82f + w * 0.18f;
                float sizzle = (rng.NextDouble() > 0.975 ? (float)(rng.NextDouble() * 0.25) : 0f);
                float env = Mathf.Clamp01(s / 0.18f) * Mathf.Clamp01((0.80f - s) / 0.25f);
                return (lpIn * 0.42f + sizzle) * env;
            });

            // 2. Ciężkie, skacowane westchnienie z wydechem dymu
            float lpEx = 0f;
            clipExhale = MakeClip("CutsceneExhale", 1.05f, s =>
            {
                float w = (float)(rng.NextDouble() * 2 - 1);
                lpEx = lpEx * 0.86f + w * 0.14f;
                float f = Mathf.Lerp(138f, 92f, s / 1.05f);
                float groan = (Mathf.Sin(2f * Mathf.PI * f * s) * 0.7f + Mathf.Sin(2f * Mathf.PI * f * 2f * s) * 0.3f) * 0.18f;
                float env = Mathf.Clamp01(s / 0.12f) * Mathf.Clamp01((1.05f - s) / 0.42f);
                return (lpEx * 0.48f + groan) * env;
            });

            // 3. Wyraźne mechaniczne tyknięcie zegarka (podwójny impuls wychwytu + lekki metaliczny pogłos)
            clipTick = MakeClip("CutsceneTick", 0.14f, s =>
            {
                float click1 = Mathf.Sin(2f * Mathf.PI * 2450f * s) * Mathf.Exp(-s * 85f) * 0.50f;
                float click2 = s > 0.018f ? Mathf.Sin(2f * Mathf.PI * 1720f * (s - 0.018f)) * Mathf.Exp(-(s - 0.018f) * 58f) * 0.32f : 0f;
                float body = Mathf.Sin(2f * Mathf.PI * 480f * s) * Mathf.Exp(-s * 42f) * 0.18f;
                return click1 + click2 + body;
            });

            // 4. Dramatyczny akord szoku (spóźniony na Wigilię!): głęboki sub-bas + dysonansowe dzwonki w stylu Main Menu (molowy tryton)
            clipShock = MakeClip("CutsceneShock", 1.45f, s =>
            {
                float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(98f, 52f, Mathf.Clamp01(s / 0.9f)) * s) * Mathf.Exp(-s * 2.4f) * 0.48f;
                float bells =
                    CutsceneBell(s, 0.00f, 293.66f, 2.8f) * 0.28f + // D4
                    CutsceneBell(s, 0.00f, 311.13f, 2.6f) * 0.26f + // Eb4 (napięty półton!)
                    CutsceneBell(s, 0.01f, 415.30f, 2.4f) * 0.26f + // Ab4 (tryton!)
                    CutsceneBell(s, 0.02f, 587.33f, 3.2f) * 0.22f + // D5
                    CutsceneBell(s, 0.03f, 622.25f, 3.0f) * 0.20f;  // Eb5
                float hit = (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-s * 24f) * 0.28f;
                return (sub + bells + hit) * Mathf.Clamp01(s / 0.008f);
            });

            // 5. Zrezygnowane westchnienie nad pustym portfelem + 2 smutne opadające nutki zepsutej pozytywki
            float lpSigh = 0f;
            clipSigh = MakeClip("CutsceneSigh", 1.55f, s =>
            {
                float w = (float)(rng.NextDouble() * 2 - 1);
                lpSigh = lpSigh * 0.88f + w * 0.12f;
                float sighEnv = Mathf.Clamp01(s / 0.14f) * Mathf.Clamp01((1.2f - s) / 0.5f);
                float sigh = (lpSigh * 0.35f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(122f, 78f, Mathf.Clamp01(s / 1.1f)) * s) * 0.12f) * Mathf.Max(0f, sighEnv);
                float sadNotes =
                    CutsceneBell(s, 0.10f, 349.23f, 3.5f) * 0.24f + // F4
                    CutsceneBell(s, 0.55f, 293.66f, 2.4f) * 0.26f;  // D4
                return sigh + sadNotes;
            });

            // 6. Klimatyczna, mroczna muzyka cutscenki (18 s): NIE wesoła — skacowana molowa pozytywka -> napięty puls spóźnienia -> smutny finał
            clipCutsceneMusic = BuildCutsceneMusic(18.0f);
        }

        AudioClip BuildCutsceneMusic(float length)
        {
            const int rate = 44100;
            int n = Mathf.CeilToInt(length * rate);
            var data = new float[n];

            // --- CZĘŚĆ A (0.0 – 6.9 s): Skacowana, melancholijna, lekko rozstrojona pozytywka w D-moll + ciemny basowy dron
            // (Kontrast wobec wesołej pozytywki z Main Menu!)
            float[] sadMelody = { 587.33f, 523.25f, 440.00f, 466.16f, 440.00f, 349.23f, 329.63f, 293.66f }; // D5 C5 A4 Bb4 A4 F4 E4 D4
            float[] sadTimes  = { 0.35f,   1.20f,   2.05f,   2.95f,   3.80f,   4.65f,   5.45f,   6.15f };
            for (int m = 0; m < sadMelody.Length; m++)
            {
                AddBellNote(data, rate, sadTimes[m], 1.8f, sadMelody[m] * 0.996f, 2.8f, 0.17f); // lekkie rozstrojenie na kacu
            }

            // Ciemny dron wiolonczeli / basu pod częścią A (D2 -> Bb1 -> A1)
            AddPadNote(data, rate, 0.0f, 3.6f, 73.42f, 0.24f);  // D2
            AddPadNote(data, rate, 3.2f, 2.2f, 58.27f, 0.22f);  // Bb1
            AddPadNote(data, rate, 5.0f, 2.1f, 55.00f, 0.24f);  // A1

            // --- CZĘŚĆ B (7.3 – 14.0 s): PANIKA! Mikołaj się spóźnił — napięty, tykający molowy puls + nerwowe pizzicato
            float pulseStep = 0.28f;
            float[] panicBass = { 146.83f, 146.83f, 155.56f, 146.83f, 130.81f, 146.83f, 164.81f, 155.56f }; // D3 D3 Eb3 D3 C3 D3 E3 Eb3
            int stepIdx = 0;
            for (float ts = 7.35f; ts < 13.95f; ts += pulseStep)
            {
                float bf = panicBass[stepIdx % panicBass.Length];
                AddPluckBass(data, rate, ts, 0.32f, bf, (stepIdx % 2 == 0) ? 0.24f : 0.16f);
                // Nerwowe, wysokie tyknięcia zegarowe na „i”
                if (stepIdx % 2 == 1)
                    AddBellNote(data, rate, ts, 0.22f, 1174.66f, 22f, 0.09f); // D6
                // Niepokojący molowy akcent co 4 kroki
                if (stepIdx % 4 == 0)
                    AddBellNote(data, rate, ts, 0.9f, (stepIdx % 8 == 0) ? 622.25f : 587.33f, 5.0f, 0.14f); // Eb5 / D5
                stepIdx++;
            }

            // --- CZĘŚĆ C (14.0 – 17.8 s): Pusty portfel — pustka, samotny ciemny bas + 3 smutne akordy pozytywki
            AddPadNote(data, rate, 14.0f, 3.8f, 73.42f, 0.22f); // D2
            AddBellNote(data, rate, 14.25f, 2.0f, 440.00f, 2.2f, 0.15f); // A4
            AddBellNote(data, rate, 15.10f, 2.0f, 349.23f, 2.2f, 0.15f); // F4
            AddBellNote(data, rate, 16.00f, 2.0f, 293.66f, 1.8f, 0.18f); // D4

            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(data[i], -0.95f, 0.95f);
            var clip = AudioClip.Create("CutsceneNoirScore", n, 1, rate, false);
            clip.SetData(data, 0);
            createdAssets.Add(clip);
            return clip;
        }

        static float CutsceneBell(float t, float delay, float freq, float decay)
        {
            float nt = t - delay;
            if (nt < 0f) return 0f;
            float env = Mathf.Min(1f, nt / 0.008f) * Mathf.Exp(-nt * decay);
            return (Mathf.Sin(2f * Mathf.PI * freq * nt) * 0.72f +
                    Mathf.Sin(2f * Mathf.PI * freq * 2f * nt) * 0.20f +
                    Mathf.Sin(2f * Mathf.PI * freq * 3f * nt) * 0.08f) * env;
        }

        static void AddBellNote(float[] data, int rate, float startSec, float durSec, float freq, float decay, float amp)
        {
            int start = Mathf.FloorToInt(startSec * rate);
            int len = Mathf.FloorToInt(durSec * rate);
            for (int j = 0; j < len && start + j < data.Length; j++)
            {
                if (start + j < 0) continue;
                float s = j / (float)rate;
                float env = Mathf.Min(1f, s / 0.008f) * Mathf.Exp(-s * decay);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * s) * 0.72f +
                             Mathf.Sin(2f * Mathf.PI * freq * 2f * s) * 0.20f +
                             Mathf.Sin(2f * Mathf.PI * freq * 3f * s) * 0.08f;
                data[start + j] += tone * env * amp;
            }
        }

        static void AddPadNote(float[] data, int rate, float startSec, float durSec, float freq, float amp)
        {
            int start = Mathf.FloorToInt(startSec * rate);
            int len = Mathf.FloorToInt(durSec * rate);
            for (int j = 0; j < len && start + j < data.Length; j++)
            {
                if (start + j < 0) continue;
                float s = j / (float)rate;
                float env = Mathf.Clamp01(s / 0.45f) * Mathf.Clamp01((durSec - s) / 0.65f);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * s) * 0.72f +
                             Mathf.Sin(2f * Mathf.PI * freq * 2f * s) * 0.22f +
                             Mathf.Sin(2f * Mathf.PI * freq * 3f * s) * 0.06f;
                data[start + j] += tone * env * amp;
            }
        }

        static void AddPluckBass(float[] data, int rate, float startSec, float durSec, float freq, float amp)
        {
            int start = Mathf.FloorToInt(startSec * rate);
            int len = Mathf.FloorToInt(durSec * rate);
            for (int j = 0; j < len && start + j < data.Length; j++)
            {
                if (start + j < 0) continue;
                float s = j / (float)rate;
                float env = Mathf.Min(1f, s / 0.006f) * Mathf.Exp(-s * 12f);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * s) * 0.78f +
                             Mathf.Sin(2f * Mathf.PI * freq * 2f * s) * 0.22f;
                data[start + j] += tone * env * amp;
            }
        }

        AudioClip MakeClip(string name, float length, Func<float, float> wave)
        {
            const int rate = 44100;
            int n = Mathf.CeilToInt(length * rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(wave(i / (float)rate), -0.95f, 0.95f);
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            createdAssets.Add(clip);
            return clip;
        }

        void PlayClip(AudioClip clip, float vol)
        {
            float v = vol * Sfx.MasterVolume;
            if (audioSrc != null && clip != null && v > 0.001f) audioSrc.PlayOneShot(clip, v);
        }

        // =====================================================================
        // POMOCNICZE
        // =====================================================================

        static float EaseInOut(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        static float EaseOutCubic(float x)
        {
            x = Mathf.Clamp01(x);
            float inv = 1f - x;
            return 1f - inv * inv * inv;
        }

        static float SmoothWindow(float time, float inStart, float inEnd, float outStart, float outEnd)
        {
            if (time <= inStart || time >= outEnd) return 0f;
            if (time < inEnd) return EaseInOut((time - inStart) / (inEnd - inStart));
            if (time > outStart) return 1f - EaseInOut((time - outStart) / (outEnd - outStart));
            return 1f;
        }

        static void RotateWorld(Transform tr, Vector3 worldAxis, float degrees)
        {
            if (tr != null) tr.Rotate(worldAxis, degrees, Space.World);
        }

        static GameObject SpawnPrefab(GameObject prefab, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            var go = Instantiate(prefab, parent);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            // Wyłącz kolizje/fizykę w rekwizytach cutscenki, żeby nic się nie rozbijało
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) Destroy(col);
            return go;
        }

        static Transform Group(string name, Transform parent, Vector3 localPos = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        static Transform Part(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        Material MakeMat(Color c, float smooth = 0.2f, float metal = 0f, Color? emission = null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            m.SetColor("_BaseColor", c);
            m.SetColor("_Color", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            createdAssets.Add(m);
            return m;
        }

        Material MakeUnlitMat(Color c)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var m = new Material(shader);
            m.SetColor("_BaseColor", c);
            m.SetColor("_Color", c);
            createdAssets.Add(m);
            return m;
        }

        Material MakeTexturedLitMat(Texture2D tex)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_MainTex", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.15f);
            createdAssets.Add(m);
            return m;
        }

        Material MakeSoftParticleMat(Texture2D tex)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            var m = new Material(shader);
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_MainTex", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            createdAssets.Add(m);
            return m;
        }
    }
}
