using System.Collections.Generic;
using UnityEngine;

namespace SantaHeist
{
    /// Kamera bezpieczeństwa: obraca się w lewo i prawo, widoczny stożek światła.
    /// Gdy widzi gracza przez detectTime sekund, włącza alarm.
    public class SecurityCamera : MonoBehaviour
    {
        public static readonly List<SecurityCamera> All = new List<SecurityCamera>();

        public static float MaxDetection
        {
            get
            {
                float m = 0f;
                foreach (var c in All) m = Mathf.Max(m, c.Detection);
                return m;
            }
        }

        public Transform head;
        public Light cone;
        public Renderer led;

        [Header("Ruch")]
        public float sweepAngle = 45f;
        public float sweepPeriod = 7f;
        public float pitch = 30f;

        [Header("Wykrywanie")]
        public float range = 9f;
        public float halfAngle = 24f;
        public float detectTime = 1f;
        public float cooldown = 5f;

        public float Detection { get; private set; }

        float t, cd;
        Color idleColor;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Start()
        {
            t = Random.value * sweepPeriod;
            if (cone) idleColor = cone.color;
            head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || gm.State != GameState.Playing || gm.Paused) return;

            t += Time.deltaTime;
            float yaw = Mathf.Sin(t / sweepPeriod * Mathf.PI * 2f) * sweepAngle;
            head.localRotation = Quaternion.Euler(pitch, yaw, 0f);

            cd -= Time.deltaTime;
            bool seen = cd <= 0f && SeesPlayer(gm.player);
            Detection = Mathf.Clamp01(Detection + (seen ? Time.deltaTime / detectTime : -Time.deltaTime * 0.5f));
            if (cone) cone.color = Color.Lerp(idleColor, Color.red, Detection);

            if (Detection >= 1f)
            {
                Detection = 0f;
                cd = cooldown;
                NoiseSystem.Alarm(gm.player.transform.position);
            }
        }

        bool SeesPlayer(FPSController p)
        {
            if (p == null || p.IsHidden) return false;
            return Sees(p.EyePosition) || Sees(p.ChestPosition);
        }

        bool Sees(Vector3 target)
        {
            Vector3 origin = head.position + head.forward * 0.25f;
            Vector3 to = target - origin;
            if (to.magnitude > range) return false;
            if (Vector3.Angle(head.forward, to) > halfAngle) return false;
            return !Physics.Linecast(origin, target, ~(1 << HouseNav.IgnoreRaycastLayer), QueryTriggerInteraction.Ignore);
        }
    }
}
