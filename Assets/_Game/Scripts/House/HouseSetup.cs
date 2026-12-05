using System.Collections.Generic;
using UnityEngine;

namespace SantaHeist
{
    /// Ustawienia jednego domu (wariantu). Generator wypełnia je przy budowie; można stroić w Inspectorze.
    public class HouseSetup : MonoBehaviour
    {
        public string houseName = "Dom";
        [Tooltip("0 = łatwy, 1 = średni, 2 = trudny")]
        public int difficulty;
        [Tooltip("Identyfikatory z ItemCatalog")]
        public List<string> shoppingList = new List<string>();
        [Tooltip("Sekundy. Generator liczy: (25 + 0,08×m² + 8×lista + 10×piętra) × mnożnik trudności")]
        public float timeLimit = 120f;
        [Tooltip("Mnożnik zasięgu słuchu wszystkich domowników")]
        public float hearingMultiplier = 1f;
        public Transform playerSpawn;
        public GiftDropZone giftZone;
    }
}
