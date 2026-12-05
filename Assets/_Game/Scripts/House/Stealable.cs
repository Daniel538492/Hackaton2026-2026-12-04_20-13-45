using UnityEngine;

namespace SantaHeist
{
    /// Przedmiot do kradzieży.
    public class Stealable : MonoBehaviour
    {
        public string itemId;
        [System.NonSerialized] public bool delivered;
        public string DisplayName => ItemCatalog.NameOf(itemId);
    }
}
