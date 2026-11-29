using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Going Nuts: the Great Tree — a giant procedural tree on the island at the end of route part 1,
// with a parkour climb spiralling around its trunk up to a hollow under the crown.
// Menu: Going Nuts > Построить Великое Дерево
// The climb is split into height bands (Band_1_Korni ... Band_4_Krona, each with a BiomeBand
// component) so a later pass can turn bands into other biomes (winter, pirates, ...).
public static partial class ParkourRouteBuilder
{
    const string GreatTreeRootName = "GN_GreatTree";
    const float TreeH = 138f;           // trunk height above the island
    const float TreeRouteTop = 104f;    // the spiral climbs to about this height, then the lookout and the hollow

    static readonly float[] TreeBandFrom = { 0f, 28f, 56f, 84f };
    static readonly string[] TreeBandNames = { "Band_1_Korni", "Band_2_Stvol", "Band_3_Vetvi", "Band_4_Krona" };
    static readonly string[] TreeBandZones = { "Корни Великого Дерева", "Ствол", "Ветви", "Крона" };
    // B branch, b long flat jump to a branch, D double-jump branch, F shelf fungus, I island,
    // C checkpoint island, G glide to a far island, M bouncy mushroom, U fan updraft
    static readonly string[] TreeBandPatterns = { "BFBDFBIBFMB", "CFBIbFDGBMBFUI", "CBbDIFGBMFBUBI", "CFDBIGBFMBD" };

    static Vector3 _treeBase;
    const string EnergyBarModel = "Assets/Imported/Snickers/snickers.glb";
    static float _hollowTh, _hollowH;
    static Transform _treeColliders;   // capsule colliders that follow every branch, root and limb
    const float TreeUpdraftHeight = 13.5f;   // tree whirlwinds lift just enough to reach the next island   // where the goal hollow sits (angle, height of its centre)

    class TreeStep
    {
        public char kind;   // B F I G C M U L(lookout)
        public float th, h, rho;
        public int band;
    }

    class TreeBand
    {
        public Transform t;
        public MeshBuilder bark = new MeshBuilder(1);
        public MeshBuilder fungi = new MeshBuilder(3);
        public MeshBuilder leaves = new MeshBuilder(2);
        public Transform acorns;
    }

    // =====================================================================
    // Menu
    // =====================================================================

    [MenuItem("Going Nuts/Построить Великое Дерево", false, 3)]
    public static void BuildGreatTreeFromMenu()
    {
        bool ok = EditorUtility.DisplayDialog(
            "Going Nuts",
            "Построить Великое Дерево с паркуром вокруг ствола?\n\n" +
            "• Заглушка дерева из участка 1 будет скрыта (не удалена).\n" +
            "• Если дерево уже есть, оно пересоберётся заново.\n" +
            "• Сцена НЕ сохраняется автоматически: Ctrl+Z отменит всё, Ctrl+S сохранит.",
            "Построить", "Отмена");
        if (!ok) return;
        BuildGreatTree();
    }

    [MenuItem("Going Nuts/Удалить Великое Дерево", false, 23)]
    public static void RemoveGreatTree()
    {
        GameObject tree = FindRoot(GreatTreeRootName);
        if (tree != null) Undo.DestroyObjectImmediate(tree);
        GameObject ph = FindPlaceholder();
        if (ph != null)
        {
            Undo.RecordObject(ph, "Show Great Tree placeholder");
            ph.SetActive(true);
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    static GameObject FindPlaceholder()
    {
        GameObject route = FindRoot(RootName);
        if (route == null) return null;
        Transform t = route.transform.Find("5_Podnozhie/GreatTree_Placeholder");
        return t != null ? t.gameObject : null;
    }

    // =====================================================================
    // Build
    // =====================================================================

    static void BuildGreatTree()
    {
        Scene scene = SceneManager.GetActiveScene();
        EnsureFolder(GenDir);
        EnsureFolder(MatDir);
        BackupScene(scene);

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Build Great Tree");
        int undoGroup = Undo.GetCurrentGroup();

        GameObject old = FindRoot(GreatTreeRootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        _rng = new System.Random(4242);
        _mats = new Dictionary<string, Material>();
        _islandCount = 100;   // tree islands save as RouteIsland_101... and never clash with route part 1
        _start = FindPlankEnd();
        // same spot as the placeholder: centre of the trunk on the big foot island (route part 1, section 5)
        _treeBase = _start + new Vector3(0f, 12.2f, 122f) + Vector3.up * MiniTopHeight(new Vector3(0f, 0f, 4f), 13f);

        GameObject ph = FindPlaceholder();
        if (ph != null)
        {
            Undo.RecordObject(ph, "Hide Great Tree placeholder");
            ph.SetActive(false);
        }

        _root = new GameObject(GreatTreeRootName).transform;
        _root.position = _treeBase;
        Undo.RegisterCreatedObjectUndo(_root.gameObject, "Build Great Tree");
        _treeColliders = Child(_root, "BranchColliders");

        // bands
        TreeBand[] bands = new TreeBand[TreeBandNames.Length];
        for (int i = 0; i < bands.Length; i++)
        {
            bands[i] = new TreeBand();
            bands[i].t = Child(_root, TreeBandNames[i]);
            bands[i].acorns = Child(bands[i].t, "Acorns");
            BiomeBand bb = bands[i].t.gameObject.AddComponent<BiomeBand>();
            bb.bandName = TreeBandNames[i];
            bb.theme = "forest";
            bb.minY = _treeBase.y + (i == 0 ? -20f : TreeBandFrom[i]);
            bb.maxY = _treeBase.y + (i + 1 < bands.Length ? TreeBandFrom[i + 1] : TreeH + 30f);
            bb.axis = _treeBase;
        }

        List<TreeStep> steps = PlanTreeRoute();

        BuildTrunk(steps);
        BuildTreeRoute(steps, bands);
        BuildDecorBranches(steps, bands);
        BuildHollow(bands[bands.Length - 1]);

        // band meshes
        for (int i = 0; i < bands.Length; i++)
        {
            TreeBand b = bands[i];
            string n = "GreatTree_B" + (i + 1);
            TreeMeshObject(b.t, "Branches", SaveMesh(b.bark.Build(n + "_Branches"), GenDir + "/" + n + "_Branches.asset"),
                new[] { Mat("Bark", new Color(0.42f, 0.29f, 0.18f)) }, false);
            TreeMeshObject(b.t, "Fungi", SaveMesh(b.fungi.Build(n + "_Fungi"), GenDir + "/" + n + "_Fungi.asset"),
                new[] { Mat("Fungus_Top", new Color(0.80f, 0.55f, 0.32f)), Mat("Fungus_Under", new Color(0.95f, 0.90f, 0.78f)), Mat("Fungus_Rim", new Color(0.86f, 0.42f, 0.2f)) }, true);
            TreeMeshObject(b.t, "Leaves", SaveMesh(b.leaves.Build(n + "_Leaves"), GenDir + "/" + n + "_Leaves.asset"),
                new[] { Mat("Leaves_Great", new Color(0.30f, 0.56f, 0.22f)), Mat("Leaves_Great_Light", new Color(0.45f, 0.68f, 0.27f)) }, false);
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = _root.gameObject;
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
        Debug.Log("Going Nuts: Великое Дерево построено (версия кода: " + GoingNutsDiagnostics.CodeVersion + "), шагов паркура: " + steps.Count + ". Сцена не сохранена: Ctrl+S, чтобы сохранить, Ctrl+Z, чтобы отменить.");
    }

    // =====================================================================
    // Tree shape
    // =====================================================================

    // trunk centre at height h, relative to the tree base (the trunk leans gently)
    static Vector3 TreeLocal(float h)
    {
        return new Vector3(1.4f * Mathf.Sin(h / 34f), h, 1.0f * (Mathf.Sin(h / 26f + 1.3f) - Mathf.Sin(1.3f)));
    }

    static float TreeRadius(float h)
    {
        h = Mathf.Max(h, 0f);
        return Mathf.Lerp(5f, 2.4f, Mathf.Pow(Mathf.Clamp01(h / TreeH), 0.85f)) + 2.2f * Mathf.Exp(-h / 2.5f);
    }

    static Vector3 TreeDir(float th)
    {
        return new Vector3(Mathf.Cos(th), 0f, Mathf.Sin(th));
    }

    // local point at angle th, height h, distance rho from the trunk axis
    static Vector3 TreeAt(float th, float h, float rho)
    {
        return TreeLocal(h) + TreeDir(th) * rho;
    }

    static Vector3 TreeWorld(float th, float h, float rho)
    {
        return _treeBase + TreeAt(th, h, rho);
    }

    static Vector3 TrunkHint(Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 m = (a + b + c) / 3f;
        Vector3 ax = TreeLocal(m.y);
        return new Vector3(m.x - ax.x, 0f, m.z - ax.z);
    }

    static void BuildTrunk(List<TreeStep> steps)
    {
        MeshBuilder mb = new MeshBuilder(3);
        const int sides = 18;
        const float step = 2f;
        int rings = Mathf.CeilToInt((TreeH + 3f) / step);
        Vector3[,] v = new Vector3[rings + 1, sides];
        float[] hs = new float[rings + 1];
        for (int k = 0; k <= rings; k++)
        {
            float h = Mathf.Min(-3f + k * step, TreeH);
            hs[k] = h;
            for (int j = 0; j < sides; j++)
            {
                float a = j * Mathf.PI * 2f / sides + h * 0.012f;
                float rr = TreeRadius(h) * (1f + 0.07f * Jit(j, 11) + 0.025f * Jit(k * 3 + 1, j));
                v[k, j] = TreeLocal(h) + new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr);
            }
        }
        for (int k = 0; k < rings; k++)
        {
            for (int j = 0; j < sides; j++)
            {
                int j1 = (j + 1) % sides;
                int sub = j % 3 == 0 ? 1 : 0;
                if (hs[k] < 5f && Jit(k, j * 7) > 0.1f) sub = 2;   // moss at the foot
                Vector3 a = v[k, j], b = v[k, j1], c = v[k + 1, j], d = v[k + 1, j1];
                mb.Tri(a, b, c, sub, TrunkHint(a, b, c));
                mb.Tri(b, d, c, sub, TrunkHint(b, d, c));
            }
        }
        Vector3 apex = TreeLocal(TreeH + 1.5f);
        for (int j = 0; j < sides; j++)
        {
            int j1 = (j + 1) % sides;
            Vector3 a = v[rings, j], b = v[rings, j1];
            mb.Tri(a, b, apex, 1, TrunkHint(a, b, apex) + Vector3.up);
        }

        // big roots over the foot island; keep the spot under the first branch clear
        float firstTh = steps[0].th;
        Vector3 islandCentre = new Vector3(0f, 0f, -4f);
        int rootCount = 9;
        for (int i = 0; i < rootCount; i++)
        {
            float th = i * Mathf.PI * 2f / rootCount + R(-0.2f, 0.2f);
            if (Mathf.Abs(Mathf.DeltaAngle(th * Mathf.Rad2Deg, firstTh * Mathf.Rad2Deg)) < 18f) continue;
            Vector3 d = TreeDir(th);
            Vector3 p0 = TreeLocal(5f) + d * (TreeRadius(5f) - 1f);
            Vector3 p1 = TreeLocal(1f) + d * (TreeRadius(0f) + 1.5f);
            Vector3 p2 = TreeLocal(-0.6f) + d * (TreeRadius(0f) + R(4f, 7f));
            Vector3 flat = new Vector3(p2.x - islandCentre.x, 0f, p2.z - islandCentre.z);
            if (flat.magnitude > 12f) p2 += Vector3.down * 3.5f;   // past the island edge: hang down
            TreeTube(mb, Bezier(p0, p1, p2, 10), 1.5f, 0.3f, 8, 2.0f);
        }

        // limbs carrying the crown; they avoid the side of the lookout
        float lookTh = _hollowTh;
        List<Vector3> limbEnds = new List<Vector3>();
        for (int i = 0; i < 4; i++)
        {
            float th = lookTh + Mathf.PI * 0.25f + i * Mathf.PI * 0.5f + R(-0.15f, 0.15f);
            Vector3 d = TreeDir(th);
            Vector3 p0 = TreeLocal(TreeH - 16f) + d * (TreeRadius(TreeH - 16f) - 1.2f);
            Vector3 p1 = TreeLocal(TreeH - 2f) + d * 5f;
            Vector3 p2 = TreeLocal(TreeH + R(10f, 14f)) + d * R(11f, 14f);
            TreeTube(mb, Bezier(p0, p1, p2, 10), 1.7f, 0.5f, 8);
            limbEnds.Add(p2);
        }

        Mesh trunk = SaveMesh(mb.Build("GreatTree_Trunk"), GenDir + "/GreatTree_Trunk.asset");
        TreeMeshObject(_root, "Trunk", trunk, new[]
        {
            Mat("Bark", new Color(0.42f, 0.29f, 0.18f)),
            Mat("Bark_Dark", new Color(0.31f, 0.21f, 0.13f)),
            Mat("Moss", new Color(0.33f, 0.55f, 0.2f))
        }, true);

        // crown: big leaf clumps around the limb ends and above the trunk
        MeshBuilder crown = new MeshBuilder(2);
        int seed = 1;
        foreach (Vector3 e in limbEnds)
        {
            LeafBlob(crown, e + Vector3.up * 1.5f, R(7f, 8.5f), seed++);
            LeafBlob(crown, e + TreeDir(R(0f, 6.28f)) * 4f + Vector3.up * R(-1f, 3f), R(4.5f, 6f), seed++);
        }
        LeafBlob(crown, TreeLocal(TreeH + 16f), 9f, seed++);
        for (int i = 0; i < 12; i++)
        {
            float th = R(0f, Mathf.PI * 2f);
            float rad = R(5f, 8f);
            float h = Mathf.Max(TreeH + R(2f, 20f), TreeH - 2f + rad * 0.8f);
            LeafBlob(crown, TreeAt(th, h, R(4f, 15f)), rad, seed++);
        }
        Mesh crownMesh = SaveMesh(crown.Build("GreatTree_Crown"), GenDir + "/GreatTree_Crown.asset");
        TreeMeshObject(_root, "Crown", crownMesh, new[]
        {
            Mat("Leaves_Great", new Color(0.30f, 0.56f, 0.22f)),
            Mat("Leaves_Great_Light", new Color(0.45f, 0.68f, 0.27f))
        }, false);
    }

    // =====================================================================
    // Route planning: a spiral of steps around the trunk
    // =====================================================================

    static void TreeTokenSpec(char tok, out char kind, out float rise, out float gap)
    {
        switch (tok)
        {
            case 'b': kind = 'B'; rise = 0.6f; gap = 3.5f; break;
            case 'D': kind = 'B'; rise = 2.2f; gap = 2.0f; break;   // needs the double jump (max ~4.3 m)
            case 'F': kind = 'F'; rise = 1.2f; gap = 1.8f; break;
            case 'I': kind = 'I'; rise = 1.2f; gap = 2.8f; break;
            case 'C': kind = 'C'; rise = 1.0f; gap = 2.6f; break;
            case 'G': kind = 'G'; rise = -1.5f; gap = 7.5f; break;
            case 'M': kind = 'M'; rise = 0.3f; gap = 2.2f; break;
            case 'U': kind = 'U'; rise = 0.5f; gap = 2.5f; break;
            default: kind = 'B'; rise = 1.3f; gap = 2.2f; break;   // single jump is ~2.15 m
        }
    }

    static float TreeStepSize(char k)
    {
        switch (k)
        {
            case 'F': return 1.6f;
            case 'I': return 2.6f;
            case 'G': return 3.0f;
            case 'C': return 3.8f;
            case 'M': return 1.6f;
            case 'U': return 3.25f;
            case 'L': return 3.6f;
            case 'S': return 3.0f;
            case 'K': return 3.4f;
            default: return 0.6f;   // branch: narrow sideways, long outwards
        }
    }

    static float TreeStepRho(char k, float h)
    {
        float r = TreeRadius(h);
        switch (k)
        {
            case 'F': return r + 1.2f;
            case 'I': return r + 5.1f;
            case 'G': return r + 5.5f;
            case 'C': return r + 6.3f;
            case 'M': return r + 4.5f;
            case 'U': return r + 6.25f;
            case 'L': return r + 10f;
            case 'S': return r + 9f;
            case 'K': return r + 12f;
            default: return r + 3.5f;
        }
    }

    // free height a step needs under itself (its own cone, stem...) plus room for the player
    static float TreeStepClearance(char k)
    {
        switch (k)
        {
            case 'I': return 5f;
            case 'G': return 5.5f;
            case 'C': return 6.5f;
            case 'U': return 6f;
            case 'M': return 7.5f;
            case 'L': return 6f;
            case 'S': return 5.5f;
            case 'K': return 6f;
            case 'F': return 1.2f;
            default: return 1.5f;
        }
    }

    static float TreeOverlapHalf(char k)
    {
        return k == 'B' ? 3f : TreeStepSize(k);
    }

    static Vector2 TreeFlat(float th, float rho)
    {
        return new Vector2(Mathf.Cos(th) * rho, Mathf.Sin(th) * rho);
    }

    static bool TreeStepBlocked(char kind, float th, float h, float rho, List<TreeStep> steps)
    {
        Vector2 p = TreeFlat(th, rho);
        StepVolume(kind, th, h, rho, false, out Vector3 na, out Vector3 nb, out float npr, out float ny0, out float ny1);
        for (int i = 0; i < steps.Count - 1; i++)
        {
            TreeStep e = steps[i];
            // real shapes must not overlap (a branch is long, an island has a cone under it)
            StepVolume(e.kind, e.th, e.h, e.rho, false, out Vector3 ea, out Vector3 eb, out float epr, out float ey0, out float ey1);
            if (ny0 < ey1 && ey0 < ny1 && SegDist2D(na, nb, ea, eb) < npr + epr) return true;
            float d = Vector2.Distance(p, TreeFlat(e.th, e.rho));
            if (e.kind == 'U')
            {
                if (d < 2.6f + TreeOverlapHalf(kind) + 1f && h > e.h - TreeStepClearance(kind) - 2f && h < e.h + 20f) return true;
                continue;
            }
            if (kind == 'U' && d < 2.6f + TreeOverlapHalf(e.kind) + 1f && e.h > h - TreeStepClearance(e.kind) - 2f && e.h < h + 20f) return true;
            if (d < TreeOverlapHalf(kind) + TreeOverlapHalf(e.kind) + 1f)
            {
                if (h >= e.h && h - e.h < TreeStepClearance(kind) + 2.2f) return true;
                if (h < e.h && e.h - h < TreeStepClearance(e.kind) + 2.2f) return true;
            }
        }
        return false;
    }

    // angle step so that the edge-to-edge gap between two steps is about 'gap'
    static float TreeAngleStep(float rhoA, float sizeA, float rhoB, float sizeB, float gap)
    {
        float d = gap + sizeA + sizeB;
        float c = (rhoA * rhoA + rhoB * rhoB - d * d) / (2f * rhoA * rhoB);
        return Mathf.Clamp(Mathf.Acos(Mathf.Clamp(c, -1f, 1f)), 0.3f, 1.4f);
    }

    static List<TreeStep> PlanTreeRoute()
    {
        List<TreeStep> steps = new List<TreeStep>();
        TreeStep first = new TreeStep { kind = 'B', th = -Mathf.PI * 0.5f + 0.6f, h = 1.2f, band = 0 };
        first.rho = TreeStepRho('B', first.h);
        steps.Add(first);

        float bonus = 0f, gapOverride = -1f;
        float noCheckpointBelow = -1f;   // a checkpoint within a whirlwind's reach could be skipped
        bool pendingCheckpoint = false;
        int bi = 0, pi = 0, guard = 0;
        TreeStep cur = first;
        while (!(cur.h >= TreeRouteTop && cur.kind != 'M' && cur.kind != 'U') && guard++ < 200)
        {
            int nb = 0;
            for (int i = 0; i < TreeBandFrom.Length; i++) if (cur.h >= TreeBandFrom[i]) nb = i;
            if (nb != bi) { bi = nb; pi = 0; }
            string pattern = TreeBandPatterns[bi];
            char tok = pattern[pi % pattern.Length];
            pi++;
            TreeTokenSpec(tok, out char kind, out float rise, out float gap);
            if (kind == 'C' && cur.h + rise < noCheckpointBelow)
            {
                // too close above a whirlwind: put a plain island here and the checkpoint a bit later
                kind = 'I';
                pendingCheckpoint = true;
            }
            else if (pendingCheckpoint && cur.h + rise >= noCheckpointBelow && (kind == 'B' || kind == 'F' || kind == 'I'))
            {
                TreeTokenSpec('C', out kind, out rise, out gap);
                pendingCheckpoint = false;
            }
            if (gapOverride > 0f) { gap = gapOverride; gapOverride = -1f; }
            float nh = cur.h + rise + bonus;
            bonus = 0f;

            TreeStep next = TryPlaceStep(steps, cur, kind, nh, gap, bi);
            steps.Add(next);
            cur = next;
            if (cur.kind == 'M') { bonus = 6.5f; gapOverride = 2.0f; }
            if (cur.kind == 'U') { bonus = 10.5f; gapOverride = 7.0f; noCheckpointBelow = cur.h + TreeUpdraftHeight + 9f; }
        }

        // how high the fan whirlwinds can throw you: top of the column plus jump/glide reserve
        float updraftReach = 0f;
        foreach (TreeStep s in steps)
            if (s.kind == 'U') updraftReach = Mathf.Max(updraftReach, s.h + 0.25f + TreeUpdraftHeight + 9f);

        // lookout island with the last checkpoint
        int lastBand = TreeBandFrom.Length - 1;
        TreeStep look = TryPlaceStep(steps, cur, 'L', cur.h + 2f, 3f, lastBand);
        steps.Add(look);
        cur = look;

        // finale: easy floating islands away from the trunk, up to a launch island
        // from which you glide down into the hollow (it sits out of the whirlwinds' reach)
        float porch = Mathf.Max(updraftReach, look.h + 3f);
        float launchH = porch + 4.5f;
        int fi = 0;
        while (cur.h + 1.3f < launchH - 0.6f && fi++ < 14)
        {
            TreeStep next = TryPlaceStep(steps, cur, 'S', cur.h + 1.3f, 2.0f, lastBand);
            steps.Add(next);
            cur = next;
        }
        TreeStep launch = TryPlaceStep(steps, cur, 'K', launchH, 2.0f, lastBand);
        steps.Add(launch);

        // the hollow faces the launch island: ~5.5 m of glide over a 4.5 m drop
        _hollowTh = launch.th;
        _hollowH = launchH - 4.5f + 1.5f;
        return steps;
    }

    static TreeStep TryPlaceStep(List<TreeStep> steps, TreeStep cur, char kind, float nh, float gap, int band)
    {
        List<char> kinds = new List<char> { kind };
        if (kind == 'B') { kinds.Add('F'); kinds.Add('I'); }
        else if (kind == 'F') { kinds.Add('B'); kinds.Add('I'); }
        else if (kind == 'G') { kinds.Add('I'); kinds.Add('B'); }
        float[] extras = { 0f, 3f, 6f, -2f };

        foreach (char k in kinds)
        {
            foreach (float extra in extras)
            {
                if ((k == 'B' || k == 'F') && extra != 0f) continue;
                float rho = TreeStepRho(k, nh) + extra;
                float dth = TreeAngleStep(cur.rho, TreeStepSize(cur.kind), rho, TreeStepSize(k), gap);
                if (!TreeStepBlocked(k, cur.th + dth, nh, rho, steps))
                    return new TreeStep { kind = k, th = cur.th + dth, h = nh, rho = rho, band = band };
            }
        }
        // still blocked: try a little higher, then a little further round the trunk
        float[] ups = { 0.8f, 1.6f };
        float[] small = { 0f, 3f, -2f };
        foreach (float up in ups)
            foreach (char k in kinds)
                foreach (float extra in small)
                {
                    if ((k == 'B' || k == 'F') && extra != 0f) continue;
                    float rho = TreeStepRho(k, nh + up) + extra;
                    float dth = TreeAngleStep(cur.rho, TreeStepSize(cur.kind), rho, TreeStepSize(k), gap);
                    if (!TreeStepBlocked(k, cur.th + dth, nh + up, rho, steps))
                        return new TreeStep { kind = k, th = cur.th + dth, h = nh + up, rho = rho, band = band };
                }
        for (float bump = 0.2f; bump <= 1.21f; bump += 0.2f)
            foreach (char k in kinds)
                foreach (float extra in small)
                {
                    if ((k == 'B' || k == 'F') && extra != 0f) continue;
                    float rho = TreeStepRho(k, nh) + extra;
                    float dth = TreeAngleStep(cur.rho, TreeStepSize(cur.kind), rho, TreeStepSize(k), gap) + bump;
                    if (!TreeStepBlocked(k, cur.th + dth, nh, rho, steps))
                        return new TreeStep { kind = k, th = cur.th + dth, h = nh, rho = rho, band = band };
                }
        // nothing fits perfectly: keep the planned piece anyway
        float r0 = TreeStepRho(kind, nh);
        float d0 = TreeAngleStep(cur.rho, TreeStepSize(cur.kind), r0, TreeStepSize(kind), gap);
        Debug.LogWarning("Going Nuts: шаг " + kind + " на высоте " + nh.ToString("0") + " м стоит близко к другому, проверь его.");
        return new TreeStep { kind = kind, th = cur.th + d0, h = nh, rho = r0, band = band };
    }

    // =====================================================================
    // Route pieces
    // =====================================================================

    static void BuildTreeRoute(List<TreeStep> steps, TreeBand[] bands)
    {
        GameObject acornPrefab = AcornBuilder.LoadAcornModel();
        int acornN = 0;
        GameObject barPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnergyBarModel);
        int barN = 0, fungusN = 0;
        // one bar on the foot island right next to the trunk, to try the power-up straight away
        EnergyBar(bands[0].t, TreeWorld(-Mathf.PI * 0.5f - 0.5f, 0.1f, TreeRadius(0f) + 2.5f) + Vector3.up * 1.0f, barPrefab, ++barN);
        for (int i = 0; i < steps.Count; i++)
        {
            TreeStep s = steps[i];
            TreeBand b = bands[s.band];
            Vector3 world = TreeWorld(s.th, s.h, s.rho);
            Vector3 acornAt = Vector3.zero;
            bool acorn = i % 3 == 1;

            switch (s.kind)
            {
                case 'B':
                    TreeBranch(b, s.th, s.h);
                    acornAt = world + Vector3.up * 1.4f;
                    break;
                case 'F':
                    Fungus(b.fungi, s.th, s.h, 3.6f, 2.6f);
                    acornAt = world + Vector3.up * 1.3f;
                    // energy bars on some shelves higher up: eat one and run up the trunk as a shortcut
                    if (s.band >= 1 && ++fungusN % 3 == 0)
                    {
                        EnergyBar(b.t, TreeWorld(s.th + 0.12f, s.h, TreeRadius(s.h) + 1.3f) + Vector3.up * 1.0f, barPrefab, ++barN);
                        acorn = false;
                    }
                    break;
                case 'I':
                case 'G':
                case 'S':
                    MiniIsland(b.t, world, TreeStepSize(s.kind));
                    acornAt = world + Vector3.up * 1.3f;
                    break;
                case 'C':
                    MiniIsland(b.t, world, TreeStepSize(s.kind));
                    AddCheckpoint(b.t, world, TreeBandZones[s.band]);
                    acorn = false;
                    break;
                case 'L':
                    MiniIsland(b.t, world, TreeStepSize(s.kind));
                    AddCheckpoint(b.t, world + (TreeLocal(s.h) + _treeBase - world).normalized * 1.2f, "Вершина");
                    acorn = false;
                    break;
                case 'K':
                    MiniIsland(b.t, world, TreeStepSize(s.kind));
                    AddCheckpoint(b.t, world - (TreeLocal(s.h) + _treeBase - world).normalized * 1.4f, "Прыжок к дуплу");
                    acorn = false;
                    break;
                case 'M':
                    Mushroom(b.t, world, 1.6f);
                    acornAt = world + Vector3.up * 6f;   // in the air on the way up: bounce to grab it
                    acorn = true;
                    break;
                case 'U':
                    UpdraftColumn(b.t, world + Vector3.up * 0.25f, 2.6f, TreeUpdraftHeight);
                    acornAt = world + Vector3.up * (TreeUpdraftHeight * 0.5f);   // inside the whirlwind
                    acorn = true;
                    break;
            }
            if (acorn) AcornBuilder.CreateAcorn(b.acorns, acornAt, "TreeAcorn_" + (++acornN), acornPrefab);
        }
    }

    static Vector3 BezierAt(Vector3 p0, Vector3 p1, Vector3 p2, float t)
    {
        return (1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * p1 + t * t * p2;
    }

    // a walkable branch growing out of the trunk; its top is at about height h near the trunk
    static void TreeBranch(TreeBand b, float th, float h)
    {
        Vector3 d = TreeDir(th);
        float r = TreeRadius(h);
        const float r0 = 0.9f, r1 = 0.55f, len = 6.5f;
        Vector3 p0 = TreeLocal(h - r0) + d * (r - 1.2f);
        Vector3 p2 = TreeLocal(h) + d * (r + len) + Vector3.up * 0.05f;
        Vector3 p1 = (p0 + p2) * 0.5f + Vector3.up * 0.2f;
        // a wide flat walkway along the whole top, so the squirrel never slides off the round branch
        TreeTube(b.bark, Bezier(p0, p1, p2, 8), r0, r1, 8, 2.2f);

        // a twig hanging to the side and a leaf tuft at the tip
        Vector3 side = Vector3.Cross(Vector3.up, d).normalized * (R(0f, 1f) < 0.5f ? 1f : -1f);
        Vector3 m = BezierAt(p0, p1, p2, 0.6f);
        Tube(b.bark, Bezier(m, m + side * 0.8f + Vector3.down * 0.2f, m + side * 1.7f + Vector3.down * 0.1f + d * 0.4f, 4), 0.2f, 0.06f, 5);
        float tuft = R(1.2f, 1.6f);
        LeafBlob(b.leaves, p2 + d * 1.1f + Vector3.up * 0.9f, tuft, Mathf.RoundToInt(h * 10f));
        LeafCushion(b.t, p2 + d * 1.1f + Vector3.up * 0.9f, tuft);
    }

    // a bracket fungus shelf stuck to the trunk; flat top at height h
    static void Fungus(MeshBuilder mb, float th, float h, float width, float depth)
    {
        Vector3 d = TreeDir(th);
        Vector3 s = new Vector3(-d.z, 0f, d.x);
        float r = TreeRadius(h);
        Vector3 c = TreeLocal(h) + d * (r + depth * 0.3f);
        float a = depth * 0.8f, bw = width * 0.5f, thick = 0.45f;
        const int n = 16;
        int seed = Mathf.RoundToInt(h * 7f);
        Vector3[] rim = new Vector3[n], mid = new Vector3[n], low = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float phi = i * Mathf.PI * 2f / n;
            float wob = 1f + 0.08f * Jit(seed, i);
            rim[i] = c + (d * (Mathf.Cos(phi) * a) + s * (Mathf.Sin(phi) * bw)) * wob + Vector3.down * 0.05f;
            mid[i] = Vector3.Lerp(c, rim[i], 0.55f) + Vector3.up * 0.06f;
            low[i] = rim[i] + Vector3.down * thick;
        }
        Vector3 top = c + Vector3.up * 0.08f;
        Vector3 bottom = c + Vector3.down * thick * 1.6f;
        for (int i = 0; i < n; i++)
        {
            int i1 = (i + 1) % n;
            mb.Tri(top, mid[i], mid[i1], 0, Vector3.up);
            mb.Tri(mid[i], rim[i], rim[i1], 2, Vector3.up);
            mb.Tri(mid[i], rim[i1], mid[i1], 2, Vector3.up);
            Vector3 o = rim[i] + rim[i1] - 2f * c;
            o.y = 0f;
            mb.Tri(rim[i], low[i], low[i1], 1, o);
            mb.Tri(rim[i], low[i1], rim[i1], 1, o);
            mb.Tri(low[i], bottom, low[i1], 1, Vector3.down);
        }
    }

    // decorative branches with leaves, away from the route
    static void BuildDecorBranches(List<TreeStep> steps, TreeBand[] bands)
    {
        int made = 0;
        for (int attempt = 0; attempt < 120 && made < 12; attempt++)
        {
            float h = R(18f, TreeH - 14f);
            float th = R(0f, Mathf.PI * 2f);
            if (Mathf.Abs(Mathf.DeltaAngle(th * Mathf.Rad2Deg, _hollowTh * Mathf.Rad2Deg)) < 60f && h > _hollowH - 20f && h < _hollowH + 12f) continue;

            Vector3 d = TreeDir(th);
            float len = R(8f, 12f);
            Vector3 p0 = TreeLocal(h) + d * (TreeRadius(h) - 1f);
            Vector3 p2 = TreeLocal(h + len * 0.45f) + d * (TreeRadius(h) + len);
            Vector3 p1 = (p0 + p2) * 0.5f + Vector3.down * 0.8f;
            float big = R(2.6f, 3.4f), small = R(1.6f, 2.2f);
            Vector3 bigC = p2 + Vector3.up * 1.2f;
            Vector3 smallC = BezierAt(p0, p1, p2, 0.7f) + Vector3.up * 1.6f + Vector3.Cross(Vector3.up, d) * 1.2f;

            // every part of the branch must stay clear of every route piece (and the room around it)
            List<Vector3> pts = new List<Vector3>();
            List<float> rad = new List<float>();
            for (int i = 0; i <= 10; i++)
            {
                float tt = i / 10f;
                pts.Add(BezierAt(p0, p1, p2, tt));
                rad.Add(Mathf.Lerp(1.1f, 0.3f, tt));
            }
            pts.Add(bigC); rad.Add(big);
            pts.Add(smallC); rad.Add(small);
            if (DecorHitsRoute(pts, rad, steps)) continue;

            int bi = 0;
            for (int i = 0; i < TreeBandFrom.Length; i++) if (h >= TreeBandFrom[i]) bi = i;
            TreeBand b = bands[bi];
            TreeTube(b.bark, Bezier(p0, p1, p2, 8), 1.1f, 0.3f, 7, 1.8f);
            int seed = 500 + made * 7;
            LeafBlob(b.leaves, bigC, big, seed);
            LeafBlob(b.leaves, smallC, small, seed + 1);
            LeafCushion(b.t, bigC, big);
            LeafCushion(b.t, smallC, small);
            made++;
        }
    }

    // the space a route piece takes: a horizontal segment a-b with radius pr, from height y0 to y1
    // (includes the cone/stem below it and head room above; 'loose' adds a safety margin)
    static void StepVolume(char kind, float th, float h, float rho, bool loose,
                           out Vector3 a, out Vector3 b, out float pr, out float y0, out float y1)
    {
        float r = TreeRadius(h);
        float m = loose ? 1f : 0f;
        switch (kind)
        {
            case 'B':
                a = TreeAt(th, h, r); b = TreeAt(th, h, r + 7.5f);
                pr = 1.2f + 0.4f * m; y0 = h - 1.5f - 0.5f * m; y1 = h + 2.5f + m;
                break;
            case 'F':
                a = b = TreeAt(th, h, r + 1.2f);
                pr = 2.0f + 0.4f * m; y0 = h - 1f - 0.5f * m; y1 = h + 2.5f + m;
                break;
            case 'M':
                a = b = TreeAt(th, h, rho);
                pr = 2.2f + 0.6f * m; y0 = h - 7.5f - m; y1 = h + (loose ? 11f : 2.5f);
                break;
            case 'U':
                a = b = TreeAt(th, h, rho);
                pr = 3.4f + 0.6f * m; y0 = h - 5.5f - m; y1 = h + TreeUpdraftHeight + 3f + 4f * m;
                break;
            default:
                a = b = TreeAt(th, h, rho);
                pr = TreeStepSize(kind) * (1f + 0.15f * m) + 1.2f * m; y0 = h - TreeStepClearance(kind) - 1.5f * m; y1 = h + 2.5f + m;
                break;
        }
    }

    static float SegDist2D(Vector3 a1, Vector3 b1, Vector3 a2, Vector3 b2)
    {
        // sampled distance between two short horizontal segments (good enough here)
        float best = float.MaxValue;
        for (int i = 0; i <= 6; i++)
        {
            Vector3 p = Vector3.Lerp(a1, b1, i / 6f);
            Vector2 q = new Vector2(p.x, p.z), qa = new Vector2(a2.x, a2.z), qb = new Vector2(b2.x, b2.z);
            Vector2 ab = qb - qa;
            float tt = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(q - qa, ab) / ab.sqrMagnitude) : 0f;
            best = Mathf.Min(best, Vector2.Distance(q, qa + ab * tt));
        }
        return best;
    }

    static bool DecorHitsRoute(List<Vector3> pts, List<float> rad, List<TreeStep> steps)
    {
        foreach (TreeStep s in steps)
        {
            StepVolume(s.kind, s.th, s.h, s.rho, true, out Vector3 a, out Vector3 b, out float pr, out float y0, out float y1);
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 p = pts[i];
                if (p.y + rad[i] < y0 || p.y - rad[i] > y1) continue;
                if (SegDist2D(p, p, a, b) < pr + rad[i]) return true;
            }
        }
        return false;
    }

    // leaf clumps on branches look solid, so make them solid: a round body and a flat top to stand on
    static void LeafCushion(Transform parent, Vector3 localCentre, float radius)
    {
        GameObject go = new GameObject("LeafCushion");
        go.transform.SetParent(_treeColliders, false);
        go.transform.position = _treeBase + localCentre;
        go.layer = GroundLayer;
        SphereCollider sph = go.AddComponent<SphereCollider>();
        sph.radius = radius * 0.7f;
        BoxCollider top = go.AddComponent<BoxCollider>();
        top.size = new Vector3(radius * 1.2f, 0.4f, radius * 1.2f);
        top.center = new Vector3(0f, radius * 0.72f - 0.2f, 0f);
    }

    // =====================================================================
    // The hollow: the goal of the climb
    // =====================================================================

    static void BuildHollow(TreeBand band)
    {
        float th = _hollowTh;
        float hh = _hollowH;
        Vector3 d = TreeDir(th);
        Vector3 side = new Vector3(-d.z, 0f, d.x);
        float r = TreeRadius(hh);
        Transform hollow = Child(band.t, "Hollow");

        // dark opening with a lumpy bark lip around it
        Vector3 surf = TreeWorld(th, hh, r - 0.25f);
        GameObject dark = Prim(PrimitiveType.Sphere, "Opening", hollow, surf, new Vector3(2.4f, 3.2f, 1.4f), Mat("Hollow_Dark", new Color(0.05f, 0.035f, 0.025f)), false);
        dark.transform.rotation = Quaternion.LookRotation(d);
        Material lip = Mat("Bark_Dark", new Color(0.31f, 0.21f, 0.13f));
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI * 2f / 12f;
            Vector3 p = surf + d * 0.35f + side * (Mathf.Cos(a) * 1.35f) + Vector3.up * (Mathf.Sin(a) * 1.75f);
            GameObject l = Prim(PrimitiveType.Sphere, "Lip", hollow, p, new Vector3(0.8f, 0.8f, 0.6f), lip, false);
            l.transform.rotation = Quaternion.LookRotation(d);
        }

        // warm light from inside
        Light glow = new GameObject("HollowGlow").AddComponent<Light>();
        glow.transform.SetParent(hollow, false);
        glow.transform.position = surf + d * 0.6f;
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.75f, 0.4f);
        glow.range = 6f;
        glow.intensity = 2.5f;
        glow.shadows = LightShadows.None;

        // a fungus porch to land on
        Fungus(band.fungi, th, hh - 1.5f, 4.2f, 3.0f);

        // golden acorn trophy
        Transform trophy = Child(hollow, "GoldenAcorn");
        trophy.position = TreeWorld(th, hh - 1.5f + 0.9f, r + 1.0f);
        Prim(PrimitiveType.Sphere, "Nut", trophy, trophy.position, new Vector3(0.55f, 0.7f, 0.55f), GlowMat("Golden_Acorn", new Color(1f, 0.78f, 0.25f), 1.2f), false);
        Prim(PrimitiveType.Sphere, "Cap", trophy, trophy.position + Vector3.up * 0.3f, new Vector3(0.62f, 0.3f, 0.62f), Mat("Golden_Acorn_Cap", new Color(0.75f, 0.5f, 0.15f)), false);
        Prim(PrimitiveType.Cylinder, "Stem", trophy, trophy.position + Vector3.up * 0.5f, new Vector3(0.08f, 0.1f, 0.08f), Mat("Golden_Acorn_Cap", new Color(0.75f, 0.5f, 0.15f)), false);

        // the goal trigger in front of the opening
        GameObject goal = new GameObject("SummitGoal_Hollow");
        goal.transform.SetParent(hollow, false);
        goal.transform.position = TreeWorld(th, hh - 0.3f, r + 1.8f);
        goal.transform.rotation = Quaternion.LookRotation(d);
        BoxCollider box = goal.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(4.5f, 5f, 4.5f);
        SummitGoal sg = goal.AddComponent<SummitGoal>();
        sg.trophy = trophy;
        sg.scoreBonus = 100;

        // the HUD goal height follows the hollow
        foreach (HeightTracker tracker in Object.FindObjectsByType<HeightTracker>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Undo.RecordObject(tracker, "Set summit height");
            tracker.summitHeight = Mathf.Round(_treeBase.y + hh - tracker.groundLevel);
            EditorUtility.SetDirty(tracker);
        }
    }

    // =====================================================================
    // Helpers
    // =====================================================================

    // an energy bar: goes into the inventory (1/2 to pick, F to eat), eating it lets you climb the trunk for 3 s
    static void EnergyBar(Transform parent, Vector3 pos, GameObject prefab, int n)
    {
        GameObject go = new GameObject("EnergyBar_" + n);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        SphereCollider col = go.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = 0.8f;

        Transform visual = new GameObject("Visual").transform;
        visual.SetParent(go.transform, false);
        if (prefab != null)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.position = Vector3.zero;
            Bounds bb = GetBounds(inst);
            float size = Mathf.Max(bb.size.x, Mathf.Max(bb.size.y, bb.size.z));
            float s = 0.8f / Mathf.Max(size, 0.0001f);
            inst.transform.localScale *= s;
            inst.transform.SetParent(visual, false);
            inst.transform.localPosition = -bb.center * s;
            foreach (Collider c in inst.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        else
        {
            Prim(PrimitiveType.Cube, "Bar", visual, pos, new Vector3(0.8f, 0.16f, 0.26f), Mat("EnergyBar", new Color(0.45f, 0.26f, 0.12f)), false);
        }
        visual.localRotation = Quaternion.Euler(0f, 0f, 20f);

        Light glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(go.transform, false);
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.75f, 0.35f);
        glow.range = 2.5f;
        glow.intensity = 1.5f;
        glow.shadows = LightShadows.None;

        ItemPickup pickup = go.AddComponent<ItemPickup>();
        pickup.visual = visual;
        pickup.spinSpeed = 90f;
        pickup.bobHeight = 0.12f;
        pickup.item = new Item { itemName = "Сникерс", type = ItemType.Consumable, effect = ItemEffect.Climb, value = 1f, duration = 5f };
    }

    // flat box colliders lying on top of a tube, segment by segment: a level walking surface
    // that is wider than the round branch (round colliders make the player slide off)
    static void TreeWalkway(List<Vector3> path, float r0, float r1, float width)
    {
        int n = path.Count;
        for (int i = 1; i < n - 1; i++)   // the first point is inside the trunk
        {
            float ta = i / (n - 1f), tb = (i + 1) / (n - 1f);
            Vector3 a = path[i] + Vector3.up * Mathf.Lerp(r0, r1, Mathf.Pow(ta, 0.8f));
            Vector3 b = path[i + 1] + Vector3.up * Mathf.Lerp(r0, r1, Mathf.Pow(tb, 0.8f));
            Vector3 along = b - a;
            float len = along.magnitude;
            if (len < 0.01f) continue;
            GameObject seg = new GameObject("Walk");
            seg.transform.SetParent(_treeColliders, false);
            Quaternion rot = Quaternion.LookRotation(along / len, Vector3.up);
            seg.transform.rotation = rot;
            seg.transform.position = _treeBase + (a + b) * 0.5f - rot * Vector3.up * 0.25f;
            BoxCollider box = seg.AddComponent<BoxCollider>();
            box.size = new Vector3(width, 0.5f, len + 0.2f);
            seg.layer = GroundLayer;
        }
    }

    // a tube in a tree mesh plus a chain of capsule colliders along it, so you can walk its whole length
    static void TreeTube(MeshBuilder mb, List<Vector3> path, float r0, float r1, int sides, float walkWidth = 0f)
    {
        Tube(mb, path, r0, r1, sides);
        int n = path.Count;
        if (walkWidth > 0f) TreeWalkway(path, r0, r1, walkWidth);
        for (int i = 0; i < n - 1; i++)
        {
            Vector3 a = path[i], b = path[i + 1];
            float len = Vector3.Distance(a, b);
            if (len < 0.01f) continue;
            float tMid = (i + 0.5f) / (n - 1f);
            float r = Mathf.Lerp(r0, r1, Mathf.Pow(tMid, 0.8f)) * 0.92f;
            GameObject seg = new GameObject("Seg");
            seg.transform.SetParent(_treeColliders, false);
            seg.transform.position = _treeBase + (a + b) * 0.5f;
            seg.transform.rotation = Quaternion.FromToRotation(Vector3.up, (b - a) / len);
            CapsuleCollider c = seg.AddComponent<CapsuleCollider>();
            c.direction = 1;
            c.radius = Mathf.Max(r, 0.1f);
            c.height = len + 2f * c.radius;
            seg.layer = GroundLayer;
        }
    }

    static GameObject TreeMeshObject(Transform parent, string name, Mesh mesh, Material[] mats, bool collider)
    {
        if (mesh == null || mesh.vertexCount == 0) return null;
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = _treeBase;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        if (collider)
        {
            go.layer = GroundLayer;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
        return go;
    }

    static Vector3 LeafPt(Vector3 n, Vector3 c, float radius, int seed)
    {
        n = n.normalized;
        float k = 1f + 0.16f * Jit(seed * 131 + Mathf.RoundToInt(n.x * 50f) + Mathf.RoundToInt(n.z * 50f) * 101, Mathf.RoundToInt(n.y * 50f));
        Vector3 p = n * radius * k;
        p.y *= 0.78f;
        return c + p;
    }

    // a lumpy low-poly leaf clump (subdivided icosahedron)
    static void LeafBlob(MeshBuilder mb, Vector3 c, float radius, int seed)
    {
        float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
        Vector3[] v =
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
        };
        int[] f =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };
        int face = 0;
        for (int i = 0; i < f.Length; i += 3)
        {
            Vector3 a = v[f[i]].normalized, b = v[f[i + 1]].normalized, cc = v[f[i + 2]].normalized;
            Vector3 ab = (a + b).normalized, bc = (b + cc).normalized, ca = (cc + a).normalized;
            Vector3[][] tris =
            {
                new[] { a, ab, ca }, new[] { b, bc, ab }, new[] { cc, ca, bc }, new[] { ab, bc, ca }
            };
            foreach (Vector3[] tr in tris)
            {
                Vector3 p0 = LeafPt(tr[0], c, radius, seed), p1 = LeafPt(tr[1], c, radius, seed), p2 = LeafPt(tr[2], c, radius, seed);
                int sub = Jit(seed, face++) > 0.35f ? 1 : 0;
                mb.Tri(p0, p1, p2, sub, (p0 + p1 + p2) / 3f - c);
            }
        }
    }
}
