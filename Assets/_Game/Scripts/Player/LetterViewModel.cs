using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace SantaHeist
{
    public enum LetterInputMode { Toggle, Hold }

    /// Diegetyczny "List do Mikołaja" wyciągany przed kamerę rękami Mikołaja (warstwa ViewModel + URP Overlay Camera).
    /// Nigdy nie przenika przez ściany i pozostaje czytelny w ciemnych pokojach.
    public class LetterViewModel : MonoBehaviour
    {
        public static LetterViewModel I { get; private set; }

        [Header("Sterowanie")]
        public KeyCode toggleKey = KeyCode.Tab;
        public LetterInputMode inputMode = LetterInputMode.Toggle;
        public bool startOpen = true;

        [Header("Animacja wyciągania")]
        public float pullDuration = 0.34f;
        public AnimationCurve pullCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 2.2f),
            new Keyframe(0.76f, 1.045f, 0.25f, 0.25f),
            new Keyframe(1f, 1f, -0.35f, 0f));

        [Header("Bezwładność i kołysanie")]
        public float swayPosAmount = 0.016f;
        public float swayRotAmount = 3.2f;
        public float swaySmooth = 9f;
        public float breathSpeed = 1.75f;
        public float breathAmp = 0.0035f;
        public float walkBobSpeed = 9.5f;
        public float walkBobAmp = 0.010f;

        [Header("Wygląd")]
        [Tooltip("Siła samoświecenia rąk i kartki (1 = jak u kolegi na Linuksie, gdzie dom był ciemniejszy). " +
                 "Mniej = ręce i list biorą kolor od świateł domu, jak reszta sceny.")]
        [Range(0f, 1f)] public float emissionScale = 0.3f;
        [Tooltip("Przygaszenie kolorów płaszcza, futra i rękawic (1 = oryginalne, jaskrawe).")]
        [Range(0.3f, 1f)] public float colorScale = 0.78f;

        [Header("Pozycje względem kamery")]
        public Vector3 hiddenLocalPos = new Vector3(0.02f, -0.52f, 0.28f);
        public Vector3 hiddenLocalEuler = new Vector3(56f, 4f, -8f);
        public Vector3 shownLocalPos = new Vector3(0f, -0.035f, 0.455f);
        public Vector3 shownLocalEuler = new Vector3(-6f, 0f, 0f);

        public bool IsShown => isOpen;

        FPSController fps;
        Camera mainCam;
        Camera overlayCam;
        Transform vmRoot;
        Transform swayPivot;
        Light vmLight;

        // UI na kartce (World Space Canvas)
        Text headerSubText;
        Text footerText;
        readonly List<ItemRow> rows = new List<ItemRow>();
        Transform listContainer;
        Font uiFont;

        class ItemRow
        {
            public string itemId;
            public Text label;
            public Image strikeLine;
        }

        // Stan animacji
        bool isOpen;
        float pullProgress; // 0 = schowany, 1 = wyciągnięty
        float bobPhase;
        Vector3 currentSwayPos;
        Vector3 currentSwayRot;
        HouseSetup lastHouse;
        int lastSackCount = -1;
        bool lastDelivered = true;
        GameState lastState = (GameState)(-1);

        // Dźwięk szelestu papieru
        AudioSource sfxSource;
        AudioClip rustleClip;
        readonly List<Object> createdAssets = new List<Object>();

        int viewModelLayer;

        void Awake()
        {
            I = this;
            fps = GetComponent<FPSController>();
            viewModelLayer = LayerMask.NameToLayer("ViewModel");
            if (viewModelLayer < 0) viewModelLayer = 6;
        }

        void Start()
        {
            if (fps == null || fps.cameraPivot == null) return;
            mainCam = fps.cameraPivot.GetComponent<Camera>();
            if (mainCam == null) mainCam = Camera.main;
            if (mainCam == null) return;

            SetupOverlayCamera();
            BuildViewModel();
            BuildAudio();
            ApplyTransform(0f, 0f);
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            if (mainCam != null && overlayCam != null)
            {
                var data = mainCam.GetUniversalAdditionalCameraData();
                if (data != null && data.cameraStack != null)
                    data.cameraStack.Remove(overlayCam);
            }
            for (int i = 0; i < createdAssets.Count; i++)
            {
                if (createdAssets[i] != null) Destroy(createdAssets[i]);
            }
            createdAssets.Clear();
        }

        // =====================================================================
        // URP OVERLAY CAMERA (BRAK PRZENIKANIA PRZEZ ŚCIANY)
        // =====================================================================

        void SetupOverlayCamera()
        {
            // Wyklucz warstwę ViewModel z głównej kamery
            mainCam.cullingMask &= ~(1 << viewModelLayer);

            var camGo = new GameObject("ViewModelCamera");
            camGo.transform.SetParent(fps.cameraPivot, false);
            camGo.transform.localPosition = Vector3.zero;
            camGo.transform.localRotation = Quaternion.identity;

            overlayCam = camGo.AddComponent<Camera>();
            overlayCam.cullingMask = 1 << viewModelLayer;
            overlayCam.fieldOfView = 54f;
            overlayCam.nearClipPlane = 0.01f;
            overlayCam.farClipPlane = 3.0f;
            overlayCam.clearFlags = CameraClearFlags.Depth;
            overlayCam.allowHDR = mainCam.allowHDR;

            var mainData = mainCam.GetUniversalAdditionalCameraData();
            var overlayData = overlayCam.GetUniversalAdditionalCameraData();
            overlayData.renderType = CameraRenderType.Overlay;
            // W URP Camera Stack post-processing sterowany jest przez ostatnią kamerę w stosie —
            // dopasowanie flagi do mainCam zapobiega zmianie oświetlenia/tonemappingu przy wyciąganiu listu.
            overlayData.renderPostProcessing = mainData.renderPostProcessing;
            overlayData.antialiasing = mainData.antialiasing;

            if (!mainData.cameraStack.Contains(overlayCam))
                mainData.cameraStack.Add(overlayCam);

            // Uwaga: URP Forward+ ignoruje Light.cullingMask dla świateł punktowych, więc lokalny PointLight
            // rozjaśniałby ściany domu. Ręce i kartka korzystają z własnej emisji materiałów, bez zmiany oświetlenia mapy.
            vmLight = null;
        }

        // =====================================================================
        // BUDOWA FIZYCZNEGO LISTU I RĄK MIKOŁAJA + WORLD SPACE CANVAS
        // =====================================================================

        void BuildViewModel()
        {
            vmRoot = new GameObject("LetterViewModel").transform;
            vmRoot.SetParent(fps.cameraPivot, false);

            swayPivot = new GameObject("SwayPivot").transform;
            swayPivot.SetParent(vmRoot, false);

            // Materiały URP/Lit z własną emisją (czytelne w ciemnych pokojach bez oświetlania ścian domu)
            // kolory stonowane do palety domu (ciepła, przygaszona czerwień jak dekoracje, futro kremowe zamiast bieli)
            var mCoat = MakeMat(Tone(new Color(0.62f, 0.11f, 0.11f)), 0.18f, 0f, new Color(0.30f, 0.04f, 0.05f));
            var mFur = MakeMat(Tone(new Color(0.86f, 0.83f, 0.78f)), 0.08f, 0f, new Color(0.38f, 0.37f, 0.35f));
            var mMitten = MakeMat(new Color(0.08f, 0.08f, 0.10f), 0.38f, 0.05f, new Color(0.04f, 0.04f, 0.05f));

            // Kartka papieru: lekko pożółkły papier z _EmissionMap = paperTex (tekstura pergaminu i ramka są ostre nawet w pełnej ciemności!)
            var paperTex = CreateParchmentTexture();
            var mPaper = MakeMat(new Color(0.9f, 0.9f, 0.9f), 0.12f, 0f, new Color(0.62f, 0.57f, 0.46f));
            mPaper.SetTexture("_BaseMap", paperTex);
            mPaper.SetTexture("_MainTex", paperTex);
            mPaper.SetTexture("_EmissionMap", paperTex);

            // Fizyczna kartka (0.245 m × 0.315 m)
            var paper = Part(PrimitiveType.Cube, "LetterSheet", swayPivot, Vector3.zero, new Vector3(0.245f, 0.315f, 0.004f), mPaper);
            // Lekkie załamanie/zagięcie rogu (mały detal)
            var sealMat = MakeMat(Tone(new Color(0.66f, 0.10f, 0.09f)), 0.45f, 0f, new Color(0.12f, 0.01f, 0.01f));
            Part(PrimitiveType.Cylinder, "WaxSeal", swayPivot, new Vector3(0.088f, 0.122f, -0.003f), new Vector3(0.024f, 0.0022f, 0.024f), sealMat)
                .localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Ręce Mikołaja trzymające list z obu stron (spójna hierarchia: Rękaw -> Mankiet -> Dłoń -> Kciuk i palce)
            BuildSantaArm("LeftArm", swayPivot, -1f, mCoat, mFur, mMitten);
            BuildSantaArm("RightArm", swayPivot, +1f, mCoat, mFur, mMitten);

            // World Space Canvas na przedniej stronie kartki (+2.5 mm od powierzchni, zero Z-fighting!)
            BuildWorldSpaceCanvas(swayPivot, paper);

            // Przenieś całą hierarchię na warstwę ViewModel
            SetLayerRecursive(vmRoot.gameObject, viewModelLayer);
            vmRoot.gameObject.SetActive(false);
        }

        void BuildSantaArm(string name, Transform parent, float side, Material mCoat, Material mFur, Material mMitten)
        {
            // Jedna spójna oś przedramienia (+Y = w górę ku dłoni), bez niejednorodnej skali na rodzicach (zero rozjeżdżania!)
            var armRoot = new GameObject(name).transform;
            armRoot.SetParent(parent, false);
            armRoot.localPosition = new Vector3(side * 0.146f, -0.098f, 0.012f);
            armRoot.localRotation = Quaternion.Euler(26f, side * -8f, side * 24f);

            // 1. Czerwony rękaw (masywny, gruby rękaw zimowego płaszcza wychodzący z dolnego rogu ekranu)
            var sleevePivot = new GameObject("Sleeve").transform;
            sleevePivot.SetParent(armRoot, false);
            sleevePivot.localPosition = new Vector3(0f, -0.145f, 0f);
            Part(PrimitiveType.Capsule, "SleeveMesh", sleevePivot, Vector3.zero, new Vector3(0.104f, 0.175f, 0.104f), mCoat);

            // 2. Biały puszysty mankiet (dziecko rękawa, wyraźnie nachodzi na koniec rękawa i początek rękawicy — zero szczelin!)
            var cuffPivot = new GameObject("FurCuff").transform;
            cuffPivot.SetParent(sleevePivot, false);
            cuffPivot.localPosition = new Vector3(0f, 0.138f, 0f);
            Part(PrimitiveType.Cylinder, "FurCuffMesh", cuffPivot, Vector3.zero, new Vector3(0.118f, 0.036f, 0.118f), mFur);
            // Lekkie zaokrąglone wykończenie futerka na krawędzi mankietu
            Part(PrimitiveType.Sphere, "FurFluff", cuffPivot, new Vector3(0f, 0.018f, 0f), new Vector3(0.116f, 0.044f, 0.116f), mFur);

            // 3. Czerwona zimowa rękawica Świętego Mikołaja (dziecko mankietu, zaczyna się wewnątrz białego futerka!)
            var mittenPivot = new GameObject("Mitten").transform;
            mittenPivot.SetParent(cuffPivot, false);
            mittenPivot.localPosition = new Vector3(side * -0.008f, 0.042f, 0.004f);
            mittenPivot.localRotation = Quaternion.Euler(-14f, side * 6f, side * -10f);
            Part(PrimitiveType.Cylinder, "MittenFurTrim", mittenPivot, new Vector3(0f, -0.018f, 0.004f), new Vector3(0.086f, 0.014f, 0.072f), mFur);
            Part(PrimitiveType.Sphere, "PalmMesh", mittenPivot, new Vector3(0f, 0.014f, 0.008f), new Vector3(0.078f, 0.088f, 0.060f), mMitten);

            // 4a. Palce rękawicy podtrzymujące tylną stronę kartki (z tyłu za kartką)
            var fingersPivot = new GameObject("Fingers").transform;
            fingersPivot.SetParent(mittenPivot, false);
            fingersPivot.localPosition = new Vector3(side * -0.022f, 0.028f, 0.022f);
            fingersPivot.localRotation = Quaternion.Euler(0f, 0f, side * 18f);
            Part(PrimitiveType.Capsule, "FingersMesh", fingersPivot, Vector3.zero, new Vector3(0.052f, 0.042f, 0.030f), mMitten);

            // 4b. Gruby zimowy kciuk (dziecko dłoni, łapie wyłącznie sam brzeg kartki poniżej listy — nie zasłania tekstu!)
            var thumbPivot = new GameObject("Thumb").transform;
            thumbPivot.SetParent(mittenPivot, false);
            thumbPivot.localPosition = new Vector3(side * -0.026f, 0.026f, -0.018f);
            thumbPivot.localRotation = Quaternion.Euler(6f, side * -10f, side * 44f);
            Part(PrimitiveType.Capsule, "ThumbMesh", thumbPivot, Vector3.zero, new Vector3(0.032f, 0.036f, 0.026f), mMitten);
        }

        void BuildWorldSpaceCanvas(Transform parent, Transform paper)
        {
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject("LetterCanvas");
            canvasGo.transform.SetParent(parent, false);
            // -Z jest stroną zwróconą w kierunku oczu gracza; kartka ma grubość 0.004 -> powierzchnia na -0.002 -> Canvas na -0.0042 (zero Z-fighting)
            canvasGo.transform.localPosition = new Vector3(0f, 0f, -0.0042f);
            canvasGo.transform.localRotation = Quaternion.identity;

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = overlayCam;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 10;

            var rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(490f, 630f);
            // 490 px * 0.0005 = 0.245 m (idealnie dopasowane do rozmiaru kartki!)
            canvasGo.transform.localScale = Vector3.one * 0.00048f;

            // Nagłówek "Drogi Mikołaju..."
            var titleGo = CreateUiText("Header", canvasGo.transform, "Drogi Mikołaju...", 42,
                FontStyle.BoldAndItalic, new Color(0.18f, 0.10f, 0.06f), TextAnchor.UpperLeft);
            SetRect(titleGo, new Vector2(36f, -34f), new Vector2(360f, 58f));

            // Podtytuł: nazwa domu i numer
            var subGo = CreateUiText("SubHeader", canvasGo.transform, "Dom Kowalskich  (1/3)", 22,
                FontStyle.Italic, new Color(0.42f, 0.24f, 0.14f), TextAnchor.UpperLeft);
            SetRect(subGo, new Vector2(38f, -92f), new Vector2(410f, 34f));
            headerSubText = subGo.GetComponent<Text>();

            // Ozdobna linia oddzielająca nagłówek
            var sepGo = new GameObject("Divider");
            sepGo.transform.SetParent(canvasGo.transform, false);
            var sepImg = sepGo.AddComponent<Image>();
            sepImg.color = new Color(0.55f, 0.22f, 0.18f, 0.55f);
            SetRect(sepGo, new Vector2(36f, -132f), new Vector2(418f, 3f));

            // Wstęp listu
            var introGo = CreateUiText("IntroLine", canvasGo.transform, "Przynieś proszę pod choinkę:", 22,
                FontStyle.Italic, new Color(0.24f, 0.15f, 0.10f), TextAnchor.UpperLeft);
            SetRect(introGo, new Vector2(38f, -148f), new Vector2(414f, 34f));

            // Kontener na dynamiczną listę przedmiotów
            var listGo = new GameObject("ItemList");
            listGo.transform.SetParent(canvasGo.transform, false);
            var listRt = listGo.AddComponent<RectTransform>();
            listRt.anchorMin = new Vector2(0f, 1f);
            listRt.anchorMax = new Vector2(0f, 1f);
            listRt.pivot = new Vector2(0f, 1f);
            listRt.anchoredPosition = new Vector2(44f, -190f);
            listRt.sizeDelta = new Vector2(402f, 310f);
            listContainer = listGo.transform;

            // Stopka (dodatkowe przedmioty / przypomnienie o prezentach pod choinkę / podpis)
            var footGo = CreateUiText("Footer", canvasGo.transform, "", 21,
                FontStyle.BoldAndItalic, new Color(0.58f, 0.14f, 0.10f), TextAnchor.LowerLeft);
            SetRect(footGo, new Vector2(38f, -512f), new Vector2(414f, 90f));
            footerText = footGo.GetComponent<Text>();
        }

        // =====================================================================
        // UPDATE: STEROWANIE TAB (HOLD/TOGGLE), ANIMACJA, SWAY, BOB, ODŚWIEŻANIE LISTY
        // =====================================================================

        void Update()
        {
            if (vmRoot == null) return;
            var gm = GameManager.I;
            bool playing = gm != null && gm.State == GameState.Playing;
            bool enteredPlaying = playing && lastState != GameState.Playing;
            if (gm != null) lastState = gm.State;

            bool canUse = playing && !gm.Paused && !fps.IsHidden;

            if (!canUse)
            {
                isOpen = false;
            }
            else
            {
                if (enteredPlaying && startOpen && inputMode == LetterInputMode.Toggle)
                {
                    isOpen = true;
                    pullProgress = 1f;
                }

                if (inputMode == LetterInputMode.Toggle)
                {
                    if (WasKeyPressed(toggleKey))
                    {
                        isOpen = !isOpen;
                        PlayRustle();
                    }
                }
                else
                {
                    bool held = IsKeyHeld(toggleKey);
                    if (held != isOpen)
                    {
                        isOpen = held;
                        PlayRustle();
                    }
                }
            }

            // Płynna progresja wyciągania / chowania (0..1)
            float target = isOpen ? 1f : 0f;
            float step = Time.deltaTime / Mathf.Max(0.05f, pullDuration);
            pullProgress = Mathf.MoveTowards(pullProgress, target, step);

            bool shouldBeActive = pullProgress > 0.001f;
            if (vmRoot.gameObject.activeSelf != shouldBeActive)
                vmRoot.gameObject.SetActive(shouldBeActive);

            if (overlayCam != null)
                overlayCam.enabled = shouldBeActive;

            if (!shouldBeActive) return;

            RefreshLetterContent(gm);
            ApplyTransform(pullProgress, Time.deltaTime);
        }

        void ApplyTransform(float progress, float dt)
        {
            float eased = pullCurve != null ? pullCurve.Evaluate(progress) : Mathf.SmoothStep(0f, 1f, progress);
            vmRoot.localPosition = Vector3.LerpUnclamped(hiddenLocalPos, shownLocalPos, eased);
            vmRoot.localRotation = Quaternion.Euler(Vector3.LerpUnclamped(hiddenLocalEuler, shownLocalEuler, eased));

            // Bezwładność (sway) przy obracaniu kamerą
            Vector2 md = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
            Vector3 targetSwayPos = new Vector3(
                Mathf.Clamp(-md.x * 0.00055f, -swayPosAmount, swayPosAmount),
                Mathf.Clamp(-md.y * 0.00055f, -swayPosAmount, swayPosAmount),
                0f);
            Vector3 targetSwayRot = new Vector3(
                Mathf.Clamp(md.y * 0.10f, -swayRotAmount, swayRotAmount),
                Mathf.Clamp(-md.x * 0.12f, -swayRotAmount, swayRotAmount),
                Mathf.Clamp(-md.x * 0.14f, -swayRotAmount * 1.2f, swayRotAmount * 1.2f));

            float k = 1f - Mathf.Exp(-swaySmooth * dt);
            currentSwayPos = Vector3.Lerp(currentSwayPos, targetSwayPos, k);
            currentSwayRot = Vector3.Lerp(currentSwayRot, targetSwayRot, k);

            // Oddychanie + kołysanie podczas chodzenia/biegu
            float breathY = Mathf.Sin(Time.time * breathSpeed) * breathAmp;
            float breathRot = Mathf.Cos(Time.time * breathSpeed * 0.8f) * 0.6f;

            Vector3 bobOffset = Vector3.zero;
            float bobRoll = 0f;
            if (fps != null && fps.IsMoving)
            {
                float speedMult = fps.IsSprinting ? 1.45f : fps.IsCrouching ? 0.65f : 1.0f;
                bobPhase += dt * walkBobSpeed * speedMult;
                float amp = walkBobAmp * (fps.IsSprinting ? 1.35f : fps.IsCrouching ? 0.55f : 1.0f);
                bobOffset.x = Mathf.Cos(bobPhase * 0.5f) * amp * 0.8f;
                bobOffset.y = Mathf.Abs(Mathf.Sin(bobPhase)) * -amp;
                bobRoll = Mathf.Cos(bobPhase * 0.5f) * 1.4f * speedMult;
            }

            swayPivot.localPosition = currentSwayPos + bobOffset + new Vector3(0f, breathY, 0f);
            swayPivot.localRotation = Quaternion.Euler(currentSwayRot + new Vector3(0f, 0f, breathRoll(breathRot, bobRoll)));
        }

        static float breathRoll(float breath, float bob) => breath + bob;

        // =====================================================================
        // SYNCHRONIZACJA Z GAMEMANAGEREM (PRZEKREŚLANIE UKRADZIONYCH RZECZY)
        // =====================================================================

        void RefreshLetterContent(GameManager gm)
        {
            if (gm == null || gm.House == null) return;

            // Przebuduj wiersze jeśli załadowano nowy dom (także przy restarcie z nowo wylosowaną listą!)
            if (lastHouse != gm.House)
            {
                lastHouse = gm.House;
                lastSackCount = -1;
                RebuildItemRows(gm);
            }

            // Odśwież przekreślenia i stopkę gdy zmienił się worek lub stan dostawy
            if (lastSackCount != gm.Sack.Count || lastDelivered != gm.Delivered)
            {
                lastSackCount = gm.Sack.Count;
                lastDelivered = gm.Delivered;

                for (int i = 0; i < rows.Count; i++)
                {
                    bool stolen = gm.IsStolen(rows[i].itemId);
                    rows[i].label.color = stolen
                        ? new Color(0.45f, 0.34f, 0.28f, 0.62f)
                        : new Color(0.14f, 0.09f, 0.06f, 1f);
                    rows[i].strikeLine.enabled = stolen;
                }

                // Stopka listu
                int extras = 0;
                foreach (var st in gm.Sack)
                    if (!gm.IsOnList(st.itemId)) extras++;

                if (!gm.Delivered)
                {
                    footerText.color = new Color(0.66f, 0.14f, 0.08f);
                    footerText.text = $"! Najpierw zostaw pod choinką\n  prezenty z poprzedniego domu ({gm.ToDeliver.Count})";
                }
                else if (gm.ListRemaining == 0)
                {
                    footerText.color = new Color(0.12f, 0.42f, 0.16f);
                    footerText.text = extras > 0
                        ? $"Wszystko z listy masz! (+{extras} ekstra)\nUciekaj do komina!"
                        : "Wszystko z listy masz!\nUciekaj do komina!";
                }
                else
                {
                    footerText.color = new Color(0.32f, 0.22f, 0.15f);
                    footerText.text = extras > 0
                        ? $"Dodatkowo w worku: {extras}\nPozostało z listy: {gm.ListRemaining}"
                        : $"Pozostało z listy: {gm.ListRemaining}";
                }
            }
        }

        void RebuildItemRows(GameManager gm)
        {
            for (int i = listContainer.childCount - 1; i >= 0; i--)
                Destroy(listContainer.GetChild(i).gameObject);
            rows.Clear();

            headerSubText.text = $"{gm.House.houseName}   ({gm.HouseIndex + 1}/{gm.HouseCount})";

            var list = gm.House.shoppingList;
            float rowHeight = list.Count > 5 ? 44f : 50f;
            int fontSize = list.Count > 5 ? 27 : 30;

            for (int i = 0; i < list.Count; i++)
            {
                string id = list[i];
                string display = ItemCatalog.NameOf(id);

                var rowGo = new GameObject("Row_" + id, typeof(RectTransform));
                rowGo.transform.SetParent(listContainer, false);
                SetRect(rowGo, new Vector2(0f, -i * rowHeight), new Vector2(396f, rowHeight));

                var txtGo = CreateUiText("Label", rowGo.transform, $"•  {display}", fontSize,
                    FontStyle.Italic, new Color(0.14f, 0.09f, 0.06f), TextAnchor.MiddleLeft);
                var trt = txtGo.GetComponent<RectTransform>();
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = Vector2.zero;
                trt.offsetMax = Vector2.zero;

                // Ręcznie wyglądająca czerwona kreska przekreślenia (działa w 100% z polskimi znakami!)
                var strikeGo = new GameObject("Strike");
                strikeGo.transform.SetParent(rowGo.transform, false);
                var strikeImg = strikeGo.AddComponent<Image>();
                strikeImg.color = new Color(0.72f, 0.10f, 0.08f, 0.88f);
                var srt = strikeGo.GetComponent<RectTransform>();
                srt.anchorMin = new Vector2(0f, 0.5f);
                srt.anchorMax = new Vector2(0f, 0.5f);
                srt.pivot = new Vector2(0f, 0.5f);
                srt.anchoredPosition = new Vector2(18f, -1f);
                float lineW = Mathf.Clamp(display.Length * (fontSize * 0.56f) + 26f, 110f, 340f);
                srt.sizeDelta = new Vector2(lineW, 4.5f);
                srt.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? -1.4f : 1.1f));
                strikeImg.enabled = false;

                rows.Add(new ItemRow
                {
                    itemId = id,
                    label = txtGo.GetComponent<Text>(),
                    strikeLine = strikeImg
                });
            }

            SetLayerRecursive(listContainer.gameObject, viewModelLayer);
        }

        // =====================================================================
        // TEKSTURA PAPIERU, AUDIO I POMOCNICZE
        // =====================================================================

        Texture2D CreateParchmentTexture()
        {
            const int W = 256, H = 320;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var rng = new System.Random(1224);

            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    // Lekko pożółkły, kremowy papier z subtelną fakturą włókien i przyciemnionymi brzegami
                    float edgeX = Mathf.Min(x, W - 1 - x) / 22f;
                    float edgeY = Mathf.Min(y, H - 1 - y) / 22f;
                    float edge = Mathf.Clamp01(Mathf.Min(edgeX, edgeY));
                    float grain = (float)(rng.NextDouble() * 0.045 - 0.0225);

                    Color baseCol = Color.Lerp(new Color(0.84f, 0.74f, 0.56f), new Color(0.96f, 0.91f, 0.78f), edge);
                    baseCol.r = Mathf.Clamp01(baseCol.r + grain);
                    baseCol.g = Mathf.Clamp01(baseCol.g + grain);
                    baseCol.b = Mathf.Clamp01(baseCol.b + grain * 0.8f);

                    // Świąteczna ramka poczty lotniczej na samej krawędzi (czerwono-granatowe paski)
                    bool border = x < 6 || x >= W - 6 || y < 6 || y >= H - 6;
                    if (border)
                    {
                        bool redStripe = ((x + y) / 10) % 2 == 0;
                        baseCol = redStripe ? new Color(0.74f, 0.16f, 0.14f) : new Color(0.18f, 0.30f, 0.58f);
                    }
                    // Delikatne linie jak w zeszycie w części listy
                    else if (x > 18 && x < W - 18 && y > 62 && y < 226 && (y % 24 == 0))
                    {
                        baseCol = Color.Lerp(baseCol, new Color(0.55f, 0.48f, 0.38f), 0.25f);
                    }

                    tex.SetPixel(x, y, baseCol);
                }
            }
            tex.Apply();
            createdAssets.Add(tex);
            return tex;
        }

        void BuildAudio()
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.spatialBlend = 0f;
            sfxSource.volume = 0.35f;

            const int rate = 44100;
            float len = 0.22f;
            int n = Mathf.CeilToInt(len * rate);
            var data = new float[n];
            var rng = new System.Random(42);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float s = i / (float)rate;
                float white = (float)(rng.NextDouble() * 2 - 1);
                lp = lp * 0.7f + white * 0.3f;
                float hp = white - lp;
                float env = Mathf.Clamp01(s / 0.03f) * Mathf.Clamp01((len - s) / 0.12f);
                data[i] = Mathf.Clamp(hp * env * 0.55f, -1f, 1f);
            }
            rustleClip = AudioClip.Create("PaperRustle", n, 1, rate, false);
            rustleClip.SetData(data, 0);
            createdAssets.Add(rustleClip);
        }

        void PlayRustle()
        {
            float v = 0.45f * Sfx.MasterVolume;
            if (sfxSource != null && rustleClip != null && v > 0.001f)
            {
                sfxSource.pitch = Random.Range(0.92f, 1.12f);
                sfxSource.PlayOneShot(rustleClip, v);
            }
        }

        // Mapowanie KeyCode z Inspectora na nowy Input System (Keyboard.current)
        static KeyControl GetKeyControl(KeyCode code)
        {
            var kb = Keyboard.current;
            if (kb == null) return null;
            switch (code)
            {
                case KeyCode.Tab: return kb.tabKey;
                case KeyCode.Q: return kb.qKey;
                case KeyCode.L: return kb.lKey;
                case KeyCode.I: return kb.iKey;
                case KeyCode.M: return kb.mKey;
                case KeyCode.F: return kb.fKey;
                case KeyCode.G: return kb.gKey;
                case KeyCode.B: return kb.bKey;
                case KeyCode.LeftAlt: return kb.leftAltKey;
                case KeyCode.CapsLock: return kb.capsLockKey;
                default: return kb.tabKey;
            }
        }

        static bool WasKeyPressed(KeyCode code)
        {
            var ctrl = GetKeyControl(code);
            return ctrl != null && ctrl.wasPressedThisFrame;
        }

        static bool IsKeyHeld(KeyCode code)
        {
            var ctrl = GetKeyControl(code);
            return ctrl != null && ctrl.isPressed;
        }

        GameObject CreateUiText(string name, Transform parent, string content, int fontSize, FontStyle style, Color col, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.font = uiFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = col;
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            return go;
        }

        static void SetRect(GameObject go, Vector2 anchoredPos, Vector2 size)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
        }

        static Transform Part(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        Color Tone(Color c) => new Color(c.r * colorScale, c.g * colorScale, c.b * colorScale, c.a);

        Material MakeMat(Color c, float smooth, float metal, Color? emission = null)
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
                m.SetColor("_EmissionColor", emission.Value * emissionScale);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            createdAssets.Add(m);
            return m;
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursive(child.gameObject, layer);
        }
    }
}
