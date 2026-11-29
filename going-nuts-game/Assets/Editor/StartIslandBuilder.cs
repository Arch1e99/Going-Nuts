using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Going Nuts: builds the starting floating island in the open scene.
// Menu: Going Nuts > Построить стартовый остров
// Everything goes under one root object (GN_StartIsland), so it is easy to delete or rebuild.
// The old test level is only hidden (SetActive false), never deleted.
public static class StartIslandBuilder
{
    const string RootName = "GN_StartIsland";
    const string GenDir = "Assets/GoingNuts/Generated";
    const string MatDir = "Assets/GoingNuts/Materials";
    const string BackupDir = "Assets/GoingNuts/Backups";
    const string NatureDir = "Assets/Imported/NaturePack/FBX/";
    const string KitRoot = "Assets/Imported/StylizedNature_MegaKit";
    const string KitDir = KitRoot + "/FBX (Unity)/";

    // The Stylized Nature MegaKit is used once its materials were set up (Going Nuts > Настроить материалы MegaKit)
    static bool HasKit => AssetDatabase.IsValidFolder(KitRoot + "/Materials") && AssetDatabase.LoadAssetAtPath<GameObject>(KitDir + "CommonTree_1.fbx") != null;

    // "kit:Name" -> MegaKit model, "Name" -> Nature Pack model
    static string ModelPath(string kind)
    {
        return kind.StartsWith("kit:") ? KitDir + kind.Substring(4) + ".fbx" : NatureDir + kind + ".fbx";
    }
    const string KenneyDir = "Assets/Imported/Kenney_Holiday/FBX format/";
    const int GroundLayer = 6;

    static readonly string[] OldLevelRoots =
    {
        "Ground", "Step", "HighPlatform", "TunnelRoof", "TunnelWallL", "TunnelWallR",
        "DashGapA", "DashGapB", "Ramp", "OnlyUp_Level"
    };

    // ---------- island shape ----------
    const float Radius = 20f;     // average radius of the grass top
    const float Depth = 22f;      // how far the rocky underside goes down
    const int Rings = 20;         // radial rings on the top (must be even)
    const int Segs = 72;          // segments around
    const int SideLayers = 11;    // layers of the underside

    static readonly Vector2 HouseXZ = new Vector2(-6f, -7f);
    static readonly Vector2 SpawnXZ = new Vector2(-2.5f, -2.5f);
    const float HouseFlatRadius = 4.5f;
    const float BigTreeAngleDeg = 200f;

    static System.Random _rng;
    static Transform _root;
    static Dictionary<string, Material> _mats;
    static float _houseGroundH;
    static Vector2 _pathA, _pathB;
    static readonly List<KeyValuePair<Vector2, float>> _keepOut = new List<KeyValuePair<Vector2, float>>();

    // =====================================================================
    // Menu
    // =====================================================================

    [MenuItem("Going Nuts/Построить стартовый остров", false, 1)]
    public static void BuildFromMenu()
    {
        Scene scene = SceneManager.GetActiveScene();
        bool ok = EditorUtility.DisplayDialog(
            "Going Nuts",
            "Построить стартовый остров в сцене \"" + scene.name + "\"?\n\n" +
            "• Старый тестовый уровень будет только скрыт, не удалён.\n" +
            "• Перед этим сохранённая версия сцены копируется в " + BackupDir + ".\n" +
            "• Сцена НЕ сохраняется автоматически: Ctrl+Z отменит всё, Ctrl+S сохранит.",
            "Построить", "Отмена");
        if (!ok) return;
        Build();
    }

    [MenuItem("Going Nuts/Старый уровень: показать или скрыть", false, 20)]
    public static void ToggleOldLevel()
    {
        List<GameObject> old = FindRoots(OldLevelRoots);
        if (old.Count == 0)
        {
            EditorUtility.DisplayDialog("Going Nuts", "Старый уровень в этой сцене не найден.", "OK");
            return;
        }
        bool show = !old.Any(o => o.activeSelf);
        foreach (GameObject go in old)
        {
            Undo.RecordObject(go, "Toggle old level");
            go.SetActive(show);
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    [MenuItem("Going Nuts/Удалить стартовый остров", false, 21)]
    public static void RemoveIsland()
    {
        GameObject island = FindRoots(new[] { RootName }).FirstOrDefault();
        if (island == null) return;
        if (!EditorUtility.DisplayDialog("Going Nuts", "Удалить стартовый остров и снова показать старый уровень?", "Удалить", "Отмена")) return;
        Undo.DestroyObjectImmediate(island);
        foreach (GameObject go in FindRoots(OldLevelRoots))
        {
            Undo.RecordObject(go, "Show old level");
            go.SetActive(true);
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    // =====================================================================
    // Build
    // =====================================================================

    static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        EnsureFolder(GenDir);
        EnsureFolder(MatDir);
        BackupScene(scene);

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Build start island");
        int undoGroup = Undo.GetCurrentGroup();

        GameObject existing = FindRoots(new[] { RootName }).FirstOrDefault();
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        foreach (GameObject go in FindRoots(OldLevelRoots))
        {
            Undo.RecordObject(go, "Hide old level");
            go.SetActive(false);
        }

        _rng = new System.Random(20261129);
        _keepOut.Clear();
        _mats = new Dictionary<string, Material>();
        _houseGroundH = BaseHeight(HouseXZ.x, HouseXZ.y);

        _root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(_root.gameObject, "Build start island");

        // path from the house door to the jump plank
        Vector2 doorDir = (SpawnXZ - HouseXZ).normalized;
        float plankZ = Rim(Mathf.PI * 0.5f) - 1.2f;
        _pathA = HouseXZ + doorDir * 2.6f;
        _pathB = new Vector2(0f, plankZ);

        BuildGround();
        BuildHangingRoots();

        Transform props = Child(_root, "Props");
        BuildTreehouse(props, doorDir);
        BuildJumpPlank(props, plankZ);
        Vector2 bigTreeXZ = BuildBigTree(props);
        BuildTrees(props);
        BuildScatter(props);
        BuildSurfaceRoots(bigTreeXZ);

        PlacePlayer(plankZ);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = _root.gameObject;
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
        Debug.Log("Going Nuts: стартовый остров построен. Сцена не сохранена: Ctrl+S, чтобы сохранить, Ctrl+Z, чтобы отменить.");
    }

    // =====================================================================
    // Height field of the top
    // =====================================================================

    static float Rim(float a)
    {
        return Radius * (1f + 0.06f * Mathf.Sin(3f * a + 0.7f) + 0.04f * Mathf.Sin(7f * a + 2.1f) + 0.025f * Mathf.Sin(13f * a + 0.3f));
    }

    static float BaseHeight(float x, float z)
    {
        float r = Mathf.Sqrt(x * x + z * z);
        float a = Mathf.Atan2(z, x);
        float t = Mathf.Clamp01(r / Rim(a));
        float h = 0.9f * (1f - t * t)
                  + 0.30f * Mathf.Sin(x * 0.31f + 1.3f) * Mathf.Cos(z * 0.27f - 0.4f)
                  + 0.12f * Mathf.Sin(x * 0.83f + z * 0.61f);
        h *= 1f - Mathf.Pow(t, 6f) * 0.6f;
        h -= Smooth01((t - 0.86f) / 0.14f) * 0.35f;
        return h;
    }

    static float Height(float x, float z)
    {
        float h = BaseHeight(x, z);
        float d = Vector2.Distance(new Vector2(x, z), HouseXZ);
        float w = Smooth01(1f - (d - HouseFlatRadius * 0.6f) / (HouseFlatRadius * 0.6f));
        h = Mathf.Lerp(h, _houseGroundH, w);
        // the path is slightly lower, like trodden ground
        float p = DistToPath(new Vector2(x, z));
        h -= Smooth01(1f - p / 1.6f) * 0.08f;
        return h;
    }

    static Vector3 Ground(Vector2 xz)
    {
        return new Vector3(xz.x, Height(xz.x, xz.y), xz.y);
    }

    static float DistToPath(Vector2 p)
    {
        Vector2 ab = _pathB - _pathA;
        float t = Mathf.Clamp01(Vector2.Dot(p - _pathA, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, _pathA + ab * t);
    }

    // =====================================================================
    // Ground mesh: grass top + tapering rocky underside, flat shaded
    // =====================================================================

    const int SubGrass = 0, SubPath = 1, SubDirt = 2, SubRock = 3;

    static void BuildGround()
    {
        MeshBuilder mb = new MeshBuilder(4);

        // ----- top -----
        Vector3[,] top = new Vector3[Rings + 1, Segs];
        for (int i = 0; i <= Rings; i++)
            for (int s = 0; s < Segs; s++)
                top[i, s] = TopPoint(i, s);

        for (int s = 0; s < Segs; s++)
        {
            int s1 = (s + 1) % Segs;
            AddTopTri(mb, top[0, 0], top[1, s], top[1, s1]);
        }
        for (int i = 1; i < Rings; i++)
        {
            for (int s = 0; s < Segs; s++)
            {
                int s1 = (s + 1) % Segs;
                AddTopTri(mb, top[i, s], top[i, s1], top[i + 1, s]);
                AddTopTri(mb, top[i, s1], top[i + 1, s1], top[i + 1, s]);
            }
        }

        // ----- underside -----
        Vector3[,] side = new Vector3[SideLayers, Segs];
        for (int s = 0; s < Segs; s++) side[0, s] = top[Rings, s];
        for (int k = 1; k < SideLayers; k++)
        {
            for (int s = 0; s < Segs; s++)
            {
                float a = s * Mathf.PI * 2f / Segs;
                Vector3 rim = top[Rings, s];
                if (k == 1)
                {
                    // grass lip right under the edge
                    side[k, s] = new Vector3(rim.x * 0.985f, rim.y - 0.7f, rim.z * 0.985f);
                    continue;
                }
                float u = (k - 1f) / (SideLayers - 1f);
                float depth = 0.7f + (Depth - 0.7f) * Mathf.Pow(u, 1.3f);
                float shrink = Mathf.Pow(1f - u, 0.75f) * 0.95f * (1f + 0.14f * Jit(k, s));
                float ang = a + 0.03f * Jit(s, k + 31);
                Vector2 c = Drift(k);
                float r = Rim(a) * shrink;
                side[k, s] = new Vector3(c.x + Mathf.Cos(ang) * r, -depth + 0.5f * Jit(k + 7, s), c.y + Mathf.Sin(ang) * r);
            }
        }
        Vector2 tipC = Drift(SideLayers);
        Vector3 tip = new Vector3(tipC.x, -Depth - 1.5f, tipC.y);

        for (int k = 0; k < SideLayers - 1; k++)
        {
            for (int s = 0; s < Segs; s++)
            {
                int s1 = (s + 1) % Segs;
                int sub = k == 0 ? SubGrass : k <= 2 ? SubDirt : SubRock;
                if (sub == SubRock && Jit(k * 3, s) > 0.65f) sub = SubDirt;
                AddSideTri(mb, side[k, s], side[k, s1], side[k + 1, s], sub);
                AddSideTri(mb, side[k, s1], side[k + 1, s1], side[k + 1, s], sub);
            }
        }
        for (int s = 0; s < Segs; s++)
        {
            int s1 = (s + 1) % Segs;
            AddSideTri(mb, side[SideLayers - 1, s], side[SideLayers - 1, s1], tip, SubRock);
        }

        Mesh mesh = mb.Build("StartIsland_Ground");
        mesh = SaveMesh(mesh, GenDir + "/StartIsland_Ground.asset");

        GameObject go = new GameObject("Island_Ground");
        go.transform.SetParent(_root, false);
        go.layer = GroundLayer;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = new[]
        {
            Mat("Island_Grass", new Color(0.42f, 0.66f, 0.27f)),
            Mat("Island_Path", new Color(0.66f, 0.52f, 0.33f)),
            Mat("Island_Dirt", new Color(0.45f, 0.30f, 0.18f)),
            Mat("Island_Rock", new Color(0.47f, 0.45f, 0.43f))
        };
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
    }

    static Vector3 TopPoint(int ring, int seg)
    {
        if (ring == 0) return new Vector3(0f, Height(0f, 0f), 0f);
        float f = (float)ring / Rings;
        float a = (seg + (ring % 2) * 0.5f) * Mathf.PI * 2f / Segs;
        float r = Rim(a) * f;
        if (ring < Rings)
        {
            r += Jit(ring, seg) * 0.3f;
            a += Jit(seg, ring + 57) * 0.015f;
        }
        float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
        return new Vector3(x, Height(x, z), z);
    }

    static void AddTopTri(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 m = (a + b + c) / 3f;
        int sub = DistToPath(new Vector2(m.x, m.z)) < 1.25f ? SubPath : SubGrass;
        mb.Tri(a, b, c, sub, Vector3.up);
    }

    static void AddSideTri(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, int sub)
    {
        Vector3 m = (a + b + c) / 3f;
        Vector3 hint = new Vector3(m.x, 0f, m.z) + Vector3.down * 0.5f;
        mb.Tri(a, b, c, sub, hint);
    }

    static Vector2 Drift(float k)
    {
        float f = k / SideLayers;
        return new Vector2(Mathf.Sin(k * 0.7f), Mathf.Cos(k * 0.5f) - 1f) * f * 2f;
    }

    // radius / center of the underside at a given depth (approximate, used to attach roots)
    static Vector3 SidePoint(float angle, float depth, float inset)
    {
        float u = Mathf.Pow(Mathf.Clamp01((depth - 0.7f) / (Depth - 0.7f)), 1f / 1.3f);
        float k = 1f + u * (SideLayers - 1f);
        Vector2 c = Drift(k);
        float r = Rim(angle) * Mathf.Pow(1f - u, 0.75f) * 0.95f * inset;
        return new Vector3(c.x + Mathf.Cos(angle) * r, -depth, c.y + Mathf.Sin(angle) * r);
    }

    // =====================================================================
    // Roots
    // =====================================================================

    static void BuildHangingRoots()
    {
        MeshBuilder mb = new MeshBuilder(1);

        // roots coming out of the sides
        for (int i = 0; i < 16; i++)
        {
            float a = R(0f, Mathf.PI * 2f);
            float d = R(1.2f, 9f);
            Vector3 p0 = SidePoint(a, d, 0.8f);
            Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 tangent = Vector3.Cross(Vector3.up, outward);
            Vector3 p1 = SidePoint(a, d, 1.0f) + outward * R(1.5f, 3.5f) + Vector3.down * R(0.5f, 2f);
            Vector3 p2 = p1 + Vector3.down * R(3f, 9f) + outward * R(-0.5f, 1.5f) + tangent * R(-1.5f, 1.5f);
            Tube(mb, Bezier(p0, p1, p2, 14, R(0.2f, 0.45f)), R(0.35f, 0.6f), 0.04f, 7, 0);
        }

        // a few long tap roots from the bottom tip
        Vector2 tipC = Drift(SideLayers);
        for (int i = 0; i < 5; i++)
        {
            float a = R(0f, Mathf.PI * 2f);
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 p0 = new Vector3(tipC.x, -Depth + 2f, tipC.y) + dir * R(0.5f, 1.5f);
            Vector3 p1 = p0 + Vector3.down * R(3f, 5f) + dir * R(1f, 2.5f);
            Vector3 p2 = p1 + Vector3.down * R(4f, 8f) + dir * R(-1f, 2f);
            Tube(mb, Bezier(p0, p1, p2, 14, 0.3f), R(0.5f, 0.8f), 0.04f, 7, 0);
        }

        Mesh mesh = SaveMesh(mb.Build("StartIsland_Roots"), GenDir + "/StartIsland_Roots.asset");
        GameObject go = new GameObject("Island_HangingRoots");
        go.transform.SetParent(_root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = Mat("Island_Roots", new Color(0.36f, 0.24f, 0.15f));
    }

    // roots of the big old tree crawling over the edge
    static void BuildSurfaceRoots(Vector2 treeXZ)
    {
        MeshBuilder mb = new MeshBuilder(1);
        float baseA = Mathf.Atan2(treeXZ.y, treeXZ.x);
        for (int i = 0; i < 5; i++)
        {
            float a = baseA + R(-0.22f, 0.22f);
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector2 startXZ = treeXZ + new Vector2(dir.x, dir.z) * 0.4f;
            Vector3 p0 = Ground(startXZ) + Vector3.down * 0.15f;
            float rim = Rim(a);
            Vector2 edgeXZ = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rim * 1.02f;
            Vector3 p1 = new Vector3(edgeXZ.x, Height(edgeXZ.x * 0.97f, edgeXZ.y * 0.97f) + 0.35f, edgeXZ.y);
            Vector3 p2 = p1 + dir * R(1f, 2.5f) + Vector3.down * R(3f, 6f);
            Tube(mb, Bezier(p0, p1, p2, 16, 0.15f), R(0.3f, 0.45f), 0.05f, 7, 0);
        }
        // and a few short ones around the trunk
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f + R(-0.3f, 0.3f);
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector2 startXZ = treeXZ + new Vector2(dir.x, dir.z) * 0.3f;
            Vector2 endXZ = treeXZ + new Vector2(dir.x, dir.z) * R(1.8f, 2.8f);
            Vector3 p0 = Ground(startXZ) + Vector3.up * 0.4f;
            Vector3 p2 = Ground(endXZ) + Vector3.down * 0.2f;
            Vector3 p1 = (p0 + p2) * 0.5f + Vector3.up * 0.35f;
            Tube(mb, Bezier(p0, p1, p2, 8, 0f), 0.35f, 0.08f, 6, 0);
        }
        Mesh mesh = SaveMesh(mb.Build("StartIsland_SurfaceRoots"), GenDir + "/StartIsland_SurfaceRoots.asset");
        GameObject go = new GameObject("Island_SurfaceRoots");
        go.transform.SetParent(_root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = Mat("Island_Roots", new Color(0.36f, 0.24f, 0.15f));
    }

    static List<Vector3> Bezier(Vector3 p0, Vector3 p1, Vector3 p2, int count, float wiggle)
    {
        List<Vector3> pts = new List<Vector3>();
        float phase = R(0f, 6.28f);
        Vector3 side = Vector3.Cross((p2 - p0).normalized, Vector3.up);
        if (side.sqrMagnitude < 0.01f) side = Vector3.right;
        side.Normalize();
        for (int i = 0; i < count; i++)
        {
            float t = i / (count - 1f);
            Vector3 p = (1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * p1 + t * t * p2;
            p += side * Mathf.Sin(t * Mathf.PI * 3f + phase) * wiggle * t;
            pts.Add(p);
        }
        return pts;
    }

    static void Tube(MeshBuilder mb, List<Vector3> path, float r0, float r1, int sides, int sub)
    {
        int n = path.Count;
        Vector3[][] rings = new Vector3[n][];
        Vector3 prevSide = Vector3.zero;
        for (int i = 0; i < n; i++)
        {
            Vector3 fwd = (i < n - 1 ? path[i + 1] - path[i] : path[i] - path[i - 1]).normalized;
            Vector3 sideV;
            if (i == 0)
            {
                sideV = Vector3.Cross(fwd, Mathf.Abs(fwd.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            }
            else
            {
                sideV = (prevSide - Vector3.Dot(prevSide, fwd) * fwd).normalized;
                if (sideV.sqrMagnitude < 0.001f) sideV = Vector3.Cross(fwd, Vector3.right).normalized;
            }
            prevSide = sideV;
            Vector3 upV = Vector3.Cross(sideV, fwd);
            float t = i / (n - 1f);
            float r = Mathf.Lerp(r0, r1, Mathf.Pow(t, 0.8f));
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
                mb.Tri(a, b, c, sub, (a + b + c) / 3f - mid);
                mb.Tri(b, d, c, sub, (b + c + d) / 3f - mid);
            }
        }
        Vector3 end = path[n - 1] + (path[n - 1] - path[n - 2]).normalized * Mathf.Max(r1 * 3f, 0.1f);
        for (int j = 0; j < sides; j++)
        {
            int j1 = (j + 1) % sides;
            Vector3 a = rings[n - 1][j], b = rings[n - 1][j1];
            mb.Tri(a, b, end, sub, (a + b + end) / 3f - path[n - 1]);
        }
    }

    // =====================================================================
    // Squirrel treehouse: a thick low-poly tree with a round-top door and a window in the trunk,
    // a deck with a railing and a little cabin with a pointed roof up in it, a spiral staircase
    // around the trunk, and a leafy crown on top. Built from generated meshes (flat shaded).
    // =====================================================================

    const float DeckH = 4.2f;          // deck top above the ground at the trunk
    const float StairIn = 3.3f, StairOut = 4.5f;
    const float StairSweep = 200f;     // degrees the staircase winds around the trunk
    const int TrunkSides = 10;

    // sub-meshes of the treehouse mesh
    const int HBark = 0, HWood = 1, HWoodDark = 2, HWalls = 3, HRoof = 4, HLeaves = 5, HLeavesAutumn = 6, HStone = 7;

    static void BuildTreehouse(Transform parent, Vector2 doorDir2)
    {
        Transform house = Child(parent, "SquirrelTreehouse");
        Vector3 c = new Vector3(HouseXZ.x, _houseGroundH, HouseXZ.y);
        Vector3 doorDir = new Vector3(doorDir2.x, 0f, doorDir2.y);
        float yaw = Quaternion.LookRotation(doorDir).eulerAngles.y;
        float doorDeg = Mathf.Atan2(doorDir.z, doorDir.x) * Mathf.Rad2Deg;
        float trunkRot = doorDeg - 180f / TrunkSides;   // a flat face of the trunk looks at the door direction
        float stairA0 = doorDeg - 60f, stairA1 = stairA0 - StairSweep;
        float deckY = c.y + DeckH;

        MeshBuilder mb = new MeshBuilder(8);
        MeshBuilder trunkCol = new MeshBuilder(1);

        // ----- trunk with a root flare, going up through the cabin into the crown -----
        float[] ty = { -0.5f, 0.25f, DeckH, DeckH + 2.4f, DeckH + 5.2f };
        float[] tr = { 2.0f, 1.55f, 1.32f, 1.2f, 0.75f };
        for (int i = 0; i < ty.Length - 1; i++)
        {
            bool last = i == ty.Length - 2;
            Prism(mb, c, tr[i], tr[i + 1], ty[i], ty[i + 1], TrunkSides, trunkRot, HBark, last, false);
            if (i < 2) Prism(trunkCol, c, tr[i], tr[i + 1], ty[i], ty[i + 1], TrunkSides, trunkRot, 0, true, false);
        }
        // short surface roots
        for (int i = 0; i < 6; i++)
        {
            float a = doorDeg + 30f + i * 60f + R(-12f, 12f);
            if (Mathf.Abs(Mathf.DeltaAngle(a, doorDeg)) < 25f) continue;
            Vector3 d = Dir(a);
            Vector3 p0 = c + d * 1.3f + Vector3.up * 0.55f;
            Vector3 p2 = Ground(new Vector2(c.x, c.z) + new Vector2(d.x, d.z) * R(2.6f, 3.1f)) + Vector3.down * 0.15f;
            Vector3 p1 = (p0 + p2) * 0.5f + Vector3.up * 0.3f;
            Tube(mb, Bezier(p0, p1, p2, 6, 0f), 0.42f, 0.1f, 6, HBark);
        }

        // ----- deck, brackets, railing -----
        float deckR = 3.45f;
        Prism(mb, c, deckR, deckR, DeckH - 0.22f, DeckH, 12, 0f, HWood, true, true);
        MeshBuilder deckCol = new MeshBuilder(1);
        Prism(deckCol, c, deckR, deckR, DeckH - 0.22f, DeckH, 12, 0f, 0, true, true);
        for (int i = 0; i < 4; i++)
        {
            Vector3 d = Dir(doorDeg + 45f + i * 90f);
            List<Vector3> beam = new List<Vector3> { c + d * 1.2f + Vector3.up * (DeckH - 1.7f), c + d * 3.0f + Vector3.up * (DeckH - 0.25f) };
            Tube(mb, beam, 0.13f, 0.13f, 5, HWoodDark);
        }
        Material woodDarkMat = Mat("Wood_Dark", new Color(0.32f, 0.2f, 0.12f));
        float postR = deckR - 0.18f;
        Vector3? prevTop = null;
        Vector3 firstTop = Vector3.zero;
        int postCount = 12;
        for (int i = 0; i <= postCount; i++)
        {
            float a = stairA1 + 18f + i * (360f - 36f) / postCount;   // leaves a gap where the stairs arrive
            Vector3 p = c + Dir(a) * postR;
            Prism(mb, p, 0.08f, 0.07f, DeckH, DeckH + 1.0f, 5, 0f, HWoodDark, true, false);
            Vector3 top = new Vector3(p.x, deckY + 0.95f, p.z);
            if (prevTop.HasValue) Rail(house, prevTop.Value, top, woodDarkMat, true);
            if (prevTop.HasValue) Rail(house, prevTop.Value + Vector3.down * 0.45f, top + Vector3.down * 0.45f, woodDarkMat, false);
            prevTop = top;
        }

        // ----- cabin with a pointed roof and a chimney -----
        float cabinR = 2.15f, cabinH = 2.3f;
        float cabinRot = stairA1 - 180f / 8f;   // a wall faces the top of the stairs
        Prism(mb, c, cabinR, cabinR, DeckH, DeckH + cabinH, 8, cabinRot, HWalls, false, false);
        // corner beams
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = c + Dir(cabinRot + i * 45f) * (cabinR + 0.02f);
            Prism(mb, p, 0.1f, 0.1f, DeckH, DeckH + cabinH, 4, 45f, HWoodDark, false, false);
        }
        Prism(mb, c, cabinR + 0.08f, cabinR + 0.08f, DeckH + cabinH - 0.18f, DeckH + cabinH, 8, cabinRot, HWoodDark, false, true);
        float roofR = 2.85f, roofTop = DeckH + cabinH + 2.1f;
        Prism(mb, c, roofR, 0f, DeckH + cabinH - 0.05f, roofTop, 8, cabinRot, HRoof, false, true);
        Vector3 chim = c + Dir(stairA1 + 120f) * 1.75f;
        Prism(mb, chim, 0.32f, 0.28f, DeckH + cabinH + 0.4f, DeckH + cabinH + 1.75f, 4, 45f, HStone, true, false);
        Prism(mb, chim, 0.4f, 0.4f, DeckH + cabinH + 1.6f, DeckH + cabinH + 1.8f, 4, 45f, HStone, true, true);
        MeshBuilder cabinCol = new MeshBuilder(1);
        Prism(cabinCol, c, cabinR, cabinR, DeckH, DeckH + cabinH, 8, cabinRot, 0, true, true);
        MeshBuilder roofCol = new MeshBuilder(1);
        Prism(roofCol, c, roofR, 0f, DeckH + cabinH - 0.05f, roofTop, 8, cabinRot, 0, false, true);

        // ----- crown: a few chunky leaf blobs and branches -----
        Vector3 crown = c + Vector3.up * (DeckH + 6.1f);
        Blob(mb, crown, 2.6f, HLeaves, 11);
        for (int i = 0; i < 5; i++)
        {
            float a = doorDeg + 20f + i * 72f + R(-15f, 15f);
            Vector3 d = Dir(a);
            Vector3 end = crown + d * R(2.2f, 2.8f) + Vector3.down * R(0.6f, 1.3f);
            Vector3 start = c + Vector3.up * (DeckH + 4.4f);
            Tube(mb, Bezier(start, (start + end) * 0.5f + Vector3.up * 0.4f, end, 5, 0f), 0.28f, 0.12f, 5, HBark);
            Blob(mb, end + Vector3.up * 0.3f, R(1.5f, 1.95f), i == 2 ? HLeavesAutumn : HLeaves, 20 + i);
        }

        // ----- spiral staircase around the trunk -----
        Vector2 startXZ = new Vector2(c.x, c.z) + new Vector2(Dir(stairA0).x, Dir(stairA0).z) * ((StairIn + StairOut) * 0.5f);
        float y0 = Ground(startXZ).y + 0.12f, y1 = deckY;
        int steps = 14;
        Vector3? prevRail = null;
        for (int i = 0; i < steps; i++)
        {
            float t = (i + 0.5f) / steps;
            float a = Mathf.Lerp(stairA0, stairA1, t);
            Vector3 d = Dir(a);
            float top = Mathf.Lerp(y0, y1, t) + 0.06f;
            Vector3 mid = new Vector3(c.x, top - 0.08f, c.z) + d * ((StairIn + StairOut) * 0.5f);
            GameObject step = Prim(PrimitiveType.Cube, "Step_" + i, house, mid, new Vector3(StairOut - StairIn, 0.16f, 1.05f), Mat("Wood_Light", new Color(0.72f, 0.55f, 0.34f)), false);
            step.transform.rotation = Quaternion.LookRotation(Vector3.Cross(d, Vector3.up));
            // outer post: holds the step and the hand rail
            Vector3 postXZ = c + d * (StairOut - 0.12f);
            float gy = Ground(new Vector2(postXZ.x, postXZ.z)).y;
            if (top - gy > 0.35f)
            {
                float h = top + 0.85f - gy;
                Prism(mb, new Vector3(postXZ.x, gy - 0.1f, postXZ.z), 0.08f, 0.07f, 0f, h + 0.1f, 5, 0f, HWoodDark, true, false);
                Vector3 railTop = new Vector3(postXZ.x, top + 0.85f, postXZ.z);
                if (prevRail.HasValue) Rail(house, prevRail.Value, railTop, woodDarkMat, true);
                prevRail = railTop;
            }
        }
        // smooth invisible ramp the player actually walks on (so no jumping on every step)
        MeshBuilder rampCol = new MeshBuilder(1);
        int segs = 48;
        float extra = 10f;
        for (int i = 0; i < segs; i++)
        {
            float ta = i / (float)segs, tb = (i + 1f) / segs;
            float aa = Mathf.Lerp(stairA0 + extra, stairA1 - extra, ta), ab = Mathf.Lerp(stairA0 + extra, stairA1 - extra, tb);
            float ya = RampY(aa, stairA0, stairA1, y0, y1) + 0.04f, yb = RampY(ab, stairA0, stairA1, y0, y1) + 0.04f;
            Vector3 ia = new Vector3(c.x, ya, c.z) + Dir(aa) * StairIn, oa = new Vector3(c.x, ya, c.z) + Dir(aa) * StairOut;
            Vector3 ib = new Vector3(c.x, yb, c.z) + Dir(ab) * StairIn, ob = new Vector3(c.x, yb, c.z) + Dir(ab) * StairOut;
            rampCol.Tri(ia, oa, ib, 0, Vector3.up);
            rampCol.Tri(oa, ob, ib, 0, Vector3.up);
        }

        // ----- save meshes -----
        Mesh vis = SaveMesh(mb.Build("StartIsland_Treehouse"), GenDir + "/StartIsland_Treehouse.asset");
        GameObject body = new GameObject("TreehouseBody");
        body.transform.SetParent(house, false);
        body.AddComponent<MeshFilter>().sharedMesh = vis;
        body.AddComponent<MeshRenderer>().sharedMaterials = new[]
        {
            Mat("House_Bark", new Color(0.46f, 0.31f, 0.19f)),
            Mat("Wood_Light", new Color(0.72f, 0.55f, 0.34f)),
            woodDarkMat,
            Mat("House_Walls", new Color(0.86f, 0.7f, 0.47f)),
            Mat("House_Roof", new Color(0.66f, 0.23f, 0.15f)),
            Mat("House_Leaves", new Color(0.38f, 0.62f, 0.26f)),
            Mat("House_LeavesAutumn", new Color(0.88f, 0.45f, 0.16f)),
            Mat("Island_Rock", new Color(0.47f, 0.45f, 0.43f))
        };
        ColliderObject(house, "TrunkCollider", trunkCol, "StartIsland_TreehouseTrunkCol", false);
        ColliderObject(house, "DeckCollider", deckCol, "StartIsland_TreehouseDeckCol", true);
        ColliderObject(house, "CabinCollider", cabinCol, "StartIsland_TreehouseCabinCol", true);
        ColliderObject(house, "RoofCollider", roofCol, "StartIsland_TreehouseRoofCol", true);
        ColliderObject(house, "StairsCollider", rampCol, "StartIsland_TreehouseStairsCol", false);
        // the trunk above the deck is climbable too
        MeshBuilder upperCol = new MeshBuilder(1);
        Prism(upperCol, c, tr[3], tr[4], ty[3], ty[4], TrunkSides, trunkRot, 0, true, true);
        ColliderObject(house, "UpperTrunkCollider", upperCol, "StartIsland_TreehouseUpperTrunkCol", true);
        _keepOut.Add(new KeyValuePair<Vector2, float>(HouseXZ, StairOut + 0.4f));

        // ----- round-top door in the trunk -----
        Quaternion doorRot = Quaternion.LookRotation(doorDir);
        Quaternion discRot = doorRot * Quaternion.Euler(90f, 0f, 0f);
        float face = 1.5f;   // a bit proud of the trunk; the deep frame fills the gap
        Vector3 doorBase = c + doorDir * face;
        Material woodLight = Mat("Wood_Light", new Color(0.72f, 0.55f, 0.34f));
        Material dark = Mat("House_Hollow", new Color(0.12f, 0.07f, 0.04f));
        GameObject fr = Prim(PrimitiveType.Cube, "DoorFrame", house, doorBase + Vector3.up * 0.8f, new Vector3(1.3f, 1.5f, 0.45f), woodLight, false);
        fr.transform.rotation = doorRot;
        GameObject frTop = Prim(PrimitiveType.Cylinder, "DoorFrameTop", house, doorBase + Vector3.up * 1.55f, new Vector3(1.3f, 0.225f, 1.3f), woodLight, false);
        frTop.transform.rotation = discRot;
        GameObject door = Prim(PrimitiveType.Cube, "Door", house, doorBase + Vector3.up * 0.78f + doorDir * 0.25f, new Vector3(1.0f, 1.42f, 0.1f), woodDarkMat, false);
        door.transform.rotation = doorRot;
        GameObject doorTop = Prim(PrimitiveType.Cylinder, "DoorTop", house, doorBase + Vector3.up * 1.5f + doorDir * 0.25f, new Vector3(1.0f, 0.05f, 1.0f), woodDarkMat, false);
        doorTop.transform.rotation = discRot;
        for (int i = -1; i <= 1; i += 2)
        {
            GameObject plankLine = Prim(PrimitiveType.Cube, "DoorPlankLine", house, doorBase + Vector3.up * 1.0f + doorDir * 0.31f + doorRot * Vector3.right * (i * 0.17f), new Vector3(0.03f, 1.6f, 0.02f), dark, false);
            plankLine.transform.rotation = doorRot;
        }
        Prim(PrimitiveType.Sphere, "DoorKnob", house, doorBase + Vector3.up * 0.85f + doorDir * 0.36f + doorRot * Vector3.right * 0.33f, Vector3.one * 0.12f, Mat("Brass", new Color(0.9f, 0.72f, 0.3f)), false);
        // doorstep
        GameObject sill = Prim(PrimitiveType.Cube, "Doorstep", house, Ground(new Vector2(c.x, c.z) + doorDir2 * (face + 0.65f)) + Vector3.up * 0.04f, new Vector3(1.4f, 0.14f, 0.7f), woodLight, false);
        sill.transform.rotation = doorRot;

        // ----- round windows: one in the trunk, three in the cabin -----
        Material glow = GlowMat("Window_Glow", new Color(1f, 0.82f, 0.45f));
        float winA = doorDeg - 36f;
        float winFace = Mathf.Lerp(1.55f, 1.32f, (2.6f - 0.25f) / (DeckH - 0.25f)) * Mathf.Cos(Mathf.PI / TrunkSides);
        RoundWindow(house, c + Dir(winA) * winFace + Vector3.up * 2.6f, Dir(winA), 0.8f, woodLight, woodDarkMat, glow);
        float cabinFace = cabinR * Mathf.Cos(Mathf.PI / 8f);
        for (int i = 1; i <= 3; i++)
        {
            float a = stairA1 + i * 90f;
            RoundWindow(house, c + Dir(a) * cabinFace + Vector3.up * (DeckH + 1.35f), Dir(a), 0.7f, woodLight, woodDarkMat, glow);
        }
        // cabin door facing the top of the stairs
        Vector3 cd = Dir(stairA1);
        Quaternion cdRot = Quaternion.LookRotation(cd);
        GameObject cdoor = Prim(PrimitiveType.Cube, "CabinDoor", house, c + cd * (cabinFace + 0.04f) + Vector3.up * (DeckH + 0.8f), new Vector3(0.85f, 1.55f, 0.08f), woodDarkMat, false);
        cdoor.transform.rotation = cdRot;
        Prim(PrimitiveType.Sphere, "CabinDoorKnob", house, c + cd * (cabinFace + 0.12f) + Vector3.up * (DeckH + 0.8f) + cdRot * Vector3.right * 0.28f, Vector3.one * 0.1f, Mat("Brass", new Color(0.9f, 0.72f, 0.3f)), false);

        // ----- lights: lantern by the door and a warm light on the deck -----
        Vector3 lanternPos = Ground(HouseXZ + Rot2(doorDir2, -28f) * 2.3f);
        PlaceModel(KenneyDir + "lantern.fbx", house, lanternPos, 0.8f, R(0f, 360f), 0f, 0f);
        PointLight(house, "LanternLight", lanternPos + Vector3.up * 0.55f, 7f, 2.5f);
        PointLight(house, "DeckLight", c + cd * (cabinFace + 0.5f) + Vector3.up * (DeckH + 2.0f), 6f, 1.8f);

        // ----- around the house: bench, mossy log, acorn stash -----
        float halfW = 1.8f;
        Vector3 benchPos = Ground(HouseXZ + Rot2(doorDir2, 60f) * (halfW + 1.5f));
        PlaceModel(KenneyDir + "bench.fbx", house, benchPos, 0.75f, yaw + 90f, 0f, 0f);
        Vector3 logPos = Ground(SpawnXZ + new Vector2(2.2f, -1.4f));
        Placed log = PlaceModel(NatureDir + "WoodLog_Moss.fbx", house, logPos, 0.7f, 35f, 0.08f, 0f);
        if (log.go != null) { AddMeshColliders(log.go, true); SetLayer(log.go, GroundLayer); }
        _keepOut.Add(new KeyValuePair<Vector2, float>(new Vector2(logPos.x, logPos.z), 1.6f));
        Vector2 pileXZ = HouseXZ + Rot2(doorDir2, 28f) * (halfW + 0.8f);
        BuildAcornPile(house, Ground(pileXZ));
        // a second little stash up on the deck
        BuildAcornPile(house, c + Dir(stairA1 + 200f) * 2.75f + Vector3.up * DeckH);

        SetLayer(house.gameObject, GroundLayer);
    }

    static float RampY(float a, float a0, float a1, float y0, float y1)
    {
        return Mathf.Lerp(y0, y1, Mathf.Clamp01((a - a0) / (a1 - a0)));
    }

    static Vector3 Dir(float deg)
    {
        float r = deg * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(r), 0f, Mathf.Sin(r));
    }

    // n-sided (frustum) prism around the vertical axis through c; r1 = 0 gives a cone
    static void Prism(MeshBuilder mb, Vector3 c, float r0, float r1, float y0, float y1, int sides, float rotDeg, int sub, bool capTop, bool capBottom)
    {
        Vector3 b0 = c + Vector3.up * y0, b1 = c + Vector3.up * y1;
        float step = 360f / sides;
        for (int j = 0; j < sides; j++)
        {
            Vector3 d = Dir(rotDeg + j * step), d2 = Dir(rotDeg + (j + 1) * step);
            Vector3 outV = Dir(rotDeg + (j + 0.5f) * step);
            Vector3 p0 = b0 + d * r0, p1 = b0 + d2 * r0, q0 = b1 + d * r1, q1 = b1 + d2 * r1;
            mb.Tri(p0, p1, q0, sub, outV);
            if (r1 > 0.001f) mb.Tri(p1, q1, q0, sub, outV);
            if (capTop && r1 > 0.001f) mb.Tri(b1, q0, q1, sub, Vector3.up);
            if (capBottom && r0 > 0.001f) mb.Tri(b0, p0, p1, sub, Vector3.down);
        }
    }

    // chunky low-poly leaf blob
    static void Blob(MeshBuilder mb, Vector3 c, float r, int sub, int seed)
    {
        const int stacks = 4, slices = 7;
        Vector3[,] p = new Vector3[stacks + 1, slices];
        for (int i = 0; i <= stacks; i++)
        {
            float phi = Mathf.PI * i / stacks;
            bool pole = i == 0 || i == stacks;
            for (int j = 0; j < slices; j++)
            {
                float th = (j + (i % 2) * 0.5f) * Mathf.PI * 2f / slices;
                float k = 1f + 0.16f * Jit(seed * 31 + i, pole ? 0 : j);
                p[i, j] = c + new Vector3(Mathf.Sin(phi) * Mathf.Cos(th) * r * k, Mathf.Cos(phi) * r * 0.78f * k, Mathf.Sin(phi) * Mathf.Sin(th) * r * k);
            }
        }
        for (int i = 0; i < stacks; i++)
            for (int j = 0; j < slices; j++)
            {
                int j1 = (j + 1) % slices;
                Vector3 a = p[i, j], b = p[i, j1], d = p[i + 1, j], e = p[i + 1, j1];
                mb.Tri(a, b, d, sub, (a + b + d) / 3f - c);
                mb.Tri(b, e, d, sub, (b + e + d) / 3f - c);
            }
    }

    static void Rail(Transform parent, Vector3 a, Vector3 b, Material mat, bool solid)
    {
        Vector3 d = b - a;
        if (d.sqrMagnitude < 0.0001f) return;
        GameObject rail = Prim(PrimitiveType.Cube, "Rail", parent, (a + b) * 0.5f, new Vector3(0.09f, 0.09f, d.magnitude + 0.08f), mat, solid);
        rail.transform.rotation = Quaternion.LookRotation(d);
    }

    static void RoundWindow(Transform parent, Vector3 pos, Vector3 outDir, float size, Material frame, Material bars, Material glow)
    {
        Quaternion rot = Quaternion.LookRotation(outDir) * Quaternion.Euler(90f, 0f, 0f);
        GameObject f = Prim(PrimitiveType.Cylinder, "WindowFrame", parent, pos + outDir * 0.02f, new Vector3(size + 0.2f, 0.05f, size + 0.2f), frame, false);
        f.transform.rotation = rot;
        GameObject g = Prim(PrimitiveType.Cylinder, "Window", parent, pos + outDir * 0.06f, new Vector3(size, 0.03f, size), glow, false);
        g.transform.rotation = rot;
        Quaternion face = Quaternion.LookRotation(outDir);
        GameObject h = Prim(PrimitiveType.Cube, "WindowBarH", parent, pos + outDir * 0.1f, new Vector3(size, 0.06f, 0.03f), bars, false);
        h.transform.rotation = face;
        GameObject v = Prim(PrimitiveType.Cube, "WindowBarV", parent, pos + outDir * 0.1f, new Vector3(0.06f, size, 0.03f), bars, false);
        v.transform.rotation = face;
    }

    static void PointLight(Transform parent, string name, Vector3 pos, float range, float intensity)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.78f, 0.45f);
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
    }

    static void ColliderObject(Transform parent, string name, MeshBuilder mb, string meshName, bool convex)
    {
        Mesh m = SaveMesh(mb.Build(meshName), GenDir + "/" + meshName + ".asset");
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        MeshCollider col = go.AddComponent<MeshCollider>();
        col.sharedMesh = m;
        col.convex = convex;
    }

    static void BuildAcornPile(Transform parent, Vector3 center)
    {
        Transform pile = Child(parent, "AcornStash");
        Material nut = Mat("Acorn", new Color(0.62f, 0.38f, 0.17f));
        Material capMat = Mat("Acorn_Cap", new Color(0.38f, 0.27f, 0.16f));
        int n = 0;
        for (int layer = 0; layer < 3; layer++)
        {
            int count = layer == 0 ? 8 : layer == 1 ? 4 : 1;
            float ring = layer == 0 ? 0.42f : layer == 1 ? 0.22f : 0f;
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count + layer * 0.4f;
                Vector3 p = center + new Vector3(Mathf.Cos(a) * ring, 0.14f + layer * 0.22f, Mathf.Sin(a) * ring);
                Quaternion tilt = Quaternion.Euler(R(-25f, 25f), R(0f, 360f), R(-25f, 25f));
                GameObject body = Prim(PrimitiveType.Sphere, "Acorn_" + n, pile, p, new Vector3(0.24f, 0.3f, 0.24f), nut, false);
                body.transform.rotation = tilt;
                GameObject c = Prim(PrimitiveType.Sphere, "Cap", body.transform, Vector3.zero, Vector3.one, capMat, false);
                c.transform.localPosition = new Vector3(0f, 0.32f, 0f);
                c.transform.localScale = new Vector3(1.12f, 0.5f, 1.12f);
                n++;
            }
        }
    }

    // =====================================================================
    // Jump plank pointing off the island (towards the future big tree)
    // =====================================================================

    static void BuildJumpPlank(Transform parent, float plankZ)
    {
        Transform t = Child(parent, "JumpPlank");
        Vector3 basePos = Ground(new Vector2(0f, plankZ));
        float length = 6.5f;
        Quaternion rot = Quaternion.Euler(-8f, 0f, 0f);
        Material wood = LoadOr("Assets/Materials/OnlyUp/WoodPlanks.mat", "Wood_Light", new Color(0.72f, 0.55f, 0.34f));

        GameObject plank = Prim(PrimitiveType.Cube, "Plank", t, basePos + rot * new Vector3(0f, 0.12f, length * 0.5f - 0.5f), new Vector3(1.4f, 0.22f, length), wood);
        plank.transform.rotation = rot;
        plank.layer = GroundLayer;

        Material dark = Mat("Wood_Dark", new Color(0.32f, 0.2f, 0.12f));
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject post = Prim(PrimitiveType.Cube, "Post", t, basePos + new Vector3(side * 0.55f, -1.4f, 2.2f), new Vector3(0.22f, 3f, 0.22f), dark, false);
            post.transform.rotation = Quaternion.Euler(-22f, 0f, 0f);
        }

        // sign with an arrow
        Vector3 signPos = Ground(new Vector2(1.5f, plankZ - 0.6f));
        Prim(PrimitiveType.Cylinder, "SignPost", t, signPos + Vector3.up * 0.8f, new Vector3(0.14f, 0.8f, 0.14f), dark, false);
        GameObject board = Prim(PrimitiveType.Cube, "SignArrow", t, signPos + Vector3.up * 1.45f + Vector3.forward * 0.1f, new Vector3(0.08f, 0.32f, 1.0f), wood, false);
        GameObject head = Prim(PrimitiveType.Cube, "SignArrowHead", t, signPos + Vector3.up * 1.45f + Vector3.forward * 0.68f, new Vector3(0.08f, 0.36f, 0.36f), wood, false);
        head.transform.rotation = Quaternion.Euler(45f, 0f, 0f);

        _keepOut.Add(new KeyValuePair<Vector2, float>(new Vector2(0f, plankZ), 2.5f));
        _keepOut.Add(new KeyValuePair<Vector2, float>(new Vector2(1.5f, plankZ - 0.6f), 0.8f));
    }

    // =====================================================================
    // Trees and scatter
    // =====================================================================

    static Vector2 BuildBigTree(Transform parent)
    {
        float a = BigTreeAngleDeg * Mathf.Deg2Rad;
        Vector2 xz = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Rim(a) * 0.78f;
        Placed tree = PlaceModel(ModelPath(HasKit ? "kit:TwistedTree_2" : "CommonTree_1"), Child(parent, "BigOldTree"), Ground(xz), 15f, 40f, 0.3f, 0f);
        if (tree.go != null) AddTrunkCollider(tree.go, 15f, 0.9f);
        _keepOut.Add(new KeyValuePair<Vector2, float>(xz, 3f));
        return xz;
    }

    static void BuildTrees(Transform parent)
    {
        Transform trees = Child(parent, "Trees");
        string[] kinds = HasKit
            ? new[] { "kit:CommonTree_1", "kit:CommonTree_2", "kit:CommonTree_3", "kit:CommonTree_4", "kit:CommonTree_5",
                      "kit:Pine_1", "kit:Pine_3", "kit:Pine_4", "kit:TwistedTree_1", "kit:TwistedTree_4", "CommonTree_Autumn_1", "CommonTree_Autumn_3" }
            : new[]
        {
            "CommonTree_2", "CommonTree_3", "CommonTree_4", "CommonTree_5",
            "CommonTree_Autumn_1", "CommonTree_Autumn_3", "CommonTree_Autumn_4",
            "BirchTree_1", "BirchTree_2", "BirchTree_3", "BirchTree_Autumn_2",
            "PineTree_1", "PineTree_3"
        };
        int placed = 0;
        for (int attempt = 0; attempt < 400 && placed < 15; attempt++)
        {
            Vector2 p = RandomOnIsland(0.4f, 0.88f);
            if (!Free(p, 3.2f)) continue;
            string kind = kinds[_rng.Next(kinds.Length)];
            float h = R(6f, 10f);
            Placed tree = PlaceModel(ModelPath(kind), trees, Ground(p), h, R(0f, 360f), 0.2f, 0f);
            if (tree.go == null) continue;
            AddTrunkCollider(tree.go, h, 0.3f);
            _keepOut.Add(new KeyValuePair<Vector2, float>(p, 1.2f));
            placed++;
        }
    }

    static void BuildScatter(Transform parent)
    {
        Transform decor = Child(parent, "Decor");
        if (HasKit)
        {
            Scatter(decor, new[] { "kit:Bush_Common", "kit:Bush_Common_Flowers", "BushBerries_1" }, 16, 0.8f, 1.5f, 0.25f, 0.92f, 1.0f, false);
            Scatter(decor, new[] { "kit:Rock_Medium_1", "kit:Rock_Medium_2", "kit:Rock_Medium_3", "Rock_Moss_1", "Rock_Moss_3" }, 12, 0.4f, 1.3f, 0.3f, 0.95f, 0.7f, true);
            Scatter(decor, new[] { "kit:Fern_1", "kit:Plant_1", "kit:Plant_7", "kit:Plant_1_Big", "kit:Mushroom_Common" }, 22, 0.35f, 0.9f, 0.1f, 0.93f, 0.4f, false);
            Scatter(decor, new[] { "kit:Flower_3_Group", "kit:Flower_4_Group", "kit:Clover_1", "kit:Clover_2" }, 30, 0.3f, 0.5f, 0.05f, 0.93f, 0.25f, false);
            Scatter(decor, new[] { "kit:Grass_Common_Short", "kit:Grass_Wispy_Short", "kit:Grass_Wispy_Tall", "kit:Grass_Common_Tall" }, 90, 0.3f, 0.6f, 0.0f, 0.96f, 0.1f, false);
            Scatter(decor, new[] { "kit:Pebble_Round_1", "kit:Pebble_Round_3", "kit:Pebble_Square_2", "kit:Pebble_Square_5" }, 20, 0.1f, 0.25f, 0.1f, 0.95f, 0.1f, false);
            Scatter(decor, new[] { "TreeStump" }, 2, 0.6f, 0.8f, 0.4f, 0.85f, 0.8f, true);
            BuildPathStones(decor);
            return;
        }
        Scatter(decor, new[] { "Bush_1", "Bush_2", "BushBerries_1", "BushBerries_2" }, 16, 0.8f, 1.5f, 0.25f, 0.92f, 1.0f, false);
        Scatter(decor, new[] { "Rock_Moss_1", "Rock_Moss_2", "Rock_Moss_3", "Rock_1", "Rock_4", "Rock_6" }, 12, 0.4f, 1.3f, 0.3f, 0.95f, 0.7f, true);
        Scatter(decor, new[] { "Plant_1", "Plant_2", "Plant_3", "Plant_4", "Plant_5" }, 18, 0.4f, 0.9f, 0.1f, 0.93f, 0.4f, false);
        Scatter(decor, new[] { "Flowers" }, 26, 0.35f, 0.55f, 0.05f, 0.93f, 0.25f, false);
        Scatter(decor, new[] { "Grass", "Grass_2", "Grass_Short" }, 70, 0.3f, 0.55f, 0.0f, 0.96f, 0.1f, false);
        Scatter(decor, new[] { "TreeStump" }, 2, 0.6f, 0.8f, 0.4f, 0.85f, 0.8f, true);
    }

    // flat stepping stones along the path from the house to the jump plank
    static void BuildPathStones(Transform parent)
    {
        Transform stones = Child(parent, "PathStones");
        string[] kinds = { "kit:RockPath_Round_Small_1", "kit:RockPath_Round_Small_2", "kit:RockPath_Round_Small_3" };
        float length = Vector2.Distance(_pathA, _pathB);
        Vector2 dir = (_pathB - _pathA).normalized;
        Vector2 side = new Vector2(-dir.y, dir.x);
        int n = 0;
        for (float d = 0.6f; d < length - 1.2f; d += 1.25f)
        {
            Vector2 p = _pathA + dir * d + side * (Mathf.Sin(d * 0.9f) * 0.35f);
            Placed stone = PlaceModel(ModelPath(kinds[_rng.Next(kinds.Length)]), stones, Ground(p), 1f, R(0f, 360f), 0.04f, R(0.85f, 1.1f));
            if (stone.go != null) n++;
        }
    }

    static void Scatter(Transform parent, string[] kinds, int count, float minH, float maxH, float minFrac, float maxFrac, float pad, bool solid)
    {
        int placed = 0;
        for (int attempt = 0; attempt < count * 25 && placed < count; attempt++)
        {
            Vector2 p = RandomOnIsland(minFrac, maxFrac);
            if (!Free(p, pad)) continue;
            string kind = kinds[_rng.Next(kinds.Length)];
            Placed obj = PlaceModel(ModelPath(kind), parent, Ground(p), R(minH, maxH), R(0f, 360f), 0.05f, 0f);
            if (obj.go == null) continue;
            if (solid)
            {
                AddMeshColliders(obj.go, true);
                SetLayer(obj.go, GroundLayer);
                _keepOut.Add(new KeyValuePair<Vector2, float>(p, Mathf.Max(obj.size.x, obj.size.z) * 0.5f));
            }
            placed++;
        }
    }

    static Vector2 RandomOnIsland(float minFrac, float maxFrac)
    {
        float a = R(0f, Mathf.PI * 2f);
        float f = Mathf.Sqrt(R(minFrac * minFrac, maxFrac * maxFrac));
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Rim(a) * f;
    }

    static bool Free(Vector2 p, float pad)
    {
        if (DistToPath(p) < 1.5f + pad * 0.5f) return false;
        if (Vector2.Distance(p, SpawnXZ) < 2.2f + pad) return false;
        foreach (KeyValuePair<Vector2, float> k in _keepOut)
            if (Vector2.Distance(p, k.Key) < k.Value + pad) return false;
        return true;
    }

    // =====================================================================
    // Player
    // =====================================================================

    static void PlacePlayer(float plankZ)
    {
        GameObject player = FindRoots(new[] { "Player" }).FirstOrDefault();
        if (player == null)
        {
            Debug.LogWarning("Going Nuts: объект Player не найден, игрок не перемещён.");
            return;
        }
        Undo.RecordObject(player.transform, "Move player to island");
        Vector3 spawn = Ground(SpawnXZ) + Vector3.up * 1.0f;
        player.transform.position = spawn;
        Vector3 look = new Vector3(0f, 0f, plankZ) - new Vector3(spawn.x, 0f, spawn.z);
        player.transform.rotation = Quaternion.LookRotation(look.normalized);
    }

    // =====================================================================
    // Helpers
    // =====================================================================

    struct Placed
    {
        public GameObject go;
        public Vector3 size;
    }

    // Instantiates a model so that its bottom sits on groundPos and its height is targetH.
    // If maxWidth > 0 the model is also shrunk so it is not wider than that.
    static Placed PlaceModel(string path, Transform parent, Vector3 groundPos, float targetH, float yaw, float sink, float maxWidth)
    {
        Placed result = new Placed();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning("Going Nuts: модель не найдена: " + path);
            return result;
        }
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.transform.position = Vector3.zero;
        Bounds b = GetBounds(inst);
        if (b.size.y < 0.0001f) b.size = Vector3.one;
        float s = targetH / b.size.y;
        if (maxWidth > 0f) s = Mathf.Min(s, maxWidth / Mathf.Max(b.size.x, b.size.z, 0.0001f));
        inst.transform.localScale *= s;

        GameObject holder = new GameObject(prefab.name);
        holder.transform.SetParent(parent, false);
        holder.transform.position = groundPos;
        holder.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        inst.transform.SetParent(holder.transform, false);
        inst.transform.localPosition = new Vector3(-b.center.x * s, -b.min.y * s - sink, -b.center.z * s);

        result.go = holder;
        result.size = b.size * s;
        return result;
    }

    static Bounds GetBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static void AddTrunkCollider(GameObject holder, float height, float minRadius)
    {
        CapsuleCollider c = holder.AddComponent<CapsuleCollider>();
        c.direction = 1;
        c.radius = Mathf.Clamp(height * 0.04f, minRadius, 1.2f);
        c.height = height * 0.5f;
        c.center = new Vector3(0f, height * 0.25f, 0f);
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

    static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 worldPos, Vector3 scale, Material mat, bool keepCollider = true)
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

    static Vector2 Rot2(Vector2 v, float deg)
    {
        float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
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
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        m.color = color;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.12f);
        EditorUtility.SetDirty(m);
        _mats[name] = m;
        return m;
    }

    static Material GlowMat(string name, Color color)
    {
        Material m = Mat(name, color);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", color * 1.6f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material LoadOr(string path, string fallbackName, Color fallbackColor)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        return m != null ? m : Mat(fallbackName, fallbackColor);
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

    static List<GameObject> FindRoots(string[] names)
    {
        List<GameObject> list = new List<GameObject>();
        foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
            if (names.Contains(go.name)) list.Add(go);
        return list;
    }

    static float R(float min, float max)
    {
        return min + (float)_rng.NextDouble() * (max - min);
    }

    static float Smooth01(float v)
    {
        v = Mathf.Clamp01(v);
        return v * v * (3f - 2f * v);
    }

    // deterministic hash noise in [-1, 1]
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

        // adds a flat-shaded triangle, flipping it so it faces along 'facing'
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
