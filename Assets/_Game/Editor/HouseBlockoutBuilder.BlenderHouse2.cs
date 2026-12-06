// Poziom 2 gry na nowym modelu domu z Blendera (Assets/domek2.1.fbx) z mechanikami poziomu 3 (Dom Wiśniewskich).
// Automatycznie importuje materiały, buduje Houses/BlenderHouse_02.prefab (usuwając zbędny 3. poziom)
// i aktualizuje scenę Scenes/Game_BlenderHouse.unity tak, aby gra miała 2 poziomy:
//   Poziom 1: BlenderHouse_01 (house2.fbx, wariant 0 – Dom Kowalskich)
//   Poziom 2: BlenderHouse_02 (domek2.1.fbx, mechaniki wariantu 2 – Dom Wiśniewskich)
//
// Układ modelu domek2.1.fbx po wyrównaniu (rotY = 180°, podłoga parteru y = 0, róg główny w (0, 0)):
//   PARTER (y=0):     salon x 0,3–4,2 z 0,3–8,7 (kominek x≈0,55 z≈4,40, choinka x≈1,30 z≈1,40)
//                     hol + schody x 4,4–6,7 z 0,3–8,7 (schody x 5,5–6,5 z 2,8→6,6)
//                     jadalnia x 6,9–10,7 z 0,3–4,25 | kuchnia x 6,9–10,7 z 4,55–8,7
//   GARAŻ (y=-0,55):  x 11,2–15,3 z 1,5–8,5 (schody z kuchni przy x 11,0–11,8 z 5,2–6,1)
//   PIĘTRO (y=3):     sypialnia rodziców x 0,3–4,2 z 0,3–4,5 | sypialnia dziecka x 0,3–4,2 z 4,8–8,7
//                     hol górny x 4,4–6,7 z 0,3–8,7 | gabinet x 6,9–10,7 z 0,3–4,25 | łazienka x 6,9–10,7 z 4,55–8,7

using System.Collections.Generic;
using SantaHeist;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class HouseBlockoutBuilder
{
    const string Model2Path = "Assets/domek2.1.fbx";
    const string Model2MatDir = Root + "/Art/Models/House2/Materials";
    const string Model2MeshDir = Root + "/Art/Models/House2/Generated";
    const string Model2GenPath = Model2MeshDir + "/Model2Generated.asset";
    const float GarageFloorY = -0.55f;

    // Materiały z teksturami ambientCG dla domek2.1.fbx (osobny folder materiałów, żeby nie psuć tilingu domu 1)
    static readonly (string mat, string tex, float size, Color tint, float smooth)[] Model2Textures =
    {
        ("Siding_Elewacja", "WoodSiding008", 2f, Color.white, 0.15f),
        ("Gont_Dachowy", "RoofingTiles013A", 2f, Color.white, 0.15f),
        ("Cegla_Komin", "Bricks105", 1.5f, Color.white, 0.15f),
        ("Drewno_Podloga", "WoodFloor051", 2f, Color.white, 0.22f),
        ("Drewno_Weranda", "Planks037A", 2f, Color.white, 0.15f),
        ("Tynk_Wewnetrzny", "Plaster001", 2f, Color.white, 0.12f),
        ("Beton_Schody", "Concrete034", 2f, Color.white, 0.15f),
        ("Kamien_Fundament", "PavingStones138", 2f, new Color(0.86f, 0.86f, 0.88f), 0.15f),
        ("Kamien_Blat", "Concrete034", 1.2f, new Color(0.82f, 0.82f, 0.85f), 0.48f),
        ("Drewno", "Wood098", 1f, Color.white, 0.20f),
        ("Drewno_Meble", "Wood098", 1f, new Color(0.68f, 0.48f, 0.30f), 0.25f),
        ("Drewno_Schody", "Wood098", 1f, new Color(0.80f, 0.65f, 0.50f), 0.20f),
        ("Drewno_Stopnice", "Wood098", 1f, new Color(0.74f, 0.56f, 0.38f), 0.22f),
        ("Tkanina_Dywan", "Carpet016", 1f, new Color(0.82f, 0.76f, 0.70f), 0.08f),
        ("Tkanina_Sofa", "Fabric026", 0.6f, new Color(0.36f, 0.42f, 0.52f), 0.10f),
        ("Tkanina_Fotel", "Fabric026", 0.6f, new Color(0.58f, 0.22f, 0.22f), 0.10f),
        ("Tkanina_Posciel", "Fabric026", 0.6f, new Color(0.92f, 0.94f, 0.99f), 0.10f),
    };

    // Materiały jednolite / metaliczne / świąteczne / emisyjne z domek2.1.fbx
    static readonly (string mat, Color color, float glow, float smooth, float metallic)[] Model2StyledMaterials =
    {
        ("Drewno_Biale_Trim", new Color(0.94f, 0.94f, 0.96f), 0f, 0.28f, 0f),
        ("Rama_Okienna_Biala", new Color(0.95f, 0.95f, 0.97f), 0f, 0.32f, 0f),
        ("Brama_Biala", new Color(0.92f, 0.93f, 0.95f), 0f, 0.28f, 0f),
        ("Drzwi_Wejsciowe_Czerwone", new Color(0.62f, 0.11f, 0.13f), 0f, 0.32f, 0f),
        ("Okiennice_Ciemne", new Color(0.12f, 0.19f, 0.22f), 0f, 0.22f, 0f),
        ("Ceramika", new Color(0.95f, 0.96f, 0.98f), 0f, 0.78f, 0f),
        ("Ceramika_Biala", new Color(0.96f, 0.96f, 0.98f), 0f, 0.75f, 0f),
        ("Chrom", new Color(0.84f, 0.86f, 0.90f), 0f, 0.88f, 0.85f),
        ("Metal_Stal", new Color(0.76f, 0.78f, 0.82f), 0f, 0.72f, 0.75f),
        ("Metal", new Color(0.70f, 0.72f, 0.75f), 0f, 0.70f, 0.70f),
        ("Metal_Ciemny", new Color(0.12f, 0.13f, 0.15f), 0f, 0.42f, 0.35f),
        ("Swierk_Zielen", new Color(0.10f, 0.42f, 0.16f), 0f, 0.12f, 0f),
        ("Bombka_Czerwona", new Color(0.86f, 0.08f, 0.10f), 0.35f, 0.85f, 0.2f),
        ("Bombka_Zlota", new Color(0.95f, 0.76f, 0.22f), 0.35f, 0.85f, 0.4f),
        ("Prezent_Czerwony", new Color(0.82f, 0.11f, 0.13f), 0f, 0.30f, 0f),
        ("Prezent_Zielony", new Color(0.14f, 0.56f, 0.24f), 0f, 0.30f, 0f),
        ("Prezent_Zloty", new Color(0.94f, 0.74f, 0.22f), 0f, 0.40f, 0.15f),
        ("Swiatlo_Zlote_Emission", new Color(1.0f, 0.82f, 0.28f), 2.6f, 0.50f, 0f),
        ("Zarowka_Emission", new Color(1.0f, 0.76f, 0.34f), 2.8f, 0.50f, 0f),
    };

    // Obiekty z domek2.1.fbx bez collidera (drobne ozdoby, dywan i szafa zamieniona na kryjówkę)
    static readonly string[] Model2NoCollider =
    {
        "Bombki", "Gwiazda", "Lampki", "Girlanda", "Skarpety", "Swiece", "Stroik", "Wience",
        "Dywan", "Prezenty", "Uchwyty", "Okiennice", "Bateria", "Sypialnia2_Szafa",
    };

    // Sloty na łup na dokładnie zmierzonych, łatwo dostępnych blatach i meblach domek2.1.fbx
    static readonly (Vector3 pos, float rot)[] Model2ItemSlots =
    {
        (new Vector3(2.08f, 0.45f, 4.40f), 25f),              // stolik kawowy w salonie
        (new Vector3(8.15f, 0.77f, 1.98f), 0f),               // stół w jadalni (obok stroika)
        (new Vector3(9.80f, 0.61f, 4.15f), 180f),             // szafka RTV w jadalni
        (new Vector3(10.35f, 0.90f, 6.85f), -90f),            // wschodni blat kuchenny
        (new Vector3(8.64f, 0.90f, 6.28f), 90f),              // wyspa kuchenna
        (new Vector3(8.10f, 0.90f, 8.35f), 180f),             // blat pod oknem w kuchni
        (new Vector3(12.20f, 0.36f, 8.10f), 180f),            // warsztat w garażu (lewa strona)
        (new Vector3(13.85f, 0.36f, 8.10f), 160f),            // warsztat w garażu (prawa strona)
        (new Vector3(3.92f, U + 0.88f, 1.55f), -90f),         // komoda w sypialni rodziców
        (new Vector3(2.90f, U, 3.70f), 30f),                  // podłoga w sypialni rodziców (z dala od łóżka)
        (new Vector3(9.20f, U + 0.77f, 1.48f), 0f),           // biurko w gabinecie na piętrze
        (new Vector3(8.58f, U + 0.85f, 8.39f), 180f),         // szafka w łazience na piętrze
        (new Vector3(10.40f, U + 0.89f, 5.65f), -90f),        // umywalka w łazience
    };

    // 4 kamery (jak na poziomie 3: kuchnia, hol piętra, jadalnia/hol parteru, sypialnia rodziców)
    static readonly (Vector3 pos, Vector3 look)[] Model2CamSpots =
    {
        (new Vector3(4.05f, 2.55f, 0.45f), new Vector3(1.8f, 0f, 4.2f)),        // 0: salon (nieużywana: start)
        (new Vector3(10.55f, 2.55f, 8.55f), new Vector3(8.2f, 0.3f, 6.0f)),     // 1: kuchnia
        (new Vector3(4.55f, U + 2.45f, 8.55f), new Vector3(5.8f, U, 4.5f)),     // 2: hol piętra
        (new Vector3(10.55f, 2.55f, 0.45f), new Vector3(7.4f, 0.3f, 2.4f)),     // 3: jadalnia
        (new Vector3(4.05f, U + 2.45f, 0.45f), new Vector3(1.8f, U, 2.8f)),     // 4: sypialnia rodziców
    };

    // 3 lasery na wysokości 1,3 m – końce osadzone dokładnie w ościeżach ścian domek2.1.fbx (zero szczelin)
    static readonly (Vector3 a, Vector3 b, bool blink)[] Model2LaserSpots =
    {
        (new Vector3(7.50f, 1.3f, 4.50f), new Vector3(8.70f, 1.3f, 4.50f), false),          // 0: przejście jadalnia ↔ kuchnia (ściana Z 4.42–4.58, otwór X 7.50–8.70)
        (new Vector3(4.30f, U + 1.3f, 5.30f), new Vector3(4.30f, U + 1.3f, 6.20f), true),   // 1: drzwi pokoju dziecka (ściana X 4.22–4.38, otwór Z 5.30–6.20, miga)
        (new Vector3(10.85f, 1.3f, 5.20f), new Vector3(10.85f, 1.3f, 6.10f), false),        // 2: drzwi kuchnia ↔ garaż (ściana X 10.70–11.00, otwór Z 5.20–6.10)
    };

    // 3 wazony na parterze (bez dzbana na piętrze)
    static readonly Vector3[] Model2VaseSpots =
    {
        new Vector3(3.85f, 0f, 1.05f),
        new Vector3(4.90f, 0f, 2.95f),
        new Vector3(10.25f, 0f, 0.85f),
    };

    // Piszczące zabawki wyłącznie na parterze (bez kaczek na drugim piętrze)
    static readonly Vector3[] Model2ToySpots =
    {
        new Vector3(3.35f, 0f, 7.25f),
    };

    // Powierzchnie na drobne dekoracje (książki, kubki, świeczki, ramki, roślinki – identycznie jak w Domu 1)
    static readonly (Vector3 c, Vector2 size)[] Model2DecorSurfaces =
    {
        (new Vector3(2.08f, 0.45f, 4.40f), new Vector2(0.55f, 0.90f)),      // stolik kawowy
        (new Vector3(6.45f, 0.82f, 6.03f), new Vector2(0.28f, 1.00f)),      // konsola w holu
        (new Vector3(8.75f, 0.77f, 1.98f), new Vector2(1.40f, 0.65f)),      // stół w jadalni
        (new Vector3(9.80f, 0.61f, 4.15f), new Vector2(1.30f, 0.38f)),      // szafka RTV
        (new Vector3(8.64f, 0.90f, 6.28f), new Vector2(0.95f, 0.70f)),      // wyspa kuchenna
        (new Vector3(8.50f, 0.90f, 8.35f), new Vector2(2.60f, 0.45f)),      // blat kuchenny
        (new Vector3(13.00f, 0.36f, 8.10f), new Vector2(2.40f, 0.45f)),     // warsztat w garażu
        (new Vector3(3.92f, U + 0.88f, 1.55f), new Vector2(0.40f, 1.30f)),  // komoda rodziców
        (new Vector3(9.20f, U + 0.77f, 1.48f), new Vector2(1.25f, 0.55f)),  // biurko gabinetu
        (new Vector3(8.58f, U + 0.85f, 8.39f), new Vector2(1.40f, 0.40f)),  // szafka łazienki
    };

    // =====================================================================
    // AUTOMATYCZNA SYNCHRONIZACJA POZIOMU 2 PO REKOMPILACJI W EDYTORZE
    // =====================================================================
    [InitializeOnLoad]
    static class Level2AutoSync
    {
        const string SyncPrefKey = "SantaHeist_Domek21_Synced_v5";

        static Level2AutoSync()
        {
            EditorApplication.delayCall += TrySyncOnce;
        }

        static void TrySyncOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Model2Path) == null) return;

            // Sprawdź czy prefab BlenderHouse_02 ma najnowszą wersję (domek2.1, lasery, bez wazonów/kaczek na piętrze, bogate dekoracje)
            var h2 = AssetDatabase.LoadAssetAtPath<GameObject>($"{HouseDir}/BlenderHouse_02.prefab");
            bool alreadyHasDomek21 = h2 != null && h2.transform.Find("Model/domek2.1") != null;
            var l0 = h2 != null ? h2.transform.Find("Hazards/Laser_0") : null;
            bool lasersAligned = l0 != null && Vector3.Distance(l0.localPosition, new Vector3(8.10f, 1.3f, 4.50f)) < 0.02f;
            bool noUpperVase = h2 != null && h2.transform.Find("Hazards/Vase_3") == null;
            bool noUpperToys = h2 != null && h2.transform.Find("Hazards/SqueakyToy_1") == null && h2.transform.Find("Hazards/SqueakyToy_2") == null;
            bool hasRichDecor = h2 != null && h2.transform.Find("Christmas/RichDecorMarker") != null;
            bool oldLevel3Exists = AssetDatabase.LoadAssetAtPath<GameObject>($"{HouseDir}/BlenderHouse_03.prefab") != null;

            if (alreadyHasDomek21 && lasersAligned && noUpperVase && noUpperToys && hasRichDecor && !oldLevel3Exists) return;
            if (SessionState.GetBool(SyncPrefKey, false)) return;

            SessionState.SetBool(SyncPrefKey, true);
            BuildLevel2FromNewModelAndPatchScene();
        }
    }

    [MenuItem("Tools/Santa Heist/Build Level 2 (domek2.1) & Update Scene")]
    public static void BuildLevel2FromNewModelAndPatchScene()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(Model2Path) == null)
        {
            Debug.LogError("[SantaHeist] Brak modelu " + Model2Path);
            return;
        }

        PrepareModel2Import();
        ResetGenerated(Model2MeshDir, Model2GenPath);
        foreach (var d in new[] { MatDir, PropDir, ItemDir, DecorDir, PrefabDir, HouseDir, SceneDir }) EnsureFolder(d);

        CreateMaterials();
        var props = CreateProps();
        var items = CreateStealables();
        decor = CreateDecor();
        var chars = CreateCharacterPrefabs();
        var camPrefab = CreateSecurityCameraPrefab();

        // Poziom 2 wykorzystuje pełny zestaw mechanik z poziomu 3 (Variants[2] = Dom Wiśniewskich)
        var h2Go = BuildModel2House(Variants[2], props, items, chars, camPrefab);
        var h2Prefab = PrefabUtility.SaveAsPrefabAsset(h2Go, $"{HouseDir}/BlenderHouse_02.prefab");
        Object.DestroyImmediate(h2Go);

        // Usuń stary 3. poziom z dysku
        string h3Path = $"{HouseDir}/BlenderHouse_03.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(h3Path) != null)
            AssetDatabase.DeleteAsset(h3Path);

        // Zaktualizuj tablicę housePrefabs w Game_BlenderHouse.unity -> tylko [BlenderHouse_01, BlenderHouse_02]
        var h1Prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{HouseDir}/BlenderHouse_01.prefab");
        PatchBlenderSceneHouseList(h1Prefab, h2Prefab);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SantaHeist] Poziom 2 (domek2.1.fbx z mechanikami poziomu 3) gotowy, poziom 3 usunięty, scena zaktualizowana.");
    }

    static void PatchBlenderSceneHouseList(GameObject h1, GameObject h2)
    {
        if (h1 == null || h2 == null) return;
        var active = EditorSceneManager.GetActiveScene();
        bool wasActive = active.path == ModelScenePath;
        var scene = wasActive ? active : EditorSceneManager.OpenScene(ModelScenePath, OpenSceneMode.Additive);
        if (!scene.IsValid()) return;

        foreach (var rootGo in scene.GetRootGameObjects())
        {
            var gm = rootGo.GetComponentInChildren<GameManager>(true);
            if (gm == null) continue;
            gm.housePrefabs = new[] { h1, h2 };
            EditorUtility.SetDirty(gm);
            break;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (!wasActive) EditorSceneManager.CloseScene(scene, true);
    }

    // =====================================================================
    // IMPORT I MATERIAŁY MODELU domek2.1.fbx
    // =====================================================================

    static void PrepareModel2Import()
    {
        var imp = AssetImporter.GetAtPath(Model2Path) as ModelImporter;
        if (imp == null) return;
        bool changed = false;
        if (!imp.isReadable || imp.importCameras || imp.importLights)
        {
            imp.isReadable = true;
            imp.importCameras = false;
            imp.importLights = false;
            changed = true;
        }
        changed |= RemapModel2Materials(imp);
        if (changed) imp.SaveAndReimport();
    }

    static bool RemapModel2Materials(ModelImporter imp)
    {
        EnsureFolder(Model2MatDir);
        var map = imp.GetExternalObjectMap();
        float metersPerUv = Model2MetersPerUv();
        if (metersPerUv <= 0f) metersPerUv = 1f;

        bool changed = false;
        foreach (var (name, tex, size, tint, smooth) in Model2Textures)
        {
            var color = LoadModelTexture($"{ModelTexDir}/{tex}_1K-JPG_Color.jpg", false);
            if (color == null) continue;

            string path = $"{Model2MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                mat.SetTexture("_BaseMap", color);
                mat.SetColor("_BaseColor", tint);
                mat.SetFloat("_Smoothness", smooth);
                var normal = LoadModelTexture($"{ModelTexDir}/{tex}_1K-JPG_NormalGL.jpg", true);
                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.EnableKeyword("_NORMALMAP");
                }
                AssetDatabase.CreateAsset(mat, path);
            }

            float tiling = metersPerUv / size;
            mat.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            EditorUtility.SetDirty(mat);

            foreach (var srcName in new[] { name, name + ".001", name + ".002", name + ".003" })
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), srcName);
                if (!map.TryGetValue(id, out var current) || current != mat)
                {
                    imp.AddRemap(id, mat);
                    changed = true;
                }
            }
        }

        // Materiały jednolite / metaliczne / świąteczne / emisyjne
        foreach (var (name, color, glow, smooth, metallic) in Model2StyledMaterials)
        {
            string path = $"{Model2MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_Smoothness", smooth);
                mat.SetFloat("_Metallic", metallic);
                if (glow > 0f)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", color * glow);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                AssetDatabase.CreateAsset(mat, path);
            }

            foreach (var srcName in new[] { name, name + ".001", name + ".002", name + ".003" })
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), srcName);
                if (!map.TryGetValue(id, out var current) || current != mat)
                {
                    imp.AddRemap(id, mat);
                    changed = true;
                }
            }
        }

        // Szyby przezroczyste – tak samo jak w pierwszym domu
        foreach (var (glassName, glassColor) in new[]
                 {
                     ("Szklo_Okienne", new Color(0.75f, 0.85f, 1f, 0.15f)),
                     ("Szklo", new Color(0.85f, 0.92f, 1f, 0.25f)),
                 })
        {
            var glass = GlassMaterial(glassName, glassColor);
            var gid = new AssetImporter.SourceAssetIdentifier(typeof(Material), glassName);
            if (!map.TryGetValue(gid, out var cur) || cur != glass)
            {
                imp.AddRemap(gid, glass);
                changed = true;
            }
        }

        return changed;
    }

    static float Model2MetersPerUv()
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Model2Path);
        if (asset == null) return 0f;
        double area3 = 0, areaUv = 0;
        foreach (var mf in asset.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) continue;
            if (!mf.name.StartsWith("01_Podloga_Parter") && !mf.name.StartsWith("01_Sciany_Zewnetrzne_Parter")) continue;
            var v = mesh.vertices;
            var uv = mesh.uv;
            var t = mesh.triangles;
            if (uv.Length != v.Length) continue;
            var s = mf.transform.lossyScale;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = Vector3.Scale(v[t[i]], s), b = Vector3.Scale(v[t[i + 1]], s), c = Vector3.Scale(v[t[i + 2]], s);
                area3 += Vector3.Cross(b - a, c - a).magnitude * 0.5;
                Vector2 ua = uv[t[i]], ub = uv[t[i + 1]], uc = uv[t[i + 2]];
                areaUv += Mathf.Abs((ub.x - ua.x) * (uc.y - ua.y) - (uc.x - ua.x) * (ub.y - ua.y)) * 0.5;
            }
        }
        return areaUv > 1e-12 ? (float)System.Math.Sqrt(area3 / areaUv) : 0f;
    }

    // =====================================================================
    // BUDOWA POZIOMU 2 (domek2.1.fbx + MECHANIKI POZIOMU 3)
    // =====================================================================

    static GameObject BuildModel2House(Variant V, Dictionary<string, GameObject> props, Dictionary<string, GameObject> items,
        Dictionary<string, GameObject> chars, GameObject camPrefab)
    {
        var house = new GameObject("BlenderHouse_02").transform;

        var setup = house.gameObject.AddComponent<HouseSetup>();
        setup.houseName = V.name;
        setup.difficulty = 2; // trudność i pełne mechaniki poziomu 3
        setup.shoppingList = new List<string>(V.list);
        setup.hearingMultiplier = V.hearing;
        float area = 11f * 9f * Floors + 4.6f * 7.4f;
        float seconds = (25f + 0.08f * area + 8f * V.list.Length + 10f * Floors) * V.timeMult;
        setup.timeLimit = Mathf.Round(seconds / 5f) * 5f;

        PlaceModel2(house);
        Model2Blockers(house);
        Model2HideSpots(house, props);

        var slots = new List<(Vector3 pos, float rot)>(Model2ItemSlots);
        foreach (var slot in Model2Furnish(house)) slots.Add(slot);

        Model2ChristmasInside(house);
        Model2Items(house, items, slots);
        Model2Decor(house, slots);
        Model2Markers(house, setup);
        Model2Hazards(house, V, props, camPrefab);
        Model2Residents(house, V, chars, props);
        Model2Lights(house);

        return house.gameObject;
    }

    static void PlaceModel2(Transform house)
    {
        var holder = Group("Model", house);
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Model2Path);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, holder);

        Bounds B(string name)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>())
                if (r.name == name) return r.bounds;
            return new Bounds();
        }

        // Wyrównaj obrót tak, żeby podłoga parteru zaczynała się w (0, 0, 0), kominek był przy (0.55, 4.4), a choinka przy (1.3, 1.4)
        float bestYaw = 180f, bestErr = float.MaxValue;
        Vector3 bestOffset = Vector3.zero;
        for (int k = 0; k < 4; k++)
        {
            holder.localPosition = Vector3.zero;
            holder.localRotation = Quaternion.Euler(0, k * 90f, 0);
            var floor = B("01_Podloga_Parter_Drewno");
            var off = new Vector3(-floor.min.x, -floor.max.y, -floor.min.z);
            var fire = B("01_Komin_i_Kominek_Cegla").center + off;
            var tree = B("05_Swieta_Choinka_Pien_Drewno").center + off;
            float err = Vector2.Distance(new Vector2(fire.x, fire.z), new Vector2(0.55f, 4.40f)) +
                        Vector2.Distance(new Vector2(tree.x, tree.z), new Vector2(1.30f, 1.40f));
            if (err < bestErr)
            {
                bestErr = err;
                bestYaw = k * 90f;
                bestOffset = off;
            }
        }
        holder.localRotation = Quaternion.Euler(0, bestYaw, 0);
        holder.localPosition = bestOffset;

        foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
        {
            var r = mf.GetComponent<Renderer>();
            if (r != null)
            {
                foreach (var m in r.sharedMaterials)
                {
                    if (m != null && (m.name == "Szklo_Okienne" || m.name == "Szklo" || m.name.Contains("Emission")))
                        r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
            bool skip = false;
            foreach (var n in Model2NoCollider)
                if (mf.name.Contains(n)) { skip = true; break; }
            if (!skip) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = DoubleSidedMesh(mf.sharedMesh);
        }
    }

    // Niewidzialne blokery drzwi zewnętrznych (tarasowe + frontowe), żeby gracz nie wyszedł przez szybę
    static void Model2Blockers(Transform house)
    {
        var g = Group("Blockers", house);
        var back = Box("BackDoorBlocker", g, new Vector3(5.50f, 1.1f, 8.85f), new Vector3(1.5f, 2.2f, 0.3f), mDark, true);
        Object.DestroyImmediate(back.GetComponent<MeshRenderer>());
        var front = Box("FrontDoorBlocker", g, new Vector3(5.50f, 1.1f, 0.15f), new Vector3(1.7f, 2.2f, 0.3f), mDark, true);
        Object.DestroyImmediate(front.GetComponent<MeshRenderer>());
    }

    static void Model2HideSpots(Transform house, Dictionary<string, GameObject> props)
    {
        var g = Group("HideSpots", house);
        // Wbudowana szafa w sypialni dziecka (Sypialnia2_Szafa_Drewno: X 3.56..4.20, Z 7.34..8.68, otwiera się na -X)
        ModelHideSpot(g, "Hide_KidWardrobe", new Vector3(3.88f, U, 8.01f), new Vector3(0.64f, 2.10f, 1.34f), -90f);
        // Szafa w gabinecie na piętrze
        Hideable(Place(props["Closet"], g, new Vector3(7.35f, U, 0.68f), 0f), 0.9f);
        // Szafa w jadalni na parterze
        Hideable(Place(props["Closet"], g, new Vector3(7.35f, 0f, 0.68f), 0f), 0.9f);
        // Szafa w garażu
        Hideable(Place(props["Closet"], g, new Vector3(14.98f, GarageFloorY, 7.15f), -90f), 0.9f);
    }

    static List<(Vector3 pos, float rot)> Model2Furnish(Transform house)
    {
        var slots = new List<(Vector3, float)>();
        var f = Group("FurnitureKenney", house);
        const string F = "Furniture", H = "Holiday", C = "Cars";
        float G = GarageFloorY;

        // --- Salon (parter, X 0.3–4.2, Z 0.3–8.7) ---
        var liv = Group("LivingRoom", f);
        K(F, "lampSquareFloor", liv, new Vector3(0.68f, 0f, 8.20f), 45f, 1.55f, byHeight: true, collider: false);
        K(F, "pottedPlant", liv, new Vector3(3.75f, 0f, 8.25f), -135f, 1.15f, byHeight: true, collider: false);
        var lbook = K(F, "bookcaseOpenLow", liv, new Vector3(2.20f, 0f, 8.35f), 180f, 1.25f);
        if (lbook != null)
        {
            K(F, "books", liv, TopOf(lbook, new Vector3(-0.30f, 0f, 0f)), 180f, 0.36f, collider: false);
            K(F, "plantSmall1", liv, TopOf(lbook, new Vector3(0.32f, 0f, 0f)), 25f, 0.32f, byHeight: true, collider: false);
        }
        var lside = K(F, "sideTable", liv, new Vector3(3.25f, 0f, 6.28f), -90f, 0.55f);
        if (lside != null)
        {
            K(F, "lampRoundTable", liv, TopOf(lside), -90f, 0.38f, byHeight: true, collider: false);
        }
        K(F, "pillowBlue", liv, new Vector3(3.05f, 0.46f, 3.55f), -70f, 0.36f, collider: false);
        K(F, "pillow", liv, new Vector3(3.05f, 0.46f, 5.25f), -110f, 0.36f, collider: false);
        K(F, "pillow", liv, new Vector3(2.10f, 0.46f, 6.45f), 160f, 0.32f, collider: false);

        // --- Jadalnia (parter, X 6.9–10.7, Z 0.3–4.25) ---
        var din = Group("DiningRoom", f);
        K(F, "rugRectangle", din, new Vector3(8.75f, 0f, 1.98f), 0f, 2.6f, collider: false);
        K(F, "pottedPlant", din, new Vector3(10.25f, 0f, 3.25f), -120f, 1.1f, byHeight: true, collider: false);
        K(F, "radio", din, new Vector3(9.22f, 0.61f, 4.15f), 180f, 0.34f, collider: false);
        K(F, "plantSmall3", din, new Vector3(10.35f, 0.61f, 4.15f), 180f, 0.30f, byHeight: true, collider: false);

        // --- Kuchnia (parter, X 6.9–10.7, Z 4.55–8.7) ---
        var kit = Group("Kitchen", f);
        K(F, "kitchenMicrowave", kit, new Vector3(7.30f, 0.90f, 8.35f), 180f, 0.48f, collider: false);
        K(F, "kitchenCoffeeMachine", kit, new Vector3(9.55f, 0.90f, 8.35f), 180f, 0.36f, byHeight: true, collider: false);
        K(F, "toaster", kit, new Vector3(10.35f, 0.90f, 7.65f), -90f, 0.28f, collider: false);
        K(F, "kitchenBlender", kit, new Vector3(10.35f, 0.90f, 6.42f), -90f, 0.34f, byHeight: true, collider: false);
        K(F, "stoolBar", kit, new Vector3(8.35f, 0f, 5.45f), 0f, 0.68f, byHeight: true, collider: false);
        K(F, "stoolBar", kit, new Vector3(8.95f, 0f, 5.45f), 0f, 0.68f, byHeight: true, collider: false);
        K(F, "trashcan", kit, new Vector3(7.15f, 0f, 5.10f), 45f, 0.48f, byHeight: true, collider: false);

        // --- Garaż (X 11.2–15.3, Z 1.5–8.5, Y = -0.55) ---
        var gar = Group("Garage", f);
        K(C, "sedan", gar, new Vector3(13.30f, G, 4.10f), 180f, 4.0f);
        K(F, "bookcaseOpen", gar, new Vector3(15.02f, G, 5.45f), -90f, 1.85f, byHeight: true);
        K(F, "washerDryerStacked", gar, new Vector3(11.62f, G, 7.05f), 90f, 1.65f, byHeight: true);
        var gbox = K(F, "cardboardBoxClosed", gar, new Vector3(11.65f, G, 2.25f), 10f, 0.55f);
        if (gbox != null) K(F, "cardboardBoxClosed", gar, TopOf(gbox), 30f, 0.42f);
        K(F, "cardboardBoxOpen", gar, new Vector3(11.65f, G, 3.05f), -15f, 0.5f);
        K(F, "trashcan", gar, new Vector3(14.95f, G, 4.05f), -90f, 0.52f, byHeight: true, collider: false);
        K(F, "radio", gar, new Vector3(13.05f, 0.36f, 8.15f), 170f, 0.32f, collider: false);
        K(H, "sled", gar, new Vector3(14.90f, G, 2.55f), 0f, 1.15f);
        K(H, "present-a-cube", gar, new Vector3(11.65f, G, 3.70f), 20f, 0.35f, collider: false);
        K(H, "present-b-round", gar, new Vector3(11.65f, G, 4.20f), -25f, 0.32f, collider: false);
        slots.Add((new Vector3(14.30f, G, 6.80f), 40f));

        // --- Pokój dziecka (Sypialnia 2: X 0.3–4.2, Z 4.8–8.7, Y = 3.0) ---
        var kid = Group("KidsRoom", f);
        K(F, "rugRound", kid, new Vector3(2.40f, U, 7.15f), 0f, 1.75f, collider: false);
        K(F, "bear", kid, new Vector3(1.10f, U, 7.65f), 35f, 0.42f, byHeight: true, collider: false);
        var kdesk = K(F, "desk", kid, new Vector3(1.15f, U, 8.32f), 180f, 1.25f);
        K(F, "chairDesk", kid, new Vector3(1.15f, U, 7.70f), 0f, 0.85f, byHeight: true, collider: false);
        if (kdesk != null)
        {
            K(F, "lampRoundTable", kid, TopOf(kdesk, new Vector3(-0.42f, 0f, -0.05f)), 180f, 0.34f, byHeight: true, collider: false);
            slots.Add((TopOf(kdesk, new Vector3(0.18f, 0f, 0f)), 180f));
        }
        var kbook = K(F, "bookcaseOpenLow", kid, new Vector3(2.55f, U, 8.38f), 180f, 1.0f);
        if (kbook != null)
        {
            K(F, "books", kid, TopOf(kbook, new Vector3(-0.22f, 0f, 0f)), 180f, 0.32f, collider: false);
            K(F, "plantSmall3", kid, TopOf(kbook, new Vector3(0.25f, 0f, 0f)), 0f, 0.28f, byHeight: true, collider: false);
        }
        K(H, "train-locomotive", kid, new Vector3(2.90f, U, 8.10f), 90f, 0.45f, collider: false);
        K(H, "train-tender", kid, new Vector3(2.45f, U, 8.10f), 90f, 0.36f, collider: false);
        K(H, "train-wagon", kid, new Vector3(2.02f, U, 8.10f), 90f, 0.42f, collider: false);

        // --- Sypialnia rodziców (Sypialnia 1: X 0.3–4.2, Z 0.3–4.5, Y = 3.0) ---
        var master = Group("Master", f);
        K(F, "rugRectangle", master, new Vector3(2.90f, U, 2.50f), 90f, 1.95f, collider: false);
        K(F, "lampRoundFloor", master, new Vector3(3.80f, U, 0.55f), -135f, 1.5f, byHeight: true, collider: false);
        K(F, "lampRoundTable", master, new Vector3(0.65f, U + 0.56f, 0.65f), 90f, 0.38f, byHeight: true, collider: false);
        K(F, "pottedPlant", master, new Vector3(0.68f, U, 4.12f), 45f, 1.05f, byHeight: true, collider: false);
        K(F, "books", master, new Vector3(3.92f, U + 0.88f, 0.98f), -90f, 0.32f, collider: false);
        K(F, "plantSmall2", master, new Vector3(3.92f, U + 0.88f, 2.15f), -90f, 0.30f, byHeight: true, collider: false);
        K(F, "pillowBlue", master, new Vector3(0.95f, U + 0.74f, 2.10f), 90f, 0.35f, collider: false);

        // --- Gabinet (piętro, X 6.9–10.7, Z 0.3–4.25, Y = 3.0) ---
        var off = Group("Office", f);
        K(F, "rugSquare", off, new Vector3(8.70f, U, 2.80f), 0f, 1.85f, collider: false);
        K(F, "computerScreen", off, new Vector3(9.72f, U + 0.77f, 1.48f), 180f, 0.46f, collider: false);
        K(F, "computerKeyboard", off, new Vector3(9.72f, U + 0.77f, 1.70f), 180f, 0.34f, collider: false);
        K(F, "computerMouse", off, new Vector3(9.94f, U + 0.77f, 1.70f), 180f, 0.10f, collider: false);
        K(F, "lampSquareTable", off, new Vector3(8.56f, U + 0.77f, 1.32f), 25f, 0.36f, byHeight: true, collider: false);
        K(F, "books", off, new Vector3(8.62f, U + 0.77f, 1.66f), 15f, 0.30f, collider: false);
        K(F, "loungeChair", off, new Vector3(10.00f, U, 3.60f), -135f, 0.90f);
        K(F, "pottedPlant", off, new Vector3(7.35f, U, 3.85f), 45f, 1.05f, byHeight: true, collider: false);
        K(F, "trashcan", off, new Vector3(8.12f, U, 1.25f), 0f, 0.45f, byHeight: true, collider: false);

        // --- Łazienka (piętro, X 6.9–10.7, Z 4.55–8.7, Y = 3.0) ---
        var bath = Group("Bathroom", f);
        K(F, "rugRounded", bath, new Vector3(8.45f, U, 5.20f), 90f, 1.0f, collider: false);
        K(F, "rugRounded", bath, new Vector3(9.55f, U, 6.10f), 0f, 1.0f, collider: false);
        K(F, "pottedPlant", bath, new Vector3(7.25f, U, 8.25f), 45f, 0.95f, byHeight: true, collider: false);
        K(F, "plantSmall1", bath, new Vector3(7.92f, U + 0.85f, 8.39f), 180f, 0.28f, byHeight: true, collider: false);
        K(F, "trashcan", bath, new Vector3(10.25f, U, 7.95f), -90f, 0.42f, byHeight: true, collider: false);

        // --- Hol parteru i hol piętra ---
        var hall = Group("Hall", f);
        K(F, "rugDoormat", hall, new Vector3(5.50f, 0f, 0.68f), 0f, 1.15f, collider: false);
        K(F, "rugDoormat", hall, new Vector3(5.50f, 0f, 8.28f), 180f, 1.15f, collider: false);
        K(F, "pottedPlant", hall, new Vector3(4.65f, 0f, 0.65f), 45f, 1.1f, byHeight: true, collider: false);
        K(F, "coatRackStanding", hall, new Vector3(6.35f, 0f, 0.60f), 0f, 1.7f, byHeight: true, collider: false);
        K(F, "lampRoundTable", hall, new Vector3(6.45f, 0.82f, 5.65f), -90f, 0.36f, byHeight: true, collider: false);
        K(F, "plantSmall2", hall, new Vector3(6.45f, 0.82f, 6.40f), -90f, 0.28f, byHeight: true, collider: false);

        K(F, "rugRectangle", hall, new Vector3(5.50f, U, 7.75f), 0f, 1.55f, collider: false);
        K(F, "rugRectangle", hall, new Vector3(5.50f, U, 1.45f), 0f, 1.45f, collider: false);
        var hside = K(F, "sideTableDrawers", hall, new Vector3(4.78f, U, 0.62f), 0f, 0.60f);
        if (hside != null)
            K(F, "lampRoundTable", hall, TopOf(hside), 0f, 0.36f, byHeight: true, collider: false);
        K(F, "pottedPlant", hall, new Vector3(6.28f, U, 8.25f), -135f, 1.0f, byHeight: true, collider: false);

        return slots;
    }

    static void Model2ChristmasInside(Transform house)
    {
        var g = Group("Christmas", house);
        new GameObject("RichDecorMarker").transform.SetParent(g, false);
        const string H = "Holiday";

        // Kominek w salonie (X ≈ 0.55, Z ≈ 4.40) – dziadki do orzechów, wieniec, lampion i skarpety
        K(H, "nutcracker", g, new Vector3(0.62f, 0f, 3.30f), 90f, 0.72f, byHeight: true, collider: false);
        K(H, "nutcracker", g, new Vector3(0.62f, 0f, 5.50f), 90f, 0.72f, byHeight: true, collider: false);
        K(H, "wreath-decorated", g, new Vector3(0.80f, 1.85f, 4.40f), 90f, 0.55f, collider: false);
        K(H, "lantern", g, new Vector3(0.88f, 0f, 5.18f), 25f, 0.45f, byHeight: true, collider: false);
        K(H, "sock-red-cane", g, new Vector3(0.76f, 1.15f, 3.95f), 90f, 0.34f, byHeight: true, collider: false);
        K(H, "sock-green-cane", g, new Vector3(0.76f, 1.15f, 4.85f), 90f, 0.34f, byHeight: true, collider: false);

        // Pod choinką w salonie – bogatszy zestaw dekoracyjnych prezentów i świąteczna kolejka
        K(H, "present-a-cube", g, new Vector3(2.12f, 0f, 0.72f), 20f, 0.42f, collider: false);
        K(H, "present-b-round", g, new Vector3(0.62f, 0f, 2.28f), -15f, 0.38f, collider: false);
        K(H, "present-a-rectangle", g, new Vector3(0.72f, 0f, 2.68f), 65f, 0.44f, collider: false);
        K(H, "present-b-cube", g, new Vector3(2.38f, 0f, 1.25f), -30f, 0.34f, collider: false);
        K(H, "train-locomotive", g, new Vector3(2.15f, 0f, 2.35f), 135f, 0.42f, collider: false);
        K(H, "train-wagon", g, new Vector3(1.78f, 0f, 2.68f), 120f, 0.38f, collider: false);

        // Hol parteru i drzwi wejściowe
        K(H, "wreath-decorated", g, new Vector3(5.50f, 1.68f, 0.24f), 0f, 0.52f, collider: false);
        K(H, "lantern", g, new Vector3(4.78f, 0f, 8.28f), 15f, 0.48f, byHeight: true, collider: false);
        K(H, "present-b-rectangle", g, new Vector3(6.25f, 0f, 8.28f), -20f, 0.42f, collider: false);
        K(H, "candy-cane-red", g, new Vector3(6.45f, 0.82f, 6.03f), -90f, 0.26f, byHeight: true, collider: false);

        // Jadalnia i kuchnia – pierniczki, laski cukrowe, wieniec i lampki
        K(H, "wreath", g, new Vector3(10.62f, 1.88f, 2.00f), -90f, 0.55f, collider: false);
        K(H, "candy-cane-red", g, new Vector3(9.20f, 0.77f, 1.98f), 0f, 0.25f, byHeight: true, collider: false);
        K(H, "candy-cane-green", g, new Vector3(9.35f, 0.77f, 2.15f), 30f, 0.24f, byHeight: true, collider: false);
        K(H, "gingerbread-man", g, new Vector3(9.18f, 0.77f, 1.72f), 20f, 0.20f, byHeight: true, collider: false);
        K(H, "lights-red", g, new Vector3(9.80f, 0.61f, 3.96f), 180f, 0.65f, collider: false);
        K(H, "gingerbread-man", g, new Vector3(10.35f, 0.90f, 7.15f), -90f, 0.22f, byHeight: true, collider: false);
        K(H, "gingerbread-woman", g, new Vector3(10.35f, 0.90f, 7.42f), -90f, 0.22f, byHeight: true, collider: false);
        K(H, "candy-cane-green", g, new Vector3(8.22f, 0.90f, 6.02f), 45f, 0.24f, byHeight: true, collider: false);
        K(H, "lights-green", g, new Vector3(8.60f, 2.18f, 8.65f), 180f, 0.95f, collider: false);

        // Garaż – świąteczne akcenty
        K(H, "wreath", g, new Vector3(15.26f, 1.48f, 5.00f), -90f, 0.55f, collider: false);
        K(H, "lights-colored", g, new Vector3(13.00f, 1.45f, 8.62f), 180f, 0.95f, collider: false);

        // Piętro – pokój dziecka (choinka, prezenty, skarpety, płatki, lampki)
        K(H, "tree-decorated", g, new Vector3(0.75f, U, 7.05f), 90f, 1.18f, byHeight: true);
        K(H, "present-a-cube", g, new Vector3(1.18f, U, 6.72f), 15f, 0.30f, collider: false);
        K(H, "present-b-round", g, new Vector3(0.68f, U, 6.45f), -20f, 0.28f, collider: false);
        K(H, "snowflake-a", g, new Vector3(2.20f, U + 2.25f, 8.62f), 180f, 0.52f, collider: false);
        K(H, "snowflake-c", g, new Vector3(0.38f, U + 2.15f, 6.95f), 90f, 0.46f, collider: false);
        K(H, "lights-colored", g, new Vector3(1.50f, U + 2.22f, 4.86f), 0f, 0.85f, collider: false);
        PointLight("KidsTree", g, new Vector3(0.95f, U + 0.95f, 7.05f), new Color(1f, 0.7f, 0.4f), 0.9f, 3.8f);

        // Piętro – sypialnia rodziców
        K(H, "snowflake-b", g, new Vector3(2.20f, U + 2.15f, 0.38f), 0f, 0.52f, collider: false);
        K(H, "wreath-decorated", g, new Vector3(2.20f, U + 1.85f, 4.44f), 180f, 0.50f, collider: false);
        K(H, "candy-cane-red", g, new Vector3(3.92f, U + 0.88f, 1.92f), -90f, 0.24f, byHeight: true, collider: false);

        // Piętro – gabinet (druga mała świąteczna choinka + światełko)
        K(H, "tree-decorated-snow", g, new Vector3(10.22f, U, 0.68f), -45f, 1.05f, byHeight: true);
        PointLight("OfficeTree", g, new Vector3(10.05f, U + 0.85f, 0.82f), new Color(1f, 0.74f, 0.42f), 0.75f, 3.2f);
        K(H, "snowflake-a", g, new Vector3(8.80f, U + 2.20f, 4.28f), 180f, 0.48f, collider: false);

        // Piętro – hol górny i łazienka
        K(H, "wreath-decorated", g, new Vector3(5.50f, U + 2.10f, 8.62f), 180f, 0.52f, collider: false);
        K(H, "lantern", g, new Vector3(5.32f, U, 0.58f), 0f, 0.42f, byHeight: true, collider: false);
        K(H, "snowflake-c", g, new Vector3(8.60f, U + 2.20f, 4.62f), 0f, 0.44f, collider: false);

        // Świąteczne płatki na ścianach salonu
        K(H, "snowflake-a", g, new Vector3(2.20f, 2.25f, 0.38f), 0f, 0.52f, collider: false);
        K(H, "snowflake-b", g, new Vector3(4.15f, 2.15f, 5.20f), -90f, 0.48f, collider: false);
    }

    static void Model2Items(Transform house, Dictionary<string, GameObject> items, List<(Vector3 pos, float rot)> slots)
    {
        var g = Group("Stealables", house);
        var keys = new List<string>(items.Keys);
        if (keys.Count == 0) return;

        // Wstawiamy bazowe Stealable na wszystkich przygotowanych slotach (GiftRandomizer korzysta z ich pozycji)
        for (int i = 0; i < slots.Count; i++)
        {
            string id = keys[i % keys.Count];
            var slot = slots[i];
            var go = Place(items[id], g, slot.pos, slot.rot);
            go.AddComponent<Stealable>().itemId = id;
        }
    }

    static void Model2Decor(Transform house, List<(Vector3 pos, float rot)> slots)
    {
        var g = Group("Decor", house);
        var avoid = new List<Vector3>();
        for (int i = 0; i < slots.Count; i++)
            avoid.Add(slots[i].pos);
        avoid.AddRange(Model2VaseSpots);
        avoid.AddRange(Model2ToySpots);
        // Omijaj stroik na środku stołu w jadalni
        avoid.Add(new Vector3(8.75f, 0.77f, 1.98f));

        var placed = new List<Vector3>();
        for (int s = 0; s < Model2DecorSurfaces.Length; s++)
        {
            var (c, size) = Model2DecorSurfaces[s];
            int count = Mathf.Clamp(Mathf.RoundToInt(size.x * size.y * 4.5f) + 1, 1, 5);
            Scatter(g, c, size, count, SmallDecor, 0.25f, new System.Random(2200 + s * 37), avoid, placed);
        }
    }

    static void Model2Markers(Transform house, HouseSetup setup)
    {
        var mk = Group("GameplayMarkers", house);

        // Start plecami do kominka (kominek x ≈ 0.72, stolik kawowy zaczyna się przy x = 1.73 → idealny środek x = 1.22)
        var spawn = Marker("PlayerSpawn", mk, new Vector3(1.22f, 0f, 4.40f), 1);
        spawn.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        setup.playerSpawn = spawn.transform;

        var exit = Trigger("ChimneyExit", mk, new Vector3(0.85f, 1f, 4.40f), new Vector3(0.55f, 2f, 1.6f), 3);
        exit.AddComponent<ChimneyExit>();

        // Choinka w rogu salonu (pień ≈ 1.30, 1.40)
        var gift = Trigger("GiftDropZone", mk, new Vector3(1.75f, 0.75f, 1.85f), new Vector3(2.3f, 1.5f, 2.3f), 4);
        var zone = gift.AddComponent<GiftDropZone>();
        var points = new Transform[10];
        for (int k = 0; k < points.Length; k++)
        {
            float a = (0f + k * 90f / (points.Length - 1)) * Mathf.Deg2Rad;
            float r = k % 2 == 0 ? 0.88f : 1.18f;
            var pt = new GameObject("Drop_" + k).transform;
            pt.SetParent(mk, false);
            pt.localPosition = new Vector3(
                Mathf.Max(0.55f, 1.30f + Mathf.Cos(a) * r),
                0f,
                Mathf.Max(0.55f, 1.40f + Mathf.Sin(a) * r));
            points[k] = pt;
        }
        zone.dropPoints = points;
        setup.giftZone = zone;
    }

    static void Model2Hazards(Transform house, Variant V, Dictionary<string, GameObject> props, GameObject camPrefab)
    {
        var hz = Group("Hazards", house);

        foreach (int i in V.cams)
        {
            if (i < 0 || i >= Model2CamSpots.Length) continue;
            var (pos, look) = Model2CamSpots[i];
            Vector3 d = look - pos;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float flat = new Vector2(d.x, d.z).magnitude;
            var cam = Place(camPrefab, hz, pos, yaw);
            cam.name = "SecurityCamera_" + i;
            cam.GetComponent<SecurityCamera>().pitch = Mathf.Clamp(Mathf.Atan2(-d.y, flat) * Mathf.Rad2Deg, 15f, 50f);
        }

        foreach (int i in V.lasers)
        {
            if (i < 0 || i >= Model2LaserSpots.Length) continue;
            var (a, b, blink) = Model2LaserSpots[i];
            BuildLaser("Laser_" + i, hz, a, b, blink);
        }

        foreach (int i in V.vases)
        {
            if (i < 0 || i >= Model2VaseSpots.Length) continue;
            Place(props["Vase"], hz, Model2VaseSpots[i], i * 41f).name = "Vase_" + i;
        }

        foreach (int i in V.toys)
        {
            if (i < 0 || i >= Model2ToySpots.Length) continue;
            Place(props["SqueakyToy"], hz, Model2ToySpots[i], i * 65f).name = "SqueakyToy_" + i;
        }
    }

    static void Model2Residents(Transform house, Variant V, Dictionary<string, GameObject> chars, Dictionary<string, GameObject> props)
    {
        var g = Group("Residents", house);

        // Rodzic w sypialni 1 (łóżko X 0.32..2.45, Z 0.95..4.05, wezgłowie od zachodu)
        AddResident(g, chars["Parent"], new Vector3(1.35f, U + 0.65f, 2.50f), 90f, new Vector3(3.05f, U, 2.55f));

        // Dziecko w sypialni 2 (łóżko X 0.33..2.35, Z 5.02..6.28, wezgłowie od zachodu)
        if (V.kid)
            AddResident(g, chars["Kid"], new Vector3(1.35f, U + 0.60f, 5.65f), 90f, new Vector3(2.90f, U, 5.65f));

        // Pies pilnujący centralnego holu na parterze
        if (V.dog)
        {
            Place(props["DogBed"], g, new Vector3(5.05f, 0f, 7.65f), 0f);
            AddResident(g, chars["Dog"], new Vector3(5.05f, 0.1f, 7.65f), 0f, new Vector3(5.05f, 0f, 7.65f));
        }
    }

    static void Model2Lights(Transform house)
    {
        var l = Group("Lights", house);
        var warm = new Color(1f, 0.82f, 0.6f);
        var night = new Color(0.65f, 0.72f, 1f);
        var cool = new Color(0.8f, 0.9f, 1f);

        PointLight("Living", l, new Vector3(2.4f, 2.5f, 4.4f), warm, 2.0f, 9f, true);
        PointLight("Fire", l, new Vector3(1.05f, 0.6f, 4.4f), new Color(1f, 0.5f, 0.2f), 3.0f, 6f);
        PointLight("Tree", l, new Vector3(1.6f, 1.5f, 1.7f), new Color(1f, 0.75f, 0.4f), 2.1f, 4.5f);
        PointLight("Hall", l, new Vector3(5.5f, 2.5f, 4.5f), warm, 1.0f, 8f);
        PointLight("Dining", l, new Vector3(8.8f, 2.5f, 2.2f), warm, 1.2f, 7f);
        PointLight("Kitchen", l, new Vector3(8.8f, 2.5f, 6.8f), warm, 1.4f, 8f);
        PointLight("Garage", l, new Vector3(13.3f, 2.1f, 5.0f), cool, 1.1f, 8f);

        PointLight("HallUpper", l, new Vector3(5.5f, U + 2.2f, 4.8f), warm, 1.0f, 8f);
        PointLight("Master", l, new Vector3(2.3f, U + 2.2f, 2.4f), night, 0.85f, 8f);
        PointLight("MasterLamp", l, new Vector3(3.6f, U + 1.2f, 0.8f), warm, 0.7f, 4f);
        PointLight("Kids", l, new Vector3(2.3f, U + 2.2f, 6.8f), new Color(0.8f, 0.65f, 1f), 0.9f, 7f);
        PointLight("Office", l, new Vector3(8.8f, U + 2.2f, 2.2f), warm, 0.95f, 7f);
        PointLight("BathUpper", l, new Vector3(8.8f, U + 2.2f, 6.8f), cool, 0.75f, 7f);
    }
}
