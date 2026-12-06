// Modele domowników: Kenney Mini Characters (tata, dziecko) i Kenney Cube Pets (pies), CC0.
// Art/Kenney/Characters i Art/Kenney/Pets. Animacje z FBX: idle / walk / sprint (ludzie), idle / walk / run (pies).
using System.Linq;
using SantaHeist;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static partial class HouseBlockoutBuilder
{
    const string CharModelDir = Root + "/Art/Kenney/Characters";
    const string PetModelDir = Root + "/Art/Kenney/Pets";
    const string CharAnimDir = PrefabDir + "/Animators";

    /// Model postaci dla danego prefabu domownika (null = zostają stare manekiny z prymitywów).
    /// Mini Characters mają ogromne głowy (szerokość głowy ≈ 0,6 wzrostu) – wybrane modele z najwęższą głową.
    static string ResidentModelPath(string prefabName) => prefabName switch
    {
        "Resident_Parent" => CharModelDir + "/character-male-d.fbx",
        "Resident_Kid" => CharModelDir + "/character-female-c.fbx",
        "Resident_Dog" => PetModelDir + "/animal-dog.fbx",
        _ => null,
    };

    /// Wzrost modelu (m) przed skalą "Body" prefabu (dziecko ma Body × 0,75).
    /// Większy wzrost = szersza głowa: przy 1,25 m głowa taty ma ok. 0,79 m (jeszcze mieści się w drzwiach).
    static float ResidentModelHeight(string prefabName) => prefabName switch
    {
        "Resident_Parent" => 1.25f,
        "Resident_Kid" => 1.2f, // × 0,75 ≈ 0,9 m
        "Resident_Dog" => 0.6f,
        _ => 1f,
    };

    /// Wstawia model Kenney pod "Body", skaluje do zadanej wysokości (m), podpina animacje.
    /// Zwraca false, gdy modelu nie ma w projekcie.
    static bool AddResidentModel(GameObject root, Transform body, string modelPath, float height, bool human,
        float walkSpeed, float runSpeed)
    {
        if (string.IsNullOrEmpty(modelPath) || AssetDatabase.LoadAssetAtPath<GameObject>(modelPath) == null) return false;
        PrepareCharacterImport(modelPath, human ? new[] { "idle", "walk", "sprint" } : new[] { "idle", "walk", "run" });
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);

        var model = (GameObject)Object.Instantiate(asset, body);
        model.name = "Model";
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;

        // wysokość modelu z siatek (w pozie spoczynkowej)
        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            float h = b.size.y / Mathf.Max(0.0001f, body.lossyScale.y);
            if (h > 0.01f) model.transform.localScale = Vector3.one * (height / h);
        }

        // materiał URP z teksturą kolorów Kenneya (jeden na model)
        var mat = CharacterMaterial(modelPath);
        foreach (var r in renderers)
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
        }

        var anim = model.GetComponent<Animator>();
        if (anim == null) anim = model.AddComponent<Animator>();
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        anim.runtimeAnimatorController = CharacterController(modelPath, human ? "sprint" : "run", walkSpeed, runSpeed);

        var ra = root.AddComponent<ResidentAnimator>();
        ra.animator = anim;
        return true;
    }

    /// Generic rig + zapętlone animacje ruchu.
    static void PrepareCharacterImport(string path, string[] loops)
    {
        var imp = AssetImporter.GetAtPath(path) as ModelImporter;
        if (imp == null) return;
        bool changed = false;
        if (imp.animationType != ModelImporterAnimationType.Generic)
        {
            imp.animationType = ModelImporterAnimationType.Generic;
            changed = true;
        }
        if (!imp.importAnimation)
        {
            imp.importAnimation = true;
            changed = true;
        }
        if (changed) imp.SaveAndReimport();

        var clips = imp.clipAnimations.Length > 0 ? imp.clipAnimations : imp.defaultClipAnimations;
        bool loopChanged = false;
        foreach (var c in clips)
        {
            bool loop = loops.Contains(c.name) || loops.Contains(c.takeName);
            if (c.loopTime != loop)
            {
                c.loopTime = loop;
                loopChanged = true;
            }
        }
        if (loopChanged || imp.clipAnimations.Length == 0)
        {
            imp.clipAnimations = clips;
            imp.SaveAndReimport();
        }
    }

    static Material CharacterMaterial(string modelPath)
    {
        string dir = System.IO.Path.GetDirectoryName(modelPath).Replace('\\', '/');
        string path = dir + "/M_" + System.IO.Path.GetFileName(dir) + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Textures/colormap.png");
        if (tex != null) mat.SetTexture("_BaseMap", tex);
        mat.SetFloat("_Smoothness", 0.1f);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static AnimationClip CharacterClip(string modelPath, string name) =>
        AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>()
            .FirstOrDefault(c => c.name == name && !c.name.StartsWith("__preview__"));

    /// Animator: parametr Speed (m/s) → blend idle / walk / bieg.
    static AnimatorController CharacterController(string modelPath, string runClip, float walkSpeed, float runSpeed)
    {
        EnsureFolder(CharAnimDir);
        string path = $"{CharAnimDir}/{System.IO.Path.GetFileNameWithoutExtension(modelPath)}.controller";
        // Nie kasujemy pliku: domy i sceny trzymają odwołanie do tego animatora – po skasowaniu
        // zostawało puste ("Animator is not playing an AnimatorController") i postacie stały bez animacji.
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (ctrl == null) ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        foreach (var old in AssetDatabase.LoadAllAssetsAtPath(path).OfType<BlendTree>().ToArray())
            Object.DestroyImmediate(old, true);
        var oldSm = ctrl.layers[0].stateMachine;
        foreach (var st in oldSm.states.ToArray()) oldSm.RemoveState(st.state);
        if (!ctrl.parameters.Any(p => p.name == "Speed"))
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);

        var tree = new BlendTree
        {
            name = "Locomotion",
            blendType = BlendTreeType.Simple1D,
            blendParameter = "Speed",
            useAutomaticThresholds = false,
            hideFlags = HideFlags.HideInHierarchy,
        };
        AssetDatabase.AddObjectToAsset(tree, ctrl);
        var idle = CharacterClip(modelPath, "idle");
        var walk = CharacterClip(modelPath, "walk");
        var run = CharacterClip(modelPath, runClip);
        if (idle != null) tree.AddChild(idle, 0f);
        if (walk != null) tree.AddChild(walk, walkSpeed);
        if (run != null) tree.AddChild(run, runSpeed);

        var sm = ctrl.layers[0].stateMachine;
        var state = sm.AddState("Locomotion");
        state.motion = tree;
        sm.defaultState = state;
        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssetIfDirty(ctrl);
        return ctrl;
    }
}
