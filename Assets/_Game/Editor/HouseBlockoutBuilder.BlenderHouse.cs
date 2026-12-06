// Wersja gry na domku z Blendera (Art/Models/House/house2.fbx – poprawiona wersja; stary house.fbx zostaje w repo).
// Menu: Tools > Santa Heist > Build Game (Blender House)
//
// - Model wstawiany jest do każdego wariantu domu i automatycznie wyrównywany:
//   podłoga parteru na y = 0, róg domu w (0, 0), kominek przy zachodniej ścianie (x ≈ 0).
// - Wszystkie siatki modelu dostają MeshCollider (poza drobnymi ozdobami), z nich liczy się też NavMesh.
// - Kryjówki: szafa w sypialni, szafa w pokoju dziecka, szafa w jadalni i w piwnicy (prysznic to zwykły prysznic, nie kryjówka).
// - Wynik: Houses/BlenderHouse_01..03 i scena Scenes/Game_BlenderHouse.unity. Stara wersja (Build Game) zostaje.
//
// Układ modelu (metry, x = wschód, z = w głąb domu, front z drzwiami przy z = 0):
//   PARTER (y=0): salon+kuchnia otwarte x 0–5,5 | jadalnia x 5,7–9,7 z 0–4,1 | schody x 5,75–6,85 z 4,3→8,1
//                 gabinet x 6,9–9,7 z 4,3–6,1 | łazienka x 7,3–9,7 z 6,3–9,7
//   PIĘTRO (y=3): sypialnia rodziców x 0,9–5,3 | podest x 5,5–6,9 z 8,1–9,7 | łazienka x 6,9–9,7 z 6,9–9,7
//                 korytarz x 6,9–9,7 z 4,3–6,7 | pokój dziecka x 5,5–9,7 z 0,3–4,1

using System.Collections.Generic;
using SantaHeist;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class HouseBlockoutBuilder
{
    const string ModelPath = Root + "/Art/Models/House/house2.fbx";
    const string ModelScenePath = SceneDir + "/Game_BlenderHouse.unity";
    // Teren w modelu jest schodkowy: podjazd i garaż w piwnicy ~2,6 m pod parterem,
    // a ogródek przed werandą (bałwan, schody) ~1,4 m pod parterem.
    const float ModelGroundY = -2.7f;   // środek płyty śniegu, wierzch na -2,65 (poziom podjazdu)
    const float ModelTerraceTop = -1.42f;

    // obiekty z modelu, które nie powinny istnieć (zbłąkane kopie w punkcie 0,0)
    static readonly string[] ModelRemove = { "Sypialnia2_Biurko_Drewno.001", "Sypialnia2_Krzeslo_Drewno.001" };

    // bez collidera: drobne ozdoby, dywan i meble zamienione na kryjówki
    static readonly string[] ModelNoCollider =
    {
        "Lampki", "Gwiazda", "Bombki", "Lancuch", "Okucia", "Girlanda", "Skarpety", "Swiece", "Stroik", "Wieniec",
        "Dekoracja", "Dywan", "Plane.", "Cube", "Sypialnia1_Szafa", "Sypialnia2_Szafa",
    };

    // (obiekt z modelu, do którego się przyczepiamy – wtedy pos to przesunięcie od środka jego wierzchu; obrót)
    static readonly (string anchor, Vector3 pos, float rot)[] ModelItemSlots =
    {
        (null, new Vector3(2.2f, 0.45f, 3.0f), 30),              // ława w salonie
        (null, new Vector3(7.6f, 0.76f, 2.1f), 0),               // stół w jadalni
        (null, new Vector3(2.6f, 0.91f, 7.3f), 90),              // wyspa kuchenna
        (null, new Vector3(1.3f, 0.9f, 9.4f), 180),              // blat pod oknem w kuchni
        (null, new Vector3(5.23f, 0.58f, 3.6f), -90),            // szafka RTV
        ("Gabinet_Biurko_Drewno", Vector3.zero, 90),             // biurko w gabinecie
        ("Lazienka1_Szafka_Umywalka_Ceramika", new Vector3(0.45f, 0f, 0f), 180), // umywalka
        (null, new Vector3(1.21f, U + 0.58f, 1.82f), 90),        // szafka nocna rodziców
        (null, new Vector3(1.22f, U + 0.88f, 7.0f), 90),         // komoda w sypialni
        (null, new Vector3(8.9f, U + 0.75f, 3.6f), 180),         // biurko dziecka
        (null, new Vector3(7.05f, U + 0.56f, 0.6f), 0),          // szafka nocna dziecka
        (null, new Vector3(2.7f, U + 0.72f, 3.3f), 40),          // łóżko rodziców
        (null, new Vector3(8.6f, U, 8.6f), 20),                  // podłoga pokoju przechodniego na piętrze
    };

    // sloty z ModelItemSlots + dokładane przez meble Kenney (ModelFurnish) – liczone dla każdego domu
    static List<(string anchor, Vector3 pos, float rot)> modelSlots;

    static readonly (Vector3 pos, Vector3 look)[] ModelCamSpots =
    {
        (new Vector3(5.3f, 2.6f, 0.5f), new Vector3(2f, 0f, 4f)),           // salon (nieużywana: tam jest start)
        (new Vector3(5.35f, 2.6f, 9.45f), new Vector3(2.5f, 0f, 7.5f)),     // kuchnia
        (new Vector3(9.5f, U + 2.2f, 9.5f), new Vector3(6.3f, U, 8.6f)),    // przechodni pokój/podest na piętrze
        (new Vector3(9.5f, 2.6f, 0.5f), new Vector3(6.5f, 0f, 3.5f)),       // jadalnia (wejście na schody)
        (new Vector3(5.1f, U + 2.2f, 0.5f), new Vector3(2.5f, U, 4.5f)),    // sypialnia rodziców
    };

    // na wysokości 1,3 m – da się przejść pod spodem w kucki
    static readonly (Vector3 a, Vector3 b, bool blink)[] ModelLaserSpots =
    {
        (new Vector3(5.7f, 1.3f, 4.2f), new Vector3(7.87f, 1.3f, 4.2f), false),          // jadalnia → schody/gabinet
        (new Vector3(7.22f, U + 1.3f, 4.2f), new Vector3(8.08f, U + 1.3f, 4.2f), true),  // drzwi pokoju dziecka (miga)
        (new Vector3(7.32f, 1.3f, 6.2f), new Vector3(8.08f, 1.3f, 6.2f), false),         // drzwi łazienki na parterze
    };

    static readonly (Vector3 c, Vector2 size)[] ModelCreakSpots =
    {
        (new Vector3(4.3f, 0f, 1.2f), new Vector2(1.6f, 1.4f)),   // salon przy drzwiach
        (new Vector3(6.2f, U, 8.9f), new Vector2(1.2f, 1.4f)),    // podest schodów
        (new Vector3(3.0f, 0f, 8.4f), new Vector2(2.0f, 1.0f)),   // kuchnia
        (new Vector3(3.8f, U, 3.1f), new Vector2(1.0f, 2.0f)),    // przy łóżku rodziców
    };

    static readonly Vector3[] ModelVaseSpots =
    {
        new Vector3(3.4f, 0f, 0.55f), new Vector3(0.55f, 0f, 5.6f), new Vector3(9.4f, 0f, 3.8f), new Vector3(7.15f, U, 6.45f),
    };

    static readonly Vector3[] ModelToySpots =
    {
        new Vector3(7.5f, U, 2.5f), new Vector3(8.5f, U, 5.5f), new Vector3(4.6f, 0f, 5.9f),
    };

    static readonly (Vector3 c, Vector2 size)[] ModelDecorSurfaces =
    {
        (new Vector3(2.2f, 0.45f, 3.3f), new Vector2(0.7f, 0.9f)),      // ława
        (new Vector3(7.97f, 0.76f, 2.27f), new Vector2(1.5f, 0.7f)),    // stół
        (new Vector3(2.95f, 0.91f, 7.25f), new Vector2(1.8f, 0.8f)),    // wyspa
        (new Vector3(0.64f, 0.9f, 7.5f), new Vector2(0.5f, 2.2f)),      // blat przy ścianie
        (new Vector3(1.22f, U + 0.88f, 7.0f), new Vector2(0.45f, 1.4f)),// komoda
        (new Vector3(8.87f, U + 0.75f, 3.6f), new Vector2(1.2f, 0.55f)),// biurko dziecka
        (new Vector3(5.23f, 0.58f, 3.35f), new Vector2(0.4f, 1.4f)),    // szafka RTV
    };

    // =====================================================================
    // MENU
    // =====================================================================
    [MenuItem("Tools/Santa Heist/Build Game (Blender House)")]
    public static void BuildGameBlenderHouse()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) == null)
        {
            EditorUtility.DisplayDialog("Build Game (Blender House)", "Nie ma modelu " + ModelPath, "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        PrepareModelImport();
        ResetModelGenerated();
        foreach (var d in new[] { MatDir, PropDir, ItemDir, DecorDir, PrefabDir, HouseDir, SceneDir }) EnsureFolder(d);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        CreateMaterials();
        var props = CreateProps();
        var items = CreateStealables();
        decor = CreateDecor();
        var player = CreatePlayerPrefab();
        var chars = CreateCharacterPrefabs();
        var camPrefab = CreateSecurityCameraPrefab();

        var housesList = new List<GameObject>();

        // Poziom 1: stary dom (house2.fbx) z mechanikami wariantu 0 (Dom Kowalskich)
        var h1 = BuildModelHouse(0, props, items, chars, camPrefab);
        housesList.Add(PrefabUtility.SaveAsPrefabAsset(h1, $"{HouseDir}/BlenderHouse_01.prefab"));
        Object.DestroyImmediate(h1);

        // Poziom 2: nowy dom (Assets/domek2.1.fbx) z pełnymi mechanikami dawnego poziomu 3 (Dom Wiśniewskich)
        if (AssetDatabase.LoadAssetAtPath<GameObject>(Model2Path) != null)
        {
            PrepareModel2Import();
            ResetGenerated(Model2MeshDir, Model2GenPath);
            var h2 = BuildModel2House(Variants[2], props, items, chars, camPrefab);
            housesList.Add(PrefabUtility.SaveAsPrefabAsset(h2, $"{HouseDir}/BlenderHouse_02.prefab"));
            Object.DestroyImmediate(h2);
        }
        else
        {
            var h2 = BuildModelHouse(2, props, items, chars, camPrefab);
            housesList.Add(PrefabUtility.SaveAsPrefabAsset(h2, $"{HouseDir}/BlenderHouse_02.prefab"));
            Object.DestroyImmediate(h2);
        }

        // Usuń nieużywany 3. poziom
        string oldH3 = $"{HouseDir}/BlenderHouse_03.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(oldH3) != null)
            AssetDatabase.DeleteAsset(oldH3);

        var houses = housesList.ToArray();

        BuildGameScene(houses, player, new Vector3(1.4f, 0f, 3.7f), ModelGroundY);
        ModelOutdoor(GameObject.Find("Environment").transform);
        EditorSceneManager.SaveScene(scene, ModelScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[SantaHeist] Gotowe: " + ModelScenePath + " + Houses/BlenderHouse_01..02 (2 poziomy). Wciśnij Play.");
    }

    // Model ma mieć czytelne siatki (MeshCollider i NavMesh w buildzie), bez kamer i świateł z Blendera.
    static void PrepareModelImport()
    {
        var imp = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (imp == null) return;
        bool changed = false;
        if (!imp.isReadable || imp.importCameras || imp.importLights)
        {
            imp.isReadable = true;
            imp.importCameras = false;
            imp.importLights = false;
            changed = true;
        }
        changed |= RemapModelMaterials(imp);
        if (changed) imp.SaveAndReimport();
    }

    // =====================================================================
    // TEKSTURY (ambientCG, CC0) – Art/Models/House/Textures
    // Materiał z Blendera (po nazwie) → nasz materiał URP Lit w Art/Models/House/Materials.
    // Istniejących .mat nie nadpisujemy – można je stroić ręcznie (Tiling, kolor, Smoothness).
    // Tekstury wymagają UV w modelu.
    // =====================================================================
    const string ModelTexDir = Root + "/Art/Models/House/Textures";
    const string ModelMatDir = Root + "/Art/Models/House/Materials";

    // size = ile metrów ma jeden kafel tekstury w rzeczywistości (deska, cegła, dachówka w realnej skali)
    static readonly (string mat, string tex, float size, Color tint)[] ModelTextures =
    {
        ("Siding_Elewacja", "WoodSiding008", 2f, Color.white),
        ("Gont_Dachowy", "RoofingTiles013A", 2f, Color.white),
        ("Cegla_Komin", "Bricks105", 1.5f, Color.white),
        ("Drewno_Podloga", "WoodFloor051", 2f, Color.white),
        ("Drewno_Weranda", "Planks037A", 2f, Color.white),
        ("Tynk_Wewnetrzny", "Plaster001", 2f, Color.white),
        ("Tynk_Fundament", "Plaster007", 2f, new Color(0.85f, 0.85f, 0.85f)),
        ("Beton_Posadzka", "Concrete034", 2f, Color.white),
        ("Beton_Podjazd", "Concrete034", 2f, new Color(0.8f, 0.8f, 0.8f)),
        ("Beton_Schody", "Concrete034", 2f, Color.white),
        ("Kamien_Murek", "PavingStones138", 2f, Color.white),
        ("Kamien", "PavingStones138", 1.5f, Color.white),
        ("Dywan", "Carpet016", 1f, Color.white),
        ("Obicie", "Fabric026", 0.6f, Color.white),
        ("Posciel", "Fabric026", 0.6f, new Color(0.95f, 0.95f, 1f)),
        ("Materac", "Fabric026", 0.6f, Color.white),
        ("Drewno", "Wood098", 1f, Color.white),
        ("Drewno_Jasne", "Wood098", 1f, Color.white),
        ("Drewno_Schody", "Wood098", 1f, new Color(0.8f, 0.65f, 0.5f)),
        ("Drewno_Stopnice", "Wood098", 1f, new Color(0.8f, 0.65f, 0.5f)),
        ("Drewno_Konstrukcyjne", "Wood098", 1f, new Color(0.75f, 0.6f, 0.45f)),
        ("Drewno_Laty", "Wood098", 1f, new Color(0.75f, 0.6f, 0.45f)),
        ("Drewno_Ciemne", "Wood098", 1f, new Color(0.45f, 0.3f, 0.2f)),
    };

    /// Tworzy brakujące materiały i podpina je pod model. Zwraca true, jeśli trzeba przeimportować model.
    /// Tiling liczony jest przy każdym buildzie z gęstości UV modelu – kolor i reszta ustawień materiału zostają.
    static bool RemapModelMaterials(ModelImporter imp)
    {
        EnsureFolder(ModelMatDir);
        var map = imp.GetExternalObjectMap();
        float metersPerUv = ModelMetersPerUv();
        modelMetersPerUv = metersPerUv;
        if (metersPerUv <= 0f) Debug.LogWarning("[SantaHeist] Nie udało się zmierzyć UV modelu – tiling = 1.");
        else Debug.Log($"[SantaHeist] UV modelu: {metersPerUv:0.#} m na 1 jednostkę UV.");

        bool changed = false;
        foreach (var (name, tex, size, tint) in ModelTextures)
        {
            var color = LoadModelTexture($"{ModelTexDir}/{tex}_1K-JPG_Color.jpg", false);
            if (color == null) continue;

            string path = $"{ModelMatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                mat.SetTexture("_BaseMap", color);
                mat.SetColor("_BaseColor", tint);
                mat.SetFloat("_Smoothness", 0.15f);
                var normal = LoadModelTexture($"{ModelTexDir}/{tex}_1K-JPG_NormalGL.jpg", true);
                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.EnableKeyword("_NORMALMAP");
                }
                AssetDatabase.CreateAsset(mat, path);
            }

            float tiling = metersPerUv > 0f ? metersPerUv / size : 1f;
            mat.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            EditorUtility.SetDirty(mat);

            // Blender przy kopiowaniu obiektów robi duplikaty materiałów ("Tynk_Wewnetrzny.001") – ta sama tekstura
            foreach (var srcName in new[] { name, name + ".001", name + ".002" })
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), srcName);
                if (!map.TryGetValue(id, out var current) || current != mat)
                {
                    imp.AddRemap(id, mat);
                    changed = true;
                }
            }
        }
        // szyby przezroczyste – widać przez okna, nie rzucają cienia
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

    /// Ile metrów modelu przypada na 1 jednostkę UV (mierzone na podłodze i ścianach parteru).
    /// Kolega rozkładał UV wszystkich obiektów naraz, więc gęstość jest wszędzie taka sama.
    static float ModelMetersPerUv()
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (asset == null) return 0f;
        double area3 = 0, areaUv = 0;
        foreach (var mf in asset.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) continue;
            if (!mf.name.StartsWith("02_Strop_Parter") && !mf.name.StartsWith("02_Sciany_Zewnetrzne_Parter")) continue;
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

    static Texture2D LoadModelTexture(string path, bool normalMap)
    {
        if (normalMap && AssetImporter.GetAtPath(path) is TextureImporter ti &&
            ti.textureType != TextureImporterType.NormalMap)
        {
            ti.textureType = TextureImporterType.NormalMap;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // =====================================================================
    // DOM Z MODELU
    // =====================================================================
    static GameObject BuildModelHouse(int v, Dictionary<string, GameObject> props, Dictionary<string, GameObject> items,
        Dictionary<string, GameObject> chars, GameObject camPrefab)
    {
        var V = Variants[v];
        var house = new GameObject($"BlenderHouse_0{v + 1}").transform;

        var setup = house.gameObject.AddComponent<HouseSetup>();
        setup.houseName = V.name;
        setup.difficulty = v;
        setup.shoppingList = new List<string>(V.list);
        setup.hearingMultiplier = V.hearing;
        float area = 10f * 10f * Floors;
        float seconds = (25f + 0.08f * area + 8f * V.list.Length + 10f * Floors) * V.timeMult;
        setup.timeLimit = Mathf.Round(seconds / 5f) * 5f;

        var bounds = PlaceModel(house);
        // bez dobudowanych ścian klatki schodowej – nowy model ma własne ściany i balustrady
        ModelBlockers(house);
        ModelHideSpots(house, props);
        modelSlots = new List<(string anchor, Vector3 pos, float rot)>(ModelItemSlots);
        foreach (var (pos, rot) in ModelFurnish(house)) modelSlots.Add((null, pos, rot));
        ModelChristmasInside(house);
        ModelItems(house, items, v, bounds);
        ModelDecor(house, v, bounds);
        ModelMarkers(house, setup);
        ModelHazards(house, V, props, camPrefab);
        ModelResidents(house, V, chars, props);
        ModelLights(house);
        return house.gameObject;
    }

    /// Wstawia model, dobiera obrót tak, żeby kominek i choinka wypadły tam, gdzie zakłada układ, dokłada collidery.
    /// Zwraca granice obiektów modelu (w układzie domu) po nazwie.
    static Dictionary<string, Bounds> PlaceModel(Transform house)
    {
        var holder = Group("Model", house);
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, holder);

        foreach (var t in model.GetComponentsInChildren<Transform>(true))
            if (System.Array.IndexOf(ModelRemove, t.name) >= 0) t.gameObject.SetActive(false);

        Bounds B(string name)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>())
                if (r.name == name) return r.bounds;
            Debug.LogWarning("[SantaHeist] W modelu brak obiektu " + name);
            return new Bounds();
        }

        // szukamy obrotu, przy którym kominek jest przy (0,55; 3,7), a choinka przy (1; 1)
        float bestYaw = 0f, bestErr = float.MaxValue;
        Vector3 bestOffset = Vector3.zero;
        for (int k = 0; k < 4; k++)
        {
            holder.localPosition = Vector3.zero;
            holder.localRotation = Quaternion.Euler(0, k * 90f, 0);
            var floor = B("02_Strop_Parter_Podloga_Drewno");
            var off = new Vector3(-floor.min.x, -floor.max.y, -floor.min.z);
            var fire = B("Salon_Kominek_Kamien").center + off;
            var tree = B("Choinka_Stojak_i_Pien").center + off;
            float err = Vector2.Distance(new Vector2(fire.x, fire.z), new Vector2(0.55f, 3.7f)) +
                        Vector2.Distance(new Vector2(tree.x, tree.z), new Vector2(0.98f, 1f));
            if (err < bestErr)
            {
                bestErr = err;
                bestYaw = k * 90f;
                bestOffset = off;
            }
        }
        holder.localRotation = Quaternion.Euler(0, bestYaw, 0);
        holder.localPosition = bestOffset;
        if (bestErr > 0.5f)
            Debug.LogWarning($"[SantaHeist] Model nie pasuje do układu (błąd {bestErr:0.00} m) – " +
                             "czy kolega coś przesunął? Pozycje łupów i kamer mogą być złe.");

        var result = new Dictionary<string, Bounds>();
        foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
        {
            var r = mf.GetComponent<Renderer>();
            if (r != null) result[mf.name] = r.bounds;
            if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
            bool skip = false;
            foreach (var n in ModelNoCollider)
                if (mf.name.Contains(n)) { skip = true; break; }
            // dwustronny collider – przez ściany z odwróconymi normalnymi nie da się przejść
            if (!skip) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = DoubleSidedMesh(mf.sharedMesh);
        }
        ModelTweak(model);
        return result;
    }

    // niewidzialne ściany: drzwi tarasowe (na wypadek gdyby szyba nie zamykała przejścia)
    static void ModelBlockers(Transform house)
    {
        var g = Group("Blockers", house);
        var b = Box("BackDoorBlocker", g, new Vector3(4.8f, 1.1f, 9.85f), new Vector3(1.2f, 2.2f, 0.3f), mDark, true);
        Object.DestroyImmediate(b.GetComponent<MeshRenderer>());
    }

    static void ModelHideSpots(Transform house, Dictionary<string, GameObject> props)
    {
        var g = Group("HideSpots", house);
        ModelHideSpot(g, "Hide_MasterWardrobe", new Vector3(1.87f, U, 9.34f), new Vector3(1.94f, 2.15f, 0.68f), 180);
        ModelHideSpot(g, "Hide_KidWardrobe", new Vector3(5.85f, U, 3.35f), new Vector3(1.34f, 2.1f, 0.64f), 90);
        // na parterze w modelu nie ma szafy – stawiamy szafę w rogu jadalni (z dala od wejścia na schody) i drugą w piwnicy
        Hideable(Place(props["Closet"], g, new Vector3(6.2f, 0f, 0.66f), 0), 0.9f);
        Hideable(Place(props["Closet"], g, new Vector3(9.33f, Basement, 5.0f), -90), 0.9f);
    }

    // kryjówka w meblu z modelu: box collider w miejscu mebla, przód = +Z lokalnie
    static void ModelHideSpot(Transform parent, string name, Vector3 floorCenter, Vector3 size, float yaw)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = floorCenter;
        go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        var bc = go.AddComponent<BoxCollider>();
        bc.center = new Vector3(0, size.y / 2f, 0);
        bc.size = size;
        Hideable(go, size.z / 2f + 0.55f);
    }

    static Vector3 ModelSlotPos((string anchor, Vector3 pos, float rot) slot, Dictionary<string, Bounds> bounds)
    {
        if (slot.anchor != null && bounds.TryGetValue(slot.anchor, out var b))
            return new Vector3(b.center.x, b.max.y, b.center.z) + slot.pos;
        return slot.pos;
    }

    static void ModelItems(Transform house, Dictionary<string, GameObject> items, int v, Dictionary<string, Bounds> bounds)
    {
        var g = Group("Stealables", house);
        int idx = 0;
        for (int i = 0; i < ItemCatalog.Ids.Length; i++)
        {
            string id = ItemCatalog.Ids[i];
            if (!items.TryGetValue(id, out var prefab)) continue;
            var slot = modelSlots[(idx + v * 4) % modelSlots.Count];
            var go = Place(prefab, g, ModelSlotPos(slot, bounds), slot.rot);
            go.AddComponent<Stealable>().itemId = id;
            idx++;
        }
    }

    static void ModelDecor(Transform house, int v, Dictionary<string, Bounds> bounds)
    {
        var g = Group("Decor", house);
        var avoid = new List<Vector3>();
        for (int i = 0; i < ItemCatalog.Ids.Length; i++)
            avoid.Add(ModelSlotPos(modelSlots[(i + v * 4) % modelSlots.Count], bounds));
        avoid.AddRange(ModelVaseSpots);
        avoid.AddRange(ModelToySpots);
        var placed = new List<Vector3>();

        for (int s = 0; s < ModelDecorSurfaces.Length; s++)
        {
            var (c, size) = ModelDecorSurfaces[s];
            int count = Mathf.Clamp(Mathf.RoundToInt(size.x * size.y * 5f) + 1, 1, 5);
            Scatter(g, c, size, count, SmallDecor, 0.25f, new System.Random(1000 + v * 97 + s), avoid, placed);
        }
        // bez bałaganu na podłodze – drobiazgi tylko na blatach, żeby dało się swobodnie chodzić
    }

    static void ModelMarkers(Transform house, HouseSetup setup)
    {
        var mk = Group("GameplayMarkers", house);

        var spawn = Marker("PlayerSpawn", mk, new Vector3(1.4f, 0f, 3.7f), 1);
        spawn.transform.localRotation = Quaternion.Euler(0, 90, 0); // plecami do kominka
        setup.playerSpawn = spawn.transform;

        var exit = Trigger("ChimneyExit", mk, new Vector3(0.95f, 1f, 3.7f), new Vector3(0.5f, 2f, 1.6f), 3);
        exit.AddComponent<ChimneyExit>();

        // choinka stoi w rogu salonu (środek ≈ 0,98; 1,0)
        var gift = Trigger("GiftDropZone", mk, new Vector3(1.4f, 0.75f, 1.4f), new Vector3(2.2f, 1.5f, 2.2f), 4);
        var zone = gift.AddComponent<GiftDropZone>();
        var points = new Transform[10];
        for (int k = 0; k < points.Length; k++)
        {
            float a = (5f + k * 80f / (points.Length - 1)) * Mathf.Deg2Rad;
            float r = k % 2 == 0 ? 0.85f : 1.15f;
            var pt = new GameObject("Drop_" + k).transform;
            pt.SetParent(mk, false);
            pt.localPosition = new Vector3(Mathf.Max(0.45f, 0.98f + Mathf.Cos(a) * r), 0f,
                Mathf.Max(0.45f, 1f + Mathf.Sin(a) * r));
            points[k] = pt;
        }
        zone.dropPoints = points;
        setup.giftZone = zone;
    }

    static void ModelHazards(Transform house, Variant V, Dictionary<string, GameObject> props, GameObject camPrefab)
    {
        var hz = Group("Hazards", house);

        foreach (int i in V.cams)
        {
            var (pos, look) = ModelCamSpots[i];
            Vector3 d = look - pos;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float flat = new Vector2(d.x, d.z).magnitude;
            var cam = Place(camPrefab, hz, pos, yaw);
            cam.name = "SecurityCamera_" + i;
            cam.GetComponent<SecurityCamera>().pitch = Mathf.Clamp(Mathf.Atan2(-d.y, flat) * Mathf.Rad2Deg, 15f, 50f);
        }

        foreach (int i in V.lasers)
        {
            var (a, b, blink) = ModelLaserSpots[i];
            BuildLaser("Laser_" + i, hz, a, b, blink);
        }

        // skrzypiące deski (maty na podłodze) usunięte – były niezrozumiałe dla graczy

        foreach (int i in V.vases)
            Place(props["Vase"], hz, ModelVaseSpots[i], i * 37f).name = "Vase_" + i;

        foreach (int i in V.toys)
            Place(props["SqueakyToy"], hz, ModelToySpots[i], i * 70f).name = "SqueakyToy_" + i;
    }

    static void ModelResidents(Transform house, Variant V, Dictionary<string, GameObject> chars,
        Dictionary<string, GameObject> props)
    {
        var g = Group("Residents", house);
        // łóżko rodziców: wezgłowie od zachodu (x ≈ 1)
        AddResident(g, chars["Parent"], new Vector3(2.05f, U + 0.6f, 3.1f), -90, new Vector3(3.7f, U, 3.1f));
        // łóżko dziecka: wezgłowie od frontu (z ≈ 0,5)
        if (V.kid)
            AddResident(g, chars["Kid"], new Vector3(6.15f, U + 0.6f, 1.45f), 180, new Vector3(7.4f, U, 2.0f));
        if (V.dog)
        {
            Place(props["DogBed"], g, new Vector3(4.6f, 0, 5.4f), 0);
            AddResident(g, chars["Dog"], new Vector3(4.6f, 0.1f, 5.4f), 90, new Vector3(4.6f, 0, 5.4f));
        }
    }

    static void ModelLights(Transform house)
    {
        var l = Group("Lights", house);
        var warm = new Color(1f, 0.82f, 0.6f);
        var night = new Color(0.65f, 0.72f, 1f);
        var cool = new Color(0.8f, 0.9f, 1f);
        PointLight("Living", l, new Vector3(2.8f, 2.5f, 3.0f), warm, 2.0f, 9f, true);
        PointLight("Fire", l, new Vector3(1.0f, 0.5f, 3.7f), new Color(1f, 0.5f, 0.2f), 3f, 6f);
        PointLight("Tree", l, new Vector3(1.5f, 1.5f, 1.5f), new Color(1f, 0.75f, 0.4f), 2f, 4.5f);
        PointLight("Kitchen", l, new Vector3(2.5f, 2.5f, 8f), warm, 1.4f, 8f);
        PointLight("Dining", l, new Vector3(7.7f, 2.5f, 2.2f), warm, 1.1f, 7f);
        PointLight("Office", l, new Vector3(8.3f, 2.5f, 5.2f), warm, 0.8f, 6f);
        PointLight("Hall", l, new Vector3(6.3f, 2.5f, 6.5f), warm, 0.8f, 6f);
        PointLight("Bath", l, new Vector3(8.5f, 2.5f, 8f), cool, 0.6f, 6f);
        PointLight("Landing", l, new Vector3(6.2f, U + 2.2f, 9f), warm, 0.9f, 6f);
        PointLight("HallUpper", l, new Vector3(8.3f, U + 2.2f, 5.5f), warm, 1.0f, 6f);
        PointLight("Master", l, new Vector3(3f, U + 2.2f, 4.5f), night, 0.8f, 9f);
        PointLight("MasterLamp", l, new Vector3(1.2f, U + 1.0f, 4.4f), warm, 0.7f, 4f);
        PointLight("Kids", l, new Vector3(7.5f, U + 2.2f, 2f), new Color(0.8f, 0.65f, 1f), 0.9f, 7f);
        PointLight("BathUpper", l, new Vector3(8.3f, U + 2.2f, 8.3f), cool, 0.6f, 6f);
        PointLight("Basement", l, new Vector3(7.7f, Basement + 2.0f, 2.8f), cool, 0.8f, 7f);
        PointLight("BasementBack", l, new Vector3(7.7f, Basement + 2.0f, 7.5f), warm, 0.8f, 7f);
    }
}
