using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace SantaHeist
{
    /// <summary>
    /// Nowoczesny HUD rozgrywki oparty o UI Toolkit (UXML + CSS/USS),
    /// automatycznie ładowany z Resources/HUD w każdej scenie gry.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        const string MainMenuSceneName = "MainMenu";
        const string MainMenuScenePath = "Assets/_Game/Scenes/MainMenu.unity";

        GameObject uiHost;
        UIDocument uiDocument;

        // Warstwy i modale
        VisualElement layerCutscene;
        VisualElement layerSpawning;
        VisualElement layerExiting;
        VisualElement layerPlaying;
        VisualElement modalIntro;
        VisualElement modalPause;
        VisualElement modalHouseDone;
        VisualElement modalEnd;
        VisualElement modalEndCard;

        // Cutscene
        Label cutsceneSubtitle;
        VisualElement cutsceneFade;

        // Spawning (powieki + mgiełka kurzu + napis kaszlu)
        VisualElement spawnDustHaze;
        VisualElement eyelidTop;
        VisualElement eyelidBottom;
        VisualElement spawnCaptionWrap;
        Label spawnCaptionText;

        // Exiting (tunel komina + zsuwająca się kurtyna przejścia)
        VisualElement exitTunnelVignette;
        VisualElement exitCurtain;

        // Playing: kryjówka, alarm, pościg
        VisualElement closetSlit;
        VisualElement closetDark;
        VisualElement hunterAlert;
        Label hunterAlertText;
        VisualElement alarmFlash;
        VisualElement chaseFrame;

        // Playing: lewy górny cel / list
        Label objKey;
        Label objTitle;
        Label objCounter;
        VisualElement objProgressFill;
        VisualElement deliveryBanner;
        Label deliveryText;

        // Playing: środek góra (czas + kamera)
        VisualElement timerPill;
        Label timerHouseTag;
        Label timerValue;
        VisualElement cameraDetect;
        VisualElement cameraDetectFill;

        // Playing: toasty, celownik, interakcja, kondycja, status
        VisualElement toastWrap;
        VisualElement toastPill;
        Label toastText;
        VisualElement crosshair;
        VisualElement promptWrap;
        Label promptKey;
        Label promptText;
        VisualElement staminaWrap;
        Label staminaLabel;
        VisualElement staminaFill;
        Label chipFloor;
        VisualElement chipPostureWrap;
        Label chipPosture;
        VisualElement chipNoiseWrap;

        // Modal: Intro
        Label introEyebrow;
        Label introDiff;
        Label introHouseName;
        VisualElement introListBox;
        Label introTimeLimit;
        VisualElement introDeliveryWarn;
        Label introDeliveryWarnText;
        Button btnIntroStart;
        Label btnIntroLabel;

        // Modal: Pauza
        Slider pauseSliderSens;
        Label pauseLabelSens;
        Button btnPauseResume;
        Button btnPauseRestart;
        Button btnPauseMenu;

        // Modal: HouseDone
        VisualElement houseDoneRows;
        Label houseDoneScore;
        Label houseDoneTotal;
        Button btnHouseDoneNext;
        Label btnHouseDoneLabel;

        // Modal: GameOver / Victory
        Label endTitle;
        Label endReason;
        Label endScore;
        Button btnEndRestart;
        Label btnEndRestartLabel;
        Button btnEndMenu;

        // Cache, żeby nie przebudowywać list co klatkę
        int builtIntroHouseIndex = -1;
        int builtHouseDoneHouseIndex = -1;
        int builtHouseDoneScore = -1;
        bool builtEndVictory;
        GameState lastModalState = (GameState)(-1);
        bool ready;

        void OnEnable()
        {
            InitUI();
        }

        void OnDestroy()
        {
            UnbindButtons();
            if (uiHost) Destroy(uiHost);
        }

        void InitUI()
        {
            if (ready) return;

            var panelSettings = Resources.Load<PanelSettings>("HUD/GameHudPanelSettings");
            var uxml = Resources.Load<VisualTreeAsset>("HUD/GameHud");
            if (!panelSettings || !uxml)
            {
                Debug.LogError("[Hud] Brakuje assetów UI Toolkit w Assets/_Game/Resources/HUD/ (GameHudPanelSettings, GameHud).");
                return;
            }

            panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panelSettings.match = 0.5f;

            uiHost = new GameObject("GameHudUI");
            uiHost.transform.SetParent(transform, false);
            uiDocument = uiHost.AddComponent<UIDocument>();
            uiDocument.panelSettings = panelSettings;
            uiDocument.visualTreeAsset = uxml;

            var root = uiDocument.rootVisualElement;
            if (root == null) return;

            // Warstwy
            layerCutscene = root.Q<VisualElement>("layer-cutscene");
            layerSpawning = root.Q<VisualElement>("layer-spawning");
            layerExiting = root.Q<VisualElement>("layer-exiting");
            layerPlaying = root.Q<VisualElement>("layer-playing");
            modalIntro = root.Q<VisualElement>("modal-intro");
            modalPause = root.Q<VisualElement>("modal-pause");
            modalHouseDone = root.Q<VisualElement>("modal-housedone");
            modalEnd = root.Q<VisualElement>("modal-end");
            modalEndCard = root.Q<VisualElement>("modal-end-card");

            // Cutscene
            cutsceneSubtitle = root.Q<Label>("cutscene-subtitle");
            cutsceneFade = root.Q<VisualElement>("cutscene-fade");

            // Spawning
            spawnDustHaze = root.Q<VisualElement>("spawn-dust-haze");
            eyelidTop = root.Q<VisualElement>("eyelid-top");
            eyelidBottom = root.Q<VisualElement>("eyelid-bottom");
            spawnCaptionWrap = root.Q<VisualElement>("spawn-caption-wrap");
            spawnCaptionText = root.Q<Label>("spawn-caption-text");

            // Exiting
            exitTunnelVignette = root.Q<VisualElement>("exit-tunnel-vignette");
            exitCurtain = root.Q<VisualElement>("exit-curtain");

            // Playing overlays
            closetSlit = root.Q<VisualElement>("closet-slit");
            closetDark = root.Q<VisualElement>("closet-dark");
            hunterAlert = root.Q<VisualElement>("hunter-alert");
            hunterAlertText = root.Q<Label>("hunter-alert-text");
            alarmFlash = root.Q<VisualElement>("alarm-flash");
            chaseFrame = root.Q<VisualElement>("chase-frame");

            // Objective / Letter
            objKey = root.Q<Label>("obj-key");
            objTitle = root.Q<Label>("obj-title");
            objCounter = root.Q<Label>("obj-counter");
            objProgressFill = root.Q<VisualElement>("obj-progress-fill");
            deliveryBanner = root.Q<VisualElement>("delivery-banner");
            deliveryText = root.Q<Label>("delivery-text");

            // Timer & Camera
            timerPill = root.Q<VisualElement>("timer-pill");
            timerHouseTag = root.Q<Label>("timer-house-tag");
            timerValue = root.Q<Label>("timer-value");
            cameraDetect = root.Q<VisualElement>("camera-detect");
            cameraDetectFill = root.Q<VisualElement>("camera-detect-fill");

            // Toast, Crosshair, Prompt, Stamina, Status
            toastWrap = root.Q<VisualElement>("toast-wrap");
            toastPill = root.Q<VisualElement>("toast-pill");
            toastText = root.Q<Label>("toast-text");
            crosshair = root.Q<VisualElement>("crosshair");
            promptWrap = root.Q<VisualElement>("prompt-wrap");
            promptKey = root.Q<Label>("prompt-key");
            promptText = root.Q<Label>("prompt-text");
            staminaWrap = root.Q<VisualElement>("stamina-wrap");
            staminaLabel = root.Q<Label>("stamina-label");
            staminaFill = root.Q<VisualElement>("stamina-fill");
            chipFloor = root.Q<Label>("chip-floor");
            chipPostureWrap = root.Q<VisualElement>("chip-posture-wrap");
            chipPosture = root.Q<Label>("chip-posture");
            chipNoiseWrap = root.Q<VisualElement>("chip-noise-wrap");

            // Intro
            introEyebrow = root.Q<Label>("intro-eyebrow");
            introDiff = root.Q<Label>("intro-diff");
            introHouseName = root.Q<Label>("intro-house-name");
            introListBox = root.Q<VisualElement>("intro-list-box");
            introTimeLimit = root.Q<Label>("intro-time-limit");
            introDeliveryWarn = root.Q<VisualElement>("intro-delivery-warn");
            introDeliveryWarnText = root.Q<Label>("intro-delivery-warn-text");
            btnIntroStart = root.Q<Button>("btn-intro-start");
            btnIntroLabel = root.Q<Label>("btn-intro-label");

            // Pause
            pauseSliderSens = root.Q<Slider>("pause-slider-sens");
            pauseLabelSens = root.Q<Label>("pause-label-sens");
            btnPauseResume = root.Q<Button>("btn-pause-resume");
            btnPauseRestart = root.Q<Button>("btn-pause-restart");
            btnPauseMenu = root.Q<Button>("btn-pause-menu");

            // HouseDone
            houseDoneRows = root.Q<VisualElement>("housedone-rows");
            houseDoneScore = root.Q<Label>("housedone-score");
            houseDoneTotal = root.Q<Label>("housedone-total");
            btnHouseDoneNext = root.Q<Button>("btn-housedone-next");
            btnHouseDoneLabel = root.Q<Label>("btn-housedone-label");

            // End
            endTitle = root.Q<Label>("end-title");
            endReason = root.Q<Label>("end-reason");
            endScore = root.Q<Label>("end-score");
            btnEndRestart = root.Q<Button>("btn-end-restart");
            btnEndRestartLabel = root.Q<Label>("btn-end-restart-label");
            btnEndMenu = root.Q<Button>("btn-end-menu");

            BindButtons();
            ready = true;
        }

        void BindButtons()
        {
            BindMouseOnlyButton(btnIntroStart, OnIntroStartClicked);
            BindMouseOnlyButton(btnPauseResume, OnPauseResumeClicked);
            BindMouseOnlyButton(btnPauseRestart, OnPauseRestartClicked);
            BindMouseOnlyButton(btnPauseMenu, OnBackToMenuClicked);
            if (pauseSliderSens != null)
            {
                pauseSliderSens.focusable = false;
                float pct = Mathf.Round(FPSController.SensitivityMultiplier * 100f);
                pauseSliderSens.SetValueWithoutNotify(pct);
                if (pauseLabelSens != null) pauseLabelSens.text = $"{Mathf.RoundToInt(pct)}%";
                pauseSliderSens.RegisterValueChangedCallback(OnPauseSensitivityChanged);
            }
            BindMouseOnlyButton(btnHouseDoneNext, OnHouseDoneNextClicked);
            BindMouseOnlyButton(btnEndRestart, OnEndRestartClicked);
            BindMouseOnlyButton(btnEndMenu, OnBackToMenuClicked);
        }

        static void BindMouseOnlyButton(Button btn, System.Action onClick)
        {
            if (btn == null) return;
            btn.focusable = false;
            btn.clicked += onClick;
        }

        void UnbindButtons()
        {
            if (btnIntroStart != null) btnIntroStart.clicked -= OnIntroStartClicked;
            if (btnPauseResume != null) btnPauseResume.clicked -= OnPauseResumeClicked;
            if (btnPauseRestart != null) btnPauseRestart.clicked -= OnPauseRestartClicked;
            if (btnPauseMenu != null) btnPauseMenu.clicked -= OnBackToMenuClicked;
            if (pauseSliderSens != null) pauseSliderSens.UnregisterValueChangedCallback(OnPauseSensitivityChanged);
            if (btnHouseDoneNext != null) btnHouseDoneNext.clicked -= OnHouseDoneNextClicked;
            if (btnEndRestart != null) btnEndRestart.clicked -= OnEndRestartClicked;
            if (btnEndMenu != null) btnEndMenu.clicked -= OnBackToMenuClicked;
        }

        void LateUpdate()
        {
            if (!ready) InitUI();
            if (!ready) return;

            var gm = GameManager.I;
            if (gm == null || gm.player == null) return;

            bool isCutscene = gm.State == GameState.Cutscene;
            bool isIntro = gm.State == GameState.Intro || gm.State == GameState.Title;
            bool isSpawning = gm.State == GameState.Spawning;
            bool isExiting = gm.State == GameState.Exiting;
            bool isPlaying = gm.State == GameState.Playing;
            bool isHouseDone = gm.State == GameState.HouseDone;
            bool isEnd = gm.State == GameState.GameOver || gm.State == GameState.Victory;

            SetVisible(layerCutscene, isCutscene);
            SetVisible(layerSpawning, isSpawning);
            SetVisible(layerExiting, isExiting);
            SetVisible(layerPlaying, isPlaying);
            SetVisible(modalIntro, isIntro);
            SetVisible(modalPause, isPlaying && gm.Paused);
            SetVisible(modalHouseDone, isHouseDone);
            SetVisible(modalEnd, isEnd);

            if (isCutscene) UpdateCutscene(gm);
            else if (isIntro) UpdateIntro(gm);
            else if (isSpawning) UpdateSpawning(gm);
            else if (isExiting) UpdateExiting(gm);
            else if (isPlaying) UpdatePlaying(gm);
            else if (isHouseDone) UpdateHouseDone(gm);
            else if (isEnd) UpdateEnd(gm);

            lastModalState = gm.State;
        }

        // =====================================================================
        // CUTSCENE
        // =====================================================================

        void UpdateCutscene(GameManager gm)
        {
            var c = gm.Cutscene;
            if (c == null) return;
            if (cutsceneSubtitle != null) cutsceneSubtitle.text = c.Subtitle ?? "";
            if (cutsceneFade != null)
            {
                bool showFade = c.FadeAlpha > 0.005f;
                SetVisible(cutsceneFade, showFade);
                if (showFade) cutsceneFade.style.opacity = Mathf.Clamp01(c.FadeAlpha);
            }
        }

        // =====================================================================
        // CHIMNEY SPAWN OVERLAY (OTWIERANIE OCZU + KURZ + KASZEL)
        // =====================================================================

        void UpdateSpawning(GameManager gm)
        {
            var anim = gm.SpawnAnim;
            if (anim == null) return;

            float closure = Mathf.Clamp01(anim.EyelidClosure);
            bool showLids = closure > 0.002f;
            SetVisible(eyelidTop, showLids);
            SetVisible(eyelidBottom, showLids);
            if (showLids)
            {
                var h = Length.Percent(closure * 52f);
                eyelidTop.style.height = h;
                eyelidBottom.style.height = h;
            }

            if (spawnDustHaze != null)
            {
                bool showHaze = anim.DustHaze > 0.004f;
                SetVisible(spawnDustHaze, showHaze);
                if (showHaze) spawnDustHaze.style.opacity = Mathf.Clamp01(anim.DustHaze);
            }

            bool hasCap = !string.IsNullOrEmpty(anim.Caption);
            SetVisible(spawnCaptionWrap, hasCap);
            if (hasCap) spawnCaptionText.text = anim.Caption;
        }

        // =====================================================================
        // CHIMNEY EXIT TRANSITION (TUNEL KOMINA + KURTYNA PRZEJŚCIA)
        // =====================================================================

        void UpdateExiting(GameManager gm)
        {
            var anim = gm.ExitAnim;
            if (anim == null) return;

            if (exitTunnelVignette != null)
            {
                float v = Mathf.Clamp01(anim.TunnelVignette);
                SetVisible(exitTunnelVignette, v > 0.004f);
                if (v > 0.004f) exitTunnelVignette.style.opacity = v;
            }

            if (exitCurtain != null)
            {
                float p = Mathf.Clamp01(anim.TransitionProgress);
                SetVisible(exitCurtain, p > 0.002f);
                if (p > 0.002f) exitCurtain.style.height = Length.Percent(p * 100f);
            }
        }

        // =====================================================================
        // INTRO BRIEFING
        // =====================================================================

        void UpdateIntro(GameManager gm)
        {
            var house = gm.House;
            if (house == null) return;

            if (builtIntroHouseIndex != gm.HouseIndex || lastModalState != gm.State)
            {
                builtIntroHouseIndex = gm.HouseIndex;
                introEyebrow.text = $"DOM {gm.HouseIndex + 1} / {gm.HouseCount}";
                introHouseName.text = house.houseName.ToUpperInvariant();
                introTimeLimit.text = FormatTime(house.timeLimit);

                introDiff.text = Difficulty(house.difficulty);
                introDiff.EnableInClassList("diff-badge--easy", house.difficulty <= 0);
                introDiff.EnableInClassList("diff-badge--mid", house.difficulty == 1);
                introDiff.EnableInClassList("diff-badge--hard", house.difficulty >= 2);

                introListBox.Clear();
                for (int i = 0; i < house.shoppingList.Count; i++)
                {
                    var row = new VisualElement();
                    row.AddToClassList("list-row");
                    if (i == house.shoppingList.Count - 1) row.AddToClassList("list-row--last");

                    var dot = new VisualElement();
                    dot.AddToClassList("list-dot");
                    var lbl = new Label(ItemCatalog.NameOf(house.shoppingList[i]));
                    lbl.AddToClassList("list-item-text");

                    row.Add(dot);
                    row.Add(lbl);
                    introListBox.Add(row);
                }

                bool needDeliver = !gm.Delivered;
                SetVisible(introDeliveryWarn, needDeliver);
                if (needDeliver)
                {
                    bool randomTree = house.GetComponent<RandomTree>() != null;
                    if (gm.DeliveringBirchRod)
                    {
                        introDeliveryWarnText.text = randomTree
                            ? "Najpierw znajdź choinkę w domu i połóż pod nią rózgę. Dopiero wtedy komin cię wypuści."
                            : "Najpierw połóż rózgę pod choinką. Dopiero wtedy komin cię wypuści.";
                    }
                    else
                    {
                        introDeliveryWarnText.text = randomTree
                            ? $"Najpierw znajdź choinkę w domu i zostaw pod nią prezenty z poprzedniego domu ({gm.ToDeliver.Count}). Dopiero wtedy komin cię wypuści."
                            : $"Najpierw zostaw pod choinką prezenty z poprzedniego domu ({gm.ToDeliver.Count}). Dopiero wtedy komin cię wypuści.";
                    }
                }
            }

            if (gm.State == GameState.Intro)
                btnIntroLabel.text = $"START ZA {Mathf.CeilToInt(Mathf.Max(0f, gm.IntroLeft))}…  (KLIKNIJ ABY ZACZĄĆ)";
            else
                btnIntroLabel.text = "ZACZNIJ SKOK";
        }

        // =====================================================================
        // ACTIVE GAMEPLAY HUD
        // =====================================================================

        void UpdatePlaying(GameManager gm)
        {
            var p = gm.player;

            // Kryjówka (szpara lub wnętrze szafy)
            bool hidden = p.IsHidden;
            SetVisible(closetSlit, hidden && p.Interaction.LooksOutOfHideSpot);
            SetVisible(closetDark, hidden && !p.Interaction.LooksOutOfHideSpot);

            if (hidden)
            {
                var hunter = Resident.HunterOf(p.Interaction.HiddenIn);
                SetVisible(hunterAlert, hunter != null);
                if (hunter != null)
                    hunterAlertText.text = $"{hunter.displayName} widział, gdzie się schowałeś! Uciekaj!";
            }
            else
            {
                SetVisible(hunterAlert, false);
            }

            // Alarm i pościg
            bool flashing = gm.AlarmFlash > 0.005f;
            SetVisible(alarmFlash, flashing);
            if (flashing)
            {
                float alpha = Mathf.Clamp01(0.85f * gm.AlarmFlash * (0.6f + 0.4f * Mathf.Sin(Time.time * 20f)));
                alarmFlash.style.opacity = alpha;
            }

            bool chasing = Resident.AnyChasing;
            SetVisible(chaseFrame, chasing);
            if (chasing)
            {
                float borderAlpha = 0.45f + 0.35f * Mathf.Sin(Time.time * 8f);
                var col = new Color(0.95f, 0.14f, 0.2f, borderAlpha);
                chaseFrame.style.borderTopColor = col;
                chaseFrame.style.borderBottomColor = col;
                chaseFrame.style.borderLeftColor = col;
                chaseFrame.style.borderRightColor = col;
            }

            // Lewy górny panel: podpowiedź listu + postęp kradzieży
            if (gm.House != null)
            {
                var vm = LetterViewModel.I;
                string keyName = vm != null ? vm.toggleKey.ToString().ToUpperInvariant() : "TAB";
                bool shown = vm != null && vm.IsShown;
                int total = gm.House.shoppingList.Count;
                int stolen = total - gm.ListRemaining;
                bool done = total > 0 && gm.ListRemaining == 0;

                objKey.text = keyName;
                objTitle.text = shown ? "Schowaj list" : "Lista prezentów";
                objTitle.EnableInClassList("objective-title--open", shown);

                objCounter.text = done ? "KOMPLET!" : $"{stolen} / {total}";
                objCounter.EnableInClassList("objective-counter--done", done);

                float pct = total > 0 ? Mathf.Clamp01(stolen / (float)total) * 100f : 100f;
                objProgressFill.style.width = Length.Percent(pct);
                objProgressFill.EnableInClassList("objective-progress-fill--done", done);

                bool needDeliver = !gm.Delivered;
                SetVisible(deliveryBanner, needDeliver);
                if (needDeliver)
                {
                    bool randomTree = gm.House.GetComponent<RandomTree>() != null;
                    if (gm.DeliveringBirchRod)
                    {
                        deliveryText.text = randomTree
                            ? "Połóż rózgę pod choinką – szukaj w domu!"
                            : "Połóż rózgę pod choinką!";
                    }
                    else
                    {
                        deliveryText.text = randomTree
                            ? $"Oddaj prezenty pod choinką ({gm.ToDeliver.Count}) – szukaj w domu!"
                            : $"Oddaj prezenty pod choinką ({gm.ToDeliver.Count})";
                    }
                }
            }

            // Czas i numer domu
            timerHouseTag.text = $"DOM {gm.HouseIndex + 1} / {gm.HouseCount}";
            timerValue.text = FormatTime(gm.TimeLeft);
            bool urgent = gm.TimeLeft < 20f;
            timerPill.EnableInClassList("timer-pill--urgent", urgent);
            timerValue.EnableInClassList("timer-value--urgent", urgent);

            // Wykrycie przez kamerę
            float det = SecurityCamera.MaxDetection;
            bool detected = det > 0.01f;
            SetVisible(cameraDetect, detected);
            if (detected)
                cameraDetectFill.style.width = Length.Percent(Mathf.Clamp01(det) * 100f);

            // Komunikat (toast)
            string msg = gm.Message;
            bool hasMsg = !string.IsNullOrEmpty(msg);
            SetVisible(toastWrap, hasMsg);
            if (hasMsg)
            {
                toastText.text = msg;
                toastPill.EnableInClassList("toast-pill--alarm", msg.Contains("ALARM"));
            }

            // Celownik i podpowiedź interakcji
            string prompt = p.Interaction.Prompt;
            bool hasPrompt = !string.IsNullOrEmpty(prompt);
            SetVisible(crosshair, !hidden);
            crosshair.EnableInClassList("crosshair--active", hasPrompt);

            SetVisible(promptWrap, hasPrompt);
            promptWrap.EnableInClassList("prompt-wrap--low", hidden);
            if (hasPrompt)
            {
                if (prompt.StartsWith("E – "))
                {
                    SetVisible(promptKey, true);
                    promptKey.text = "E";
                    promptText.text = prompt.Substring(4);
                }
                else
                {
                    SetVisible(promptKey, false);
                    promptText.text = prompt;
                }
            }

            // Kondycja
            bool showStamina = p.Stamina < 0.999f;
            SetVisible(staminaWrap, showStamina);
            if (showStamina)
            {
                staminaFill.style.width = Length.Percent(Mathf.Clamp01(p.Stamina) * 100f);
                staminaLabel.text = p.Exhausted ? "ZADYSZKA — ODPOCZNIJ" : "KONDYCJA";
                staminaLabel.EnableInClassList("stamina-label--exhausted", p.Exhausted);
                staminaFill.EnableInClassList("stamina-fill--exhausted", p.Exhausted);
            }

            // Dolny pasek statusu (piętro, postawa, hałas)
            chipFloor.text = p.transform.position.y > 2.5f ? "PIĘTRO" : "PARTER";

            chipPostureWrap.RemoveFromClassList("status-chip--hidden");
            chipPostureWrap.RemoveFromClassList("status-chip--crouch");
            chipPostureWrap.RemoveFromClassList("status-chip--sprint");

            if (hidden)
            {
                SetVisible(chipPostureWrap, true);
                chipPostureWrap.AddToClassList("status-chip--hidden");
                chipPosture.text = "SCHOWANY";
            }
            else if (p.IsCrouching)
            {
                SetVisible(chipPostureWrap, true);
                chipPostureWrap.AddToClassList("status-chip--crouch");
                chipPosture.text = "KUCASZ · CICHO";
            }
            else if (p.IsSprinting)
            {
                SetVisible(chipPostureWrap, true);
                chipPostureWrap.AddToClassList("status-chip--sprint");
                chipPosture.text = "BIEG · GŁOŚNO";
            }
            else
            {
                SetVisible(chipPostureWrap, false);
            }

            SetVisible(chipNoiseWrap, Time.time - NoiseSystem.LastNoiseTime < 0.6f);
        }

        // =====================================================================
        // HOUSE DONE SCORECARD
        // =====================================================================

        void UpdateHouseDone(GameManager gm)
        {
            if (builtHouseDoneHouseIndex == gm.HouseIndex && builtHouseDoneScore == gm.TotalScore &&
                lastModalState == gm.State)
                return;

            builtHouseDoneHouseIndex = gm.HouseIndex;
            builtHouseDoneScore = gm.TotalScore;

            houseDoneRows.Clear();
            foreach (var line in gm.Breakdown)
            {
                var row = new VisualElement();
                row.AddToClassList("score-row");

                int eq = line.LastIndexOf('=');
                string left = eq >= 0 ? line.Substring(0, eq).Trim() : line;
                string right = eq >= 0 ? line.Substring(eq + 1).Trim() : "";

                var lblL = new Label(left);
                lblL.AddToClassList("score-row-label");
                var lblR = new Label(right);
                lblR.AddToClassList("score-row-pts");
                if (right.StartsWith("-")) lblR.AddToClassList("score-row-pts--neg");

                row.Add(lblL);
                row.Add(lblR);
                houseDoneRows.Add(row);
            }

            houseDoneScore.text = $"+{gm.LastHouseScore}";
            houseDoneTotal.text = $"{gm.TotalScore} pkt";
            btnHouseDoneLabel.text = gm.IsLastHouse
                ? "PODSUMOWANIE"
                : $"NASTĘPNY DOM ({gm.Sack.Count} PREZENTÓW DO ODDANIA)";
        }

        // =====================================================================
        // GAME OVER / VICTORY
        // =====================================================================

        void UpdateEnd(GameManager gm)
        {
            bool victory = gm.State == GameState.Victory;
            if (lastModalState == gm.State && builtEndVictory == victory) return;
            builtEndVictory = victory;

            modalEnd.EnableInClassList("modal-backdrop--solid", victory);
            modalEndCard.EnableInClassList("modal-card--victory", victory);
            modalEndCard.EnableInClassList("modal-card--danger", !victory);

            endTitle.text = victory ? "ŚWIĘTA URATOWANE… PRAWIE" : "PRZEGRANA";
            endTitle.EnableInClassList("modal-title--gold", victory);
            endTitle.EnableInClassList("modal-title--danger", !victory);

            endReason.text = victory
                ? $"Wszystkie {gm.HouseCount} domy obrobione przed świtem!"
                : (string.IsNullOrEmpty(gm.EndReason) ? "Zostałeś złapany!" : gm.EndReason);

            endScore.text = $"{gm.TotalScore} pkt";
            btnEndRestartLabel.text = victory
                ? "ZAGRAJ JESZCZE RAZ"
                : (gm.HouseIndex > 0 ? $"POWTÓRZ POZIOM (DOM {gm.HouseIndex + 1})" : "POWTÓRZ POZIOM");
        }

        // =====================================================================
        // AKCJE PRZYCISKÓW
        // =====================================================================

        void OnIntroStartClicked()
        {
            var gm = GameManager.I;
            if (gm != null) gm.ConfirmIntroNow();
        }

        void OnPauseSensitivityChanged(ChangeEvent<float> evt)
        {
            FPSController.SetSensitivityMultiplier(evt.newValue / 100f);
            PlayerPrefs.Save();
            if (pauseLabelSens != null) pauseLabelSens.text = $"{Mathf.RoundToInt(evt.newValue)}%";
        }

        void OnPauseResumeClicked()
        {
            var gm = GameManager.I;
            if (gm != null) gm.ResumeGame();
        }

        void OnPauseRestartClicked()
        {
            var gm = GameManager.I;
            if (gm != null) gm.RestartCurrentLevel();
        }

        void OnEndRestartClicked()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            if (gm.State == GameState.Victory) gm.RestartGame();
            else gm.RestartCurrentLevel();
        }

        void OnHouseDoneNextClicked()
        {
            var gm = GameManager.I;
            if (gm != null) gm.ContinueFromHouseDone();
        }

        void OnBackToMenuClicked()
        {
            Time.timeScale = 1f;
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;

            if (Application.CanStreamedLevelBeLoaded(MainMenuSceneName))
            {
                SceneManager.LoadScene(MainMenuSceneName, LoadSceneMode.Single);
            }
#if UNITY_EDITOR
            else if (System.IO.File.Exists(MainMenuScenePath))
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    MainMenuScenePath,
                    new LoadSceneParameters(LoadSceneMode.Single));
            }
#endif
        }

        // =====================================================================
        // POMOCNICZE
        // =====================================================================

        static void SetVisible(VisualElement el, bool visible)
        {
            if (el != null) el.EnableInClassList("hidden", !visible);
        }

        static string Difficulty(int d) => d <= 0 ? "ŁATWY" : d == 1 ? "ŚREDNI" : "TRUDNY";

        static string FormatTime(float seconds)
        {
            int t = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return $"{t / 60}:{t % 60:00}";
        }
    }
}
