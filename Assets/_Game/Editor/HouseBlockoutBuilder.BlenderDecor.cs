// Wystrój domku z Blendera: meble i ozdoby Kenney (CC0, Art/Kenney), kolory ozdób z modelu,
// przezroczyste szyby, piwnica, ogród. Część menu Tools > Santa Heist > Build Game (Blender House).

using System.Collections.Generic;
using SantaHeist;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class HouseBlockoutBuilder
{
    const string KenneyDir = Root + "/Art/Kenney";
    const string ModelMeshDir = Root + "/Art/Models/House/Generated";
    const float Basement = -2.6f; // podłoga piwnicy (garażu)

    // =====================================================================
    // POPRAWKI MODELU
    // =====================================================================

    // obiekty bez materiału w modelu (dlatego były białe) → kolor, opcjonalnie świecenie
    static readonly (string name, Color color, float glow, float smooth)[] ModelDecorColors =
    {
        ("Choinka_Galezie", new Color(0.1f, 0.42f, 0.16f), 0f, 0.1f),
        ("Choinka_Bombki", new Color(0.85f, 0.08f, 0.1f), 0.3f, 0.8f),
        ("Choinka_Gwiazda", new Color(1f, 0.8f, 0.2f), 2.5f, 0.6f),
        ("Choinka_Lancuch_i_Lampki", new Color(1f, 0.72f, 0.3f), 3f, 0.5f),
        ("Choinka_Prezent_01", new Color(0.8f, 0.1f, 0.12f), 0f, 0.3f),
        ("Choinka_Prezent_02", new Color(0.15f, 0.35f, 0.85f), 0f, 0.3f),
        ("Choinka_Prezent_03", new Color(0.15f, 0.6f, 0.25f), 0f, 0.3f),
        ("Choinka_Prezent_04", new Color(0.95f, 0.75f, 0.2f), 0f, 0.4f),
        ("Choinka_Prezent_05", new Color(0.6f, 0.2f, 0.7f), 0f, 0.3f),
        ("Choinka_Stojak_i_Pien", new Color(0.4f, 0.24f, 0.12f), 0f, 0.1f),
        ("Drzwi_Wieniec_Swiateczny", new Color(0.12f, 0.4f, 0.15f), 0f, 0.1f),
        ("Jadalnia_Stroik_Adwentowy", new Color(0.12f, 0.4f, 0.15f), 0f, 0.1f),
        ("Kominek_Girlanda", new Color(0.12f, 0.42f, 0.16f), 0f, 0.1f),
        ("Kominek_Skarpety", new Color(0.85f, 0.1f, 0.12f), 0f, 0.1f),
        ("Kominek_Swiece", new Color(1f, 0.88f, 0.65f), 1.5f, 0.3f),
        ("Ogrod_Balwan", new Color(0.95f, 0.97f, 1f), 0f, 0.2f),
        ("Ogrod_Renifer_Swietlny", new Color(1f, 0.9f, 0.7f), 2.5f, 0.3f),
        ("Salon_Dekoracja_Stolik", new Color(0.8f, 0.12f, 0.12f), 0f, 0.3f),
        ("Weranda_Choinka_Donica", new Color(0.12f, 0.45f, 0.18f), 0f, 0.1f),
        ("Weranda_Girlanda", new Color(0.12f, 0.42f, 0.16f), 0f, 0.1f),
        ("Weranda_Lampion", new Color(0.15f, 0.15f, 0.17f), 0f, 0.5f),
    };

    static void ModelTweak(GameObject model)
    {
        var plaster = AssetDatabase.LoadAssetAtPath<Material>($"{ModelMatDir}/Tynk_Wewnetrzny.mat");
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.name;
            // pomocnicze obiekty z Blendera (wycinanie otworów itp.) – zostały w eksporcie
            // + lampki na elewacji: po zmianach dachu wisiały w powietrzu
            // + lustro z łazienki na piętrze (zrobiliśmy tam pokój przechodni)
            if (n == "Cube" || n.StartsWith("Cube.") || n.StartsWith("Plane.") || n.StartsWith("Elewacja_Lampki") ||
                n.StartsWith("Lazienka2_"))
            {
                r.gameObject.SetActive(false);
                continue;
            }
            if (n == "Plane" && plaster != null) SetAllMaterials(r, plaster); // sufit nad pokojami na piętrze

            foreach (var (name, color, glow, smooth) in ModelDecorColors)
                if (n.StartsWith(name))
                {
                    SetAllMaterials(r, DecorMaterial("Decor_" + name, color, glow, smooth));
                    if (glow > 0f) r.shadowCastingMode = ShadowCastingMode.Off;
                    break;
                }

            foreach (var m in r.sharedMaterials)
                if (m != null && (m.name == "Szklo_Okienne" || m.name == "Szklo"))
                    r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    static void SetAllMaterials(Renderer r, Material m)
    {
        var mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++) mats[i] = m;
        r.sharedMaterials = mats.Length > 0 ? mats : new[] { m };
    }

    static Material DecorMaterial(string name, Color color, float glow, float smooth)
    {
        EnsureFolder(ModelMatDir);
        string path = $"{ModelMatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smooth);
        if (glow > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * glow);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material GlassMaterial(string name, Color color)
    {
        EnsureFolder(ModelMatDir);
        string path = $"{ModelMatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", 0.95f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetShaderPassEnabled("DepthOnly", false);
        m.SetShaderPassEnabled("ShadowCaster", false);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // =====================================================================
    // MODELE KENNEY
    // =====================================================================

    /// Wstawia model Kenney przeskalowany do rozmiaru (najdłuższy bok w poziomie albo wysokość),
    /// postawiony środkiem podstawy w pos. faceYaw = kierunek, w który mebel jest zwrócony przodem
    /// (0 = +Z, 90 = +X). Meble Kenney mają przód od strony -Z, stąd +180°.
    static GameObject K(string kit, string name, Transform parent, Vector3 pos, float faceYaw, float size,
        bool byHeight = false, bool collider = true)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{KenneyDir}/{kit}/{name}.fbx");
        if (asset == null)
        {
            Debug.LogWarning($"[SantaHeist] Brak modelu {KenneyDir}/{kit}/{name}.fbx");
            return null;
        }

        var holder = new GameObject(name);
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = Vector3.zero;
        holder.transform.localRotation = Quaternion.identity;
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, holder.transform);
        foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

        var b = LocalBounds(holder.transform);
        float cur = byHeight ? b.size.y : Mathf.Max(b.size.x, b.size.z);
        if (cur > 1e-4f) inst.transform.localScale *= size / cur;
        b = LocalBounds(holder.transform);
        inst.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
        b = LocalBounds(holder.transform);

        if (collider)
        {
            var bc = holder.AddComponent<BoxCollider>();
            bc.center = b.center;
            bc.size = b.size;
        }
        holder.transform.localPosition = pos;
        holder.transform.localRotation = Quaternion.Euler(0, faceYaw + 180f, 0);
        return holder;
    }

    // granice wszystkich rendererów w układzie holdera (holder bez obrotu i skali)
    static Bounds LocalBounds(Transform holder)
    {
        var rs = holder.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(Vector3.zero, Vector3.one * 0.1f);
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        b.center -= holder.position;
        return b;
    }

    /// Wierzch obiektu (do stawiania rzeczy na meblach).
    static Vector3 TopOf(GameObject go, Vector3 offset = default)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return new Vector3(go.transform.position.x, b.max.y, go.transform.position.z) + offset;
    }

    // =====================================================================
    // UMEBLOWANIE (zwraca dodatkowe miejsca na łup)
    // =====================================================================
    static List<(Vector3 pos, float rot)> ModelFurnish(Transform house)
    {
        var slots = new List<(Vector3, float)>();
        var f = Group("FurnitureKenney", house);
        const string F = "Furniture", H = "Holiday", C = "Cars";
        float B = Basement;

        // --- piwnica / garaż (x 5,7–9,7, z 0,3–9,7; schody w dół przy x 5,7–6,7, z 6,4–9,4) ---
        var bm = Group("Basement", f);
        K(C, "sedan", bm, new Vector3(8.15f, B, 2.5f), 0, 4.0f);
        K(F, "kitchenFridgeLarge", bm, new Vector3(6.1f, B, 0.85f), 90, 1.75f, byHeight: true);
        var shelf = K(F, "bookcaseOpen", bm, new Vector3(9.45f, B, 6.3f), -90, 1.9f, byHeight: true);
        var bench = K(F, "desk", bm, new Vector3(9.3f, B, 7.75f), -90, 1.4f);
        K(F, "chairDesk", bm, new Vector3(8.75f, B, 7.75f), 90, 0.9f, byHeight: true, collider: false);
        var box1 = K(F, "cardboardBoxClosed", bm, new Vector3(9.35f, B, 9.35f), 0, 0.55f);
        K(F, "cardboardBoxClosed", bm, TopOf(box1), 25, 0.45f);
        K(F, "cardboardBoxOpen", bm, new Vector3(5.98f, B, 3.6f), 10, 0.5f);
        K(H, "sled", bm, new Vector3(6.1f, B, 2.4f), 0, 1.1f);
        K(H, "present-a-cube", bm, new Vector3(5.98f, B, 4.15f), 20, 0.35f, collider: false);
        K(H, "lights-colored", bm, TopOf(shelf, new Vector3(0, 0, 0)), -90, 0.6f, collider: false);
        if (bench != null) slots.Add((TopOf(bench, new Vector3(0, 0, 0.3f)), 90));
        slots.Add((new Vector3(8.6f, B, 6.6f), 30)); // podłoga przy regale

        // --- pokój dziecka ---
        var kid = Group("KidsRoom", f);
        K(F, "bear", kid, new Vector3(6.95f, U, 2.65f), 200, 0.4f, byHeight: true, collider: false);
        K(F, "rugRound", kid, new Vector3(7.9f, U, 2.2f), 0, 1.7f, collider: false);
        var kshelf = K(F, "bookcaseOpenLow", kid, new Vector3(9.45f, U, 1.3f), -90, 1.0f);
        K(F, "lampRoundTable", kid, new Vector3(7.05f, U + 0.56f, 0.45f), 180, 0.35f, byHeight: true, collider: false);
        K(H, "train-locomotive", kid, new Vector3(8.4f, U, 0.75f), 90, 0.45f, collider: false);
        K(H, "train-wagon", kid, new Vector3(8.9f, U, 0.75f), 90, 0.4f, collider: false);
        K(H, "train-tender", kid, new Vector3(8.0f, U, 0.75f), 90, 0.35f, collider: false);
        if (kshelf != null) slots.Add((TopOf(kshelf), -90));

        // --- pokój przechodni na piętrze (między podestem schodów a korytarzem) ---
        // W modelu podest schodów wychodzi prosto do tego pomieszczenia, więc nie robimy tu łazienki.
        var nook = Group("PassageUpper", f);
        K(F, "rugRectangle", nook, new Vector3(8.2f, U, 8.2f), 0, 1.6f, collider: false);
        K(F, "benchCushion", nook, new Vector3(9.45f, U, 8.3f), -90, 1.2f);
        var nshelf = K(F, "bookcaseOpen", nook, new Vector3(8.0f, U, 9.5f), 180, 1.0f);
        K(F, "pottedPlant", nook, new Vector3(9.4f, U, 9.4f), -135, 1.0f, byHeight: true, collider: false);
        if (nshelf != null) slots.Add((TopOf(nshelf), 180));

        // --- korytarz na piętrze ---
        var hall = Group("HallUpper", f);
        K(F, "rugRectangle", hall, new Vector3(8.3f, U, 5.5f), 90, 1.8f, collider: false);
        var side = K(F, "sideTableDrawers", hall, new Vector3(9.45f, U, 4.75f), -90, 0.6f);
        if (side != null)
        {
            K(F, "lampRoundTable", hall, TopOf(side, new Vector3(0, 0, -0.12f)), -90, 0.4f, byHeight: true, collider: false);
            slots.Add((TopOf(side, new Vector3(0, 0, 0.15f)), -90));
        }

        // --- sypialnia rodziców ---
        var master = Group("Master", f);
        K(F, "rugRectangle", master, new Vector3(2.4f, U, 6.0f), 90, 2.2f, collider: false);
        K(F, "loungeChair", master, new Vector3(4.6f, U, 1.0f), -45, 0.9f);
        K(F, "lampRoundFloor", master, new Vector3(5.0f, U, 0.55f), -45, 1.5f, byHeight: true, collider: false);
        K(F, "bookcaseClosedWide", master, new Vector3(5.05f, U, 5.9f), -90, 1.6f);
        K(F, "lampRoundTable", master, new Vector3(1.15f, U + 0.58f, 4.55f), 90, 0.4f, byHeight: true, collider: false);
        // przedmiot nie na szczycie szafy, tylko na szafce nocnej przy łóżku rodzica (lampka odsunięta do rogu)
        slots.Add((new Vector3(1.26f, U + 0.58f, 4.2f), 90));

        // --- parter ---
        var ground = Group("Ground", f);
        K(F, "televisionModern", ground, new Vector3(5.25f, 0.58f, 2.95f), -90, 0.9f, collider: false);
        K(F, "coatRackStanding", ground, new Vector3(5.25f, 0f, 0.5f), 0, 1.7f, byHeight: true, collider: false);

        return slots;
    }

    // =====================================================================
    // ŚWIĄTECZNY WYSTRÓJ W ŚRODKU
    // =====================================================================
    static void ModelChristmasInside(Transform house)
    {
        var g = Group("Christmas", house);
        const string H = "Holiday";

        // kominek: dziadki do orzechów po bokach, wieniec nad półką
        K(H, "nutcracker", g, new Vector3(0.5f, 0f, 2.6f), 90, 0.7f, byHeight: true, collider: false);
        K(H, "nutcracker", g, new Vector3(0.5f, 0f, 4.8f), 90, 0.7f, byHeight: true, collider: false);
        K(H, "wreath-decorated", g, new Vector3(0.36f, 1.75f, 3.7f), 90, 0.6f, collider: false);

        // pod choinką – dodatkowe prezenty (dekoracja, nie łup)
        K(H, "present-a-cube", g, new Vector3(1.75f, 0f, 0.5f), 15, 0.4f, collider: false);
        K(H, "present-b-round", g, new Vector3(0.45f, 0f, 1.85f), -20, 0.4f, collider: false);
        K(H, "present-a-rectangle", g, new Vector3(0.5f, 0f, 2.25f), 70, 0.45f, collider: false);

        // kuchnia: pierniczki na blacie, skarpety-cukierki w jadalni
        K(H, "gingerbread-man", g, new Vector3(0.64f, 0.9f, 6.55f), 90, 0.22f, byHeight: true, collider: false);
        K(H, "gingerbread-woman", g, new Vector3(0.64f, 0.9f, 6.85f), 90, 0.22f, byHeight: true, collider: false);
        K(H, "candy-cane-red", g, new Vector3(8.6f, 0.76f, 2.0f), 0, 0.25f, byHeight: true, collider: false);

        // pokój dziecka i sypialnia
        K(H, "tree-decorated", g, new Vector3(9.3f, U, 2.5f), -90, 1.1f, byHeight: true);
        K(H, "snowflake-a", g, new Vector3(7.6f, U + 2.3f, 0.32f), 0, 0.5f, collider: false);
        K(H, "snowflake-b", g, new Vector3(2.6f, U + 2.0f, 0.32f), 0, 0.5f, collider: false);

        // światełka przy choince w sypialni dziecka
        PointLight("KidsTree", g, new Vector3(9.2f, U + 0.9f, 2.5f), new Color(1f, 0.7f, 0.4f), 0.8f, 3f);

        // dekoracje na pustej ścianie naprzeciwko respa (x ≈ 5.50, Z = 2.0..5.5)
        AddLevel1OppositeWallDecor(g);
    }

    static void AddLevel1OppositeWallDecor(Transform christmasGroup)
    {
        var old = christmasGroup.Find("OppositeWallDecor");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var w = Group("OppositeWallDecor", christmasGroup);
        new GameObject("MinimalLeft_v2").transform.SetParent(w, false);
        const string H = "Holiday", F = "Furniture";

        // Minimalistyczna ozdoba lekko w lewo (+Z) na ścianie naprzeciwko respa (PlayerSpawn patrzy w +X)
        K(H, "wreath-decorated", w, new Vector3(5.48f, 1.85f, 4.75f), -90f, 0.62f, collider: false);
        K(H, "lights-colored", w, new Vector3(5.48f, 2.38f, 4.75f), -90f, 1.15f, collider: false);
        K(F, "pottedPlant", w, new Vector3(5.22f, 0f, 4.75f), -90f, 1.10f, byHeight: true, collider: false);
    }

    [InitializeOnLoad]
    static class Level1WallDecorAutoSync
    {
        const string SyncKey = "SantaHeist_Level1WallDecor_v2";

        static Level1WallDecorAutoSync()
        {
            EditorApplication.delayCall += TryPatchLevel1;
        }

        static void TryPatchLevel1()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string path = $"{HouseDir}/BlenderHouse_01.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return;
            if (prefab.transform.Find("Christmas/OppositeWallDecor/MinimalLeft_v2") != null) return;
            if (SessionState.GetBool(SyncKey, false)) return;

            SessionState.SetBool(SyncKey, true);
            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var christmas = contents.transform.Find("Christmas") ?? Group("Christmas", contents.transform);
                AddLevel1OppositeWallDecor(christmas);
                PrefabUtility.SaveAsPrefabAsset(contents, path);
                Debug.Log("[SantaHeist] Zaktualizowano dekorację na ścianie naprzeciwko respa w BlenderHouse_01.prefab.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
            AssetDatabase.SaveAssets();
        }
    }

    // =====================================================================
    // OGRÓD (w scenie, wspólny dla wszystkich domów)
    // =====================================================================
    static void ModelOutdoor(Transform env)
    {
        // teren: wszędzie na poziomie ogródka (-1,42), tylko podjazd do garażu niżej (-2,65)
        const float t = ModelTerraceTop;
        Box("SnowTerrace_W", env, new Vector3(-27.375f, t - 0.65f, 0f), new Vector3(65.25f, 1.3f, 120f), mSnow, true);
        Box("SnowTerrace_E", env, new Vector3(35.125f, t - 0.65f, 0f), new Vector3(49.75f, 1.3f, 120f), mSnow, true);
        Box("SnowTerrace_N", env, new Vector3(7.75f, t - 0.65f, 35f), new Vector3(5f, 1.3f, 50f), mSnow, true);

        // jaśniejsza noc
        RenderSettings.ambientLight = new Color(0.2f, 0.22f, 0.3f);
        var moon = env.Find("Moonlight");
        if (moon != null) moon.GetComponent<Light>().intensity = 0.5f;

        var g = Group("Garden", env);
        const string H = "Holiday", C = "Cars";

        // drzewa w śniegu dookoła
        // mieszanka: zielone świerki, ubrane choinki i kilka ośnieżonych
        var trees = new (Vector3 p, string m, float h)[]
        {
            (new Vector3(-3.5f, t, -1.5f), "tree", 4f), (new Vector3(-4.2f, t, 4f), "tree-decorated-snow", 4.5f),
            (new Vector3(-3.3f, t, 9f), "tree-snow-c", 4.5f), (new Vector3(12.8f, t, 2f), "tree-decorated", 4f),
            (new Vector3(13.2f, t, 7.5f), "tree", 5.5f), (new Vector3(2f, t, 13.5f), "tree-decorated-snow", 4f),
            (new Vector3(8f, t, 13.8f), "tree", 5f), (new Vector3(-6.5f, t, -7f), "tree-decorated", 4.5f),
            (new Vector3(-8.5f, t, 1f), "tree", 6f), (new Vector3(14f, t, -4f), "tree-decorated-snow", 4f),
            (new Vector3(-9f, t, 11f), "tree-snow-b", 5.5f), (new Vector3(15f, t, 13f), "tree", 5f),
        };
        // kolorowe prezenty pod drzewami w ogrodzie
        var gifts = new[] { "present-a-cube", "present-b-round", "present-a-rectangle", "present-b-cube" };
        for (int i = 0; i < trees.Length; i += 2)
        {
            var (p, _, _) = trees[i];
            K(H, gifts[i / 2 % gifts.Length], g, p + new Vector3(0.9f, 0f, -0.7f), i * 40f, 0.5f, collider: false);
            K(H, gifts[(i / 2 + 1) % gifts.Length], g, p + new Vector3(-0.6f, 0f, -0.9f), i * 25f, 0.4f, collider: false);
        }
        foreach (var (p, m, h) in trees) K(H, m, g, p, p.x * 37f % 360f, h, byHeight: true);

        // przed werandą: ubrana choinka, sanie Mikołaja z reniferami, lampiony, laski cukrowe
        K(H, "tree-decorated-snow", g, new Vector3(-1.6f, t, -1.6f), 0, 2.6f, byHeight: true);
        PointLight("YardTree", g, new Vector3(-1.6f, t + 1.6f, -1.6f), new Color(1f, 0.7f, 0.35f), 1.5f, 4f);
        K(H, "sled-long", g, new Vector3(-0.8f, t, -6.4f), 90, 1.8f);
        K(H, "reindeer", g, new Vector3(1.3f, t, -6.4f), 90, 1.2f, byHeight: true);
        K(H, "reindeer", g, new Vector3(2.5f, t, -6.4f), 90, 1.2f, byHeight: true);
        K(H, "present-b-cube", g, new Vector3(-0.9f, t + 0.25f, -6.4f), 30, 0.4f, collider: false);
        K(H, "snowman-hat", g, new Vector3(-2.6f, t, -4.2f), 45, 1.4f, byHeight: true);
        foreach (var x in new[] { 1.0f, 3.4f })
        {
            K(H, "lantern", g, new Vector3(x, t, -5.0f), 0, 0.6f, byHeight: true);
            PointLight("Lantern", g, new Vector3(x, t + 0.45f, -5.0f), new Color(1f, 0.75f, 0.4f), 1.2f, 4f);
            K(H, "candy-cane-red", g, new Vector3(x + (x < 2f ? 0.15f : -0.15f), t, -4.35f), 0, 0.9f, byHeight: true);
        }
        K(H, "snow-pile", g, new Vector3(-2f, t, -8f), 0, 1.5f, collider: false);
        K(H, "snow-pile", g, new Vector3(4.6f, t, -8.5f), 60, 1.2f, collider: false);
        K(H, "rocks-medium", g, new Vector3(-5f, t, -3f), 20, 1.0f);

        // drugi samochód na podjeździe
        K(C, "suv", g, new Vector3(7.8f, -2.6f, -3.0f), 0, 4.4f);

        // kolorowe światełka pod daszkiem werandy
        var cols = new[] { new Color(1f, 0.3f, 0.25f), new Color(0.35f, 1f, 0.45f), new Color(1f, 0.8f, 0.35f) };
        for (int i = 0; i < 3; i++)
            PointLight("Porch", g, new Vector3(1f + i * 1.8f, 2.4f, -2.4f), cols[i], 1.2f, 3.5f);

        // płot z przodu (od lewej do murku przy podjeździe)
        for (float x = -9f; x < 4.2f; x += 1.6f) K(H, "cabin-fence", g, new Vector3(x + 0.8f, t, -9.5f), 0, 1.6f);
    }

    // =====================================================================
    // WYGENEROWANE SIATKI (Art/Models/House/Generated/ModelGenerated.asset)
    // =====================================================================
    const string ModelGenPath = ModelMeshDir + "/ModelGenerated.asset";
    static float modelMetersPerUv;
    static Dictionary<Mesh, Mesh> doubledMeshes;
    static Dictionary<string, Mesh> boxMeshes;

    static string genPath = ModelGenPath; // kontener na wygenerowane siatki (Blender House albo nowy dom)

    static void ResetModelGenerated() => ResetGenerated(ModelMeshDir, ModelGenPath);

    static void ResetGenerated(string dir, string path)
    {
        EnsureFolder(dir);
        AssetDatabase.DeleteAsset(ModelMeshDir + "/02_Sciany_Dzialowe_Parter_Tynk_Cut.asset"); // stara wersja
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(path) }, path);
        genPath = path;
        doubledMeshes = new Dictionary<Mesh, Mesh>();
        boxMeshes = new Dictionary<string, Mesh>();
    }

    /// Kopia siatki z trójkątami w obie strony (do MeshCollidera).
    static Mesh DoubleSidedMesh(Mesh src)
    {
        if (doubledMeshes == null || !src.isReadable) return src;
        if (doubledMeshes.TryGetValue(src, out var done)) return done;
        var t = src.triangles;
        var both = new int[t.Length * 2];
        for (int i = 0; i < t.Length; i += 3)
        {
            both[i] = t[i];
            both[i + 1] = t[i + 1];
            both[i + 2] = t[i + 2];
            both[t.Length + i] = t[i];
            both[t.Length + i + 1] = t[i + 2];
            both[t.Length + i + 2] = t[i + 1];
        }
        var m = new Mesh { name = src.name + "_Collider" };
        if (src.vertexCount > 65000) m.indexFormat = IndexFormat.UInt32;
        m.vertices = src.vertices;
        m.triangles = both;
        m.RecalculateBounds();
        AssetDatabase.AddObjectToAsset(m, genPath);
        doubledMeshes[src] = m;
        return m;
    }

    /// Prostopadłościan od min do max (współrzędne domu) z UV w skali świata –
    /// pasuje do materiałów modelu (ten sam tiling co ściany z Blendera). Z BoxColliderem.
    static GameObject WorldBox(string name, Transform parent, Vector3 min, Vector3 max, Material mat)
    {
        var size = max - min;
        var center = (min + max) / 2f;
        string key = $"{center}{size}";
        if (!boxMeshes.TryGetValue(key, out var mesh))
        {
            float k = modelMetersPerUv > 0f ? 1f / modelMetersPerUv : 0.5f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var norms = new List<Vector3>();
            var tris = new List<int>();
            var h = size / 2f;
            void Face(Vector3 n, Vector3 u, Vector3 v)
            {
                int start = verts.Count;
                Vector3 c = Vector3.Scale(n, h);
                Vector3 du = Vector3.Scale(u, h), dv = Vector3.Scale(v, h);
                var corners = new[] { c - du - dv, c + du - dv, c + du + dv, c - du + dv };
                foreach (var p in corners)
                {
                    verts.Add(p);
                    norms.Add(n);
                    var w = p + center; // UV z pozycji w domu
                    uvs.Add(new Vector2(Vector3.Dot(w, u), Vector3.Dot(w, v)) * k);
                }
                tris.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }
            Face(Vector3.right, Vector3.forward, Vector3.up);
            Face(Vector3.left, Vector3.back, Vector3.up);
            Face(Vector3.forward, Vector3.left, Vector3.up);
            Face(Vector3.back, Vector3.right, Vector3.up);
            Face(Vector3.up, Vector3.right, Vector3.forward);
            Face(Vector3.down, Vector3.left, Vector3.forward);
            mesh = new Mesh { name = "Box_" + name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(mesh, genPath);
            boxMeshes[key] = mesh;
        }

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.AddComponent<BoxCollider>().size = size;
        return go;
    }

    static void ColliderOnly(string name, Transform parent, Vector3 min, Vector3 max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = (min + max) / 2f;
        go.AddComponent<BoxCollider>().size = max - min;
    }

    // =====================================================================
    // KLATKA SCHODOWA
    // Schody na piętro: x 5,75–6,85, z 4,3→8,1 (15 stopni po 0,2 m). Pod nimi otwór i schody do piwnicy
    // (x 5,7–6,7, z 4,32–10, wyjście u góry przy z ≈ 9,2). Domykamy klatkę, żeby nie dało się spaść.
    // =====================================================================
    static void ModelStairwell(Transform house)
    {
        var g = Group("Stairwell", house);
        var plaster = AssetDatabase.LoadAssetAtPath<Material>($"{ModelMatDir}/Tynk_Wewnetrzny.mat");

        // kolizje ściany działowej parteru (z modelu, część po części) – bez nadproża nad pierwszymi stopniami
        var parts = new (float x0, float x1, float z0, float z1, float y0, float y1)[]
        {
            (5.53f, 5.68f, 0.30f, 1.50f, 0f, 2.8f), (5.53f, 5.68f, 1.50f, 2.60f, 2.1f, 2.8f),
            (5.53f, 5.68f, 2.60f, 4.20f, 0f, 2.8f), (5.53f, 5.68f, 4.20f, 9.59f, 2.3f, 2.8f),
            (5.53f, 5.68f, 9.59f, 9.70f, 0f, 2.8f), (5.60f, 5.67f, 4.12f, 4.28f, 0f, 2.8f),
            (6.90f, 7.89f, 4.12f, 4.28f, 2.1f, 2.8f), (7.89f, 9.70f, 4.12f, 4.28f, 0f, 2.8f),
            (6.93f, 7.30f, 6.12f, 9.70f, 0f, 2.8f), (7.30f, 8.10f, 6.12f, 6.28f, 2.1f, 2.8f),
            (8.10f, 9.70f, 6.12f, 6.28f, 0f, 2.8f),
        };
        for (int i = 0; i < parts.Length; i++)
        {
            var p = parts[i];
            ColliderOnly("WallCollider_" + i, g, new Vector3(p.x0, p.y0, p.z0), new Vector3(p.x1, p.y1, p.z1));
        }

        // ściana od strony salonu/kuchni (pod nadprożem modelu) – zostawiamy wejście do piwnicy z kuchni (z 8,7–9,6)
        WorldBox("StairWall_Living", g, new Vector3(5.53f, 0f, 4.2f), new Vector3(5.68f, 2.3f, 8.7f), plaster);

        // ścianka pod schodami od strony gabinetu (zamyka otwór do piwnicy aż pod stopnie)
        for (int i = 1; i <= 7; i++)
        {
            float z0 = 4.3f + 0.2533f * i, z1 = z0 + 0.2533f;
            WorldBox("StairWall_Office_" + i, g, new Vector3(6.70f, 0f, z0), new Vector3(6.78f, 0.2f * i, z1), plaster);
        }
    }
}
