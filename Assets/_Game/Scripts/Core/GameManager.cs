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
        public string Message => Time.unscaledTime < messageUntil ? message : null;

        GameObject houseInstance;
        Transform sackHolder;

        public bool IsOnList(string id) => House != null && House.shoppingList.Contains(id);
        public bool IsStolen(string id) => Sack.Any(s => s.itemId == id);
        public int ListRemaining => House == null ? 0 : House.shoppingList.Count(id => !IsStolen(id));

        void Awake()
        {
            I = this;
            sackHolder = new GameObject("Sack").transform;
            sackHolder.SetParent(transform, false);
            if (GetComponent<MusicManager>() == null)
                gameObject.AddComponent<MusicManager>();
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

        void ResetGame(bool playOpening = false)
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
            Time.timeScale = 1f;
            Paused = false;
            TotalScore = 0;
            Sack.Clear();
            ToDeliver.Clear();
            foreach (Transform t in sackHolder) Destroy(t.gameObject);
            LoadHouse(0);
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
                    if (confirm) BeginSpawning();
                    break;

                case GameState.Intro:
                    IntroLeft -= Time.deltaTime;
                    if (IntroLeft <= 0f || confirm) BeginSpawning();
                    break;

                case GameState.Spawning:
                    bool skipSpawn = SpawnAnim != null && SpawnAnim.Elapsed > 0.45f &&
                                     (confirm || kb.escapeKey.wasPressedThisFrame);
                    if (SpawnAnim == null || SpawnAnim.IsFinished || skipSpawn)
                        EndSpawning();
                    break;

                case GameState.Playing:
                    if (kb.escapeKey.wasPressedThisFrame) SetPaused(!Paused);
                    if (Paused)
                    {
                        if (kb.rKey.wasPressedThisFrame) ResetGame();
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
                    if (confirm)
                    {
                        if (IsLastHouse) State = GameState.Victory;
                        else
                        {
                            LoadHouse(HouseIndex + 1);
                            BeginSpawning();
                        }
                    }
                    break;

                case GameState.GameOver:
                case GameState.Victory:
                    if (kb.rKey.wasPressedThisFrame || confirm) ResetGame();
                    break;
            }
        }

        // ------------------------------------------------------------------ domy

        void LoadHouse(int index)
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
            GiftRandomizer.RandomizeHouse(House, houseInstance.transform);
            Physics.SyncTransforms();
            HouseNav.Build(houseInstance.transform);

            Sack.Clear();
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
                ShowMessage(House.GetComponent<RandomTree>()
                    ? "Znajdź choinkę – stoi w którymś pokoju – i zostaw pod nią prezenty!"
                    : "Najpierw zostaw prezenty pod choinką!", 4f);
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

            if (onList && ListRemaining == 0) ShowMessage("Lista kompletna! Wiej do komina!", 3f);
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
            ShowMessage("Prezenty leżą pod choinką. Komin otwarty!", 3f);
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
                score += Line($"Oddane prezenty: {DeliveredCount} × {pointsPerGift}", DeliveredCount * pointsPerGift);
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
    }
}
