using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SantaHeist
{
    /// Tworzy zimową panoramę 360° widoczną przez wszystkie okna (nocne niebo z księżycem, gwiazdami i zorzą,
    /// ośnieżone wzgórza i góry, przytulne domki sąsiadów z ciepłymi oknami i dymem z kominów, latarnie, las świerków)
    /// oraz system padającego śniegu wyłącznie na zewnątrz – z podwójną ochroną (strefy emisji + przycinanie w LateUpdate),
    /// dzięki czemu żaden płatek śniegu nigdy nie wpadnie do wnętrza domu.
    public class WinterWindowScenery : MonoBehaviour
    {
        GameObject root;
        Bounds houseBounds;
        Vector3 exclMin;
        Vector3 exclMax;
        float groundY;
        bool built;
        bool fogAppliedAfterCutscene;

        readonly List<ParticleSystem> snowSystems = new List<ParticleSystem>();
        readonly List<Object> createdAssets = new List<Object>();
        readonly List<Light> twinkleLights = new List<Light>();
        readonly List<float> twinkleBase = new List<float>();
        readonly List<GameObject> hiddenGardenObjects = new List<GameObject>();

        ParticleSystem.Particle[] particleBuffer = new ParticleSystem.Particle[2048];
        Material sharedSnowMat;
        Material sharedSmokeMat;
        Texture2D snowflakeTex;
        Texture2D softSmokeTex;

        // Wspólne materiały proceduralnej scenerii
        Material matSnowHill;
        Material matMountainRock;
        Material matMountainSnow;
        Material matPineDark;
        Material matPineMid;
        Material matTrunk;
        Material matRoofSnow;
        Material matTimberDark;
        Material matChimneyBrick;
        Material matIron;
        Material matWarmWindow;
        Material matWarmWindowSoft;
        Material matLampGlow;
        Material matLampHalo;
        Material[] matWallPalette;
        Material[] matFairyLights;

        static readonly Color WinterFogColor = new Color(0.055f, 0.105f, 0.21f, 1f);
        const float WinterFogDensity = 0.0095f;

        /// Wywoływane przez GameManager po załadowaniu wariantu domu.
        public void ConfigureForHouse(Transform houseRoot)
        {
            Bounds newBounds = ComputeHouseBounds(houseRoot);
            float newGroundY = DetectGroundY(newBounds);

            // Jeśli sceneria jest już zbudowana dla niemal identycznej bryły domu, zaktualizuj tylko strefę wykluczenia.
            if (built && root != null &&
                Vector3.Distance(newBounds.center, houseBounds.center) < 0.75f &&
                Vector3.Distance(newBounds.size, houseBounds.size) < 0.75f &&
                Mathf.Abs(newGroundY - groundY) < 0.25f)
            {
                houseBounds = newBounds;
                groundY = newGroundY;
                UpdateExclusionBounds();
                SyncGardenClearance();
                ApplyAtmosphere();
                return;
            }

            ClearBuilt();

            houseBounds = newBounds;
            groundY = newGroundY;
            UpdateExclusionBounds();
            SyncGardenClearance();

            root = new GameObject("WinterWindowScenery");
            root.transform.SetParent(transform, false);

            EnsureMaterials();
            BuildSkyDome();
            BuildHorizonSnow();
            BuildHillsAndMountains();
            BuildNeighborhoodAndForest();
            BuildOutdoorSnow();
            CullIndoorSnow();
            ApplyAtmosphere();

            built = true;
            fogAppliedAfterCutscene = false;
            SyncCutsceneVisibility();
        }

        void Update()
        {
            if (!built || root == null) return;

            SyncCutsceneVisibility();
            if (!root.activeSelf) return;

            // Delikatne migotanie ciepłych latarni
            float t = Time.time;
            for (int i = 0; i < twinkleLights.Count; i++)
            {
                var l = twinkleLights[i];
                if (l == null) continue;
                float wave = 0.92f + 0.08f * Mathf.Sin(t * (2.1f + i * 0.63f) + i * 1.7f);
                l.intensity = twinkleBase[i] * wave;
            }
        }

        void LateUpdate()
        {
            if (!built || root == null || !root.activeSelf || snowSystems.Count == 0) return;
            CullIndoorSnow();
        }

        void CullIndoorSnow()
        {
            // Twarda ochrona per-klatka: jeśli wiatr zniesie jakikolwiek płatek w pobliże ścian/okien/dachu domu,
            // natychmiast go usuwamy zanim choćby dotknie szyby.
            float minX = exclMin.x, maxX = exclMax.x;
            float minZ = exclMin.z, maxZ = exclMax.z;
            float maxY = exclMax.y;
            float floorCut = groundY - 0.15f;

            for (int s = 0; s < snowSystems.Count; s++)
            {
                var ps = snowSystems[s];
                if (ps == null) continue;
                int count = ps.particleCount;
                if (count <= 0) continue;

                if (particleBuffer.Length < count)
                    particleBuffer = new ParticleSystem.Particle[Mathf.NextPowerOfTwo(count)];

                int read = ps.GetParticles(particleBuffer, count);
                bool modified = false;

                for (int i = 0; i < read; i++)
                {
                    Vector3 p = particleBuffer[i].position;
                    bool insideHouse = p.x >= minX && p.x <= maxX &&
                                       p.z >= minZ && p.z <= maxZ &&
                                       p.y <= maxY;
                    if (insideHouse || p.y < floorCut)
                    {
                        particleBuffer[i].remainingLifetime = 0f;
                        modified = true;
                    }
                }

                if (modified) ps.SetParticles(particleBuffer, read);
            }
        }

        void OnDestroy() => ClearBuilt();

        void SyncCutsceneVisibility()
        {
            bool inCutscene = GameManager.I != null && GameManager.I.State == GameState.Cutscene;
            if (root != null && root.activeSelf == inCutscene)
                root.SetActive(!inCutscene);

            if (!inCutscene && !fogAppliedAfterCutscene)
            {
                ApplyAtmosphere();
                fogAppliedAfterCutscene = true;
            }
            else if (inCutscene)
            {
                fogAppliedAfterCutscene = false;
            }
        }

        void ApplyAtmosphere()
        {
            if (GameManager.I != null && GameManager.I.State == GameState.Cutscene) return;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = WinterFogColor;
            RenderSettings.fogDensity = WinterFogDensity;
        }

        void UpdateExclusionBounds()
        {
            // Margines 0.90 m na zewnątrz bryły domu (okna, okapy, weranda) – zero płatków w środku.
            const float padXZ = 0.90f;
            exclMin = new Vector3(houseBounds.min.x - padXZ, houseBounds.min.y - 3f, houseBounds.min.z - padXZ);
            exclMax = new Vector3(houseBounds.max.x + padXZ, houseBounds.max.y + 1.8f, houseBounds.max.z + padXZ);
        }

        void SyncGardenClearance()
        {
            // Przywróć wcześniej ukryte elementy ogrodu (np. przy restarcie gry do Domu 1)
            for (int i = 0; i < hiddenGardenObjects.Count; i++)
                if (hiddenGardenObjects[i] != null) hiddenGardenObjects[i].SetActive(true);
            hiddenGardenObjects.Clear();

            var garden = GameObject.Find("Environment/Garden") ?? GameObject.Find("Garden");
            if (garden == null) return;

            // Ukryj drzewa/ozdoby ogrodu kolidujące z większą bryłą domu (np. garaż w Domu 2: X 11..15.6)
            float minX = houseBounds.min.x - 0.35f, maxX = houseBounds.max.x + 0.35f;
            float minZ = houseBounds.min.z - 0.35f, maxZ = houseBounds.max.z + 0.35f;
            foreach (Transform child in garden.transform)
            {
                if (!child.gameObject.activeSelf) continue;
                Vector3 p = child.position;
                if (p.x >= minX && p.x <= maxX && p.z >= minZ && p.z <= maxZ)
                {
                    child.gameObject.SetActive(false);
                    hiddenGardenObjects.Add(child.gameObject);
                }
            }
        }

        static Bounds ComputeHouseBounds(Transform houseRoot)
        {
            if (houseRoot != null)
            {
                var renderers = houseRoot.GetComponentsInChildren<MeshRenderer>(false);
                bool hasAny = false;
                Bounds b = default;
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null || !r.enabled) continue;
                    if (r.bounds.size.sqrMagnitude < 1e-6f) continue;
                    if (!hasAny) { b = r.bounds; hasAny = true; }
                    else b.Encapsulate(r.bounds);
                }
                if (hasAny) return b;
            }
            return new Bounds(new Vector3(5f, 2.5f, 5f), new Vector3(11f, 9f, 13f));
        }

        static float DetectGroundY(Bounds house)
        {
            var terrace = GameObject.Find("SnowTerrace_W");
            if (terrace != null && terrace.TryGetComponent<Renderer>(out var tr))
                return tr.bounds.max.y;

            var ground = GameObject.Find("SnowGround");
            if (ground != null && ground.TryGetComponent<Renderer>(out var gr))
                return gr.bounds.max.y;

            return Mathf.Clamp(house.min.y, -2.5f, 0f);
        }

        void ClearBuilt()
        {
            snowSystems.Clear();
            twinkleLights.Clear();
            twinkleBase.Clear();

            if (root != null)
            {
                Destroy(root);
                root = null;
            }

            for (int i = 0; i < createdAssets.Count; i++)
                if (createdAssets[i] != null) Destroy(createdAssets[i]);
            createdAssets.Clear();

            cachedConeMesh = null;
            built = false;
        }

        // =====================================================================
        // MATERIAŁY I TEKSTURY PROCEDURALNE
        // =====================================================================

        void EnsureMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? lit;

            matSnowHill = MakeLit(lit, "Scenery_SnowHill", new Color(0.76f, 0.84f, 0.96f), 0.14f);
            matMountainRock = MakeLit(lit, "Scenery_MountainRock", new Color(0.14f, 0.20f, 0.32f), 0.08f);
            matMountainSnow = MakeLit(lit, "Scenery_MountainSnow", new Color(0.70f, 0.80f, 0.95f), 0.12f);
            matPineDark = MakeLit(lit, "Scenery_PineDark", new Color(0.08f, 0.22f, 0.14f), 0.08f);
            matPineMid = MakeLit(lit, "Scenery_PineMid", new Color(0.11f, 0.29f, 0.17f), 0.10f);
            matTrunk = MakeLit(lit, "Scenery_Trunk", new Color(0.24f, 0.15f, 0.09f), 0.05f);
            matRoofSnow = MakeLit(lit, "Scenery_RoofSnow", new Color(0.86f, 0.91f, 0.98f), 0.18f);
            matTimberDark = MakeLit(lit, "Scenery_TimberDark", new Color(0.22f, 0.14f, 0.09f), 0.12f);
            matChimneyBrick = MakeLit(lit, "Scenery_ChimneyBrick", new Color(0.42f, 0.18f, 0.14f), 0.08f);
            matIron = MakeLit(lit, "Scenery_Iron", new Color(0.10f, 0.12f, 0.15f), 0.55f);

            matWarmWindow = MakeEmissive(lit, "Scenery_WarmWindow", new Color(1.0f, 0.84f, 0.46f), 2.4f);
            matWarmWindowSoft = MakeEmissive(lit, "Scenery_WarmWindowSoft", new Color(1.0f, 0.76f, 0.38f), 1.75f);
            matLampGlow = MakeEmissive(lit, "Scenery_LampGlow", new Color(1.0f, 0.86f, 0.52f), 3.4f);

            matWallPalette = new[]
            {
                MakeLit(lit, "Scenery_WallCream", new Color(0.76f, 0.70f, 0.60f), 0.10f),
                MakeLit(lit, "Scenery_WallNordicRed", new Color(0.54f, 0.19f, 0.17f), 0.10f),
                MakeLit(lit, "Scenery_WallSlateBlue", new Color(0.32f, 0.42f, 0.54f), 0.12f),
                MakeLit(lit, "Scenery_WallWarmWood", new Color(0.52f, 0.36f, 0.23f), 0.10f),
            };

            matFairyLights = new[]
            {
                MakeEmissive(lit, "Scenery_FairyGold", new Color(1.0f, 0.82f, 0.32f), 3.0f),
                MakeEmissive(lit, "Scenery_FairyRed", new Color(1.0f, 0.25f, 0.22f), 2.8f),
                MakeEmissive(lit, "Scenery_FairyGreen", new Color(0.24f, 0.92f, 0.44f), 2.6f),
                MakeEmissive(lit, "Scenery_FairyIce", new Color(0.45f, 0.85f, 1.0f), 2.6f),
            };

            snowflakeTex = CreateSoftDiscTexture("SnowflakeTex", 64, 0.32f, 2.2f);
            softSmokeTex = CreateSoftDiscTexture("ChimneySmokeTex", 64, 0.08f, 1.55f);

            sharedSnowMat = CreateParticleMat("Scenery_SnowParticleMat", snowflakeTex, new Color(0.95f, 0.98f, 1.0f, 0.92f));
            sharedSmokeMat = CreateParticleMat("Scenery_SmokeParticleMat", softSmokeTex, new Color(0.76f, 0.83f, 0.94f, 0.24f));

            // Miękka poświata (halo) dla latarni ulicznych
            matLampHalo = new Material(unlit) { name = "Scenery_LampHalo" };
            matLampHalo.SetFloat("_Surface", 1f);
            matLampHalo.SetFloat("_Blend", 0f);
            matLampHalo.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            matLampHalo.SetFloat("_DstBlend", (float)BlendMode.One);
            matLampHalo.SetFloat("_ZWrite", 0f);
            matLampHalo.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            matLampHalo.renderQueue = (int)RenderQueue.Transparent + 10;
            matLampHalo.SetTexture("_BaseMap", softSmokeTex);
            matLampHalo.SetColor("_BaseColor", new Color(1.0f, 0.80f, 0.42f, 0.32f));
            createdAssets.Add(matLampHalo);
        }

        Material MakeLit(Shader shader, string matName, Color color, float smoothness)
        {
            var m = new Material(shader) { name = matName };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            createdAssets.Add(m);
            return m;
        }

        Material MakeEmissive(Shader shader, string matName, Color color, float intensity)
        {
            var m = new Material(shader) { name = matName };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.35f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            createdAssets.Add(m);
            return m;
        }

        Material CreateParticleMat(string matName, Texture2D tex, Color tint)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                       ?? Shader.Find("Particles/Standard Unlit")
                       ?? Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(s) { name = matName };
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent + 20;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            createdAssets.Add(m);
            return m;
        }

        Texture2D CreateSoftDiscTexture(string texName, int size, float coreRadius, float falloffPow)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = texName,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float half = (size - 1) * 0.5f;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = r >= 1f ? 0f : Mathf.Pow(1f - Mathf.InverseLerp(coreRadius, 1f, r), falloffPow);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            createdAssets.Add(tex);
            return tex;
        }

        // =====================================================================
        // 1. NOCNE NIEBO Z KSIĘŻYCEM, GWIAZDAMI I ZORZĄ POLARNĄ
        // =====================================================================

        void BuildSkyDome()
        {
            Shader skyShader = Resources.Load<Shader>("Shaders/WinterNightSky")
                               ?? Shader.Find("SantaHeist/WinterNightSky");
            if (skyShader == null) return;

            var mat = new Material(skyShader) { name = "WinterNightSky_Mat" };
            // Księżyc widoczny nisko nad horyzontem (ok. 19° wysokości), dobrze kadrowany przez okna parteru i piętra
            Vector3 moonDir = new Vector3(-0.46f, 0.31f, 0.83f).normalized;
            mat.SetVector("_MoonDir", new Vector4(moonDir.x, moonDir.y, moonDir.z, 0f));
            mat.SetFloat("_AuroraStrength", 0.78f);
            mat.SetFloat("_StarStrength", 1.05f);
            createdAssets.Add(mat);

            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "WinterSkyDome";
            dome.transform.SetParent(root.transform, false);
            // Promień 94 m (sięga do y ≈ -95 m, bezpiecznie powyżej OpeningCutscene na y = -120 m)
            dome.transform.position = new Vector3(houseBounds.center.x, groundY + 2f, houseBounds.center.z);
            dome.transform.localScale = Vector3.one * 188f;
            Destroy(dome.GetComponent<Collider>());

            var mr = dome.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        // =====================================================================
        // 2. HORYZONT ŚNIEŻNY, FALUJĄCE WZGÓRZA I GÓRY ALPEJSKIE
        // =====================================================================

        void BuildHorizonSnow()
        {
            // Szeroki pierścień śnieżny pod horyzontem, lekko poniżej SnowTerrace, żeby nie było z-fightingu
            var disc = new GameObject("SnowHorizonPlane");
            disc.transform.SetParent(root.transform, false);
            disc.transform.position = new Vector3(houseBounds.center.x, groundY - 0.14f, houseBounds.center.z);

            var mesh = BuildRingMesh("SnowHorizonMesh", 28f, 94f, 48, 0f, 0f, _ => 0f);
            AddStaticMesh(disc, mesh, matSnowHill, false);
        }

        void BuildHillsAndMountains()
        {
            var terrainGroup = new GameObject("WinterTerrain").transform;
            terrainGroup.SetParent(root.transform, false);
            terrainGroup.position = new Vector3(houseBounds.center.x, groundY - 0.12f, houseBounds.center.z);

            // A) Łagodne, ośnieżone pagórki (r = 34..58 m, wysokość 1.6..5.2 m)
            var hillsGo = new GameObject("RollingSnowHills");
            hillsGo.transform.SetParent(terrainGroup, false);
            var hillsMesh = BuildRidgeBandMesh("RollingHillsMesh", 33f, 46f, 60f, 72,
                a => 2.1f + 1.4f * Mathf.Sin(a * 3f + 0.6f) + 0.9f * Mathf.Cos(a * 5f - 1.2f) + 0.55f * Mathf.Sin(a * 9f + 2.1f));
            AddStaticMesh(hillsGo, hillsMesh, matSnowHill, false);

            // B) Odległe pasmo alpejskich szczytów (r = 56..86 m, wysokość 10..23 m) – baza skalno-leśna + białe czapy
            var mtnBaseGo = new GameObject("AlpineMountains_Base");
            mtnBaseGo.transform.SetParent(terrainGroup, false);
            var mtnBaseMesh = BuildMountainRingMesh("AlpineBaseMesh", 55f, 71f, 88f, 96, false);
            AddStaticMesh(mtnBaseGo, mtnBaseMesh, matMountainRock, false);

            var mtnSnowGo = new GameObject("AlpineMountains_SnowCaps");
            mtnSnowGo.transform.SetParent(terrainGroup, false);
            var mtnSnowMesh = BuildMountainRingMesh("AlpineCapsMesh", 55f, 71f, 88f, 96, true);
            AddStaticMesh(mtnSnowGo, mtnSnowMesh, matMountainSnow, false);
        }

        float SampleMountainHeight(float angle)
        {
            float p1 = Mathf.Abs(Mathf.Sin(angle * 4.0f + 0.4f));
            float p2 = Mathf.Abs(Mathf.Sin(angle * 7.0f - 1.1f));
            float p3 = Mathf.Abs(Mathf.Cos(angle * 11.0f + 2.3f));
            return 8.5f + Mathf.Pow(p1, 1.35f) * 9.5f + Mathf.Pow(p2, 1.8f) * 5.2f + p3 * 2.4f;
        }

        Mesh BuildRingMesh(string meshName, float rInner, float rOuter, int segs, float yInner, float yOuter, System.Func<float, float> hFn)
        {
            var verts = new Vector3[(segs + 1) * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float a = (float)i / segs * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                float h = hFn != null ? hFn(a) : 0f;
                verts[i * 2] = new Vector3(c * rInner, yInner, s * rInner);
                verts[i * 2 + 1] = new Vector3(c * rOuter, yOuter + h, s * rOuter);
            }
            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int i0 = i * 2, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3;
                // Widoczne od góry (+Y) w lewoskrętnym układzie Unity
                tris[ti++] = i0; tris[ti++] = i3; tris[ti++] = i1;
                tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i3;
            }
            return FinalizeMesh(meshName, verts, tris);
        }

        Mesh BuildRidgeBandMesh(string meshName, float rInner, float rMid, float rOuter, int segs, System.Func<float, float> ridgeHeight)
        {
            var verts = new Vector3[(segs + 1) * 3];
            var tris = new int[segs * 12];
            for (int i = 0; i <= segs; i++)
            {
                float a = (float)i / segs * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                float h = ridgeHeight(a);
                verts[i * 3] = new Vector3(c * rInner, -0.35f, s * rInner);
                verts[i * 3 + 1] = new Vector3(c * rMid, h, s * rMid);
                verts[i * 3 + 2] = new Vector3(c * rOuter, -0.5f, s * rOuter);
            }
            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int a0 = i * 3, a1 = a0 + 1, a2 = a0 + 2;
                int b0 = a0 + 3, b1 = a0 + 4, b2 = a0 + 5;
                // Skłon wewnętrzny (normalna do środka i w górę – widoczny z okien domu)
                tris[ti++] = a0; tris[ti++] = b1; tris[ti++] = a1;
                tris[ti++] = a0; tris[ti++] = b0; tris[ti++] = b1;
                // Skłon zewnętrzny (normalna na zewnątrz i w górę)
                tris[ti++] = a1; tris[ti++] = b2; tris[ti++] = a2;
                tris[ti++] = a1; tris[ti++] = b1; tris[ti++] = b2;
            }
            return FinalizeMesh(meshName, verts, tris);
        }

        Mesh BuildMountainRingMesh(string meshName, float rInner, float rPeak, float rOuter, int segs, bool snowCapOnly)
        {
            var verts = new Vector3[(segs + 1) * 3];
            var tris = new int[segs * 12];
            for (int i = 0; i <= segs; i++)
            {
                float a = (float)i / segs * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                float h = SampleMountainHeight(a);
                float rJitter = Mathf.Sin(a * 6f + 1.3f) * 3.5f;

                if (!snowCapOnly)
                {
                    verts[i * 3] = new Vector3(c * rInner, -1.0f, s * rInner);
                    verts[i * 3 + 1] = new Vector3(c * (rPeak + rJitter), h * 0.96f, s * (rPeak + rJitter));
                    verts[i * 3 + 2] = new Vector3(c * rOuter, -1.0f, s * rOuter);
                }
                else
                {
                    // Biała czapa śnieżna pokrywająca górne 45% każdego szczytu (lekko wysunięta ku środkowi)
                    float snowLine = Mathf.Lerp(h * 0.50f, h * 0.62f, 0.5f + 0.5f * Mathf.Sin(a * 13f));
                    float rSnowIn = Mathf.Lerp(rInner, rPeak + rJitter, 0.54f) - 0.18f;
                    float rSnowOut = Mathf.Lerp(rOuter, rPeak + rJitter, 0.54f);
                    verts[i * 3] = new Vector3(c * rSnowIn, snowLine, s * rSnowIn);
                    verts[i * 3 + 1] = new Vector3(c * (rPeak + rJitter - 0.12f), h + 0.08f, s * (rPeak + rJitter - 0.12f));
                    verts[i * 3 + 2] = new Vector3(c * rSnowOut, snowLine, s * rSnowOut);
                }
            }
            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int a0 = i * 3, a1 = a0 + 1, a2 = a0 + 2;
                int b0 = a0 + 3, b1 = a0 + 4, b2 = a0 + 5;
                // Skłon wewnętrzny (widoczny z domu)
                tris[ti++] = a0; tris[ti++] = b1; tris[ti++] = a1;
                tris[ti++] = a0; tris[ti++] = b0; tris[ti++] = b1;
                // Skłon zewnętrzny
                tris[ti++] = a1; tris[ti++] = b2; tris[ti++] = a2;
                tris[ti++] = a1; tris[ti++] = b1; tris[ti++] = b2;
            }
            return FinalizeMesh(meshName, verts, tris);
        }

        Mesh FinalizeMesh(string meshName, Vector3[] verts, int[] tris)
        {
            var m = new Mesh { name = meshName };
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            createdAssets.Add(m);
            return m;
        }

        void AddStaticMesh(GameObject go, Mesh mesh, Material mat, bool castShadows)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        // =====================================================================
        // 3. DOMKI SĄSIADÓW, LATARNIE I ŚNIEŻNY LAS ŚWIERKÓW (360°)
        // =====================================================================

        void BuildNeighborhoodAndForest()
        {
            var neighborhood = new GameObject("Neighborhood").transform;
            neighborhood.SetParent(root.transform, false);

            Vector3 center = new Vector3(houseBounds.center.x, groundY, houseBounds.center.z);
            float clearR = Mathf.Max(houseBounds.extents.x, houseBounds.extents.z) + 12.0f;

            var occupied = new List<(Vector2 pos, float r)>();

            // --- 7 przytulnych domków sąsiadów ze świecącymi oknami i dymem z kominów (ze wszystkich stron!) ---
            var cottageDefs = new (float angleDeg, float dist, float scale, int wallIdx, bool withSmoke)[]
            {
                (-128f, clearR + 8.5f, 1.05f, 0, true),   // Południowy-zachód (przez frontowe okna salonu/sypialni)
                (-54f,  clearR + 9.5f, 0.98f, 1, true),   // Południowy-wschód (jadalnia / pokój dziecka)
                (142f,  clearR + 7.5f, 1.08f, 2, true),   // Północny-zachód (kuchnia / tylna sypialnia)
                (44f,   clearR + 8.0f, 1.02f, 3, true),   // Północny-wschód (kuchnia / podest / korytarz)
                (176f,  clearR + 9.0f, 0.94f, 1, false),  // Zachód (okna boczne)
                (-4f,   clearR + 8.5f, 0.96f, 0, false),  // Wschód (gabinet / jadalnia / pokój dziecka)
                (92f,   clearR + 17.0f, 1.15f, 3, true),  // Dalej na północ na wzgórzu (głębia wioski)
            };

            for (int i = 0; i < cottageDefs.Length; i++)
            {
                var def = cottageDefs[i];
                float rad = def.angleDeg * Mathf.Deg2Rad;
                Vector3 pos = center + new Vector3(Mathf.Cos(rad) * def.dist, 0f, Mathf.Sin(rad) * def.dist);
                // Skieruj front domku lekko ku naszemu domowi, żeby z okien było widać ciepłe okna sąsiadów
                Vector3 toHouse = center - pos;
                float yaw = Mathf.Atan2(toHouse.x, toHouse.z) * Mathf.Rad2Deg + ((i % 2 == 0) ? 14f : -16f);
                BuildNeighborCottage(neighborhood, $"NeighborCottage_{i}", pos, yaw, def.scale,
                    matWallPalette[def.wallIdx % matWallPalette.Length], def.withSmoke, i);
                occupied.Add((new Vector2(pos.x, pos.z), 6.5f));
            }

            // --- Latarnie uliczne z ciepłym blaskiem wzdłuż frontowej drogi i bocznych ścieżek ---
            var lampDefs = new (Vector3 offset, bool addPointLight)[]
            {
                (new Vector3(-11.5f, 0f, -(houseBounds.extents.z + 11.2f)), false),
                (new Vector3(-3.5f,  0f, -(houseBounds.extents.z + 11.2f)), true),
                (new Vector3(5.2f,   0f, -(houseBounds.extents.z + 11.2f)), true),
                (new Vector3(13.5f,  0f, -(houseBounds.extents.z + 11.2f)), false),
                (new Vector3(-(houseBounds.extents.x + 12.2f), 0f, 3.5f), false),
                (new Vector3(houseBounds.extents.x + 12.2f,    0f, 2.5f), true),
                (new Vector3(-5.5f,  0f, houseBounds.extents.z + 12.5f), false),
                (new Vector3(6.8f,   0f, houseBounds.extents.z + 12.5f), false),
            };

            for (int i = 0; i < lampDefs.Length; i++)
            {
                Vector3 pos = center + lampDefs[i].offset;
                BuildStreetLamp(neighborhood, $"StreetLamp_{i}", pos, lampDefs[i].addPointLight);
                occupied.Add((new Vector2(pos.x, pos.z), 2.4f));
            }

            // --- Las ośnieżonych świerków otaczający całą posiadłość (poza istniejącym ogrodem) ---
            var forest = new GameObject("WinterPineForest").transform;
            forest.SetParent(neighborhood, false);

            var rng = new System.Random(20261224);
            int placed = 0;
            for (int attempt = 0; attempt < 260 && placed < 72; attempt++)
            {
                float angle = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                // Dwa pierścienie: bliższy (ok. 18–31 m) i dalszy (31–52 m)
                float dist = placed < 34
                    ? Mathf.Lerp(clearR + 0.5f, clearR + 13.5f, (float)rng.NextDouble())
                    : Mathf.Lerp(clearR + 13.5f, clearR + 34.0f, (float)rng.NextDouble());

                Vector3 pos = center + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                var p2 = new Vector2(pos.x, pos.z);

                bool blocked = false;
                for (int j = 0; j < occupied.Count; j++)
                {
                    float minD = occupied[j].r + 2.2f;
                    if ((p2 - occupied[j].pos).sqrMagnitude < minD * minD)
                    {
                        blocked = true;
                        break;
                    }
                }
                if (blocked) continue;

                // Delikatnie dopasuj wysokość podłoża, jeśli drzewo stoi na dalszych pagórkach
                float hillLift = dist > 34f ? Mathf.InverseLerp(34f, 46f, dist) * 1.1f : 0f;
                pos.y = groundY + hillLift;

                float height = Mathf.Lerp(4.8f, 10.2f, (float)rng.NextDouble());
                bool decorated = placed < 10 && rng.NextDouble() < 0.45;
                BuildSnowPine(forest, $"Pine_{placed}", pos, height, (float)rng.NextDouble() * 360f, decorated, rng);
                occupied.Add((p2, 2.0f));
                placed++;
            }
        }

        void BuildNeighborCottage(Transform parent, string name, Vector3 pos, float yaw, float scale,
            Material wallMat, bool withSmoke, int seed)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            g.position = pos;
            g.rotation = Quaternion.Euler(0f, yaw, 0f);
            g.localScale = Vector3.one * scale;

            float w = 6.2f, h = 4.1f, d = 5.0f;

            // Fundament
            NoColPrim(PrimitiveType.Cube, "Foundation", g, new Vector3(0f, 0.25f, 0f), new Vector3(w + 0.2f, 0.5f, d + 0.2f), matTimberDark);
            // Główna bryła domku
            NoColPrim(PrimitiveType.Cube, "Body", g, new Vector3(0f, 0.5f + h * 0.5f, 0f), new Vector3(w, h, d), wallMat);

            // Dwuspadowy ośnieżony dach (dwie nachylone płyty + trójkątne szczyty)
            float roofY = 0.5f + h;
            float slopeLen = 3.55f;
            float roofAngle = 34f;
            var roofL = NoColPrim(PrimitiveType.Cube, "RoofL", g, new Vector3(0f, roofY + 0.92f, -1.32f),
                new Vector3(w + 0.85f, 0.28f, slopeLen), matRoofSnow);
            roofL.transform.localRotation = Quaternion.Euler(-roofAngle, 0f, 0f);

            var roofR = NoColPrim(PrimitiveType.Cube, "RoofR", g, new Vector3(0f, roofY + 0.92f, 1.32f),
                new Vector3(w + 0.85f, 0.28f, slopeLen), matRoofSnow);
            roofR.transform.localRotation = Quaternion.Euler(roofAngle, 0f, 0f);

            // Podbitka ciemna pod śniegiem na dachu
            var underL = NoColPrim(PrimitiveType.Cube, "RoofUnderL", g, new Vector3(0f, roofY + 0.78f, -1.32f),
                new Vector3(w + 0.75f, 0.14f, slopeLen - 0.1f), matTimberDark);
            underL.transform.localRotation = Quaternion.Euler(-roofAngle, 0f, 0f);
            var underR = NoColPrim(PrimitiveType.Cube, "RoofUnderR", g, new Vector3(0f, roofY + 0.78f, 1.32f),
                new Vector3(w + 0.75f, 0.14f, slopeLen - 0.1f), matTimberDark);
            underR.transform.localRotation = Quaternion.Euler(roofAngle, 0f, 0f);

            // Trójkątne ściany szczytowe po bokach dachu
            var gableMesh = BuildGableMesh(d, 1.85f);
            var gableL = new GameObject("GableL");
            gableL.transform.SetParent(g, false);
            gableL.transform.localPosition = new Vector3(-w * 0.5f + 0.02f, roofY, 0f);
            gableL.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            AddStaticMesh(gableL, gableMesh, wallMat, false);

            var gableR = new GameObject("GableR");
            gableR.transform.SetParent(g, false);
            gableR.transform.localPosition = new Vector3(w * 0.5f - 0.02f, roofY, 0f);
            gableR.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            AddStaticMesh(gableR, gableMesh, wallMat, false);

            // Ceglany komin + czapa śnieżna
            Vector3 chimTop = new Vector3(w * 0.28f, roofY + 2.35f, -0.7f);
            NoColPrim(PrimitiveType.Cube, "Chimney", g, new Vector3(chimTop.x, roofY + 1.25f, chimTop.z),
                new Vector3(0.75f, 2.2f, 0.75f), matChimneyBrick);
            NoColPrim(PrimitiveType.Cube, "ChimneyCap", g, chimTop, new Vector3(0.92f, 0.16f, 0.92f), matRoofSnow);

            // Ciepłe świecące okna z ramkami – na froncie (+Z) oraz bokach, widoczne z naszego domu!
            float frontZ = d * 0.5f + 0.03f;
            AddGlowingWindow(g, new Vector3(-1.75f, 1.75f, frontZ), 0f, 1.15f, 1.25f, matWarmWindow);
            AddGlowingWindow(g, new Vector3(1.75f, 1.75f, frontZ), 0f, 1.15f, 1.25f, matWarmWindow);
            AddGlowingWindow(g, new Vector3(-1.55f, 3.45f, frontZ), 0f, 0.95f, 1.05f, matWarmWindowSoft);
            AddGlowingWindow(g, new Vector3(1.55f, 3.45f, frontZ), 0f, 0.95f, 1.05f, matWarmWindowSoft);

            // Okna boczne, żeby domek pod kątem też świecił przytulnie
            float sideX = w * 0.5f + 0.03f;
            AddGlowingWindow(g, new Vector3(sideX, 1.85f, 0.5f), 90f, 1.05f, 1.15f, matWarmWindowSoft);
            AddGlowingWindow(g, new Vector3(-sideX, 1.85f, 0.5f), -90f, 1.05f, 1.15f, matWarmWindowSoft);

            // Drzwi + mały daszek wejściowy z ciepłą lampką
            NoColPrim(PrimitiveType.Cube, "Door", g, new Vector3(0f, 1.45f, frontZ - 0.01f), new Vector3(1.0f, 1.9f, 0.08f), matTimberDark);
            NoColPrim(PrimitiveType.Cube, "PorchRoof", g, new Vector3(0f, 2.55f, frontZ + 0.42f), new Vector3(1.65f, 0.14f, 0.95f), matRoofSnow);
            NoColPrim(PrimitiveType.Sphere, "PorchBulb", g, new Vector3(0f, 2.38f, frontZ + 0.35f), Vector3.one * 0.18f, matLampGlow);

            // Świąteczne kolorowe lampki wzdłuż okapu dachu
            for (int b = 0; b < 9; b++)
            {
                float bx = Mathf.Lerp(-w * 0.48f, w * 0.48f, b / 8f);
                var bulbMat = matFairyLights[(b + seed) % matFairyLights.Length];
                NoColPrim(PrimitiveType.Sphere, "EaveBulb", g, new Vector3(bx, roofY - 0.05f, frontZ + 0.32f),
                    Vector3.one * 0.15f, bulbMat);
            }

            // Delikatny dym unoszący się z komina sąsiada
            if (withSmoke)
                AddCottageSmoke(g, chimTop + new Vector3(0f, 0.18f, 0f));
        }

        void AddGlowingWindow(Transform parent, Vector3 localPos, float yaw, float w, float h, Material glowMat)
        {
            var win = new GameObject("Window").transform;
            win.SetParent(parent, false);
            win.localPosition = localPos;
            win.localRotation = Quaternion.Euler(0f, yaw, 0f);

            // Ciemna rama
            NoColPrim(PrimitiveType.Cube, "Frame", win, Vector3.zero, new Vector3(w + 0.16f, h + 0.16f, 0.06f), matTimberDark);
            // Świecąca szyba
            NoColPrim(PrimitiveType.Cube, "Pane", win, new Vector3(0f, 0f, 0.025f), new Vector3(w, h, 0.04f), glowMat);
            // Krzyżujące się szprosy
            NoColPrim(PrimitiveType.Cube, "MullionV", win, new Vector3(0f, 0f, 0.048f), new Vector3(0.06f, h, 0.03f), matTimberDark);
            NoColPrim(PrimitiveType.Cube, "MullionH", win, new Vector3(0f, 0.08f, 0.048f), new Vector3(w, 0.06f, 0.03f), matTimberDark);
            // Ośnieżony parapet
            NoColPrim(PrimitiveType.Cube, "Sill", win, new Vector3(0f, -h * 0.5f - 0.06f, 0.08f), new Vector3(w + 0.24f, 0.10f, 0.18f), matRoofSnow);
        }

        Mesh BuildGableMesh(float baseWidth, float height)
        {
            float hw = baseWidth * 0.5f;
            var verts = new[]
            {
                new Vector3(-hw, 0f, 0f), new Vector3(hw, 0f, 0f), new Vector3(0f, height, 0f),
                new Vector3(-hw, 0f, 0f), new Vector3(hw, 0f, 0f), new Vector3(0f, height, 0f),
            };
            var tris = new[] { 0, 2, 1, 3, 4, 5 };
            return FinalizeMesh("CottageGable", verts, tris);
        }

        void AddCottageSmoke(Transform parent, Vector3 localPos)
        {
            var go = new GameObject("ChimneySmoke");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 8.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 48;

            var emission = ps.emission;
            emission.rateOverTime = 4.2f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.22f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
            vel.y = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
            vel.z = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, 3.2f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.82f, 0.88f, 0.96f), 0f), new GradientColorKey(new Color(0.68f, 0.76f, 0.90f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.32f, 0.18f), new GradientAlphaKey(0.18f, 0.65f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = sharedSmokeMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void BuildStreetLamp(Transform parent, string name, Vector3 pos, bool addPointLight)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            g.position = pos;

            // Podstawa i słupek w stylu wiktoriańskim
            NoColPrim(PrimitiveType.Cylinder, "Base", g, new Vector3(0f, 0.22f, 0f), new Vector3(0.32f, 0.22f, 0.32f), matIron);
            NoColPrim(PrimitiveType.Cylinder, "Post", g, new Vector3(0f, 2.0f, 0f), new Vector3(0.11f, 1.95f, 0.11f), matIron);
            NoColPrim(PrimitiveType.Cube, "CrossBar", g, new Vector3(0f, 3.55f, 0f), new Vector3(0.46f, 0.07f, 0.07f), matIron);

            // Świecąca kula/latarnia + daszek ze śniegiem
            NoColPrim(PrimitiveType.Sphere, "LanternCore", g, new Vector3(0f, 4.05f, 0f), new Vector3(0.42f, 0.52f, 0.42f), matLampGlow);
            NoColPrim(PrimitiveType.Cylinder, "Cap", g, new Vector3(0f, 4.38f, 0f), new Vector3(0.56f, 0.08f, 0.56f), matIron);
            NoColPrim(PrimitiveType.Sphere, "SnowCap", g, new Vector3(0f, 4.46f, 0f), new Vector3(0.48f, 0.14f, 0.48f), matRoofSnow);

            // Subtelna poświata świetlna
            var halo = NoColPrim(PrimitiveType.Sphere, "GlowHalo", g, new Vector3(0f, 4.05f, 0f), Vector3.one * 1.45f, matLampHalo);
            halo.GetComponent<MeshRenderer>().receiveShadows = false;

            if (addPointLight)
            {
                var lgo = new GameObject("LampLight");
                lgo.transform.SetParent(g, false);
                lgo.transform.localPosition = new Vector3(0f, 3.9f, 0f);
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.80f, 0.46f);
                l.intensity = 2.0f;
                l.range = 11f;
                l.shadows = LightShadows.None;
                twinkleLights.Add(l);
                twinkleBase.Add(l.intensity);
            }
        }

        void BuildSnowPine(Transform parent, string name, Vector3 pos, float totalHeight, float yaw, bool decorated, System.Random rng)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            g.position = pos;
            g.rotation = Quaternion.Euler(0f, yaw, 0f);

            float trunkH = totalHeight * 0.22f;
            float baseR = totalHeight * 0.27f;

            NoColPrim(PrimitiveType.Cylinder, "Trunk", g, new Vector3(0f, trunkH * 0.5f, 0f),
                new Vector3(baseR * 0.24f, trunkH * 0.5f, baseR * 0.24f), matTrunk);

            Material foliageMat = rng.NextDouble() < 0.5 ? matPineDark : matPineMid;

            // 3 piętra gałęzi (stożki) z białymi czapami śniegu
            float y = trunkH * 0.72f;
            for (int tier = 0; tier < 3; tier++)
            {
                float tFrac = tier / 2f;
                float r = baseR * Mathf.Lerp(1.0f, 0.48f, tFrac);
                float h = totalHeight * Mathf.Lerp(0.42f, 0.30f, tFrac);

                var coneGo = new GameObject($"Tier_{tier}");
                coneGo.transform.SetParent(g, false);
                coneGo.transform.localPosition = new Vector3(0f, y, 0f);
                AddStaticMesh(coneGo, GetCachedConeMesh(7), foliageMat, false);
                coneGo.transform.localScale = new Vector3(r, h, r);

                // Czapa śniegu na górnej części piętra
                var snowGo = new GameObject($"Snow_{tier}");
                snowGo.transform.SetParent(g, false);
                snowGo.transform.localPosition = new Vector3(0f, y + h * 0.46f, 0f);
                AddStaticMesh(snowGo, GetCachedConeMesh(7), matRoofSnow, false);
                snowGo.transform.localScale = new Vector3(r * 0.62f, h * 0.56f, r * 0.62f);

                // Kilka świątecznych bombek/lampek na wybranych bliższych drzewach
                if (decorated && tier < 2)
                {
                    int bulbs = 4 - tier;
                    for (int b = 0; b < bulbs; b++)
                    {
                        float ba = (b / (float)bulbs) * Mathf.PI * 2f + tier * 0.9f;
                        var bMat = matFairyLights[(b + tier) % matFairyLights.Length];
                        NoColPrim(PrimitiveType.Sphere, "TreeLight", g,
                            new Vector3(Mathf.Cos(ba) * r * 0.78f, y + h * 0.22f, Mathf.Sin(ba) * r * 0.78f),
                            Vector3.one * 0.16f, bMat);
                    }
                }

                y += h * 0.58f;
            }
        }

        Mesh cachedConeMesh;
        Mesh GetCachedConeMesh(int sides)
        {
            if (cachedConeMesh != null) return cachedConeMesh;
            // Stożek: podstawa na y=0 o promieniu 1, wierzchołek na y=1
            var verts = new List<Vector3>();
            var tris = new List<int>();
            Vector3 apex = new Vector3(0f, 1f, 0f);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i / (float)sides * Mathf.PI * 2f;
                float a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
                Vector3 v0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                Vector3 v1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                int idx = verts.Count;
                verts.Add(v0);
                verts.Add(apex);
                verts.Add(v1);
                // Ścianka zewnętrzna (clockwise patrząc z zewnątrz w lewoskrętnym Unity)
                tris.Add(idx);
                tris.Add(idx + 1);
                tris.Add(idx + 2);
            }
            cachedConeMesh = FinalizeMesh("StylizedPineCone", verts.ToArray(), tris.ToArray());
            return cachedConeMesh;
        }

        GameObject NoColPrim(PrimitiveType type, string primName, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = primName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        // =====================================================================
        // 4. PADAJĄCY ŚNIEG WYŁĄCZNIE ZA OKNAMI (NIGDY W ŚRODKU DOMU!)
        // =====================================================================

        void BuildOutdoorSnow()
        {
            var snowRoot = new GameObject("OutdoorSnow").transform;
            snowRoot.SetParent(root.transform, false);

            // 4 pasy emisji otaczające dom ze wszystkich stron (N, S, W, E) – żadna strefa nie nachodzi na dom!
            // Śnieg zaczyna się 0.5 m poza strefą wykluczenia (czyli ok. 1.4 m od ścian/okien) i rozciąga na 18 m w głąb.
            const float gap = 0.50f;
            const float nearDepth = 16.5f;
            float spawnY = exclMax.y + 8.5f;
            float fallHeight = spawnY - groundY + 1.0f;

            float innerW = exclMax.x - exclMin.x;
            float innerD = exclMax.z - exclMin.z;
            float totalW = innerW + (gap + nearDepth) * 2f;

            // Południe (front, -Z)
            CreateSnowStrip(snowRoot, "Snow_South_Near",
                new Vector3((exclMin.x + exclMax.x) * 0.5f, spawnY, exclMin.z - gap - nearDepth * 0.5f),
                new Vector3(totalW, 1.5f, nearDepth), fallHeight,
                rate: 170f, sizeMin: 0.055f, sizeMax: 0.115f, speedMin: 1.25f, speedMax: 2.15f, maxP: 1100);

            // Północ (tył/ogród, +Z)
            CreateSnowStrip(snowRoot, "Snow_North_Near",
                new Vector3((exclMin.x + exclMax.x) * 0.5f, spawnY, exclMax.z + gap + nearDepth * 0.5f),
                new Vector3(totalW, 1.5f, nearDepth), fallHeight,
                rate: 170f, sizeMin: 0.055f, sizeMax: 0.115f, speedMin: 1.25f, speedMax: 2.15f, maxP: 1100);

            // Zachód (lewo, -X)
            CreateSnowStrip(snowRoot, "Snow_West_Near",
                new Vector3(exclMin.x - gap - nearDepth * 0.5f, spawnY, (exclMin.z + exclMax.z) * 0.5f),
                new Vector3(nearDepth, 1.5f, innerD + gap * 2f), fallHeight,
                rate: 120f, sizeMin: 0.055f, sizeMax: 0.115f, speedMin: 1.25f, speedMax: 2.15f, maxP: 800);

            // Wschód (prawo, +X)
            CreateSnowStrip(snowRoot, "Snow_East_Near",
                new Vector3(exclMax.x + gap + nearDepth * 0.5f, spawnY, (exclMin.z + exclMax.z) * 0.5f),
                new Vector3(nearDepth, 1.5f, innerD + gap * 2f), fallHeight,
                rate: 120f, sizeMin: 0.055f, sizeMax: 0.115f, speedMin: 1.25f, speedMax: 2.15f, maxP: 800);

            // Druga, dalsza warstwa śniegu (większe miękkie płatki w głębi ogrodu dla efektu paralaksy za oknem)
            const float farOffset = gap + nearDepth;
            const float farDepth = 18.0f;
            float farTotalW = innerW + (farOffset + farDepth) * 2f;

            CreateSnowStrip(snowRoot, "Snow_South_Far",
                new Vector3((exclMin.x + exclMax.x) * 0.5f, spawnY + 2f, exclMin.z - farOffset - farDepth * 0.5f),
                new Vector3(farTotalW, 2.0f, farDepth), fallHeight + 2f,
                rate: 95f, sizeMin: 0.12f, sizeMax: 0.22f, speedMin: 1.4f, speedMax: 2.4f, maxP: 650);

            CreateSnowStrip(snowRoot, "Snow_North_Far",
                new Vector3((exclMin.x + exclMax.x) * 0.5f, spawnY + 2f, exclMax.z + farOffset + farDepth * 0.5f),
                new Vector3(farTotalW, 2.0f, farDepth), fallHeight + 2f,
                rate: 95f, sizeMin: 0.12f, sizeMax: 0.22f, speedMin: 1.4f, speedMax: 2.4f, maxP: 650);

            CreateSnowStrip(snowRoot, "Snow_West_Far",
                new Vector3(exclMin.x - farOffset - farDepth * 0.5f, spawnY + 2f, (exclMin.z + exclMax.z) * 0.5f),
                new Vector3(farDepth, 2.0f, innerD + farOffset * 2f), fallHeight + 2f,
                rate: 70f, sizeMin: 0.12f, sizeMax: 0.22f, speedMin: 1.4f, speedMax: 2.4f, maxP: 500);

            CreateSnowStrip(snowRoot, "Snow_East_Far",
                new Vector3(exclMax.x + farOffset + farDepth * 0.5f, spawnY + 2f, (exclMin.z + exclMax.z) * 0.5f),
                new Vector3(farDepth, 2.0f, innerD + farOffset * 2f), fallHeight + 2f,
                rate: 70f, sizeMin: 0.12f, sizeMax: 0.22f, speedMin: 1.4f, speedMax: 2.4f, maxP: 500);
        }

        void CreateSnowStrip(Transform parent, string stripName, Vector3 centerPos, Vector3 boxScale,
            float fallHeight, float rate, float sizeMin, float sizeMax, float speedMin, float speedMax, int maxP)
        {
            var go = new GameObject(stripName);
            go.transform.SetParent(parent, false);
            go.transform.position = centerPos;

            var ps = go.AddComponent<ParticleSystem>();
            float avgSpeed = (speedMin + speedMax) * 0.5f;
            float life = Mathf.Clamp(fallHeight / Mathf.Max(0.5f, avgSpeed), 6f, 15f);

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.85f, life * 1.15f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.88f, 0.94f, 1.0f, 0.85f),
                new Color(1.0f, 1.0f, 1.0f, 0.98f));
            main.maxParticles = maxP;

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxScale;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.22f, 0.48f);
            vel.y = new ParticleSystem.MinMaxCurve(-speedMax, -speedMin);
            vel.z = new ParticleSystem.MinMaxCurve(0.10f, 0.28f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.42f;
            noise.frequency = 0.34f;
            noise.scrollSpeed = 0.18f;
            noise.octaveCount = 2;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.92f, 0.96f, 1f), 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.95f, 0.08f),
                    new GradientAlphaKey(0.90f, 0.84f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = grad;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = sharedSnowMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;

            snowSystems.Add(ps);
        }
    }
}
