using UnityEngine;

namespace SantaHeist
{
    /// Piszcząca zabawka na podłodze: nadepnięcie = głośny hałas (kucając o połowę ciszej).
    public class SqueakyToy : MonoBehaviour
    {
        public float radius = 14f;
        public float cooldown = 2f;

        float last = -99f;

        void OnTriggerEnter(Collider other)
        {
            var p = other.GetComponent<FPSController>();
            if (p == null || Time.time - last < cooldown) return;
            var gm = GameManager.I;
            if (gm == null || gm.State != GameState.Playing) return;
            last = Time.time;
            NoiseSystem.Emit(transform.position, p.IsCrouching ? radius * 0.5f : radius);
            Sfx.Play(Sfx.Squeak, transform.position);
            gm.ShowMessage("Piiisk! Nadepnąłeś zabawkę!");
        }
    }
}
