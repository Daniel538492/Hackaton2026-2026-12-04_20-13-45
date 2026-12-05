using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace SantaHeist.MainMenu
{
    /// <summary>
    /// Proceduralna, świąteczna diorama 3D w tle MainMenu (choinka z migoczącymi lampkami,
    /// ośnieżony domek z ciepłymi oknami i dymiącym kominem, bałwan, latarnia, prezenty,
    /// worek Mikołaja, padający śnieg, zorza i sanie na rozgwieżdżonym niebie).
    /// Działa również w Edit Mode ([ExecuteAlways]), nie zapisując tymczasowych meshów do sceny.
    /// </summary>
    [ExecuteAlways]
    public class ChristmasDiorama3D : MonoBehaviour
    {
        [Header("Kamera i paralaksa")]
        public Camera targetCamera;
        public Vector3 cameraBasePosition = new Vector3(-1.65f, 2.35f, -9.2f);
        public Vector3 cameraLookTarget = new Vector3(1.55f, 2.05f, 0.25f);
        public float swayAmplitude = 0.22f;
        public float swaySpeed = 0.35f;
        public float parallaxStrength = 0.45f;

        const string RuntimeRootName = "__ChristmasDioramaRuntime";

        Transform runtimeRoot;
        Transform starTopper;
        Transform sleighOrbit;
        Transform auroraGroup;
        Light treeGlowLight;
        Light lanternLight;
        Light cottageGlowLight;

        readonly List<Object> ownedResources = new List<Object>();
        readonly List<TwinkleBulb> twinkleBulbs = new List<TwinkleBulb>();
        readonly List<Transform> twinkleStars = new List<Transform>();

        Vector2 smoothedMouse;
        bool built;

        struct TwinkleBulb
        {
            public Material material;
            public Color baseEmission;
            public float phase;
            public float speed;
        }

        // Współdzielone materiały
        Material matSnow, matSnowSparkle, matPine, matPineDark, matTrunk, matWood, matWoodDark;
        Material matBrick, matRoof, matIron, matGold, matSilver, matCrimson, matEmerald, matRoyalBlue;
        Material matWindowGlow, matLanternGlow, matStarGlow, matMoonGlow, matCarrot, matCoal, matVelvetSack;
        Material matSkyDome;

        void OnEnable()
        {
            BuildScene();
        }

        void OnDisable()
        {
            Cleanup();
        }

        void OnDestroy()
        {
            Cleanup();
        }

        [ContextMenu("Rebuild 3D Christmas Diorama")]
        public void BuildScene()
        {
            Cleanup();
            ApplyAtmosphere();
            CreateMaterials();

            var rootGo = new GameObject(RuntimeRootName);
            rootGo.hideFlags = HideFlags.DontSave;
            rootGo.transform.SetParent(transform, false);
            runtimeRoot = rootGo.transform;

            BuildSkyAndMoon(runtimeRoot);
            BuildLighting(runtimeRoot);
            BuildSnowLandscape(runtimeRoot);
            BuildHeroChristmasTree(runtimeRoot, new Vector3(2.35f, 0f, -0.55f));
            BuildPresentsAndSantaSack(runtimeRoot, new Vector3(2.35f, 0f, -0.55f));
            BuildCozyCottage(runtimeRoot, new Vector3(5.65f, 0f, 4.35f), -30f);
            BuildSnowman(runtimeRoot, new Vector3(-0.15f, 0f, 1.85f), 22f);
            BuildStreetLantern(runtimeRoot, new Vector3(-0.35f, 0f, -3.15f));
            BuildFenceAndForest(runtimeRoot);
            BuildFlyingSleigh(runtimeRoot);
            BuildParticles(runtimeRoot);

            if (!targetCamera) targetCamera = Camera.main;
            PositionCamera(0f, Vector2.zero);
            built = true;
        }

        void Cleanup()
        {
            twinkleBulbs.Clear();
            twinkleStars.Clear();
            starTopper = null;
            sleighOrbit = null;
            auroraGroup = null;
            treeGlowLight = null;
            lanternLight = null;
            cottageGlowLight = null;

            // Usuń również osierocone obiekty po reloadzie skryptów
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child.name == RuntimeRootName)
                {
                    if (Application.isPlaying) Destroy(child.gameObject);
                    else DestroyImmediate(child.gameObject);
                }
            }
            runtimeRoot = null;

            foreach (var res in ownedResources)
            {
                if (!res) continue;
                if (Application.isPlaying) Destroy(res);
                else DestroyImmediate(res);
            }
            ownedResources.Clear();
            built = false;
        }

        void Update()
        {
            if (!built || !runtimeRoot) return;

            float t = Application.isPlaying ? Time.time : (float)Time.realtimeSinceStartup;

            // Delikatny obrót gwiazdy na czubku choinki
            if (starTopper)
            {
                starTopper.localRotation = Quaternion.Euler(0f, t * 24f, Mathf.Sin(t * 1.4f) * 4f);
            }

            // Migotanie lampek choinkowych
            for (int i = 0; i < twinkleBulbs.Count; i++)
            {
                var b = twinkleBulbs[i];
                if (!b.material) continue;
                float pulse = 0.55f + 0.45f * Mathf.Sin(t * b.speed + b.phase);
                float intensity = Mathf.Lerp(0.85f, 3.2f, pulse * pulse);
                b.material.SetColor("_EmissionColor", b.baseEmission * intensity);
            }

            // Delikatne ciepłe migotanie świateł (kominek / latarnia / choinka)
            if (treeGlowLight)
                treeGlowLight.intensity = 3.2f + Mathf.Sin(t * 2.7f) * 0.25f + Mathf.Sin(t * 6.3f) * 0.1f;
            if (lanternLight)
                lanternLight.intensity = 4.0f + Mathf.Sin(t * 4.1f) * 0.2f;
            if (cottageGlowLight)
                cottageGlowLight.intensity = 4.6f + Mathf.Sin(t * 3.3f + 1f) * 0.35f;

            // Przelot sań Mikołaja po nocnym niebie
            if (sleighOrbit)
            {
                sleighOrbit.localRotation = Quaternion.Euler(0f, -t * 4.5f + 22f, 0f);
                var p = sleighOrbit.localPosition;
                p.y = 7.6f + Mathf.Sin(t * 0.9f) * 0.35f;
                sleighOrbit.localPosition = p;
            }

            // Falowanie zorzy polarnej
            if (auroraGroup)
            {
                auroraGroup.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 0.18f) * 6f, 0f);
            }

            // Subtelne migotanie wybranych gwiazd
            for (int i = 0; i < twinkleStars.Count; i++)
            {
                var s = twinkleStars[i];
                if (!s) continue;
                float sc = 0.08f + 0.055f * Mathf.Sin(t * (1.8f + (i % 5) * 0.4f) + i * 1.7f);
                s.localScale = Vector3.one * sc;
            }

            // Paralaksa kamery w Play Mode (New Input System)
            if (Application.isPlaying)
            {
                Vector2 targetMouse = Vector2.zero;
                var mouse = Mouse.current;
                if (mouse != null && Screen.width > 0 && Screen.height > 0)
                {
                    Vector2 mp = mouse.position.ReadValue();
                    targetMouse = new Vector2(
                        Mathf.Clamp((mp.x / Screen.width) * 2f - 1f, -1f, 1f),
                        Mathf.Clamp((mp.y / Screen.height) * 2f - 1f, -1f, 1f));
                }
                smoothedMouse = Vector2.Lerp(smoothedMouse, targetMouse, Time.unscaledDeltaTime * 3.5f);
                PositionCamera(t, smoothedMouse);
            }
        }

        void PositionCamera(float t, Vector2 mouseOffset)
        {
            if (!targetCamera) return;
            Vector3 sway = new Vector3(
                Mathf.Sin(t * swaySpeed) * swayAmplitude + mouseOffset.x * parallaxStrength,
                Mathf.Sin(t * swaySpeed * 0.7f + 1.1f) * (swayAmplitude * 0.4f) + mouseOffset.y * (parallaxStrength * 0.45f),
                Mathf.Cos(t * swaySpeed * 0.5f) * (swayAmplitude * 0.35f));

            targetCamera.transform.position = cameraBasePosition + sway;
            Vector3 look = cameraLookTarget + new Vector3(mouseOffset.x * 0.25f, mouseOffset.y * 0.15f, 0f);
            targetCamera.transform.LookAt(look, Vector3.up);
        }

        // =====================================================================
        // ATMOSFERA I MATERIAŁY URP
        // =====================================================================

        void ApplyAtmosphere()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.11f, 0.18f, 0.34f);
            RenderSettings.ambientEquatorColor = new Color(0.08f, 0.12f, 0.22f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.06f, 0.11f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.03f, 0.06f, 0.14f);
            RenderSettings.fogDensity = 0.022f;

            if (targetCamera)
            {
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = new Color(0.025f, 0.045f, 0.11f);
                targetCamera.fieldOfView = 44f;
            }
        }

        void CreateMaterials()
        {
            matSnow = MakeLit(new Color(0.89f, 0.94f, 1f), 0.28f, 0.0f);
            matSnowSparkle = MakeLit(new Color(0.95f, 0.98f, 1f), 0.36f, 0.0f);
            matPine = MakeLit(new Color(0.07f, 0.30f, 0.15f), 0.18f, 0.0f);
            matPineDark = MakeLit(new Color(0.045f, 0.20f, 0.11f), 0.15f, 0.0f);
            matTrunk = MakeLit(new Color(0.26f, 0.15f, 0.08f), 0.12f, 0.0f);
            matWood = MakeLit(new Color(0.45f, 0.26f, 0.13f), 0.22f, 0.0f);
            matWoodDark = MakeLit(new Color(0.24f, 0.14f, 0.08f), 0.25f, 0.0f);
            matBrick = MakeLit(new Color(0.56f, 0.21f, 0.16f), 0.18f, 0.0f);
            matRoof = MakeLit(new Color(0.36f, 0.11f, 0.11f), 0.22f, 0.0f);
            matIron = MakeLit(new Color(0.10f, 0.12f, 0.15f), 0.65f, 0.85f);
            matGold = MakeLit(new Color(0.98f, 0.78f, 0.22f), 0.85f, 0.92f, new Color(0.45f, 0.30f, 0.05f));
            matSilver = MakeLit(new Color(0.88f, 0.92f, 0.98f), 0.9f, 0.95f);
            matCrimson = MakeLit(new Color(0.82f, 0.11f, 0.16f), 0.72f, 0.25f);
            matEmerald = MakeLit(new Color(0.10f, 0.56f, 0.28f), 0.68f, 0.2f);
            matRoyalBlue = MakeLit(new Color(0.14f, 0.34f, 0.82f), 0.72f, 0.25f);
            matCarrot = MakeLit(new Color(0.95f, 0.42f, 0.08f), 0.35f, 0.0f);
            matCoal = MakeLit(new Color(0.06f, 0.06f, 0.08f), 0.25f, 0.05f);
            matVelvetSack = MakeLit(new Color(0.68f, 0.08f, 0.12f), 0.15f, 0.0f);

            matWindowGlow = MakeLit(new Color(1f, 0.82f, 0.45f), 0.4f, 0f, new Color(1f, 0.72f, 0.28f) * 2.8f);
            matLanternGlow = MakeLit(new Color(1f, 0.88f, 0.55f), 0.5f, 0f, new Color(1f, 0.78f, 0.32f) * 3.4f);
            matStarGlow = MakeLit(new Color(1f, 0.86f, 0.34f), 0.8f, 0.6f, new Color(1f, 0.82f, 0.28f) * 3.2f);
            matMoonGlow = MakeUnlit(new Color(1.5f, 1.45f, 1.25f));

            // Gradientowa kopuła nocnego nieba
            var skyTex = CreateVerticalGradientTexture(
                new Color(0.07f, 0.16f, 0.30f),
                new Color(0.04f, 0.08f, 0.20f),
                new Color(0.015f, 0.028f, 0.08f));
            matSkyDome = MakeUnlit(Color.white, skyTex);
        }

        Material MakeLit(Color color, float smoothness = 0.25f, float metallic = 0f, Color? emission = null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            m.hideFlags = HideFlags.DontSave;
            m.SetColor("_BaseColor", color);
            m.SetColor("_Color", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            ownedResources.Add(m);
            return m;
        }

        Material MakeUnlit(Color color, Texture2D tex = null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var m = new Material(shader);
            m.hideFlags = HideFlags.DontSave;
            m.SetColor("_BaseColor", color);
            m.SetColor("_Color", color);
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTexture("_MainTex", tex);
            }
            ownedResources.Add(m);
            return m;
        }

        Material MakeTransparentUnlit(Color color, bool additive = false, Texture2D tex = null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Particles/Standard Unlit");
            var m = new Material(shader);
            m.hideFlags = HideFlags.DontSave;
            m.SetColor("_BaseColor", color);
            m.SetColor("_Color", color);
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTexture("_MainTex", tex);
            }
            m.SetFloat("_Surface", 1f); // Transparent
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            ownedResources.Add(m);
            return m;
        }

        // =====================================================================
        // NIEBO, KSIĘŻYC, ZORZA, GWIAZDY I ŚWIATŁA
        // =====================================================================

        void BuildSkyAndMoon(Transform parent)
        {
            var sky = Group("Sky", parent);

            // Kopuła nocnego nieba z gradientem
            var domeMesh = CreateSkyDomeMesh(42f, 24, 14);
            MeshObj("NightSkyDome", sky, domeMesh, matSkyDome, Vector3.zero, Quaternion.identity, Vector3.one, false);

            // Księżyc w pełni w prawym górnym rogu nieba
            var moonPos = new Vector3(11.5f, 10.2f, 21f);
            Prim(PrimitiveType.Sphere, "FullMoon", sky, moonPos, Vector3.one * 2.35f, matMoonGlow, false);

            // Poświata wokół księżyca
            var haloTex = CreateSoftRadialTexture(64);
            var haloMat = MakeTransparentUnlit(new Color(0.75f, 0.88f, 1f, 0.24f), additive: true, tex: haloTex);
            var halo = Prim(PrimitiveType.Quad, "MoonHalo", sky, moonPos + new Vector3(-0.2f, -0.1f, -0.5f), Vector3.one * 7.5f, haloMat, false);
            halo.transform.LookAt(cameraBasePosition);

            // Wstęgi zorzy polarnej
            auroraGroup = Group("AuroraBorealis", sky);
            var auroraTex = CreateAuroraRibbonTexture();
            var auroraMat1 = MakeTransparentUnlit(new Color(0.20f, 0.95f, 0.68f, 0.22f), additive: true, tex: auroraTex);
            var auroraMat2 = MakeTransparentUnlit(new Color(0.28f, 0.60f, 1.0f, 0.16f), additive: true, tex: auroraTex);

            var ribbon1 = CreateWaveRibbonMesh(26f, 4.2f, 24, 1.3f);
            MeshObj("Aurora_Green", auroraGroup, ribbon1, auroraMat1, new Vector3(2f, 9.8f, 22f), Quaternion.Euler(8f, -14f, 6f), Vector3.one, false);
            var ribbon2 = CreateWaveRibbonMesh(22f, 3.4f, 22, 1.7f);
            MeshObj("Aurora_Blue", auroraGroup, ribbon2, auroraMat2, new Vector3(7f, 11.2f, 24f), Quaternion.Euler(10f, 12f, -5f), Vector3.one, false);

            // Rozgwieżdżone niebo
            var starMat = MakeUnlit(new Color(1.6f, 1.65f, 1.85f));
            var starGoldMat = MakeUnlit(new Color(1.8f, 1.55f, 0.95f));
            var rng = new System.Random(2026);
            for (int i = 0; i < 140; i++)
            {
                float az = Mathf.Lerp(-75f, 85f, (float)rng.NextDouble()) * Mathf.Deg2Rad;
                float el = Mathf.Lerp(11f, 54f, (float)rng.NextDouble()) * Mathf.Deg2Rad;
                float r = 34f;
                var pos = new Vector3(
                    Mathf.Sin(az) * Mathf.Cos(el) * r,
                    Mathf.Sin(el) * r,
                    Mathf.Cos(az) * Mathf.Cos(el) * r);
                float sz = 0.06f + (float)rng.NextDouble() * 0.09f;
                var s = Prim(PrimitiveType.Sphere, "Star_" + i, sky, pos, Vector3.one * sz, i % 4 == 0 ? starGoldMat : starMat, false);
                if (i % 5 == 0) twinkleStars.Add(s.transform);
            }
        }

        void BuildLighting(Transform parent)
        {
            var lights = Group("Lighting", parent);

            // Chłodne światło księżyca (kierunkowe)
            var moonGo = new GameObject("Moonlight");
            moonGo.transform.SetParent(lights, false);
            moonGo.transform.rotation = Quaternion.Euler(34f, -148f, 0f);
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.62f, 0.78f, 1f);
            moon.intensity = 1.05f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.65f;

            // Delikatne ciepłe światło wypełniające od strony chatki
            var rimGo = new GameObject("WarmFill");
            rimGo.transform.SetParent(lights, false);
            rimGo.transform.rotation = Quaternion.Euler(22f, 38f, 0f);
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = new Color(1f, 0.78f, 0.52f);
            rim.intensity = 0.28f;
            rim.shadows = LightShadows.None;
        }

        // =====================================================================
        // ŚNIEŻNY KRAJOBRAZ
        // =====================================================================

        void BuildSnowLandscape(Transform parent)
        {
            var ground = Group("Landscape", parent);

            var terrainMesh = CreateSnowTerrainMesh(54f, 44f, 44, 38);
            MeshObj("SnowTerrain", ground, terrainMesh, matSnow, new Vector3(1.5f, 0f, 5f), Quaternion.identity, Vector3.one, true);

            // Ścieżka kamienna prowadząca do chatki
            var stoneMat = MakeLit(new Color(0.42f, 0.45f, 0.52f), 0.25f);
            Vector3[] stones =
            {
                new Vector3(0.9f, 0.04f, -3.5f),
                new Vector3(1.5f, 0.04f, -2.5f),
                new Vector3(2.3f, 0.04f, -1.6f),
                new Vector3(3.1f, 0.05f, -0.4f),
                new Vector3(3.6f, 0.05f, 0.9f),
                new Vector3(4.0f, 0.05f, 2.1f),
            };
            for (int i = 0; i < stones.Length; i++)
            {
                var st = Prim(PrimitiveType.Cylinder, "Stone_" + i, ground, stones[i], new Vector3(0.62f, 0.045f, 0.44f), stoneMat, false);
                st.transform.localRotation = Quaternion.Euler(0f, i * 28f - 15f, 0f);
            }

            // Ośnieżone zaspy przy krawędziach
            Sph("SnowDrift_1", ground, new Vector3(-2.6f, -0.35f, -1.5f), new Vector3(3.2f, 1.0f, 2.4f), matSnowSparkle);
            Sph("SnowDrift_2", ground, new Vector3(5.8f, -0.3f, -1.2f), new Vector3(2.8f, 0.95f, 2.3f), matSnowSparkle);
            Sph("SnowDrift_3", ground, new Vector3(1.2f, -0.45f, 5.2f), new Vector3(4.2f, 1.3f, 3.0f), matSnow);
        }

        // =====================================================================
        // GŁÓWNA CHOINKA Z LAMPKAMI, BOMBKAMI I GWIAZDĄ 3D
        // =====================================================================

        void BuildHeroChristmasTree(Transform parent, Vector3 position)
        {
            var tree = Group("HeroChristmasTree", parent);
            tree.localPosition = position;

            // Pień
            Prim(PrimitiveType.Cylinder, "Trunk", tree, new Vector3(0f, 0.55f, 0f), new Vector3(0.42f, 0.65f, 0.42f), matTrunk, false);

            // 6 warstw karbowanych gałęzi świerkowych + czapki śnieżne
            int tiers = 6;
            for (int i = 0; i < tiers; i++)
            {
                float frac = i / (float)(tiers - 1);
                float y = Mathf.Lerp(0.85f, 4.15f, frac);
                float radius = Mathf.Lerp(1.88f, 0.46f, frac);
                float height = Mathf.Lerp(1.42f, 0.95f, frac);
                int lobes = Mathf.RoundToInt(Mathf.Lerp(11, 7, frac));

                var boughMesh = CreateFlutedConeMesh(radius, height, lobes, 0.14f);
                var bough = MeshObj("Bough_" + i, tree, boughMesh, i % 2 == 0 ? matPine : matPineDark,
                    new Vector3(0f, y, 0f), Quaternion.Euler(0f, i * 23f, 0f), Vector3.one, true);

                // Warstwa śniegu osadzona na gałęziach
                var snowMesh = CreateFlutedConeMesh(radius * 0.95f, height * 0.52f, lobes, 0.11f);
                MeshObj("BoughSnow_" + i, bough.transform, snowMesh, matSnowSparkle,
                    new Vector3(0f, height * 0.50f, 0f), Quaternion.Euler(0f, 4f, 0f), Vector3.one, false);
            }

            // Gwiazda 3D na czubku choinki
            var starMesh = CreateStar3DMesh(0.46f, 0.20f, 0.14f);
            var starGo = MeshObj("StarTopper", tree, starMesh, matStarGlow, new Vector3(0f, 5.25f, 0f), Quaternion.identity, Vector3.one, false);
            starTopper = starGo.transform;

            // Światło od gwiazdy + ciepły blask całej choinki
            AddPointLight("StarLight", tree, new Vector3(0f, 5.25f, -0.15f), new Color(1f, 0.85f, 0.42f), 2.4f, 5.5f);
            treeGlowLight = AddPointLight("TreeWarmGlow", tree, new Vector3(-0.35f, 2.2f, -1.35f), new Color(1f, 0.76f, 0.36f), 3.2f, 8.5f, shadows: true);

            // Spiralny łańcuch migoczących lampek choinkowych
            Color[] bulbPalette =
            {
                new Color(1.0f, 0.78f, 0.24f), // ciepłe złoto
                new Color(1.0f, 0.20f, 0.26f), // rubinowa czerwień
                new Color(0.32f, 0.76f, 1.0f), // lodowy błękit
                new Color(0.28f, 0.96f, 0.46f), // szmaragd
            };

            int bulbCount = 46;
            for (int i = 0; i < bulbCount; i++)
            {
                float frac = i / (float)(bulbCount - 1);
                float angle = frac * Mathf.PI * 2f * 4.5f;
                float y = Mathf.Lerp(1.02f, 4.72f, frac);
                float r = Mathf.Lerp(1.74f, 0.28f, frac);
                var pos = new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);

                Color c = bulbPalette[i % bulbPalette.Length];
                var mat = MakeLit(c, 0.6f, 0.1f, c * 2.2f);
                Prim(PrimitiveType.Sphere, "FairyBulb_" + i, tree, pos, Vector3.one * 0.085f, mat, false);

                twinkleBulbs.Add(new TwinkleBulb
                {
                    material = mat,
                    baseEmission = c,
                    phase = i * 0.73f,
                    speed = 2.0f + (i % 4) * 0.55f
                });
            }

            // Błyszczące bombki choinkowe
            Material[] baubleMats = { matCrimson, matGold, matSilver, matRoyalBlue };
            int baubleCount = 26;
            var rng = new System.Random(1225);
            for (int i = 0; i < baubleCount; i++)
            {
                float frac = Mathf.Lerp(0.05f, 0.88f, i / (float)(baubleCount - 1));
                float angle = i * 2.39996f + 0.5f; // złoty kąt dla naturalnego rozłożenia
                float y = Mathf.Lerp(1.1f, 4.35f, frac);
                float r = Mathf.Lerp(1.68f, 0.40f, frac);
                var pos = new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
                float d = 0.17f + (float)rng.NextDouble() * 0.06f;

                var b = Prim(PrimitiveType.Sphere, "Bauble_" + i, tree, pos, Vector3.one * d, baubleMats[i % baubleMats.Length], false);
                Prim(PrimitiveType.Cylinder, "Cap", b.transform, new Vector3(0f, 0.52f, 0f), new Vector3(0.32f, 0.14f, 0.32f), matGold, false);
            }
        }

        // =====================================================================
        // PREZENTY POD CHOINKĄ I WOREK MIKOŁAJA-ZŁODZIEJA
        // =====================================================================

        void BuildPresentsAndSantaSack(Transform parent, Vector3 treePos)
        {
            var gifts = Group("PresentsAndSack", parent);
            gifts.localPosition = treePos;

            GiftBox(gifts, new Vector3(-1.05f, 0f, -0.95f), new Vector3(0.62f, 0.46f, 0.54f), 18f, matCrimson, matGold);
            GiftBox(gifts, new Vector3(-0.32f, 0f, -1.25f), new Vector3(0.48f, 0.36f, 0.48f), -22f, matEmerald, matSilver);
            GiftBox(gifts, new Vector3(0.42f, 0f, -1.18f), new Vector3(0.56f, 0.52f, 0.46f), 12f, matRoyalBlue, matGold);
            GiftBox(gifts, new Vector3(1.12f, 0f, -0.82f), new Vector3(0.64f, 0.42f, 0.58f), -34f, matGold, matCrimson);
            GiftBox(gifts, new Vector3(-0.78f, 0.46f, -0.86f), new Vector3(0.38f, 0.30f, 0.38f), -12f, matSilver, matCrimson);
            GiftBox(gifts, new Vector3(0.76f, 0f, -1.52f), new Vector3(0.40f, 0.28f, 0.36f), 28f, matCrimson, matSilver);
            GiftBox(gifts, new Vector3(-1.38f, 0f, -0.20f), new Vector3(0.50f, 0.42f, 0.44f), 42f, matEmerald, matGold);

            // Pełny aksamitny worek Mikołaja oparty obok prezentów (nawiązanie do Mikołaja-Złodzieja)
            var sack = Group("SantaLootSack", gifts);
            sack.localPosition = new Vector3(-1.55f, 0f, -1.35f);
            sack.localRotation = Quaternion.Euler(0f, 24f, 10f);

            Sph("SackBody", sack, new Vector3(0f, 0.42f, 0f), new Vector3(0.92f, 0.86f, 0.78f), matVelvetSack);
            var ropeMesh = CreateTorusMesh(0.24f, 0.045f, 18, 10);
            MeshObj("SackRope", sack, ropeMesh, matGold, new Vector3(0f, 0.82f, 0f), Quaternion.identity, Vector3.one, false);
            var ruffle = CreateFlutedConeMesh(0.32f, 0.26f, 9, 0.08f);
            MeshObj("SackTop", sack, ruffle, matVelvetSack, new Vector3(0f, 0.98f, 0f), Quaternion.Euler(180f, 0f, 0f), Vector3.one, false);
            // Wystający prezent z worka
            GiftBox(sack, new Vector3(0.10f, 0.86f, 0.04f), new Vector3(0.26f, 0.24f, 0.26f), 32f, matGold, matCrimson);
        }

        void GiftBox(Transform parent, Vector3 pos, Vector3 size, float rotY, Material boxMat, Material ribbonMat)
        {
            var g = Group("Gift", parent);
            g.localPosition = pos;
            g.localRotation = Quaternion.Euler(0f, rotY, 0f);

            // Pudełko
            Prim(PrimitiveType.Cube, "Box", g, new Vector3(0f, size.y * 0.5f, 0f), size, boxMat, false);
            // Wstążki krzyżowe
            Prim(PrimitiveType.Cube, "RibbonX", g, new Vector3(0f, size.y * 0.5f, 0f),
                new Vector3(size.x + 0.025f, size.y + 0.025f, 0.09f), ribbonMat, false);
            Prim(PrimitiveType.Cube, "RibbonZ", g, new Vector3(0f, size.y * 0.5f, 0f),
                new Vector3(0.09f, size.y + 0.025f, size.z + 0.025f), ribbonMat, false);

            // Kokarda 3D na górze
            var bowLoop = CreateTorusMesh(0.08f, 0.025f, 14, 8);
            MeshObj("BowL", g, bowLoop, ribbonMat, new Vector3(-0.07f, size.y + 0.06f, 0f), Quaternion.Euler(75f, 18f, 25f), Vector3.one, false);
            MeshObj("BowR", g, bowLoop, ribbonMat, new Vector3(0.07f, size.y + 0.06f, 0f), Quaternion.Euler(75f, -18f, -25f), Vector3.one, false);
        }

        // =====================================================================
        // OŚNIEŻONY DOMEK Z CIEPŁYMI OKNAMI I DYMIĄCYM KOMINEM
        // =====================================================================

        void BuildCozyCottage(Transform parent, Vector3 pos, float rotY)
        {
            var house = Group("ChristmasCottage", parent);
            house.localPosition = pos;
            house.localRotation = Quaternion.Euler(0f, rotY, 0f);

            float w = 5.2f, h = 2.9f, d = 4.2f;

            // Ściany chatki + fundament
            Prim(PrimitiveType.Cube, "Foundation", house, new Vector3(0f, 0.2f, 0f), new Vector3(w + 0.2f, 0.4f, d + 0.2f), matBrick, false);
            Prim(PrimitiveType.Cube, "Walls", house, new Vector3(0f, 0.4f + h * 0.5f, 0f), new Vector3(w, h, d), matWood, false);

            // Belki narożne
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Cube, "CornerPost", house,
                    new Vector3(sx * (w * 0.5f), 0.4f + h * 0.5f, sz * (d * 0.5f)),
                    new Vector3(0.24f, h + 0.05f, 0.24f), matWoodDark, false);
            }

            // Dwuspadowy dach + gruba pokrywa śnieżna
            var roofMesh = CreatePitchedRoofMesh(w + 0.75f, 2.25f, d + 0.75f);
            MeshObj("Roof", house, roofMesh, matRoof, new Vector3(0f, 0.4f + h, 0f), Quaternion.identity, Vector3.one, false);

            var roofSnowMesh = CreatePitchedRoofMesh(w + 0.88f, 2.30f, d + 0.88f);
            MeshObj("RoofSnow", house, roofSnowMesh, matSnowSparkle, new Vector3(0f, 0.4f + h + 0.14f, 0f), Quaternion.identity, Vector3.one, false);

            // Ceglany komin (kluczowy motyw gry!) z czapką śniegu
            var chimney = Group("Chimney", house);
            chimney.localPosition = new Vector3(1.45f, 0.4f + h + 1.35f, -0.55f);
            Prim(PrimitiveType.Cube, "ChimneyShaft", chimney, new Vector3(0f, 0.55f, 0f), new Vector3(0.82f, 1.85f, 0.82f), matBrick, false);
            Prim(PrimitiveType.Cube, "ChimneyRim", chimney, new Vector3(0f, 1.50f, 0f), new Vector3(1.02f, 0.20f, 1.02f), matBrick, false);
            Prim(PrimitiveType.Cube, "ChimneySnow", chimney, new Vector3(0f, 1.63f, 0f), new Vector3(1.06f, 0.10f, 1.06f), matSnowSparkle, false);

            // Dym z komina
            BuildChimneySmoke(chimney, new Vector3(0f, 1.72f, 0f));

            // Drzwi wejściowe ze świątecznym wieńcem
            float frontZ = -d * 0.5f;
            Prim(PrimitiveType.Cube, "DoorFrame", house, new Vector3(0f, 1.38f, frontZ - 0.04f), new Vector3(1.22f, 2.02f, 0.16f), matWoodDark, false);
            Prim(PrimitiveType.Cube, "Door", house, new Vector3(0f, 1.35f, frontZ - 0.08f), new Vector3(1.02f, 1.88f, 0.10f), matCrimson, false);
            Prim(PrimitiveType.Sphere, "DoorKnob", house, new Vector3(0.36f, 1.30f, frontZ - 0.16f), Vector3.one * 0.09f, matGold, false);

            // Wieniec bożonarodzeniowy na drzwiach
            var wreathMesh = CreateTorusMesh(0.26f, 0.075f, 20, 10);
            MeshObj("Wreath", house, wreathMesh, matPine, new Vector3(0f, 1.66f, frontZ - 0.17f), Quaternion.Euler(90f, 0f, 0f), Vector3.one, false);
            for (int b = 0; b < 6; b++)
            {
                float ang = b * Mathf.PI * 2f / 6f;
                Prim(PrimitiveType.Sphere, "Berry_" + b, house,
                    new Vector3(Mathf.Cos(ang) * 0.25f, 1.66f + Mathf.Sin(ang) * 0.25f, frontZ - 0.23f),
                    Vector3.one * 0.065f, matCrimson, false);
            }

            // Ciepłe świecące okna ze szprosami i ośnieżonymi parapetami
            BuildCottageWindow(house, new Vector3(-1.55f, 1.85f, frontZ - 0.03f), 1.05f, 1.05f, Quaternion.identity);
            BuildCottageWindow(house, new Vector3(1.55f, 1.85f, frontZ - 0.03f), 1.05f, 1.05f, Quaternion.identity);
            BuildCottageWindow(house, new Vector3(-w * 0.5f - 0.03f, 1.85f, -0.55f), 1.05f, 1.05f, Quaternion.Euler(0f, 90f, 0f));
            BuildCottageWindow(house, new Vector3(-w * 0.5f - 0.03f, 1.85f, 0.95f), 1.05f, 1.05f, Quaternion.Euler(0f, 90f, 0f));

            // Okrągłe okno na poddaszu
            Prim(PrimitiveType.Cylinder, "AtticWindow", house, new Vector3(0f, 0.4f + h + 0.95f, frontZ - 0.02f),
                new Vector3(0.75f, 0.06f, 0.75f), matWindowGlow, false).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Świąteczne lampki wzdłuż okapu dachu
            int eaveBulbs = 13;
            for (int i = 0; i < eaveBulbs; i++)
            {
                float x = Mathf.Lerp(-w * 0.5f - 0.25f, w * 0.5f + 0.25f, i / (float)(eaveBulbs - 1));
                float sag = Mathf.Sin((i % 3) * 0.9f) * 0.06f;
                Color c = i % 2 == 0 ? new Color(1f, 0.80f, 0.34f) : new Color(1f, 0.26f, 0.28f);
                var m = MakeLit(c, 0.5f, 0f, c * 2.4f);
                Prim(PrimitiveType.Sphere, "EaveBulb_" + i, house,
                    new Vector3(x, 0.4f + h - 0.06f - sag, frontZ - 0.38f),
                    Vector3.one * 0.09f, m, false);
                twinkleBulbs.Add(new TwinkleBulb
                {
                    material = m,
                    baseEmission = c,
                    phase = i * 0.9f + 2f,
                    speed = 2.4f
                });
            }

            // Ciepłe światło wylewające się z okien na śnieg
            cottageGlowLight = AddPointLight("CottageWarmSpill", house,
                new Vector3(0f, 1.9f, frontZ - 1.6f), new Color(1f, 0.68f, 0.30f), 4.6f, 10.5f);
        }

        void BuildCottageWindow(Transform parent, Vector3 pos, float w, float h, Quaternion rot)
        {
            var win = Group("Window", parent);
            win.localPosition = pos;
            win.localRotation = rot;

            Prim(PrimitiveType.Cube, "Glass", win, Vector3.zero, new Vector3(w, h, 0.06f), matWindowGlow, false);
            Prim(PrimitiveType.Cube, "FrameTop", win, new Vector3(0f, h * 0.5f, -0.03f), new Vector3(w + 0.14f, 0.10f, 0.12f), matWoodDark, false);
            Prim(PrimitiveType.Cube, "FrameBot", win, new Vector3(0f, -h * 0.5f, -0.05f), new Vector3(w + 0.24f, 0.12f, 0.18f), matWoodDark, false);
            Prim(PrimitiveType.Cube, "SillSnow", win, new Vector3(0f, -h * 0.5f + 0.07f, -0.07f), new Vector3(w + 0.22f, 0.07f, 0.16f), matSnowSparkle, false);
            Prim(PrimitiveType.Cube, "FrameL", win, new Vector3(-w * 0.5f, 0f, -0.03f), new Vector3(0.10f, h, 0.12f), matWoodDark, false);
            Prim(PrimitiveType.Cube, "FrameR", win, new Vector3(w * 0.5f, 0f, -0.03f), new Vector3(0.10f, h, 0.12f), matWoodDark, false);
            // Szprosy
            Prim(PrimitiveType.Cube, "MullionV", win, new Vector3(0f, 0f, -0.03f), new Vector3(0.06f, h, 0.08f), matWoodDark, false);
            Prim(PrimitiveType.Cube, "MullionH", win, new Vector3(0f, 0f, -0.03f), new Vector3(w, 0.06f, 0.08f), matWoodDark, false);
        }

        // =====================================================================
        // BAŁWAN I LATARNIA ULICZNA
        // =====================================================================

        void BuildSnowman(Transform parent, Vector3 pos, float rotY)
        {
            var sm = Group("Snowman", parent);
            sm.localPosition = pos;
            sm.localRotation = Quaternion.Euler(0f, rotY, 0f);

            Sph("Bottom", sm, new Vector3(0f, 0.48f, 0f), new Vector3(1.06f, 0.96f, 1.06f), matSnowSparkle);
            Sph("Middle", sm, new Vector3(0f, 1.18f, 0f), new Vector3(0.76f, 0.72f, 0.76f), matSnowSparkle);
            Sph("Head", sm, new Vector3(0f, 1.72f, 0f), new Vector3(0.52f, 0.50f, 0.52f), matSnowSparkle);

            // Szalik (torus + zwisający koniec)
            var scarfMesh = CreateTorusMesh(0.24f, 0.07f, 18, 10);
            MeshObj("ScarfRing", sm, scarfMesh, matCrimson, new Vector3(0f, 1.50f, 0f), Quaternion.identity, Vector3.one, false);
            var tail = Prim(PrimitiveType.Cube, "ScarfTail", sm, new Vector3(0.18f, 1.24f, -0.24f), new Vector3(0.13f, 0.44f, 0.06f), matCrimson, false);
            tail.transform.localRotation = Quaternion.Euler(-12f, 0f, -14f);

            // Nos z marchewki (stożek)
            var noseMesh = CreateFlutedConeMesh(0.065f, 0.34f, 8, 0.0f);
            MeshObj("CarrotNose", sm, noseMesh, matCarrot, new Vector3(0f, 1.72f, -0.24f), Quaternion.Euler(-90f, 0f, 0f), Vector3.one, false);

            // Oczy i guziki z węgielków
            Prim(PrimitiveType.Sphere, "EyeL", sm, new Vector3(-0.10f, 1.80f, -0.23f), Vector3.one * 0.065f, matCoal, false);
            Prim(PrimitiveType.Sphere, "EyeR", sm, new Vector3(0.10f, 1.80f, -0.23f), Vector3.one * 0.065f, matCoal, false);
            Prim(PrimitiveType.Sphere, "Btn1", sm, new Vector3(0f, 1.32f, -0.36f), Vector3.one * 0.075f, matCoal, false);
            Prim(PrimitiveType.Sphere, "Btn2", sm, new Vector3(0f, 1.14f, -0.37f), Vector3.one * 0.075f, matCoal, false);
            Prim(PrimitiveType.Sphere, "Btn3", sm, new Vector3(0f, 0.96f, -0.35f), Vector3.one * 0.075f, matCoal, false);

            // Cylinder na głowie
            var hat = Group("TopHat", sm);
            hat.localPosition = new Vector3(0.03f, 1.94f, 0f);
            hat.localRotation = Quaternion.Euler(-6f, 0f, -8f);
            Prim(PrimitiveType.Cylinder, "HatBrim", hat, new Vector3(0f, 0.03f, 0f), new Vector3(0.66f, 0.03f, 0.66f), matCoal, false);
            Prim(PrimitiveType.Cylinder, "HatCrown", hat, new Vector3(0f, 0.24f, 0f), new Vector3(0.42f, 0.22f, 0.42f), matCoal, false);
            Prim(PrimitiveType.Cylinder, "HatBand", hat, new Vector3(0f, 0.10f, 0f), new Vector3(0.44f, 0.055f, 0.44f), matCrimson, false);

            // Patykowe ręce
            var armL = Prim(PrimitiveType.Cylinder, "ArmL", sm, new Vector3(-0.56f, 1.34f, -0.05f), new Vector3(0.05f, 0.36f, 0.05f), matTrunk, false);
            armL.transform.localRotation = Quaternion.Euler(0f, 0f, 62f);
            var armR = Prim(PrimitiveType.Cylinder, "ArmR", sm, new Vector3(0.56f, 1.32f, -0.05f), new Vector3(0.05f, 0.36f, 0.05f), matTrunk, false);
            armR.transform.localRotation = Quaternion.Euler(0f, 0f, -56f);
        }

        void BuildStreetLantern(Transform parent, Vector3 pos)
        {
            var lp = Group("VictorianLantern", parent);
            lp.localPosition = pos;

            // Podstawa i słup
            Prim(PrimitiveType.Cylinder, "Base", lp, new Vector3(0f, 0.22f, 0f), new Vector3(0.36f, 0.22f, 0.36f), matIron, false);
            Prim(PrimitiveType.Cylinder, "Post", lp, new Vector3(0f, 1.72f, 0f), new Vector3(0.11f, 1.55f, 0.11f), matIron, false);
            Prim(PrimitiveType.Cube, "CrossBar", lp, new Vector3(0f, 2.95f, 0f), new Vector3(0.58f, 0.06f, 0.06f), matIron, false);

            // Świecąca klatka latarni
            Prim(PrimitiveType.Cube, "LanternBase", lp, new Vector3(0f, 3.24f, 0f), new Vector3(0.34f, 0.08f, 0.34f), matIron, false);
            Prim(PrimitiveType.Cube, "LanternGlass", lp, new Vector3(0f, 3.52f, 0f), new Vector3(0.28f, 0.46f, 0.28f), matLanternGlow, false);

            var capMesh = CreateFlutedConeMesh(0.28f, 0.26f, 4, 0f);
            MeshObj("LanternCap", lp, capMesh, matIron, new Vector3(0f, 3.74f, 0f), Quaternion.Euler(0f, 45f, 0f), Vector3.one, false);
            var snowCap = CreateFlutedConeMesh(0.27f, 0.15f, 4, 0f);
            MeshObj("LanternSnow", lp, snowCap, matSnowSparkle, new Vector3(0f, 3.84f, 0f), Quaternion.Euler(0f, 45f, 0f), Vector3.one, false);

            lanternLight = AddPointLight("LanternWarmLight", lp, new Vector3(0f, 3.50f, 0f),
                new Color(1f, 0.78f, 0.40f), 4.0f, 11f, shadows: true);
        }

        // =====================================================================
        // PŁOTEK, LAS W TLE I SANIE MIKOŁAJA NA NIEBIE
        // =====================================================================

        void BuildFenceAndForest(Transform parent)
        {
            var env = Group("ForestAndFence", parent);

            // Ośnieżony drewniany płotek
            Vector3[] fencePosts =
            {
                new Vector3(-3.8f, 0f, 3.6f),
                new Vector3(-2.5f, 0f, 3.3f),
                new Vector3(-1.2f, 0f, 3.4f),
                new Vector3(0.1f, 0f, 3.8f),
                new Vector3(1.4f, 0f, 4.3f),
            };
            for (int i = 0; i < fencePosts.Length; i++)
            {
                Prim(PrimitiveType.Cube, "FencePost_" + i, env, fencePosts[i] + Vector3.up * 0.45f, new Vector3(0.14f, 0.95f, 0.14f), matWoodDark, false);
                Sph("PostSnow_" + i, env, fencePosts[i] + Vector3.up * 0.95f, new Vector3(0.18f, 0.10f, 0.18f), matSnowSparkle);
                if (i < fencePosts.Length - 1)
                {
                    Vector3 mid = (fencePosts[i] + fencePosts[i + 1]) * 0.5f;
                    Vector3 diff = fencePosts[i + 1] - fencePosts[i];
                    float len = diff.magnitude;
                    Quaternion rot = Quaternion.LookRotation(diff) * Quaternion.Euler(0f, 90f, 0f);
                    var rail1 = Prim(PrimitiveType.Cube, "RailTop_" + i, env, mid + Vector3.up * 0.68f, new Vector3(len, 0.08f, 0.06f), matWood, false);
                    rail1.transform.localRotation = rot;
                    var rail2 = Prim(PrimitiveType.Cube, "RailBot_" + i, env, mid + Vector3.up * 0.34f, new Vector3(len, 0.08f, 0.06f), matWood, false);
                    rail2.transform.localRotation = rot;
                }
            }

            // Ośnieżone świerki w tle
            (Vector3 pos, float scale)[] pines =
            {
                (new Vector3(-5.8f, 0f, 5.2f), 1.15f),
                (new Vector3(-4.2f, 0f, 7.6f), 1.35f),
                (new Vector3(-1.8f, 0f, 8.8f), 1.25f),
                (new Vector3(0.8f, 0f, 9.6f), 1.45f),
                (new Vector3(3.4f, 0f, 11.0f), 1.35f),
                (new Vector3(9.6f, 0f, 6.2f), 1.30f),
                (new Vector3(11.4f, 0f, 3.0f), 1.15f),
                (new Vector3(8.5f, 0f, 9.8f), 1.55f),
                (new Vector3(-7.4f, 0f, 1.5f), 1.05f),
                (new Vector3(-6.2f, 0f, -2.5f), 0.95f),
                (new Vector3(7.4f, 0f, -2.8f), 0.90f),
                (new Vector3(9.2f, 0f, -0.4f), 1.10f),
                (new Vector3(-3.0f, 0f, 13.5f), 1.75f),
                (new Vector3(5.8f, 0f, 14.2f), 1.80f),
                (new Vector3(11.8f, 0f, 12.2f), 1.65f),
            };
            for (int i = 0; i < pines.Length; i++)
            {
                BuildBackgroundPine(env, pines[i].pos, pines[i].scale, i);
            }
        }

        void BuildBackgroundPine(Transform parent, Vector3 pos, float scale, int seed)
        {
            var t = Group("BgPine_" + seed, parent);
            t.localPosition = pos;
            t.localScale = Vector3.one * scale;

            Prim(PrimitiveType.Cylinder, "Trunk", t, new Vector3(0f, 0.55f, 0f), new Vector3(0.28f, 0.6f, 0.28f), matTrunk, false);
            for (int i = 0; i < 4; i++)
            {
                float frac = i / 3f;
                float y = Mathf.Lerp(0.8f, 3.1f, frac);
                float r = Mathf.Lerp(1.35f, 0.42f, frac);
                float h = Mathf.Lerp(1.35f, 0.95f, frac);
                var mesh = CreateFlutedConeMesh(r, h, 7, 0.08f);
                MeshObj("Tier_" + i, t, mesh, matPineDark, new Vector3(0f, y, 0f), Quaternion.Euler(0f, seed * 31f + i * 27f, 0f), Vector3.one, false);
                var snow = CreateFlutedConeMesh(r * 0.9f, h * 0.45f, 7, 0.06f);
                MeshObj("Snow_" + i, t, snow, matSnow, new Vector3(0f, y + h * 0.52f, 0f), Quaternion.Euler(0f, seed * 31f + i * 27f, 0f), Vector3.one, false);
            }
        }

        void BuildFlyingSleigh(Transform parent)
        {
            sleighOrbit = Group("SleighOrbit", parent);
            sleighOrbit.localPosition = new Vector3(3.5f, 7.6f, 11f);

            var sleigh = Group("SantaSleigh", sleighOrbit);
            sleigh.localPosition = new Vector3(0f, 0f, 8.5f);
            sleigh.localRotation = Quaternion.Euler(0f, 90f, 0f);

            var silMat = MakeLit(new Color(0.08f, 0.06f, 0.12f), 0.3f, 0.2f);
            // Korpus sań i płozy
            Prim(PrimitiveType.Cube, "Body", sleigh, new Vector3(0f, 0.18f, 0f), new Vector3(0.36f, 0.26f, 0.68f), silMat, false);
            Prim(PrimitiveType.Cube, "RunnerL", sleigh, new Vector3(-0.18f, 0f, 0.04f), new Vector3(0.05f, 0.05f, 0.85f), matGold, false);
            Prim(PrimitiveType.Cube, "RunnerR", sleigh, new Vector3(0.18f, 0f, 0.04f), new Vector3(0.05f, 0.05f, 0.85f), matGold, false);
            // Mikołaj + worek
            Prim(PrimitiveType.Sphere, "SantaSil", sleigh, new Vector3(0f, 0.42f, 0.08f), Vector3.one * 0.24f, matCrimson, false);
            Prim(PrimitiveType.Sphere, "SackSil", sleigh, new Vector3(0f, 0.40f, -0.18f), Vector3.one * 0.28f, silMat, false);

            // 3 renifery w zaprzęgu + czerwony świecący nosek Rudolfa
            var rudolphNose = MakeUnlit(new Color(2.5f, 0.22f, 0.22f));
            for (int i = 0; i < 3; i++)
            {
                float z = 0.95f + i * 0.62f;
                float y = 0.08f + Mathf.Sin(i * 1.4f) * 0.08f;
                Prim(PrimitiveType.Cube, "Reindeer_" + i, sleigh, new Vector3(0f, y, z), new Vector3(0.14f, 0.18f, 0.36f), silMat, false);
                Prim(PrimitiveType.Sphere, "Head_" + i, sleigh, new Vector3(0f, y + 0.14f, z + 0.18f), Vector3.one * 0.14f, silMat, false);
                if (i == 2)
                {
                    Prim(PrimitiveType.Sphere, "RudolphNose", sleigh, new Vector3(0f, y + 0.14f, z + 0.26f), Vector3.one * 0.075f, rudolphNose, false);
                }
            }
        }

        // =====================================================================
        // CZĄSTECZKI: PADAJĄCY ŚNIEG, DYM Z KOMINA I ZŁOTE ISKIERKI
        // =====================================================================

        void BuildParticles(Transform parent)
        {
            var fx = Group("AtmosphereParticles", parent);
            var softDot = CreateSoftRadialTexture(64);

            // 1. Padający śnieg
            var snowGo = new GameObject("Snowfall");
            snowGo.transform.SetParent(fx, false);
            snowGo.transform.localPosition = new Vector3(1.5f, 9.5f, 0.5f);
            var snowPs = snowGo.AddComponent<ParticleSystem>();
            var main = snowPs.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.13f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.88f, 0.95f, 1f, 0.72f),
                new Color(1f, 1f, 1f, 0.95f));
            main.maxParticles = 650;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = snowPs.emission;
            emission.rateOverTime = 78f;

            var shape = snowPs.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(24f, 1.5f, 20f);

            var vel = snowPs.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.55f, 0.25f);
            vel.y = new ParticleSystem.MinMaxCurve(-1.4f, -0.8f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);

            var noise = snowPs.noise;
            noise.enabled = true;
            noise.strength = 0.45f;
            noise.frequency = 0.35f;

            var snowRend = snowGo.GetComponent<ParticleSystemRenderer>();
            snowRend.sharedMaterial = MakeTransparentUnlit(Color.white, additive: false, tex: softDot);
            snowPs.Play();

            // 2. Złote magiczne iskierki wokół choinki
            var sparkGo = new GameObject("ChristmasSparkles");
            sparkGo.transform.SetParent(fx, false);
            sparkGo.transform.localPosition = new Vector3(2.35f, 1.8f, -0.55f);
            var sparkPs = sparkGo.AddComponent<ParticleSystem>();
            var sm = sparkPs.main;
            sm.loop = true;
            sm.prewarm = true;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.35f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            sm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.85f, 0.38f, 0.85f),
                new Color(1f, 0.96f, 0.78f, 0.95f));
            sm.maxParticles = 60;

            var se = sparkPs.emission;
            se.rateOverTime = 14f;

            var ss = sparkPs.shape;
            ss.shapeType = ParticleSystemShapeType.Sphere;
            ss.radius = 2.3f;

            var sv = sparkPs.velocityOverLifetime;
            sv.enabled = true;
            sv.y = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);

            var sRend = sparkGo.GetComponent<ParticleSystemRenderer>();
            sRend.sharedMaterial = MakeTransparentUnlit(new Color(1.5f, 1.25f, 0.55f, 0.9f), additive: true, tex: softDot);
            sparkPs.Play();
        }

        void BuildChimneySmoke(Transform chimneyParent, Vector3 localPos)
        {
            var softDot = CreateSoftRadialTexture(64);
            var go = new GameObject("ChimneySmoke");
            go.transform.SetParent(chimneyParent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.0f, 6.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.52f);
            main.startColor = new Color(0.76f, 0.82f, 0.92f, 0.24f);
            main.maxParticles = 45;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = 7f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 12f;
            sh.radius = 0.2f;
            sh.rotation = new Vector3(-90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.35f, -0.15f);
            vel.y = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
            vel.z = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.8f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.85f, 0.88f, 0.96f), 0f), new GradientColorKey(new Color(0.65f, 0.72f, 0.85f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.28f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = MakeTransparentUnlit(Color.white, additive: false, tex: softDot);
            ps.Play();
        }

        // =====================================================================
        // PROCEDURALNE MESHE 3D I TEKSTURY
        // =====================================================================

        Mesh CreateSnowTerrainMesh(float width, float depth, int segX, int segZ)
        {
            var verts = new Vector3[(segX + 1) * (segZ + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segX * segZ * 6];

            int v = 0;
            for (int iz = 0; iz <= segZ; iz++)
            {
                float fz = iz / (float)segZ;
                float z = (fz - 0.5f) * depth;
                for (int ix = 0; ix <= segX; ix++)
                {
                    float fx = ix / (float)segX;
                    float x = (fx - 0.5f) * width;

                    // Płaska polana wokół choinki i chatki, wzgórza śnieżne na dalszym planie
                    float distFromClearing = Vector2.Distance(new Vector2(x, z), new Vector2(1.5f, -3.5f));
                    float rimMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5.5f, 16.5f, distFromClearing));
                    float hills = (Mathf.Sin(x * 0.22f) * Mathf.Cos(z * 0.20f) + 0.5f * Mathf.Sin(x * 0.41f + z * 0.33f)) * 1.45f;
                    float backSlope = Mathf.Max(0f, (z - 4.5f) * 0.14f);
                    float microDrift = Mathf.Sin(x * 0.85f + z * 0.7f) * 0.05f;

                    float y = Mathf.Max(0f, hills * rimMask + backSlope) + microDrift * (1f - 0.5f * rimMask);
                    verts[v] = new Vector3(x, y, z);
                    uvs[v] = new Vector2(fx, fz);
                    v++;
                }
            }

            int ti = 0;
            for (int iz = 0; iz < segZ; iz++)
            for (int ix = 0; ix < segX; ix++)
            {
                int a = iz * (segX + 1) + ix;
                int b = a + 1;
                int c = a + (segX + 1);
                int d = c + 1;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
            }

            return RegisterMesh("SnowTerrainMesh", verts, tris, uvs);
        }

        Mesh CreateFlutedConeMesh(float radius, float height, int lobes, float fluteDepth)
        {
            int segs = Mathf.Max(12, lobes * 3);
            var verts = new List<Vector3>();
            var tris = new List<int>();

            int apex = 0;
            verts.Add(new Vector3(0f, height, 0f));

            int ringStart = verts.Count;
            for (int i = 0; i <= segs; i++)
            {
                float ang = (i / (float)segs) * Mathf.PI * 2f;
                float wave = fluteDepth > 0f ? 1f + Mathf.Sin(ang * lobes) * fluteDepth : 1f;
                float droop = fluteDepth > 0f ? -Mathf.Max(0f, Mathf.Sin(ang * lobes)) * (height * 0.08f) : 0f;
                verts.Add(new Vector3(Mathf.Cos(ang) * radius * wave, droop, Mathf.Sin(ang) * radius * wave));
            }

            for (int i = 0; i < segs; i++)
            {
                tris.Add(apex);
                tris.Add(ringStart + i + 1);
                tris.Add(ringStart + i);
            }

            // Dolna zaślepka
            int botCenter = verts.Count;
            verts.Add(new Vector3(0f, 0f, 0f));
            for (int i = 0; i < segs; i++)
            {
                tris.Add(botCenter);
                tris.Add(ringStart + i);
                tris.Add(ringStart + i + 1);
            }

            return RegisterMesh("FlutedConeMesh", verts.ToArray(), tris.ToArray());
        }

        Mesh CreateStar3DMesh(float outerR, float innerR, float depth)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();

            Vector3 front = new Vector3(0f, 0f, -depth);
            Vector3 back = new Vector3(0f, 0f, depth);
            Vector3[] ring = new Vector3[10];
            for (int i = 0; i < 10; i++)
            {
                float ang = (i * 36f + 90f) * Mathf.Deg2Rad;
                float r = (i % 2 == 0) ? outerR : innerR;
                ring[i] = new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, 0f);
            }

            // Płasko cieniowane fasety dla pięknego połysku złota
            for (int i = 0; i < 10; i++)
            {
                Vector3 a = ring[i];
                Vector3 b = ring[(i + 1) % 10];

                int fi = verts.Count;
                verts.Add(front); verts.Add(b); verts.Add(a);
                tris.Add(fi); tris.Add(fi + 1); tris.Add(fi + 2);

                int bi = verts.Count;
                verts.Add(back); verts.Add(a); verts.Add(b);
                tris.Add(bi); tris.Add(bi + 1); tris.Add(bi + 2);
            }

            return RegisterMesh("Star3DMesh", verts.ToArray(), tris.ToArray());
        }

        Mesh CreateTorusMesh(float majorR, float minorR, int majorSegs, int minorSegs)
        {
            var verts = new Vector3[(majorSegs + 1) * (minorSegs + 1)];
            var tris = new int[majorSegs * minorSegs * 6];

            int idx = 0;
            for (int i = 0; i <= majorSegs; i++)
            {
                float u = (i / (float)majorSegs) * Mathf.PI * 2f;
                Vector3 center = new Vector3(Mathf.Cos(u) * majorR, 0f, Mathf.Sin(u) * majorR);
                Vector3 radial = new Vector3(Mathf.Cos(u), 0f, Mathf.Sin(u));
                for (int j = 0; j <= minorSegs; j++)
                {
                    float v = (j / (float)minorSegs) * Mathf.PI * 2f;
                    verts[idx++] = center + radial * (Mathf.Cos(v) * minorR) + Vector3.up * (Mathf.Sin(v) * minorR);
                }
            }

            int ti = 0;
            int stride = minorSegs + 1;
            for (int i = 0; i < majorSegs; i++)
            for (int j = 0; j < minorSegs; j++)
            {
                int a = i * stride + j;
                int b = (i + 1) * stride + j;
                int c = (i + 1) * stride + j + 1;
                int d = i * stride + j + 1;
                tris[ti++] = a; tris[ti++] = d; tris[ti++] = c;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
            }

            return RegisterMesh("TorusMesh", verts, tris);
        }

        Mesh CreatePitchedRoofMesh(float width, float height, float depth)
        {
            float hw = width * 0.5f;
            float hd = depth * 0.5f;
            Vector3 fl = new Vector3(-hw, 0f, -hd);
            Vector3 fr = new Vector3(hw, 0f, -hd);
            Vector3 ft = new Vector3(0f, height, -hd);
            Vector3 bl = new Vector3(-hw, 0f, hd);
            Vector3 br = new Vector3(hw, 0f, hd);
            Vector3 bt = new Vector3(0f, height, hd);

            var verts = new List<Vector3>();
            var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Tri(a, b, c); Tri(a, c, d);
            }

            Tri(fl, ft, fr);            // szczyt przedni
            Tri(br, bt, bl);            // szczyt tylny
            Quad(bl, bt, ft, fl);       // lewa połać
            Quad(fr, ft, bt, br);       // prawa połać
            Quad(fl, fr, br, bl);       // spód

            return RegisterMesh("PitchedRoofMesh", verts.ToArray(), tris.ToArray());
        }

        Mesh CreateSkyDomeMesh(float radius, int lonSegs, int latSegs)
        {
            var verts = new Vector3[(lonSegs + 1) * (latSegs + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[lonSegs * latSegs * 6];

            int idx = 0;
            for (int lat = 0; lat <= latSegs; lat++)
            {
                float v = lat / (float)latSegs;
                float phi = Mathf.Lerp(-0.08f, Mathf.PI * 0.5f, v);
                float y = Mathf.Sin(phi) * radius;
                float r = Mathf.Cos(phi) * radius;
                for (int lon = 0; lon <= lonSegs; lon++)
                {
                    float u = lon / (float)lonSegs;
                    float theta = u * Mathf.PI * 2f;
                    verts[idx] = new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r);
                    uvs[idx] = new Vector2(u, v);
                    idx++;
                }
            }

            int ti = 0;
            int stride = lonSegs + 1;
            for (int lat = 0; lat < latSegs; lat++)
            for (int lon = 0; lon < lonSegs; lon++)
            {
                int a = lat * stride + lon;
                int b = a + 1;
                int c = a + stride;
                int d = c + 1;
                // Odwrócone normalne (widoczne od wewnątrz kopuły)
                tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                tris[ti++] = b; tris[ti++] = d; tris[ti++] = c;
            }

            return RegisterMesh("SkyDomeMesh", verts, tris, uvs);
        }

        Mesh CreateWaveRibbonMesh(float length, float height, int segs, float waveAmp)
        {
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float f = i / (float)segs;
                float x = (f - 0.5f) * length;
                float z = Mathf.Sin(f * Mathf.PI * 2.5f) * waveAmp;
                float yWave = Mathf.Cos(f * Mathf.PI * 2f) * 0.45f;
                verts[i * 2] = new Vector3(x, yWave, z);
                verts[i * 2 + 1] = new Vector3(x, height + yWave, z);
                uvs[i * 2] = new Vector2(f, 0f);
                uvs[i * 2 + 1] = new Vector2(f, 1f);
            }

            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                tris[ti++] = b; tris[ti++] = d; tris[ti++] = c;
            }

            return RegisterMesh("AuroraRibbonMesh", verts, tris, uvs);
        }

        Texture2D CreateVerticalGradientTexture(Color bottom, Color mid, Color top)
        {
            var tex = new Texture2D(2, 128, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.DontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 128; y++)
            {
                float t = y / 127f;
                Color c = t < 0.35f
                    ? Color.Lerp(bottom, mid, t / 0.35f)
                    : Color.Lerp(mid, top, (t - 0.35f) / 0.65f);
                tex.SetPixel(0, y, c);
                tex.SetPixel(1, y, c);
            }
            tex.Apply();
            ownedResources.Add(tex);
            return tex;
        }

        Texture2D CreateSoftRadialTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.DontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - dist);
                a = a * a * (3f - 2f * a);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            ownedResources.Add(tex);
            return tex;
        }

        Texture2D CreateAuroraRibbonTexture()
        {
            var tex = new Texture2D(128, 64, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.DontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 64; y++)
            {
                float fy = y / 63f;
                float vertFade = Mathf.Sin(fy * Mathf.PI) * Mathf.Pow(1f - fy, 0.55f);
                for (int x = 0; x < 128; x++)
                {
                    float fx = x / 127f;
                    float horizFade = Mathf.Sin(fx * Mathf.PI);
                    float streaks = 0.6f + 0.4f * Mathf.Sin(fx * 38f) * Mathf.Sin(fx * 17f + 1.2f);
                    float a = Mathf.Clamp01(vertFade * horizFade * streaks);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            ownedResources.Add(tex);
            return tex;
        }

        Mesh RegisterMesh(string name, Vector3[] verts, int[] tris, Vector2[] uvs = null)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            m.vertices = verts;
            m.triangles = tris;
            if (uvs != null) m.uv = uvs;
            m.RecalculateNormals();
            m.RecalculateBounds();
            ownedResources.Add(m);
            return m;
        }

        // =====================================================================
        // POMOCNICZE FABRYKI OBIEKTÓW
        // =====================================================================

        static Transform Group(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static GameObject MeshObj(string name, Transform parent, Mesh mesh, Material mat,
            Vector3 pos, Quaternion rot, Vector3 scale, bool castShadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale,
            Material mat, bool castShadows = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        static GameObject Sph(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat) =>
            Prim(PrimitiveType.Sphere, name, parent, pos, scale, mat, true);

        static Light AddPointLight(string name, Transform parent, Vector3 pos, Color color,
            float intensity, float range, bool shadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }
    }
}
