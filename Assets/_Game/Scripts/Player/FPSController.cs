using UnityEngine;
using UnityEngine.InputSystem;

namespace SantaHeist
{
    /// Prototypowy kontroler FPS Mikołaja: chód, bieg (głośny), kucanie (cichy, pod laserami),
    /// hałas kroków na skrzypiących deskach, popychanie wazonów, chowanie się.
    [RequireComponent(typeof(CharacterController))]
    public class FPSController : MonoBehaviour
    {
        public Transform cameraPivot;

        [Header("Ruch (m/s)")]
        public float walkSpeed = 3f;
        public float sprintSpeed = 5.5f;
        public float crouchSpeed = 1.6f;
        public float gravity = -20f;

        [Header("Mysz")]
        public float mouseSensitivity = 0.1f;
        public const string PrefMouseSensitivity = "CC_MouseSensitivity";
        public static float SensitivityMultiplier { get; private set; } = 1f;

        public static void SetSensitivityMultiplier(float mult)
        {
            SensitivityMultiplier = Mathf.Clamp(mult, 0.25f, 3f);
            PlayerPrefs.SetFloat(PrefMouseSensitivity, SensitivityMultiplier);
        }

        [Header("Wysokość")]
        public float standHeight = 1.8f;
        public float crouchHeight = 1.0f;
        public float eyeBelowTop = 0.15f;

        [Header("Hałas")]
        public float sprintNoise = 6f;
        public float stepInterval = 0.5f;
        public float pushImpulse = 0.35f;

        [Header("Kondycja (bieg)")]
        [Tooltip("Ile sekund biegu na pełnym pasku")]
        public float sprintDuration = 4f;
        [Tooltip("Ile sekund trwa odnowienie pełnego paska")]
        public float staminaRegenTime = 6f;
        [Tooltip("Po ilu sekundach od biegu zaczyna się odnawiać")]
        public float staminaRegenDelay = 0.8f;
        [Tooltip("Po wyczerpaniu można znów biec dopiero od tego poziomu")]
        public float staminaRecoverLevel = 0.35f;

        [Header("Animacja kamery (headbob)")]
        public float bobWalkFreq = 8.5f;
        public float bobWalkAmpY = 0.055f;
        public float bobWalkAmpX = 0.032f;
        public float bobWalkRoll = 0.85f;
        public float bobSprintFreq = 12.5f;
        public float bobSprintAmpY = 0.095f;
        public float bobSprintAmpX = 0.055f;
        public float bobSprintRoll = 1.65f;
        public float bobCrouchFreq = 5.8f;
        public float bobCrouchAmpY = 0.030f;
        public float bobCrouchAmpX = 0.022f;
        public float bobCrouchRoll = 0.55f;
        public float strafeTilt = 1.1f;
        public float idleBreathAmp = 0.008f;
        public float bobSmooth = 10f;

        public bool ControlEnabled { get; set; }
        public bool IsHidden { get; private set; }
        /// Jak bardzo można patrzeć w górę/dół przez szparę w szafie (stopnie).
        const float HiddenPitch = 25f;
        float defaultNearClip = -1f;
        public bool IsCrouching { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsMoving { get; private set; }
        public float Stamina { get; private set; } = 1f;
        public bool Exhausted { get; private set; }
        public float Height => cc.height;
        public Vector3 EyePosition => cameraPivot.position;
        public Vector3 ChestPosition => transform.position + Vector3.up * (cc.height * 0.5f);
        public PlayerInteraction Interaction { get; private set; }

        [System.NonSerialized] public CreakyFloor currentCreaky;

        CharacterController cc;
        float pitch, vy, stepTimer, regenWait;
        float bobPhase, breathPhase;
        Vector2 bobOffset;
        float camRoll;

        void Awake()
        {
            SensitivityMultiplier = Mathf.Clamp(PlayerPrefs.GetFloat(PrefMouseSensitivity, 1f), 0.25f, 3f);
            cc = GetComponent<CharacterController>();
            Interaction = GetComponent<PlayerInteraction>();
            if (GetComponent<LetterViewModel>() == null)
                gameObject.AddComponent<LetterViewModel>();
        }

        public void Teleport(Transform point)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(point.position, Quaternion.Euler(0f, point.eulerAngles.y, 0f));
            pitch = 0f;
            vy = 0f;
            IsHidden = false;
            var cam = cameraPivot != null ? cameraPivot.GetComponent<Camera>() : null;
            if (cam != null && defaultNearClip > 0f) cam.nearClipPlane = defaultNearClip;
            IsCrouching = false;
            cc.height = standHeight;
            cc.center = new Vector3(0f, standHeight / 2f, 0f);
            currentCreaky = null;
            Stamina = 1f;
            Exhausted = false;
            bobPhase = 0f;
            bobOffset = Vector2.zero;
            camRoll = 0f;
            cc.enabled = true;
            ApplyCamera();
        }

        /// Chowanie się / wychodzenie z kryjówki. facing = kierunek „do pokoju”.
        public void SetHidden(bool hidden, Vector3 position, Vector3 facing, float hiddenNearClip = 0f)
        {
            // w szafie: przycięcie bliskiej płaszczyzny kamery za drzwiami (inaczej widać od środka uchwyt)
            var cam = cameraPivot != null ? cameraPivot.GetComponent<Camera>() : null;
            if (cam != null)
            {
                if (defaultNearClip < 0f) defaultNearClip = cam.nearClipPlane;
                cam.nearClipPlane = hidden && hiddenNearClip > 0f ? hiddenNearClip : defaultNearClip;
            }

            cc.enabled = false;
            facing.y = 0f;
            transform.SetPositionAndRotation(position,
                facing.sqrMagnitude > 0.001f ? Quaternion.LookRotation(facing) : transform.rotation);
            pitch = 0f;
            IsHidden = hidden;
            IsMoving = false;
            IsSprinting = false;
            currentCreaky = null;
            bobOffset = Vector2.zero;
            camRoll = 0f;
            if (!hidden) cc.enabled = true;
            ApplyCamera();
        }

        void Update()
        {
            if (!ControlEnabled)
            {
                IsMoving = false;
                IsSprinting = false;
                return;
            }

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null) return;

            if (mouse != null)
            {
                Vector2 md = mouse.delta.ReadValue() * (mouseSensitivity * SensitivityMultiplier);
                if (IsHidden)
                {
                    // w szafie stoimy przodem do szpary w drzwiach – bez obracania, tylko lekko góra/dół
                    pitch = Mathf.Clamp(pitch - md.y, -HiddenPitch, HiddenPitch);
                }
                else
                {
                    transform.Rotate(0f, md.x, 0f);
                    pitch = Mathf.Clamp(pitch - md.y, -85f, 85f);
                }
            }

            if (IsHidden)
            {
                IsSprinting = false;
                UpdateStamina();
                ApplyCamera();
                return;
            }

            // kucanie
            bool wantCrouch = kb.cKey.isPressed || kb.leftCtrlKey.isPressed;
            if (!wantCrouch && IsCrouching && !CanStand()) wantCrouch = true;
            IsCrouching = wantCrouch;
            float targetH = IsCrouching ? crouchHeight : standHeight;
            if (!Mathf.Approximately(cc.height, targetH))
            {
                cc.height = Mathf.MoveTowards(cc.height, targetH, 5f * Time.deltaTime);
                cc.center = new Vector3(0f, cc.height / 2f, 0f);
            }

            // ruch
            var input = new Vector2(
                (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0),
                (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0));
            if (input.sqrMagnitude > 1f) input.Normalize();
            IsMoving = input.sqrMagnitude > 0.01f;
            IsSprinting = IsMoving && !IsCrouching && kb.leftShiftKey.isPressed && !Exhausted && Stamina > 0f;
            UpdateStamina();
            float speed = IsCrouching ? crouchSpeed : IsSprinting ? sprintSpeed : walkSpeed;

            Vector3 move = (transform.right * input.x + transform.forward * input.y) * speed;
            if (cc.isGrounded && vy < 0f) vy = -2f;
            vy += gravity * Time.deltaTime;
            move.y = vy;
            cc.Move(move * Time.deltaTime);
            UpdateHeadBob(input.x);
            ApplyCamera();

            // kroki
            if (IsMoving && cc.isGrounded)
            {
                stepTimer -= Time.deltaTime * (speed / walkSpeed);
                if (stepTimer <= 0f)
                {
                    stepTimer = stepInterval;
                    Step();
                }
            }
            else stepTimer = Mathf.Min(stepTimer, 0.1f);
        }

        void UpdateStamina()
        {
            if (IsSprinting)
            {
                Stamina = Mathf.Max(0f, Stamina - Time.deltaTime / sprintDuration);
                regenWait = staminaRegenDelay;
                if (Stamina <= 0f) Exhausted = true;
            }
            else
            {
                regenWait -= Time.deltaTime;
                if (regenWait <= 0f) Stamina = Mathf.Min(1f, Stamina + Time.deltaTime / staminaRegenTime);
                if (Exhausted && Stamina >= staminaRecoverLevel) Exhausted = false;
            }
        }

        void UpdateHeadBob(float strafeInput)
        {
            float dt = Time.deltaTime;
            float horizSpeed = new Vector2(cc.velocity.x, cc.velocity.z).magnitude;
            bool walking = IsMoving && cc.isGrounded && horizSpeed > 0.15f;

            Vector2 targetOffset = Vector2.zero;
            float targetRoll = -strafeInput * strafeTilt;

            if (walking)
            {
                float freq = IsCrouching ? bobCrouchFreq : IsSprinting ? bobSprintFreq : bobWalkFreq;
                float ampY = IsCrouching ? bobCrouchAmpY : IsSprinting ? bobSprintAmpY : bobWalkAmpY;
                float ampX = IsCrouching ? bobCrouchAmpX : IsSprinting ? bobSprintAmpX : bobWalkAmpX;
                float rollAmp = IsCrouching ? bobCrouchRoll : IsSprinting ? bobSprintRoll : bobWalkRoll;

                bobPhase += dt * freq;
                targetOffset.x = Mathf.Cos(bobPhase) * ampX;
                targetOffset.y = Mathf.Sin(bobPhase * 2f) * ampY;
                targetRoll += Mathf.Cos(bobPhase) * rollAmp;
            }
            else
            {
                breathPhase += dt * 1.8f;
                targetOffset.y = Mathf.Sin(breathPhase) * idleBreathAmp;
                targetRoll = 0f;
            }

            float k = 1f - Mathf.Exp(-bobSmooth * dt);
            bobOffset = Vector2.Lerp(bobOffset, targetOffset, k);
            camRoll = Mathf.Lerp(camRoll, targetRoll, k);
        }

        void ApplyCamera()
        {
            cameraPivot.localPosition = new Vector3(bobOffset.x, cc.height - eyeBelowTop + bobOffset.y, 0f);
            cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, camRoll);
        }

        void Step()
        {
            float radius = IsSprinting ? sprintNoise : 0f;
            if (currentCreaky != null && !IsCrouching)
            {
                radius = Mathf.Max(radius, IsSprinting ? currentCreaky.sprintRadius : currentCreaky.walkRadius);
                Sfx.Play(Sfx.Creak, transform.position, IsSprinting ? 1f : 0.7f);
            }
            if (radius > 0f) NoiseSystem.Emit(transform.position, radius);
        }

        bool CanStand()
        {
            Vector3 start = transform.position + Vector3.up * cc.radius;
            float dist = standHeight - cc.radius * 2f + 0.05f;
            return !Physics.SphereCast(start, cc.radius * 0.9f, Vector3.up, out _, dist,
                ~(1 << HouseNav.IgnoreRaycastLayer), QueryTriggerInteraction.Ignore);
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var rb = hit.rigidbody;
            if (rb == null || rb.isKinematic) return;
            if (hit.moveDirection.y < -0.3f) return;
            var dir = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z).normalized;
            float top = hit.collider.bounds.max.y;
            var at = new Vector3(hit.point.x, Mathf.Lerp(hit.point.y, top, 0.8f), hit.point.z);
            rb.AddForceAtPosition(dir * pushImpulse * (IsSprinting ? 2f : 1f), at, ForceMode.Impulse);
        }
    }
}
