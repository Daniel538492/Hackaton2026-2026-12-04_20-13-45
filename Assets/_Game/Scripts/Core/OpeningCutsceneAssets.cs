using UnityEngine;

namespace SantaHeist
{
    /// Referencje do gotowych prefabów z projektu wykorzystywanych w animacji otwierającej.
    /// Umieszczony w Resources/OpeningCutsceneAssets, dzięki czemu działa zarówno w Edytorze, jak i w buildzie.
    public class OpeningCutsceneAssets : ScriptableObject
    {
        [Header("Postać i akcesoria Mikołaja")]
        public GameObject santaPrefab;
        public GameObject bagPrefab;
        public GameObject sockPrefab;

        [Header("Meble i kominek (Polyart)")]
        public GameObject tablePrefab;
        public GameObject chairPrefab;
        public GameObject stovePrefab;
        public GameObject stoveWreathPrefab;
        public GameObject stoveLightsPrefab;
        public GameObject firePrefab;

        [Header("Rekwizyty kanciapy")]
        public GameObject bottlePrefab;
        public GameObject mugPrefab;
        public GameObject candlePrefab;
        public GameObject rugPrefab;
    }
}
