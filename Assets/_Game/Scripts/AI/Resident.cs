using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SantaHeist
{
    public enum ResidentState { Sleeping, Waking, Investigating, LookingAround, Chasing, Searching, Returning }

    /// Domownik (albo pies): śpi, budzi go hałas lub alarm, sprawdza miejsce, goni Mikołaja,
    /// szuka go, a potem wraca spać.
    [RequireComponent(typeof(NavMeshAgent))]
    public class Resident : MonoBehaviour
    {
        public static readonly List<Resident> All = new List<Resident>();

        public static bool AnyChasing
        {
            get
            {
                foreach (var r in All)
                    if (r.State == ResidentState.Chasing) return true;
                return false;
            }
        }

        [Header("Opis")]
        public string displayName = "Tata";
        public string catchText = "Tata złapał Mikołaja!";

        [Header("Części")]
        public Transform body;
        public Transform sleepPose;
        public Transform wakePoint;
        public TextMesh icon;
        public Light flashlight;
        public bool liesDown = true;
        public Vector3 lyingBodyEuler = new Vector3(90f, 0f, 0f);
        public Vector3 lyingBodyOffset = new Vector3(0f, 0.25f, -0.8f);
        public float eyeHeight = 1.6f;

        [Header("Zmysły")]
        public float hearingMultiplier = 1f;
        public float viewDistance = 10f;
        public float viewHalfAngle = 45f;
        [Tooltip("Z tej odległości czuje gracza za plecami")]
        public float closeSenseDistance = 1.6f;
        public float catchDistance = 1.1f;

        [Header("Pościg")]
        [Tooltip("Pole widzenia w pościgu (pół kąta). Goniący obiega meble bokiem/tyłem do gracza – nie może go wtedy gubić.")]
        public float chaseHalfAngle = 120f;
        [Tooltip("Przez tyle sekund po zniknięciu z oczu domownik nadal wie, gdzie biegniesz (słyszy kroki, domyśla się)")]
        public float trackAfterLost = 2f;
        [Tooltip("W pościgu słyszy biegnącego/idącego gracza z tej odległości nawet bez widoczności (kucanie = cicho)")]
        public float chaseHearDistance = 5f;

        [Header("Ruch (m/s)")]
        public float walkSpeed = 1.6f;
        public float investigateSpeed = 2.6f;
        public float chaseSpeed = 4.2f;

        [Header("Czasy (s)")]
        public float wakeDelay = 1.2f;
        public float lookAroundTime = 3f;
        public float loseSightTime = 4f;
        public float searchTime = 4f;

        public ResidentState State { get; private set; }

        NavMeshAgent agent;
        Vector3 target, lastSeen;
        float timer, lost, repath, openTimer, turnDir = 1f;
        HideSpot suspectHide;
        Vector3 bodyStandPos;
        Quaternion bodyStandRot;

        static int BlockMask => ~(1 << HouseNav.IgnoreRaycastLayer);
        static FPSController Player => GameManager.I ? GameManager.I.player : null;
        static bool GameActive => GameManager.I && GameManager.I.State == GameState.Playing && !GameManager.I.Paused;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            agent.enabled = false;
            bodyStandPos = body.localPosition;
            bodyStandRot = body.localRotation;
            if (icon)
            {
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                icon.font = font;
                icon.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
        }

        void OnEnable()
        {
            All.Add(this);
            IgnoreCollisionsWithOtherResidents();
            NoiseSystem.OnNoise += OnNoise;
            NoiseSystem.OnAlarm += OnAlarm;
        }

        void IgnoreCollisionsWithOtherResidents()
        {
            var myCols = GetComponentsInChildren<Collider>(true);
            if (myCols.Length == 0) return;
            for (int i = 0; i < All.Count; i++)
            {
                var other = All[i];
                if (other == null || other == this) continue;
                var otherCols = other.GetComponentsInChildren<Collider>(true);
                for (int a = 0; a < myCols.Length; a++)
                    for (int b = 0; b < otherCols.Length; b++)
                        if (myCols[a] != null && otherCols[b] != null)
                            Physics.IgnoreCollision(myCols[a], otherCols[b], true);
            }
        }

        void OnDisable()
        {
            All.Remove(this);
            NoiseSystem.OnNoise -= OnNoise;
            NoiseSystem.OnAlarm -= OnAlarm;
        }

        void Start() => Sleep();

        // ------------------------------------------------------------------ zmysły

        void OnNoise(Vector3 pos, float radius)
        {
            if (!GameActive || State == ResidentState.Chasing) return;
            var house = GameManager.I.House;
            float r = radius * hearingMultiplier * (house ? house.hearingMultiplier : 1f);
            Vector3 ear = transform.position + Vector3.up * (liesDown && State == ResidentState.Sleeping ? 0.4f : eyeHeight);
            if (Mathf.Abs(pos.y - transform.position.y) > 1.5f) r *= 0.6f;
            if (Physics.Linecast(ear, pos + Vector3.up * 0.5f, BlockMask, QueryTriggerInteraction.Ignore)) r *= 0.5f;
            if ((pos - ear).sqrMagnitude <= r * r) Alert(pos);
        }

        void OnAlarm(Vector3 pos)
        {
            if (!GameActive || State == ResidentState.Chasing) return;
            Alert(pos);
        }

        void Alert(Vector3 pos)
        {
            target = pos;
            if (State == ResidentState.Sleeping)
            {
                State = ResidentState.Waking;
                timer = wakeDelay;
                SetIcon("?", Color.yellow);
                Sfx.Play(Sfx.Huh, transform.position, 0.8f);
            }
            else if (State != ResidentState.Waking)
            {
                GoInvestigate();
            }
        }

        bool CanSeePlayer(bool ignoreHidden = false)
        {
            var p = Player;
            if (p == null || (p.IsHidden && !ignoreHidden)) return false;
            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            float range = viewDistance * (p.IsCrouching ? 0.7f : 1f);
            // w pościgu domownik „trzyma” gracza wzrokiem, nawet gdy biegnie bokiem dookoła stołu
            float halfAngle = State == ResidentState.Chasing ? chaseHalfAngle : viewHalfAngle;
            return SeesPoint(eye, p.EyePosition, range, halfAngle) || SeesPoint(eye, p.ChestPosition, range, halfAngle);
        }

        /// W pościgu: słyszy gracza, który idzie albo biegnie niedaleko (bez kucania), także zza mebla czy rogu.
        bool HearsPlayerInChase()
        {
            var p = Player;
            if (p == null || p.IsHidden || !p.IsMoving || p.IsCrouching) return false;
            float d = Vector3.Distance(transform.position, p.transform.position);
            return d < chaseHearDistance * (p.IsSprinting ? 1.6f : 1f);
        }

        bool SeesPoint(Vector3 eye, Vector3 point, float range, float halfAngle)
        {
            Vector3 to = point - eye;
            float d = to.magnitude;
            if (d > range) return false;
            if (d > closeSenseDistance && Vector3.Angle(transform.forward, to) > halfAngle) return false;
            return !Physics.Linecast(eye, point, BlockMask, QueryTriggerInteraction.Ignore);
        }

        /// Wywoływane, zanim gracz wejdzie do kryjówki: każdy obudzony domownik, który to widzi,
        /// zapamiętuje szafę, idzie do niej, otwiera ją i łapie Mikołaja.
        public static void NotifyPlayerHiding(HideSpot spot)
        {
            foreach (var r in All)
            {
                if (r.State == ResidentState.Sleeping || r.State == ResidentState.Waking) continue;
                if (!r.CanSeePlayer(true)) continue;
                if (r.State != ResidentState.Chasing) r.StartChase();
                r.suspectHide = spot;
                r.openTimer = 0f;
            }
        }

        /// Domownik, który widział, jak gracz wchodzi do tej kryjówki (albo null).
        public static Resident HunterOf(HideSpot spot)
        {
            if (spot == null) return null;
            foreach (var r in All)
                if (r.suspectHide == spot)
                    return r;
            return null;
        }

        // ------------------------------------------------------------------ stany

        void Update()
        {
            if (!GameActive)
            {
                if (agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
                return;
            }
            if (agent.enabled && agent.isOnNavMesh) agent.isStopped = false;

            switch (State)
            {
                case ResidentState.Waking:
                    timer -= Time.deltaTime;
                    if (timer <= 0f)
                    {
                        StandUp();
                        GoInvestigate();
                    }
                    break;

                case ResidentState.Investigating:
                    if (LookForPlayer()) break;
                    if (Arrived()) StartLookingAround(lookAroundTime);
                    break;

                case ResidentState.LookingAround:
                    if (LookForPlayer()) break;
                    transform.Rotate(0f, 100f * turnDir * Time.deltaTime, 0f);
                    timer -= Time.deltaTime;
                    if (timer <= 0f) GoReturn();
                    break;

                case ResidentState.Chasing:
                    UpdateChase();
                    break;

                case ResidentState.Searching:
                    if (LookForPlayer()) break;
                    if (Arrived()) StartLookingAround(searchTime);
                    break;

                case ResidentState.Returning:
                    if (LookForPlayer()) break;
                    if (Arrived()) Sleep();
                    break;
            }
        }

        void UpdateChase()
        {
            var p = Player;
            repath -= Time.deltaTime;

            if (suspectHide != null)
            {
                bool stillInside = p.IsHidden && p.Interaction.HiddenIn == suspectHide;
                if (!stillInside)
                {
                    // wyszedł z szafy, zanim domownik doszedł – zwykły pościg
                    suspectHide = null;
                    openTimer = 0f;
                }
                else if (openTimer > 0f)
                {
                    // otwiera szafę
                    FaceTowards(suspectHide.transform.position);
                    openTimer -= Time.deltaTime;
                    if (openTimer <= 0f)
                        GameManager.I.Caught(this,
                            $"{displayName} widział, jak wchodzisz do szafy – otworzył ją i złapał Mikołaja!");
                    return;
                }
                else
                {
                    Vector3 door = suspectHide.exitPoint.position;
                    if (repath <= 0f) { SetDestination(door); repath = 0.3f; }
                    if (FlatDistance(transform.position, door) < 1.2f)
                    {
                        openTimer = 0.9f;
                        if (agent.isOnNavMesh) agent.ResetPath();
                        Sfx.Play(Sfx.Creak, suspectHide.transform.position, 1f);
                        GameManager.I.ShowMessage($"{displayName} otwiera szafę…", 2f);
                    }
                    return;
                }
            }

            if (CanSeePlayer() || HearsPlayerInChase())
            {
                lastSeen = p.transform.position;
                lost = 0f;
                if (repath <= 0f) { SetDestination(lastSeen); repath = 0.2f; }
            }
            else
            {
                lost += Time.deltaTime;
                // tuż po zgubieniu z oczu nadal wie, dokąd uciekasz (jak człowiek, który słyszy kroki za rogiem)
                if (lost < trackAfterLost && !p.IsHidden)
                {
                    lastSeen = p.transform.position;
                    if (repath <= 0f) { SetDestination(lastSeen); repath = 0.25f; }
                }
                if (lost > loseSightTime)
                {
                    State = ResidentState.Searching;
                    agent.speed = investigateSpeed;
                    SetDestination(lastSeen);
                    SetIcon("?", Color.yellow);
                    return;
                }
            }

            if (!p.IsHidden && FlatDistance(transform.position, p.transform.position) < catchDistance &&
                Mathf.Abs(p.transform.position.y - transform.position.y) < 1.2f)
                GameManager.I.Caught(this);
        }

        bool LookForPlayer()
        {
            if (!CanSeePlayer()) return false;
            StartChase();
            return true;
        }

        void StartChase()
        {
            State = ResidentState.Chasing;
            agent.speed = chaseSpeed;
            lost = 0f;
            repath = 0f;
            suspectHide = null;
            lastSeen = Player.transform.position;
            SetIcon("!", Color.red);
            Sfx.Play(Sfx.Alert, transform.position);
            GameManager.I.ShowMessage($"{displayName} cię widzi! Uciekaj albo się schowaj!", 3f);
        }

        void GoInvestigate()
        {
            State = ResidentState.Investigating;
            agent.speed = investigateSpeed;
            SetDestination(target);
            SetIcon("?", Color.yellow);
        }

        void StartLookingAround(float duration)
        {
            State = ResidentState.LookingAround;
            timer = duration;
            turnDir = Random.value < 0.5f ? -1f : 1f;
            SetIcon("?", Color.yellow);
        }

        void GoReturn()
        {
            State = ResidentState.Returning;
            agent.speed = walkSpeed;
            SetDestination(wakePoint ? wakePoint.position : transform.position);
            SetIcon("…", Color.white);
        }

        void Sleep()
        {
            State = ResidentState.Sleeping;
            suspectHide = null;
            openTimer = 0f;
            if (agent.enabled) agent.enabled = false;
            if (sleepPose) transform.SetPositionAndRotation(sleepPose.position, sleepPose.rotation);
            if (liesDown)
            {
                body.localRotation = Quaternion.Euler(lyingBodyEuler);
                body.localPosition = lyingBodyOffset;
            }
            if (flashlight) flashlight.enabled = false;
            SetIcon("Zzz", new Color(0.7f, 0.8f, 1f));
        }

        void StandUp()
        {
            body.localPosition = bodyStandPos;
            body.localRotation = bodyStandRot;
            Vector3 p = wakePoint ? wakePoint.position : transform.position;
            HouseNav.Sample(p, 3f, out p);
            transform.position = p;
            agent.agentTypeID = HouseNav.AgentTypeId;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            agent.enabled = true;
            agent.Warp(p);
            if (flashlight) flashlight.enabled = true;
        }

        void SetDestination(Vector3 p)
        {
            if (!agent.enabled || !agent.isOnNavMesh) return;
            if (HouseNav.Sample(p, 2.5f, out var onMesh)) agent.SetDestination(onMesh);
        }

        bool Arrived()
        {
            if (!agent.enabled || !agent.isOnNavMesh) return true;
            return !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.3f;
        }

        void FaceTowards(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 360f * Time.deltaTime);
        }

        static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        // ------------------------------------------------------------------ ikonka

        void SetIcon(string text, Color color)
        {
            if (!icon) return;
            icon.text = text;
            icon.color = color;
        }

        void LateUpdate()
        {
            if (!icon) return;
            var cam = Camera.main;
            if (cam) icon.transform.rotation = cam.transform.rotation;
            if (State == ResidentState.Sleeping)
                icon.transform.localPosition = new Vector3(0f, 1.2f + 0.1f * Mathf.Sin(Time.time * 2f), 0f);
            else
                icon.transform.localPosition = new Vector3(0f, eyeHeight + 0.5f, 0f);
        }
    }
}
