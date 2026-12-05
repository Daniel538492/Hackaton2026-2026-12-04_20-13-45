using UnityEngine;

namespace SantaHeist
{
    /// Wiązka lasera na wysokości ~1,3 m: przejście na stojąco = alarm, kucając przechodzisz.
    /// Opcjonalnie miga (włączona/wyłączona).
    public class LaserBeam : MonoBehaviour
    {
        public LineRenderer line;
        public bool blinking;
        public float onTime = 2f;
        public float offTime = 1.5f;
        public float cooldown = 4f;

        bool active = true;
        float t, cd;

        void Update()
        {
            cd -= Time.deltaTime;
            var gm = GameManager.I;
            if (!blinking || gm == null || gm.State != GameState.Playing || gm.Paused) return;
            t += Time.deltaTime;
            bool on = t % (onTime + offTime) < onTime;
            if (on != active)
            {
                active = on;
                if (line) line.enabled = on;
            }
        }

        void OnTriggerStay(Collider other)
        {
            if (!active || cd > 0f) return;
            var gm = GameManager.I;
            if (gm == null || gm.State != GameState.Playing) return;
            var p = other.GetComponent<FPSController>();
            if (p == null || p.IsHidden) return;
            cd = cooldown;
            NoiseSystem.Alarm(p.transform.position);
        }
    }
}
