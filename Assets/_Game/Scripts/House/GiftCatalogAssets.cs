using System;
using System.Collections.Generic;
using UnityEngine;

namespace SantaHeist
{
    /// Biblioteka gotowych prefabów prezentów (oryginalne Stealables + Wooden Toy Pack),
    /// zapisana w Resources/GiftCatalogAssets, aby działała zarówno w Edytorze, jak i w buildzie.
    public class GiftCatalogAssets : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public string itemId;
            public GameObject prefab;
            [Tooltip("Docelowy największy wymiar w metrach (0 = bez skalowania)")]
            public float targetSize = 0.34f;
        }

        public List<Entry> entries = new List<Entry>();

        public Entry Find(string id)
        {
            if (entries == null) return null;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i] != null && entries[i].itemId == id && entries[i].prefab != null)
                    return entries[i];
            return null;
        }
    }
}
