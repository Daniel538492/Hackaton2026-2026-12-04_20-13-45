// Generuje blockout domu z prymitywów Unity (kostki, cylindry, kule).
// Menu: Tools > Santa Heist > Build House 01 Blockout
//
// Zasady, żeby potem łatwo podmienić grafikę:
// - Każdy mebel i przedmiot to osobny prefab (Art/Placeholder/Props, Art/Placeholder/Stealables).
//   Root prefabu ma collider, a cała grafika siedzi w dziecku "Visual".
//   Podmiana: usuń dzieci "Visual" i wrzuć tam model. Zmiana działa w każdym domu.
// - Kolory to współdzielone materiały (Art/Placeholder/Materials). Podepnij teksturę
//   w M_Wall, M_Floor itd., a zmienią się wszystkie ściany/podłogi naraz.
// - Ponowne uruchomienie NIE nadpisuje istniejących materiałów ani prefabów mebli,
//   więc praca grafika jest bezpieczna. Nadpisuje tylko prefab domu i scenę (pyta wcześniej).

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class HouseBlockoutBuilder
{
    const string Root = "Assets/_Game";
    const string MatDir = Root + "/Art/Placeholder/Materials";
    const string PropDir = Root + "/Art/Placeholder/Props";
    const string ItemDir = Root + "/Art/Placeholder/Stealables";
    const string HouseDir = Root + "/Houses";
    const string HousePath = HouseDir + "/House_01.prefab";
    const string SceneDir = Root + "/Scenes/Dev";
    const string ScenePath = SceneDir + "/House_01_Blockout.unity";

    const float WallH = 2.8f;
    const float WallT = 0.2f;

    // ---------- materiały ----------
    static Material mFloor, mTile, mWall, mCeiling, mRoof, mWood, mFabric, mBedding, mMetal, mAppliance,
        mDark, mBrick, mTree, mTrunk, mSnow, mGold, mKids, mRed, mBlue, mPink, mTeddy;

    [MenuItem("Tools/Santa Heist/Build House 01 Blockout")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(HousePath) != null
                      || File.Exists(ScenePath);
        if (exists && !EditorUtility.DisplayDialog("House 01 Blockout",
                "House_01.prefab i/lub scena House_01_Blockout już istnieją. Nadpisać je?\n\n" +
                "(Materiały i prefaby mebli NIE zostaną nadpisane.)", "Nadpisz", "Anuluj"))
            return;

        foreach (var d in new[] { MatDir, PropDir, ItemDir, HouseDir, SceneDir }) EnsureFolder(d);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        CreateMaterials();
        var props = CreateProps();
        var items = CreateStealables();

        var house = BuildHouse(props, items);
        PrefabUtility.SaveAsPrefabAssetAndConnect(house, HousePath, InteractionMode.AutomatedAction);

        BuildSceneExtras();
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();

        Selection.activeGameObject = house;
        Debug.Log("[HouseBlockout] Gotowe: " + HousePath + " + " + ScenePath);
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
    }

    static Material Mat(string name, Color c, float smooth = 0.2f, float metal = 0f, Color? emission = null)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m; // nie nadpisujemy pracy grafika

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
            Box("ToyA", v, new Vector3(-0.3f, 1.1f, 0), new Vector3(0.2f, 0.2f, 0.2f), mRed, false);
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

        // Kominek: wejście/wyjście Mikołaja. Collidery na częściach (nie jeden box),
        // żeby w otworze (1.4 x 2.0 m) dało się stanąć.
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

        return p;
    }

    // =====================================================================
    // PRZEDMIOTY DO KRADZIEŻY
    // Na razie bez logiki: kolega od sterowania dopina swój komponent podnoszenia
    // do tych prefabów (raz), a działa to w każdym domu.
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

        return p;
    }

    // =====================================================================
    // DOM (16 x 12 m, parterowy). Uklad:
    //   z 7..12:  Sypialnia (x0-6) | Pokój dziecka (x6-11) | Gabinet (x11-16)
    //   z 0..7 :  Salon z kominkiem (x0-9)  | Kuchnia z jadalnią (x9-16)
    // =====================================================================
    static GameObject BuildHouse(Dictionary<string, GameObject> props, Dictionary<string, GameObject> items)
    {
        var house = new GameObject("House_01").transform;

        // --- Konstrukcja ---
        var shell = Group("Structure", house);
        var floors = Group("Floors", shell);
        Box("Floor_Living", floors, new Vector3(4.45f, -0.1f, 3.45f), new Vector3(9.1f, 0.2f, 7.1f), mFloor, true);
        Box("Floor_Kitchen", floors, new Vector3(12.55f, -0.1f, 3.45f), new Vector3(7.1f, 0.2f, 7.1f), mTile, true);
        Box("Floor_Back", floors, new Vector3(8f, -0.1f, 9.55f), new Vector3(16.2f, 0.2f, 5.1f), mFloor, true);

        var walls = Group("Walls", shell);
        // zewnętrzne (okna: 0.9-2.0 m)
        WallX("Wall_South", walls, 0f, -0.1f, 16.1f, mWall, Win(2f, 3.5f), Win(11.5f, 13.5f));
        WallX("Wall_North", walls, 12f, -0.1f, 16.1f, mWall, Win(4.4f, 5.6f), Win(7.5f, 9f), Win(12.5f, 14.5f));
        WallZ("Wall_West", walls, 0f, 0.1f, 11.9f, mWall, Win(9.8f, 11.2f));
        WallZ("Wall_East", walls, 16f, 0.1f, 11.9f, mWall, Win(0.6f, 1.8f), Win(10.4f, 11.4f));
        // wewnętrzne (drzwi: 1 m x 2.1 m, przejście do kuchni: 3 m x 2.4 m)
        WallX("Wall_Mid", walls, 7f, 0.1f, 15.9f, mWall, Door(4.5f), Door(7.5f), Door(11.8f));
        WallZ("Wall_LivingKitchen", walls, 9f, 0.1f, 6.9f, mWall, new Opening(2f, 5f, 0f, 2.4f));
        WallZ("Wall_BedKids", walls, 6f, 7.1f, 11.9f, mWall);
        WallZ("Wall_KidsOffice", walls, 11f, 7.1f, 11.9f, mWall);

        // Sufit + dach w osobnej grupie: wyłącz "Roof" w edytorze, żeby patrzeć na dom z góry.
        var roof = Group("Roof", shell);
        Box("Ceiling", roof, new Vector3(8f, WallH + 0.1f, 6f), new Vector3(16.2f, 0.2f, 12.2f), mCeiling, true);
        float run = 6.6f, rise = 2f, len = Mathf.Sqrt(run * run + rise * rise);
        float ang = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
        var rs = Box("Roof_South", roof, new Vector3(8f, 4.0f, 2.7f), new Vector3(17f, 0.15f, len), mRoof, true);
        rs.transform.localRotation = Quaternion.Euler(-ang, 0, 0);
        var rn = Box("Roof_North", roof, new Vector3(8f, 4.0f, 9.3f), new Vector3(17f, 0.15f, len), mRoof, true);
        rn.transform.localRotation = Quaternion.Euler(ang, 0, 0);

        // --- Meble ---
        var furn = Group("Furniture", house);
        var living = Group("Living", furn);
        Place(props["Fireplace"], living, new Vector3(0.55f, 0, 3.75f), 90);
        Place(props["Sofa"], living, new Vector3(4f, 0, 3.75f), -90);
        Place(props["CoffeeTable"], living, new Vector3(2.6f, 0, 3.75f), 90);
        Place(props["TVStand"], living, new Vector3(4.5f, 0, 0.325f), 0);
        Place(props["Bookcase"], living, new Vector3(7.2f, 0, 0.275f), 0);
        Place(props["ChristmasTree"], living, new Vector3(1f, 0, 6f), 0);

        var kitchen = Group("Kitchen", furn);
        Place(props["KitchenCounter"], kitchen, new Vector3(15.6f, 0, 3.5f), -90);
        Place(props["Fridge"], kitchen, new Vector3(15.55f, 0, 5.8f), -90);
        Place(props["DiningTable"], kitchen, new Vector3(12.5f, 0, 3.5f), 0);
        Place(props["Chair"], kitchen, new Vector3(12.5f, 0, 2.85f), 0);
        Place(props["Chair"], kitchen, new Vector3(12.5f, 0, 4.15f), 180);

        var bedroom = Group("Bedroom", furn);
        Place(props["Bed"], bedroom, new Vector3(2.5f, 0, 10.85f), 180);
        Place(props["Nightstand"], bedroom, new Vector3(3.7f, 0, 11.7f), 180);
        Place(props["Wardrobe"], bedroom, new Vector3(0.4f, 0, 8.6f), 90);

        var kids = Group("KidsRoom", furn);
        Place(props["KidsBed"], kids, new Vector3(9.95f, 0, 10f), -90);
        Place(props["ToyShelf"], kids, new Vector3(6.275f, 0, 9.5f), 90);

        var office = Group("Office", furn);
        Place(props["Desk"], office, new Vector3(13.5f, 0, 11.55f), 180);
        Place(props["Chair"], office, new Vector3(13.5f, 0, 10.85f), 0);
        Place(props["Bookcase"], office, new Vector3(15.725f, 0, 9.5f), -90);

        // --- Przedmioty do kradzieży (y = wysokość blatu, na którym leżą) ---
        var st = Group("Stealables", house);
        Place(items["GameConsole"], st, new Vector3(4.0f, 0.5f, 0.45f), 0);
        Place(items["Watch"], st, new Vector3(2.6f, 0.425f, 3.6f), 30);
        Place(items["Tablet"], st, new Vector3(15.6f, 0.93f, 3.2f), -90);
        Place(items["Perfume"], st, new Vector3(12.3f, 0.755f, 3.4f), 0);
        Place(items["Phone"], st, new Vector3(3.7f, 0.55f, 11.7f), 15);
        Place(items["Sneakers"], st, new Vector3(1.6f, 0f, 7.8f), 70);
        Place(items["TeddyBear"], st, new Vector3(9.6f, 0.45f, 10f), -90);
        Place(items["Laptop"], st, new Vector3(13.5f, 0.75f, 11.5f), 180);

        // --- Znaczniki rozgrywki (puste obiekty / triggery do podpięcia logiki) ---
        var mk = Group("GameplayMarkers", house);
        var spawn = Marker("PlayerSpawn", mk, new Vector3(0.75f, 0f, 3.75f), 1);
        spawn.transform.localRotation = Quaternion.Euler(0, 90, 0); // patrzy w głąb salonu
        Trigger("ChimneyExit", mk, new Vector3(0.65f, 1f, 3.75f), new Vector3(0.7f, 2f, 1.4f), 3);
        Trigger("GiftDropZone", mk, new Vector3(1f, 0.5f, 6f), new Vector3(2f, 1f, 2f), 4);
        var cams = Group("SecurityCameraSpots", mk);
        Marker("CamSpot_Living", cams, new Vector3(8.7f, 2.6f, 0.4f), 6);
        Marker("CamSpot_Kitchen", cams, new Vector3(15.7f, 2.6f, 0.3f), 6);
        Marker("CamSpot_Bedroom", cams, new Vector3(5.7f, 2.6f, 7.3f), 6);
        Marker("CamSpot_Office", cams, new Vector3(11.3f, 2.6f, 7.4f), 6);

        // --- Światła ---
        var lights = Group("Lights", house);
        var warm = new Color(1f, 0.85f, 0.65f);
        PointLight("Light_Living", lights, new Vector3(4.5f, 2.5f, 3.5f), warm, 1.5f, 8f, true);
        PointLight("Light_Kitchen", lights, new Vector3(12.5f, 2.5f, 3.5f), warm, 1.5f, 7f);
        PointLight("Light_Bedroom", lights, new Vector3(3f, 2.5f, 9.5f), warm, 1.0f, 6f);
        PointLight("Light_Kids", lights, new Vector3(8.5f, 2.5f, 9.5f), warm, 1.0f, 6f);
        PointLight("Light_Office", lights, new Vector3(13.5f, 2.5f, 9.5f), warm, 1.0f, 6f);
        PointLight("Light_Fire", lights, new Vector3(0.75f, 0.5f, 3.75f), new Color(1f, 0.5f, 0.2f), 2f, 5f);
        PointLight("Light_Tree", lights, new Vector3(1f, 1.5f, 6.8f), new Color(1f, 0.8f, 0.4f), 0.8f, 3f);

        return house.gameObject;
    }

    static void BuildSceneExtras()
    {
        var env = new GameObject("Environment").transform;

        var moonGo = new GameObject("Moonlight");
        moonGo.transform.SetParent(env, false);
        moonGo.transform.rotation = Quaternion.Euler(50, -30, 0);
        var moon = moonGo.AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.color = new Color(0.6f, 0.7f, 1f);
        moon.intensity = 0.3f;
        moon.shadows = LightShadows.Soft;

        Box("SnowGround", env, new Vector3(8f, -0.25f, 6f), new Vector3(80f, 0.1f, 80f), mSnow, true);

        // Tymczasowa kamera, żeby Play cokolwiek pokazywał. Usuń, gdy dojdzie prefab gracza.
        var camGo = new GameObject("TempCamera_DeleteMe");
        camGo.tag = "MainCamera";
        camGo.transform.position = new Vector3(1.4f, 1.7f, 3.75f);
        camGo.transform.rotation = Quaternion.Euler(10, 90, 0);
        var cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.fieldOfView = 70;
        camGo.AddComponent<AudioListener>();

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.12f, 0.13f, 0.18f);
    }

    // =====================================================================
    // POMOCNICZE
    // =====================================================================
    delegate void VisualBuilder(Transform visual);

    static GameObject Prop(string dir, string name, VisualBuilder build, bool rootCollider = true)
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

    static void Legs(Transform v, float x, float z, float h, float t, Material mat)
    {
        int i = 0;
        foreach (var sx in new[] { -1, 1 })
        foreach (var sz in new[] { -1, 1 })
            Box("Leg" + i++, v, new Vector3(sx * x, h / 2, sz * z), new Vector3(t, h, t), mat);
    }

    // ---------- ściany z otworami ----------
    struct Opening
    {
        public float from, to, bottom, top; // from/to: współrzędna wzdłuż ściany (x lub z domu)
        public Opening(float from, float to, float bottom, float top)
        {
            this.from = from; this.to = to; this.bottom = bottom; this.top = top;
        }
    }

    static Opening Win(float from, float to) => new Opening(from, to, 0.9f, 2.0f);
    static Opening Door(float from) => new Opening(from, from + 1f, 0f, 2.1f);

    // Ściana wzdłuż osi X na linii z
    static void WallX(string name, Transform parent, float z, float x0, float x1, Material mat,
        params Opening[] ops) => Wall(name, parent, true, z, x0, x1, mat, ops);

    // Ściana wzdłuż osi Z na linii x
    static void WallZ(string name, Transform parent, float x, float z0, float z1, Material mat,
        params Opening[] ops) => Wall(name, parent, false, x, z0, z1, mat, ops);

    static void Wall(string name, Transform parent, bool alongX, float line, float a, float b, Material mat,
        Opening[] ops)
    {
        var g = Group(name, parent);
        var sorted = new List<Opening>(ops);
        sorted.Sort((o1, o2) => o1.from.CompareTo(o2.from));

        int n = 0;
        void Piece(float s, float e, float y0, float y1)
        {
            if (e - s < 0.001f || y1 - y0 < 0.001f) return;
            float mid = (s + e) / 2, len = e - s, h = y1 - y0, yc = (y0 + y1) / 2;
            var pos = alongX ? new Vector3(mid, yc, line) : new Vector3(line, yc, mid);
            var size = alongX ? new Vector3(len, h, WallT) : new Vector3(WallT, h, len);
            Box($"{name}_{n++}", g, pos, size, mat, true);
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
        return go;
    }

    static void PointLight(string name, Transform parent, Vector3 pos, Color c, float intensity, float range,
        bool shadows = false)
    {
        var go = new GameObject(name);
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
