// Nowy, większy dom generowany w całości z kodu (bez modelu z Blendera), z tymi samymi teksturami (ambientCG)
// i meblami/ozdobami Kenney. Choinka stoi w losowym pokoju (RandomTree) – gracz musi jej szukać.
// Menu: Tools > Santa Heist > Build Game (New House)
// Wynik: Houses/NewHouse_01..03 i scena Scenes/Game_NewHouse.unity. Pozostałe wersje zostają.
//
// Układ (metry, x = wschód 0–18, z = w głąb 0–12, front z drzwiami przy z = 0):
//
//   PARTER (y=0)
//   z 12 ┌──────────┬─────────┬──────────┬───────────────────────┐
//        │ Jadalnia │Biblio-  │ Korytarz │ Kuchnia               │
//        │          │teka     │ +schody  ├───────────────┬───────┤ z 7
//   z6,5 ├──────────┴─────────┤ (x 7,6–  │ Pralnia       │  WC   │
//        │ Salon z kominkiem  │  8,8)    ├───────────────┴───────┤ z 4,5
//        │ (start gracza)     │ wejście  │ Pokój gier            │
//   z 0  └────────────────────┴──────────┴───────────────────────┘
//        x 0        x 4       x 7,5     x 10,5        x 15,5    x 18
//
//   PIĘTRO (y=3)
//   z 12 ┌─────────┬──────────┬──────────┬──────────────┬────────┐
//        │ Łazienka│ Pokój    │ Korytarz │ Pokój gościnny│Łazienka│
//        │ rodziców│nastolatka│ (otwór   │              │        │
//        │         ├──────────┤  schodów │              │        │ z 7
//        │         │Garderoba │  z 5–9)  ├──────────────┴────────┤ korytarzyk
//   z6,5 ├─────────┴──────────┤          │                       │ z 5,5
//        │ Sypialnia rodziców │          │ Pokój dziecka         │
//   z 0  └────────────────────┴──────────┴───────────────────────┘

using System.Collections.Generic;
using SantaHeist;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class HouseBlockoutBuilder
{
    const string NHDir = Root + "/Art/NewHouse";
    const string NHMatDir = NHDir + "/Materials";
    const string NHGenDir = NHDir + "/Generated";
    const string NHGenPath = NHGenDir + "/NewHouseGenerated.asset";
    const string NHScenePath = SceneDir + "/Game_NewHouse.unity";

    const float NW = 18f, ND = 12f;   // wymiary domu
    const float NCeil = 2.8f;         // wysokość pokoju (spód stropu)
    const float NTop = 6f;            // wierzch ścian zewnętrznych (pod dachem)
    const float NRidge = 8.6f;        // kalenica
    const float NIn = 0.075f;         // pół grubości ściany działowej
    const float NOut = 0.1f;          // pół grubości ściany zewnętrznej (bez okładziny)

    // schody: x 7,6–8,8, od z 5 do z 9,05 (15 stopni × 0,2 m, głębokość 0,27 m)
    const float StX0 = 7.6f, StX1 = 8.8f, StZ0 = 5f, StDepth = 0.27f;
    const int StSteps = 15;
    static float StZ1 => StZ0 + StDepth * StSteps;

    const float FireZ = 3.2f; // kominek na zachodniej ścianie salonu

    static Dictionary<string, Material> nhMats;
    static Bounds nhMasterBed, nhKidBed;

    // =====================================================================
    // MENU
    // =====================================================================
    [MenuItem("Tools/Santa Heist/Build Game (New House)")]
    public static void BuildGameNewHouse()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        foreach (var d in new[] { MatDir, PropDir, ItemDir, DecorDir, PrefabDir, HouseDir, SceneDir, NHMatDir }) EnsureFolder(d);
        ResetGenerated(NHGenDir, NHGenPath);
        modelMetersPerUv = 1f; // nasze siatki mają UV w metrach, tiling materiałów = 1 / rozmiar kafla
        nhMats = new Dictionary<string, Material>();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        CreateMaterials();
        var props = CreateProps();
        var items = CreateStealables();
        decor = CreateDecor();
        var player = CreatePlayerPrefab();
        var chars = CreateCharacterPrefabs();
        var camPrefab = CreateSecurityCameraPrefab();

        var houses = new GameObject[Variants.Length];
        for (int v = 0; v < Variants.Length; v++)
        {
            var h = BuildNewHouse(v, props, items, chars, camPrefab);
            houses[v] = PrefabUtility.SaveAsPrefabAsset(h, $"{HouseDir}/NewHouse_0{v + 1}.prefab");
            Object.DestroyImmediate(h);
        }

        BuildGameScene(houses, player, new Vector3(1.5f, 0f, FireZ), -0.25f);
        NHOutdoor(GameObject.Find("Environment").transform);
        EditorSceneManager.SaveScene(scene, NHScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[SantaHeist] Gotowe: " + NHScenePath + " + Houses/NewHouse_01..03. Wciśnij Play.");
    }

    static GameObject BuildNewHouse(int v, Dictionary<string, GameObject> props, Dictionary<string, GameObject> items,
        Dictionary<string, GameObject> chars, GameObject camPrefab)
    {
        var V = Variants[v];
        var house = new GameObject($"NewHouse_0{v + 1}").transform;

        var setup = house.gameObject.AddComponent<HouseSetup>();
        setup.houseName = V.name;
        setup.difficulty = v;
        setup.shoppingList = new List<string>(V.list);
        setup.hearingMultiplier = V.hearing;
        float area = NW * ND * Floors;
        // +15 s na szukanie choinki
        float seconds = (25f + 0.08f * area + 8f * V.list.Length + 10f * Floors + 15f) * V.timeMult;
        setup.timeLimit = Mathf.Round(seconds / 5f) * 5f;

        NHStructure(house);
        var slots = NHFurnish(house, props);
        NHChristmas(house);
        NHTrees(house, setup);
        NHItems(house, items, v, slots);
        NHMarkers(house, setup);
        NHHazards(house, V, props, camPrefab);
        NHResidents(house, V, chars, props);
        NHLights(house);
        return house.gameObject;
    }

    // =====================================================================
    // MATERIAŁY (te same tekstury co domek z Blendera, ale tiling liczony w metrach)
    // =====================================================================
    static Material NHMat(string baseName)
    {
        if (nhMats.TryGetValue(baseName, out var cached)) return cached;
        string path = $"{NHMatDir}/NH_{baseName}.mat";
        string tex = null;
        float size = 2f;
        var tint = Color.white;
        foreach (var e in ModelTextures)
            if (e.mat == baseName)
            {
                tex = e.tex;
                size = e.size;
                tint = e.tint;
                break;
            }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "NH_" + baseName };
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", LoadModelTexture($"{ModelTexDir}/{tex}_1K-JPG_Color.jpg", false));
                var normal = LoadModelTexture($"{ModelTexDir}/{tex}_1K-JPG_NormalGL.jpg", true);
                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTextureScale("_BaseMap", Vector2.one / size);
        EditorUtility.SetDirty(mat);
        nhMats[baseName] = mat;
        return mat;
    }

    // =====================================================================
    // ŚCIANY Z OTWORAMI
    // =====================================================================
    enum NHoleKind { Window, Door, Open, FrontDoor }

    struct NHole
    {
        public float a, b, y0, y1; // a–b wzdłuż ściany, y0–y1 bezwzględnie
        public NHoleKind kind;

        public NHole(float a, float b, float y0, float y1, NHoleKind kind)
        {
            this.a = a;
            this.b = b;
            this.y0 = y0;
            this.y1 = y1;
            this.kind = kind;
        }
    }

    static NHole NDoor(float a, float baseY, float w = 0.95f) => new NHole(a, a + w, baseY, baseY + 2.1f, NHoleKind.Door);
    static NHole NOpen(float a, float b, float baseY) => new NHole(a, b, baseY, baseY + 2.4f, NHoleKind.Open);
    static NHole NWin(float a, float b, float baseY) => new NHole(a, b, baseY + 0.9f, baseY + 2.1f, NHoleKind.Window);
    static NHole NHigh(float a, float b, float baseY) => new NHole(a, b, baseY + 1.4f, baseY + 2.1f, NHoleKind.Window);

    /// Jedna warstwa ściany (prostopadłościany wokół otworów). c0–c1: zakres w poprzek ściany.
    static void NLayer(string name, Transform parent, bool alongX, float c0, float c1, float from, float to,
        float y0, float y1, Material mat, NHole[] holes)
    {
        var list = new List<NHole>(holes);
        list.Sort((h1, h2) => h1.a.CompareTo(h2.a));
        int n = 0;

        void Piece(float s, float e, float b, float t)
        {
            if (e - s < 0.001f || t - b < 0.001f) return;
            var min = alongX ? new Vector3(s, b, c0) : new Vector3(c0, b, s);
            var max = alongX ? new Vector3(e, t, c1) : new Vector3(c1, t, e);
            WorldBox($"{name}_{n++}", parent, min, max, mat);
        }

        float cur = from;
        foreach (var h in list)
        {
            float a = Mathf.Clamp(h.a, from, to), b = Mathf.Clamp(h.b, from, to);
            Piece(cur, a, y0, y1);
            Piece(a, b, y0, Mathf.Clamp(h.y0, y0, y1));
            Piece(a, b, Mathf.Clamp(h.y1, y0, y1), y1);
            cur = b;
        }
        Piece(cur, to, y0, y1);
    }

    /// Ściana działowa (tynk z obu stron), wysokość jednej kondygnacji.
    static void NIWall(string name, Transform parent, bool alongX, float line, float from, float to, float baseY,
        params NHole[] holes)
    {
        var g = Group("Wall_" + name, parent);
        NLayer(name, g, alongX, line - NIn, line + NIn, from, to, baseY, baseY + NCeil, NHMat("Tynk_Wewnetrzny"), holes);
    }

    /// Ściana zewnętrzna na dwie kondygnacje: rdzeń z tynkiem + deski elewacji od zewnątrz, okna z szybą i ramą.
    static void NEWall(string name, Transform parent, bool alongX, float line, int outward, float from, float to,
        float cladFrom, float cladTo, params NHole[] holes)
    {
        var g = Group("Wall_" + name, parent);
        NLayer(name + "_Core", g, alongX, line - NOut, line + NOut, from, to, -0.1f, NTop, NHMat("Tynk_Wewnetrzny"), holes);
        float o0 = line + outward * NOut, o1 = line + outward * (NOut + 0.05f);
        NLayer(name + "_Siding", g, alongX, Mathf.Min(o0, o1), Mathf.Max(o0, o1), cladFrom, cladTo, -0.1f, NTop,
            NHMat("Siding_Elewacja"), holes);

        var glass = GlassMaterial("Szklo_Okienne", new Color(0.75f, 0.85f, 1f, 0.15f));
        var frame = DecorMaterial("NH_Frame", new Color(0.93f, 0.92f, 0.88f), 0f, 0.3f);
        var door = NHMat("Drewno_Ciemne");
        int k = 0;
        foreach (var h in holes)
        {
            k++;
            Vector3 P(float along, float y, float across) =>
                alongX ? new Vector3(along, y, across) : new Vector3(across, y, along);
            GameObject B(string n, float a0, float a1, float y0, float y1, float c0, float c1, Material m, bool col)
            {
                var go = WorldBox($"{name}_{n}{k}", g, Vector3.Min(P(a0, y0, c0), P(a1, y1, c1)),
                    Vector3.Max(P(a0, y0, c0), P(a1, y1, c1)), m);
                if (!col) Object.DestroyImmediate(go.GetComponent<Collider>());
                return go;
            }

            float cIn = line - NOut, cOut = line + NOut;
            if (h.kind == NHoleKind.Window)
            {
                var pane = B("Glass", h.a, h.b, h.y0, h.y1, line - 0.01f, line + 0.01f, glass, true);
                pane.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                const float f = 0.06f;
                B("FrameL", h.a, h.a + f, h.y0, h.y1, cIn, cOut, frame, false);
                B("FrameR", h.b - f, h.b, h.y0, h.y1, cIn, cOut, frame, false);
                B("FrameT", h.a, h.b, h.y1 - f, h.y1, cIn, cOut, frame, false);
                B("FrameB", h.a, h.b, h.y0, h.y0 + f, cIn, cOut, frame, false);
                float mid = (h.a + h.b) / 2f;
                B("Mullion", mid - 0.025f, mid + 0.025f, h.y0, h.y1, line - 0.03f, line + 0.03f, frame, false);
                float s0 = line + outward * NOut, s1 = line + outward * (NOut + 0.14f);
                B("Sill", h.a - 0.06f, h.b + 0.06f, h.y0 - 0.05f, h.y0, Mathf.Min(s0, s1), Mathf.Max(s0, s1), frame, false);
            }
            else if (h.kind == NHoleKind.FrontDoor)
            {
                B("DoorLeaf", h.a, h.b, h.y0, h.y1, line - 0.03f, line + 0.03f, door, true);
                B("DoorFrameL", h.a - 0.06f, h.a, h.y0, h.y1 + 0.06f, cIn - 0.01f, cOut + 0.01f, frame, false);
                B("DoorFrameR", h.b, h.b + 0.06f, h.y0, h.y1 + 0.06f, cIn - 0.01f, cOut + 0.01f, frame, false);
                B("DoorFrameT", h.a, h.b, h.y1, h.y1 + 0.06f, cIn - 0.01f, cOut + 0.01f, frame, false);
                var knob = Sph("DoorKnob", g, P(h.b - 0.12f, 1.0f, line + outward * 0.06f), 0.07f, mGold);
                knob.name = name + "_Knob";
                Sph("DoorKnobIn", g, P(h.b - 0.12f, 1.0f, line - outward * 0.06f), 0.07f, mGold);
            }
        }
    }

    // =====================================================================
    // KONSTRUKCJA
    // =====================================================================
    static void NHFloor(string name, Transform parent, float x0, float x1, float z0, float z1, float yTop, float thick,
        Material mat) =>
        WorldBox(name, parent, new Vector3(x0, yTop - thick, z0), new Vector3(x1, yTop, z1), mat);

    static void NHStructure(Transform house)
    {
        var s = Group("Structure", house);
        var plaster = NHMat("Tynk_Wewnetrzny");
        var wood = NHMat("Drewno_Podloga");
        var carpet = NHMat("Dywan");
        var stone = NHMat("Kamien");
        var concrete = NHMat("Beton_Posadzka");
        var brick = NHMat("Cegla_Komin");

        // --- fundament i podłogi parteru (pokoje stykają się na osiach ścian – bez nakładania) ---
        WorldBox("Foundation", s, new Vector3(-0.2f, -0.5f, -0.2f), new Vector3(NW + 0.2f, -0.1f, ND + 0.2f),
            NHMat("Tynk_Fundament"));
        var fg = Group("Floors_Ground", s);
        NHFloor("Living", fg, 0, 7.5f, 0, 6.5f, 0, 0.1f, wood);
        NHFloor("Dining", fg, 0, 4, 6.5f, ND, 0, 0.1f, wood);
        NHFloor("Library", fg, 4, 7.5f, 6.5f, ND, 0, 0.1f, wood);
        NHFloor("Hall", fg, 7.5f, 10.5f, 0, ND, 0, 0.1f, stone);
        NHFloor("GameRoom", fg, 10.5f, NW, 0, 4.5f, 0, 0.1f, carpet);
        NHFloor("Laundry", fg, 10.5f, 15.5f, 4.5f, 7, 0, 0.1f, concrete);
        NHFloor("WC", fg, 15.5f, NW, 4.5f, 7, 0, 0.1f, stone);
        NHFloor("Kitchen", fg, 10.5f, NW, 7, ND, 0, 0.1f, stone);

        // --- strop parteru (tynk od spodu) i podłogi piętra; otwór nad schodami x 7,5–8,8, z 5–9,05 ---
        var fu = Group("Floors_Upper", s);
        float hz0 = StZ0, hz1 = StZ1, hx1 = StX1;
        var ceilRects = new[]
        {
            new Vector4(0, 7.5f, 0, ND), new Vector4(10.5f, NW, 0, ND), new Vector4(7.5f, 10.5f, 0, hz0),
            new Vector4(hx1, 10.5f, hz0, hz1), new Vector4(7.5f, 10.5f, hz1, ND),
        };
        for (int i = 0; i < ceilRects.Length; i++)
        {
            var r = ceilRects[i];
            NHFloor("GroundCeiling_" + i, fu, r.x, r.y, r.z, r.w, NCeil + 0.05f, 0.05f, plaster);
        }
        float uf = U;
        NHFloor("Master", fu, 0, 7.5f, 0, 6.5f, uf, 0.15f, carpet);
        NHFloor("MasterBath", fu, 0, 3.5f, 6.5f, ND, uf, 0.15f, stone);
        NHFloor("WalkIn", fu, 3.5f, 7.5f, 6.5f, 8.5f, uf, 0.15f, wood);
        NHFloor("Teen", fu, 3.5f, 7.5f, 8.5f, ND, uf, 0.15f, wood);
        NHFloor("HallUpper_S", fu, 7.5f, 10.5f, 0, hz0, uf, 0.15f, wood);
        NHFloor("HallUpper_Side", fu, hx1, 10.5f, hz0, hz1, uf, 0.15f, wood);
        NHFloor("HallUpper_N", fu, 7.5f, 10.5f, hz1, ND, uf, 0.15f, wood);
        NHFloor("KidsRoom", fu, 10.5f, NW, 0, 5.5f, uf, 0.15f, carpet);
        NHFloor("HallEast", fu, 10.5f, NW, 5.5f, 7, uf, 0.15f, wood);
        NHFloor("GuestRoom", fu, 10.5f, 14.5f, 7, ND, uf, 0.15f, wood);
        NHFloor("Bathroom", fu, 14.5f, NW, 7, ND, uf, 0.15f, stone);
        NHFloor("UpperCeiling", fu, 0, NW, 0, ND, NTop, 0.2f, plaster);

        // --- ściany zewnętrzne (okna parteru y 0,9–2,1, piętra 3,9–5,1) ---
        var we = Group("Walls_Exterior", s);
        float g0 = 0f;
        NEWall("South", we, true, 0f, -1, -NOut, NW + NOut, -NOut - 0.05f, NW + NOut + 0.05f,
            NWin(1.2f, 2.7f, g0), NWin(3.8f, 5.3f, g0), new NHole(8.5f, 9.5f, 0f, 2.15f, NHoleKind.FrontDoor),
            NWin(12f, 13.5f, g0), NWin(15f, 16.5f, g0),
            NWin(0.8f, 2.2f, U), NWin(5.6f, 7.0f, U), NWin(8.5f, 9.5f, U), NWin(12f, 13.5f, U), NWin(15f, 16.5f, U));
        NEWall("North", we, true, ND, 1, -NOut, NW + NOut, -NOut - 0.05f, NW + NOut + 0.05f,
            NWin(1f, 3f, g0), NWin(4.4f, 5.7f, g0), NWin(12f, 14f, g0), NWin(15.5f, 17f, g0),
            NHigh(1f, 2.5f, U), NWin(5f, 6.5f, U), NWin(8.5f, 9.5f, U), NWin(12f, 13.5f, U), NHigh(15.5f, 17f, U));
        NEWall("West", we, false, 0f, -1, NOut, ND - NOut, -NOut, ND + NOut,
            NWin(5.2f, 6.2f, g0), NWin(8.5f, 10.5f, g0),
            NWin(0.9f, 2.0f, U), NHigh(8.5f, 10f, U));
        NEWall("East", we, false, NW, 1, NOut, ND - NOut, -NOut, ND + NOut,
            NWin(1.5f, 3f, g0), NHigh(5.2f, 6.2f, g0), NWin(8.5f, 10.5f, g0),
            NWin(3f, 4.5f, U), NWin(5.8f, 6.7f, U), NHigh(9f, 10.5f, U));

        // --- ściany działowe parteru ---
        var wg = Group("Walls_Ground", s);
        float a0 = NOut, aN = ND - NOut, aE = NW - NOut;
        NIWall("G_HallWest", wg, false, 7.5f, a0, aN, 0, NOpen(1f, 4.5f, 0), NDoor(10f, 0));
        NIWall("G_HallEast", wg, false, 10.5f, a0, aN, 0, NDoor(1.5f, 0), NDoor(5.25f, 0), NOpen(8f, 11f, 0));
        NIWall("G_Living_Dining", wg, true, 6.5f, a0, 7.5f, 0, NOpen(1.5f, 3f, 0));
        NIWall("G_Dining_Library", wg, false, 4f, 6.5f, aN, 0, NDoor(8.5f, 0));
        NIWall("G_Game_Laundry", wg, true, 4.5f, 10.5f, aE, 0);
        NIWall("G_Laundry_Kitchen", wg, true, 7f, 10.5f, aE, 0, NDoor(16.2f, 0));
        NIWall("G_Laundry_WC", wg, false, 15.5f, 4.5f, 7f, 0);

        // --- ściany działowe piętra ---
        var wu = Group("Walls_Upper", s);
        NIWall("U_HallWest", wu, false, 7.5f, a0, aN, U, NDoor(2f, U), NDoor(10f, U));
        NIWall("U_HallEast_S", wu, false, 10.5f, a0, 5.5f, U);
        NIWall("U_HallEast_N", wu, false, 10.5f, 7f, aN, U);
        NIWall("U_Kids_HallEast", wu, true, 5.5f, 10.5f, aE, U, NDoor(13.5f, U));
        NIWall("U_HallEast_Rooms", wu, true, 7f, 10.5f, aE, U, NDoor(11.5f, U), NDoor(15.5f, U));
        NIWall("U_Guest_Bath", wu, false, 14.5f, 7f, aN, U);
        NIWall("U_Master_Back", wu, true, 6.5f, a0, 7.5f, U, NDoor(1.5f, U, 0.9f), NDoor(5.5f, U, 0.9f));
        NIWall("U_MasterBath_East", wu, false, 3.5f, 6.5f, aN, U);
        NIWall("U_WalkIn_Teen", wu, true, 8.5f, 3.5f, 7.5f, U);

        // --- schody (pełne stopnie – pod schodami nie ma dziury) + poręcze ---
        var st = Group("Stairs", s);
        var stairWood = NHMat("Drewno_Schody");
        var railWood = NHMat("Drewno_Ciemne");
        for (int i = 0; i < StSteps; i++)
        {
            float z0 = StZ0 + StDepth * i;
            WorldBox("Step_" + i, st, new Vector3(StX0, 0, z0), new Vector3(StX1, 0.2f * (i + 1), z0 + StDepth), stairWood);
        }
        float rise = U, run = StZ1 - StZ0;
        float ang = Mathf.Atan2(rise, run) * Mathf.Rad2Deg, len = Mathf.Sqrt(rise * rise + run * run);
        float RailY(float z) => 0.95f + (z - StZ0) * rise / run;
        NHRotBox("Handrail", st, new Vector3(StX1 - 0.04f, RailY((StZ0 + StZ1) / 2f), (StZ0 + StZ1) / 2f),
            new Vector3(0.06f, 0.06f, len), Quaternion.Euler(-ang, 0, 0), railWood, false);
        foreach (int i in new[] { 0, 5, 10, 14 })
        {
            float zc = StZ0 + StDepth * (i + 0.5f), y0 = 0.2f * (i + 1);
            var post = WorldBox("RailPost_" + i, st, new Vector3(StX1 - 0.07f, y0, zc - 0.03f),
                new Vector3(StX1 - 0.01f, RailY(zc), zc + 0.03f), railWood);
            Object.DestroyImmediate(post.GetComponent<Collider>());
        }
        // barierka wokół otworu na piętrze
        WorldBox("Railing_Side", st, new Vector3(StX1, U, StZ0), new Vector3(StX1 + 0.06f, U + 1.0f, StZ1), railWood);
        WorldBox("Railing_Front", st, new Vector3(7.5f + NIn, U, StZ0 - 0.06f), new Vector3(StX1 + 0.06f, U + 1.0f, StZ0),
            railWood);

        // --- kominek (otwór 1,4 × 2,0 m – da się w nim stanąć) i komin przez całe piętro i dach ---
        var fp = Group("Fireplace", s);
        float c = FireZ, wx = NOut;
        WorldBox("Back", fp, new Vector3(wx, 0, c - 0.7f), new Vector3(0.3f, 2.0f, c + 0.7f), brick);
        WorldBox("SideL", fp, new Vector3(wx, 0, c - 1.1f), new Vector3(0.95f, 2.3f, c - 0.7f), brick);
        WorldBox("SideR", fp, new Vector3(wx, 0, c + 0.7f), new Vector3(0.95f, 2.3f, c + 1.1f), brick);
        WorldBox("Lintel", fp, new Vector3(wx, 2.0f, c - 0.7f), new Vector3(0.95f, 2.3f, c + 0.7f), brick);
        WorldBox("Mantle", fp, new Vector3(wx, 2.3f, c - 1.2f), new Vector3(1.1f, 2.38f, c + 1.2f), NHMat("Drewno"));
        WorldBox("Breast", fp, new Vector3(wx, 2.38f, c - 0.6f), new Vector3(0.8f, NCeil, c + 0.6f), brick);
        var hearth = WorldBox("Hearth", fp, new Vector3(0.95f, 0, c - 0.9f), new Vector3(1.5f, 0.02f, c + 0.9f), stone);
        Object.DestroyImmediate(hearth.GetComponent<Collider>());
        WorldBox("ChimneyUpper", fp, new Vector3(wx, U, c - 0.6f), new Vector3(0.8f, NTop - 0.2f, c + 0.6f), brick);
        WorldBox("ChimneyRoof", fp, new Vector3(wx, NTop - 0.2f, c - 0.6f), new Vector3(0.8f, NRidge, c + 0.6f), brick);
        WorldBox("ChimneyCap", fp, new Vector3(wx - 0.05f, NRidge, c - 0.65f), new Vector3(0.85f, NRidge + 0.1f, c + 0.65f),
            NHMat("Beton_Schody"));
        // polana i ogień – bez kolizji, żeby dało się wejść do kominka
        var logMat = NHMat("Drewno_Ciemne");
        foreach (var dz in new[] { -0.25f, 0.05f })
        {
            var log = WorldBox("Log", fp, new Vector3(0.4f, 0.02f, c + dz), new Vector3(0.75f, 0.14f, c + dz + 0.2f), logMat);
            Object.DestroyImmediate(log.GetComponent<Collider>());
        }
        var fire = WorldBox("Fire", fp, new Vector3(0.45f, 0.1f, c - 0.25f), new Vector3(0.7f, 0.45f, c + 0.25f),
            DecorMaterial("Decor_Fire", new Color(1f, 0.45f, 0.1f), 4f, 0.2f));
        Object.DestroyImmediate(fire.GetComponent<Collider>());
        fire.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        NHRoof(s);
    }

    static GameObject NHRotBox(string name, Transform parent, Vector3 center, Vector3 size, Quaternion rot, Material mat,
        bool collider)
    {
        var go = WorldBox(name, parent, center - size / 2f, center + size / 2f, mat);
        go.transform.localRotation = rot;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // dach dwuspadowy (kalenica wzdłuż x) + trójkątne szczyty
    static void NHRoof(Transform s)
    {
        var roof = Group("Roof", s);
        var tiles = NHMat("Gont_Dachowy");
        float zEave = -NOut - 0.05f;               // lico elewacji
        float k = (NRidge - NTop) / (ND / 2f - zEave);
        float zStart = -0.6f, yStart = NTop + (zStart - zEave) * k;
        float run = ND / 2f - zStart, rise = NRidge - yStart;
        float len = Mathf.Sqrt(run * run + rise * rise), ang = Mathf.Atan2(rise, run);
        const float th = 0.15f;
        var size = new Vector3(NW + 0.8f, th, len + 0.05f);
        var nS = new Vector3(0, Mathf.Cos(ang), -Mathf.Sin(ang));
        var nN = new Vector3(0, Mathf.Cos(ang), Mathf.Sin(ang));
        var cS = new Vector3(NW / 2f, (yStart + NRidge) / 2f, (zStart + ND / 2f) / 2f) + nS * th / 2f;
        var cN = new Vector3(NW / 2f, (yStart + NRidge) / 2f, ND - (zStart + ND / 2f) / 2f) + nN * th / 2f;
        float deg = ang * Mathf.Rad2Deg;
        NHRotBox("Roof_South", roof, cS, size, Quaternion.Euler(-deg, 0, 0), tiles, false);
        NHRotBox("Roof_North", roof, cN, size, Quaternion.Euler(deg, 0, 0), tiles, false);
        NHRotBox("Ridge", roof, new Vector3(NW / 2f, NRidge + 0.12f, ND / 2f), new Vector3(NW + 0.8f, 0.14f, 0.35f),
            Quaternion.identity, tiles, false);

        var siding = NHMat("Siding_Elewacja");
        NHGable("Gable_West", roof, -NOut - 0.05f, zEave, k, siding);
        NHGable("Gable_East", roof, NW + NOut + 0.05f, zEave, k, siding);
    }

    static void NHGable(string name, Transform parent, float x, float zEave, float k, Material mat)
    {
        float z0 = zEave, z1 = ND - zEave, zm = ND / 2f;
        float yTop = NTop + (zm - z0) * k;
        var a = new Vector3(x, NTop, z0);
        var b = new Vector3(x, NTop, z1);
        var c = new Vector3(x, yTop, zm);
        var verts = new[] { a, b, c, a, b, c };
        var uvs = new Vector2[6];
        for (int i = 0; i < 6; i++) uvs[i] = new Vector2(verts[i].z, verts[i].y);
        var mesh = new Mesh { name = name };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = new[] { 0, 1, 2, 3, 5, 4 };
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        AssetDatabase.AddObjectToAsset(mesh, genPath);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    // =====================================================================
    // MEBLE – zawsze pod ścianami, środek pokoi wolny (zwraca miejsca na łup)
    // =====================================================================

    /// Mebel Kenney dosunięty tyłem do ściany. wall = współrzędna lica ściany (x albo z, zależnie od kierunku).
    static GameObject KW(string kit, string name, Transform parent, Vector3 pos, float face, float size, float wall,
        bool byHeight = false, bool collider = true)
    {
        var go = K(kit, name, parent, pos, face, size, byHeight, collider);
        if (go == null) return null;
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        var shift = Vector3.zero;
        switch (Mathf.RoundToInt(Mathf.Repeat(face, 360f) / 90f) % 4)
        {
            case 0: shift.z = wall + 0.02f - b.min.z; break;  // przodem na +z, tyłem do ściany od południa
            case 1: shift.x = wall + 0.02f - b.min.x; break;
            case 2: shift.z = wall - 0.02f - b.max.z; break;
            case 3: shift.x = wall - 0.02f - b.max.x; break;
        }
        go.transform.localPosition += shift;
        return go;
    }

    static Bounds NHBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static List<(Vector3 pos, float rot)> NHFurnish(Transform house, Dictionary<string, GameObject> props)
    {
        var slots = new List<(Vector3, float)>();
        void Slot(GameObject go, Vector3 offset = default, float rot = 0f)
        {
            if (go != null) slots.Add((TopOf(go, offset), rot));
        }

        var f = Group("Furniture", house);
        const string F = "Furniture", H = "Holiday";
        float iS = 0.1f, iN = ND - 0.1f, iW = 0.1f, iE = NW - 0.1f; // lica ścian zewnętrznych

        // ---------------- PARTER ----------------
        var living = Group("Living", f);
        K(F, "rugRectangle", living, new Vector3(3.2f, 0, FireZ), 90, 2.8f, collider: false);
        K(F, "loungeSofa", living, new Vector3(4.4f, 0, FireZ), -90, 2.2f);
        Slot(K(F, "tableCoffee", living, new Vector3(2.9f, 0, FireZ), 90, 1.1f), default, 30);
        Slot(KW(F, "bookcaseClosedWide", living, new Vector3(6.5f, 0, 0.5f), 0, 1.6f, iS), default, 10);
        K(F, "loungeChair", living, new Vector3(1.5f, 0, 5.5f), 135, 0.9f);
        K(F, "lampRoundFloor", living, new Vector3(0.6f, 0, 6.0f), 0, 1.6f, byHeight: true, collider: false);
        Slot(K(F, "sideTable", living, new Vector3(0.6f, 0, 0.6f), 45, 0.5f), default, -20);

        var dining = Group("Dining", f);
        Slot(K(F, "tableCloth", dining, new Vector3(1.9f, 0, 9.3f), 90, 1.8f), new Vector3(0, 0, -0.4f), 0);
        foreach (var z in new[] { 8.85f, 9.75f })
        {
            K(F, "chairCushion", dining, new Vector3(1.2f, 0, z), 90, 0.9f, byHeight: true, collider: false);
            K(F, "chairCushion", dining, new Vector3(2.6f, 0, z), -90, 0.9f, byHeight: true, collider: false);
        }
        Slot(KW(F, "cabinetTelevisionDoors", dining, new Vector3(3.6f, 0, 7.4f), -90, 1.2f, 4f - NIn), default, 90);

        var library = Group("Library", f);
        var desk = KW(F, "desk", library, new Vector3(5.0f, 0, 11.5f), 180, 1.4f, iN);
        Slot(desk, new Vector3(0.3f, 0, 0), 180);
        if (desk != null) K(F, "computerScreen", library, TopOf(desk, new Vector3(-0.3f, 0, 0.1f)), 180, 0.5f, collider: false);
        K(F, "chairDesk", library, new Vector3(5.0f, 0, 10.85f), 0, 0.9f, byHeight: true, collider: false);
        KW(F, "bookcaseClosed", library, new Vector3(4.6f, 0, 7f), 0, 0.9f, 6.5f + NIn);
        Slot(KW(F, "bookcaseOpen", library, new Vector3(5.6f, 0, 7f), 0, 0.9f, 6.5f + NIn), default, 0);
        K(F, "loungeChairRelax", library, new Vector3(6.6f, 0, 9.0f), -120, 0.85f);
        K(F, "rugRound", library, new Vector3(5.6f, 0, 9.3f), 0, 1.8f, collider: false);

        var hall = Group("Hall", f);
        K(F, "rugDoormat", hall, new Vector3(9.0f, 0, 0.5f), 0, 1.0f, collider: false);
        K(F, "coatRackStanding", hall, new Vector3(10.1f, 0, 0.5f), 0, 1.7f, byHeight: true, collider: false);
        var hallTable = KW(F, "sideTableDrawers", hall, new Vector3(10.2f, 0, 3.6f), -90, 0.8f, 10.5f - NIn);
        if (hallTable != null)
        {
            K(F, "lampRoundTable", hall, TopOf(hallTable, new Vector3(0, 0, -0.2f)), -90, 0.4f, byHeight: true, collider: false);
            Slot(hallTable, new Vector3(0, 0, 0.15f), -90);
        }
        K(F, "pottedPlant", hall, new Vector3(10.05f, 0, 11.5f), 0, 1.1f, byHeight: true, collider: false);

        var game = Group("GameRoom", f);
        KW(F, "loungeSofa", game, new Vector3(14.25f, 0, 4f), 180, 2.3f, 4.5f - NIn);
        var tvCab = KW(F, "cabinetTelevision", game, new Vector3(14.25f, 0, 0.4f), 0, 1.4f, iS);
        if (tvCab != null)
        {
            K(F, "televisionModern", game, TopOf(tvCab, new Vector3(0, 0, -0.05f)), 0, 1.1f, collider: false);
            Slot(tvCab, new Vector3(0.5f, 0, 0.05f), 0);
        }
        Slot(K(F, "tableCoffeeGlass", game, new Vector3(14.25f, 0, 2.2f), 0, 1.1f), default, 45);
        K(F, "rugRounded", game, new Vector3(14.25f, 0, 2.2f), 0, 2.6f, collider: false);
        K(F, "loungeDesignChair", game, new Vector3(11.6f, 0, 3.5f), 135, 0.8f);
        K(F, "speaker", game, new Vector3(12.6f, 0, 0.35f), 0, 0.7f, byHeight: true, collider: false);

        var laundry = Group("Laundry", f);
        KW(F, "washer", laundry, new Vector3(13.4f, 0, 6.6f), 180, 0.65f, 7f - NIn);
        Slot(KW(F, "dryer", laundry, new Vector3(14.1f, 0, 6.6f), 180, 0.65f, 7f - NIn), default, 180);
        Slot(KW(F, "bookcaseOpenLow", laundry, new Vector3(11.8f, 0, 6.6f), 180, 1.0f, 7f - NIn), default, 180);
        Hideable(Place(props["Closet"], laundry, new Vector3(15.5f - NIn - 0.37f, 0, 5.75f), -90), 0.9f);

        var wc = Group("WC", f);
        KW(F, "toilet", wc, new Vector3(17.6f, 0, 5.3f), -90, 0.7f, iE);
        Slot(KW(F, "bathroomSink", wc, new Vector3(16.3f, 0, 4.8f), 0, 0.6f, 4.5f + NIn), default, 0);

        var kitchen = Group("Kitchen", f);
        var row = new (string m, float x)[]
        {
            ("kitchenCabinet", 11.6f), ("kitchenCabinetDrawer", 12.6f), ("kitchenSink", 13.6f),
            ("kitchenStove", 14.6f), ("kitchenCabinet", 15.6f), ("kitchenCabinetDrawer", 16.55f),
        };
        var cabs = new List<GameObject>();
        foreach (var (m, x) in row) cabs.Add(KW(F, m, kitchen, new Vector3(x, 0, 11.5f), 180, 0.95f, iN));
        KW(F, "hoodModern", kitchen, new Vector3(14.6f, 1.6f, 11.6f), 180, 0.9f, iN, collider: false);
        KW(F, "kitchenFridgeLarge", kitchen, new Vector3(17.45f, 0, 11.5f), 180, 0.85f, iN);
        Slot(cabs[0], default, 180);
        Slot(cabs[4], default, 180);
        if (cabs[1] != null)
        {
            K(H, "gingerbread-man", kitchen, TopOf(cabs[1], new Vector3(-0.15f, 0, 0)), 180, 0.22f, byHeight: true, collider: false);
            K(H, "gingerbread-woman", kitchen, TopOf(cabs[1], new Vector3(0.15f, 0, 0)), 180, 0.22f, byHeight: true, collider: false);
        }
        Slot(K(F, "kitchenBar", kitchen, new Vector3(14.0f, 0, 9.2f), 0, 2.0f), new Vector3(0.4f, 0, 0), 0);
        K(F, "stoolBar", kitchen, new Vector3(13.4f, 0, 8.45f), 0, 0.75f, byHeight: true, collider: false);
        K(F, "stoolBar", kitchen, new Vector3(14.6f, 0, 8.45f), 0, 0.75f, byHeight: true, collider: false);
        Slot(K(F, "tableRound", kitchen, new Vector3(16.9f, 0, 9.2f), 0, 0.9f), default, 60);
        K(F, "chair", kitchen, new Vector3(16.1f, 0, 9.2f), 90, 0.9f, byHeight: true, collider: false);
        K(F, "chair", kitchen, new Vector3(16.9f, 0, 10.0f), 180, 0.9f, byHeight: true, collider: false);

        // ---------------- PIĘTRO ----------------
        var master = Group("Master", f);
        var bed = KW(F, "bedDouble", master, new Vector3(4.0f, U, 1.2f), 0, 2.2f, iS);
        if (bed != null) nhMasterBed = NHBounds(bed);
        Slot(KW(F, "cabinetBedDrawerTable", master, new Vector3(2.55f, U, 0.4f), 0, 0.5f, iS), default, 15);
        var ns = KW(F, "cabinetBedDrawerTable", master, new Vector3(5.45f, U, 0.4f), 0, 0.5f, iS);
        if (ns != null) K(F, "lampSquareTable", master, TopOf(ns), 0, 0.4f, byHeight: true, collider: false);
        Slot(KW(F, "cabinetBedDrawer", master, new Vector3(0.5f, U, 5.3f), 90, 1.2f, iW), default, 90);
        K(F, "loungeChair", master, new Vector3(1.3f, U, 1.4f), 45, 0.85f);
        K(F, "rugRectangle", master, new Vector3(4.0f, U, 3.1f), 0, 2.4f, collider: false);

        var mbath = Group("MasterBath", f);
        KW(F, "bathtub", mbath, new Vector3(0.5f, U, 10.6f), 90, 1.7f, iW);
        KW(F, "toilet", mbath, new Vector3(2.8f, U, 11.6f), 180, 0.7f, iN);
        Slot(KW(F, "bathroomSinkSquare", mbath, new Vector3(3.1f, U, 8.2f), -90, 0.6f, 3.5f - NIn), default, -90);
        KW(F, "bathroomMirror", mbath, new Vector3(3.3f, U + 1.3f, 8.2f), -90, 0.6f, 3.5f - NIn, collider: false);
        K(F, "showerRound", mbath, new Vector3(0.65f, U, 7.15f), 45, 1.0f, collider: false);

        var walkin = Group("WalkIn", f);
        KW(F, "bookcaseClosedDoors", walkin, new Vector3(6.8f, U, 8f), 180, 1.0f, 8.5f - NIn);
        K(F, "coatRack", walkin, new Vector3(3.95f, U, 6.95f), 45, 1.6f, byHeight: true, collider: false);
        slots.Add((new Vector3(4.6f, U, 7.1f), 30)); // podłoga garderoby

        var teen = Group("Teen", f);
        KW(F, "bedSingle", teen, new Vector3(4.6f, U, 10.9f), 90, 2.0f, 3.5f + NIn);
        var tdesk = KW(F, "desk", teen, new Vector3(5.7f, U, 8.9f), 0, 1.2f, 8.5f + NIn);
        Slot(tdesk, new Vector3(0.25f, 0, 0), 0);
        if (tdesk != null) K(F, "speakerSmall", teen, TopOf(tdesk, new Vector3(-0.4f, 0, 0)), 0, 0.25f, byHeight: true, collider: false);
        K(F, "chairDesk", teen, new Vector3(5.7f, U, 9.55f), 180, 0.9f, byHeight: true, collider: false);
        Slot(KW(F, "bookcaseOpenLow", teen, new Vector3(7.2f, U, 9.2f), -90, 1.0f, 7.5f - NIn), default, -90);
        K(F, "rugSquare", teen, new Vector3(5.9f, U, 10.4f), 0, 1.6f, collider: false);

        var hallU = Group("HallUpper", f);
        var hut = KW(F, "sideTableDrawers", hallU, new Vector3(10.2f, U, 3.0f), -90, 0.8f, 10.5f - NIn);
        if (hut != null)
        {
            K(F, "lampRoundTable", hallU, TopOf(hut, new Vector3(0, 0, -0.2f)), -90, 0.4f, byHeight: true, collider: false);
            Slot(hut, new Vector3(0, 0, 0.15f), -90);
        }
        K(F, "pottedPlant", hallU, new Vector3(10.05f, U, 11.55f), 0, 1.1f, byHeight: true, collider: false);
        K(F, "pottedPlant", hallU, new Vector3(17.55f, U, 6.25f), 0, 1.0f, byHeight: true, collider: false);

        var kids = Group("KidsRoom", f);
        var kbed = KW(F, "bedSingle", kids, new Vector3(16.9f, U, 1.3f), -90, 1.9f, iE);
        if (kbed != null) nhKidBed = NHBounds(kbed);
        Slot(KW(F, "desk", kids, new Vector3(10.9f, U, 2.8f), 90, 1.2f, 10.5f + NIn), default, 90);
        Slot(KW(F, "bookcaseOpenLow", kids, new Vector3(14.25f, U, 0.4f), 0, 1.0f, iS), default, 0);
        K(F, "rugRound", kids, new Vector3(14.0f, U, 2.8f), 0, 2.0f, collider: false);
        K(F, "bear", kids, new Vector3(15.6f, U, 0.45f), 20, 0.45f, byHeight: true, collider: false);
        K(H, "train-locomotive", kids, new Vector3(13.4f, U, 3.0f), 90, 0.45f, collider: false);
        K(H, "train-wagon", kids, new Vector3(12.9f, U, 3.0f), 90, 0.4f, collider: false);
        K(H, "train-tender", kids, new Vector3(13.85f, U, 3.0f), 90, 0.35f, collider: false);

        var guest = Group("GuestRoom", f);
        KW(F, "bedDouble", guest, new Vector3(11.6f, U, 10.1f), 90, 2.1f, 10.5f + NIn);
        Slot(KW(F, "cabinetBedDrawerTable", guest, new Vector3(10.85f, U, 11.45f), 90, 0.5f, 10.5f + NIn), default, 90);
        Slot(K(F, "tableRound", guest, new Vector3(13.5f, U, 8.0f), 0, 0.8f), default, 20);
        K(F, "chair", guest, new Vector3(12.95f, U, 8.0f), 90, 0.9f, byHeight: true, collider: false);

        var bath = Group("Bathroom", f);
        KW(F, "bathtub", bath, new Vector3(16.2f, U, 11.5f), 180, 1.7f, iN);
        KW(F, "toilet", bath, new Vector3(17.6f, U, 8.4f), -90, 0.7f, iE);
        Slot(KW(F, "bathroomSink", bath, new Vector3(14.9f, U, 9.3f), 90, 0.6f, 14.5f + NIn), default, 90);
        KW(F, "bathroomMirror", bath, new Vector3(14.7f, U + 1.3f, 9.3f), 90, 0.6f, 14.5f + NIn, collider: false);

        // --- kryjówki ---
        var hs = Group("HideSpots", house);
        Hideable(Place(props["Closet"], hs, new Vector3(4.4f, U, 8.5f - NIn - 0.37f), 180), 0.9f);    // garderoba
        Hideable(Place(props["Closet"], hs, new Vector3(10.5f + NIn + 0.37f, U, 1.3f), 90), 0.9f);    // pokój dziecka
        Hideable(Place(props["Closet"], hs, new Vector3(14.5f - NIn - 0.37f, U, 9.0f), -90), 0.9f);   // pokój gościnny
        Hideable(Place(props["Closet"], hs, new Vector3(6.6f, 0, ND - NOut - 0.37f), 180), 0.9f);     // biblioteka
        ModelHideSpot(hs, "Hide_Shower", new Vector3(0.65f, U, 7.15f), new Vector3(0.9f, 2.05f, 0.9f), 45); // prysznic

        return slots;
    }

    // =====================================================================
    // ŚWIĄTECZNY WYSTRÓJ (bez choinki – ta jest w NHTrees)
    // =====================================================================
    static void NHChristmas(Transform house)
    {
        var g = Group("Christmas", house);
        const string H = "Holiday";
        float c = FireZ;

        // kominek: skarpety, dziadki do orzechów, lampki na półce, wieniec
        K(H, "sock-red-cane", g, new Vector3(1.02f, 1.95f, c - 0.45f), 90, 0.4f, byHeight: true, collider: false);
        K(H, "sock-green", g, new Vector3(1.02f, 1.95f, c), 90, 0.4f, byHeight: true, collider: false);
        K(H, "sock-red", g, new Vector3(1.02f, 1.95f, c + 0.45f), 90, 0.4f, byHeight: true, collider: false);
        K(H, "nutcracker", g, new Vector3(0.45f, 0, c - 1.45f), 90, 0.7f, byHeight: true, collider: false);
        K(H, "nutcracker", g, new Vector3(0.45f, 0, c + 1.45f), 90, 0.7f, byHeight: true, collider: false);
        K(H, "lights-colored", g, new Vector3(0.6f, 2.38f, c), 90, 1.8f, collider: false);
        K(H, "wreath-decorated", g, new Vector3(0.83f, 2.4f, c), 90, 0.38f, collider: false);

        // drzwi wejściowe od środka, schody, korytarz piętra
        K(H, "wreath-decorated", g, new Vector3(9f, 1.55f, NOut + 0.05f), 0, 0.5f, collider: false);
        K(H, "lights-red", g, new Vector3(StX1 + 0.03f, U + 1.0f, (StZ0 + StZ1) / 2f), 90, 2.5f, collider: false);
        K(H, "lantern-hanging", g, new Vector3(9.6f, U + 2.25f, 1.2f), 0, 0.5f, byHeight: true, collider: false);

        // płatki śniegu w oknach
        K(H, "snowflake-a", g, new Vector3(2f, 1.9f, NOut + 0.12f), 0, 0.45f, collider: false);
        K(H, "snowflake-b", g, new Vector3(12.75f, U + 1.9f, NOut + 0.12f), 0, 0.45f, collider: false);
        K(H, "snowflake-c", g, new Vector3(15.75f, U + 1.9f, NOut + 0.12f), 0, 0.45f, collider: false);
        K(H, "snowflake-a", g, new Vector3(13f, 1.9f, ND - NOut - 0.12f), 180, 0.45f, collider: false);

        // drobiazgi
        K(H, "candy-cane-red", g, new Vector3(17.6f, 0, 7.4f), 0, 0.6f, byHeight: true, collider: false);
        K(H, "present-b-cube", g, new Vector3(7.85f, 0, 0.45f), 15, 0.35f, collider: false);
        K(H, "present-a-rectangle", g, new Vector3(0.45f, U, 2.2f), 70, 0.4f, collider: false);
        K(H, "snowman", g, new Vector3(17.5f, U, 0.45f), -135, 0.5f, byHeight: true, collider: false);
    }

    // =====================================================================
    // CHOINKA W LOSOWYM POKOJU – wszystkie kandydatki są w prefabie, RandomTree zostawia jedną w grze
    // =====================================================================
    static readonly (string room, Vector3 pos, Vector4 rect)[] NHTreeSpots =
    {
        ("Jadalnia", new Vector3(0.85f, 0, 7.35f), new Vector4(0, 4, 6.5f, ND)),
        ("Biblioteka", new Vector3(6.8f, 0, 7.4f), new Vector4(4, 7.5f, 6.5f, ND)),
        ("Pokój gier", new Vector3(17.15f, 0, 3.65f), new Vector4(10.5f, NW, 0, 4.5f)),
        ("Sypialnia rodziców", new Vector3(6.7f, U, 5.0f), new Vector4(0, 7.5f, 0, 6.5f)),
        ("Pokój dziecka", new Vector3(11.3f, U, 4.7f), new Vector4(10.5f, NW, 0, 5.5f)),
        ("Pokój gościnny", new Vector3(13.8f, U, 11.3f), new Vector4(10.5f, 14.5f, 7, ND)),
        ("Pokój nastolatka", new Vector3(4.15f, U, 9.15f), new Vector4(3.5f, 7.5f, 8.5f, ND)),
    };

    static void NHTrees(Transform house, HouseSetup setup)
    {
        var g = Group("ChristmasTrees", house);
        var spots = new GameObject[NHTreeSpots.Length];
        var names = new string[NHTreeSpots.Length];
        const string H = "Holiday";
        var gifts = new[] { "present-a-cube", "present-b-round", "present-a-rectangle", "present-b-cube", "present-a-round" };

        for (int i = 0; i < NHTreeSpots.Length; i++)
        {
            var (room, pos, rect) = NHTreeSpots[i];
            var spot = Group("Tree_" + i + "_" + room.Replace(' ', '_'), g);
            spots[i] = spot.gameObject;
            names[i] = room;

            Vector3 Clamp(Vector3 p, float m) =>
                new Vector3(Mathf.Clamp(p.x, rect.x + m, rect.y - m), p.y, Mathf.Clamp(p.z, rect.z + m, rect.w - m));

            K(H, "tree-decorated", spot, pos, 180 + i * 50, 2.3f, byHeight: true);
            for (int k = 0; k < 3; k++)
            {
                float a = (i * 47 + k * 120) * Mathf.Deg2Rad;
                var p = Clamp(pos + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.6f, 0.25f);
                K(H, gifts[(i + k) % gifts.Length], spot, p, k * 35f, 0.35f + 0.05f * k, collider: false);
            }
            PointLight("Tree", spot, pos + Vector3.up * 1.4f, new Color(1f, 0.72f, 0.4f), 1.6f, 4.5f);

            var zoneGo = Trigger("GiftDropZone", spot, pos + Vector3.up * 0.75f, new Vector3(2.4f, 1.5f, 2.4f), 4);
            var zone = zoneGo.AddComponent<GiftDropZone>();
            var points = new List<Transform>();
            for (int k = 0; k < 12; k++)
            {
                float a = k * 30f * Mathf.Deg2Rad;
                float r = k % 2 == 0 ? 0.85f : 1.1f;
                var p = pos + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                if (Clamp(p, 0.3f) != p) continue; // poza pokojem
                var pt = new GameObject("Drop_" + k).transform;
                pt.SetParent(spot, false);
                pt.localPosition = p;
                points.Add(pt);
            }
            if (points.Count < 4)
                for (int k = 0; k < 4; k++)
                {
                    var pt = new GameObject("Drop_Extra" + k).transform;
                    pt.SetParent(spot, false);
                    pt.localPosition = Clamp(pos + new Vector3(0.5f - k * 0.3f, 0, 0.8f), 0.3f);
                    points.Add(pt);
                }
            zone.dropPoints = points.ToArray();
            if (i == 0) setup.giftZone = zone; // domyślnie; w grze RandomTree wybiera losowo
        }

        var rt = house.gameObject.AddComponent<RandomTree>();
        rt.spots = spots;
        rt.roomNames = names;
    }

    static void NHItems(Transform house, Dictionary<string, GameObject> items, int v, List<(Vector3 pos, float rot)> slots)
    {
        var g = Group("Stealables", house);
        // każdy wariant ma inne rozłożenie łupów (stały seed – powtarzalne między buildami)
        var order = new List<int>();
        for (int i = 0; i < slots.Count; i++) order.Add(i);
        var rng = new System.Random(777 + v * 31);
        for (int i = order.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }
        for (int i = 0; i < ItemCatalog.Ids.Length; i++)
        {
            string id = ItemCatalog.Ids[i];
            var (pos, rot) = slots[order[i % order.Count]];
            var go = Place(items[id], g, pos, rot);
            go.AddComponent<Stealable>().itemId = id;
        }
    }

    static void NHMarkers(Transform house, HouseSetup setup)
    {
        var mk = Group("GameplayMarkers", house);
        var spawn = Marker("PlayerSpawn", mk, new Vector3(1.5f, 0f, FireZ), 1);
        spawn.transform.localRotation = Quaternion.Euler(0, 90, 0); // plecami do kominka
        setup.playerSpawn = spawn.transform;
        var exit = Trigger("ChimneyExit", mk, new Vector3(0.6f, 1f, FireZ), new Vector3(0.7f, 2f, 1.4f), 3);
        exit.AddComponent<ChimneyExit>();
    }

    // =====================================================================
    // ZAGROŻENIA (indeksy jak w Variants: kamery 1–4, lasery 0–2, skrzypiące 0–3, wazony 0–3, zabawki 0–2)
    // =====================================================================
    static readonly (Vector3 pos, Vector3 look)[] NHCamSpots =
    {
        (new Vector3(7.3f, 2.6f, 6.3f), new Vector3(3f, 0f, 2f)),               // salon (nieużywana: tam jest start)
        (new Vector3(17.8f, 2.6f, 11.8f), new Vector3(13.5f, 0f, 8.5f)),        // kuchnia
        (new Vector3(10.35f, U + 2.6f, 11.8f), new Vector3(9.5f, U, 5.5f)),     // korytarz piętra
        (new Vector3(10.35f, 2.6f, 11.8f), new Vector3(9.2f, 0f, 4f)),          // korytarz parteru
        (new Vector3(7.3f, U + 2.6f, 6.3f), new Vector3(3.5f, U, 2.5f)),        // sypialnia rodziców
    };

    static readonly (Vector3 a, Vector3 b, bool blink)[] NHLaserSpots =
    {
        (new Vector3(7.5f + NIn, 1.3f, 4.6f), new Vector3(10.5f - NIn, 1.3f, 4.6f), false),        // korytarz przed schodami
        (new Vector3(10.65f, U + 1.3f, 5.5f + NIn), new Vector3(10.65f, U + 1.3f, 7f - NIn), true),  // wejście do skrzydła wsch. (miga)
        (new Vector3(7.62f, 1.3f, 10f), new Vector3(7.62f, 1.3f, 10.95f), false),                   // drzwi biblioteki
    };

    static readonly (Vector3 c, Vector2 size)[] NHCreakSpots =
    {
        (new Vector3(9.4f, 0f, 2.6f), new Vector2(1.6f, 1.4f)),     // wejście
        (new Vector3(8.6f, U, 9.8f), new Vector2(1.4f, 1.0f)),      // szczyt schodów
        (new Vector3(12.5f, 0f, 8.0f), new Vector2(1.6f, 0.9f)),    // kuchnia
        (new Vector3(4.0f, U, 3.0f), new Vector2(2.0f, 1.0f)),      // przed łóżkiem rodziców
    };

    static readonly Vector3[] NHVaseSpots =
    {
        new Vector3(7.0f, 0, 5.9f), new Vector3(3.55f, 0, 11.55f), new Vector3(10.1f, U, 4.3f), new Vector3(10.95f, 0, 4.05f),
    };

    static readonly Vector3[] NHToySpots =
    {
        new Vector3(14.5f, U, 3.6f), new Vector3(12.5f, U, 6.25f), new Vector3(6.2f, U, 10.2f),
    };

    static void NHHazards(Transform house, Variant V, Dictionary<string, GameObject> props, GameObject camPrefab)
    {
        var hz = Group("Hazards", house);
        foreach (int i in V.cams)
        {
            var (pos, look) = NHCamSpots[i];
            Vector3 d = look - pos;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float flat = new Vector2(d.x, d.z).magnitude;
            var cam = Place(camPrefab, hz, pos, yaw);
            cam.name = "SecurityCamera_" + i;
            cam.GetComponent<SecurityCamera>().pitch = Mathf.Clamp(Mathf.Atan2(-d.y, flat) * Mathf.Rad2Deg, 15f, 50f);
        }
        foreach (int i in V.lasers)
        {
            var (a, b, blink) = NHLaserSpots[i];
            BuildLaser("Laser_" + i, hz, a, b, blink);
        }
        foreach (int i in V.creaks)
        {
            var (c, size) = NHCreakSpots[i];
            var go = new GameObject("CreakyFloor_" + i);
            go.transform.SetParent(hz, false);
            go.transform.localPosition = c + Vector3.up * 0.3f;
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(size.x, 0.6f, size.y);
            go.AddComponent<CreakyFloor>();
            Box("Boards", go.transform, new Vector3(0, -0.294f, 0), new Vector3(size.x, 0.012f, size.y), mCreaky);
            SetLayer(go, IgnoreRaycast);
        }
        foreach (int i in V.vases) Place(props["Vase"], hz, NHVaseSpots[i], i * 37f).name = "Vase_" + i;
        foreach (int i in V.toys) Place(props["SqueakyToy"], hz, NHToySpots[i], i * 70f).name = "SqueakyToy_" + i;
    }

    static void NHResidents(Transform house, Variant V, Dictionary<string, GameObject> chars,
        Dictionary<string, GameObject> props)
    {
        var g = Group("Residents", house);
        // łóżko rodziców: wezgłowie przy ścianie frontowej (z ≈ 0)
        var mb = nhMasterBed.size == Vector3.zero ? new Bounds(new Vector3(4f, U, 1.2f), Vector3.one) : nhMasterBed;
        AddResident(g, chars["Parent"], new Vector3(mb.center.x, U + 0.5f, mb.center.z), 180,
            new Vector3(mb.center.x, U, mb.max.z + 0.7f));
        if (V.kid)
        {
            // łóżko dziecka: wezgłowie przy ścianie wschodniej (x ≈ 18)
            var kb = nhKidBed.size == Vector3.zero ? new Bounds(new Vector3(16.9f, U, 1.3f), Vector3.one) : nhKidBed;
            AddResident(g, chars["Kid"], new Vector3(kb.center.x, U + 0.42f, kb.center.z), 90,
                new Vector3(kb.min.x - 0.6f, U, kb.center.z + 0.4f));
        }
        if (V.dog)
        {
            Place(props["DogBed"], g, new Vector3(11.3f, 0, 7.75f), 0);
            AddResident(g, chars["Dog"], new Vector3(11.3f, 0.1f, 7.75f), 90, new Vector3(11.3f, 0, 7.75f));
        }
    }

    static void NHLights(Transform house)
    {
        var l = Group("Lights", house);
        var warm = new Color(1f, 0.82f, 0.6f);
        var night = new Color(0.65f, 0.72f, 1f);
        var cool = new Color(0.8f, 0.9f, 1f);
        float h = 2.45f, hu = U + 2.45f;
        PointLight("Living", l, new Vector3(4f, h, 3.2f), warm, 2.0f, 9f, true);
        PointLight("Fire", l, new Vector3(1.0f, 0.5f, FireZ), new Color(1f, 0.5f, 0.2f), 3f, 6f);
        PointLight("Dining", l, new Vector3(2f, h, 9.3f), warm, 1.2f, 7f);
        PointLight("Library", l, new Vector3(5.8f, h, 9.3f), warm, 1.0f, 7f);
        PointLight("LibraryLamp", l, new Vector3(4.6f, 1.2f, 11.3f), warm, 0.6f, 3.5f);
        PointLight("HallFront", l, new Vector3(9.5f, h, 2.5f), warm, 1.0f, 7f);
        PointLight("HallBack", l, new Vector3(9.5f, h, 10f), warm, 0.9f, 7f);
        PointLight("GameRoom", l, new Vector3(14.2f, h, 2.2f), new Color(0.75f, 0.8f, 1f), 1.1f, 8f);
        PointLight("Laundry", l, new Vector3(13f, h, 5.75f), cool, 0.7f, 5f);
        PointLight("WC", l, new Vector3(16.7f, h, 5.75f), cool, 0.6f, 4f);
        PointLight("Kitchen", l, new Vector3(14.2f, h, 9.5f), warm, 1.4f, 9f);
        PointLight("Master", l, new Vector3(3.8f, hu, 3.2f), night, 0.8f, 9f);
        PointLight("MasterLamp", l, new Vector3(5.45f, U + 1.0f, 0.6f), warm, 0.6f, 3.5f);
        PointLight("MasterBath", l, new Vector3(1.8f, hu, 9.3f), cool, 0.7f, 6f);
        PointLight("WalkIn", l, new Vector3(5.5f, hu, 7.5f), warm, 0.5f, 4f);
        PointLight("Teen", l, new Vector3(5.5f, hu, 10.3f), new Color(0.6f, 0.9f, 0.8f), 0.8f, 6f);
        PointLight("HallUpperFront", l, new Vector3(9.6f, hu, 2.5f), warm, 0.9f, 7f);
        PointLight("HallUpperBack", l, new Vector3(9.2f, hu, 10.3f), warm, 0.9f, 7f);
        PointLight("HallEast", l, new Vector3(14.2f, hu, 6.25f), warm, 0.6f, 5f);
        PointLight("Kids", l, new Vector3(14.2f, hu, 2.7f), new Color(0.8f, 0.65f, 1f), 0.9f, 8f);
        PointLight("Guest", l, new Vector3(12.5f, hu, 9.5f), night, 0.7f, 7f);
        PointLight("Bathroom", l, new Vector3(16.2f, hu, 9.5f), cool, 0.6f, 6f);
    }

    // =====================================================================
    // OGRÓD
    // =====================================================================
    static void NHOutdoor(Transform env)
    {
        RenderSettings.ambientLight = new Color(0.2f, 0.22f, 0.3f);
        var moon = env.Find("Moonlight");
        if (moon != null) moon.GetComponent<Light>().intensity = 0.5f;

        const float t = -0.2f; // wierzch śniegu
        var g = Group("Garden", env);
        const string H = "Holiday", C = "Cars";
        nhMats ??= new Dictionary<string, Material>();

        // ganek przed drzwiami z daszkiem i ścieżka
        WorldBox("Porch", g, new Vector3(7.3f, t, -1.7f), new Vector3(10.7f, -0.05f, -0.15f), NHMat("Drewno_Weranda"));
        WorldBox("Path", g, new Vector3(8.4f, t, -10f), new Vector3(9.6f, t + 0.03f, -1.7f), NHMat("Kamien"));
        foreach (var x in new[] { 7.4f, 10.6f })
            WorldBox("PorchPost", g, new Vector3(x - 0.06f, -0.05f, -1.62f), new Vector3(x + 0.06f, 2.6f, -1.5f),
                NHMat("Drewno_Jasne"));
        NHRotBox("PorchRoof", g, new Vector3(9f, 2.72f, -0.9f), new Vector3(3.8f, 0.12f, 1.9f),
            Quaternion.Euler(-12f, 0, 0), NHMat("Gont_Dachowy"), false);
        K(H, "wreath-decorated", g, new Vector3(9f, 1.55f, -0.22f), 180, 0.5f, collider: false);
        var cols = new[] { new Color(1f, 0.3f, 0.25f), new Color(0.35f, 1f, 0.45f), new Color(1f, 0.8f, 0.35f) };
        for (int i = 0; i < 3; i++)
            PointLight("Porch", g, new Vector3(7.8f + i * 1.2f, 2.45f, -1.0f), cols[i], 1.1f, 3.5f);
        K(H, "lantern-hanging", g, new Vector3(9f, 2.2f, -1.0f), 180, 0.45f, byHeight: true, collider: false);

        // latarenki i laski cukrowe przy ścieżce
        foreach (var z in new[] { -3.5f, -7f })
            foreach (var x in new[] { 7.9f, 10.1f })
            {
                K(H, "lantern", g, new Vector3(x, t, z), 0, 0.6f, byHeight: true);
                PointLight("Lantern", g, new Vector3(x, t + 0.45f, z), new Color(1f, 0.75f, 0.4f), 1.1f, 4f);
                K(H, x < 9f ? "candy-cane-red" : "candy-cane-green", g, new Vector3(x, t, z + 1.6f), 0, 0.9f, byHeight: true);
            }

        // drzewa dookoła domu (zielone, ubrane i ośnieżone) z prezentami
        var trees = new (Vector3 p, string m, float h)[]
        {
            (new Vector3(-4f, t, -2f), "tree", 4.5f), (new Vector3(-5f, t, 5f), "tree-decorated-snow", 5f),
            (new Vector3(-4.5f, t, 12f), "tree-snow-c", 4.5f), (new Vector3(23f, t, 1f), "tree-decorated", 4.5f),
            (new Vector3(22.5f, t, 9f), "tree", 5.5f), (new Vector3(3f, t, 16f), "tree-decorated-snow", 4.5f),
            (new Vector3(11f, t, 16.5f), "tree", 5.5f), (new Vector3(-8f, t, -8f), "tree-decorated", 4.5f),
            (new Vector3(-9.5f, t, 2f), "tree", 6f), (new Vector3(24f, t, -6f), "tree-decorated-snow", 4.5f),
            (new Vector3(-9f, t, 14f), "tree-snow-b", 5.5f), (new Vector3(19f, t, 17f), "tree", 5f),
            (new Vector3(27f, t, 13f), "tree-snow-a", 5f), (new Vector3(-12f, t, 8f), "tree-decorated", 5f),
        };
        var gifts = new[] { "present-a-cube", "present-b-round", "present-a-rectangle", "present-b-cube" };
        for (int i = 0; i < trees.Length; i += 2)
        {
            var (p, _, _) = trees[i];
            K(H, gifts[i / 2 % gifts.Length], g, p + new Vector3(0.9f, 0f, -0.7f), i * 40f, 0.5f, collider: false);
            K(H, gifts[(i / 2 + 1) % gifts.Length], g, p + new Vector3(-0.6f, 0f, -0.9f), i * 25f, 0.4f, collider: false);
        }
        foreach (var (p, m, h) in trees) K(H, m, g, p, p.x * 37f % 360f, h, byHeight: true);

        // przed domem: ubrana choinka ze światełkiem, sanie z reniferami, bałwan
        K(H, "tree-decorated-snow", g, new Vector3(4f, t, -4f), 0, 3f, byHeight: true);
        PointLight("YardTree", g, new Vector3(4f, t + 1.8f, -4f), new Color(1f, 0.7f, 0.35f), 1.5f, 4.5f);
        K(H, "sled-long", g, new Vector3(13f, t, -5.5f), 90, 1.8f);
        K(H, "reindeer", g, new Vector3(15.1f, t, -5.5f), 90, 1.2f, byHeight: true);
        K(H, "reindeer", g, new Vector3(16.3f, t, -5.5f), 90, 1.2f, byHeight: true);
        K(H, "present-b-cube", g, new Vector3(12.9f, t + 0.25f, -5.5f), 30, 0.4f, collider: false);
        K(H, "snowman-hat", g, new Vector3(2f, t, -7.5f), 30, 1.5f, byHeight: true);
        K(H, "snowman", g, new Vector3(16f, t, -9f), -30, 1.2f, byHeight: true);
        K(H, "snow-pile", g, new Vector3(-1.5f, t, -6f), 0, 1.6f, collider: false);
        K(H, "snow-pile", g, new Vector3(19f, t, -3f), 60, 1.3f, collider: false);
        K(H, "rocks-medium", g, new Vector3(-3f, t, -9f), 20, 1.0f);
        K(H, "bench", g, new Vector3(5.5f, t, -8f), 0, 1.4f);

        // podjazd z samochodami po wschodniej stronie
        WorldBox("Driveway", g, new Vector3(19.5f, t, -12f), new Vector3(23.5f, t + 0.03f, 4f), NHMat("Beton_Podjazd"));
        K(C, "suv", g, new Vector3(21.5f, t, -1f), 0, 4.4f);
        K(C, "sedan", g, new Vector3(21.5f, t, -7f), 0, 4.0f);

        // płot z przodu (z przerwą na ścieżkę i podjazd)
        for (float x = -12f; x < 19f; x += 1.6f)
        {
            float cx = x + 0.8f;
            if (cx > 7.6f && cx < 10.4f) continue;
            K(H, "cabin-fence", g, new Vector3(cx, t, -11.5f), 0, 1.6f);
        }
    }
}
