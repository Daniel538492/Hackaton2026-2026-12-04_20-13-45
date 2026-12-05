using UnityEngine;

namespace SantaHeist
{
    /// Szafa/szafka, w której można się schować.
    public class HideSpot : MonoBehaviour
    {
        [Tooltip("Gdzie stoi gracz w środku (podłoga)")]
        public Transform hidePoint;
        [Tooltip("Gdzie gracz wychodzi (przed meblem, patrząc na zewnątrz)")]
        public Transform exitPoint;
    }
}
