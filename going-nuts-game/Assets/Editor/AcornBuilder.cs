using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Going Nuts: places collectible acorns along parkour route part 1.
// Menu: Going Nuts > Расставить жёлуди
// Uses Assets/Imported/Acorn/acorn.glb if it exists, otherwise a simple built-in acorn.
public static class AcornBuilder
{
    const string RootName = "GN_Acorns";
    const string AcornModel = "Assets/Imported/Acorn/acorn.glb";
    const string MatDir = "Assets/GoingNuts/Materials";
    const float AcornHeight = 0.6f;

    // relative to the end of the jump plank: x, height, z (same frame as ParkourRouteBuilder)
    static readonly Vector3[] Spots =
    {
        new Vector3(0f, 1.0f, 0f),        // end of the plank
        new Vector3(0f, 0.4f, 6f),        // first mini island
        new Vector3(1.4f, 0.8f, 13f),     // on the log
        new Vector3(-0.5f, 1.8f, 19.5f),  // rock
        new Vector3(-2.8f, 2.9f, 23f),    // rock
        new Vector3(-2f, 3.6f, 29.5f),    // Опушка
        new Vector3(1.5f, 8.5f, 36f),     // in the air above the mushroom (bonus)
        new Vector3(3f, 10f, 39f),        // high island
        new Vector3(4.6f, 10.2f, 42.8f),  // log
        new Vector3(6.6f, 10.6f, 47.6f),  // Грибная поляна
        new Vector3(6f, 11f, 57f),        // inside the updraft
        new Vector3(6f, 15f, 57f),        // top of the updraft (bonus)
        new Vector3(6f, 11f, 63.5f),      // on the glide line
        new Vector3(6.6f, 8f, 70.6f),     // Восходящий поток
        new Vector3(3f, 9.2f, 75.5f),     // stepping stones
        new Vector3(0f, 10.4f, 79.5f),
        new Vector3(-3f, 11.6f, 83.5f),
        new Vector3(-4.5f, 12.8f, 88f),
        new Vector3(-3.3f, 12.7f, 95f),   // trunk bridge
        new Vector3(-2f, 12.7f, 100f),
        new Vector3(2f, 13.2f, 112f),     // foot of the Great Tree
        new Vector3(-4f, 13.2f, 116f),
        new Vector3(6.5f, 14.8f, 121f)    // hidden between the roots
    };

    [MenuItem("Going Nuts/Расставить жёлуди", false, 6)]
    public static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Place acorns");
        int group = Undo.GetCurrentGroup();

        GameObject old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        Vector3 start = ParkourRouteBuilder.FindPlankEnd();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AcornModel);
        if (prefab == null) Debug.LogWarning("Going Nuts: " + AcornModel + " не найден, использую простой жёлудь.");

        Transform root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Place acorns");

        for (int i = 0; i < Spots.Length; i++)
            CreateAcorn(root, start + Spots[i], "Acorn_" + (i + 1), prefab);

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("Going Nuts: расставлено желудей: " + Spots.Length + ". Не забудь Ctrl+S.");
    }

    // one collectible acorn: trigger, model (or simple fallback), glow and AcornPickup
    internal static GameObject CreateAcorn(Transform parent, Vector3 position, string name, GameObject prefab)
    {
        GameObject acorn = new GameObject(name);
        acorn.transform.SetParent(parent, false);
        acorn.transform.position = position;

        SphereCollider col = acorn.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = 0.7f;

        Transform visual = new GameObject("Visual").transform;
        visual.SetParent(acorn.transform, false);
        if (prefab != null) AddModel(prefab, visual);
        else AddSimpleAcorn(visual);

        // soft warm glow so acorns are easy to spot
        Light glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(acorn.transform, false);
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.8f, 0.45f);
        glow.range = 2.2f;
        glow.intensity = 1.2f;
        glow.shadows = LightShadows.None;

        AcornPickup pickup = acorn.AddComponent<AcornPickup>();
        pickup.visual = visual;
        pickup.spinSpeed = 90f;
        pickup.bobHeight = 0.12f;
        return acorn;
    }

    internal static GameObject LoadAcornModel()
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(AcornModel);
    }

    static void AddModel(GameObject prefab, Transform parent)
    {
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.transform.position = Vector3.zero;
        Renderer[] rs = inst.GetComponentsInChildren<Renderer>();
        Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(Vector3.zero, Vector3.one);
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        float s = AcornHeight / Mathf.Max(b.size.y, 0.0001f);
        inst.transform.localScale *= s;
        inst.transform.SetParent(parent, false);
        inst.transform.localPosition = -b.center * s; // centered on the pickup
        foreach (Collider c in inst.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        foreach (Renderer r in inst.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static void AddSimpleAcorn(Transform parent)
    {
        Material nut = Mat("Acorn", new Color(0.62f, 0.38f, 0.17f));
        Material cap = Mat("Acorn_Cap", new Color(0.38f, 0.27f, 0.16f));
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.transform.SetParent(parent, false);
        body.transform.localScale = new Vector3(0.4f, 0.5f, 0.4f);
        body.GetComponent<Renderer>().sharedMaterial = nut;
        GameObject c = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(c.GetComponent<Collider>());
        c.transform.SetParent(parent, false);
        c.transform.localPosition = new Vector3(0f, 0.17f, 0f);
        c.transform.localScale = new Vector3(0.45f, 0.22f, 0.45f);
        c.GetComponent<Renderer>().sharedMaterial = cap;
    }

    static Material Mat(string name, Color color)
    {
        string path = MatDir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        if (!AssetDatabase.IsValidFolder(MatDir)) return m;
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
