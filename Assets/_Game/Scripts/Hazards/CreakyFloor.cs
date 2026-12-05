using UnityEngine;

namespace SantaHeist
{
    /// Skrzypiąca deska: kroki na niej robią hałas (kucając – cicho).
    public class CreakyFloor : MonoBehaviour
    {
        public float walkRadius = 8f;
        public float sprintRadius = 12f;

        void OnTriggerEnter(Collider other)
        {
            var p = other.GetComponent<FPSController>();
            if (p) p.currentCreaky = this;
        }

        void OnTriggerExit(Collider other)
        {
            var p = other.GetComponent<FPSController>();
            if (p && p.currentCreaky == this) p.currentCreaky = null;
        }
    }
}
