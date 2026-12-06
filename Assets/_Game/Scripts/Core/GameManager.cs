using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SantaHeist
{
    public enum GameState { Cutscene, Title, Intro, Spawning, Playing, Exiting, HouseDone, GameOver, Victory }

    /// Pętla gry: wczytuje kolejne domy, liczy czas i punkty, trzyma worek i prezenty do oddania.
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        [Header("Setup")]
        public GameObject[] housePrefabs;
        public FPSController player;
        public float introDuration = 5f;

        [Header("Punktacja")]
        public int pointsListItem = 100;
        public int pointsExtraItem = 25;
        public int pointsCompleteList = 200;
        public int pointsPerGift = 50;
        public int alarmPenalty = 50;

        public GameState State { get; private set; } = GameState.Title;
        public bool Paused { get; private set; }
        public int HouseIndex { get; private set; }
        public int HouseCount => housePrefabs != null ? housePrefabs.Length : 0;
        public bool IsLastHouse => HouseIndex >= HouseCount - 1;
        public HouseSetup House { get; private set; }
        public float TimeLeft { get; private set; }
        public float IntroLeft { get; private set; }
        public int TotalScore { get; private set; }
        public int LastHouseScore { get; private set; }
        public int Alarms { get; private set; }
        public bool Delivered { get; private set; }
        public int DeliveredCount { get; private set; }
        public bool DeliveringBirchRod { get; private set; }
        public string EndReason { get; private set; }
        public float AlarmFlash { get; private set; }
        public OpeningCutscene Cutscene { get; private set; }
        public ChimneySpawnAnimation SpawnAnim { get; private set; }
        public ChimneyExitAnimation ExitAnim { get; private set; }

        bool openingPlayed;

        public readonly List<Stealable> Sack = new List<Stealable>();
        public readonly List<Stealable> ToDeliver = new List<Stealable>();
        public readonly List<string> Breakdown = new List<string>();

        string message;
        float messageUntil;
        public string Message
        {
            get
            {
                if (Time.unscaledTime < messageUntil) return message;
                if (State == GameState.Playing && !Delivered)
                {
                    bool randomTree = House != null && House.GetComponent<RandomTree>() != null;
                    if (DeliveringBirchRod)
                        return randomTree
                            ? "Najpierw znajdź choinkę i połóż pod nią rózgę!"
                            : "Najpierw połóż rózgę pod choinką!";
                    return randomTree
                        ? "Najpierw znajdź choinkę i połóż pod nią prezenty!"
                        : "Najpierw połóż prezenty pod choinką!";
                }
                return null;
            }
        }

        GameObject houseInstance;
        Transform sackHolder;
        Transform checkpointHolder;
        WinterWindowScenery windowScenery;

        int checkpointHouseIndex;
        int checkpointTotalScore;

        public bool IsOnList(string id) => House != null && House.shoppingList.Contains(id);
        public bool IsStolen(string id) => Sack.Any(s => s.itemId == id);
        public int ListRemaining => House == null ? 0 : House.shoppingList.Count(id => !IsStolen(id));

        void Awake()
        {
            I = this;
            sackHolder = new GameObject("Sack").transform;
            sackHolder.SetParent(transform, false);
            checkpointHolder = new GameObject("CheckpointDeliveries").transform;
            checkpointHolder.SetParent(transform, false);
            if (GetComponent<MusicManager>() == null)
                gameObject.AddComponent<MusicManager>();
            windowScenery = GetComponent<WinterWindowScenery>();
            if (windowScenery == null)
                windowScenery = gameObject.AddComponent<WinterWindowScenery>();
        }

        void OnEnable() => NoiseSystem.OnAlarm += HandleAlarm;
        void OnDisable() => NoiseSystem.OnAlarm -= HandleAlarm;

        void OnDestroy()
        {
            HouseNav.Clear();
            Time.timeScale = 1f;
            if (I == this) I = null;
        }

        void Start() => ResetGame(true);

        void ClearActiveAnimations()
        {
            if (Cutscene != null)
            {
                Cutscene.Skip();
                Destroy(Cutscene);
                Cutscene = null;
            }
            if (SpawnAnim != null)
            {
                SpawnAnim.Skip();
                Destroy(SpawnAnim);
                SpawnAnim = null;
            }
            if (ExitAnim != null)
            {
                ExitAnim.Skip();
                Destroy(ExitAnim);
                ExitAnim = null;
            }
        }

        void ResetGame(bool playOpening = false)
        {
            ClearActiveAnimations();
            Time.timeScale = 1f;
            Paused = false;
            TotalScore = 0;
            Sack.Clear();
            ToDeliver.Clear();
            foreach (Transform t in sackHolder) Destroy(t.gameObject);
            foreach (Transform t in checkpointHolder) Destroy(t.gameObject);
            ToDeliver.Add(CreateBirchRod());
            LoadHouse(0, saveCheckpoint: true);
            player.ControlEnabled = false;
            SetCursor(false);

            if (playOpening && !openingPlayed)
            {
                openingPlayed = true;
                BeginCutscene();
            }
            else
            {
                BeginSpawning();
            }
        }

        /// Wznawia rozgrywkę od checkpointu bieżącego poziomu (zachowuje wynik z poprzednich domów i prezenty do oddania).
        public void RestartCurrentLevel()
        {
            ClearActiveAnimations();
            Time.timeScale = 1f;
            Paused = false;
            TotalScore = checkpointTotalScore;
            Sack.Clear();
            ToDeliver.Clear();
            foreach (Transform t in sackHolder) Destroy(t.gameObject);

            // Odtwórz dokładne prezenty/rózgę zapisane przy wejściu na ten poziom
            foreach (Transform tmpl in checkpointHolder)
            {
                var clone = Instantiate(tmpl.gameObject, sackHolder, false);
                clone.name = tmpl.name;
                clone.SetActive(false);
                var st = clone.GetComponent<Stealable>();
                if (st != null)
                {
                    st.delivered = false;
                    ToDeliver.Add(st);
                }
            }

            if (checkpointHouseIndex == 0 && ToDeliver.Count == 0)
                ToDeliver.Add(CreateBirchRod());

            int idx = Mathf.Clamp(checkpointHouseIndex, 0, Mathf.Max(0, HouseCount - 1));
            LoadHouse(idx, saveCheckpoint: false);
            player.ControlEnabled = false;
            SetCursor(false);
            BeginSpawning();
        }

        void SaveCheckpoint(int index)
        {
            checkpointHouseIndex = index;
            checkpointTotalScore = TotalScore;
            foreach (Transform t in checkpointHolder) Destroy(t.gameObject);

            for (int i = 0; i < ToDeliver.Count; i++)
            {
                var src = ToDeliver[i];
                if (src == null) continue;
                var clone = Instantiate(src.gameObject, checkpointHolder, false);
                clone.name = src.gameObject.name;
                clone.SetActive(false);
                var st = clone.GetComponent<Stealable>();
                if (st != null) st.delivered = false;
            }
        }

        public void ResumeGame()
        {
            if (State == GameState.Playing && Paused) SetPaused(false);
        }

        public void RestartGame() => ResetGame(false);

        public void ConfirmIntroNow()
        {
            if (State == GameState.Intro) BeginSpawning();
        }

        public void ContinueFromHouseDone()
        {
            if (State != GameState.HouseDone) return;
            if (IsLastHouse) State = GameState.Victory;
            else
            {
                LoadHouse(HouseIndex + 1);
                BeginSpawning();
            }
        }

        void BeginCutscene()
        {
            State = GameState.Cutscene;
            Cutscene = gameObject.AddComponent<OpeningCutscene>();
            var cam = player != null && player.cameraPivot != null
                ? player.cameraPivot.GetComponent<Camera>()
                : Camera.main;
            Cutscene.Begin(cam);
        }

        void EndCutscene()
        {
            if (Cutscene != null)
            {
                Cutscene.Skip();
                Destroy(Cutscene);
                Cutscene = null;
            }
            if (SpawnAnim != null)
            {
                SpawnAnim.Skip();
                Destroy(SpawnAnim);
                SpawnAnim = null;
            }
            if (ExitAnim != null)
            {
                ExitAnim.Skip();
                Destroy(ExitAnim);
                ExitAnim = null;
            }
            BeginSpawning();
        }

        void Update()
        {
            AlarmFlash = Mathf.Max(0f, AlarmFlash - Time.unscaledDeltaTime);
            var kb = Keyboard.current;

            if (State == GameState.Cutscene)
            {
                bool skip = kb != null && kb.anyKey.wasPressedThisFrame && Time.timeSinceLevelLoad > 0.25f;
                if (Cutscene == null || Cutscene.IsFinished || skip)
                    EndCutscene();
                return;
            }

            if (kb == null) return;
            bool confirm = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ||
                           kb.spaceKey.wasPressedThisFrame;

            switch (State)
            {
                case GameState.Title:
                    break;

                case GameState.Intro:
                    IntroLeft -= Time.deltaTime;
                    if (IntroLeft <= 0f) BeginSpawning();
                    break;

                case GameState.Spawning:
                    bool skipSpawn = SpawnAnim != null && SpawnAnim.Elapsed > 0.45f &&
                                     (confirm || kb.escapeKey.wasPressedThisFrame);
                    if (SpawnAnim == null || SpawnAnim.IsFinished || skipSpawn)
                        EndSpawning();
                    break;

                case GameState.Playing:
                    if (Paused) break;
                    if (kb.escapeKey.wasPressedThisFrame)
                    {
                        SetPaused(true);
                        break;
                    }
                    TimeLeft -= Time.deltaTime;
                    if (TimeLeft <= 0f)
                    {
                        TimeLeft = 0f;
                        Lose("Świt! Domownicy wstają, a Mikołaj wciąż jest w środku.");
                    }
                    break;

                case GameState.Exiting:
                    bool skipExit = ExitAnim != null && ExitAnim.Elapsed > 0.4f &&
                                    (confirm || kb.escapeKey.wasPressedThisFrame);
                    if (ExitAnim == null || ExitAnim.IsFinished || skipExit)
                        FinishExitHouse();
                    break;

                case GameState.HouseDone:
                case GameState.GameOver:
                case GameState.Victory:
                    break;
            }
        }

        // ------------------------------------------------------------------ domy

        void LoadHouse(int index, bool saveCheckpoint = true)
        {
            if (houseInstance)
            {
                houseInstance.SetActive(false); // żeby nie trafił do NavMesha
                Destroy(houseInstance);
            }

            HouseIndex = index;
            houseInstance = Instantiate(housePrefabs[index], Vector3.zero, Quaternion.identity);
            houseInstance.name = housePrefabs[index].name;
            House = houseInstance.GetComponent<HouseSetup>();

            Physics.SyncTransforms();
            HouseNav.Build(houseInstance.transform);
            GiftRandomizer.RandomizeHouse(House, houseInstance.transform);
            Physics.SyncTransforms();
            if (windowScenery != null)
                windowScenery.ConfigureForHouse(houseInstance.transform);

            Sack.Clear();
            DeliveringBirchRod = index == 0 && ToDeliver.Any(s => s != null && s.itemId == "BirchRod");
            // Na drugim poziomie (i kolejnych) pod choinkę zawsze kładziemy prezenty – jeśli worek z 1. domu był pusty,
            // dajemy 3 zapakowane pudełka prezentowe.
            if (index > 0 && ToDeliver.Count == 0)
            {
                for (int g = 0; g < 3; g++) ToDeliver.Add(CreateFallbackGiftBox(g));
            }
            if (saveCheckpoint) SaveCheckpoint(index);
            Delivered = ToDeliver.Count == 0;
            DeliveredCount = 0;
            Alarms = 0;
            TimeLeft = House.timeLimit;
            messageUntil = 0f;

            player.Teleport(House.playerSpawn);
            player.Interaction.ResetState();
        }

        void BeginIntro()
        {
            State = GameState.Intro;
            IntroLeft = introDuration;
            player.ControlEnabled = false;
            SetCursor(false);
        }

        void BeginSpawning()
        {
            if (SpawnAnim != null)
            {
                SpawnAnim.Skip();
                Destroy(SpawnAnim);
                SpawnAnim = null;
            }
            if (ExitAnim != null)
            {
                ExitAnim.Skip();
                Destroy(ExitAnim);
                ExitAnim = null;
            }
            State = GameState.Spawning;
            player.ControlEnabled = false;
            SetCursor(true);
            SpawnAnim = gameObject.AddComponent<ChimneySpawnAnimation>();
            SpawnAnim.Begin(player);
        }

        void EndSpawning()
        {
            if (SpawnAnim != null)
            {
                SpawnAnim.Skip();
                Destroy(SpawnAnim);
                SpawnAnim = null;
            }
            if (ExitAnim != null)
            {
                ExitAnim.Skip();
                Destroy(ExitAnim);
                ExitAnim = null;
            }
            StartPlaying();
        }

        void StartPlaying()
        {
            State = GameState.Playing;
            player.ControlEnabled = true;
            SetCursor(true);
            if (!Delivered)
            {
                bool randomTree = House != null && House.GetComponent<RandomTree>() != null;
                if (DeliveringBirchRod)
                {
                    ShowMessage(randomTree
                        ? "Najpierw znajdź choinkę i połóż pod nią rózgę!"
                        : "Najpierw połóż rózgę pod choinką!", 5f);
                }
                else
                {
                    ShowMessage(randomTree
                        ? "Znajdź choinkę – stoi w którymś pokoju – i zostaw pod nią prezenty!"
                        : "Najpierw zostaw prezenty pod choinką!", 4f);
                }
            }
        }

        void SetPaused(bool paused)
        {
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
            player.ControlEnabled = !paused;
            SetCursor(!paused);
        }

        static void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        // ------------------------------------------------------------------ akcje gracza

        public void Steal(Stealable s)
        {
            if (State != GameState.Playing || s.delivered) return;
            bool onList = IsOnList(s.itemId);
            Sack.Add(s);
            s.transform.SetParent(sackHolder, true);
            s.gameObject.SetActive(false);
            Sfx.PlayUI(Sfx.Pickup);

            if (onList && ListRemaining == 0)
            {
                if (Delivered)
                    ShowMessage("Lista kompletna! Wiej do komina!", 3f);
                else if (DeliveringBirchRod)
                    ShowMessage("Lista kompletna! Połóż jeszcze rózgę pod choinką!", 3.5f);
                else
                    ShowMessage("Lista kompletna! Zostaw jeszcze prezenty pod choinką!", 3.5f);
            }
            else if (onList) ShowMessage($"Mam: {s.DisplayName}!");
            else ShowMessage($"{s.DisplayName} – nie z listy, ale się przyda (+{pointsExtraItem})");
        }

        public void Deliver()
        {
            if (State != GameState.Playing || Delivered) return;
            var points = House.giftZone.dropPoints;
            for (int i = 0; i < ToDeliver.Count; i++)
            {
                var s = ToDeliver[i];
                var p = points[i % points.Length];
                s.transform.SetParent(houseInstance.transform, true);
                s.transform.SetPositionAndRotation(p.position + Vector3.up * (0.05f * (i / points.Length)),
                    Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                s.delivered = true;
                s.gameObject.SetActive(true);
            }
            DeliveredCount = ToDeliver.Count;
            ToDeliver.Clear();
            Delivered = true;
            Sfx.PlayUI(Sfx.Drop);
            ShowMessage(DeliveringBirchRod
                ? "Rózga leży pod choinką. Komin otwarty!"
                : "Prezenty leżą pod choinką. Komin otwarty!", 3.5f);
        }

        public void ExitHouse()
        {
            if (State != GameState.Playing || !Delivered) return;

            int listTotal = House.shoppingList.Count;
            int listGot = House.shoppingList.Count(IsStolen);
            int extras = Sack.Count(s => !IsOnList(s.itemId));
            bool complete = listGot == listTotal;

            Breakdown.Clear();
            int score = 0;
            score += Line($"Z listy: {listGot}/{listTotal} × {pointsListItem}", listGot * pointsListItem);
            if (extras > 0) score += Line($"Spoza listy: {extras} × {pointsExtraItem}", extras * pointsExtraItem);
            if (complete) score += Line("Komplet listy", pointsCompleteList);
            if (DeliveredCount > 0)
            {
                if (DeliveringBirchRod)
                    score += Line("Zostawiona rózga pod choinką", pointsPerGift);
                else
                    score += Line($"Oddane prezenty: {DeliveredCount} × {pointsPerGift}", DeliveredCount * pointsPerGift);
            }
            if (Alarms > 0) score += Line($"Alarmy: {Alarms} × −{alarmPenalty}", -Alarms * alarmPenalty);

            LastHouseScore = Mathf.Max(0, score);
            TotalScore += LastHouseScore;

            ToDeliver.Clear();
            ToDeliver.AddRange(Sack);

            State = GameState.Exiting;
            player.ControlEnabled = false;
            SetCursor(true);

            if (ExitAnim != null)
            {
                ExitAnim.Skip();
                Destroy(ExitAnim);
                ExitAnim = null;
            }
            var chimney = House != null ? House.GetComponentInChildren<ChimneyExit>() : null;
            ExitAnim = gameObject.AddComponent<ChimneyExitAnimation>();
            ExitAnim.Begin(player, chimney != null ? chimney.transform : null);
        }

        void FinishExitHouse()
        {
            if (ExitAnim != null)
            {
                ExitAnim.Skip();
                Destroy(ExitAnim);
                ExitAnim = null;
            }
            State = GameState.HouseDone;
            player.ControlEnabled = false;
            SetCursor(false);
            Sfx.PlayUI(Sfx.Win);
        }

        int Line(string label, int points)
        {
            Breakdown.Add($"{label} = {(points >= 0 ? "+" : "")}{points}");
            return points;
        }

        public void Caught(Resident by, string reason = null)
        {
            if (State != GameState.Playing) return;
            player.Interaction.ForceUnhide();
            Lose(reason ?? by.catchText);
        }

        void Lose(string reason)
        {
            State = GameState.GameOver;
            EndReason = reason;
            player.ControlEnabled = false;
            SetCursor(false);
            Sfx.PlayUI(Sfx.Caught);
        }

        void HandleAlarm(Vector3 position)
        {
            if (State != GameState.Playing) return;
            Alarms++;
            AlarmFlash = 1.2f;
            Sfx.PlayUI(Sfx.Siren, 0.8f);
            ShowMessage("ALARM! Cały dom się budzi!", 3f);
        }

        public void ShowMessage(string text, float duration = 2.5f)
        {
            message = text;
            messageUntil = Time.unscaledTime + duration;
        }

        // ------------------------------------------------------------------ rózga (poziom 1)

        Stealable CreateBirchRod()
        {
            var root = new GameObject("Rozga");
            root.transform.SetParent(sackHolder, false);
            var st = root.AddComponent<Stealable>();
            st.itemId = "BirchRod";

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mTwig = new Material(shader);
            mTwig.SetColor("_BaseColor", new Color(0.32f, 0.21f, 0.13f));
            mTwig.SetFloat("_Smoothness", 0.15f);

            var mTwigLight = new Material(shader);
            mTwigLight.SetColor("_BaseColor", new Color(0.48f, 0.36f, 0.24f));
            mTwigLight.SetFloat("_Smoothness", 0.18f);

            var mRibbon = new Material(shader);
            mRibbon.SetColor("_BaseColor", new Color(0.84f, 0.11f, 0.14f));
            mRibbon.SetFloat("_Smoothness", 0.45f);

            // Wiązka 7 gałązek brzozowych leżących płasko pod choinką (oś Z = długość rózgi)
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            visual.localPosition = new Vector3(0f, 0.045f, 0f);

            for (int i = 0; i < 7; i++)
            {
                float frac = (i - 3f) / 3f;
                float spreadYaw = frac * 11f;
                float spreadPitch = ((i % 3) - 1) * 3.5f;
                float len = 0.62f + (i % 2) * 0.08f;

                var twig = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                twig.name = "Twig_" + i;
                Destroy(twig.GetComponent<Collider>());
                twig.transform.SetParent(visual, false);
                twig.transform.localPosition = new Vector3(frac * 0.018f, ((i % 2) - 0.5f) * 0.010f, 0.06f);
                twig.transform.localRotation = Quaternion.Euler(90f + spreadPitch, spreadYaw, 0f);
                twig.transform.localScale = new Vector3(0.014f, len * 0.5f, 0.014f);
                twig.GetComponent<Renderer>().sharedMaterial = i % 2 == 0 ? mTwig : mTwigLight;

                // Drobna boczna witka
                if (i % 2 == 0)
                {
                    var branch = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    branch.name = "Branch_" + i;
                    Destroy(branch.GetComponent<Collider>());
                    branch.transform.SetParent(visual, false);
                    branch.transform.localPosition = new Vector3(frac * 0.048f, 0.01f, 0.22f);
                    branch.transform.localRotation = Quaternion.Euler(86f, spreadYaw + (i < 3 ? -18f : 18f), 0f);
                    branch.transform.localScale = new Vector3(0.008f, 0.11f, 0.008f);
                    branch.GetComponent<Renderer>().sharedMaterial = mTwigLight;
                }
            }

            // Czerwona wstążka wiążąca rózgę przy uchwycie + kokarda
            var wrap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            wrap.name = "RibbonWrap";
            Destroy(wrap.GetComponent<Collider>());
            wrap.transform.SetParent(visual, false);
            wrap.transform.localPosition = new Vector3(0f, 0f, -0.14f);
            wrap.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            wrap.transform.localScale = new Vector3(0.056f, 0.028f, 0.056f);
            wrap.GetComponent<Renderer>().sharedMaterial = mRibbon;

            for (int side = -1; side <= 1; side += 2)
            {
                var bow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bow.name = side < 0 ? "BowL" : "BowR";
                Destroy(bow.GetComponent<Collider>());
                bow.transform.SetParent(visual, false);
                bow.transform.localPosition = new Vector3(side * 0.038f, 0.026f, -0.14f);
                bow.transform.localRotation = Quaternion.Euler(0f, 0f, side * -20f);
                bow.transform.localScale = new Vector3(0.056f, 0.026f, 0.030f);
                bow.GetComponent<Renderer>().sharedMaterial = mRibbon;
            }

            root.SetActive(false);
            return st;
        }

        Stealable CreateFallbackGiftBox(int variant)
        {
            var root = new GameObject($"GiftBox_{variant}");
            root.transform.SetParent(sackHolder, false);
            var st = root.AddComponent<Stealable>();
            st.itemId = "GiftBox";

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Color[] boxColors =
            {
                new Color(0.82f, 0.12f, 0.16f),
                new Color(0.14f, 0.56f, 0.26f),
                new Color(0.16f, 0.38f, 0.80f),
            };
            Color[] ribbonColors =
            {
                new Color(0.96f, 0.78f, 0.22f),
                new Color(0.92f, 0.18f, 0.20f),
                new Color(0.96f, 0.96f, 0.98f),
            };

            var mBox = new Material(shader);
            mBox.SetColor("_BaseColor", boxColors[variant % boxColors.Length]);
            mBox.SetFloat("_Smoothness", 0.30f);

            var mRib = new Material(shader);
            mRib.SetColor("_BaseColor", ribbonColors[variant % ribbonColors.Length]);
            mRib.SetFloat("_Smoothness", 0.55f);

            Vector3 sz = variant == 0 ? new Vector3(0.36f, 0.28f, 0.36f)
                : variant == 1 ? new Vector3(0.42f, 0.22f, 0.30f)
                : new Vector3(0.30f, 0.34f, 0.30f);

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);

            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(box.GetComponent<Collider>());
            box.transform.SetParent(visual, false);
            box.transform.localPosition = new Vector3(0f, sz.y * 0.5f, 0f);
            box.transform.localScale = sz;
            box.GetComponent<Renderer>().sharedMaterial = mBox;

            var ribA = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(ribA.GetComponent<Collider>());
            ribA.transform.SetParent(visual, false);
            ribA.transform.localPosition = new Vector3(0f, sz.y * 0.5f, 0f);
            ribA.transform.localScale = new Vector3(sz.x + 0.012f, sz.y + 0.012f, 0.055f);
            ribA.GetComponent<Renderer>().sharedMaterial = mRib;

            var ribB = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(ribB.GetComponent<Collider>());
            ribB.transform.SetParent(visual, false);
            ribB.transform.localPosition = new Vector3(0f, sz.y * 0.5f, 0f);
            ribB.transform.localScale = new Vector3(0.055f, sz.y + 0.012f, sz.z + 0.012f);
            ribB.GetComponent<Renderer>().sharedMaterial = mRib;

            root.SetActive(false);
            return st;
        }
    }
}
