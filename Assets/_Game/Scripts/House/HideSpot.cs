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

        /// Odległość od punktu w środku do przodu mebla (drzwi z uchwytem), wzdłuż transform.forward.
        /// Kamera w szafie ucina wszystko bliżej – nie widać od środka drzwi ani uchwytu.
        public float FrontDistance()
        {
            var col = GetComponentInChildren<Collider>();
            if (col == null || hidePoint == null) return 0.35f;
            var b = col.bounds;
            var f = transform.forward;
            f.y = 0f;
            f.Normalize();
            float extent = Mathf.Abs(f.x) * b.extents.x + Mathf.Abs(f.z) * b.extents.z;
            float center = Vector3.Dot(b.center - hidePoint.position, f);
            return Mathf.Max(0.1f, center + extent);
        }
    }
}
