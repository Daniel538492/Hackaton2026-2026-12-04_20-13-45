using UnityEngine;

namespace SantaHeist
{
    /// Choinka stoi w losowym pokoju: przy każdym wczytaniu domu zostaje jedna z przygotowanych choinek
    /// (razem ze swoją strefą na prezenty), reszta znika. Gracz musi jej poszukać.
    public class RandomTree : MonoBehaviour
    {
        [Tooltip("Choinki-kandydatki (każda z GiftDropZone w środku)")]
        public GameObject[] spots;
        [Tooltip("Nazwy pokoi – tylko do podglądu/debugowania")]
        public string[] roomNames;
        [Tooltip("-1 = losowo, inaczej zawsze ta choinka (do testów)")]
        public int forceIndex = -1;

        public int Chosen { get; private set; } = -1;
        public string ChosenRoom => Chosen >= 0 && roomNames != null && Chosen < roomNames.Length ? roomNames[Chosen] : null;

        void Awake()
        {
            if (spots == null || spots.Length == 0) return;
            Chosen = forceIndex >= 0 && forceIndex < spots.Length ? forceIndex : Random.Range(0, spots.Length);
            for (int i = 0; i < spots.Length; i++)
                if (spots[i] != null) spots[i].SetActive(i == Chosen);

            var setup = GetComponent<HouseSetup>();
            var zone = spots[Chosen] != null ? spots[Chosen].GetComponentInChildren<GiftDropZone>(true) : null;
            if (setup != null && zone != null) setup.giftZone = zone;
        }
    }
}
