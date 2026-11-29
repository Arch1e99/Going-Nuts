using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// New flying-squirrel model (Blender-generated, see Tools/Blender/make_new_squirrel.py).
// Adds it next to the old model under Player/Body and toggles between them.
// The old model and its animator setup are never deleted or modified (only hidden).
public static class NewSquirrelSetup
{
    public const string Folder = "Assets/Models/NewSquirrel";
    public const string FbxPath = Folder + "/NewSquirrel.fbx";
    public const string ControllerPath = Folder + "/NewSquirrelAnimator.controller";
    public const string MaterialFolder = Folder + "/Materials";
    public const string PivotName = "NewSquirrel";

    static readonly string[] States = { "Idle", "Run", "Jump", "Glide", "Fall", "Perch", "Climb" };

    static readonly (string name, Color color, float smooth)[] Materials =
    {
        ("SQ_Fur", Hex("C8915A"), 0.15f),
        ("SQ_FurDark", Hex("8E5E36"), 0.15f),
        ("SQ_Belly", Hex("F4E3C3"), 0.15f),
        ("SQ_Pink", Hex("F2A5A8"), 0.25f),
        ("SQ_Eye", Hex("1E1714"), 0.85f),
        ("SQ_EyeShine", Hex("FFFFFF"), 0.6f),
    };

    // ------------------------------------------------------------------ menu

    [MenuItem("Going Nuts/Белка/Новая модель (летяга)", false, 7)]
    public static void UseNewModel()
    {
        Transform body = FindBody();
        if (body == null) return;
        Transform pivot = body.Find(PivotName);
        if (pivot == null) pivot = Build(body);
        if (pivot == null) return;
        SetActive(body, true);
        Debug.Log("Going Nuts: включена НОВАЯ модель белки. Вернуть старую: Going Nuts → Белка → Старая модель. Не забудьте сохранить сцену (Ctrl+S).");
    }

    [MenuItem("Going Nuts/Белка/Старая модель", false, 8)]
    public static void UseOldModel()
    {
        Transform body = FindBody();
        if (body == null) return;
        SetActive(body, false);
        Debug.Log("Going Nuts: включена СТАРАЯ модель белки. Не забудьте сохранить сцену (Ctrl+S).");
    }

    [MenuItem("Going Nuts/Белка/Пересобрать новую модель", false, 29)]
    public static void RebuildNewModel()
    {
        Transform body = FindBody();
        if (body == null) return;
        Transform pivot = body.Find(PivotName);
        bool wasActive = pivot == null || pivot.gameObject.activeSelf;
        if (pivot != null) Undo.DestroyObjectImmediate(pivot.gameObject);
        AssetDatabase.ImportAsset(FbxPath, ImportAssetOptions.ForceUpdate);
        pivot = Build(body);
        if (pivot == null) return;
        SetActive(body, wasActive);
        Debug.Log("Going Nuts: новая модель белки пересобрана.");
    }

    [MenuItem("Going Nuts/Белка/Новая модель (летяга)", true)]
    static bool ValidateNew() { Menu.SetChecked("Going Nuts/Белка/Новая модель (летяга)", IsNewActive() == true); return true; }

    [MenuItem("Going Nuts/Белка/Старая модель", true)]
    static bool ValidateOld() { Menu.SetChecked("Going Nuts/Белка/Старая модель", IsNewActive() == false); return true; }

    // ------------------------------------------------------------------ toggle

    static bool? IsNewActive()
    {
        GameObject player = GameObject.Find("Player");
        if (player == null) return null;
        PlayerController pc = player.GetComponent<PlayerController>();
        Transform body = pc != null && pc.body != null ? pc.body : player.transform.Find("Body");
        if (body == null) return null;
        Transform pivot = body.Find(PivotName);
        return pivot != null && pivot.gameObject.activeSelf;
    }

    static void SetActive(Transform body, bool useNew)
    {
        for (int i = 0; i < body.childCount; i++)
        {
            GameObject child = body.GetChild(i).gameObject;
            bool active = child.name == PivotName ? useNew : !useNew;
            if (child.activeSelf == active) continue;
            Undo.RecordObject(child, "Switch squirrel model");
            child.SetActive(active);
        }
        EditorSceneManager.MarkSceneDirty(body.gameObject.scene);
    }

    static Transform FindBody()
    {
        GameObject player = GameObject.Find("Player");
        if (player == null)
        {
            EditorUtility.DisplayDialog("Going Nuts", "На сцене нет объекта Player.", "OK");
            return null;
        }
        PlayerController pc = player.GetComponent<PlayerController>();
        Transform body = pc != null && pc.body != null ? pc.body : player.transform.Find("Body");
        if (body == null)
        {
            EditorUtility.DisplayDialog("Going Nuts", "У Player нет дочернего объекта Body.", "OK");
            return null;
        }
        return body;
    }

    // ------------------------------------------------------------------ build

    static Transform Build(Transform body)
    {
        GameObject model = PrepareAssets();
        if (model == null) return null;
        AnimatorController controller = BuildController();

        // Measure the old model before adding anything.
        Bounds? oldBounds = LocalBounds(body, body.Cast<Transform>().Where(t => t.name != PivotName && t.gameObject.activeInHierarchy));

        GameObject pivotGo = new GameObject(PivotName);
        Undo.RegisterCreatedObjectUndo(pivotGo, "Add new squirrel");
        pivotGo.transform.SetParent(body, false);

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
        instance.name = "NewSquirrelModel";
        instance.transform.SetParent(pivotGo.transform, false);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;

        // Use the bind pose (not whatever pose the FBX was saved in) for facing and size.
        SkinnedMeshRenderer smr = instance.GetComponentInChildren<SkinnedMeshRenderer>();
        Vector3? headPos = BindPosition(smr, "head");
        Vector3? hipsPos = BindPosition(smr, "hips");
        if (headPos.HasValue && hipsPos.HasValue)
        {
            Vector3 dir = pivotGo.transform.InverseTransformDirection(headPos.Value - hipsPos.Value);
            if (dir.z < 0f) instance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }

        // Scale to match the old model's footprint (or the capsule as a fallback).
        Bounds newBounds = BindBounds(smr, pivotGo.transform) ?? new Bounds(Vector3.zero, Vector3.one * 0.5f);
        float newSize = Mathf.Max(newBounds.size.x, newBounds.size.z);
        float targetSize;
        CapsuleCollider capsule = body.GetComponentInParent<CapsuleCollider>();
        if (oldBounds.HasValue) targetSize = Mathf.Max(oldBounds.Value.size.x, oldBounds.Value.size.z);
        else targetSize = capsule != null ? capsule.height * 0.6f : 1.2f;
        float scale = newSize > 1e-4f ? targetSize / newSize : 1f;
        instance.transform.localScale = Vector3.one * scale;

        // Feet on the bottom of the capsule (animations keep paws at the model origin).
        float footY;
        if (capsule != null)
        {
            Vector3 bottom = capsule.transform.TransformPoint(capsule.center + Vector3.down * (capsule.height * 0.5f));
            footY = body.InverseTransformPoint(bottom).y;
        }
        else footY = oldBounds.HasValue ? oldBounds.Value.min.y : 0f;
        pivotGo.transform.localPosition = new Vector3(0f, footY, 0f);

        Animator animator = instance.GetComponent<Animator>();
        if (animator == null) animator = instance.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Avatar>().FirstOrDefault();
        if (avatar != null) animator.avatar = avatar;

        NewSquirrelAnimator driver = pivotGo.AddComponent<NewSquirrelAnimator>();
        driver.animator = animator;

        foreach (Renderer r in instance.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            if (r is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
        }

        EditorSceneManager.MarkSceneDirty(body.gameObject.scene);
        Debug.Log($"Going Nuts: новая белка добавлена (масштаб {scale:0.###}, ступни на y={footY:0.###}).");
        return pivotGo.transform;
    }

    static GameObject PrepareAssets()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath) == null)
        {
            AssetDatabase.ImportAsset(FbxPath, ImportAssetOptions.ForceUpdate);
        }
        ModelImporter importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
        if (importer == null)
        {
            EditorUtility.DisplayDialog("Going Nuts", "Не найден " + FbxPath, "OK");
            return null;
        }

        if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder(Folder, "Materials");
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        bool changed = false;
        foreach (var (name, color, smooth) in Materials)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(lit) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = lit;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            mat.color = color;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(mat);

            var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), name);
            Dictionary<AssetImporter.SourceAssetIdentifier, Object> map = importer.GetExternalObjectMap();
            if (!map.TryGetValue(id, out Object existing) || existing != mat)
            {
                importer.AddRemap(id, mat);
                changed = true;
            }
        }
        AssetDatabase.SaveAssets();
        if (changed) importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
    }

    // Creates the controller or updates it in place (keeps its GUID, so scene references stay valid).
    public static AnimatorController BuildController()
    {
        Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        foreach (AnimationClip clip in AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<AnimationClip>())
        {
            if (clip.name.StartsWith("__preview__")) continue;
            string key = clip.name.Contains("|") ? clip.name.Substring(clip.name.LastIndexOf('|') + 1) : clip.name;
            clips[key] = clip;
        }
        if (clips.Count == 0) return AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        if (!controller.parameters.Any(p => p.name == "RunSpeed"))
        {
            controller.AddParameter("RunSpeed", AnimatorControllerParameterType.Float);
            AnimatorControllerParameter[] ps = controller.parameters;
            foreach (AnimatorControllerParameter p in ps) if (p.name == "RunSpeed") p.defaultFloat = 1f;
            controller.parameters = ps;
        }
        // Set by NewSquirrelAnimator from TreeClimb.Climbing (other scripts may set it too).
        if (!controller.parameters.Any(p => p.name == "Climbing"))
            controller.AddParameter("Climbing", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        for (int i = 0; i < States.Length; i++)
        {
            AnimatorState state = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == States[i]);
            if (state == null) state = sm.AddState(States[i], new Vector3(260f + 220f * (i % 3), 60f + 90f * (i / 3), 0f));
            if (clips.TryGetValue(States[i], out AnimationClip clip)) state.motion = clip;
            else Debug.LogWarning("Going Nuts: в FBX нет анимации " + States[i]);
            if (States[i] == "Run")
            {
                state.speedParameterActive = true;
                state.speedParameter = "RunSpeed";
            }
            if (i == 0) sm.defaultState = state;
        }
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    // ------------------------------------------------------------------ helpers

    static Bounds? LocalBounds(Transform space, IEnumerable<Transform> roots)
    {
        Bounds? result = null;
        foreach (Transform root in roots)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                Bounds wb = r.bounds;
                Vector3 c = wb.center, e = wb.extents;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = c + Vector3.Scale(e, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = space.InverseTransformPoint(corner);
                    if (result == null) result = new Bounds(p, Vector3.zero);
                    else { Bounds b = result.Value; b.Encapsulate(p); result = b; }
                }
            }
        }
        return result;
    }

    static Vector3? BindPosition(SkinnedMeshRenderer smr, string bone)
    {
        if (smr == null || smr.sharedMesh == null) return null;
        Matrix4x4[] bind = smr.sharedMesh.bindposes;
        for (int i = 0; i < smr.bones.Length && i < bind.Length; i++)
        {
            if (smr.bones[i] != null && smr.bones[i].name == bone)
                return smr.transform.TransformPoint(bind[i].inverse.GetColumn(3));
        }
        return null;
    }

    static Bounds? BindBounds(SkinnedMeshRenderer smr, Transform space)
    {
        if (smr == null || smr.sharedMesh == null) return null;
        Bounds? result = null;
        foreach (Vector3 v in smr.sharedMesh.vertices)
        {
            Vector3 p = space.InverseTransformPoint(smr.transform.TransformPoint(v));
            if (result == null) result = new Bounds(p, Vector3.zero);
            else { Bounds b = result.Value; b.Encapsulate(p); result = b; }
        }
        return result;
    }

    static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;
        foreach (Transform child in root)
        {
            Transform found = FindDeep(child, name);
            if (found != null) return found;
        }
        return null;
    }

    static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color c);
        return c;
    }
}

// Import settings for the Blender FBX: generic rig, axis conversion, looping clips with short names.
public class NewSquirrelImport : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(NewSquirrelSetup.Folder)) return;
        ModelImporter mi = (ModelImporter)assetImporter;
        mi.animationType = ModelImporterAnimationType.Generic;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.bakeAxisConversion = true;
        mi.importAnimation = true;
        mi.importBlendShapes = false;
        mi.importCameras = false;
        mi.importLights = false;
        mi.animationCompression = ModelImporterAnimationCompression.Optimal;
    }

    void OnPreprocessAnimation()
    {
        if (!assetPath.StartsWith(NewSquirrelSetup.Folder)) return;
        ModelImporter mi = (ModelImporter)assetImporter;
        ModelImporterClipAnimation[] clips = mi.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            string shortName = clip.name.Contains("|") ? clip.name.Substring(clip.name.LastIndexOf('|') + 1) : clip.name;
            clip.name = shortName;
            clip.loopTime = shortName != "Jump";
            clip.loopPose = false;
        }
        mi.clipAnimations = clips;
    }

    // After a re-export, add any new clips (e.g. Climb) to the existing controller automatically.
    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        if (!imported.Contains(NewSquirrelSetup.FbxPath)) return;
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(NewSquirrelSetup.ControllerPath) == null) return;
        EditorApplication.delayCall += () => NewSquirrelSetup.BuildController();
    }
}
