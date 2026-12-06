using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace SantaHeist.MainMenu
{
    /// <summary>
    /// Kontroler sceny MainMenu oparty o UI Toolkit (UXML + CSS/USS) oraz New Input System.
    /// Obsługuje start gry, ustawienia (z zapisem w PlayerPrefs), instrukcję sterowania i wyjście.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class MainMenuController : MonoBehaviour
    {
        [Header("Scena docelowa")]
        public string gameSceneName = "Game_BlenderHouse";
        public string gameSceneAssetPath = "Assets/_Game/Scenes/Game_BlenderHouse.unity";
        public float transitionDuration = 0.45f;

        [Header("Audio")]
        public bool playFestiveMusicOnStart = true;

        const string PrefMusicEnabled = "CC_MenuMusicEnabled";
        const string PrefMusicVolume = "CC_MenuMusicVol";
        const string PrefSfxVolume = "CC_MenuSfxVol";
        const string PrefParallax = "CC_MenuParallax";
        const string PrefMouseSensitivity = "CC_MouseSensitivity";

        UIDocument uiDocument;
        ChristmasDiorama3D diorama;
        float defaultParallax = 0.45f;

        VisualElement menuCard;
        VisualElement settingsModal;
        VisualElement howToModal;
        VisualElement fadeCurtain;

        Button btnStart;
        Button btnSettings;
        Button btnHowTo;
        Button btnQuit;
        Button btnCloseSettings;
        Button btnCloseHowTo;

        Slider sliderMusic;
        Slider sliderSfx;
        Slider sliderSensitivity;
        Label labelMusicVal;
        Label labelSfxVal;
        Label labelSensitivityVal;
        Button btnToggleMusic;
        Button btnToggleFullscreen;
        Button btnToggleParallax;

        AudioSource musicSource;
        AudioSource sfxSource;
        AudioClip hoverClip;
        AudioClip clickClip;
        AudioClip startChimeClip;
        AudioClip musicLoopClip;
        readonly List<AudioClip> ownedClips = new List<AudioClip>();

        bool isTransitioning;
        bool isBound;
        bool musicEnabled;
        bool parallaxEnabled;
        float musicVolume = 0.6f;
        float sfxVolume = 0.8f;
        float mouseSensitivity = 1f;

        void Awake()
        {
            uiDocument = GetComponent<UIDocument>();
            if (uiDocument && uiDocument.panelSettings)
            {
                uiDocument.panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                uiDocument.panelSettings.referenceResolution = new Vector2Int(1920, 1080);
                uiDocument.panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                uiDocument.panelSettings.match = 0.5f;
            }

            diorama = FindFirstObjectByType<ChristmasDiorama3D>();
            if (diorama) defaultParallax = Mathf.Max(0.1f, diorama.parallaxStrength);

            LoadSettings();
            InitAudio();
        }

        void OnEnable()
        {
            Time.timeScale = 1f;
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            isTransitioning = false;

            BindUI();
            ApplySettings();
        }

        void Start()
        {
            if (!isBound) BindUI();
            ApplySettings();
        }

        void OnDisable()
        {
            UnbindUI();
        }

        void OnDestroy()
        {
            foreach (var clip in ownedClips)
            {
                if (clip) Destroy(clip);
            }
            ownedClips.Clear();
        }

        void LoadSettings()
        {
            musicEnabled = PlayerPrefs.GetInt(PrefMusicEnabled, playFestiveMusicOnStart ? 1 : 0) == 1;
            musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMusicVolume, 0.6f));
            sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfxVolume, 0.8f));
            parallaxEnabled = PlayerPrefs.GetInt(PrefParallax, 1) == 1;
            mouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(PrefMouseSensitivity, 1f), 0.25f, 3f);
        }

        void SaveSettings()
        {
            PlayerPrefs.SetInt(PrefMusicEnabled, musicEnabled ? 1 : 0);
            PlayerPrefs.SetFloat(PrefMusicVolume, musicVolume);
            PlayerPrefs.SetFloat(PrefSfxVolume, sfxVolume);
            PlayerPrefs.SetInt(PrefParallax, parallaxEnabled ? 1 : 0);
            PlayerPrefs.SetFloat(PrefMouseSensitivity, mouseSensitivity);
            PlayerPrefs.Save();
        }

        void BindUI()
        {
            if (isBound || !uiDocument || uiDocument.rootVisualElement == null) return;
            var root = uiDocument.rootVisualElement;
            if (root.Q<Button>("btn-start") == null) return;
            isBound = true;

            menuCard = root.Q<VisualElement>("menu-card");
            settingsModal = root.Q<VisualElement>("settings-modal");
            howToModal = root.Q<VisualElement>("howto-modal");
            fadeCurtain = root.Q<VisualElement>("fade-curtain");

            btnStart = root.Q<Button>("btn-start");
            btnSettings = root.Q<Button>("btn-settings");
            btnHowTo = root.Q<Button>("btn-howto");
            btnQuit = root.Q<Button>("btn-quit");
            btnCloseSettings = root.Q<Button>("btn-close-settings");
            btnCloseHowTo = root.Q<Button>("btn-close-howto");

            sliderMusic = root.Q<Slider>("slider-music");
            sliderSfx = root.Q<Slider>("slider-sfx");
            sliderSensitivity = root.Q<Slider>("slider-sensitivity");
            labelMusicVal = root.Q<Label>("label-music-val");
            labelSfxVal = root.Q<Label>("label-sfx-val");
            labelSensitivityVal = root.Q<Label>("label-sensitivity-val");
            btnToggleMusic = root.Q<Button>("btn-toggle-music");
            btnToggleFullscreen = root.Q<Button>("btn-toggle-fullscreen");
            btnToggleParallax = root.Q<Button>("btn-toggle-parallax");

            RegisterButton(btnStart, OnStartClicked);
            RegisterButton(btnSettings, OnSettingsClicked);
            RegisterButton(btnHowTo, OnHowToClicked);
            RegisterButton(btnQuit, OnQuitClicked);
            RegisterButton(btnCloseSettings, CloseSettingsModal);
            RegisterButton(btnCloseHowTo, CloseHowToModal);
            RegisterButton(btnToggleMusic, OnToggleMusic);
            RegisterButton(btnToggleFullscreen, OnToggleFullscreen);
            RegisterButton(btnToggleParallax, OnToggleParallax);

            if (sliderMusic != null)
            {
                sliderMusic.SetValueWithoutNotify(Mathf.Round(musicVolume * 100f));
                sliderMusic.RegisterValueChangedCallback(OnMusicSliderChanged);
            }
            if (sliderSfx != null)
            {
                sliderSfx.SetValueWithoutNotify(Mathf.Round(sfxVolume * 100f));
                sliderSfx.RegisterValueChangedCallback(OnSfxSliderChanged);
            }
            if (sliderSensitivity != null)
            {
                sliderSensitivity.SetValueWithoutNotify(Mathf.Round(mouseSensitivity * 100f));
                sliderSensitivity.RegisterValueChangedCallback(OnSensitivitySliderChanged);
            }
            if (settingsModal != null)
            {
                settingsModal.RegisterCallback<PointerDownEvent>(OnSettingsBackdropClicked);
            }
            if (howToModal != null)
            {
                howToModal.RegisterCallback<PointerDownEvent>(OnHowToBackdropClicked);
            }

            if (menuCard != null)
            {
                menuCard.AddToClassList("menu-card--hidden");
                menuCard.schedule.Execute(() => menuCard.RemoveFromClassList("menu-card--hidden")).StartingIn(35);
            }
        }

        void UnbindUI()
        {
            if (!isBound) return;
            isBound = false;

            UnregisterButton(btnStart, OnStartClicked);
            UnregisterButton(btnSettings, OnSettingsClicked);
            UnregisterButton(btnHowTo, OnHowToClicked);
            UnregisterButton(btnQuit, OnQuitClicked);
            UnregisterButton(btnCloseSettings, CloseSettingsModal);
            UnregisterButton(btnCloseHowTo, CloseHowToModal);
            UnregisterButton(btnToggleMusic, OnToggleMusic);
            UnregisterButton(btnToggleFullscreen, OnToggleFullscreen);
            UnregisterButton(btnToggleParallax, OnToggleParallax);

            if (sliderMusic != null) sliderMusic.UnregisterValueChangedCallback(OnMusicSliderChanged);
            if (sliderSfx != null) sliderSfx.UnregisterValueChangedCallback(OnSfxSliderChanged);
            if (sliderSensitivity != null) sliderSensitivity.UnregisterValueChangedCallback(OnSensitivitySliderChanged);
            if (settingsModal != null) settingsModal.UnregisterCallback<PointerDownEvent>(OnSettingsBackdropClicked);
            if (howToModal != null) howToModal.UnregisterCallback<PointerDownEvent>(OnHowToBackdropClicked);
        }

        void RegisterButton(Button btn, System.Action onClick)
        {
            if (btn == null) return;
            btn.clicked += onClick;
            btn.RegisterCallback<PointerEnterEvent>(OnButtonHover);
        }

        void UnregisterButton(Button btn, System.Action onClick)
        {
            if (btn == null) return;
            btn.clicked -= onClick;
            btn.UnregisterCallback<PointerEnterEvent>(OnButtonHover);
        }

        void Update()
        {
            HandleKeyboardShortcuts();
        }

        void HandleKeyboardShortcuts()
        {
            if (isTransitioning) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            bool settingsOpen = IsOpen(settingsModal);
            bool howToOpen = IsOpen(howToModal);

            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (settingsOpen) CloseSettingsModal();
                else if (howToOpen) CloseHowToModal();
                else OnQuitClicked();
                return;
            }

            if (kb.sKey.wasPressedThisFrame && !howToOpen)
            {
                if (settingsOpen) CloseSettingsModal();
                else OnSettingsClicked();
                return;
            }

            if (kb.hKey.wasPressedThisFrame && !settingsOpen)
            {
                if (howToOpen) CloseHowToModal();
                else OnHowToClicked();
                return;
            }

            if (!settingsOpen && !howToOpen &&
                (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            {
                OnStartClicked();
            }
        }

        static bool IsOpen(VisualElement modal) =>
            modal != null && !modal.ClassListContains("modal-backdrop--hidden");

        // =====================================================================
        // AKCJE MENU I USTAWIEŃ
        // =====================================================================

        void OnButtonHover(PointerEnterEvent _)
        {
            PlaySfx(hoverClip, 0.35f);
        }

        void OnStartClicked()
        {
            if (isTransitioning) return;
            PlaySfx(startChimeClip, 0.7f);
            isTransitioning = true;
            StartCoroutine(TransitionToGameScene());
        }

        void OnSettingsClicked()
        {
            if (isTransitioning || settingsModal == null) return;
            PlaySfx(clickClip, 0.5f);
            RefreshSettingsUI();
            settingsModal.RemoveFromClassList("modal-backdrop--hidden");
        }

        void CloseSettingsModal()
        {
            if (settingsModal == null) return;
            SaveSettings();
            PlaySfx(clickClip, 0.45f);
            settingsModal.AddToClassList("modal-backdrop--hidden");
        }

        void OnSettingsBackdropClicked(PointerDownEvent evt)
        {
            if (evt.target == settingsModal) CloseSettingsModal();
        }

        void OnHowToClicked()
        {
            if (isTransitioning || howToModal == null) return;
            PlaySfx(clickClip, 0.5f);
            howToModal.RemoveFromClassList("modal-backdrop--hidden");
        }

        void CloseHowToModal()
        {
            if (howToModal == null) return;
            PlaySfx(clickClip, 0.45f);
            howToModal.AddToClassList("modal-backdrop--hidden");
        }

        void OnHowToBackdropClicked(PointerDownEvent evt)
        {
            if (evt.target == howToModal) CloseHowToModal();
        }

        void OnMusicSliderChanged(ChangeEvent<float> evt)
        {
            musicVolume = Mathf.Clamp01(evt.newValue / 100f);
            ApplySettings();
        }

        void OnSfxSliderChanged(ChangeEvent<float> evt)
        {
            sfxVolume = Mathf.Clamp01(evt.newValue / 100f);
            ApplySettings();
        }

        void OnSensitivitySliderChanged(ChangeEvent<float> evt)
        {
            mouseSensitivity = Mathf.Clamp(evt.newValue / 100f, 0.25f, 3f);
            PlayerPrefs.SetFloat(PrefMouseSensitivity, mouseSensitivity);
            RefreshSettingsUI();
        }

        void OnToggleMusic()
        {
            musicEnabled = !musicEnabled;
            PlaySfx(clickClip, 0.45f);
            ApplySettings();
        }

        void OnToggleFullscreen()
        {
            Screen.fullScreen = !Screen.fullScreen;
            PlaySfx(clickClip, 0.45f);
            RefreshSettingsUI();
        }

        void OnToggleParallax()
        {
            parallaxEnabled = !parallaxEnabled;
            PlaySfx(clickClip, 0.45f);
            ApplySettings();
        }

        void ApplySettings()
        {
            if (musicSource)
            {
                musicSource.volume = musicVolume * 0.38f;
                if (musicEnabled)
                {
                    if (!musicSource.isPlaying) musicSource.Play();
                }
                else
                {
                    musicSource.Pause();
                }
            }

            if (diorama)
            {
                diorama.parallaxStrength = parallaxEnabled ? defaultParallax : 0f;
            }

            RefreshSettingsUI();
        }

        void RefreshSettingsUI()
        {
            if (labelMusicVal != null) labelMusicVal.text = $"{Mathf.RoundToInt(musicVolume * 100f)}%";
            if (labelSfxVal != null) labelSfxVal.text = $"{Mathf.RoundToInt(sfxVolume * 100f)}%";
            if (labelSensitivityVal != null) labelSensitivityVal.text = $"{Mathf.RoundToInt(mouseSensitivity * 100f)}%";

            SetToggleVisual(btnToggleMusic, musicEnabled, "WŁĄCZONA", "WYŁĄCZONA");
            SetToggleVisual(btnToggleFullscreen, Screen.fullScreen, "WŁĄCZONY", "WYŁĄCZONY");
            SetToggleVisual(btnToggleParallax, parallaxEnabled, "WŁĄCZONY", "WYŁĄCZONY");
        }

        static void SetToggleVisual(Button btn, bool state, string onText, string offText)
        {
            if (btn == null) return;
            btn.text = state ? onText : offText;
            btn.EnableInClassList("toggle-btn--off", !state);
        }

        void PlaySfx(AudioClip clip, float scale)
        {
            if (!isTransitioning && sfxSource && clip && sfxVolume > 0.001f)
                sfxSource.PlayOneShot(clip, scale * sfxVolume);
        }

        void OnQuitClicked()
        {
            if (isTransitioning) return;
            PlaySfx(clickClip, 0.5f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        IEnumerator TransitionToGameScene()
        {
            if (fadeCurtain != null) fadeCurtain.AddToClassList("fade-curtain--active");

            float elapsed = 0f;
            float startVol = musicSource ? musicSource.volume : 0f;
            while (elapsed < transitionDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                if (musicSource)
                    musicSource.volume = Mathf.Lerp(startVol, 0f, elapsed / transitionDuration);
                yield return null;
            }

            if (Application.CanStreamedLevelBeLoaded(gameSceneName))
            {
                SceneManager.LoadScene(gameSceneName, LoadSceneMode.Single);
            }
#if UNITY_EDITOR
            else if (System.IO.File.Exists(gameSceneAssetPath))
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    gameSceneAssetPath,
                    new LoadSceneParameters(LoadSceneMode.Single));
            }
#endif
            else
            {
                Debug.LogError($"[MainMenu] Nie znaleziono sceny '{gameSceneName}' ani '{gameSceneAssetPath}'. " +
                               "Dodaj Assets/_Game/Scenes/Game.unity do Build Profiles / Build Settings.");
                isTransitioning = false;
                if (fadeCurtain != null) fadeCurtain.RemoveFromClassList("fade-curtain--active");
            }
        }

        // =====================================================================
        // PROCEDURALNE DŹWIĘKI ŚWIĄTECZNE (POZYTYWKA + DZWONECZKI)
        // =====================================================================

        void InitAudio()
        {
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.loop = true;
            musicSource.playOnAwake = false;
            musicSource.spatialBlend = 0f;
            musicSource.volume = musicVolume * 0.38f;

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.loop = false;
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;

            hoverClip = MakeBellTone("MenuHover", 0.14f, 1174.66f, 2349.32f, 0.35f);
            clickClip = MakeBellTone("MenuClick", 0.22f, 880f, 1760f, 0.45f);
            startChimeClip = MakeStartChord("MenuStartChime");
            musicLoopClip = MakeWinterMusicBoxLoop("WinterMusicBox");
            musicSource.clip = musicLoopClip;
        }

        AudioClip MakeBellTone(string name, float duration, float freq1, float freq2, float amp)
        {
            const int rate = 44100;
            int samples = Mathf.CeilToInt(duration * rate);
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-t * 18f);
                float wave = Mathf.Sin(2f * Mathf.PI * freq1 * t) * 0.72f +
                             Mathf.Sin(2f * Mathf.PI * freq2 * t) * 0.28f;
                data[i] = Mathf.Clamp(wave * env * amp, -1f, 1f);
            }
            var clip = AudioClip.Create(name, samples, 1, rate, false);
            clip.SetData(data, 0);
            ownedClips.Add(clip);
            return clip;
        }

        AudioClip MakeStartChord(string name)
        {
            const int rate = 44100;
            float duration = 0.75f;
            int samples = Mathf.CeilToInt(duration * rate);
            var data = new float[samples];
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f };
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                float sum = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float nt = t - n * 0.07f;
                    if (nt < 0f) continue;
                    float env = Mathf.Min(1f, nt / 0.006f) * Mathf.Exp(-nt * 6.5f);
                    sum += (Mathf.Sin(2f * Mathf.PI * notes[n] * nt) * 0.7f +
                            Mathf.Sin(2f * Mathf.PI * notes[n] * 2f * nt) * 0.3f) * env * 0.32f;
                }
                data[i] = Mathf.Clamp(sum, -1f, 1f);
            }
            var clip = AudioClip.Create(name, samples, 1, rate, false);
            clip.SetData(data, 0);
            ownedClips.Add(clip);
            return clip;
        }

        AudioClip MakeWinterMusicBoxLoop(string name)
        {
            const int rate = 44100;
            float stepSec = 0.36f;
            float[] melody =
            {
                587.33f, 783.99f, 987.77f, 880.00f, 783.99f, 659.25f, 587.33f, 493.88f,
                523.25f, 659.25f, 783.99f, 987.77f, 880.00f, 783.99f, 739.99f, 587.33f,
                659.25f, 783.99f, 987.77f, 1174.66f, 987.77f, 880.00f, 783.99f, 659.25f,
                587.33f, 739.99f, 880.00f, 783.99f, 659.25f, 587.33f, 493.88f, 392.00f
            };
            float totalSec = melody.Length * stepSec;
            int samples = Mathf.CeilToInt(totalSec * rate);
            var data = new float[samples];

            for (int n = 0; n < melody.Length; n++)
            {
                float f = melody[n];
                int startSample = Mathf.FloorToInt(n * stepSec * rate);
                int noteLen = Mathf.FloorToInt(1.35f * rate);
                for (int j = 0; j < noteLen; j++)
                {
                    int idx = (startSample + j) % samples;
                    float t = j / (float)rate;
                    float env = Mathf.Min(1f, t / 0.008f) * Mathf.Exp(-t * 4.2f);
                    float tone = Mathf.Sin(2f * Mathf.PI * f * t) * 0.72f +
                                 Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.20f +
                                 Mathf.Sin(2f * Mathf.PI * f * 3f * t) * 0.08f;
                    data[idx] += tone * env * 0.22f;
                }
            }

            float[] bass = { 196.00f, 164.81f, 130.81f, 146.83f, 164.81f, 130.81f, 146.83f, 196.00f };
            for (int b = 0; b < bass.Length; b++)
            {
                float f = bass[b];
                int startSample = Mathf.FloorToInt(b * 4 * stepSec * rate);
                int noteLen = Mathf.FloorToInt(1.6f * rate);
                for (int j = 0; j < noteLen; j++)
                {
                    int idx = (startSample + j) % samples;
                    float t = j / (float)rate;
                    float env = Mathf.Min(1f, t / 0.04f) * Mathf.Exp(-t * 2.1f);
                    data[idx] += Mathf.Sin(2f * Mathf.PI * f * t) * env * 0.14f;
                }
            }

            for (int i = 0; i < samples; i++) data[i] = Mathf.Clamp(data[i], -0.95f, 0.95f);

            var clip = AudioClip.Create(name, samples, 1, rate, false);
            clip.SetData(data, 0);
            ownedClips.Add(clip);
            return clip;
        }
    }
}
