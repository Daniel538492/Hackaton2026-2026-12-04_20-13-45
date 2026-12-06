// Generator prototypu „Mikołaj-złodziej”.
// Menu: Tools > Santa Heist > Build Game
//
// Buduje z prymitywów:
// - piętrowy dom 20 × 14 m w 3 wariantach trudności (Houses/House_01..03),
// - prefaby gracza, domowników, psa i kamery (Prefabs/),
// - scenę Scenes/Game.unity z GameManagerem, HUD-em i graczem.
//
// Podmiana grafiki:
// - Meble i przedmioty to osobne prefaby (Art/Placeholder/Props, Art/Placeholder/Stealables).
//   Grafika siedzi w dziecku "Visual" – usuń kostki i wrzuć model, zmiana działa w każdym domu.
// - Kolory to współdzielone materiały (Art/Placeholder/Materials) – podepnij teksturę w M_Wall itd.
// - Ponowne uruchomienie NIE nadpisuje istniejących materiałów ani prefabów mebli, przedmiotów,
//   gracza i domowników (tworzy tylko brakujące). Nadpisuje domy i scenę Game (pyta wcześniej).

using System.Collections.Generic;
using System.IO;
using SantaHeist;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

public static partial class HouseBlockoutBuilder
{
    const string Root = "Assets/_Game";
    const string MatDir = Root + "/Art/Placeholder/Materials";
    const string PropDir = Root + "/Art/Placeholder/Props";
    const string ItemDir = Root + "/Art/Placeholder/Stealables";
    const string DecorDir = Root + "/Art/Placeholder/Decor";
    const string PrefabDir = Root + "/Prefabs";
    const string HouseDir = Root + "/Houses";
    const string SceneDir = Root + "/Scenes";
    const string GameScenePath = SceneDir + "/Game.unity";
    const string OldSceneDir = SceneDir + "/Dev";

    const float WallH = 2.8f;
    const float WallT = 0.2f;
    const float U = 3f; // wysokość piętra
    const float HouseW = 20f, HouseD = 14f;
    const int Floors = 2;
    const int IgnoreRaycast = HouseNav.IgnoreRaycastLayer;

    // =====================================================================
    // WARIANTY DOMÓW
    // =====================================================================
    class Variant
    {
        public string name;
        public string[] list;
        public float timeMult, hearing;
        public int[] cams, lasers, creaks, vases, toys;
        public bool kid, dog;
    }

    static readonly Variant[] Variants =
    {
        new Variant
        {
            name = "Dom Kowalskich", list = new[] { "GameConsole", "Watch", "Laptop", "TeddyBear" },
            timeMult = 1f, hearing = 1f,
            cams = new[] { 1 }, lasers = new int[0], creaks = new[] { 0, 1 }, vases = new[] { 0, 1 }, toys = new[] { 0 },
        },
        new Variant
        {
            name = "Dom Nowaków", list = new[] { "Phone", "Perfume", "Tablet", "Jewelry", "Sneakers" },
            timeMult = 0.85f, hearing = 1.1f,
            cams = new[] { 1, 2 }, lasers = new[] { 0 }, creaks = new[] { 0, 1, 2 }, vases = new[] { 0, 1, 2 },
            toys = new[] { 0, 1 }, kid = true,
        },
        new Variant
        {
            name = "Dom Wiśniewskich",
            list = new[] { "Headphones", "Laptop", "GameConsole", "Jewelry", "Watch", "Perfume" },
            timeMult = 0.72f, hearing = 1.25f,
            cams = new[] { 1, 2, 3, 4 }, lasers = new[] { 0, 1, 2 }, creaks = new[] { 0, 1, 2, 3 },
            vases = new[] { 0, 1, 2, 3 }, toys = new[] { 0, 1, 2 }, kid = true, dog = true,
        },
    };

    // miejsca na przedmioty (pozycja na blacie/podłodze, obrót)
    static readonly (Vector3 pos, float rot)[] ItemSlots =
    {
        (new Vector3(4.0f, 0.5f, 0.45f), 0),        // szafka RTV
        (new Vector3(2.8f, 0.425f, 3.8f), 30),      // ława
        (new Vector3(19.6f, 0.93f, 3.4f), -90),     // blat kuchenny
        (new Vector3(16.3f, 0.755f, 3.9f), 0),      // stół
        (new Vector3(3.0f, 0.75f, 13.45f), 180),    // biurko w gabinecie
        (new Vector3(3.2f, U + 0.55f, 0.3f), 15),   // szafka nocna
        (new Vector3(7.6f, U + 0.45f, 12.5f), -90), // łóżko dziecka
        (new Vector3(19.55f, U + 0.75f, 5.0f), -90),// biurko gościa
        (new Vector3(16.0f, 1.8f, 13.725f), 180),   // regał w pralni
        (new Vector3(6.5f, U, 5.5f), 40),           // podłoga sypialni
        (new Vector3(9.275f, U + 1.8f, 12f), 90),   // regał na piętrze
    };

    static readonly (Vector3 pos, Vector3 look)[] CamSpots =
    {
        (new Vector3(8.7f, 2.6f, 0.4f), new Vector3(4f, 0f, 4f)),         // salon (nieużywana: tam jest start)
        (new Vector3(19.7f, 2.6f, 0.3f), new Vector3(16f, 0f, 4f)),       // kuchnia
        (new Vector3(9.3f, U + 2.6f, 0.3f), new Vector3(10.3f, U, 8f)),   // hall piętra
        (new Vector3(12.7f, 2.6f, 13.7f), new Vector3(10.5f, 0f, 6f)),    // hall parteru
        (new Vector3(8.7f, U + 2.6f, 7.6f), new Vector3(4.5f, U, 3f)),    // sypialnia rodziców
    };

    static readonly (Vector3 a, Vector3 b, bool blink)[] LaserSpots =
    {
        (new Vector3(9f, 1.3f, 2.05f), new Vector3(9f, 1.3f, 5.95f), false),          // salon ↔ hall
        (new Vector3(9.12f, U + 1.3f, 7.5f), new Vector3(11.43f, U + 1.3f, 7.5f), true), // hall piętra (miga)
        (new Vector3(13f, 1.3f, 10.05f), new Vector3(13f, 1.3f, 10.95f), false),      // drzwi pralni
    };

    static readonly (Vector3 c, Vector2 size)[] CreakSpots =
    {
        (new Vector3(10.2f, 0f, 1.5f), new Vector2(2.0f, 1.6f)),   // hall parteru
        (new Vector3(10.25f, U, 9.6f), new Vector2(2.2f, 1.2f)),   // podest schodów
        (new Vector3(15.5f, 0f, 6.2f), new Vector2(2.0f, 1.2f)),   // kuchnia
        (new Vector3(4.5f, U, 3.0f), new Vector2(2.5f, 1.0f)),     // przed łóżkiem rodziców
    };

    static readonly Vector3[] VaseSpots =
    {
        new Vector3(8.5f, 0f, 6.6f), new Vector3(9.4f, 0f, 7.6f), new Vector3(14.3f, 0f, 0.5f), new Vector3(9.4f, U, 13.5f),
    };

    static readonly Vector3[] ToySpots =
    {
        new Vector3(5.5f, U, 11f), new Vector3(10.2f, U, 5.0f), new Vector3(6.0f, 0f, 6.5f),
    };

    // =====================================================================
    // MATERIAŁY
    // =====================================================================
    static Material mFloor, mTile, mWall, mCeiling, mRoof, mWood, mFabric, mBedding, mMetal, mAppliance,
        mDark, mBrick, mTree, mTrunk, mSnow, mGold, mKids, mRed, mBlue, mPink, mTeddy,
        mCreaky, mLaser, mDuck, mPajama, mKidPajama, mSkin, mDog, mDogBed,
        mCeramic, mPaper, mCardboard, mGlass, mCandle, mRug;

    static Dictionary<string, GameObject> decor;

    // =====================================================================
    // MENU
    // =====================================================================
    [MenuItem("Tools/Santa Heist/Build Game")]
    public static void BuildGame()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (File.Exists(GameScenePath) && !EditorUtility.DisplayDialog("Build Game",
                "Przebudować domy House_01..03 i scenę Game?\n\n" +
                "Materiały i prefaby mebli, przedmiotów, gracza i domowników NIE zostaną nadpisane " +
                "(tworzone są tylko brakujące).", "Przebuduj", "Anuluj"))
            return;

        foreach (var d in new[] { MatDir, PropDir, ItemDir, DecorDir, PrefabDir, HouseDir, SceneDir }) EnsureFolder(d);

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
            var h = BuildHouse(v, props, items, chars, camPrefab);
            houses[v] = PrefabUtility.SaveAsPrefabAsset(h, $"{HouseDir}/House_0{v + 1}.prefab");
            Object.DestroyImmediate(h);
        }

        BuildGameScene(houses, player);
        EditorSceneManager.SaveScene(scene, GameScenePath);

        // stara scena z pierwszego blockoutu
        if (AssetDatabase.IsValidFolder(OldSceneDir)) AssetDatabase.DeleteAsset(OldSceneDir);

        AssetDatabase.SaveAssets();
        Debug.Log("[SantaHeist] Gotowe: " + GameScenePath + " + Houses/House_01..03. Wciśnij Play.");
    }

    // =====================================================================
    // MATERIAŁY
    // =====================================================================
    static void CreateMaterials()
    {
        mFloor = Mat("M_Floor", new Color(0.55f, 0.38f, 0.24f));
        mTile = Mat("M_Tile", new Color(0.8f, 0.8f, 0.78f), 0.5f);
        mWall = Mat("M_Wall", new Color(0.86f, 0.8f, 0.68f));
        mCeiling = Mat("M_Ceiling", new Color(0.93f, 0.93f, 0.9f));
        mRoof = Mat("M_Roof", new Color(0.45f, 0.15f, 0.12f));
        mWood = Mat("M_Wood", new Color(0.42f, 0.27f, 0.15f));
        mFabric = Mat("M_Fabric", new Color(0.3f, 0.38f, 0.5f));
        mBedding = Mat("M_Bedding", new Color(0.9f, 0.9f, 0.95f));
        mMetal = Mat("M_Metal", new Color(0.6f, 0.62f, 0.65f), 0.6f, 0.8f);
        mAppliance = Mat("M_Appliance", new Color(0.92f, 0.92f, 0.92f), 0.6f);
        mDark = Mat("M_Dark", new Color(0.08f, 0.08f, 0.09f), 0.5f);
        mBrick = Mat("M_Brick", new Color(0.55f, 0.25f, 0.18f));
        mTree = Mat("M_Tree", new Color(0.1f, 0.4f, 0.18f));
        mTrunk = Mat("M_Trunk", new Color(0.3f, 0.18f, 0.08f));
        mSnow = Mat("M_Snow", new Color(0.92f, 0.95f, 1f), 0.3f);
        mGold = Mat("M_Gold", new Color(1f, 0.8f, 0.2f), 0.7f, 1f, new Color(1f, 0.75f, 0.2f) * 0.6f);
        mKids = Mat("M_KidsPaint", new Color(0.55f, 0.75f, 0.95f));
        mRed = Mat("M_Item_Red", new Color(0.85f, 0.12f, 0.12f), 0.4f);
        mBlue = Mat("M_Item_Blue", new Color(0.15f, 0.35f, 0.9f), 0.4f);
        mPink = Mat("M_Item_Pink", new Color(0.95f, 0.45f, 0.7f), 0.8f);
        mTeddy = Mat("M_Item_Teddy", new Color(0.6f, 0.4f, 0.22f));
        mCreaky = Mat("M_CreakyFloor", new Color(0.66f, 0.47f, 0.3f));
        mLaser = MatUnlit("M_Laser", new Color(1f, 0.1f, 0.1f));
        mDuck = Mat("M_Duck", new Color(1f, 0.85f, 0.1f), 0.5f);
        mPajama = Mat("M_Pajama", new Color(0.35f, 0.5f, 0.8f));
        mKidPajama = Mat("M_KidPajama", new Color(0.95f, 0.55f, 0.75f));
        mSkin = Mat("M_Skin", new Color(0.95f, 0.75f, 0.62f));
        mDog = Mat("M_Dog", new Color(0.55f, 0.38f, 0.2f));
        mDogBed = Mat("M_DogBed", new Color(0.6f, 0.15f, 0.15f));
        mCeramic = Mat("M_Ceramic", new Color(0.95f, 0.95f, 0.92f), 0.7f);
        mPaper = Mat("M_Paper", new Color(0.92f, 0.86f, 0.7f));
        mCardboard = Mat("M_Cardboard", new Color(0.65f, 0.5f, 0.32f));
        mGlass = Mat("M_Glass", new Color(0.2f, 0.5f, 0.3f), 0.9f);
        mCandle = Mat("M_Candle", new Color(0.98f, 0.94f, 0.8f), 0.3f, 0f, new Color(0.3f, 0.25f, 0.1f));
        mRug = Mat("M_Rug", new Color(0.5f, 0.12f, 0.12f));
    }

    static Material Mat(string name, Color c, float smooth = 0.2f, float metal = 0f, Color? emission = null)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;

        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        m = new Material(shader);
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
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material MatUnlit(string name, Color c)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        m = new Material(shader);
        m.SetColor("_BaseColor", c);
        m.SetColor("_Color", c);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // =====================================================================
    // MEBLE (pivot: środek podstawy, przód = +Z)
    // =====================================================================
    static Dictionary<string, GameObject> CreateProps()
    {
        var p = new Dictionary<string, GameObject>();

        p["Sofa"] = Prop(PropDir, "Sofa", v =>
        {
            Box("Seat", v, new Vector3(0, 0.22f, 0.05f), new Vector3(2f, 0.44f, 0.8f), mFabric);
            Box("Back", v, new Vector3(0, 0.6f, -0.35f), new Vector3(2f, 0.8f, 0.2f), mFabric);
            Box("ArmL", v, new Vector3(-0.9f, 0.32f, 0.05f), new Vector3(0.2f, 0.64f, 0.8f), mFabric);
            Box("ArmR", v, new Vector3(0.9f, 0.32f, 0.05f), new Vector3(0.2f, 0.64f, 0.8f), mFabric);
        });

        p["CoffeeTable"] = Prop(PropDir, "CoffeeTable", v =>
        {
            Box("Top", v, new Vector3(0, 0.4f, 0), new Vector3(1f, 0.05f, 0.6f), mWood);
            Legs(v, 0.45f, 0.25f, 0.38f, 0.05f, mWood);
        });

        p["TVStand"] = Prop(PropDir, "TVStand", v =>
        {
            Box("Stand", v, new Vector3(0, 0.25f, 0), new Vector3(1.6f, 0.5f, 0.45f), mWood);
            Box("TV", v, new Vector3(0, 0.88f, -0.12f), new Vector3(1.3f, 0.75f, 0.06f), mDark);
        });

        p["Bookcase"] = Prop(PropDir, "Bookcase", v =>
        {
            Box("Body", v, new Vector3(0, 0.9f, -0.02f), new Vector3(1f, 1.8f, 0.31f), mWood);
            for (int i = 0; i < 4; i++)
                Box("Books" + i, v, new Vector3(0, 0.25f + i * 0.42f, 0.14f), new Vector3(0.85f, 0.28f, 0.04f),
                    i % 2 == 0 ? mRed : mBlue);
        });

        p["DiningTable"] = Prop(PropDir, "DiningTable", v =>
        {
            Box("Top", v, new Vector3(0, 0.73f, 0), new Vector3(1.4f, 0.05f, 0.8f), mWood);
            Legs(v, 0.62f, 0.32f, 0.71f, 0.06f, mWood);
        });

        p["Chair"] = Prop(PropDir, "Chair", v =>
        {
            Box("Seat", v, new Vector3(0, 0.45f, 0), new Vector3(0.45f, 0.05f, 0.45f), mWood);
            Legs(v, 0.19f, 0.19f, 0.42f, 0.04f, mWood);
            Box("Back", v, new Vector3(0, 0.72f, -0.2f), new Vector3(0.45f, 0.5f, 0.04f), mWood);
        });

        p["KitchenCounter"] = Prop(PropDir, "KitchenCounter", v =>
        {
            Box("Body", v, new Vector3(0, 0.45f, 0), new Vector3(2.4f, 0.9f, 0.6f), mAppliance);
            Box("Top", v, new Vector3(0, 0.915f, 0.01f), new Vector3(2.45f, 0.03f, 0.62f), mMetal);
        });

        p["Fridge"] = Prop(PropDir, "Fridge", v =>
        {
            Box("Body", v, new Vector3(0, 0.9f, 0), new Vector3(0.7f, 1.8f, 0.7f), mAppliance);
            Box("Handle", v, new Vector3(0.28f, 1.1f, 0.37f), new Vector3(0.03f, 0.4f, 0.04f), mMetal);
        });

        p["Bed"] = Prop(PropDir, "Bed", v =>
        {
            Box("Frame", v, new Vector3(0, 0.2f, 0), new Vector3(1.6f, 0.4f, 2.1f), mWood);
            Box("Mattress", v, new Vector3(0, 0.475f, 0.05f), new Vector3(1.5f, 0.15f, 1.95f), mBedding);
            Box("Pillow", v, new Vector3(0, 0.6f, -0.75f), new Vector3(0.9f, 0.1f, 0.35f), mBedding);
            Box("Headboard", v, new Vector3(0, 0.55f, -1.0f), new Vector3(1.6f, 1.1f, 0.1f), mWood);
        });

        p["Nightstand"] = Prop(PropDir, "Nightstand", v =>
            Box("Body", v, new Vector3(0, 0.275f, 0), new Vector3(0.45f, 0.55f, 0.4f), mWood));

        p["Wardrobe"] = Prop(PropDir, "Wardrobe", v =>
        {
            Box("Body", v, new Vector3(0, 1f, 0), new Vector3(1.2f, 2f, 0.6f), mWood);
            Box("Gap", v, new Vector3(0, 1f, 0.301f), new Vector3(0.02f, 1.9f, 0.01f), mDark);
        });

        p["KidsBed"] = Prop(PropDir, "KidsBed", v =>
        {
            Box("Frame", v, new Vector3(0, 0.15f, 0), new Vector3(1f, 0.3f, 1.9f), mKids);
            Box("Mattress", v, new Vector3(0, 0.375f, 0.05f), new Vector3(0.92f, 0.15f, 1.75f), mBedding);
            Box("Headboard", v, new Vector3(0, 0.45f, -0.92f), new Vector3(1f, 0.9f, 0.06f), mKids);
        });

        p["ToyShelf"] = Prop(PropDir, "ToyShelf", v =>
        {
            Box("Body", v, new Vector3(0, 0.5f, 0), new Vector3(1.2f, 1f, 0.35f), mKids);
            Box("ToyA", v, new Vector3(-0.3f, 1.1f, 0), new Vector3(0.2f, 0.2f, 0.2f), mRed);
            Sph("ToyB", v, new Vector3(0.3f, 1.1f, 0), 0.2f, mBlue);
        });

        p["Desk"] = Prop(PropDir, "Desk", v =>
        {
            Box("Top", v, new Vector3(0, 0.73f, 0), new Vector3(1.4f, 0.04f, 0.7f), mWood);
            Box("SideL", v, new Vector3(-0.67f, 0.355f, 0), new Vector3(0.04f, 0.71f, 0.7f), mWood);
            Box("SideR", v, new Vector3(0.67f, 0.355f, 0), new Vector3(0.04f, 0.71f, 0.7f), mWood);
        });

        p["ChristmasTree"] = Prop(PropDir, "ChristmasTree", v =>
        {
            Cyl("Trunk", v, new Vector3(0, 0.2f, 0), 0.1f, 0.4f, mTrunk);
            Cyl("Tier1", v, new Vector3(0, 0.65f, 0), 0.75f, 0.5f, mTree);
            Cyl("Tier2", v, new Vector3(0, 1.15f, 0), 0.6f, 0.5f, mTree);
            Cyl("Tier3", v, new Vector3(0, 1.65f, 0), 0.42f, 0.5f, mTree);
            Cyl("Tier4", v, new Vector3(0, 2.1f, 0), 0.25f, 0.4f, mTree);
            Sph("Star", v, new Vector3(0, 2.4f, 0), 0.18f, mGold);
        });

        // Kominek: collidery na częściach, żeby w otworze (1,4 × 2,0 m) dało się stanąć.
        p["Fireplace"] = Prop(PropDir, "Fireplace", v =>
        {
            Box("Back", v, new Vector3(0, 1.15f, -0.35f), new Vector3(2.2f, 2.3f, 0.2f), mBrick, true);
            Box("SideL", v, new Vector3(-0.9f, 1.15f, 0.1f), new Vector3(0.4f, 2.3f, 0.7f), mBrick, true);
            Box("SideR", v, new Vector3(0.9f, 1.15f, 0.1f), new Vector3(0.4f, 2.3f, 0.7f), mBrick, true);
            Box("Lintel", v, new Vector3(0, 2.15f, 0.1f), new Vector3(1.4f, 0.3f, 0.7f), mBrick, true);
            Box("Mantle", v, new Vector3(0, 2.34f, 0.15f), new Vector3(2.4f, 0.08f, 0.8f), mWood, true);
            Box("Chimney", v, new Vector3(0, 3.67f, -0.1f), new Vector3(1.2f, 2.58f, 0.7f), mBrick, true);
            Box("Hearth", v, new Vector3(0, 0.02f, 0.25f), new Vector3(1.6f, 0.04f, 0.5f), mDark);
        }, rootCollider: false);

        // --- nowe ---
        p["Closet"] = Prop(PropDir, "Closet", v =>
        {
            Box("Body", v, new Vector3(0, 1f, 0), new Vector3(1f, 2f, 0.7f), mWood);
            Box("Gap", v, new Vector3(0, 1f, 0.351f), new Vector3(0.02f, 1.9f, 0.01f), mDark);
            Box("HandleL", v, new Vector3(-0.06f, 1.05f, 0.36f), new Vector3(0.02f, 0.15f, 0.02f), mGold);
            Box("HandleR", v, new Vector3(0.06f, 1.05f, 0.36f), new Vector3(0.02f, 0.15f, 0.02f), mGold);
        });

        p["Bathtub"] = Prop(PropDir, "Bathtub", v =>
        {
            Box("Outer", v, new Vector3(0, 0.3f, 0), new Vector3(1.7f, 0.6f, 0.8f), mAppliance);
            Box("Water", v, new Vector3(0, 0.58f, 0), new Vector3(1.5f, 0.05f, 0.6f), mBlue);
        });

        p["Washer"] = Prop(PropDir, "Washer", v =>
        {
            Box("Body", v, new Vector3(0, 0.45f, 0), new Vector3(0.6f, 0.9f, 0.6f), mAppliance);
            var door = Cyl("Door", v, new Vector3(0, 0.45f, 0.3f), 0.18f, 0.02f, mDark);
            door.transform.localRotation = Quaternion.Euler(90, 0, 0);
        });

        p["Vase"] = Prop(PropDir, "Vase", v =>
        {
            Cyl("Base", v, new Vector3(0, 0.12f, 0), 0.11f, 0.24f, mBlue);
            Sph("Belly", v, new Vector3(0, 0.3f, 0), 0.3f, mBlue);
            Cyl("Neck", v, new Vector3(0, 0.52f, 0), 0.06f, 0.14f, mBlue);
            Sph("Flower", v, new Vector3(0, 0.66f, 0), 0.12f, mRed);
        }, configure: go =>
        {
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 3f;
            go.AddComponent<NoisyProp>();
        });

        p["SqueakyToy"] = Prop(PropDir, "SqueakyToy", v =>
        {
            Sph("Body", v, new Vector3(0, 0.08f, 0), 0.16f, mDuck);
            Sph("Head", v, new Vector3(0.06f, 0.18f, 0), 0.1f, mDuck);
            Box("Beak", v, new Vector3(0.12f, 0.17f, 0), new Vector3(0.06f, 0.02f, 0.04f), mRed);
        }, configure: go =>
        {
            var bc = go.GetComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = new Vector3(0, 0.15f, 0);
            bc.size = new Vector3(0.5f, 0.3f, 0.5f);
            go.AddComponent<SqueakyToy>();
            SetLayer(go, IgnoreRaycast);
        });

        p["DogBed"] = Prop(PropDir, "DogBed", v =>
            Cyl("Bed", v, new Vector3(0, 0.05f, 0), 0.5f, 0.1f, mDogBed), rootCollider: false);

        return p;
    }

    // =====================================================================
    // PRZEDMIOTY DO KRADZIEŻY (logikę Stealable dopina dom, nie prefab)
    // =====================================================================
    static Dictionary<string, GameObject> CreateStealables()
    {
        var p = new Dictionary<string, GameObject>();

        p["GameConsole"] = Prop(ItemDir, "GameConsole", v =>
        {
            Box("Body", v, new Vector3(0, 0.04f, 0), new Vector3(0.35f, 0.08f, 0.25f), mDark);
            Box("Pad", v, new Vector3(0.28f, 0.025f, 0.08f), new Vector3(0.15f, 0.05f, 0.1f), mBlue);
        });
        p["TeddyBear"] = Prop(ItemDir, "TeddyBear", v =>
        {
            Sph("Body", v, new Vector3(0, 0.15f, 0), 0.3f, mTeddy);
            Sph("Head", v, new Vector3(0, 0.38f, 0), 0.22f, mTeddy);
            Sph("EarL", v, new Vector3(-0.08f, 0.48f, 0), 0.08f, mTeddy);
            Sph("EarR", v, new Vector3(0.08f, 0.48f, 0), 0.08f, mTeddy);
        });
        p["Phone"] = Prop(ItemDir, "Phone", v =>
            Box("Body", v, new Vector3(0, 0.008f, 0), new Vector3(0.09f, 0.016f, 0.17f), mDark));
        p["Laptop"] = Prop(ItemDir, "Laptop", v =>
        {
            Box("Base", v, new Vector3(0, 0.01f, 0), new Vector3(0.34f, 0.02f, 0.24f), mMetal);
            Box("Screen", v, new Vector3(0, 0.13f, -0.115f), new Vector3(0.34f, 0.22f, 0.01f), mMetal);
        });
        p["Watch"] = Prop(ItemDir, "Watch", v =>
        {
            Cyl("Face", v, new Vector3(0, 0.012f, 0), 0.045f, 0.016f, mGold);
            Box("Strap", v, new Vector3(0, 0.004f, 0), new Vector3(0.035f, 0.008f, 0.22f), mDark);
        });
        p["Perfume"] = Prop(ItemDir, "Perfume", v =>
        {
            Box("Bottle", v, new Vector3(0, 0.06f, 0), new Vector3(0.08f, 0.12f, 0.05f), mPink);
            Cyl("Cap", v, new Vector3(0, 0.135f, 0), 0.02f, 0.03f, mGold);
        });
        p["Sneakers"] = Prop(ItemDir, "Sneakers", v =>
        {
            Box("ShoeL", v, new Vector3(-0.07f, 0.05f, 0), new Vector3(0.1f, 0.1f, 0.28f), mRed);
            Box("ShoeR", v, new Vector3(0.07f, 0.05f, 0), new Vector3(0.1f, 0.1f, 0.28f), mRed);
        });
        p["Tablet"] = Prop(ItemDir, "Tablet", v =>
            Box("Body", v, new Vector3(0, 0.006f, 0), new Vector3(0.24f, 0.012f, 0.17f), mDark));
        p["Jewelry"] = Prop(ItemDir, "Jewelry", v =>
        {
            Box("Box", v, new Vector3(0, 0.05f, 0), new Vector3(0.18f, 0.1f, 0.12f), mPink);
            Box("Lid", v, new Vector3(0, 0.106f, 0), new Vector3(0.19f, 0.012f, 0.13f), mGold);
        });
        p["Headphones"] = Prop(ItemDir, "Headphones", v =>
        {
            Box("Band", v, new Vector3(0, 0.17f, 0), new Vector3(0.22f, 0.03f, 0.05f), mDark);
            var l = Cyl("CupL", v, new Vector3(-0.1f, 0.07f, 0), 0.055f, 0.04f, mRed);
            l.transform.localRotation = Quaternion.Euler(0, 0, 90);
            var r = Cyl("CupR", v, new Vector3(0.1f, 0.07f, 0), 0.055f, 0.04f, mRed);
            r.transform.localRotation = Quaternion.Euler(0, 0, 90);
        });

        return p;
    }

    // =====================================================================
    // DEKORACJE (bez colliderów i bez logiki) – żeby przedmioty z listy ginęły w bałaganie.
    // Część celowo przypomina łup: pilot ≈ telefon, notes ≈ tablet, pudełko ≈ biżuteria,
    // kapcie ≈ buty, poduszka ≈ miś.
    // =====================================================================
    static readonly string[] SmallDecor =
    {
        "Book", "BookStack", "Mug", "Plate", "Bowl", "Remote", "Notebook", "SmallBox", "Candle", "Bottle",
        "PictureFrame", "TableLamp", "SmallPlant"
    };

    static readonly string[] FloorDecor =
    {
        "CardboardBox", "FloorPlant", "ToyBlocks", "Slippers", "Basket", "GiftBoxDecor", "Cushion", "BookStack"
    };

    // blaty: środek (y = wysokość blatu) i wymiary prostokąta x/z
    static readonly (Vector3 c, Vector2 size)[] DecorSurfaces =
    {
        (new Vector3(4.5f, 0.5f, 0.43f), new Vector2(1.4f, 0.12f)),     // szafka RTV
        (new Vector3(2.8f, 0.425f, 4f), new Vector2(0.5f, 0.9f)),       // ława
        (new Vector3(8.4f, 1.8f, 7.725f), new Vector2(0.85f, 0.2f)),    // regał w salonie
        (new Vector3(19.6f, 0.93f, 4f), new Vector2(0.45f, 2.2f)),      // blat kuchenny
        (new Vector3(16.5f, 0.755f, 4f), new Vector2(1.25f, 0.65f)),    // stół
        (new Vector3(3f, 0.75f, 13.55f), new Vector2(1.25f, 0.55f)),    // biurko w gabinecie
        (new Vector3(0.275f, 1.8f, 11f), new Vector2(0.2f, 0.85f)),     // regał w gabinecie
        (new Vector3(16f, 1.8f, 13.725f), new Vector2(0.85f, 0.2f)),    // regał w pralni
        (new Vector3(19.6f, 0.9f, 9.35f), new Vector2(0.5f, 1.2f)),     // pralki
        (new Vector3(3.2f, U + 0.55f, 0.3f), new Vector2(0.35f, 0.3f)), // szafka nocna L
        (new Vector3(5.8f, U + 0.55f, 0.3f), new Vector2(0.35f, 0.3f)), // szafka nocna P
        (new Vector3(19.55f, U + 0.75f, 5f), new Vector2(0.55f, 1.25f)),// biurko gościa
        (new Vector3(16.5f, U + 0.55f, 1.4f), new Vector2(1.2f, 1.4f)), // łóżko gościa
        (new Vector3(0.275f, U + 1f, 9.5f), new Vector2(0.25f, 1.05f)), // półka z zabawkami
        (new Vector3(9.275f, U + 1.8f, 12f), new Vector2(0.2f, 0.85f)), // regał na piętrze
    };

    static readonly (Vector3 c, Vector2 size)[] DecorFloors =
    {
        (new Vector3(6f, 0f, 6f), new Vector2(2.5f, 1.6f)),        // salon
        (new Vector3(2f, 0f, 10f), new Vector2(2.5f, 2f)),         // gabinet
        (new Vector3(16.5f, 0f, 11f), new Vector2(3f, 2f)),        // pralnia
        (new Vector3(10.2f, 0f, 11.5f), new Vector2(1.4f, 3f)),    // hall parteru
        (new Vector3(3.5f, U, 11f), new Vector2(3.5f, 2.5f)),      // pokój dziecka
        (new Vector3(6.5f, U, 5f), new Vector2(1.6f, 2.5f)),       // sypialnia
        (new Vector3(16f, U, 5f), new Vector2(3f, 2.5f)),          // pokój gościa
    };

    static Dictionary<string, GameObject> CreateDecor()
    {
        var d = new Dictionary<string, GameObject>();
        GameObject D(string name, VisualBuilder b) => d[name] = Prop(DecorDir, name, b, rootCollider: false);

        D("Book", v => Box("Book", v, new Vector3(0, 0.015f, 0), new Vector3(0.15f, 0.03f, 0.22f), mBlue));
        D("BookStack", v =>
        {
            Box("B1", v, new Vector3(0, 0.02f, 0), new Vector3(0.17f, 0.04f, 0.24f), mRed);
            Box("B2", v, new Vector3(0.01f, 0.055f, 0), new Vector3(0.15f, 0.03f, 0.22f), mPaper);
            Box("B3", v, new Vector3(-0.01f, 0.085f, 0.01f), new Vector3(0.16f, 0.03f, 0.21f), mFabric);
        });
        D("Mug", v =>
        {
            Cyl("Cup", v, new Vector3(0, 0.045f, 0), 0.04f, 0.09f, mCeramic);
            Box("Handle", v, new Vector3(0.05f, 0.045f, 0), new Vector3(0.02f, 0.05f, 0.015f), mCeramic);
        });
        D("Plate", v => Cyl("Plate", v, new Vector3(0, 0.008f, 0), 0.12f, 0.015f, mCeramic));
        D("Bowl", v => Prim(PrimitiveType.Sphere, "Bowl", v, new Vector3(0, 0.04f, 0), new Vector3(0.2f, 0.08f, 0.2f), mCeramic, false));
        D("Remote", v => Box("Remote", v, new Vector3(0, 0.01f, 0), new Vector3(0.05f, 0.02f, 0.17f), mDark));
        D("Notebook", v => Box("Notebook", v, new Vector3(0, 0.006f, 0), new Vector3(0.22f, 0.012f, 0.16f), mPaper));
        D("SmallBox", v => Box("Box", v, new Vector3(0, 0.04f, 0), new Vector3(0.15f, 0.08f, 0.11f), mCardboard));
        D("Candle", v =>
        {
            Cyl("Wax", v, new Vector3(0, 0.06f, 0), 0.03f, 0.12f, mCandle);
            Sph("Flame", v, new Vector3(0, 0.135f, 0), 0.02f, mGold);
        });
        D("Bottle", v =>
        {
            Cyl("Body", v, new Vector3(0, 0.08f, 0), 0.035f, 0.16f, mGlass);
            Cyl("Neck", v, new Vector3(0, 0.19f, 0), 0.013f, 0.06f, mGlass);
        });
        D("PictureFrame", v =>
        {
            var f = Box("Frame", v, new Vector3(0, 0.1f, 0), new Vector3(0.15f, 0.2f, 0.02f), mWood);
            f.transform.localRotation = Quaternion.Euler(-12, 0, 0);
        });
        D("TableLamp", v =>
        {
            Cyl("Base", v, new Vector3(0, 0.01f, 0), 0.07f, 0.02f, mMetal);
            Cyl("Stem", v, new Vector3(0, 0.14f, 0), 0.01f, 0.24f, mMetal);
            Cyl("Shade", v, new Vector3(0, 0.28f, 0), 0.1f, 0.14f, mPaper);
        });
        D("SmallPlant", v =>
        {
            Cyl("Pot", v, new Vector3(0, 0.05f, 0), 0.06f, 0.1f, mBrick);
            Sph("Leaves", v, new Vector3(0, 0.15f, 0), 0.16f, mTree);
        });
        D("CardboardBox", v => Box("Box", v, new Vector3(0, 0.175f, 0), new Vector3(0.45f, 0.35f, 0.35f), mCardboard));
        D("FloorPlant", v =>
        {
            Cyl("Pot", v, new Vector3(0, 0.17f, 0), 0.17f, 0.34f, mBrick);
            Sph("Leaves", v, new Vector3(0, 0.6f, 0), 0.6f, mTree);
        });
        D("ToyBlocks", v =>
        {
            Box("A", v, new Vector3(0, 0.05f, 0), Vector3.one * 0.1f, mRed);
            Box("B", v, new Vector3(0.12f, 0.05f, 0.03f), Vector3.one * 0.1f, mBlue);
            Box("C", v, new Vector3(0.05f, 0.15f, 0.01f), Vector3.one * 0.1f, mDuck);
        });
        D("Slippers", v =>
        {
            Box("L", v, new Vector3(-0.06f, 0.025f, 0), new Vector3(0.09f, 0.05f, 0.25f), mPink);
            Box("R", v, new Vector3(0.06f, 0.025f, 0.02f), new Vector3(0.09f, 0.05f, 0.25f), mPink);
        });
        D("Basket", v => Cyl("Basket", v, new Vector3(0, 0.12f, 0), 0.2f, 0.24f, mTrunk));
        D("GiftBoxDecor", v =>
        {
            Box("Box", v, new Vector3(0, 0.14f, 0), new Vector3(0.3f, 0.28f, 0.3f), mRed);
            Box("RibbonA", v, new Vector3(0, 0.14f, 0), new Vector3(0.31f, 0.29f, 0.05f), mGold);
            Box("RibbonB", v, new Vector3(0, 0.14f, 0), new Vector3(0.05f, 0.29f, 0.31f), mGold);
        });
        D("Cushion", v => Box("Cushion", v, new Vector3(0, 0.06f, 0), new Vector3(0.4f, 0.12f, 0.4f), mTeddy));
        D("Rug", v => Box("Rug", v, new Vector3(0, 0.004f, 0), new Vector3(1f, 0.008f, 1f), mRug));
        return d;
    }

    static void ScatterDecor(Transform house, int v)
    {
        var g = Group("Decor", house);

        // dywany (stałe)
        Place(decor["Rug"], g, new Vector3(3.5f, 0, 4f), 0).transform.localScale = new Vector3(3f, 1f, 2.2f);
        Place(decor["Rug"], g, new Vector3(4f, U, 11f), 0).transform.localScale = new Vector3(2.5f, 1f, 2f);
        Place(decor["Rug"], g, new Vector3(16.5f, U, 4.5f), 0).transform.localScale = new Vector3(2.2f, 1f, 1.6f);

        // prezenty-dekoracje pod choinką (to nie łup!)
        var giftSpots = new[] { new Vector3(1.75f, 0, 7.5f), new Vector3(0.45f, 0, 7.55f), new Vector3(1.9f, 0, 6.85f) };
        for (int k = 0; k < giftSpots.Length; k++) Place(decor["GiftBoxDecor"], g, giftSpots[k], k * 25f);

        // miejsca zajęte przez łup tego wariantu, wazony i zabawki – tam nie stawiamy dekoracji
        var avoid = new List<Vector3>();
        for (int i = 0; i < ItemCatalog.Ids.Length; i++) avoid.Add(ItemSlots[(i + v * 4) % ItemSlots.Length].pos);
        avoid.AddRange(VaseSpots);
        avoid.AddRange(ToySpots);
        var placed = new List<Vector3>();

        for (int s = 0; s < DecorSurfaces.Length; s++)
        {
            var (c, size) = DecorSurfaces[s];
            int count = Mathf.Clamp(Mathf.RoundToInt(size.x * size.y * 5f) + 1, 1, 5);
            Scatter(g, c, size, count, SmallDecor, 0.25f, new System.Random(1000 + v * 97 + s), avoid, placed);
        }
        for (int f = 0; f < DecorFloors.Length; f++)
        {
            var (c, size) = DecorFloors[f];
            int count = Mathf.Clamp(Mathf.RoundToInt(size.x * size.y * 0.8f), 2, 6);
            Scatter(g, c, size, count, FloorDecor, 0.6f, new System.Random(5000 + v * 131 + f), avoid, placed);
        }
    }

    static void Scatter(Transform parent, Vector3 center, Vector2 size, int count, string[] pool, float avoidRadius,
        System.Random rng, List<Vector3> avoid, List<Vector3> placed)
    {
        for (int n = 0; n < count; n++)
        {
            for (int attempt = 0; attempt < 15; attempt++)
            {
                var p = new Vector3(
                    center.x + ((float)rng.NextDouble() - 0.5f) * size.x,
                    center.y,
                    center.z + ((float)rng.NextDouble() - 0.5f) * size.y);
                if (TooClose(p, avoid, avoidRadius) || TooClose(p, placed, 0.2f)) continue;
                string name = pool[rng.Next(pool.Length)];
                Place(decor[name], parent, p, (float)rng.NextDouble() * 360f);
                placed.Add(p);
                break;
            }
        }
    }

    static bool TooClose(Vector3 p, List<Vector3> list, float r)
    {
        foreach (var q in list)
            if (Mathf.Abs(q.y - p.y) < 0.5f && new Vector2(q.x - p.x, q.z - p.z).sqrMagnitude < r * r)
                return true;
        return false;
    }

    // =====================================================================
    // GRACZ, DOMOWNICY, KAMERA
    // =====================================================================
    static GameObject CreatePlayerPrefab()
    {
        string path = $"{PrefabDir}/Player.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;

        var root = new GameObject("Player");
        var cc = root.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.35f;
        cc.center = new Vector3(0, 0.9f, 0);
        cc.stepOffset = 0.35f;
        cc.slopeLimit = 50f;
        cc.skinWidth = 0.05f;
        var rb = root.AddComponent<Rigidbody>(); // kinematyczny – żeby triggery na pewno działały
        rb.isKinematic = true;
        rb.useGravity = false;
        var fps = root.AddComponent<FPSController>();
        root.AddComponent<PlayerInteraction>();

        var pivot = new GameObject("CameraPivot");
        pivot.tag = "MainCamera";
        pivot.transform.SetParent(root.transform, false);
        pivot.transform.localPosition = new Vector3(0, 1.65f, 0);
        var cam = pivot.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.fieldOfView = 75f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.02f, 0.03f, 0.07f);
        pivot.AddComponent<AudioListener>();

        var glow = new GameObject("SantaGlow"); // delikatne światło, żeby coś widzieć w ciemnym domu
        glow.transform.SetParent(pivot.transform, false);
        glow.transform.localPosition = new Vector3(0, 0.2f, 0);
        var l = glow.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 4f;
        l.intensity = 0.5f;
        l.color = new Color(1f, 0.9f, 0.75f);
        l.shadows = LightShadows.None;

        fps.cameraPivot = pivot.transform;
        SetLayer(root, IgnoreRaycast);
        return SavePrefab(root, path);
    }

    static Dictionary<string, GameObject> CreateCharacterPrefabs()
    {
        return new Dictionary<string, GameObject>
        {
            ["Parent"] = Character("Resident_Parent", true, 1f, mPajama, "Tata", "Tata złapał Mikołaja!", 4.2f, 1f, 10f),
            ["Kid"] = Character("Resident_Kid", true, 0.75f, mKidPajama, "Dziecko",
                "Dziecko złapało Mikołaja i woła rodziców!", 3.8f, 1.2f, 9f),
            ["Dog"] = Character("Resident_Dog", false, 1f, mDog, "Pies", "Pies dopadł Mikołaja!", 4.8f, 1.6f, 8f),
        };
    }

    static GameObject Character(string name, bool human, float scale, Material clothes, string display,
        string catchText, float chaseSpeed, float hearing, float view)
    {
        string path = $"{PrefabDir}/{name}.prefab";
        // z modelem Kenney prefab budujemy zawsze od nowa (ten sam plik = te same odwołania w scenach)
        string modelPath = ResidentModelPath(name);
        bool hasModel = modelPath != null && AssetDatabase.LoadAssetAtPath<GameObject>(modelPath) != null;
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null && !hasModel) return existing;

        var root = new GameObject(name);
        var agent = root.AddComponent<NavMeshAgent>();
        agent.radius = 0.25f;
        agent.height = human ? 1.7f * scale : 0.7f;
        agent.speed = 2.6f;
        agent.angularSpeed = 540f;
        agent.acceleration = 14f;
        agent.stoppingDistance = 0.3f;
        agent.enabled = false;
        var res = root.AddComponent<Resident>();

        var body = new GameObject("Body").transform;
        body.SetParent(root.transform, false);
        body.localScale = Vector3.one * scale;

        if (human)
        {
            if (!hasModel || !AddResidentModel(root, body, modelPath, ResidentModelHeight(name), true, 1.6f, chaseSpeed))
            {
                Prim(PrimitiveType.Capsule, "Torso", body, new Vector3(0, 0.75f, 0), new Vector3(0.5f, 0.75f, 0.5f), clothes, false);
                Sph("Head", body, new Vector3(0, 1.62f, 0), 0.3f, mSkin);
                Box("Nose", body, new Vector3(0, 1.62f, 0.16f), new Vector3(0.05f, 0.05f, 0.06f), mSkin);
                Cyl("NightCap", body, new Vector3(0, 1.8f, -0.02f), 0.12f, 0.12f, clothes);
                Box("Torch", body, new Vector3(0.22f, 1.3f, 0.2f), new Vector3(0.06f, 0.06f, 0.18f), mDark);
            }
            var fl = new GameObject("Flashlight");
            fl.transform.SetParent(body, false);
            fl.transform.localPosition = new Vector3(0.22f, (hasModel ? ResidentModelHeight(name) : 1.75f) * 0.74f, 0.3f);
            var light = fl.AddComponent<Light>();
            light.type = LightType.Spot;
            light.spotAngle = 55f;
            light.range = 10f;
            light.intensity = 2.5f;
            light.color = new Color(1f, 0.95f, 0.8f);
            light.shadows = LightShadows.None;
            res.flashlight = light;
            res.liesDown = true;
            // ułożenie w łóżku według wzrostu modelu; oczy (widzenie) zawsze na wysokości dorosłego,
            // żeby niska postać chibi nie traciła gracza za stołem czy kanapą
            float bodyH = hasModel ? ResidentModelHeight(name) : 1.75f;
            res.eyeHeight = 1.6f * scale;
            res.lyingBodyOffset = new Vector3(0, 0.25f * scale, -0.46f * bodyH * scale);
            agent.height = bodyH * scale;
        }
        else
        {
            if (!hasModel || !AddResidentModel(root, body, modelPath, ResidentModelHeight(name), false, 2f, chaseSpeed))
            {
                Box("Torso", body, new Vector3(0, 0.35f, 0), new Vector3(0.35f, 0.35f, 0.8f), clothes);
                Legs(body, 0.12f, 0.3f, 0.2f, 0.08f, clothes);
                Box("Head", body, new Vector3(0, 0.58f, 0.48f), new Vector3(0.28f, 0.28f, 0.32f), clothes);
                Box("Snout", body, new Vector3(0, 0.52f, 0.68f), new Vector3(0.14f, 0.12f, 0.14f), mDark);
                Box("EarL", body, new Vector3(-0.1f, 0.75f, 0.45f), new Vector3(0.06f, 0.1f, 0.06f), mDark);
                Box("EarR", body, new Vector3(0.1f, 0.75f, 0.45f), new Vector3(0.06f, 0.1f, 0.06f), mDark);
                Box("Tail", body, new Vector3(0, 0.5f, -0.48f), new Vector3(0.06f, 0.06f, 0.3f), clothes);
            }
            res.liesDown = false;
            res.eyeHeight = 0.55f;
            res.closeSenseDistance = 2.2f;
            res.wakeDelay = 0.6f;
            res.walkSpeed = 2f;
            res.investigateSpeed = 3.2f;
        }

        var iconGo = new GameObject("Icon");
        iconGo.transform.SetParent(root.transform, false);
        iconGo.transform.localPosition = new Vector3(0, hasModel ? ResidentModelHeight(name) * scale + 0.45f : 2f, 0);
        var tm = iconGo.AddComponent<TextMesh>();
        tm.text = "Zzz";
        tm.characterSize = 0.06f;
        tm.fontSize = 64;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;

        res.icon = tm;
        res.body = body;
        res.displayName = display;
        res.catchText = catchText;
        res.chaseSpeed = chaseSpeed;
        res.hearingMultiplier = hearing;
        res.viewDistance = view;

        SetLayer(root, IgnoreRaycast);
        return SavePrefab(root, path);
    }

    static GameObject CreateSecurityCameraPrefab()
    {
        string path = $"{PrefabDir}/SecurityCamera.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;

        var root = new GameObject("SecurityCamera");
        var sc = root.AddComponent<SecurityCamera>();
        Box("Mount", root.transform, new Vector3(0, 0.12f, 0), new Vector3(0.08f, 0.24f, 0.08f), mDark);
        var head = new GameObject("Head").transform;
        head.SetParent(root.transform, false);
        Box("Body", head, new Vector3(0, 0, 0.1f), new Vector3(0.14f, 0.12f, 0.3f), mAppliance);
        var lens = Cyl("Lens", head, new Vector3(0, 0, 0.27f), 0.045f, 0.04f, mDark);
        lens.transform.localRotation = Quaternion.Euler(90, 0, 0);
        var led = Sph("Led", head, new Vector3(0.05f, 0.05f, 0.2f), 0.03f, mRed);

        var coneGo = new GameObject("Cone");
        coneGo.transform.SetParent(head, false);
        coneGo.transform.localPosition = new Vector3(0, 0, 0.3f);
        var light = coneGo.AddComponent<Light>();
        light.type = LightType.Spot;
        light.spotAngle = sc.halfAngle * 2f;
        light.range = sc.range + 2f;
        light.intensity = 4f;
        light.color = new Color(1f, 0.95f, 0.75f);
        light.shadows = LightShadows.None;

        sc.head = head;
        sc.cone = light;
        sc.led = led.GetComponent<Renderer>();
        SetLayer(root, IgnoreRaycast);
        return SavePrefab(root, path);
    }

    // =====================================================================
    // DOM
    //   PIĘTRO (y=3): Sypialnia rodziców | hall+schody | Pokój gościa
    //                 Pokój dziecka      | hall       | Łazienka
    //   PARTER (y=0): Salon z kominkiem  | hall+schody | Kuchnia z jadalnią
    //                 Gabinet | Łazienka | hall       | Pralnia
    // =====================================================================
    static GameObject BuildHouse(int v, Dictionary<string, GameObject> props, Dictionary<string, GameObject> items,
        Dictionary<string, GameObject> chars, GameObject camPrefab)
    {
        var V = Variants[v];
        var house = new GameObject($"House_0{v + 1}").transform;

        var setup = house.gameObject.AddComponent<HouseSetup>();
        setup.houseName = V.name;
        setup.difficulty = v;
        setup.shoppingList = new List<string>(V.list);
        setup.hearingMultiplier = V.hearing;
        float area = HouseW * HouseD * Floors;
        float seconds = (25f + 0.08f * area + 8f * V.list.Length + 10f * Floors) * V.timeMult;
        setup.timeLimit = Mathf.Round(seconds / 5f) * 5f;

        BuildStructure(house);
        BuildFurniture(house, props);
        PlaceItems(house, items, v);
        ScatterDecor(house, v);
        BuildMarkers(house, setup);
        BuildHazards(house, V, props, camPrefab);
        BuildResidents(house, V, chars, props);
        BuildLights(house);
        return house.gameObject;
    }

    static void BuildStructure(Transform house)
    {
        var s = Group("Structure", house);

        // --- podłogi parteru ---
        var fg = Group("Floors_Ground", s);
        Slab("Living", fg, -0.1f, 9f, -0.1f, 8f, 0f, 0.2f, mFloor);
        Slab("Hall", fg, 9f, 13f, -0.1f, 14.1f, 0f, 0.2f, mTile);
        Slab("Kitchen", fg, 13f, 20.1f, -0.1f, 8f, 0f, 0.2f, mTile);
        Slab("Office", fg, -0.1f, 6f, 8f, 14.1f, 0f, 0.2f, mFloor);
        Slab("Bath", fg, 6f, 9f, 8f, 14.1f, 0f, 0.2f, mTile);
        Slab("Laundry", fg, 13f, 20.1f, 8f, 14.1f, 0f, 0.2f, mTile);

        // --- strop między kondygnacjami z otworem na schody (x 11,5–13, z 3–9) ---
        var fu = Group("Floor_Upper", s);
        var rects = new[]
        {
            new Vector4(-0.1f, 11.5f, -0.1f, 14.1f), new Vector4(11.5f, 13f, -0.1f, 3f),
            new Vector4(11.5f, 13f, 9f, 14.1f), new Vector4(13f, 20.1f, -0.1f, 14.1f),
        };
        for (int i = 0; i < rects.Length; i++)
        {
            var r = rects[i];
            Slab("UpperFloor_" + i, fu, r.x, r.y, r.z, r.w, U, 0.05f, mFloor);
            Slab("GroundCeiling_" + i, fu, r.x, r.y, r.z, r.w, U - 0.05f, 0.15f, mCeiling);
        }

        // --- ściany parteru ---
        var wg = Group("Walls_Ground", s);
        WallX("S", wg, 0f, -0.1f, 20.1f, 0f, Win(1.2f, 2.6f), Win(6.4f, 7.8f), Win(15f, 17.5f));
        WallX("N", wg, 14f, -0.1f, 20.1f, 0f, Win(2f, 4f), HighWin(7f, 8f), Win(16f, 18f));
        WallZ("W", wg, 0f, 0.1f, 13.9f, 0f, Win(12.2f, 13.4f));
        WallZ("E", wg, 20f, 0.1f, 13.9f, 0f, Win(0.8f, 2.2f), Win(12.2f, 13.4f));
        WallX("Living_Office", wg, 8f, 0.1f, 8.9f, 0f, Door(2f));
        WallZ("Living_Hall", wg, 9f, 0.1f, 13.9f, 0f, new Opening(2f, 6f, 0f, 2.4f), Door(10f));
        WallZ("Office_Bath", wg, 6f, 8.1f, 13.9f, 0f);
        WallZ("Hall_Kitchen", wg, 13f, 0.1f, 13.9f, 0f, new Opening(0.5f, 2.5f, 0f, 2.4f), Door(10f));
        WallX("Kitchen_Laundry", wg, 8f, 13.1f, 19.9f, 0f, Door(15f));

        // --- ściany piętra ---
        var wu = Group("Walls_Upper", s);
        WallX("S", wu, 0f, -0.1f, 20.1f, U, Win(1f, 2.6f), Win(6.4f, 8f), Win(10.5f, 11.5f), Win(15f, 17.5f));
        WallX("N", wu, 14f, -0.1f, 20.1f, U, Win(3f, 5f), Win(10.5f, 11.5f), HighWin(16f, 18f));
        WallZ("W", wu, 0f, 0.1f, 13.9f, U, Win(11f, 12.5f));
        WallZ("E", wu, 20f, 0.1f, 13.9f, U, Win(6f, 7.5f), HighWin(11f, 12.5f));
        WallX("Master_Kids", wu, 8f, 0.1f, 8.9f, U);
        WallZ("Rooms_HallW", wu, 9f, 0.1f, 13.9f, U, Door(6f), Door(10f));
        WallZ("Rooms_HallE", wu, 13f, 0.1f, 13.9f, U, Door(1f), Door(10f));
        WallX("Guest_Bath", wu, 8f, 13.1f, 19.9f, U);

        // --- schody: widoczne stopnie + niewidoczna rampa (collider) ---
        var st = Group("Stairs", s);
        for (int i = 0; i < 15; i++)
        {
            float top = (i + 1) * 0.2f;
            Box("Step_" + i, st, new Vector3(12.2f, top / 2f, 3.2f + 0.4f * i), new Vector3(1.4f, top, 0.4f), mWood);
        }
        float rampLen = Mathf.Sqrt(6f * 6f + U * U);
        float rampAng = Mathf.Atan2(U, 6f) * Mathf.Rad2Deg;
        var ramp = Box("StairRamp", st, Vector3.zero, new Vector3(1.4f, 0.1f, rampLen), mWood, true);
        ramp.transform.localRotation = Quaternion.Euler(-rampAng, 0, 0);
        ramp.transform.localPosition = new Vector3(12.2f, U / 2f, 6f) - ramp.transform.localRotation * Vector3.up * 0.05f;
        Object.DestroyImmediate(ramp.GetComponent<MeshRenderer>());
        Box("StairSide", st, new Vector3(11.475f, U / 2f, 6f), new Vector3(0.05f, U, 6f), mWood, true);
        Box("Railing_Side", st, new Vector3(11.475f, U + 0.5f, 6f), new Vector3(0.05f, 1f, 6f), mWood, true);
        Box("Railing_Front", st, new Vector3(12.2f, U + 0.5f, 2.975f), new Vector3(1.4f, 1f, 0.05f), mWood, true);

        // --- sufit piętra, dach, komin, drzwi frontowe ---
        // Grupę "Roof" można wyłączyć w edytorze, żeby patrzeć na piętro z góry.
        var roof = Group("Roof", s);
        Slab("UpperCeiling", roof, -0.1f, 20.1f, -0.1f, 14.1f, 2 * U, 0.2f, mCeiling);
        float run = 7.6f, rise = 2f, len = Mathf.Sqrt(run * run + rise * rise);
        float ang = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
        var rs = Box("Roof_South", roof, new Vector3(10f, 2 * U + 1f, 3.2f), new Vector3(21f, 0.15f, len), mRoof, true);
        rs.transform.localRotation = Quaternion.Euler(-ang, 0, 0);
        var rn = Box("Roof_North", roof, new Vector3(10f, 2 * U + 1f, 10.8f), new Vector3(21f, 0.15f, len), mRoof, true);
        rn.transform.localRotation = Quaternion.Euler(ang, 0, 0);

        Box("ChimneyUpper", s, new Vector3(0.45f, 6.78f, 4f), new Vector3(0.7f, 3.64f, 1.2f), mBrick, true);
        Box("FrontDoor", s, new Vector3(11f, 1.05f, 0.115f), new Vector3(1f, 2.1f, 0.03f), mWood);
        Box("FrontDoorHandle", s, new Vector3(11.35f, 1f, 0.14f), new Vector3(0.08f, 0.03f, 0.04f), mGold);
    }

    static void BuildFurniture(Transform house, Dictionary<string, GameObject> p)
    {
        var f = Group("Furniture", house);

        var living = Group("Living", f);
        Place(p["Fireplace"], living, new Vector3(0.55f, 0, 4f), 90);
        Place(p["Sofa"], living, new Vector3(4.2f, 0, 4f), -90);
        Place(p["CoffeeTable"], living, new Vector3(2.8f, 0, 4f), 90);
        Place(p["TVStand"], living, new Vector3(4.5f, 0, 0.325f), 0);
        Place(p["Bookcase"], living, new Vector3(8.4f, 0, 7.725f), 180);
        Place(p["ChristmasTree"], living, new Vector3(1f, 0, 7f), 0);

        var kitchen = Group("Kitchen", f);
        Place(p["KitchenCounter"], kitchen, new Vector3(19.6f, 0, 4f), -90);
        Place(p["Fridge"], kitchen, new Vector3(19.55f, 0, 6.6f), -90);
        Place(p["DiningTable"], kitchen, new Vector3(16.5f, 0, 4f), 0);
        Place(p["Chair"], kitchen, new Vector3(16.5f, 0, 3.35f), 0);
        Place(p["Chair"], kitchen, new Vector3(16.5f, 0, 4.65f), 180);
        Hideable(Place(p["Closet"], kitchen, new Vector3(13.75f, 0, 7.55f), 180), 0.9f);

        var office = Group("Office", f);
        Place(p["Desk"], office, new Vector3(3f, 0, 13.55f), 180);
        Place(p["Chair"], office, new Vector3(3f, 0, 12.85f), 0);
        Place(p["Bookcase"], office, new Vector3(0.275f, 0, 11f), 90);
        Hideable(Place(p["Closet"], office, new Vector3(5.45f, 0, 13.55f), 180), 0.9f);

        var bath = Group("Bathroom", f);
        Place(p["Bathtub"], bath, new Vector3(7.5f, 0, 13.5f), 0);

        var laundry = Group("Laundry", f);
        Place(p["Washer"], laundry, new Vector3(19.6f, 0, 9.0f), -90);
        Place(p["Washer"], laundry, new Vector3(19.6f, 0, 9.7f), -90);
        Place(p["Bookcase"], laundry, new Vector3(16f, 0, 13.725f), 180);
        Hideable(Place(p["Closet"], laundry, new Vector3(14.2f, 0, 13.55f), 180), 0.9f);

        var master = Group("MasterBedroom", f);
        Place(p["Bed"], master, new Vector3(4.5f, U, 1.15f), 0);
        Place(p["Nightstand"], master, new Vector3(3.2f, U, 0.3f), 0);
        Place(p["Nightstand"], master, new Vector3(5.8f, U, 0.3f), 0);
        Hideable(Place(p["Wardrobe"], master, new Vector3(8.6f, U, 4f), -90), 0.85f);

        var kids = Group("KidsRoom", f);
        Place(p["KidsBed"], kids, new Vector3(7.95f, U, 12.5f), -90);
        Place(p["ToyShelf"], kids, new Vector3(0.275f, U, 9.5f), 90);

        var guest = Group("GuestRoom", f);
        Place(p["Bed"], guest, new Vector3(16.5f, U, 1.15f), 0);
        Place(p["Desk"], guest, new Vector3(19.55f, U, 5f), -90);
        Hideable(Place(p["Wardrobe"], guest, new Vector3(13.75f, U, 7.6f), 180), 0.85f);

        var bathU = Group("BathroomUpper", f);
        Place(p["Bathtub"], bathU, new Vector3(16.5f, U, 13.5f), 0);

        var hallU = Group("HallUpper", f);
        Place(p["Bookcase"], hallU, new Vector3(9.275f, U, 12f), 90);
    }

    static void Hideable(GameObject furniture, float exitDistance)
    {
        var spot = furniture.AddComponent<HideSpot>();
        var hide = new GameObject("HidePoint").transform;
        hide.SetParent(furniture.transform, false);
        var exit = new GameObject("ExitPoint").transform;
        exit.SetParent(furniture.transform, false);
        exit.localPosition = new Vector3(0, 0, exitDistance);
        spot.hidePoint = hide;
        spot.exitPoint = exit;
    }

    static void PlaceItems(Transform house, Dictionary<string, GameObject> items, int v)
    {
        var g = Group("Stealables", house);
        for (int i = 0; i < ItemCatalog.Ids.Length; i++)
        {
            string id = ItemCatalog.Ids[i];
            var slot = ItemSlots[(i + v * 4) % ItemSlots.Length];
            var go = Place(items[id], g, slot.pos, slot.rot);
            go.AddComponent<Stealable>().itemId = id;
        }
    }

    static void BuildMarkers(Transform house, HouseSetup setup)
    {
        var mk = Group("GameplayMarkers", house);

        var spawn = Marker("PlayerSpawn", mk, new Vector3(0.75f, 0f, 4f), 1);
        spawn.transform.localRotation = Quaternion.Euler(0, 90, 0); // patrzy w głąb salonu
        setup.playerSpawn = spawn.transform;

        var exit = Trigger("ChimneyExit", mk, new Vector3(0.65f, 1f, 4f), new Vector3(0.7f, 2f, 1.4f), 3);
        exit.AddComponent<ChimneyExit>();

        var gift = Trigger("GiftDropZone", mk, new Vector3(1.2f, 0.75f, 6.6f), new Vector3(3f, 1.5f, 2.4f), 4);
        var zone = gift.AddComponent<GiftDropZone>();
        var points = new Transform[10];
        for (int k = 0; k < points.Length; k++)
        {
            float a = (-165f + k * 150f / (points.Length - 1)) * Mathf.Deg2Rad;
            float r = k % 2 == 0 ? 0.95f : 1.3f;
            var pt = new GameObject("Drop_" + k).transform;
            pt.SetParent(mk, false);
            pt.localPosition = new Vector3(Mathf.Max(0.35f, 1f + Mathf.Cos(a) * r), 0f, 7f + Mathf.Sin(a) * r);
            points[k] = pt;
        }
        zone.dropPoints = points;
        setup.giftZone = zone;
    }

    static void BuildHazards(Transform house, Variant V, Dictionary<string, GameObject> props, GameObject camPrefab)
    {
        var hz = Group("Hazards", house);

        foreach (int i in V.cams)
        {
            var (pos, look) = CamSpots[i];
            Vector3 d = look - pos;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float flat = new Vector2(d.x, d.z).magnitude;
            var cam = Place(camPrefab, hz, pos, yaw);
            cam.name = "SecurityCamera_" + i;
            cam.GetComponent<SecurityCamera>().pitch = Mathf.Clamp(Mathf.Atan2(-d.y, flat) * Mathf.Rad2Deg, 15f, 50f);
        }

        foreach (int i in V.lasers)
        {
            var (a, b, blink) = LaserSpots[i];
            BuildLaser("Laser_" + i, hz, a, b, blink);
        }

        // skrzypiące deski (maty na podłodze) usunięte – były niezrozumiałe dla graczy

        foreach (int i in V.vases)
            Place(props["Vase"], hz, VaseSpots[i], i * 37f).name = "Vase_" + i;

        foreach (int i in V.toys)
            Place(props["SqueakyToy"], hz, ToySpots[i], i * 70f).name = "SqueakyToy_" + i;
    }

    static void BuildLaser(string name, Transform parent, Vector3 a, Vector3 b, bool blink)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = (a + b) / 2f;
        go.transform.localRotation = Quaternion.LookRotation(b - a);
        float len = Vector3.Distance(a, b);

        var bc = go.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = new Vector3(0.06f, 0.06f, len);

        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.positionCount = 2;
        line.SetPosition(0, new Vector3(0, 0, -len / 2f));
        line.SetPosition(1, new Vector3(0, 0, len / 2f));
        line.startWidth = line.endWidth = 0.025f;
        line.sharedMaterial = mLaser;
        line.shadowCastingMode = ShadowCastingMode.Off;

        var laser = go.AddComponent<LaserBeam>();
        laser.line = line;
        laser.blinking = blink;

        Box("EmitterA", go.transform, new Vector3(0, 0, -len / 2f), new Vector3(0.08f, 0.08f, 0.08f), mDark);
        Box("EmitterB", go.transform, new Vector3(0, 0, len / 2f), new Vector3(0.08f, 0.08f, 0.08f), mDark);
        SetLayer(go, IgnoreRaycast);
    }

    static void BuildResidents(Transform house, Variant V, Dictionary<string, GameObject> chars,
        Dictionary<string, GameObject> props)
    {
        var g = Group("Residents", house);
        // tata śpi w łóżku rodziców (wezgłowie od południa)
        AddResident(g, chars["Parent"], new Vector3(4.5f, U + 0.55f, 1.2f), 180, new Vector3(3.2f, U, 1.6f));
        if (V.kid)
            AddResident(g, chars["Kid"], new Vector3(7.95f, U + 0.45f, 12.5f), 90, new Vector3(7.9f, U, 11.4f));
        if (V.dog)
        {
            Place(props["DogBed"], g, new Vector3(14.6f, 0, 5.4f), 0);
            AddResident(g, chars["Dog"], new Vector3(14.6f, 0.1f, 5.4f), 90, new Vector3(14.6f, 0, 5.4f));
        }
    }

    static void AddResident(Transform parent, GameObject prefab, Vector3 sleep, float yaw, Vector3 wake)
    {
        var go = Place(prefab, parent, sleep, yaw);
        var sp = new GameObject(prefab.name + "_SleepPose").transform;
        sp.SetParent(parent, false);
        sp.localPosition = sleep;
        sp.localRotation = Quaternion.Euler(0, yaw, 0);
        var wp = new GameObject(prefab.name + "_WakePoint").transform;
        wp.SetParent(parent, false);
        wp.localPosition = wake;
        var res = go.GetComponent<Resident>();
        res.sleepPose = sp;
        res.wakePoint = wp;
    }

    static void BuildLights(Transform house)
    {
        var l = Group("Lights", house);
        var warm = new Color(1f, 0.82f, 0.6f);
        var night = new Color(0.6f, 0.7f, 1f);
        var cool = new Color(0.8f, 0.9f, 1f);
        PointLight("Living", l, new Vector3(4.5f, 2.5f, 4f), warm, 1.2f, 9f, true);
        PointLight("Fire", l, new Vector3(0.8f, 0.5f, 4f), new Color(1f, 0.5f, 0.2f), 2f, 6f);
        PointLight("Tree", l, new Vector3(1.2f, 1.5f, 6.4f), new Color(1f, 0.8f, 0.4f), 1f, 3.5f);
        PointLight("Kitchen", l, new Vector3(16.5f, 2.5f, 4f), warm, 0.7f, 8f);
        PointLight("HallGround", l, new Vector3(11f, 2.5f, 7f), warm, 0.5f, 8f);
        PointLight("Office", l, new Vector3(3f, 2.5f, 11f), warm, 0.3f, 6f);
        PointLight("Bath", l, new Vector3(7.5f, 2.5f, 11f), cool, 0.2f, 5f);
        PointLight("Laundry", l, new Vector3(16.5f, 2.5f, 11f), warm, 0.3f, 7f);
        PointLight("HallUpper", l, new Vector3(10.5f, U + 2.5f, 7f), warm, 0.6f, 9f);
        PointLight("Master", l, new Vector3(4.5f, U + 2.5f, 4f), night, 0.25f, 7f);
        PointLight("Kids", l, new Vector3(4.5f, U + 2.5f, 11f), new Color(0.75f, 0.6f, 1f), 0.35f, 7f);
        PointLight("Guest", l, new Vector3(16.5f, U + 2.5f, 4f), night, 0.25f, 7f);
        PointLight("BathUpper", l, new Vector3(16.5f, U + 2.5f, 11f), cool, 0.2f, 5f);
    }

    // =====================================================================
    // SCENA GRY
    // =====================================================================
    static void BuildGameScene(GameObject[] houses, GameObject playerPrefab, Vector3? playerPos = null,
        float groundY = -0.25f)
    {
        var gmGo = new GameObject("GameManager");
        var gm = gmGo.AddComponent<GameManager>();
        gmGo.AddComponent<Hud>();
        gm.housePrefabs = houses;
        // komiksowy wygląd (kontur + progi światła) – parametry w Inspectorze GameManagera
        gmGo.AddComponent<ComicLook>().shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/ComicLook.shader");

        var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
        player.transform.position = playerPos ?? new Vector3(0.75f, 0f, 4f);
        gm.player = player.GetComponent<FPSController>();

        var env = new GameObject("Environment").transform;
        var moonGo = new GameObject("Moonlight");
        moonGo.transform.SetParent(env, false);
        moonGo.transform.rotation = Quaternion.Euler(50, -30, 0);
        var moon = moonGo.AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.color = new Color(0.6f, 0.7f, 1f);
        moon.intensity = 0.3f;
        moon.shadows = LightShadows.Soft;

        Box("SnowGround", env, new Vector3(10f, groundY, 7f), new Vector3(120f, 0.1f, 120f), mSnow, true);

        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.1f, 0.11f, 0.16f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.02f, 0.03f, 0.07f);
        RenderSettings.fogDensity = 0.02f;
    }

    // =====================================================================
    // POMOCNICZE
    // =====================================================================
    delegate void VisualBuilder(Transform visual);

    static GameObject Prop(string dir, string name, VisualBuilder build, bool rootCollider = true,
        System.Action<GameObject> configure = null)
    {
        string path = $"{dir}/{name}.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing; // nie nadpisujemy podmienionych modeli

        var root = new GameObject(name);
        var visual = new GameObject("Visual").transform;
        visual.SetParent(root.transform, false);
        build(visual);

        if (rootCollider)
        {
            var rends = root.GetComponentsInChildren<Renderer>();
            var b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            var bc = root.AddComponent<BoxCollider>();
            bc.center = b.center;
            bc.size = b.size;
        }

        configure?.Invoke(root);
        return SavePrefab(root, path);
    }

    static GameObject SavePrefab(GameObject root, string path)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject Place(GameObject prefab, Transform parent, Vector3 pos, float rotY)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0, rotY, 0);
        return go;
    }

    static Transform Group(string name, Transform parent)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale,
        Material mat, bool collider)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, Material mat,
        bool collider = false) => Prim(PrimitiveType.Cube, name, parent, center, size, mat, collider);

    static GameObject Cyl(string name, Transform parent, Vector3 center, float radius, float height,
        Material mat, bool collider = false) =>
        Prim(PrimitiveType.Cylinder, name, parent, center, new Vector3(radius * 2, height / 2, radius * 2), mat,
            collider);

    static GameObject Sph(string name, Transform parent, Vector3 center, float diameter, Material mat,
        bool collider = false) =>
        Prim(PrimitiveType.Sphere, name, parent, center, Vector3.one * diameter, mat, collider);

    static void Slab(string name, Transform parent, float x0, float x1, float z0, float z1, float yTop, float thick,
        Material mat, bool collider = true) =>
        Box(name, parent, new Vector3((x0 + x1) / 2f, yTop - thick / 2f, (z0 + z1) / 2f),
            new Vector3(x1 - x0, thick, z1 - z0), mat, collider);

    static void Legs(Transform v, float x, float z, float h, float t, Material mat)
    {
        int i = 0;
        foreach (var sx in new[] { -1, 1 })
        foreach (var sz in new[] { -1, 1 })
            Box("Leg" + i++, v, new Vector3(sx * x, h / 2, sz * z), new Vector3(t, h, t), mat);
    }

    static void SetLayer(GameObject go, int layer)
    {
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
    }

    // ---------- ściany z otworami ----------
    struct Opening
    {
        public float from, to, bottom, top; // from/to: współrzędna wzdłuż ściany; bottom/top: od podłogi kondygnacji

        public Opening(float from, float to, float bottom, float top)
        {
            this.from = from;
            this.to = to;
            this.bottom = bottom;
            this.top = top;
        }
    }

    static Opening Win(float from, float to) => new Opening(from, to, 0.9f, 2.0f);
    static Opening HighWin(float from, float to) => new Opening(from, to, 1.4f, 2.0f);
    static Opening Door(float from) => new Opening(from, from + 1f, 0f, 2.1f);

    static void WallX(string name, Transform parent, float z, float x0, float x1, float baseY, params Opening[] ops) =>
        Wall(name, parent, true, z, x0, x1, baseY, ops);

    static void WallZ(string name, Transform parent, float x, float z0, float z1, float baseY, params Opening[] ops) =>
        Wall(name, parent, false, x, z0, z1, baseY, ops);

    static void Wall(string name, Transform parent, bool alongX, float line, float a, float b, float baseY,
        Opening[] ops)
    {
        var g = Group("Wall_" + name, parent);
        var sorted = new List<Opening>(ops);
        sorted.Sort((o1, o2) => o1.from.CompareTo(o2.from));

        int n = 0;
        void Piece(float s, float e, float y0, float y1)
        {
            if (e - s < 0.001f || y1 - y0 < 0.001f) return;
            float mid = (s + e) / 2, len = e - s, h = y1 - y0, yc = baseY + (y0 + y1) / 2;
            var pos = alongX ? new Vector3(mid, yc, line) : new Vector3(line, yc, mid);
            var size = alongX ? new Vector3(len, h, WallT) : new Vector3(WallT, h, len);
            Box($"{name}_{n++}", g, pos, size, mWall, true);
        }

        float cur = a;
        foreach (var o in sorted)
        {
            Piece(cur, o.from, 0, WallH);
            Piece(o.from, o.to, 0, o.bottom);
            Piece(o.from, o.to, o.top, WallH);
            cur = o.to;
        }
        Piece(cur, b, 0, WallH);
    }

    // ---------- znaczniki ----------
    static GameObject Marker(string name, Transform parent, Vector3 pos, int labelColor)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var icon = EditorGUIUtility.IconContent($"sv_label_{labelColor}").image as Texture2D;
        if (icon != null) EditorGUIUtility.SetIconForObject(go, icon);
        return go;
    }

    static GameObject Trigger(string name, Transform parent, Vector3 center, Vector3 size, int labelColor)
    {
        var go = Marker(name, parent, center, labelColor);
        var bc = go.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = size;
        go.layer = IgnoreRaycast;
        return go;
    }

    static void PointLight(string name, Transform parent, Vector3 pos, Color c, float intensity, float range,
        bool shadows = false)
    {
        var go = new GameObject("Light_" + name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
