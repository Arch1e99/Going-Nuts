using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Going Nuts: parkour route, part 1 — from the start island's jump plank to the foot of the Great Tree.
// Menu: Going Nuts > Построить путь паркура (участок 1)
// Everything goes under one root object (GN_ParkourRoute_1), so it is easy to delete or rebuild.
public static partial class ParkourRouteBuilder
{
    const string RootName = "GN_ParkourRoute_1";
    const string GenDir = "Assets/GoingNuts/Generated";
    const string MatDir = "Assets/GoingNuts/Materials";
    const string BackupDir = "Assets/GoingNuts/Backups";
    const string NatureDir = "Assets/Imported/NaturePack/FBX/";
    const string KitRoot = "Assets/Imported/StylizedNature_MegaKit";
    const string KitDir = KitRoot + "/FBX (Unity)/";
    static bool HasKit => AssetDatabase.IsValidFolder(KitRoot + "/Materials") && AssetDatabase.LoadAssetAtPath<GameObject>(KitDir + "CommonTree_1.fbx") != null;
    const string CheckpointPrefab = "Assets/Prefabs/Checkpoint.prefab";
    const int GroundLayer = 6;

    static System.Random _rng;
    static Transform _root;
    static Vector3 _start;
    static Dictionary<string, Material> _mats;
    static int _islandCount;

    // =====================================================================
    // Menu
    // =====================================================================

    [MenuItem("Going Nuts/Построить путь паркура (участок 1)", false, 2)]
    public static void BuildFromMenu()
    {
        bool ok = EditorUtility.DisplayDialog(
            "Going Nuts",
            "Построить первый участок паркура от доски-трамплина до подножия Великого Дерева?\n\n" +
            "• Если участок уже есть, он пересоберётся заново.\n" +
            "• Сцена НЕ сохраняется автоматически: Ctrl+Z отменит всё, Ctrl+S сохранит.",
            "Построить", "Отмена");
        if (!ok) return;
        Build();
    }

    [MenuItem("Going Nuts/Удалить путь паркура (участок 1)", false, 22)]
    public static void Remove()
    {
        GameObject route = FindRoot(RootName);
        if (route != null) Undo.DestroyObjectImmediate(route);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    // =====================================================================
    // Route
    // =====================================================================

    static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        EnsureFolder(GenDir);
        EnsureFolder(MatDir);
        BackupScene(scene);

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Build parkour route 1");
        int undoGroup = Undo.GetCurrentGroup();

        GameObject old = FindRoot(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        _rng = new System.Random(777);
        _mats = new Dictionary<string, Material>();
        _islandCount = 0;
        _start = FindPlankEnd();

        _root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(_root.gameObject, "Build parkour route 1");

        // All positions below are relative to the end of the jump plank (x, top surface y, z).
        // Jump ≈ 2 m, double jump ≈ 4 m, glide falls 3 m/s.

        // --- 1. Опушка: easy hops over logs and rocks ---
        Transform s1 = Child(_root, "1_Opushka");
        MiniIsland(s1, P(0f, -0.6f, 6f), 2.6f);
        Log(s1, P(0.8f, -0.2f, 10.5f), P(2.0f, -0.2f, 15.5f), 0.45f);
        RockStep(s1, P(-0.5f, 0.8f, 19.5f), 2.6f);
        RockStep(s1, P(-2.8f, 1.9f, 23f), 2.4f);
        MiniIsland(s1, P(-3f, 2.6f, 28.5f), 3.4f);
        AddCheckpoint(s1, P(-3.5f, 2.6f, 28f), "Опушка");

        // --- 2. Грибы: a bouncy mushroom throws you up to a high log ---
        Transform s2 = Child(_root, "2_Griby");
        Mushroom(s2, P(0.5f, 2.6f, 33.5f), 1.6f);
        MiniIsland(s2, P(3f, 9f, 39f), 2.4f);
        Log(s2, P(3.8f, 8.95f, 41f), P(5.4f, 9.35f, 44.6f), 0.5f);
        MiniIsland(s2, P(6f, 9.6f, 47f), 3f);
        AddCheckpoint(s2, P(6f, 9.6f, 46.5f), "Грибная поляна");
        Signpost(s2, P(7.6f, 9.47f, 48.6f));

        // --- 3. Восходящий поток: glide into rising air to cross a big gap ---
        Transform s3 = Child(_root, "3_Potok");
        UpdraftColumn(s3, P(6f, -1f, 57f), 2.6f, 18f);
        MiniIsland(s3, P(6f, 7f, 70f), 4f);
        AddCheckpoint(s3, P(5.5f, 7f, 69f), "Восходящий поток");

        // --- 4. Камни-ступени and a fallen trunk bridge ---
        Transform s4 = Child(_root, "4_Stupeni");
        RockStep(s4, P(3f, 8.2f, 75.5f), 2.5f);
        RockStep(s4, P(0f, 9.4f, 79.5f), 2.4f);
        RockStep(s4, P(-3f, 10.6f, 83.5f), 2.4f);
        RockStep(s4, P(-4.5f, 11.8f, 88f), 2.8f);
        Log(s4, P(-4f, 11.7f, 91.5f), P(-1f, 11.7f, 104f), 0.75f);

        // --- 5. Подножие Великого Дерева ---
        Transform s5 = Child(_root, "5_Podnozhie");
        MiniIsland(s5, P(0f, 12.2f, 118f), 13f);
        AddCheckpoint(s5, P(-1f, 12.05f, 109f), "Подножие Великого Дерева");
        // the real Great Tree is built by its own menu; the placeholder only stands in until then
        if (FindRoot(GreatTreeRootName) == null) GreatTreePlaceholder(s5, P(0f, 12.2f, 122f));

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = _root.gameObject;
        Debug.Log("Going Nuts: путь паркура построен (версия кода: " + GoingNutsDiagnostics.CodeVersion + ")");
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
        Debug.Log("Going Nuts: участок паркура 1 построен. Сцена не сохранена: Ctrl+S, чтобы сохранить, Ctrl+Z, чтобы отменить.");
    }

    static Vector3 P(float x, float y, float z)
    {
        return _start + new Vector3(x, y, z);
    }

    internal static Vector3 FindPlankEnd()
    {
        GameObject island = FindRoot("GN_StartIsland");
        Transform plank = island != null ? island.transform.Find("Props/JumpPlank/Plank") : null;
        if (plank == null)
        {
            Debug.LogWarning("Going Nuts: доска-трамплин не найдена, маршрут начнётся от точки (0, 0.8, 25).");
            return new Vector3(0f, 0.8f, 25f);
        }
        Vector3 end = plank.position + plank.forward * (plank.lossyScale.z * 0.5f) + plank.up * (plank.lossyScale.y * 0.5f);
        return end;
    }

    // =====================================================================
    // Pieces
    // =====================================================================

    // small floating island; 'top' is the walking surface at the center
    static void MiniIsland(Transform parent, Vector3 top, float radius)
    {
        _islandCount++;
        float depth = Mathf.Clamp(radius * 1.6f, 3f, 16f);
        Mesh mesh = SaveMesh(MiniIslandMesh(radius, depth, _islandCount), GenDir + "/RouteIsland_" + _islandCount + ".asset");

        GameObject go = new GameObject("MiniIsland_" + _islandCount);
        go.transform.SetParent(parent, false);
        go.transform.position = top;
        go.layer = GroundLayer;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = new[]
        {
            Mat("Island_Grass", new Color(0.42f, 0.66f, 0.27f)),
            Mat("Island_Dirt", new Color(0.45f, 0.30f, 0.18f)),
            Mat("Island_Rock", new Color(0.47f, 0.45f, 0.43f))
        };
        go.AddComponent<MeshCollider>().sharedMesh = mesh;

        // decoration
        int grass = Mathf.RoundToInt(radius * 2.5f);
        for (int i = 0; i < grass; i++)
        {
            Vector3 p = top + RandomInDisc(radius * 0.8f);
            p.y = top.y + MiniTopHeight(p - top, radius) - 0.03f;
            string path;
            if (HasKit)
            {
                string[] kit = { "Grass_Wispy_Short", "Grass_Common_Short", "Grass_Wispy_Tall", "Flower_3_Group", "Flower_4_Group", "Clover_1" };
                path = KitDir + kit[_rng.Next(kit.Length)] + ".fbx";
            }
            else
            {
                path = NatureDir + (R(0f, 1f) < 0.7f ? (R(0f, 1f) < 0.5f ? "Grass" : "Grass_Short") : "Flowers") + ".fbx";
            }
            PlaceModel(path, go.transform, p, R(0.3f, 0.5f), R(0f, 360f), 0.02f);
        }
        if (radius >= 3f)
        {
            int bushes = radius > 6f ? 6 : 1;
            for (int i = 0; i < bushes; i++)
            {
                float a = R(0f, Mathf.PI * 2f);
                Vector3 p = top + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius * 0.78f;
                p.y = top.y + MiniTopHeight(p - top, radius);
                PlaceModel(HasKit ? KitDir + (R(0f, 1f) < 0.5f ? "Bush_Common" : "Bush_Common_Flowers") + ".fbx" : NatureDir + (R(0f, 1f) < 0.5f ? "Bush_1" : "BushBerries_1") + ".fbx", go.transform, p, R(0.8f, 1.2f), R(0f, 360f), 0.05f);
            }
        }
        // a few roots hanging below
        MeshBuilder roots = new MeshBuilder(1);
        int count = Mathf.Clamp(Mathf.RoundToInt(radius * 1.2f), 3, 10);
        for (int i = 0; i < count; i++)
        {
            float a = R(0f, Mathf.PI * 2f);
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            // roots grow out of the underside cone and hang down; they never reach further out
            // than the cone at their start depth, so from above they stay hidden under the
            // island and from the side they visibly come out of the rock
            float d = R(depth * 0.25f, depth * 0.6f);
            float coneR = MiniConeRadius(radius, depth, d);
            Vector3 p0 = dir * coneR * 0.55f + Vector3.down * d;
            Vector3 p1 = dir * coneR * 0.95f + Vector3.down * (d + R(0.6f, 1.2f));
            Vector3 p2 = dir * coneR * R(0.7f, 1f) + Vector3.down * (d + R(1.8f, Mathf.Max(2f, depth * 0.55f)));
            Tube(roots, Bezier(p0, p1, p2, 10), R(0.12f, 0.22f) * Mathf.Clamp(radius / 3f, 0.8f, 1.6f), 0.03f, 6);
        }
        Mesh rootMesh = SaveMesh(roots.Build("RouteIsland_Roots_" + _islandCount), GenDir + "/RouteIsland_Roots_" + _islandCount + ".asset");
        GameObject rootGo = new GameObject("Roots");
        rootGo.transform.SetParent(go.transform, false);
        rootGo.AddComponent<MeshFilter>().sharedMesh = rootMesh;
        rootGo.AddComponent<MeshRenderer>().sharedMaterial = Mat("Island_Roots", new Color(0.36f, 0.24f, 0.15f));
    }

    // smallest radius the underside of a MiniIslandMesh can have at depth d (jitter included)
    static float MiniConeRadius(float radius, float depth, float d)
    {
        if (d <= 0.45f) return radius * 0.85f;
        float u = Mathf.Pow(Mathf.Clamp01((d - 0.45f) / (depth - 0.45f)), 1f / 1.3f);
        return radius * 0.89f * 0.93f * 0.85f * Mathf.Pow(1f - u, 0.75f);
    }

    internal static float MiniTopHeight(Vector3 local, float radius)
    {
        float t = Mathf.Clamp01(new Vector2(local.x, local.z).magnitude / radius);
        return 0.25f * (1f - t * t) - 0.25f;
    }

    internal static Mesh MiniIslandMesh(float radius, float depth, int seed)
    {
        int segs = Mathf.Clamp(Mathf.RoundToInt(radius * 7f), 14, 64);
        int rings = Mathf.Clamp(Mathf.RoundToInt(radius * 0.8f), 2, 10);
        const int layers = 6;
        MeshBuilder mb = new MeshBuilder(3);

        float RimF(float a) => radius * (1f + 0.07f * Mathf.Sin(3f * a + seed) + 0.04f * Mathf.Sin(5f * a + seed * 2.3f));

        Vector3[,] top = new Vector3[rings + 1, segs];
        for (int i = 0; i <= rings; i++)
        {
            for (int s = 0; s < segs; s++)
            {
                float a = (s + (i % 2) * 0.5f * (i < rings ? 1 : 0)) * Mathf.PI * 2f / segs;
                float r = RimF(a) * i / rings;
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                p.y = MiniTopHeight(p, radius) + (i > 0 && i < rings ? 0.06f * Jit(i + seed * 13, s) : 0f);
                top[i, s] = p;
            }
        }
        for (int s = 0; s < segs; s++)
        {
            int s1 = (s + 1) % segs;
            mb.Tri(top[0, 0], top[1, s], top[1, s1], 0, Vector3.up);
        }
        for (int i = 1; i < rings; i++)
        {
            for (int s = 0; s < segs; s++)
            {
                int s1 = (s + 1) % segs;
                mb.Tri(top[i, s], top[i, s1], top[i + 1, s], 0, Vector3.up);
                mb.Tri(top[i, s1], top[i + 1, s1], top[i + 1, s], 0, Vector3.up);
            }
        }

        Vector3[,] side = new Vector3[layers, segs];
        for (int s = 0; s < segs; s++) side[0, s] = top[rings, s];
        for (int k = 1; k < layers; k++)
        {
            for (int s = 0; s < segs; s++)
            {
                float a = s * Mathf.PI * 2f / segs;
                Vector3 rim = top[rings, s];
                if (k == 1)
                {
                    side[k, s] = new Vector3(rim.x * 0.98f, rim.y - 0.45f, rim.z * 0.98f);
                    continue;
                }
                float u = (k - 1f) / (layers - 1f);
                float d = 0.45f + (depth - 0.45f) * Mathf.Pow(u, 1.3f);
                float shrink = Mathf.Pow(1f - u, 0.75f) * 0.93f * (1f + 0.15f * Jit(k + seed * 7, s));
                float r = RimF(a) * shrink;
                side[k, s] = new Vector3(Mathf.Cos(a) * r, -d + 0.25f * Jit(s, k + seed), Mathf.Sin(a) * r);
            }
        }
        Vector3 tip = new Vector3(0.3f * Jit(seed, 1), -depth - 0.8f, 0.3f * Jit(seed, 2));
        for (int k = 0; k < layers - 1; k++)
        {
            for (int s = 0; s < segs; s++)
            {
                int s1 = (s + 1) % segs;
                int sub = k == 0 ? 0 : k <= 1 ? 1 : 2;
                if (sub == 2 && Jit(k * 3 + seed, s) > 0.6f) sub = 1;
                SideTri(mb, side[k, s], side[k, s1], side[k + 1, s], sub);
                SideTri(mb, side[k, s1], side[k + 1, s1], side[k + 1, s], sub);
            }
        }
        for (int s = 0; s < segs; s++)
        {
            int s1 = (s + 1) % segs;
            SideTri(mb, side[layers - 1, s], side[layers - 1, s1], tip, 2);
        }
        return mb.Build("RouteIsland_" + seed);
    }

    static void SideTri(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, int sub)
    {
        Vector3 m = (a + b + c) / 3f;
        mb.Tri(a, b, c, sub, new Vector3(m.x, 0f, m.z) + Vector3.down * 0.5f);
    }

    // floating log; 'from' and 'to' are points on its TOP line
    static void Log(Transform parent, Vector3 from, Vector3 to, float radius)
    {
        Vector3 down = Vector3.down * radius;
        Vector3 a = from + down, b = to + down;
        Vector3 dir = b - a;
        float len = dir.magnitude;
        GameObject log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        log.name = "Log";
        log.transform.SetParent(parent, false);
        log.transform.position = (a + b) * 0.5f;
        log.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir.normalized) * Quaternion.Euler(0f, R(0f, 360f), 0f);
        log.transform.localScale = new Vector3(radius * 2f, len * 0.5f, radius * 2f);
        log.GetComponent<Renderer>().sharedMaterial = Mat("Bark", new Color(0.42f, 0.29f, 0.18f));
        log.layer = GroundLayer;

        // light wood rings at the ends
        Material ring = Mat("Wood_Cut", new Color(0.86f, 0.7f, 0.47f));
        for (int e = -1; e <= 1; e += 2)
        {
            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.name = "LogEnd";
            Object.DestroyImmediate(cap.GetComponent<Collider>());
            cap.transform.SetParent(log.transform, false);
            cap.transform.localPosition = new Vector3(0f, e * 1.0f, 0f);
            cap.transform.localScale = new Vector3(0.96f, 0.01f, 0.96f);
            cap.GetComponent<Renderer>().sharedMaterial = ring;
        }
        // moss patches and a little mushroom on top
        Material moss = Mat("Moss", new Color(0.33f, 0.55f, 0.2f));
        int patches = Mathf.Max(1, Mathf.RoundToInt(len / 2.5f));
        for (int i = 0; i < patches; i++)
        {
            float t = R(0.15f, 0.85f);
            Vector3 p = Vector3.Lerp(from, to, t) + Vector3.down * 0.06f;
            GameObject m = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            m.name = "Moss";
            Object.DestroyImmediate(m.GetComponent<Collider>());
            m.transform.SetParent(parent, false);
            m.transform.position = p;
            m.transform.localScale = new Vector3(radius * 1.4f, 0.18f, radius * 1.6f);
            m.transform.rotation = Quaternion.LookRotation(dir.normalized);
            m.GetComponent<Renderer>().sharedMaterial = moss;
        }
    }

    // a mossy rock you can stand on; 'top' is roughly the walking surface
    static void RockStep(Transform parent, Vector3 top, float width)
    {
        string[] kinds = { "Rock_Moss_1", "Rock_Moss_2", "Rock_Moss_3", "Rock_Moss_5" };
        string[] kitKinds = { "Rock_Medium_1", "Rock_Medium_2", "Rock_Medium_3" };
        string rockPath = HasKit ? KitDir + kitKinds[_rng.Next(kitKinds.Length)] + ".fbx" : NatureDir + kinds[_rng.Next(kinds.Length)] + ".fbx";
        float height = width * 0.55f;
        GameObject holder = PlaceModelFit(rockPath, parent, top + Vector3.down * height, new Vector3(width, height, width), R(0f, 360f));
        if (holder == null) return;
        AddMeshColliders(holder, true);
        SetLayer(holder, GroundLayer);
        // a flat invisible top so the rock is never too steep to land on
        GameObject flat = new GameObject("FlatTop");
        flat.transform.SetParent(holder.transform, false);
        flat.transform.position = top + Vector3.down * 0.2f;
        BoxCollider box = flat.AddComponent<BoxCollider>();
        box.size = new Vector3(width * 0.6f, 0.4f, width * 0.6f);
        flat.layer = GroundLayer;
    }

    static void Mushroom(Transform parent, Vector3 capTop, float capRadius)
    {
        Transform m = Child(parent, "BouncyMushroom");
        m.position = capTop;
        float stemH = 3.5f;
        Material stemMat = Mat("Mushroom_Stem", new Color(0.93f, 0.88f, 0.76f));
        GameObject stem = Prim(PrimitiveType.Cylinder, "Stem", m, capTop + Vector3.down * (stemH * 0.5f + 0.3f), new Vector3(0.7f, stemH * 0.5f, 0.7f), stemMat, false);
        // small floating clump of earth under the stem
        MiniIsland(m, capTop + Vector3.down * (stemH + 0.4f), 1.3f);

        Transform capPivot = Child(m, "CapPivot");
        capPivot.position = capTop + Vector3.down * 0.55f;
        GameObject cap = Prim(PrimitiveType.Sphere, "Cap", capPivot, capTop + Vector3.down * 0.3f, new Vector3(capRadius * 2f, 0.7f, capRadius * 2f), GlowMat("Mushroom_Bouncy", new Color(0.2f, 0.75f, 0.85f), 0.6f), false);
        MeshCollider col = cap.AddComponent<MeshCollider>();
        col.sharedMesh = cap.GetComponent<MeshFilter>().sharedMesh;
        col.convex = true;
        cap.layer = GroundLayer;
        BouncyMushroom bounce = cap.AddComponent<BouncyMushroom>();
        bounce.bounceSpeed = 14f;
        bounce.squashTarget = capPivot;

        Material spot = Mat("Mushroom_Spots", new Color(0.97f, 0.96f, 0.92f));
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f + R(-0.3f, 0.3f);
            float rr = capRadius * R(0.35f, 0.7f);
            GameObject s = Prim(PrimitiveType.Sphere, "Spot", capPivot, capTop + Vector3.down * 0.32f + new Vector3(Mathf.Cos(a) * rr, 0.3f * (1f - (rr * rr) / (capRadius * capRadius)) + 0.02f, Mathf.Sin(a) * rr), new Vector3(0.35f, 0.08f, 0.35f), spot, false);
        }
    }

    // Rising air: a spinning wooden fan on a little island blows a swirling whirlwind upwards.
    static void UpdraftColumn(Transform parent, Vector3 bottom, float radius, float height)
    {
        GameObject go = new GameObject("Updraft");
        go.transform.SetParent(parent, false);
        go.transform.position = bottom + Vector3.up * (height * 0.5f);
        CapsuleCollider c = go.AddComponent<CapsuleCollider>();
        c.isTrigger = true;
        c.radius = radius;
        c.height = height;
        Updraft updraft = go.AddComponent<Updraft>();
        updraft.swirl = 3f;

        // the island the fan stands on (also a safety net: stand in the wind and it lifts you back up)
        MiniIsland(parent, bottom + Vector3.down * 0.25f, radius * 1.25f);
        BuildFan(go.transform, bottom, radius * 0.85f);

        // whirlwind: spiral ribbons of wind that spin
        Transform whirl = Child(go.transform, "Whirlwind");
        whirl.position = bottom;
        Spinner whirlSpin = whirl.gameObject.AddComponent<Spinner>();
        whirlSpin.degreesPerSecond = 160f;
        // whirlwinds of another size get their own mesh files, so they never reshape each other
        string sizeTag = Mathf.Approximately(radius, 2.6f) && Mathf.Approximately(height, 18f) ? "" : "_" + Mathf.RoundToInt(radius * 10f) + "x" + Mathf.RoundToInt(height * 10f);
        Mesh ribbons = SaveMesh(WhirlMesh(radius, height, 4, 0.45f), GenDir + "/Whirlwind_Ribbons" + sizeTag + ".asset");
        GameObject rib = new GameObject("WindRibbons");
        rib.transform.SetParent(whirl, false);
        rib.AddComponent<MeshFilter>().sharedMesh = ribbons;
        MeshRenderer rr = rib.AddComponent<MeshRenderer>();
        rr.sharedMaterial = WindMat("Wind_Ribbon", null);
        rr.shadowCastingMode = ShadowCastingMode.Off;

        // a second, thinner and faster layer spinning inside
        Transform inner = Child(whirl, "Inner");
        Spinner innerSpin = inner.gameObject.AddComponent<Spinner>();
        innerSpin.degreesPerSecond = 120f;
        Mesh innerMesh = SaveMesh(WhirlMesh(radius * 0.55f, height * 0.9f, 3, 0.25f), GenDir + "/Whirlwind_Inner" + sizeTag + ".asset");
        GameObject rib2 = new GameObject("WindRibbonsInner");
        rib2.transform.SetParent(inner, false);
        rib2.AddComponent<MeshFilter>().sharedMesh = innerMesh;
        MeshRenderer rr2 = rib2.AddComponent<MeshRenderer>();
        rr2.sharedMaterial = WindMat("Wind_Ribbon", null);
        rr2.shadowCastingMode = ShadowCastingMode.Off;

        // leaves swirling up
        ParticleSystem leaves = SwirlParticles(go.transform, "Leaves", bottom, radius, height, 28f, 5.5f, 2.6f);
        ParticleSystem.MainModule lm = leaves.main;
        lm.startSize3D = true;
        lm.startSizeX = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
        lm.startSizeY = new ParticleSystem.MinMaxCurve(0.24f, 0.4f);
        lm.startSizeZ = new ParticleSystem.MinMaxCurve(1f, 1f);
        lm.startRotation3D = true;
        lm.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        lm.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        lm.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        lm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.62f, 0.2f), new Color(0.6f, 0.82f, 0.28f));
        ParticleSystem.RotationOverLifetimeModule rot = leaves.rotationOverLifetime;
        rot.enabled = true;
        rot.separateAxes = true;
        rot.x = new ParticleSystem.MinMaxCurve(-4f, 4f);
        rot.y = new ParticleSystem.MinMaxCurve(-4f, 4f);
        rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
        ParticleSystemRenderer lr = leaves.GetComponent<ParticleSystemRenderer>();
        lr.renderMode = ParticleSystemRenderMode.Mesh;
        lr.mesh = SaveMesh(LeafMesh(), GenDir + "/Leaf_Particle.asset");
        lr.sharedMaterial = WindMat("Wind_Leaf", null, 1f);

        // white wind streaks
        ParticleSystem streaks = SwirlParticles(go.transform, "WindStreaks", bottom, radius * 0.9f, height, 45f, 7.5f, 3.6f);
        ParticleSystem.MainModule sm = streaks.main;
        sm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        sm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.55f), new Color(0.85f, 0.95f, 1f, 0.35f));
        ParticleSystemRenderer sr = streaks.GetComponent<ParticleSystemRenderer>();
        sr.renderMode = ParticleSystemRenderMode.Stretch;
        sr.velocityScale = 0.25f;
        sr.lengthScale = 2f;
        sr.sharedMaterial = WindMat("Wind_Streak", AssetDatabase.LoadAssetAtPath<Texture2D>(GenDir + "/SoftDot.png"), 1f);
    }

    static ParticleSystem SwirlParticles(Transform parent, string name, Vector3 bottom, float radius, float height, float rate, float upSpeed, float spin)
    {
        GameObject fx = new GameObject(name);
        fx.transform.SetParent(parent, false);
        fx.transform.position = bottom + Vector3.up * 0.6f;
        fx.transform.rotation = Quaternion.identity;
        ParticleSystem ps = fx.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = height / upSpeed;
        main.startSpeed = 0f;
        main.maxParticles = 500;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = rate;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius * 0.55f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f);
        vel.y = new ParticleSystem.MinMaxCurve(upSpeed);
        vel.z = new ParticleSystem.MinMaxCurve(0f);
        vel.orbitalX = new ParticleSystem.MinMaxCurve(0f);
        vel.orbitalY = new ParticleSystem.MinMaxCurve(spin);
        vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
        vel.radial = new ParticleSystem.MinMaxCurve(radius * 0.06f);
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        ps.GetComponent<ParticleSystemRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return ps;
    }

    static void BuildFan(Transform parent, Vector3 center, float radius)
    {
        Transform fan = Child(parent, "Fan");
        fan.position = center;
        Material wood = Mat("Wood_Dark", new Color(0.32f, 0.2f, 0.12f));
        Material light = Mat("Wood_Light", new Color(0.72f, 0.55f, 0.34f));
        Material brass = Mat("Brass", new Color(0.9f, 0.72f, 0.3f));

        // wooden ring housing made of planks
        int planks = 18;
        for (int i = 0; i < planks; i++)
        {
            float a = i * Mathf.PI * 2f / planks;
            Vector3 p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius + Vector3.up * 0.35f;
            GameObject plank = Prim(PrimitiveType.Cube, "RingPlank", fan, p, new Vector3(0.18f, 0.7f, radius * 2f * Mathf.PI / planks * 1.05f), i % 2 == 0 ? wood : light, false);
            plank.transform.rotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
        }
        // cross bar with the motor in the middle
        for (int i = 0; i < 2; i++)
        {
            GameObject bar = Prim(PrimitiveType.Cube, "Bar", fan, center + Vector3.up * 0.15f, new Vector3(radius * 2f, 0.12f, 0.2f), wood, false);
            bar.transform.rotation = Quaternion.Euler(0f, 45f + i * 90f, 0f);
        }
        Prim(PrimitiveType.Cylinder, "Motor", fan, center + Vector3.up * 0.35f, new Vector3(0.6f, 0.25f, 0.6f), brass, false);

        // spinning propeller
        Transform rotor = Child(fan, "Rotor");
        rotor.position = center + Vector3.up * 0.75f;
        Spinner spin = rotor.gameObject.AddComponent<Spinner>();
        spin.degreesPerSecond = 720f;
        Prim(PrimitiveType.Sphere, "Hub", rotor, rotor.position, new Vector3(0.45f, 0.3f, 0.45f), Mat("Acorn_Cap", new Color(0.38f, 0.27f, 0.16f)), false);
        for (int i = 0; i < 4; i++)
        {
            Transform arm = Child(rotor, "Blade_" + i);
            arm.localRotation = Quaternion.Euler(0f, i * 90f, 0f);
            GameObject blade = Prim(PrimitiveType.Cube, "Blade", arm, rotor.position, new Vector3(radius * 0.8f, 0.05f, 0.5f), light, false);
            blade.transform.localPosition = new Vector3(radius * 0.45f, 0f, 0f);
            blade.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
        }
    }

    // spiral ribbons widening upwards like a funnel
    static Mesh WhirlMesh(float radius, float height, int ribbons, float width)
    {
        List<Vector3> v = new List<Vector3>();
        List<Color> cols = new List<Color>();
        List<int> tris = new List<int>();
        const int steps = 64;
        float turns = height / 7f;
        for (int k = 0; k < ribbons; k++)
        {
            float phase = k * Mathf.PI * 2f / ribbons;
            int start = v.Count;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float y = 0.4f + t * (height - 0.8f);
                float a = phase + t * turns * Mathf.PI * 2f;
                float r = radius * (0.35f + 0.6f * t);
                Vector3 p = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                float alpha = Mathf.Sin(t * Mathf.PI) * 0.5f;
                v.Add(p + Vector3.down * width * 0.5f);
                v.Add(p + Vector3.up * width * 0.5f);
                cols.Add(new Color(1f, 1f, 1f, alpha));
                cols.Add(new Color(1f, 1f, 1f, alpha * 0.4f));
            }
            for (int i = 0; i < steps; i++)
            {
                int a0 = start + i * 2;
                tris.Add(a0); tris.Add(a0 + 1); tris.Add(a0 + 2);
                tris.Add(a0 + 1); tris.Add(a0 + 3); tris.Add(a0 + 2);
            }
        }
        Mesh m = new Mesh { name = "Whirlwind" };
        m.SetVertices(v);
        m.SetColors(cols);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static Mesh LeafMesh()
    {
        Mesh m = new Mesh { name = "Leaf" };
        m.SetVertices(new List<Vector3> { new Vector3(0f, -0.5f, 0f), new Vector3(0.35f, 0f, 0f), new Vector3(0f, 0.5f, 0f), new Vector3(-0.35f, 0f, 0f) });
        m.SetUVs(0, new List<Vector2> { new Vector2(0.5f, 0f), new Vector2(1f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, 0.5f) });
        m.SetTriangles(new List<int> { 0, 2, 1, 0, 3, 2 }, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // transparent, double-sided, uses vertex/particle color
    static Material WindMat(string name, Texture tex, float alpha = 1f)
    {
        string path = MatDir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool create = m == null;
        if (create)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
            m = new Material(sh);
        }
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(1f, 1f, 1f, alpha));
        if (tex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        if (create) AssetDatabase.CreateAsset(m, path);
        else EditorUtility.SetDirty(m);
        return m;
    }

    static void AddCheckpoint(Transform parent, Vector3 ground, string zone)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CheckpointPrefab);
        if (prefab == null)
        {
            Debug.LogWarning("Going Nuts: префаб чекпоинта не найден: " + CheckpointPrefab);
            return;
        }
        GameObject cp = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        cp.name = "Checkpoint_" + zone;
        cp.transform.position = ground;
        Checkpoint c = cp.GetComponent<Checkpoint>();
        if (c != null) c.zoneName = zone;
    }

    static void Signpost(Transform parent, Vector3 ground)
    {
        Material dark = Mat("Wood_Dark", new Color(0.32f, 0.2f, 0.12f));
        Material light = Mat("Wood_Light", new Color(0.72f, 0.55f, 0.34f));
        Prim(PrimitiveType.Cylinder, "SignPost", parent, ground + Vector3.up * 0.8f, new Vector3(0.14f, 0.8f, 0.14f), dark, false);
        Prim(PrimitiveType.Cube, "SignArrow", parent, ground + Vector3.up * 1.45f + Vector3.forward * 0.1f, new Vector3(0.08f, 0.32f, 1f), light, false);
        GameObject head = Prim(PrimitiveType.Cube, "SignArrowHead", parent, ground + Vector3.up * 1.45f + Vector3.forward * 0.68f, new Vector3(0.08f, 0.36f, 0.36f), light, false);
        head.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
    }

    // Placeholder for the Great Tree: a giant low-poly tree. The climbing route around it comes in part 2.
    static void GreatTreePlaceholder(Transform parent, Vector3 ground)
    {
        Transform t = Child(parent, "GreatTree_Placeholder");
        GameObject holder = PlaceModel(NatureDir + "CommonTree_2.fbx", t, ground + Vector3.down * 1.5f, 110f, 15f, 0f);
        if (holder == null) return;
        CapsuleCollider c = holder.AddComponent<CapsuleCollider>();
        c.direction = 1;
        c.radius = 3f;
        c.height = 60f;
        c.center = new Vector3(0f, 30f, 0f);

        // big roots spreading over the base island
        MeshBuilder mb = new MeshBuilder(1);
        for (int i = 0; i < 7; i++)
        {
            float a = i * Mathf.PI * 2f / 7f + R(-0.25f, 0.25f);
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 p0 = dir * 2.5f + Vector3.up * 3f;
            Vector3 p1 = dir * 6f + Vector3.up * 0.8f;
            Vector3 p2 = dir * R(9f, 11f) + Vector3.down * 0.6f;
            Tube(mb, Bezier(p0, p1, p2, 12), 1.3f, 0.2f, 8);
        }
        Mesh mesh = SaveMesh(mb.Build("GreatTree_Roots"), GenDir + "/GreatTree_Roots.asset");
        GameObject roots = new GameObject("GreatTree_Roots");
        roots.transform.SetParent(t, false);
        roots.transform.position = ground;
        roots.layer = GroundLayer;
        roots.AddComponent<MeshFilter>().sharedMesh = mesh;
        roots.AddComponent<MeshRenderer>().sharedMaterial = Mat("Bark", new Color(0.42f, 0.29f, 0.18f));
        roots.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    // =====================================================================
    // Helpers
    // =====================================================================

    static GameObject PlaceModel(string path, Transform parent, Vector3 groundPos, float targetH, float yaw, float sink)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogWarning("Going Nuts: модель не найдена: " + path); return null; }
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.transform.position = Vector3.zero;
        Bounds b = GetBounds(inst);
        if (b.size.y < 0.0001f) b.size = Vector3.one;
        float s = targetH / b.size.y;
        inst.transform.localScale *= s;

        GameObject holder = new GameObject(prefab.name);
        holder.transform.SetParent(parent, false);
        holder.transform.position = groundPos;
        holder.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        inst.transform.SetParent(holder.transform, false);
        inst.transform.localPosition = new Vector3(-b.center.x * s, -b.min.y * s - sink, -b.center.z * s);
        return holder;
    }

    // fits a model into a box of the given size (non-uniform), bottom at groundPos
    static GameObject PlaceModelFit(string path, Transform parent, Vector3 groundPos, Vector3 size, float yaw)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogWarning("Going Nuts: модель не найдена: " + path); return null; }
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.transform.position = Vector3.zero;
        Bounds b = GetBounds(inst);
        Vector3 bs = new Vector3(Mathf.Max(b.size.x, 0.001f), Mathf.Max(b.size.y, 0.001f), Mathf.Max(b.size.z, 0.001f));

        GameObject holder = new GameObject(prefab.name);
        holder.transform.SetParent(parent, false);
        holder.transform.position = groundPos;
        holder.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        GameObject scaler = new GameObject("Scale");
        scaler.transform.SetParent(holder.transform, false);
        scaler.transform.localScale = new Vector3(size.x / bs.x, size.y / bs.y, size.z / bs.z);
        inst.transform.SetParent(scaler.transform, false);
        inst.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
        return holder;
    }

    static Bounds GetBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static void AddMeshColliders(GameObject go, bool convex)
    {
        foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            mc.convex = convex;
        }
    }

    static void SetLayer(GameObject go, int layer)
    {
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
    }

    static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 worldPos, Vector3 scale, Material mat, bool keepCollider)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = worldPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static Transform Child(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static Vector3 RandomInDisc(float radius)
    {
        float a = R(0f, Mathf.PI * 2f);
        float r = Mathf.Sqrt(R(0f, 1f)) * radius;
        return new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
    }

    static List<Vector3> Bezier(Vector3 p0, Vector3 p1, Vector3 p2, int count)
    {
        List<Vector3> pts = new List<Vector3>();
        for (int i = 0; i < count; i++)
        {
            float t = i / (count - 1f);
            pts.Add((1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * p1 + t * t * p2);
        }
        return pts;
    }

    static void Tube(MeshBuilder mb, List<Vector3> path, float r0, float r1, int sides)
    {
        int n = path.Count;
        Vector3[][] rings = new Vector3[n][];
        Vector3 prevSide = Vector3.zero;
        for (int i = 0; i < n; i++)
        {
            Vector3 fwd = (i < n - 1 ? path[i + 1] - path[i] : path[i] - path[i - 1]).normalized;
            Vector3 sideV;
            if (i == 0) sideV = Vector3.Cross(fwd, Mathf.Abs(fwd.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            else
            {
                sideV = (prevSide - Vector3.Dot(prevSide, fwd) * fwd).normalized;
                if (sideV.sqrMagnitude < 0.001f) sideV = Vector3.Cross(fwd, Vector3.right).normalized;
            }
            prevSide = sideV;
            Vector3 upV = Vector3.Cross(sideV, fwd);
            float r = Mathf.Lerp(r0, r1, Mathf.Pow(i / (n - 1f), 0.8f));
            rings[i] = new Vector3[sides];
            for (int j = 0; j < sides; j++)
            {
                float a = j * Mathf.PI * 2f / sides;
                rings[i][j] = path[i] + (sideV * Mathf.Cos(a) + upV * Mathf.Sin(a)) * r;
            }
        }
        for (int i = 0; i < n - 1; i++)
        {
            Vector3 mid = (path[i] + path[i + 1]) * 0.5f;
            for (int j = 0; j < sides; j++)
            {
                int j1 = (j + 1) % sides;
                Vector3 a = rings[i][j], b = rings[i][j1], c = rings[i + 1][j], d = rings[i + 1][j1];
                mb.Tri(a, b, c, 0, (a + b + c) / 3f - mid);
                mb.Tri(b, d, c, 0, (b + c + d) / 3f - mid);
            }
        }
        Vector3 end = path[n - 1] + (path[n - 1] - path[n - 2]).normalized * Mathf.Max(r1 * 3f, 0.1f);
        for (int j = 0; j < sides; j++)
        {
            int j1 = (j + 1) % sides;
            Vector3 a = rings[n - 1][j], b = rings[n - 1][j1];
            mb.Tri(a, b, end, 0, (a + b + end) / 3f - path[n - 1]);
        }
    }

    static Material Mat(string name, Color color)
    {
        if (_mats.TryGetValue(name, out Material cached)) return cached;
        string path = MatDir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            m.color = color;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.12f);
            AssetDatabase.CreateAsset(m, path);
        }
        _mats[name] = m;
        return m;
    }

    static Material GlowMat(string name, Color color, float glow)
    {
        Material m = Mat(name, color);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", color * glow);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material ParticleMat()
    {
        string path = MatDir + "/Updraft_Leaves.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Simple Lit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
        m = new Material(sh);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Mesh SaveMesh(Mesh mesh, string path)
    {
        return GNMeshAssets.Save(mesh, path);
    }

    static void BackupScene(Scene scene)
    {
        if (string.IsNullOrEmpty(scene.path)) return;
        EnsureFolder(BackupDir);
        string dst = BackupDir + "/" + scene.name + "_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
        if (AssetDatabase.CopyAsset(scene.path, dst)) Debug.Log("Going Nuts: копия сцены сохранена в " + dst);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }

    static GameObject FindRoot(string name)
    {
        return SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == name);
    }

    static float R(float min, float max)
    {
        return min + (float)_rng.NextDouble() * (max - min);
    }

    static float Jit(int i, int j)
    {
        unchecked
        {
            uint h = (uint)(i * 73856093) ^ (uint)(j * 19349663);
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            return (h & 0xFFFF) / 32767.5f - 1f;
        }
    }

    class MeshBuilder
    {
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<int>[] _sub;

        public MeshBuilder(int subMeshes)
        {
            _sub = new List<int>[subMeshes];
            for (int i = 0; i < subMeshes; i++) _sub[i] = new List<int>();
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, int sub, Vector3 facing)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) return;
            if (Vector3.Dot(n, facing) < 0f) { Vector3 t = b; b = c; c = t; }
            int i = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c);
            _sub[sub].Add(i); _sub[sub].Add(i + 1); _sub[sub].Add(i + 2);
        }

        public Mesh Build(string name)
        {
            Mesh m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            m.SetVertices(_v);
            m.subMeshCount = _sub.Length;
            for (int i = 0; i < _sub.Length; i++) m.SetTriangles(_sub[i], i);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
