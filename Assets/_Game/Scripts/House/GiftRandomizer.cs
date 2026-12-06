using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SantaHeist
{
    /// Losuje przy każdym załadowaniu domu:
    /// 1) Nową listę prezentów (shoppingList) z 32-elementowego katalogu (oryginalne + Wooden Toy Pack + własne prezenty 3D).
    /// 2) Nowe, losowe rozmieszczenie: WSZYSTKIE przedmioty z listy zawsze leżą w domu (każdy w osobnym, dostępnym miejscu),
    ///    a do tego kilka dodatkowych przedmiotów spoza listy.
    public static class GiftRandomizer
    {
        struct SpawnSpot
        {
            public Vector3 pos;
            public float yaw;
        }

        static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();

        /// Minimalny odstęp między dwoma przedmiotami – żeby mały przedmiot nie schował się w większym.
        const float MinGiftSpacing = 0.5f;
        /// Ile dodatkowych (spoza listy) przedmiotów rozłożyć w domu.
        const int ExtraGiftCount = 8;

        public static void RandomizeHouse(HouseSetup house, Transform houseRoot)
        {
            if (house == null || houseRoot == null) return;

            var catalog = Resources.Load<GiftCatalogAssets>("GiftCatalogAssets");
            var rng = new System.Random(System.Guid.NewGuid().GetHashCode());

            // 1. Miejsca po przedmiotach postawionych ręcznie w domu (pewne, sprawdzone).
            //    Duplikaty (kilka przedmiotów w jednym punkcie) są pomijane, a miejsca tuż przy domownikach
            //    trafiają tylko do puli zapasowej – nigdy nie dostanie ich przedmiot z listy.
            var residents = houseRoot.GetComponentsInChildren<Resident>(true);
            var baseSpots = new List<SpawnSpot>();
            var fallbackSpots = new List<SpawnSpot>();
            var oldStealables = houseRoot.GetComponentsInChildren<Stealable>(true);
            var spots = new List<SpawnSpot>();
            for (int i = 0; i < oldStealables.Length; i++)
            {
                var st = oldStealables[i];
                if (st == null) continue;
                var spot = new SpawnSpot { pos = st.transform.position, yaw = st.transform.eulerAngles.y };
                st.gameObject.SetActive(false);
                Object.Destroy(st.gameObject);
                spots.Add(spot);
            }
            Physics.SyncTransforms();
            var blocked = CollectBlockedVolumes(houseRoot);
            foreach (var spot in spots)
            {
                if (!IsSpotOpen(spot.pos, blocked)) continue; // np. w środku szafy
                if (TooClose(spot.pos, baseSpots) || TooClose(spot.pos, fallbackSpots)) continue;
                if (IsNearResident(spot.pos, residents, 0.90f)) fallbackSpots.Add(spot);
                else baseSpots.Add(spot);
            }

            // 2. Dodatkowe miejsca na niskich meblach (blaty, biurka, szafki nocne…)
            var extraSpots = new List<SpawnSpot>();
            CollectExtraFurnitureSpots(house, houseRoot, baseSpots, extraSpots, residents, blocked, rng);

            // 3. Nowa lista prezentów z katalogu
            int listCount = house.shoppingList != null && house.shoppingList.Count > 0 ? house.shoppingList.Count : 4;
            listCount = Mathf.Clamp(listCount, 3, 6);

            var pool = new List<string>(ItemCatalog.Ids);
            Shuffle(pool, rng);
            house.shoppingList.Clear();
            for (int i = 0; i < listCount; i++) house.shoppingList.Add(pool[i]);

            var itemsGroup = new GameObject("RandomizedGifts").transform;
            itemsGroup.SetParent(houseRoot, true);
            var used = new List<SpawnSpot>();

            Shuffle(baseSpots, rng);
            Shuffle(extraSpots, rng);
            Shuffle(fallbackSpots, rng);

            // 4. CAŁA lista zawsze leży w domu: najpierw miejsca bazowe, potem blaty mebli,
            //    a gdy zabraknie – podłoga obok już zajętych miejsc (zawsze w zasięgu gracza).
            var safeSpots = new List<SpawnSpot>(baseSpots);
            safeSpots.AddRange(extraSpots);
            int next = 0;
            for (int i = 0; i < house.shoppingList.Count; i++)
            {
                if (!TakeSpot(safeSpots, ref next, used, out var spot)
                    && !FloorSpot(house, used.Count > 0 ? used : baseSpots, used, residents, blocked, rng, out spot))
                {
                    Vector3 p = house.playerSpawn != null
                        ? house.playerSpawn.position + house.playerSpawn.forward * (1.4f + 0.5f * i)
                        : Vector3.right * i * MinGiftSpacing;
                    spot = new SpawnSpot { pos = p, yaw = 0f };
                    Debug.LogWarning($"[GiftRandomizer] Brak miejsca dla '{house.shoppingList[i]}' – kładę przy wejściu.");
                }
                used.Add(spot);
                SpawnGift(house.shoppingList[i], spot.pos, spot.yaw + RandomYaw(rng), itemsGroup, catalog);
            }

            // 5. Dodatkowe przedmioty (spoza listy) na pozostałych miejscach
            var extraPlaces = new List<SpawnSpot>();
            for (int i = next; i < safeSpots.Count; i++) extraPlaces.Add(safeSpots[i]);
            extraPlaces.AddRange(fallbackSpots);
            int extraNext = 0;
            for (int i = listCount, placed = 0; i < pool.Count && placed < ExtraGiftCount; i++)
            {
                if (!TakeSpot(extraPlaces, ref extraNext, used, out var spot)) break;
                used.Add(spot);
                SpawnGift(pool[i], spot.pos, spot.yaw + RandomYaw(rng), itemsGroup, catalog);
                placed++;
            }
        }

        static float RandomYaw(System.Random rng) => (float)(rng.NextDouble() * 50.0 - 25.0);

        static bool TooClose(Vector3 p, List<SpawnSpot> spots)
        {
            for (int i = 0; i < spots.Count; i++)
                if (Vector3.Distance(spots[i].pos, p) < MinGiftSpacing) return true;
            return false;
        }

        /// Następne wolne miejsce z listy (pomija te zbyt blisko już zajętych).
        static bool TakeSpot(List<SpawnSpot> spots, ref int next, List<SpawnSpot> used, out SpawnSpot spot)
        {
            while (next < spots.Count)
            {
                spot = spots[next++];
                if (!TooClose(spot.pos, used)) return true;
            }
            spot = default;
            return false;
        }

        /// Miejsce na podłodze (NavMesh) obok istniejących przedmiotów – awaryjnie, gdy brakuje blatów.
        static bool FloorSpot(HouseSetup house, List<SpawnSpot> anchors, List<SpawnSpot> used, Resident[] residents,
            List<Bounds> blocked, System.Random rng, out SpawnSpot spot)
        {
            Vector3 dropPos = house.giftZone != null ? house.giftZone.transform.position : new Vector3(999f, 999f, 999f);
            for (int attempt = 0; attempt < 60; attempt++)
            {
                Vector3 anchor = anchors.Count > 0
                    ? anchors[rng.Next(anchors.Count)].pos
                    : (house.playerSpawn != null ? house.playerSpawn.position : Vector3.zero);
                float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                float dist = 0.6f + (float)rng.NextDouble() * 1.4f;
                Vector3 probe = anchor + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                if (!HouseNav.Sample(probe, 1.5f, out var p)) continue;
                if (Mathf.Abs(p.y - anchor.y) > 1.6f) continue; // to samo piętro
                if (TooClose(p, used)) continue;
                if (Vector3.Distance(p, dropPos) < 1.6f) continue;
                if (IsNearResident(p, residents, 1.25f)) continue;
                if (!IsSpotOpen(p, blocked)) continue;
                if (Physics.CheckSphere(p + Vector3.up * 0.25f, 0.15f, ~(1 << HouseNav.IgnoreRaycastLayer), QueryTriggerInteraction.Ignore))
                    continue;
                spot = new SpawnSpot { pos = p + Vector3.up * 0.004f, yaw = (float)(rng.NextDouble() * 360.0) };
                return true;
            }
            spot = default;
            return false;
        }

        /// Szafy i kryjówki: przedmiot nie może leżeć w ich środku (ani tuż przy nich).
        static readonly string[] WardrobeKeywords = { "szafa", "wardrobe", "closet" };

        static List<Bounds> CollectBlockedVolumes(Transform houseRoot)
        {
            var list = new List<Bounds>();
            foreach (var hs in houseRoot.GetComponentsInChildren<HideSpot>(false))
                foreach (var c in hs.GetComponentsInChildren<Collider>(false))
                {
                    var b = c.bounds;
                    b.Expand(0.5f);
                    list.Add(b);
                }
            foreach (var c in houseRoot.GetComponentsInChildren<Collider>(false))
            {
                if (c.isTrigger) continue;
                string n = c.gameObject.name.ToLowerInvariant();
                if (c.transform.parent != null) n += " " + c.transform.parent.name.ToLowerInvariant();
                for (int k = 0; k < WardrobeKeywords.Length; k++)
                {
                    if (!n.Contains(WardrobeKeywords[k])) continue;
                    var b = c.bounds;
                    if (b.size.x > 3.5f || b.size.z > 3.5f) break; // cała bryła domu – nie blokujemy
                    b.Expand(0.3f);
                    list.Add(b);
                    break;
                }
            }
            return list;
        }

        /// Miejsce jest „otwarte”: nie w szafie/kryjówce i bez mebla tuż nad przedmiotem
        /// (wnętrze szafy, półka w zamkniętej szafce itp.).
        static bool IsSpotOpen(Vector3 p, List<Bounds> blocked)
        {
            for (int i = 0; i < blocked.Count; i++)
                if (blocked[i].Contains(p + Vector3.up * 0.1f)) return false;
            return !Physics.Raycast(p + Vector3.up * 0.05f, Vector3.up, 0.9f,
                ~(1 << HouseNav.IgnoreRaycastLayer), QueryTriggerInteraction.Ignore);
        }

        static bool IsNearResident(Vector3 pos, Resident[] residents, float radius)
        {
            if (residents == null) return false;
            float rSq = radius * radius;
            for (int i = 0; i < residents.Length; i++)
            {
                var res = residents[i];
                if (res == null) continue;
                Vector3 rp = res.transform.position;
                if (Mathf.Abs(rp.y - pos.y) > 1.3f) continue;
                Vector2 d = new Vector2(rp.x - pos.x, rp.z - pos.z);
                if (d.sqrMagnitude < rSq) return true;
            }
            return false;
        }

        // =====================================================================
        // WYSZUKIWANIE DODATKOWYCH MIEJSC NA MEBLACH W DOMU
        // =====================================================================

        static readonly string[] SurfaceKeywords =
        {
            "table", "desk", "counter", "shelf", "bookcase", "nightstand", "cabinet",
            "stand", "dresser", "drawer",
            "stol", "biurko", "blat", "szafka", "regal", "lawa"
        };

        static readonly string[] ExcludedKeywords =
        {
            "sofa", "couch", "kanapa", "tapczan", "fotel", "armchair",
            "chair", "krzeslo", "stool", "bench", "bed", "lozko", "pillow", "cushion"
        };

        static void CollectExtraFurnitureSpots(HouseSetup house, Transform houseRoot, List<SpawnSpot> existingSpots,
            List<SpawnSpot> outExtraSpots, Resident[] residents, List<Bounds> blocked, System.Random rng)
        {
            Vector3 spawnPos = house.playerSpawn != null ? house.playerSpawn.position : Vector3.zero;
            Vector3 dropPos = house.giftZone != null ? house.giftZone.transform.position : new Vector3(999, 999, 999);

            var candidates = new List<SpawnSpot>();
            var cols = houseRoot.GetComponentsInChildren<Collider>(false);
            for (int i = 0; i < cols.Length; i++)
            {
                var col = cols[i];
                if (col == null || col.isTrigger) continue;
                if (col.GetComponentInParent<Resident>() != null) continue;
                if (col.GetComponentInParent<HideSpot>() != null) continue;
                if (col.GetComponentInParent<ChimneyExit>() != null) continue;
                if (col.GetComponentInParent<GiftDropZone>() != null) continue;

                string n = col.gameObject.name.ToLowerInvariant();
                if (col.transform.parent != null) n += " " + col.transform.parent.name.ToLowerInvariant();

                bool excluded = false;
                for (int k = 0; k < ExcludedKeywords.Length; k++)
                {
                    if (n.Contains(ExcludedKeywords[k])) { excluded = true; break; }
                }
                if (excluded) continue;

                bool isFurniture = false;
                for (int k = 0; k < SurfaceKeywords.Length; k++)
                {
                    if (n.Contains(SurfaceKeywords[k])) { isFurniture = true; break; }
                }
                if (!isFurniture) continue;

                var b = col.bounds;
                // Musi mieć rozsądną powierzchnię blatu (nie za małe, nie cała podłoga/ściana)
                if (b.size.x < 0.35f || b.size.z < 0.35f || b.size.x > 4.2f || b.size.z > 4.2f) continue;
                // Maksymalnie 1.25 m wysokości mebla – nigdy na czubku wysokich szaf/regałów poza zasięgiem wzroku
                float topY = b.max.y;
                if (b.size.y > 1.25f || b.size.y < 0.25f) continue;

                Vector3 probe = new Vector3(
                    b.center.x + (float)(rng.NextDouble() * 0.4 - 0.2) * Mathf.Min(b.size.x, 0.8f),
                    topY + 0.22f,
                    b.center.z + (float)(rng.NextDouble() * 0.4 - 0.2) * Mathf.Min(b.size.z, 0.8f));

                // Raycast w dół, żeby przedmiot stał na realnej, płaskiej powierzchni (nigdy nie lewitował!)
                if (!Physics.Raycast(probe, Vector3.down, out var hit, 0.40f, ~(1 << HouseNav.IgnoreRaycastLayer), QueryTriggerInteraction.Ignore))
                    continue;
                if (hit.normal.y < 0.92f) continue;

                Vector3 p = hit.point + Vector3.up * 0.004f;
                if (Vector3.Distance(p, spawnPos) < 1.8f) continue;
                if (Vector3.Distance(p, dropPos) < 1.6f) continue;
                if (IsNearResident(p, residents, 1.25f)) continue;
                if (!IsSpotOpen(p, blocked)) continue; // nie w środku szafy / zamkniętego mebla

                // Musi być w zasięgu chodzenia gracza (blisko NavMesha)
                if (!HouseNav.Sample(p, 1.45f, out _)) continue;

                // Upewnij się, że nad blatem jest wolne miejsce (nie w środku ściany/szafki)
                if (Physics.CheckSphere(p + Vector3.up * 0.22f, 0.14f, ~(1 << HouseNav.IgnoreRaycastLayer), QueryTriggerInteraction.Ignore))
                    continue;

                candidates.Add(new SpawnSpot { pos = p, yaw = (float)(rng.NextDouble() * 360.0) });
            }

            Shuffle(candidates, rng);
            int added = 0;
            for (int i = 0; i < candidates.Count && added < 10; i++)
            {
                var c = candidates[i];
                bool tooClose = false;
                for (int j = 0; j < existingSpots.Count; j++)
                {
                    if (Vector3.Distance(existingSpots[j].pos, c.pos) < 0.75f) { tooClose = true; break; }
                }
                for (int j = 0; j < outExtraSpots.Count && !tooClose; j++)
                {
                    if (Vector3.Distance(outExtraSpots[j].pos, c.pos) < 0.75f) { tooClose = true; break; }
                }
                if (tooClose) continue;
                outExtraSpots.Add(c);
                added++;
            }
        }

        // =====================================================================
        // TWORZENIE PREZENTU (GOTOWY PREFAB LUB WŁASNY MODEL 3D)
        // =====================================================================

        static void SpawnGift(string id, Vector3 position, float yaw, Transform parent, GiftCatalogAssets catalog)
        {
            var entry = catalog != null ? catalog.Find(id) : null;
            GameObject root;

            if (entry != null && entry.prefab != null)
            {
                root = new GameObject("Gift_" + id);
                root.transform.SetParent(parent, true);
                root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

                var visual = Object.Instantiate(entry.prefab, root.transform);
                visual.name = "Visual";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;

                // Usuń zbędne komponenty z prefabu (kolizje, rigidbody, stary Stealable)
                foreach (var rb in visual.GetComponentsInChildren<Rigidbody>(true)) Object.Destroy(rb);
                foreach (var col in visual.GetComponentsInChildren<Collider>(true)) Object.Destroy(col);
                foreach (var oldSt in visual.GetComponentsInChildren<Stealable>(true)) Object.Destroy(oldSt);

                // Automatyczne dopasowanie rozmiaru i posadzenie równo na blacie (min.y = 0)
                NormalizeVisual(visual.transform, entry.targetSize > 0.01f ? entry.targetSize : 0.34f);
            }
            else
            {
                root = new GameObject("Gift_" + id);
                root.transform.SetParent(parent, true);
                root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
                var visual = new GameObject("Visual").transform;
                visual.SetParent(root.transform, false);
                BuildCustomGiftVisual(id, visual);
            }

            // Kolider do podnoszenia (raycast PlayerInteraction) — min. 0.24 m, żeby łatwo się klikało!
            Physics.SyncTransforms();
            var rends = root.GetComponentsInChildren<Renderer>();
            var bc = root.AddComponent<BoxCollider>();
            if (rends.Length > 0)
            {
                var b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                bc.center = root.transform.InverseTransformPoint(b.center);
                Vector3 sz = b.size;
                bc.size = new Vector3(Mathf.Max(0.24f, sz.x), Mathf.Max(0.20f, sz.y), Mathf.Max(0.24f, sz.z));
            }
            else
            {
                bc.center = new Vector3(0f, 0.14f, 0f);
                bc.size = new Vector3(0.28f, 0.28f, 0.28f);
            }

            var stealable = root.AddComponent<Stealable>();
            stealable.itemId = id;
        }

        static void NormalizeVisual(Transform visual, float targetMaxDim)
        {
            var rends = visual.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return;

            var b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (maxDim > 0.001f)
            {
                float s = targetMaxDim / maxDim;
                visual.localScale *= s;
            }

            // Przelicz granice po skalowaniu i posadź spód dokładnie na y = 0 w układzie rodzica
            var b2 = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b2.Encapsulate(rends[i].bounds);

            Vector3 parentPos = visual.parent.position;
            Vector3 offsetWorld = new Vector3(parentPos.x - b2.center.x, parentPos.y - b2.min.y, parentPos.z - b2.center.z);
            visual.position += offsetWorld;
        }

        // =====================================================================
        // 12 WŁASNYCH PREZENTÓW 3D (PROCEDURALNE MODELE URP/LIT)
        // =====================================================================

        static void BuildCustomGiftVisual(string id, Transform v)
        {
            var mRed = Mat("Red", new Color(0.84f, 0.14f, 0.14f), 0.35f);
            var mBlue = Mat("Blue", new Color(0.16f, 0.38f, 0.86f), 0.35f);
            var mGreen = Mat("Green", new Color(0.14f, 0.62f, 0.26f), 0.3f);
            var mYellow = Mat("Yellow", new Color(0.95f, 0.78f, 0.14f), 0.4f);
            var mPink = Mat("Pink", new Color(0.95f, 0.56f, 0.72f), 0.45f);
            var mWhite = Mat("White", new Color(0.94f, 0.94f, 0.92f), 0.3f);
            var mDark = Mat("Dark", new Color(0.10f, 0.10f, 0.12f), 0.45f);
            var mWood = Mat("Wood", new Color(0.56f, 0.34f, 0.16f), 0.25f);
            var mMetal = Mat("Metal", new Color(0.70f, 0.74f, 0.78f), 0.7f, 0.8f);
            var mGold = Mat("Gold", new Color(0.98f, 0.80f, 0.22f), 0.75f, 0.9f, new Color(0.22f, 0.16f, 0.03f));
            var mGlowCyan = Mat("GlowCyan", new Color(0.2f, 0.9f, 1f), 0.4f, 0f, new Color(0.15f, 0.7f, 0.9f));

            switch (id)
            {
                case "Guitar": // Gitara (leżąca lekko pod kątem)
                    var g = Group("GuitarRoot", v, new Vector3(0f, 0.05f, 0f));
                    g.localRotation = Quaternion.Euler(0f, 0f, 0f);
                    Part(PrimitiveType.Cylinder, "BodyLow", g, new Vector3(-0.08f, 0f, 0f), new Vector3(0.22f, 0.03f, 0.22f), mRed);
                    Part(PrimitiveType.Cylinder, "BodyHi", g, new Vector3(0.05f, 0f, 0f), new Vector3(0.16f, 0.03f, 0.16f), mRed);
                    Part(PrimitiveType.Cylinder, "Hole", g, new Vector3(-0.02f, 0.018f, 0f), new Vector3(0.07f, 0.016f, 0.07f), mDark);
                    Part(PrimitiveType.Cube, "Neck", g, new Vector3(0.24f, 0.008f, 0f), new Vector3(0.30f, 0.02f, 0.045f), mWood);
                    Part(PrimitiveType.Cube, "Head", g, new Vector3(0.41f, 0.008f, 0f), new Vector3(0.07f, 0.022f, 0.065f), mDark);
                    break;

                case "Skateboard": // Deskorolka z 4 kolorowymi kółkami
                    Part(PrimitiveType.Cube, "Deck", v, new Vector3(0f, 0.065f, 0f), new Vector3(0.48f, 0.018f, 0.15f), mBlue);
                    Part(PrimitiveType.Cube, "Grip", v, new Vector3(0f, 0.076f, 0f), new Vector3(0.44f, 0.005f, 0.13f), mDark);
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            Part(PrimitiveType.Cylinder, "Wheel", v, new Vector3(sx * 0.15f, 0.03f, sz * 0.068f), new Vector3(0.055f, 0.018f, 0.055f), mYellow)
                                .localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;

                case "ToyRobot": // Retro robot zabawka ze świecącymi oczami i antenką
                    Part(PrimitiveType.Cube, "LegL", v, new Vector3(-0.05f, 0.055f, 0f), new Vector3(0.045f, 0.11f, 0.055f), mMetal);
                    Part(PrimitiveType.Cube, "LegR", v, new Vector3(0.05f, 0.055f, 0f), new Vector3(0.045f, 0.11f, 0.055f), mMetal);
                    Part(PrimitiveType.Cube, "Torso", v, new Vector3(0f, 0.175f, 0f), new Vector3(0.16f, 0.14f, 0.10f), mBlue);
                    Part(PrimitiveType.Cube, "ChestPanel", v, new Vector3(0f, 0.175f, 0.052f), new Vector3(0.09f, 0.06f, 0.01f), mYellow);
                    Part(PrimitiveType.Cube, "ArmL", v, new Vector3(-0.105f, 0.175f, 0f), new Vector3(0.038f, 0.12f, 0.04f), mMetal);
                    Part(PrimitiveType.Cube, "ArmR", v, new Vector3(0.105f, 0.175f, 0f), new Vector3(0.038f, 0.12f, 0.04f), mMetal);
                    Part(PrimitiveType.Cube, "Head", v, new Vector3(0f, 0.29f, 0f), new Vector3(0.11f, 0.095f, 0.095f), mMetal);
                    Part(PrimitiveType.Sphere, "EyeL", v, new Vector3(-0.026f, 0.295f, 0.048f), new Vector3(0.022f, 0.022f, 0.015f), mGlowCyan);
                    Part(PrimitiveType.Sphere, "EyeR", v, new Vector3(0.026f, 0.295f, 0.048f), new Vector3(0.022f, 0.022f, 0.015f), mGlowCyan);
                    Part(PrimitiveType.Cylinder, "Ant", v, new Vector3(0f, 0.36f, 0f), new Vector3(0.01f, 0.03f, 0.01f), mDark);
                    Part(PrimitiveType.Sphere, "AntTip", v, new Vector3(0f, 0.395f, 0f), new Vector3(0.026f, 0.026f, 0.026f), mRed);
                    break;

                case "SoccerBall": // Piłka nożna (biała kula z czarnymi łatami)
                    Part(PrimitiveType.Sphere, "Ball", v, new Vector3(0f, 0.125f, 0f), Vector3.one * 0.25f, mWhite);
                    Vector3[] patches =
                    {
                        new Vector3(0f, 0.115f, 0f), new Vector3(0.10f, 0.04f, 0.05f), new Vector3(-0.10f, 0.04f, 0.05f),
                        new Vector3(0f, 0.02f, -0.11f), new Vector3(0.06f, -0.06f, 0.09f), new Vector3(-0.06f, -0.06f, -0.09f)
                    };
                    foreach (var p in patches)
                        Part(PrimitiveType.Sphere, "Patch", v, new Vector3(0f, 0.125f, 0f) + p, Vector3.one * 0.065f, mDark);
                    break;

                case "RetroCamera": // Aparat fotograficzny
                    Part(PrimitiveType.Cube, "Body", v, new Vector3(0f, 0.08f, 0f), new Vector3(0.22f, 0.14f, 0.09f), mDark);
                    Part(PrimitiveType.Cube, "TopPlate", v, new Vector3(0f, 0.155f, 0f), new Vector3(0.22f, 0.025f, 0.092f), mMetal);
                    Part(PrimitiveType.Cylinder, "Lens", v, new Vector3(0f, 0.08f, 0.065f), new Vector3(0.095f, 0.04f, 0.095f), mMetal)
                        .localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Part(PrimitiveType.Cylinder, "Glass", v, new Vector3(0f, 0.08f, 0.095f), new Vector3(0.068f, 0.015f, 0.068f), mBlue)
                        .localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Part(PrimitiveType.Cylinder, "Shutter", v, new Vector3(0.07f, 0.175f, 0f), new Vector3(0.028f, 0.012f, 0.028f), mRed);
                    break;

                case "SnowGlobe": // Kula śnieżna z miniaturową choinką!
                    Part(PrimitiveType.Cylinder, "Base", v, new Vector3(0f, 0.035f, 0f), new Vector3(0.16f, 0.035f, 0.16f), mWood);
                    Part(PrimitiveType.Cylinder, "MiniTrunk", v, new Vector3(0f, 0.09f, 0f), new Vector3(0.02f, 0.025f, 0.02f), mWood);
                    Part(PrimitiveType.Sphere, "MiniTree1", v, new Vector3(0f, 0.125f, 0f), new Vector3(0.08f, 0.06f, 0.08f), mGreen);
                    Part(PrimitiveType.Sphere, "MiniTree2", v, new Vector3(0f, 0.165f, 0f), new Vector3(0.055f, 0.05f, 0.055f), mGreen);
                    Part(PrimitiveType.Sphere, "Star", v, new Vector3(0f, 0.195f, 0f), Vector3.one * 0.022f, mGold);
                    var mGlass = MatGlass();
                    Part(PrimitiveType.Sphere, "Dome", v, new Vector3(0f, 0.145f, 0f), Vector3.one * 0.21f, mGlass);
                    break;

                case "BoardGame": // Kolorowe pudełko gry planszowej + kostka
                    Part(PrimitiveType.Cube, "Box", v, new Vector3(0f, 0.035f, 0f), new Vector3(0.32f, 0.065f, 0.24f), mGreen);
                    Part(PrimitiveType.Cube, "Stripe", v, new Vector3(0f, 0.069f, 0f), new Vector3(0.28f, 0.005f, 0.18f), mYellow);
                    Part(PrimitiveType.Cube, "Dice", v, new Vector3(0.08f, 0.085f, 0.04f), Vector3.one * 0.032f, mWhite)
                        .localRotation = Quaternion.Euler(0f, 25f, 0f);
                    Part(PrimitiveType.Cylinder, "Pawn", v, new Vector3(-0.07f, 0.09f, -0.02f), new Vector3(0.025f, 0.025f, 0.025f), mRed);
                    break;

                case "PiggyBank": // Różowa skarbonka świnka
                    Part(PrimitiveType.Sphere, "Body", v, new Vector3(0f, 0.11f, 0f), new Vector3(0.18f, 0.15f, 0.24f), mPink);
                    Part(PrimitiveType.Cylinder, "Snout", v, new Vector3(0f, 0.105f, 0.125f), new Vector3(0.06f, 0.025f, 0.05f), mPink)
                        .localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Part(PrimitiveType.Cube, "Slot", v, new Vector3(0f, 0.185f, 0f), new Vector3(0.012f, 0.008f, 0.055f), mDark);
                    Part(PrimitiveType.Sphere, "EarL", v, new Vector3(-0.05f, 0.175f, 0.065f), new Vector3(0.04f, 0.05f, 0.025f), mPink);
                    Part(PrimitiveType.Sphere, "EarR", v, new Vector3(0.05f, 0.175f, 0.065f), new Vector3(0.04f, 0.05f, 0.025f), mPink);
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            Part(PrimitiveType.Cylinder, "Leg", v, new Vector3(sx * 0.05f, 0.025f, sz * 0.065f), new Vector3(0.032f, 0.025f, 0.032f), mPink);
                    break;

                case "ToyTrain": // Klasyczna kolorowa lokomotywa zabawka
                    Part(PrimitiveType.Cube, "Base", v, new Vector3(0f, 0.05f, 0f), new Vector3(0.14f, 0.04f, 0.34f), mWood);
                    Part(PrimitiveType.Cylinder, "Boiler", v, new Vector3(0f, 0.11f, 0.05f), new Vector3(0.11f, 0.10f, 0.11f), mRed)
                        .localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Part(PrimitiveType.Cube, "Cab", v, new Vector3(0f, 0.135f, -0.095f), new Vector3(0.13f, 0.13f, 0.11f), mBlue);
                    Part(PrimitiveType.Cylinder, "Chimney", v, new Vector3(0f, 0.185f, 0.10f), new Vector3(0.042f, 0.045f, 0.042f), mYellow);
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            Part(PrimitiveType.Cylinder, "Wheel", v, new Vector3(sx * 0.075f, 0.035f, sz * 0.10f), new Vector3(0.07f, 0.015f, 0.07f), mDark)
                                .localRotation = Quaternion.Euler(0f, 0f, 90f);
                    break;

                case "ToyDrone": // Dron czterowirnikowy
                    Part(PrimitiveType.Cube, "Hub", v, new Vector3(0f, 0.055f, 0f), new Vector3(0.11f, 0.04f, 0.14f), mWhite);
                    Part(PrimitiveType.Cube, "Arm1", v, new Vector3(0f, 0.055f, 0f), new Vector3(0.32f, 0.015f, 0.022f), mDark)
                        .localRotation = Quaternion.Euler(0f, 45f, 0f);
                    Part(PrimitiveType.Cube, "Arm2", v, new Vector3(0f, 0.055f, 0f), new Vector3(0.32f, 0.015f, 0.022f), mDark)
                        .localRotation = Quaternion.Euler(0f, -45f, 0f);
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            Part(PrimitiveType.Cylinder, "Rotor", v, new Vector3(sx * 0.11f, 0.075f, sz * 0.11f), new Vector3(0.095f, 0.005f, 0.095f), sx > 0 ? mRed : mGlowCyan);
                    break;

                case "Telescope": // Teleskop na statywie
                    var tube = Part(PrimitiveType.Cylinder, "Tube", v, new Vector3(0f, 0.21f, 0f), new Vector3(0.068f, 0.18f, 0.068f), mWhite);
                    tube.localRotation = Quaternion.Euler(65f, 0f, 0f);
                    var rim = Part(PrimitiveType.Cylinder, "GoldRim", v, new Vector3(0f, 0.28f, 0.15f), new Vector3(0.076f, 0.015f, 0.076f), mGold);
                    rim.localRotation = Quaternion.Euler(65f, 0f, 0f);
                    for (int i = 0; i < 3; i++)
                    {
                        float ang = i * 120f * Mathf.Deg2Rad;
                        var leg = Part(PrimitiveType.Cylinder, "TripodLeg", v,
                            new Vector3(Mathf.Cos(ang) * 0.065f, 0.095f, Mathf.Sin(ang) * 0.065f),
                            new Vector3(0.016f, 0.11f, 0.016f), mDark);
                        leg.localRotation = Quaternion.Euler(Mathf.Sin(ang) * 24f, 0f, -Mathf.Cos(ang) * 24f);
                    }
                    break;

                case "Crown": // Złota korona księżniczki z klejnotami
                default:
                    Part(PrimitiveType.Cylinder, "Band", v, new Vector3(0f, 0.045f, 0f), new Vector3(0.18f, 0.042f, 0.18f), mGold);
                    for (int i = 0; i < 6; i++)
                    {
                        float ang = i * 60f * Mathf.Deg2Rad;
                        float cx = Mathf.Cos(ang) * 0.082f, cz = Mathf.Sin(ang) * 0.082f;
                        Part(PrimitiveType.Cube, "Peak", v, new Vector3(cx, 0.105f, cz), new Vector3(0.025f, 0.055f, 0.025f), mGold)
                            .localRotation = Quaternion.Euler(0f, -i * 60f, 0f);
                        Part(PrimitiveType.Sphere, "Gem", v, new Vector3(cx * 1.08f, 0.055f, cz * 1.08f), Vector3.one * 0.026f, i % 2 == 0 ? mRed : mBlue);
                    }
                    break;
            }
        }

        // =====================================================================
        // POMOCNICZE
        // =====================================================================

        static void Shuffle<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        static Transform Group(string name, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        static Transform Part(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        static Material Mat(string key, Color c, float smooth = 0.25f, float metal = 0f, Color? emission = null)
        {
            if (MatCache.TryGetValue(key, out var cached) && cached != null) return cached;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            m.SetColor("_BaseColor", c);
            m.SetColor("_Color", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            MatCache[key] = m;
            return m;
        }

        static Material MatGlass()
        {
            if (MatCache.TryGetValue("SnowGlass", out var cached) && cached != null) return cached;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            m.SetColor("_BaseColor", new Color(0.75f, 0.90f, 1f, 0.34f));
            m.SetFloat("_Smoothness", 0.92f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            MatCache["SnowGlass"] = m;
            return m;
        }
    }
}
