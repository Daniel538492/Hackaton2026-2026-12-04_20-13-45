using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SantaHeist
{
    /// Animacja otwierająca grę: gruby, skacowany Mikołaj siedzi w swojej kanciapie,
    /// pali papierosa, nagle patrzy na zegarek, dostaje szoku, że to już Wigilia,
    /// a obok niego stoi wielki stos nieprzeczytanych listów od dzieci.
    public class OpeningCutscene : MonoBehaviour
    {
        static readonly Vector3 StageOrigin = new Vector3(0f, -120f, 0f);
        const float Duration = 11.4f;

        public bool IsFinished { get; private set; }
        public string Subtitle { get; private set; }
        public float FadeAlpha { get; private set; } = 1f;
        public float Elapsed => t;

        Transform stage;
        Camera cutsceneCam;
        Camera disabledPlayerCam;
        AudioSource audioSrc;

        // Mikołaj – części do animacji
        Transform santaRoot;
        Transform torso;
        Transform belly;
        Transform head;
        Transform hat;
        Transform leftEyelid, rightEyelid;
        Transform leftBrow, rightBrow;
        Transform leftPupil, rightPupil;
        Transform mouth;
        Transform rightArmPivot, rightForearmPivot;
        Transform leftArmPivot, leftForearmPivot;
        Transform watchPivot;

        // Papieros, żar i dym
        Transform cigarette;
        Renderer emberRenderer;
        Material emberMat;
        bool cigaretteDropped;
        Vector3 cigVel;
        Vector3 cigAngularVel;

        // Rekwizyty do poruszenia w panice
        Transform lampPivot;
        Light lampLight;
        Transform letterStackTop;
        Transform bottleToTip;

        // Dym z papierosa i z ust
        class SmokePuff
        {
            public Transform tr;
            public Renderer rend;
            public Material mat;
            public Vector3 vel;
            public float age;
            public float life;
            public float startScale;
            public float endScale;
        }
        readonly List<SmokePuff> puffs = new List<SmokePuff>();
        readonly List<UnityEngine.Object> createdAssets = new List<UnityEngine.Object>();
        float smokeTimer;
        bool exhaleSpawned;

        // Dźwięki i zdarzenia czasowe
        float t;
        bool sfxInhale, sfxExhale, sfxTick1, sfxTick2, sfxShock, sfxChair;
        AudioClip clipInhale, clipExhale, clipTick, clipShock, clipChair;

        // Pozycje bazowe
        Vector3 santaBasePos;
        Vector3 watchWorldPos;
        Vector3 lettersWorldPos;
        Vector3 faceWorldPos;

        // Zapisane ustawienia oświetlenia sceny (przywracane po cutscence)
        Color savedAmbient;
        bool savedFog;
        bool savedRenderState;

        public void Begin(Camera playerCamera)
        {
            disabledPlayerCam = playerCamera;
            if (disabledPlayerCam != null) disabledPlayerCam.enabled = false;

            savedAmbient = RenderSettings.ambientLight;
            savedFog = RenderSettings.fog;
            savedRenderState = true;
            RenderSettings.ambientLight = new Color(0.28f, 0.25f, 0.23f);
            RenderSettings.fog = false;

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
            UpdateSmoke(dt);

            if (t >= Duration)
                Finish();
        }

        void Finish()
        {
            if (IsFinished) return;
            IsFinished = true;
            FadeAlpha = 0f;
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
            puffs.Clear();
        }

        // =====================================================================
        // BUDOWA SCENY KANCIAPY I MIKOŁAJA
        // =====================================================================

        void BuildStage()
        {
            stage = new GameObject("OpeningCutsceneStage").transform;
            stage.position = StageOrigin;

            audioSrc = stage.gameObject.AddComponent<AudioSource>();
            audioSrc.spatialBlend = 0f;
            audioSrc.volume = 0.7f;

            // Materiały
            var mFloor = MakeMat(new Color(0.26f, 0.17f, 0.11f), 0.15f);
            var mWall = MakeMat(new Color(0.48f, 0.45f, 0.36f), 0.08f);
            var mWallDark = MakeMat(new Color(0.32f, 0.28f, 0.22f), 0.1f);
            var mCeiling = MakeMat(new Color(0.28f, 0.25f, 0.21f), 0.05f);
            var mWood = MakeMat(new Color(0.36f, 0.21f, 0.11f), 0.2f);
            var mWoodDark = MakeMat(new Color(0.22f, 0.13f, 0.07f), 0.15f);
            var mRed = MakeMat(new Color(0.76f, 0.10f, 0.10f), 0.18f);
            var mRedDark = MakeMat(new Color(0.50f, 0.06f, 0.06f), 0.15f);
            var mWhiteFur = MakeMat(new Color(0.92f, 0.90f, 0.85f), 0.05f);
            var mBeard = MakeMat(new Color(0.90f, 0.89f, 0.86f), 0.05f);
            var mSkin = MakeMat(new Color(0.92f, 0.72f, 0.60f), 0.2f);
            var mNose = MakeMat(new Color(0.88f, 0.42f, 0.38f), 0.35f); // zaczerwieniony nos na kacu
            var mEyeBag = MakeMat(new Color(0.45f, 0.36f, 0.46f), 0.1f); // cienie pod oczami
            var mEyeWhite = MakeMat(new Color(0.96f, 0.92f, 0.88f), 0.4f); // lekko przekrwione białka
            var mDark = MakeMat(new Color(0.08f, 0.08f, 0.09f), 0.35f);
            var mGold = MakeMat(new Color(0.95f, 0.76f, 0.22f), 0.7f, 0.85f);
            var mMetal = MakeMat(new Color(0.62f, 0.64f, 0.68f), 0.65f, 0.8f);
            var mBottleGreen = MakeMat(new Color(0.12f, 0.36f, 0.16f), 0.88f, 0.1f);
            var mBottleAmber = MakeMat(new Color(0.48f, 0.24f, 0.06f), 0.85f, 0.1f);
            var mLabel = MakeMat(new Color(0.88f, 0.82f, 0.66f), 0.1f);
            var mAsh = MakeMat(new Color(0.32f, 0.32f, 0.34f), 0.1f);
            var mPaper = MakeMat(new Color(0.95f, 0.92f, 0.84f), 0.08f);
            var mPaperAlt = MakeMat(new Color(0.90f, 0.87f, 0.78f), 0.08f);
            var mFilter = MakeMat(new Color(0.84f, 0.56f, 0.24f), 0.15f);
            var mCigPaper = MakeMat(new Color(0.95f, 0.94f, 0.91f), 0.08f);
            var mNightWindow = MakeUnlitMat(new Color(0.06f, 0.10f, 0.22f));
            var mLampShade = MakeMat(new Color(0.18f, 0.30f, 0.20f), 0.45f, 0.3f);
            var mBulb = MakeMat(new Color(1f, 0.90f, 0.65f), 0.2f, 0f, new Color(1.6f, 1.25f, 0.7f));
            var mSack = MakeMat(new Color(0.56f, 0.42f, 0.24f), 0.05f);

            emberMat = MakeMat(new Color(0.95f, 0.25f, 0.05f), 0.1f, 0f, new Color(1.4f, 0.35f, 0.05f));

            // ----------------------------------------------------------------- Kanciapa (pokój 4.6 x 4.0 x 2.7 m)
            var room = Group("Room", stage);
            Part(PrimitiveType.Cube, "Floor", room, new Vector3(0f, -0.05f, 0f), new Vector3(4.8f, 0.1f, 4.2f), mFloor);
            Part(PrimitiveType.Cube, "Ceiling", room, new Vector3(0f, 2.75f, 0f), new Vector3(4.8f, 0.1f, 4.2f), mCeiling);
            Part(PrimitiveType.Cube, "BackWall", room, new Vector3(0f, 1.35f, 2.0f), new Vector3(4.8f, 2.8f, 0.12f), mWall);
            Part(PrimitiveType.Cube, "LeftWall", room, new Vector3(-2.35f, 1.35f, 0f), new Vector3(0.12f, 2.8f, 4.2f), mWallDark);
            Part(PrimitiveType.Cube, "RightWall", room, new Vector3(2.35f, 1.35f, 0f), new Vector3(0.12f, 2.8f, 4.2f), mWallDark);
            Part(PrimitiveType.Cube, "FrontWall", room, new Vector3(0f, 1.35f, -2.05f), new Vector3(4.8f, 2.8f, 0.12f), mWallDark);

            // Boazeria i belka sufitowa
            Part(PrimitiveType.Cube, "Wainscot", room, new Vector3(0f, 0.45f, 1.92f), new Vector3(4.6f, 0.9f, 0.04f), mWoodDark);
            Part(PrimitiveType.Cube, "Beam", room, new Vector3(0f, 2.58f, 0.4f), new Vector3(4.6f, 0.18f, 0.18f), mWoodDark);

            // Małe okno zimowe na tylnej ścianie po lewej
            var win = Group("Window", room, new Vector3(-1.25f, 1.68f, 1.92f));
            Part(PrimitiveType.Cube, "Glass", win, Vector3.zero, new Vector3(0.85f, 0.85f, 0.03f), mNightWindow);
            Part(PrimitiveType.Cube, "FrameT", win, new Vector3(0f, 0.45f, -0.02f), new Vector3(0.95f, 0.07f, 0.06f), mWoodDark);
            Part(PrimitiveType.Cube, "FrameB", win, new Vector3(0f, -0.45f, -0.02f), new Vector3(0.95f, 0.07f, 0.08f), mWoodDark);
            Part(PrimitiveType.Cube, "FrameL", win, new Vector3(-0.44f, 0f, -0.02f), new Vector3(0.07f, 0.95f, 0.06f), mWoodDark);
            Part(PrimitiveType.Cube, "FrameR", win, new Vector3(0.44f, 0f, -0.02f), new Vector3(0.07f, 0.95f, 0.06f), mWoodDark);
            Part(PrimitiveType.Cube, "CrossV", win, new Vector3(0f, 0f, -0.02f), new Vector3(0.04f, 0.85f, 0.04f), mWoodDark);
            Part(PrimitiveType.Cube, "CrossH", win, new Vector3(0f, 0f, -0.02f), new Vector3(0.85f, 0.04f, 0.04f), mWoodDark);

            // Kalendarz na ścianie "24" (Grudzień) po prawej
            var calMat = MakeTexturedMat(CreateCalendarTexture());
            var cal = Group("Calendar", room, new Vector3(1.18f, 1.72f, 1.92f));
            Part(PrimitiveType.Cube, "Back", cal, new Vector3(0f, 0f, 0f), new Vector3(0.44f, 0.56f, 0.02f), mWoodDark);
            var calFace = Part(PrimitiveType.Quad, "Face", cal, new Vector3(0f, 0f, -0.015f), new Vector3(0.40f, 0.52f, 1f), calMat);
            calFace.localRotation = Quaternion.identity;

            // Wisząca lampa nad stołem
            lampPivot = Group("LampPivot", room, new Vector3(0f, 2.68f, 0.15f));
            Part(PrimitiveType.Cylinder, "Cord", lampPivot, new Vector3(0f, -0.28f, 0f), new Vector3(0.015f, 0.28f, 0.015f), mDark);
            Part(PrimitiveType.Cylinder, "Shade", lampPivot, new Vector3(0f, -0.56f, 0f), new Vector3(0.38f, 0.07f, 0.38f), mLampShade);
            Part(PrimitiveType.Sphere, "Bulb", lampPivot, new Vector3(0f, -0.62f, 0f), new Vector3(0.11f, 0.11f, 0.11f), mBulb);

            var lampLightGo = new GameObject("LampLight");
            lampLightGo.transform.SetParent(lampPivot, false);
            lampLightGo.transform.localPosition = new Vector3(0f, -0.78f, -0.22f);
            lampLight = lampLightGo.AddComponent<Light>();
            lampLight.type = LightType.Point;
            lampLight.color = new Color(1f, 0.84f, 0.60f);
            lampLight.intensity = 9.5f;
            lampLight.range = 10f;
            lampLight.shadows = LightShadows.None;

            // Delikatne światło księżyca z okna + ciepłe doświetlenie twarzy i stosu listów
            var moonFill = new GameObject("WindowLight").AddComponent<Light>();
            moonFill.transform.SetParent(room, false);
            moonFill.transform.localPosition = new Vector3(-1.2f, 1.6f, 1.35f);
            moonFill.type = LightType.Point;
            moonFill.color = new Color(0.45f, 0.65f, 1f);
            moonFill.intensity = 3.5f;
            moonFill.range = 6.5f;

            var frontFill = new GameObject("FrontFill").AddComponent<Light>();
            frontFill.transform.SetParent(room, false);
            frontFill.transform.localPosition = new Vector3(0.25f, 1.55f, -1.25f);
            frontFill.type = LightType.Point;
            frontFill.color = new Color(1f, 0.90f, 0.76f);
            frontFill.intensity = 6.5f;
            frontFill.range = 8f;

            // ----------------------------------------------------------------- Biurko i krzesło
            var desk = Group("Desk", stage, new Vector3(0f, 0f, -0.05f));
            Part(PrimitiveType.Cube, "Top", desk, new Vector3(0f, 0.76f, 0f), new Vector3(1.95f, 0.07f, 0.88f), mWood);
            Part(PrimitiveType.Cube, "LegFL", desk, new Vector3(-0.88f, 0.37f, -0.36f), new Vector3(0.08f, 0.74f, 0.08f), mWoodDark);
            Part(PrimitiveType.Cube, "LegFR", desk, new Vector3(0.88f, 0.37f, -0.36f), new Vector3(0.08f, 0.74f, 0.08f), mWoodDark);
            Part(PrimitiveType.Cube, "LegBL", desk, new Vector3(-0.88f, 0.37f, 0.36f), new Vector3(0.08f, 0.74f, 0.08f), mWoodDark);
            Part(PrimitiveType.Cube, "LegBR", desk, new Vector3(0.88f, 0.37f, 0.36f), new Vector3(0.08f, 0.74f, 0.08f), mWoodDark);

            // Krzesło Mikołaja (za biurkiem, Z = +0.62)
            var chair = Group("Chair", stage, new Vector3(-0.18f, 0f, 0.68f));
            Part(PrimitiveType.Cube, "Seat", chair, new Vector3(0f, 0.46f, 0f), new Vector3(0.68f, 0.07f, 0.60f), mWoodDark);
            Part(PrimitiveType.Cube, "Back", chair, new Vector3(0f, 0.86f, 0.28f), new Vector3(0.66f, 0.76f, 0.06f), mWoodDark);
            Part(PrimitiveType.Cube, "CL1", chair, new Vector3(-0.28f, 0.22f, -0.24f), new Vector3(0.06f, 0.44f, 0.06f), mWoodDark);
            Part(PrimitiveType.Cube, "CL2", chair, new Vector3(0.28f, 0.22f, -0.24f), new Vector3(0.06f, 0.44f, 0.06f), mWoodDark);
            Part(PrimitiveType.Cube, "CL3", chair, new Vector3(-0.28f, 0.22f, 0.24f), new Vector3(0.06f, 0.44f, 0.06f), mWoodDark);
            Part(PrimitiveType.Cube, "CL4", chair, new Vector3(0.28f, 0.22f, 0.24f), new Vector3(0.06f, 0.44f, 0.06f), mWoodDark);

            // Rekwizyty kaca na biurku: popielniczka, puste butelki, kubek
            var ashtray = Group("Ashtray", desk, new Vector3(-0.34f, 0.80f, -0.14f));
            Part(PrimitiveType.Cylinder, "Rim", ashtray, new Vector3(0f, 0.02f, 0f), new Vector3(0.15f, 0.02f, 0.15f), mMetal);
            Part(PrimitiveType.Cylinder, "Ash", ashtray, new Vector3(0f, 0.032f, 0f), new Vector3(0.11f, 0.01f, 0.11f), mAsh);
            // Pety w popielniczce
            var butt1 = Part(PrimitiveType.Cylinder, "Butt1", ashtray, new Vector3(0.02f, 0.042f, 0.01f), new Vector3(0.012f, 0.025f, 0.012f), mFilter);
            butt1.localRotation = Quaternion.Euler(82f, 25f, 0f);
            var butt2 = Part(PrimitiveType.Cylinder, "Butt2", ashtray, new Vector3(-0.025f, 0.042f, -0.01f), new Vector3(0.012f, 0.022f, 0.012f), mCigPaper);
            butt2.localRotation = Quaternion.Euler(85f, -55f, 0f);

            // Butelki po imprezie
            bottleToTip = BuildBottle("BottleStanding", desk, new Vector3(-0.68f, 0.795f, -0.10f), mBottleGreen, mLabel);
            var b2 = BuildBottle("BottleLaying", desk, new Vector3(-0.56f, 0.835f, 0.12f), mBottleAmber, mLabel);
            b2.localRotation = Quaternion.Euler(0f, 38f, 90f);
            var b3 = BuildBottle("BottleFloor", stage, new Vector3(-0.92f, 0.04f, -0.62f), mBottleGreen, mLabel);
            b3.localRotation = Quaternion.Euler(0f, -24f, 90f);

            // Kubek z kawą
            var mug = Group("Mug", desk, new Vector3(-0.04f, 0.80f, -0.22f));
            Part(PrimitiveType.Cylinder, "Body", mug, new Vector3(0f, 0.055f, 0f), new Vector3(0.09f, 0.055f, 0.09f), mWhiteFur);
            Part(PrimitiveType.Cylinder, "Coffee", mug, new Vector3(0f, 0.102f, 0f), new Vector3(0.075f, 0.01f, 0.075f), mWoodDark);

            // Worek Mikołaja rzucony w kącie obok krzesła
            var sack = Group("SackProp", stage, new Vector3(-1.12f, 0.25f, 0.65f));
            Part(PrimitiveType.Sphere, "Bag", sack, Vector3.zero, new Vector3(0.50f, 0.48f, 0.42f), mSack);
            Part(PrimitiveType.Cylinder, "Neck", sack, new Vector3(0f, 0.24f, 0f), new Vector3(0.16f, 0.08f, 0.16f), mSack);

            // ----------------------------------------------------------------- WIELKI STOS LISTÓW OD DZIECI (po prawej od Mikołaja!)
            var letterMat = MakeTexturedMat(CreateEnvelopeTexture());
            var lettersRoot = Group("LettersStack", desk, new Vector3(0.68f, 0.795f, 0.04f));
            lettersWorldPos = lettersRoot.position + new Vector3(0f, 0.34f, 0f);

            var rng = new System.Random(2412);
            // Główna wysoka wieża kopert (26 listów!)
            int mainCount = 26;
            for (int i = 0; i < mainCount; i++)
            {
                float y = 0.012f + i * 0.024f;
                float leanX = Mathf.Sin(i * 0.22f) * 0.025f;
                float leanZ = Mathf.Cos(i * 0.19f) * 0.02f;
                float yaw = (float)(rng.NextDouble() * 28.0 - 14.0);
                var mat = (i % 3 == 0) ? mPaperAlt : mPaper;

                Transform parent = (i >= mainCount - 6)
                    ? (letterStackTop ?? (letterStackTop = Group("TopLetters", lettersRoot, new Vector3(0f, y, 0f))))
                    : lettersRoot;

                Vector3 localP = (parent == letterStackTop)
                    ? new Vector3(leanX, (i - (mainCount - 6)) * 0.024f, leanZ)
                    : new Vector3(leanX, y, leanZ);

                var env = Part(PrimitiveType.Cube, "Letter_" + i, parent, localP, new Vector3(0.24f, 0.020f, 0.16f), mat);
                env.localRotation = Quaternion.Euler(0f, yaw, 0f);

                // Górna naklejka z kopertą i czerwoną pieczęcią na co drugim liście i na samej górze
                if (i == mainCount - 1 || i % 4 == 0)
                {
                    var topFace = Part(PrimitiveType.Quad, "Seal", env, new Vector3(0f, 0.52f, 0f), new Vector3(0.95f, 0.95f, 1f), letterMat);
                    topFace.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }
            }

            // Druga mniejsza kupka listów tuż obok
            for (int i = 0; i < 14; i++)
            {
                float y = 0.012f + i * 0.024f;
                float yaw = (float)(rng.NextDouble() * 34.0 - 17.0);
                var env = Part(PrimitiveType.Cube, "LetterB_" + i, lettersRoot,
                    new Vector3(0.23f + Mathf.Sin(i * 0.4f) * 0.015f, y, 0.10f),
                    new Vector3(0.22f, 0.020f, 0.15f), i % 2 == 0 ? mPaper : mPaperAlt);
                env.localRotation = Quaternion.Euler(0f, yaw, 0f);
                if (i == 13)
                {
                    var topFace = Part(PrimitiveType.Quad, "Seal", env, new Vector3(0f, 0.52f, 0f), new Vector3(0.95f, 0.95f, 1f), letterMat);
                    topFace.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }
            }

            // Kilka rozsypanych listów na biurku i podłodze
            Vector3[] scattered =
            {
                new Vector3(0.22f, 0.805f, -0.22f),
                new Vector3(0.34f, 0.805f, -0.28f),
                new Vector3(0.74f, 0.805f, -0.26f),
            };
            for (int i = 0; i < scattered.Length; i++)
            {
                var env = Part(PrimitiveType.Cube, "Scattered_" + i, desk, scattered[i], new Vector3(0.22f, 0.016f, 0.15f), mPaper);
                env.localRotation = Quaternion.Euler(0f, -25f + i * 37f, 0f);
                var topFace = Part(PrimitiveType.Quad, "Seal", env, new Vector3(0f, 0.54f, 0f), new Vector3(0.95f, 0.95f, 1f), letterMat);
                topFace.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

            // Skrzynka pełna listów na podłodze obok biurka
            var crate = Group("LettersCrate", stage, new Vector3(1.18f, 0f, 0.25f));
            Part(PrimitiveType.Cube, "Box", crate, new Vector3(0f, 0.22f, 0f), new Vector3(0.52f, 0.44f, 0.42f), mWood);
            for (int i = 0; i < 8; i++)
            {
                var env = Part(PrimitiveType.Cube, "CrateLetter_" + i, crate,
                    new Vector3(-0.15f + i * 0.043f, 0.46f, (i % 2 == 0 ? -0.04f : 0.05f)),
                    new Vector3(0.02f, 0.22f, 0.24f), i % 2 == 0 ? mPaper : mPaperAlt);
                env.localRotation = Quaternion.Euler(0f, 0f, -15f + i * 4f);
            }

            // ----------------------------------------------------------------- GRUBY SKACOWANY MIKOŁAJ
            santaRoot = Group("Santa", stage, new Vector3(-0.18f, 0.48f, 0.55f));
            santaBasePos = santaRoot.localPosition;
            // Mikołaj patrzy w stronę kamery (-Z)
            santaRoot.localRotation = Quaternion.Euler(0f, 180f, 0f);

            // Nogi (siedzi za biurkiem)
            Part(PrimitiveType.Capsule, "LeftLeg", santaRoot, new Vector3(-0.19f, -0.10f, 0.18f), new Vector3(0.22f, 0.26f, 0.22f), mRedDark)
                .localRotation = Quaternion.Euler(78f, 0f, 0f);
            Part(PrimitiveType.Capsule, "RightLeg", santaRoot, new Vector3(0.19f, -0.10f, 0.18f), new Vector3(0.22f, 0.26f, 0.22f), mRedDark)
                .localRotation = Quaternion.Euler(78f, 0f, 0f);

            // Tułów + wielki brzuch!
            torso = Group("Torso", santaRoot, new Vector3(0f, 0.05f, 0f));
            Part(PrimitiveType.Capsule, "Chest", torso, new Vector3(0f, 0.34f, 0f), new Vector3(0.66f, 0.44f, 0.56f), mRed);

            // Wielki wystający brzuch Mikołaja
            belly = Group("Belly", torso, new Vector3(0f, 0.22f, 0.18f));
            Part(PrimitiveType.Sphere, "BellySphere", belly, Vector3.zero, new Vector3(0.74f, 0.58f, 0.58f), mRed);
            // Biały pas futerka z przodu i na dole
            Part(PrimitiveType.Cube, "FrontTrim", belly, new Vector3(0f, 0.02f, 0.27f), new Vector3(0.10f, 0.50f, 0.06f), mWhiteFur);
            // Czarny pas ze złotą klamrą opinający brzuch
            Part(PrimitiveType.Cylinder, "Belt", belly, new Vector3(0f, -0.05f, -0.04f), new Vector3(0.76f, 0.055f, 0.62f), mDark);
            Part(PrimitiveType.Cube, "Buckle", belly, new Vector3(0f, -0.05f, 0.28f), new Vector3(0.15f, 0.13f, 0.05f), mGold);
            Part(PrimitiveType.Cube, "BuckleHole", belly, new Vector3(0f, -0.05f, 0.295f), new Vector3(0.08f, 0.07f, 0.03f), mDark);

            // Kołnierz futerkowy
            Part(PrimitiveType.Cylinder, "Collar", torso, new Vector3(0f, 0.68f, 0.02f), new Vector3(0.46f, 0.06f, 0.44f), mWhiteFur);

            // Głowa
            head = Group("Head", torso, new Vector3(0f, 0.86f, 0.04f));
            Part(PrimitiveType.Sphere, "Skull", head, Vector3.zero, new Vector3(0.36f, 0.37f, 0.35f), mSkin);

            // Czerwony, spuchnięty nos
            Part(PrimitiveType.Sphere, "Nose", head, new Vector3(0f, -0.01f, 0.185f), new Vector3(0.085f, 0.068f, 0.075f), mNose);

            // Wielka krzaczasta broda + wąsy
            Part(PrimitiveType.Sphere, "BeardMain", head, new Vector3(0f, -0.15f, 0.12f), new Vector3(0.34f, 0.27f, 0.24f), mBeard);
            Part(PrimitiveType.Sphere, "BeardTip", head, new Vector3(0f, -0.26f, 0.14f), new Vector3(0.24f, 0.18f, 0.17f), mBeard);
            Part(PrimitiveType.Sphere, "BeardSideL", head, new Vector3(-0.14f, -0.08f, 0.10f), new Vector3(0.14f, 0.18f, 0.16f), mBeard);
            Part(PrimitiveType.Sphere, "BeardSideR", head, new Vector3(0.14f, -0.08f, 0.10f), new Vector3(0.14f, 0.18f, 0.16f), mBeard);
            var mustL = Part(PrimitiveType.Sphere, "MustacheL", head, new Vector3(-0.065f, -0.055f, 0.175f), new Vector3(0.14f, 0.065f, 0.07f), mBeard);
            mustL.localRotation = Quaternion.Euler(0f, 0f, 16f);
            var mustR = Part(PrimitiveType.Sphere, "MustacheR", head, new Vector3(0.065f, -0.055f, 0.175f), new Vector3(0.14f, 0.065f, 0.07f), mBeard);
            mustR.localRotation = Quaternion.Euler(0f, 0f, -16f);

            // Usta (otwierają się w szoku!)
            mouth = Part(PrimitiveType.Sphere, "Mouth", head, new Vector3(0f, -0.095f, 0.175f), new Vector3(0.075f, 0.025f, 0.04f), mDark);

            // Oczy, źrenice, cienie pod oczami (kac!) i ruchome powieki
            Part(PrimitiveType.Sphere, "EyeL", head, new Vector3(-0.072f, 0.045f, 0.155f), new Vector3(0.068f, 0.068f, 0.045f), mEyeWhite);
            Part(PrimitiveType.Sphere, "EyeR", head, new Vector3(0.072f, 0.045f, 0.155f), new Vector3(0.068f, 0.068f, 0.045f), mEyeWhite);
            leftPupil = Part(PrimitiveType.Sphere, "PupilL", head, new Vector3(-0.072f, 0.045f, 0.176f), new Vector3(0.028f, 0.028f, 0.02f), mDark);
            rightPupil = Part(PrimitiveType.Sphere, "PupilR", head, new Vector3(0.072f, 0.045f, 0.176f), new Vector3(0.028f, 0.028f, 0.02f), mDark);

            // Cienie pod oczami
            Part(PrimitiveType.Sphere, "BagL", head, new Vector3(-0.072f, 0.008f, 0.162f), new Vector3(0.072f, 0.024f, 0.03f), mEyeBag);
            Part(PrimitiveType.Sphere, "BagR", head, new Vector3(0.072f, 0.008f, 0.162f), new Vector3(0.072f, 0.024f, 0.03f), mEyeBag);

            // Ciężkie powieki (opadnięte na kacu -> szeroko otwarte w szoku!)
            leftEyelid = Part(PrimitiveType.Cube, "LidL", head, new Vector3(-0.072f, 0.062f, 0.174f), new Vector3(0.076f, 0.045f, 0.032f), mSkin);
            rightEyelid = Part(PrimitiveType.Cube, "LidR", head, new Vector3(0.072f, 0.062f, 0.174f), new Vector3(0.076f, 0.045f, 0.032f), mSkin);

            // Grube białe brwi
            leftBrow = Part(PrimitiveType.Cube, "BrowL", head, new Vector3(-0.075f, 0.105f, 0.172f), new Vector3(0.095f, 0.028f, 0.035f), mBeard);
            rightBrow = Part(PrimitiveType.Cube, "BrowR", head, new Vector3(0.075f, 0.105f, 0.172f), new Vector3(0.095f, 0.028f, 0.035f), mBeard);

            // Czapka Mikołaja (lekko przekrzywiona na bakier!)
            hat = Group("Hat", head, new Vector3(0f, 0.14f, -0.01f));
            hat.localRotation = Quaternion.Euler(-8f, 0f, -14f);
            Part(PrimitiveType.Cylinder, "HatRim", hat, new Vector3(0f, 0.01f, 0f), new Vector3(0.38f, 0.045f, 0.37f), mWhiteFur);
            Part(PrimitiveType.Sphere, "HatBase", hat, new Vector3(0f, 0.09f, 0f), new Vector3(0.32f, 0.22f, 0.32f), mRed);
            var hatMid = Part(PrimitiveType.Capsule, "HatTip", hat, new Vector3(0.11f, 0.17f, -0.02f), new Vector3(0.16f, 0.18f, 0.16f), mRed);
            hatMid.localRotation = Quaternion.Euler(0f, 0f, -52f);
            Part(PrimitiveType.Sphere, "PomPom", hat, new Vector3(0.24f, 0.16f, -0.03f), new Vector3(0.095f, 0.095f, 0.095f), mWhiteFur);

            // Prawa ręka Mikołaja (po stronie jego prawej = lewa strona ekranu) – trzyma papierosa!
            rightArmPivot = Group("RightArm", torso, new Vector3(0.36f, 0.56f, 0.02f));
            Part(PrimitiveType.Capsule, "RUpper", rightArmPivot, new Vector3(0.03f, -0.15f, 0.02f), new Vector3(0.17f, 0.20f, 0.17f), mRed);
            rightForearmPivot = Group("RightForearm", rightArmPivot, new Vector3(0.04f, -0.30f, 0.03f));
            Part(PrimitiveType.Capsule, "RFore", rightForearmPivot, new Vector3(0f, -0.14f, 0.04f), new Vector3(0.15f, 0.18f, 0.15f), mRed);
            Part(PrimitiveType.Cylinder, "RCuff", rightForearmPivot, new Vector3(0f, -0.25f, 0.06f), new Vector3(0.165f, 0.035f, 0.165f), mWhiteFur);
            Part(PrimitiveType.Sphere, "RHand", rightForearmPivot, new Vector3(0f, -0.31f, 0.08f), new Vector3(0.11f, 0.09f, 0.11f), mSkin);

            // Papieros w prawej dłoni
            cigarette = Group("Cigarette", rightForearmPivot, new Vector3(-0.02f, -0.33f, 0.14f));
            cigarette.localRotation = Quaternion.Euler(15f, -35f, 80f);
            Part(PrimitiveType.Cylinder, "Filter", cigarette, new Vector3(0f, -0.035f, 0f), new Vector3(0.014f, 0.016f, 0.014f), mFilter);
            Part(PrimitiveType.Cylinder, "Body", cigarette, new Vector3(0f, 0.015f, 0f), new Vector3(0.013f, 0.036f, 0.013f), mCigPaper);
            var ember = Part(PrimitiveType.Cylinder, "Ember", cigarette, new Vector3(0f, 0.056f, 0f), new Vector3(0.0135f, 0.008f, 0.0135f), emberMat);
            emberRenderer = ember.GetComponent<Renderer>();

            // Lewa ręka Mikołaja (po stronie jego lewej = prawa strona ekranu, bliżej stosu listów) – MA ZEGAREK!
            leftArmPivot = Group("LeftArm", torso, new Vector3(-0.36f, 0.56f, 0.02f));
            Part(PrimitiveType.Capsule, "LUpper", leftArmPivot, new Vector3(-0.03f, -0.15f, 0.02f), new Vector3(0.17f, 0.20f, 0.17f), mRed);
            leftForearmPivot = Group("LeftForearm", leftArmPivot, new Vector3(-0.04f, -0.30f, 0.03f));
            Part(PrimitiveType.Capsule, "LFore", leftForearmPivot, new Vector3(0f, -0.14f, 0.04f), new Vector3(0.15f, 0.18f, 0.15f), mRed);
            Part(PrimitiveType.Cylinder, "LCuff", leftForearmPivot, new Vector3(0f, -0.23f, 0.05f), new Vector3(0.165f, 0.032f, 0.165f), mWhiteFur);
            Part(PrimitiveType.Sphere, "LHand", leftForearmPivot, new Vector3(0f, -0.32f, 0.08f), new Vector3(0.11f, 0.09f, 0.11f), mSkin);

            // Zegarek na lewym nadgarstku z wyraźną tarczą 23:55!
            var watchFaceMat = MakeTexturedMat(CreateWatchFaceTexture());
            watchPivot = Group("Watch", leftForearmPivot, new Vector3(0f, -0.275f, 0.068f));
            Part(PrimitiveType.Cylinder, "Strap", watchPivot, Vector3.zero, new Vector3(0.135f, 0.022f, 0.135f), mDark);
            var bezel = Part(PrimitiveType.Cylinder, "Bezel", watchPivot, new Vector3(0f, 0f, 0.062f), new Vector3(0.088f, 0.014f, 0.088f), mGold);
            bezel.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var dial = Part(PrimitiveType.Quad, "Dial", watchPivot, new Vector3(0f, 0f, 0.078f), new Vector3(0.076f, 0.076f, 1f), watchFaceMat);
            dial.localRotation = Quaternion.Euler(0f, 180f, 0f);

            faceWorldPos = head.position;
            watchWorldPos = watchPivot.position;

            // ----------------------------------------------------------------- Kamera cutscenki
            var camGo = new GameObject("CutsceneCamera");
            camGo.transform.SetParent(stage, false);
            cutsceneCam = camGo.AddComponent<Camera>();
            cutsceneCam.clearFlags = CameraClearFlags.SolidColor;
            cutsceneCam.backgroundColor = new Color(0.03f, 0.03f, 0.05f);
            cutsceneCam.fieldOfView = 42f;
            cutsceneCam.nearClipPlane = 0.05f;
            cutsceneCam.farClipPlane = 25f;
            cutsceneCam.depth = 50f;
        }

        Transform BuildBottle(string name, Transform parent, Vector3 localPos, Material glass, Material label)
        {
            var g = Group(name, parent, localPos);
            Part(PrimitiveType.Cylinder, "Body", g, new Vector3(0f, 0.10f, 0f), new Vector3(0.075f, 0.10f, 0.075f), glass);
            Part(PrimitiveType.Cylinder, "Neck", g, new Vector3(0f, 0.23f, 0f), new Vector3(0.030f, 0.05f, 0.030f), glass);
            Part(PrimitiveType.Cylinder, "Label", g, new Vector3(0f, 0.10f, 0f), new Vector3(0.078f, 0.045f, 0.078f), label);
            return g;
        }

        // =====================================================================
        // ANIMACJA (0.0 – 11.4 s)
        // =====================================================================

        void UpdateAnimation(float dt)
        {
            // Delikatne kołysanie lampy i migotanie żarówki
            if (lampPivot != null)
                lampPivot.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.1f) * 1.8f, 0f, Mathf.Cos(t * 0.9f) * 2.2f);
            if (lampLight != null)
                lampLight.intensity = 9.5f + Mathf.Sin(t * 17f) * 0.15f + Mathf.Sin(t * 5.3f) * 0.2f;

            // Fade in (0..0.7s) & Fade out (10.3..11.4s)
            if (t < 0.7f)
                FadeAlpha = 1f - Mathf.SmoothStep(0f, 1f, t / 0.7f);
            else if (t > 10.3f)
                FadeAlpha = Mathf.SmoothStep(0f, 1f, (t - 10.3f) / 1.1f);
            else
                FadeAlpha = 0f;

            // Napisy (polskie)
            if (t < 0.5f) Subtitle = null;
            else if (t < 4.1f) Subtitle = "24 grudnia... Głowa pęka po wczorajszej imprezie z elfami...";
            else if (t < 5.8f) Subtitle = "Zaraz... która w ogóle jest godzina?";
            else if (t < 7.8f) Subtitle = "<color=#ff6050><b>23:55?! WIGILIA?! TO JUŻ?!</b></color>";
            else if (t < 9.7f) Subtitle = "Cały stos listów od dzieci... a ja nie mam ani jednego prezentu!";
            else if (t < 11.1f) Subtitle = "<color=#ffd54a>Trudno... trzeba będzie pożyczyć po sąsiedzku.</color>";
            else Subtitle = null;

            // Dźwięki w kluczowych momentach
            if (t >= 1.25f && !sfxInhale) { sfxInhale = true; PlayClip(clipInhale, 0.45f); }
            if (t >= 2.45f && !sfxExhale) { sfxExhale = true; PlayClip(clipExhale, 0.55f); }
            if (t >= 4.55f && !sfxTick1) { sfxTick1 = true; PlayClip(clipTick, 0.65f); }
            if (t >= 5.25f && !sfxTick2) { sfxTick2 = true; PlayClip(clipTick, 0.75f); }
            if (t >= 5.90f && !sfxShock) { sfxShock = true; PlayClip(clipShock, 0.85f); }
            if (t >= 9.05f && !sfxChair) { sfxChair = true; PlayClip(clipChair, 0.65f); }

            // ----------------------------------------------------------------- Postawa Mikołaja
            float breathe = Mathf.Sin(t * 2.1f);
            float hangoverSway = Mathf.Sin(t * 1.15f) * 3.5f;

            // Domyślne wartości (skacowany)
            Vector3 santaOffset = Vector3.zero;
            Vector3 torsoRot = new Vector3(11f + breathe * 1.8f, 0f, hangoverSway);
            Vector3 headRot = new Vector3(16f + Mathf.Sin(t * 1.4f) * 3f, Mathf.Sin(t * 0.7f) * 5f, hangoverSway * 1.2f);
            float eyelidOpen = 0f; // 0 = półprzymknięte na kacu, 1 = szeroko otwarte w szoku
            float browRaise = 0f;
            float mouthOpen = 0f;
            float pupilScale = 1f;

            // Prawa ręka (papieros) i lewa ręka (zegarek)
            Vector3 rArmRot = new Vector3(-28f, -10f, -12f);
            Vector3 rForeRot = new Vector3(-58f, 18f, 0f);
            Vector3 lArmRot = new Vector3(-22f, 12f, 14f);
            Vector3 lForeRot = new Vector3(-48f, -15f, 0f);
            float emberGlow = 1.1f;

            if (t < 4.2f)
            {
                // Faza 1: Kac + zaciąganie się papierosem (1.1..2.3s) + wypuszczenie dymu (2.4..3.5s)
                float puffIn = SmoothWindow(t, 1.1f, 1.6f, 2.15f, 2.65f);
                rArmRot = Vector3.Lerp(rArmRot, new Vector3(-68f, 28f, 12f), puffIn);
                rForeRot = Vector3.Lerp(rForeRot, new Vector3(-86f, 32f, -10f), puffIn);
                headRot.x = Mathf.Lerp(headRot.x, 8f, puffIn);
                emberGlow = Mathf.Lerp(1.0f, 3.6f, puffIn);

                // Po zaciągnięciu odchyla lekko głowę i wypuszcza chmurę dymu
                float exhale = SmoothWindow(t, 2.4f, 2.75f, 3.2f, 3.8f);
                headRot.x -= exhale * 12f;
                mouthOpen = exhale * 0.45f;

                if (t >= 2.55f && !exhaleSpawned)
                {
                    exhaleSpawned = true;
                    Vector3 mouthWorld = mouth.position + head.forward * 0.05f;
                    for (int i = 0; i < 6; i++)
                    {
                        SpawnSmoke(mouthWorld + UnityEngine.Random.insideUnitSphere * 0.03f,
                            new Vector3(UnityEngine.Random.Range(-0.12f, 0.12f), UnityEngine.Random.Range(0.18f, 0.34f), -0.32f - i * 0.04f),
                            0.045f, 0.24f, 2.2f);
                    }
                }
            }
            else if (t < 5.85f)
            {
                // Faza 2: Leniwie podnosi lewą rękę bliżej środka i patrzy na zegarek
                float lift = Mathf.SmoothStep(0f, 1f, (t - 4.2f) / 0.75f);
                lArmRot = Vector3.Lerp(lArmRot, new Vector3(-72f, 22f, 18f), lift);
                lForeRot = Vector3.Lerp(lForeRot, new Vector3(-68f, 20f, 16f), lift);
                headRot = Vector3.Lerp(headRot, new Vector3(22f, -12f, -4f), lift);
                eyelidOpen = Mathf.Lerp(0f, 0.28f, lift);
            }
            else if (t < 8.9f)
            {
                // Faza 3: SZOK! Zastygnięcie -> oczy jak 5 zł, papieros wypada, patrzy na stos listów!
                float shock = Mathf.SmoothStep(0f, 1f, (t - 5.85f) / 0.25f);
                float lookLetters = Mathf.SmoothStep(0f, 1f, (t - 7.15f) / 0.45f);
                float tremble = Mathf.Sin(t * 52f) * (t < 7.2f ? 1.8f : 0.7f);

                // Podrywa się wyprostowany
                torsoRot = Vector3.Lerp(torsoRot, new Vector3(-6f, lookLetters * -18f, tremble * 0.4f), shock);
                santaOffset.y = shock * 0.06f;

                // Zegarek wciąż uniesiony, potem obie ręce lecą do głowy w panice!
                float handsToHead = Mathf.SmoothStep(0f, 1f, (t - 7.5f) / 0.45f);
                lArmRot = Vector3.Lerp(new Vector3(-66f, -26f, -14f), new Vector3(-118f, -18f, 22f), handsToHead);
                lForeRot = Vector3.Lerp(new Vector3(-72f, -24f, 18f), new Vector3(-92f, 22f, -12f), handsToHead);

                rArmRot = Vector3.Lerp(new Vector3(-18f, -14f, -26f), new Vector3(-118f, 18f, -22f), handsToHead);
                rForeRot = Vector3.Lerp(new Vector3(-32f, 10f, 0f), new Vector3(-92f, -22f, 12f), handsToHead);

                // Głowa: najpierw wpatrzona w zegarek w szoku, potem gwałtowny zwrot na stos listów!
                Vector3 shockHead = new Vector3(14f, -18f, tremble);
                Vector3 lettersHead = new Vector3(10f, -44f, -6f + tremble * 0.5f);
                headRot = Vector3.Lerp(shockHead, lettersHead, lookLetters);

                eyelidOpen = shock;
                browRaise = shock;
                mouthOpen = shock;
                pupilScale = Mathf.Lerp(1f, 0.72f, shock);

                // Upuszczenie papierosa w momencie szoku!
                if (!cigaretteDropped && t >= 5.95f)
                {
                    cigaretteDropped = true;
                    cigarette.SetParent(stage, true);
                    cigVel = new Vector3(0.25f, 0.55f, -0.35f);
                    cigAngularVel = new Vector3(420f, 260f, 340f);
                }

                // Lekkie drżenie stosu listów dla komicznego podkreślenia
                if (letterStackTop != null && t > 7.2f)
                {
                    float wobble = Mathf.Sin((t - 7.2f) * 18f) * Mathf.Exp(-(t - 7.2f) * 1.4f) * 4.5f;
                    letterStackTop.localRotation = Quaternion.Euler(0f, 0f, wobble);
                }
            }
            else
            {
                // Faza 4: Zrywa się z krzesła, potrąca butelkę i rusza do akcji!
                float stand = Mathf.SmoothStep(0f, 1f, (t - 8.9f) / 0.85f);
                santaOffset = new Vector3(0f, stand * 0.34f, -stand * 0.14f);
                torsoRot = new Vector3(Mathf.Lerp(-6f, 18f, stand), Mathf.Lerp(-18f, 10f, stand), 0f);
                headRot = new Vector3(Mathf.Lerp(10f, 4f, stand), Mathf.Lerp(-44f, 6f, stand), 0f);
                lArmRot = Vector3.Lerp(new Vector3(-118f, -18f, 22f), new Vector3(-42f, 8f, 12f), stand);
                lForeRot = Vector3.Lerp(new Vector3(-92f, 22f, -12f), new Vector3(-35f, 0f, 0f), stand);
                rArmRot = Vector3.Lerp(new Vector3(-118f, 18f, -22f), new Vector3(-42f, -8f, -12f), stand);
                rForeRot = Vector3.Lerp(new Vector3(-92f, -22f, 12f), new Vector3(-35f, 0f, 0f), stand);
                eyelidOpen = 1f;
                browRaise = 0.8f;
                mouthOpen = Mathf.Lerp(1f, 0.35f, stand);
                pupilScale = 0.82f;

                // Przewrócenie stojącej butelki na biurku przy zrywaniu się
                if (bottleToTip != null)
                {
                    float tip = Mathf.SmoothStep(0f, 1f, (t - 9.0f) / 0.45f);
                    bottleToTip.localRotation = Quaternion.Euler(0f, 0f, tip * 88f);
                    bottleToTip.localPosition = new Vector3(-0.68f - tip * 0.08f, 0.795f + tip * 0.038f, -0.10f);
                }
            }

            // Zastosowanie transformacji Mikołaja
            santaRoot.localPosition = santaBasePos + santaOffset;
            torso.localRotation = Quaternion.Euler(torsoRot);
            head.localRotation = Quaternion.Euler(headRot);
            belly.localScale = new Vector3(1f + breathe * 0.025f, 1f + breathe * 0.02f, 1f + breathe * 0.03f);

            rightArmPivot.localRotation = Quaternion.Euler(rArmRot);
            rightForearmPivot.localRotation = Quaternion.Euler(rForeRot);
            leftArmPivot.localRotation = Quaternion.Euler(lArmRot);
            leftForearmPivot.localRotation = Quaternion.Euler(lForeRot);

            // Mimika twarzy
            float lidY = Mathf.Lerp(0.056f, 0.095f, eyelidOpen);
            float lidH = Mathf.Lerp(0.044f, 0.012f, eyelidOpen);
            leftEyelid.localPosition = new Vector3(-0.072f, lidY, 0.174f);
            rightEyelid.localPosition = new Vector3(0.072f, lidY, 0.174f);
            leftEyelid.localScale = new Vector3(0.076f, lidH, 0.032f);
            rightEyelid.localScale = new Vector3(0.076f, lidH, 0.032f);

            float browY = Mathf.Lerp(0.098f, 0.132f, browRaise);
            float browTilt = Mathf.Lerp(-12f, 10f, browRaise);
            leftBrow.localPosition = new Vector3(-0.075f, browY, 0.172f);
            rightBrow.localPosition = new Vector3(0.075f, browY, 0.172f);
            leftBrow.localRotation = Quaternion.Euler(0f, 0f, browTilt);
            rightBrow.localRotation = Quaternion.Euler(0f, 0f, -browTilt);

            leftPupil.localScale = new Vector3(0.028f * pupilScale, 0.028f * pupilScale, 0.02f);
            rightPupil.localScale = new Vector3(0.028f * pupilScale, 0.028f * pupilScale, 0.02f);

            mouth.localScale = new Vector3(
                Mathf.Lerp(0.068f, 0.098f, mouthOpen),
                Mathf.Lerp(0.018f, 0.095f, mouthOpen),
                0.04f);

            // Żar papierosa
            if (emberMat != null)
                emberMat.SetColor("_EmissionColor", new Color(1.3f, 0.32f, 0.05f) * emberGlow);

            // Fizyka spadającego papierosa
            if (cigaretteDropped && cigarette != null && dt > 0f)
            {
                float deskSurfaceY = StageOrigin.y + 0.805f;
                if (cigarette.position.y > deskSurfaceY || cigVel.y > 0f)
                {
                    cigVel.y -= 9.8f * dt;
                    cigarette.position += cigVel * dt;
                    cigarette.Rotate(cigAngularVel * dt, Space.Self);
                    if (cigarette.position.y <= deskSurfaceY)
                    {
                        var p = cigarette.position;
                        p.y = deskSurfaceY;
                        cigarette.position = p;
                        cigVel = Vector3.zero;
                        cigAngularVel = Vector3.zero;
                        cigarette.rotation = Quaternion.Euler(88f, 40f, 0f);
                    }
                }
            }

            // Ciągły cienki dymek z żaru papierosa
            smokeTimer -= dt;
            if (smokeTimer <= 0f && emberRenderer != null)
            {
                smokeTimer = 0.16f;
                Vector3 tipPos = emberRenderer.transform.position;
                SpawnSmoke(tipPos, new Vector3(UnityEngine.Random.Range(-0.03f, 0.03f), 0.22f, UnityEngine.Random.Range(-0.03f, 0.03f)),
                    0.016f, 0.09f, 1.5f);
            }

            // ----------------------------------------------------------------- Praca kamery
            faceWorldPos = head.position;
            watchWorldPos = watchPivot.position;
            UpdateCamera();
        }

        void UpdateCamera()
        {
            Vector3 camPos;
            Vector3 lookAt;
            float fov = 42f;
            float roll = 0f;

            if (t < 4.35f)
            {
                // Plan średni: widać grubego Mikołaja, butelki, papierosa ORAZ cały stos listów obok!
                float u = Mathf.Clamp01(t / 4.35f);
                camPos = StageOrigin + Vector3.Lerp(new Vector3(0.28f, 1.44f, -1.68f), new Vector3(0.16f, 1.38f, -1.42f), u);
                lookAt = StageOrigin + Vector3.Lerp(new Vector3(0.08f, 1.12f, 0.25f), new Vector3(0.02f, 1.16f, 0.30f), u);
                fov = 44f;
            }
            else if (t < 5.85f)
            {
                // Zbliżenie na zegarek (23:55) na nadgarstku Mikołaja (z lewej strony, z dala od stosu listów!)
                float u = Mathf.SmoothStep(0f, 1f, (t - 4.35f) / 0.55f);
                Vector3 watchTarget = watchWorldPos;
                Vector3 closePos = watchTarget + new Vector3(-0.14f, 0.05f, -0.34f);
                camPos = Vector3.Lerp(StageOrigin + new Vector3(0.16f, 1.38f, -1.42f), closePos, u);
                lookAt = Vector3.Lerp(StageOrigin + new Vector3(0.02f, 1.16f, 0.30f), watchTarget, u);
                fov = Mathf.Lerp(44f, 30f, u);
            }
            else if (t < 7.15f)
            {
                // Szybkie cięcie na zszokowaną twarz Mikołaja!
                float u = Mathf.Clamp01((t - 5.85f) / 1.3f);
                float shake = Mathf.Exp(-(t - 5.85f) * 5.5f) * 0.025f;
                Vector3 jitter = new Vector3(Mathf.Sin(t * 70f) * shake, Mathf.Cos(t * 85f) * shake, 0f);
                camPos = faceWorldPos + new Vector3(0.04f, 0.02f, -0.82f + u * 0.08f) + jitter;
                lookAt = faceWorldPos + new Vector3(0f, -0.02f, 0f);
                fov = 36f;
                roll = -3.5f;
            }
            else
            {
                // Odjazd pokazujący zszokowanego Mikołaja ORAZ wielki stos listów od dzieci!
                float u = Mathf.SmoothStep(0f, 1f, (t - 7.15f) / 0.75f);
                Vector3 widePos = StageOrigin + new Vector3(0.32f, 1.46f, -1.62f);
                Vector3 midTarget = Vector3.Lerp(faceWorldPos, lettersWorldPos, 0.42f);
                camPos = Vector3.Lerp(faceWorldPos + new Vector3(0.04f, 0.02f, -0.74f), widePos, u);
                lookAt = Vector3.Lerp(faceWorldPos, midTarget, u);
                fov = Mathf.Lerp(36f, 45f, u);
                roll = Mathf.Lerp(-3.5f, 0f, u);
            }

            cutsceneCam.transform.position = camPos;
            cutsceneCam.transform.LookAt(lookAt, Vector3.up);
            if (Mathf.Abs(roll) > 0.01f)
                cutsceneCam.transform.Rotate(0f, 0f, roll, Space.Self);
            cutsceneCam.fieldOfView = fov;
        }

        // =====================================================================
        // DYM Z PAPIEROSA
        // =====================================================================

        void SpawnSmoke(Vector3 worldPos, Vector3 vel, float startScale, float endScale, float life)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "SmokePuff";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(stage, true);
            go.transform.position = worldPos;
            go.transform.localScale = Vector3.one * startScale;

            var mat = MakeTransparentMat(new Color(0.82f, 0.84f, 0.88f, 0.45f));
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;

            puffs.Add(new SmokePuff
            {
                tr = go.transform,
                rend = r,
                mat = mat,
                vel = vel,
                age = 0f,
                life = life,
                startScale = startScale,
                endScale = endScale
            });
        }

        void UpdateSmoke(float dt)
        {
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var p = puffs[i];
                p.age += dt;
                if (p.age >= p.life || p.tr == null)
                {
                    if (p.tr != null) Destroy(p.tr.gameObject);
                    puffs.RemoveAt(i);
                    continue;
                }

                float u = p.age / p.life;
                p.vel.x += Mathf.Sin(t * 2.5f + i) * 0.08f * dt;
                p.tr.position += p.vel * dt;
                p.tr.localScale = Vector3.one * Mathf.Lerp(p.startScale, p.endScale, u);

                float alpha = (1f - u) * (1f - u) * 0.42f;
                var c = new Color(0.84f, 0.86f, 0.90f, alpha);
                p.mat.SetColor("_BaseColor", c);
                p.mat.SetColor("_Color", c);
            }
        }

        // =====================================================================
        // PROCEDURALNE TEKSTURY (ZEGAREK 23:55, KOPERTY, KALENDARZ "24")
        // =====================================================================

        Texture2D CreateWatchFaceTexture()
        {
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var pixels = new Color[S * S];
            Vector2 c = new Vector2(S * 0.5f, S * 0.5f);

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c);
                    Color col = new Color(0.96f, 0.95f, 0.90f, 1f);
                    if (d > 58f) col = new Color(0.75f, 0.58f, 0.16f, 1f);
                    else if (d > 53f) col = new Color(0.15f, 0.12f, 0.08f, 1f);
                    pixels[y * S + x] = col;
                }
            }
            tex.SetPixels(pixels);

            // Znaczniki godzin (12 kresek, 12 na czerwono!)
            for (int h = 0; h < 12; h++)
            {
                float ang = (90f - h * 30f) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Color tickCol = (h == 0) ? new Color(0.88f, 0.12f, 0.10f) : new Color(0.12f, 0.12f, 0.14f);
                DrawLine(tex, c + dir * 40f, c + dir * 50f, tickCol, h % 3 == 0 ? 3 : 2);
            }

            // Wskazówka godzinowa: prawie na 12 (23:55 -> kąt ok. 92.5°)
            float hAng = 93f * Mathf.Deg2Rad;
            DrawLine(tex, c, c + new Vector2(Mathf.Cos(hAng), Mathf.Sin(hAng)) * 28f, new Color(0.08f, 0.08f, 0.1f), 4);

            // Wskazówka minutowa: na 11 (55 min -> kąt 120°)
            float mAng = 120f * Mathf.Deg2Rad;
            DrawLine(tex, c, c + new Vector2(Mathf.Cos(mAng), Mathf.Sin(mAng)) * 42f, new Color(0.85f, 0.10f, 0.10f), 3);

            // Środek tarczy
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
                        ? ((x + y) / 8 % 2 == 0 ? new Color(0.82f, 0.18f, 0.18f) : new Color(0.18f, 0.35f, 0.78f))
                        : new Color(0.96f, 0.94f, 0.87f);
                    tex.SetPixel(x, y, col);
                }
            }

            // Klapa koperty (trójkątne linie)
            Color line = new Color(0.72f, 0.68f, 0.58f);
            DrawLine(tex, new Vector2(4, H - 4), new Vector2(W * 0.5f, H * 0.44f), line, 2);
            DrawLine(tex, new Vector2(W - 4, H - 4), new Vector2(W * 0.5f, H * 0.44f), line, 2);

            // Czerwona pieczęć lakowa na środku koperty
            DrawDisc(tex, new Vector2(W * 0.5f, H * 0.44f), 9f, new Color(0.82f, 0.12f, 0.12f));

            // Kilka kresek imitujących pismo dziecka "DO MIKOŁAJA"
            Color ink = new Color(0.25f, 0.28f, 0.36f);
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
                    Color col = y > H - 30
                        ? new Color(0.78f, 0.12f, 0.12f)
                        : new Color(0.95f, 0.93f, 0.88f);
                    tex.SetPixel(x, y, col);
                }
            }

            // Duża czerwona liczba "24" na środku kartki kalendarza
            Color red = new Color(0.82f, 0.10f, 0.10f);
            // Cyfra "2"
            DrawLine(tex, new Vector2(18, 76), new Vector2(40, 76), red, 5);
            DrawLine(tex, new Vector2(40, 76), new Vector2(40, 56), red, 5);
            DrawLine(tex, new Vector2(40, 56), new Vector2(18, 56), red, 5);
            DrawLine(tex, new Vector2(18, 56), new Vector2(18, 32), red, 5);
            DrawLine(tex, new Vector2(18, 32), new Vector2(42, 32), red, 5);
            // Cyfra "4"
            DrawLine(tex, new Vector2(56, 76), new Vector2(56, 52), red, 5);
            DrawLine(tex, new Vector2(56, 52), new Vector2(78, 52), red, 5);
            DrawLine(tex, new Vector2(74, 76), new Vector2(74, 30), red, 5);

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
                int cx = Mathf.RoundToInt(p.x);
                int cy = Mathf.RoundToInt(p.y);
                for (int dx = -half; dx <= half; dx++)
                {
                    for (int dy = -half; dy <= half; dy++)
                    {
                        int px = cx + dx, py = cy + dy;
                        if (px >= 0 && px < tex.width && py >= 0 && py < tex.height)
                            tex.SetPixel(px, py, col);
                    }
                }
            }
        }

        static void DrawDisc(Texture2D tex, Vector2 center, float radius, Color col)
        {
            int r = Mathf.CeilToInt(radius);
            int cx = Mathf.RoundToInt(center.x);
            int cy = Mathf.RoundToInt(center.y);
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    if (dx * dx + dy * dy <= radius * radius)
                    {
                        int px = cx + dx, py = cy + dy;
                        if (px >= 0 && px < tex.width && py >= 0 && py < tex.height)
                            tex.SetPixel(px, py, col);
                    }
                }
            }
        }

        // =====================================================================
        // PROCEDURALNE DŹWIĘKI CUTSCENKI
        // =====================================================================

        void BuildAudio()
        {
            var rng = new System.Random(1337);
            clipInhale = MakeClip("CutsceneInhale", 0.7f, s =>
            {
                float n = (float)(rng.NextDouble() * 2 - 1);
                float env = Mathf.Clamp01(s / 0.15f) * Mathf.Clamp01((0.7f - s) / 0.25f);
                return n * 0.18f * env;
            });

            clipExhale = MakeClip("CutsceneExhale", 0.9f, s =>
            {
                float n = (float)(rng.NextDouble() * 2 - 1);
                float groan = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(145f, 105f, s / 0.9f) * s) * 0.18f;
                float env = Mathf.Clamp01(s / 0.1f) * Mathf.Clamp01((0.9f - s) / 0.35f);
                return (n * 0.22f + groan) * env;
            });

            clipTick = MakeClip("CutsceneTick", 0.08f, s =>
                Mathf.Sin(2f * Mathf.PI * 1900f * s) * Mathf.Exp(-s * 65f) * 0.55f);

            clipShock = MakeClip("CutsceneShock", 0.95f, s =>
            {
                // Dramatyczny dysonansowy akord szoku!
                float f1 = Mathf.Sin(2f * Mathf.PI * 220f * s);
                float f2 = Mathf.Sin(2f * Mathf.PI * 311f * s);
                float f3 = Mathf.Sin(2f * Mathf.PI * 466f * s);
                float f4 = Mathf.Sin(2f * Mathf.PI * 622f * s);
                float env = Mathf.Clamp01(s / 0.015f) * Mathf.Exp(-s * 3.4f);
                return (f1 + f2 * 0.8f + f3 * 0.7f + f4 * 0.5f) * 0.22f * env;
            });

            clipChair = MakeClip("CutsceneChair", 0.45f, s =>
            {
                float f = Mathf.Lerp(160f, 95f, s / 0.45f);
                float saw = 2f * ((s * f) % 1f) - 1f;
                float env = Mathf.Clamp01(s / 0.02f) * Mathf.Exp(-s * 5.5f);
                return saw * 0.28f * env;
            });
        }

        AudioClip MakeClip(string name, float length, Func<float, float> wave)
        {
            const int rate = 44100;
            int n = Mathf.CeilToInt(length * rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(wave(i / (float)rate), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            createdAssets.Add(clip);
            return clip;
        }

        void PlayClip(AudioClip clip, float vol)
        {
            if (audioSrc != null && clip != null) audioSrc.PlayOneShot(clip, vol);
        }

        // =====================================================================
        // POMOCNICZE
        // =====================================================================

        static float SmoothWindow(float time, float inStart, float inEnd, float outStart, float outEnd)
        {
            if (time <= inStart || time >= outEnd) return 0f;
            if (time < inEnd) return Mathf.SmoothStep(0f, 1f, (time - inStart) / (inEnd - inStart));
            if (time > outStart) return 1f - Mathf.SmoothStep(0f, 1f, (time - outStart) / (outEnd - outStart));
            return 1f;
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

        Material MakeTexturedMat(Texture2D tex)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            var m = new Material(shader);
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_MainTex", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetColor("_Color", Color.white);
            createdAssets.Add(m);
            return m;
        }

        Material MakeTransparentMat(Color c)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var m = new Material(shader);
            m.SetColor("_BaseColor", c);
            m.SetColor("_Color", c);
            // Ustawienie przezroczystości dla URP Unlit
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
