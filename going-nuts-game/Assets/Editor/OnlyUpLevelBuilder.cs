using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class OnlyUpLevelBuilder
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string PrefabDir = "Assets/Prefabs";
    const string MeshAssetPath = "Assets/Prefabs/Meshes/OnlyUpBlocks.asset";
    const string RootName = "OnlyUp_Level";
    const int GroundLayer = 6;
    const float TileSize = 2f;

    static Dictionary<string, Material> _mat;
    static Dictionary<string, GameObject> _prefab;
    static Dictionary<string, Mesh> _meshCache;
    static Mesh _meshContainer;
    static Transform _root;
    static int _blockCounter;

    [MenuItem("Lab/Only Up - zbuduj pionowy poziom")]
    public static void BuildFromMenu()
    {
        if (!EditorUtility.DisplayDialog("Only Up", "Zbudowac pionowy poziom OnlyUp_Level (zastepuje Lab2_Level) i wygenerowac tekstury?", "Tak", "Anuluj")) return;
        Build();
    }

    public static void BuildFromCommandLine()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Build();
    }

    static void Build()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Coin.prefab") == null) Lab2LevelBuilder.BuildPrefabsOnlyFromMenu();

        _mat = OnlyUpTextures.CreateAll();
        TextureExistingMaterials();
        LoadPrefabs();
        _prefab["Checkpoint"] = SavePrefab(BuildCheckpointPrefab(), "Checkpoint");
        _prefab["SummitGoal"] = SavePrefab(BuildSummitPrefab(), "SummitGoal");

        GameObject oldLab2 = GameObject.Find("Lab2_Level");
        if (oldLab2 != null) Object.DestroyImmediate(oldLab2);
        GameObject oldRoot = GameObject.Find(RootName);
        if (oldRoot != null) Object.DestroyImmediate(oldRoot);

        BeginMeshes();
        _root = new GameObject(RootName).transform;
        float summitY = BuildCourse();
        BuildDecor();
        EndMeshes();

        SetupPlayer(summitY);
        RetextureStartArea();
        SetupAtmosphere();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log("OnlyUp: poziom zbudowany, wysokosc szczytu = " + summitY.ToString("0.0") + " m, blokow: " + _blockCounter);
    }

    static void LoadPrefabs()
    {
        _prefab = new Dictionary<string, GameObject>();
        foreach (string name in new[]
        {
            "Coin", "Crate", "Door", "Enemy", "Lever_Prefab", "MovingPlatform", "PressurePlate", "PushableBlock", "Spikes", "SpikeTrap",
            "PowerUp_MaxHealth", "PowerUp_Damage", "PowerUp_Speed", "PowerUp_Jump",
            "Item_HealthPotion", "Item_SpeedPotion", "Item_Sword", "Item_JumpBoots", "Item_SpeedBoots"
        })
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + name + ".prefab");
            if (prefab == null) Debug.LogError("OnlyUp: brak prefaba " + name);
            _prefab[name] = prefab;
        }
    }

    static void TextureExistingMaterials()
    {
        Retexture("Assets/Materials/Lab2/Crate.mat", "CrateWood", new Color(1f, 0.9f, 0.8f));
        Retexture("Assets/Materials/Lab2/Wall.mat", "StoneBricks", Color.white);
        Retexture("Assets/Materials/Lab2/Door.mat", "WoodPlanks", new Color(0.8f, 0.65f, 0.5f));
        Retexture("Assets/Materials/Lab2/Platform.mat", "MetalPlate", new Color(0.55f, 0.75f, 1f));
        Retexture("Assets/Materials/Lab2/PushBlock.mat", "MetalPlate", new Color(0.85f, 0.85f, 0.9f));
        Retexture("Assets/Materials/Lab2/TrapBase.mat", "Hazard", Color.white);
        Retexture("Assets/Materials/Lab2/PlateFrame.mat", "Hazard", Color.white);
        Retexture("Assets/Materials/Lab2/LeverBase.mat", "MetalPlate", new Color(0.6f, 0.6f, 0.65f));
    }

    static void Retexture(string materialPath, string textureMaterial, Color tint)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null || !_mat.ContainsKey(textureMaterial)) return;
        OnlyUpTextures.ApplyTexture(material, _mat[textureMaterial].GetTexture("_BaseMap") as Texture2D, tint);
    }

    static GameObject SavePrefab(GameObject temp, string name)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, PrefabDir + "/" + name + ".prefab");
        Object.DestroyImmediate(temp);
        return prefab;
    }

    static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }

    static GameObject BuildCheckpointPrefab()
    {
        GameObject root = new GameObject("Checkpoint");
        BoxCollider trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(3f, 3f, 3f);
        trigger.center = new Vector3(0f, 1.5f, 0f);

        Part(PrimitiveType.Cylinder, "Base", root.transform, new Vector3(0f, 0.05f, 0f), new Vector3(1.6f, 0.05f, 1.6f), _mat["Checker"]);
        Part(PrimitiveType.Cylinder, "Pole", root.transform, new Vector3(0f, 1.5f, 0f), new Vector3(0.08f, 1.5f, 0.08f), _mat["MetalPlate"]);
        GameObject flag = Part(PrimitiveType.Cube, "Flag", root.transform, new Vector3(0.45f, 0.6f, 0f), new Vector3(0.8f, 0.5f, 0.04f), _mat["Flag"]);

        Checkpoint checkpoint = root.AddComponent<Checkpoint>();
        checkpoint.flag = flag.transform;
        checkpoint.flagRenderer = flag.GetComponent<Renderer>();
        return root;
    }

    static GameObject BuildSummitPrefab()
    {
        GameObject root = new GameObject("SummitGoal");
        BoxCollider trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(4f, 3f, 4f);
        trigger.center = new Vector3(0f, 1.5f, 0f);

        Part(PrimitiveType.Cylinder, "Pedestal", root.transform, new Vector3(0f, 0.4f, 0f), new Vector3(1.6f, 0.4f, 1.6f), _mat["StoneBricks"]);
        GameObject trophy = new GameObject("Trophy");
        trophy.transform.SetParent(root.transform, false);
        trophy.transform.localPosition = new Vector3(0f, 0.8f, 0f);
        Part(PrimitiveType.Cylinder, "Stem", trophy.transform, new Vector3(0f, 0.35f, 0f), new Vector3(0.2f, 0.35f, 0.2f), _mat["Gold"]);
        Part(PrimitiveType.Sphere, "Cup", trophy.transform, new Vector3(0f, 1.0f, 0f), new Vector3(0.9f, 0.7f, 0.9f), _mat["Gold"]);
        Part(PrimitiveType.Cube, "Star", trophy.transform, new Vector3(0f, 1.6f, 0f), new Vector3(0.35f, 0.35f, 0.35f), _mat["Gold"]).transform.localEulerAngles = new Vector3(45f, 0f, 45f);

        GameObject cameraGo = new GameObject("SummitCamera");
        cameraGo.transform.SetParent(root.transform, false);
        cameraGo.transform.localPosition = new Vector3(7f, 5f, -9f);
        cameraGo.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, 1.5f, 0f) - cameraGo.transform.localPosition);
        CinemachineCamera summitCamera = cameraGo.AddComponent<CinemachineCamera>();
        summitCamera.Priority = 0;
        summitCamera.Lens.FieldOfView = 55f;
        summitCamera.Target.TrackingTarget = trophy.transform;
        cameraGo.AddComponent<CinemachineHardLookAt>();

        SummitGoal goal = root.AddComponent<SummitGoal>();
        goal.trophy = trophy.transform;
        goal.summitCamera = summitCamera;
        return root;
    }

    static void BeginMeshes()
    {
        _meshCache = new Dictionary<string, Mesh>();
        _blockCounter = 0;
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Meshes")) AssetDatabase.CreateFolder("Assets/Prefabs", "Meshes");
        if (AssetDatabase.LoadAssetAtPath<Object>(MeshAssetPath) != null) AssetDatabase.DeleteAsset(MeshAssetPath);
        _meshContainer = new Mesh { name = "OnlyUpBlocks" };
        AssetDatabase.CreateAsset(_meshContainer, MeshAssetPath);
    }

    static void EndMeshes()
    {
        EditorUtility.SetDirty(_meshContainer);
        AssetDatabase.SaveAssets();
    }

    static Mesh BoxMesh(Vector3 size)
    {
        string key = size.x.ToString("0.00") + "x" + size.y.ToString("0.00") + "x" + size.z.ToString("0.00");
        if (_meshCache.TryGetValue(key, out Mesh cached)) return cached;

        Vector3 h = size * 0.5f;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();

        (Vector3 n, Vector3 up)[] faces =
        {
            (Vector3.right, Vector3.up), (Vector3.left, Vector3.up),
            (Vector3.forward, Vector3.up), (Vector3.back, Vector3.up),
            (Vector3.up, Vector3.forward), (Vector3.down, Vector3.forward)
        };

        foreach ((Vector3 n, Vector3 v) in faces)
        {
            Vector3 u = Vector3.Cross(n, v);
            Vector3 center = Vector3.Scale(n, h);
            float hu = Mathf.Abs(Vector3.Dot(h, u));
            float hv = Mathf.Abs(Vector3.Dot(h, v));
            int start = vertices.Count;
            Vector2[] corners = { new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f) };
            foreach (Vector2 corner in corners)
            {
                Vector3 p = center + u * (corner.x * hu) + v * (corner.y * hv);
                vertices.Add(p);
                normals.Add(n);
                uvs.Add(new Vector2(Vector3.Dot(p, u) / TileSize, Vector3.Dot(p, v) / TileSize));
            }
            triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }

        Mesh mesh = new Mesh { name = "Block_" + key };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        AssetDatabase.AddObjectToAsset(mesh, _meshContainer);
        _meshCache[key] = mesh;
        return mesh;
    }

    static GameObject Block(string name, Transform parent, Vector3 center, Vector3 size, Quaternion rotation, string material, bool collider = true)
    {
        GameObject go = new GameObject(name);
        go.layer = GroundLayer;
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(center, rotation);
        go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size);
        go.AddComponent<MeshRenderer>().sharedMaterial = _mat[material];
        if (collider) go.AddComponent<BoxCollider>().size = size;
        go.isStatic = true;
        _blockCounter++;
        return go;
    }

    static GameObject Place(string prefab, Transform parent, Vector3 position, Quaternion rotation, string name = null)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(_prefab[prefab], parent);
        go.transform.SetPositionAndRotation(position, rotation);
        if (name != null) go.name = name;
        return go;
    }

    static void Record(Object target)
    {
        PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        EditorUtility.SetDirty(target);
    }

    class Piece
    {
        public Vector3 top;
        public Vector3 dir;
        public Vector3 right;
        public Quaternion rotation;
        public float length;
        public float width;

        public Vector3 At(float along, float lateral, float up = 0f)
        {
            return top + dir * along + right * lateral + Vector3.up * up;
        }
    }

    class Turtle
    {
        public Vector3 position;
        public float heading;
        public float prevHalfLength;
        public Transform zone;
        public string material;

        public Quaternion Rotation => Quaternion.Euler(0f, heading, 0f);
        public Vector3 Dir => Rotation * Vector3.forward;
        public Vector3 Right => Rotation * Vector3.right;

        public Piece Step(string name, float length, float width, float thickness, float gap, float rise, float turn, string materialOverride = null)
        {
            heading += turn;
            position += Dir * (prevHalfLength + gap + length * 0.5f);
            position.y += rise;
            prevHalfLength = length * 0.5f;

            Vector3 center = position - Vector3.up * (thickness * 0.5f);
            Block(name, zone, center, new Vector3(width, thickness, length), Rotation, materialOverride ?? material);
            return Current(length, width);
        }

        public Piece Current(float length, float width)
        {
            return new Piece { top = position, dir = Dir, right = Right, rotation = Rotation, length = length, width = width };
        }

        public void JumpTo(Vector3 top, float halfLength)
        {
            position = top;
            prevHalfLength = halfLength;
        }

        public void SnapHeading()
        {
            heading = Mathf.Round(heading / 90f) * 90f;
        }
    }

    static Transform Zone(string name)
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(_root, false);
        return t;
    }

    static void Coin(Piece piece, Transform parent, float along = 0f, float lateral = 0f)
    {
        Place("Coin", parent, piece.At(along, lateral, 1f), Quaternion.identity);
    }

    static void CheckpointAt(Piece piece, Transform parent, string zoneName, float along = 0f, float lateral = 0f)
    {
        GameObject cp = Place("Checkpoint", parent, piece.At(along, lateral), piece.rotation, "Checkpoint_" + zoneName.Replace(" ", ""));
        Checkpoint checkpoint = cp.GetComponent<Checkpoint>();
        checkpoint.zoneName = zoneName;
        Record(checkpoint);
    }

    static Enemy EnemyAt(Piece piece, Transform parent, float along, float lateral, Vector3 patrol, string name)
    {
        GameObject go = Place("Enemy", parent, piece.At(along, lateral, 1f), piece.rotation, name);
        EnemyPatrol enemyPatrol = go.GetComponent<EnemyPatrol>();
        enemyPatrol.patrolOffset = patrol;
        Record(enemyPatrol);
        return go.GetComponent<Enemy>();
    }

    static MovingPlatform Platform(Transform parent, Vector3 top, Quaternion rotation, Vector3 offset, float speed, float wait, bool stopped, string name)
    {
        GameObject go = Place("MovingPlatform", parent, top - Vector3.up * 0.25f, rotation, name);
        MovingPlatform platform = go.GetComponent<MovingPlatform>();
        platform.moveOffset = offset;
        platform.speed = speed;
        platform.waitTime = wait;
        platform.stopped = stopped;
        Record(platform);
        return platform;
    }

    static float BuildCourse()
    {
        Turtle t = new Turtle { position = new Vector3(6f, 0f, -6f), heading = 180f, prevHalfLength = 1.5f };

        t.zone = Zone("Zone0_Start");
        Piece start = t.Current(3f, 3f);
        CheckpointAt(start, t.zone, "Start");

        t.zone = Zone("Zone1_DrewnianySklad");
        t.material = "WoodPlanks";
        for (int i = 0; i < 6; i++)
        {
            Piece p = t.Step("Wood_Step_" + i, 3f, 3f, 0.6f, 1.4f, 1.2f, -14f);
            Coin(p, t.zone);
        }

        Piece crates = t.Step("Wood_CrateWall", 5f, 3.2f, 0.6f, 1.6f, 1.2f, -10f);
        Destructible c1 = Place("Crate", t.zone, crates.At(0f, -1.1f, 0.5f), crates.rotation).GetComponent<Destructible>();
        Place("Crate", t.zone, crates.At(0f, 0f, 0.5f), crates.rotation);
        Destructible c3 = Place("Crate", t.zone, crates.At(0f, 1.1f, 0.5f), crates.rotation).GetComponent<Destructible>();
        Destructible c4 = Place("Crate", t.zone, crates.At(0f, 0f, 1.5f), crates.rotation).GetComponent<Destructible>();
        c1.dropPrefab = _prefab["Coin"];
        c3.dropPrefab = _prefab["Item_HealthPotion"];
        c4.dropPrefab = _prefab["Coin"];
        Record(c1);
        Record(c3);
        Record(c4);
        Place("Item_Sword", t.zone, crates.At(1.8f, 0f, 0.8f), Quaternion.identity);

        for (int i = 0; i < 3; i++)
        {
            Piece beam = t.Step("Wood_Beam_" + i, 4f, 1.4f, 0.4f, 2f, 1f, -16f);
            Coin(beam, t.zone);
        }

        Piece enemyLedge = t.Step("Wood_EnemyLedge", 8f, 5f, 0.8f, 2f, 1.2f, -10f);
        EnemyAt(enemyLedge, t.zone, -1f, -1.8f, enemyLedge.right * 3.6f, "Enemy_Wood");
        Place("PowerUp_Damage", t.zone, enemyLedge.At(3f, 0f, 0.9f), Quaternion.identity);
        Coin(enemyLedge, t.zone, -3f, 1.5f);

        for (int i = 0; i < 3; i++)
        {
            Piece p = t.Step("Wood_UpStep_" + i, 3f, 3f, 0.6f, 2.2f, 1.4f, -15f);
            Coin(p, t.zone);
        }

        Piece trapBeam = t.Step("Wood_TrapBeam", 8f, 2f, 0.5f, 2f, 1.2f, -10f);
        Place("SpikeTrap", t.zone, trapBeam.At(-2f, 0f), trapBeam.rotation);
        SpikeTrap lateTrap = Place("SpikeTrap", t.zone, trapBeam.At(2f, 0f), trapBeam.rotation).GetComponent<SpikeTrap>();
        lateTrap.startDelay = 1.2f;
        Record(lateTrap);

        Piece cp1 = t.Step("Checkpoint_Ruiny_Pad", 4f, 4f, 0.8f, 2f, 1.2f, -12f, "Checker");
        CheckpointAt(cp1, t.zone, "Kamienne Ruiny");
        Place("PowerUp_Jump", t.zone, cp1.At(0f, 1.3f, 0.9f), Quaternion.identity);

        t.zone = Zone("Zone2_KamienneRuiny");
        t.material = "StoneBricks";
        Piece leverLedge = t.Step("Stone_LeverLedge", 6f, 6f, 1f, 2f, 1.2f, -12f);
        GameObject leverGo = Place("Lever_Prefab", t.zone, leverLedge.At(0.5f, -2f), leverLedge.rotation * Quaternion.Euler(0f, 90f, 0f));
        Vector3 elevatorTop = leverLedge.At(3f + 0.3f + 1.5f, 0f);
        MovingPlatform elevator = Platform(t.zone, elevatorTop, leverLedge.rotation, Vector3.up * 10f, 2f, 1.5f, true, "Elevator_Lever");
        Lever lever = leverGo.GetComponent<Lever>();
        lever.targets = new Switchable[] { elevator };
        Record(lever);
        if (lever.leverCamera != null)
        {
            Transform leverCam = lever.leverCamera.transform;
            leverCam.position = elevatorTop - leverLedge.dir * 7f + leverLedge.right * 7f + Vector3.up * 7f;
            leverCam.LookAt(elevatorTop + Vector3.up * 5f);
            Record(leverCam);
        }
        t.JumpTo(elevatorTop, 1.5f);
        t.Step("Stone_ElevatorTop", 6f, 6f, 1f, 0.3f, 10f, 0f);

        for (int i = 0; i < 3; i++)
        {
            Piece column = t.Step("Stone_Column_" + i, 2.5f, 2.5f, 6f, 2f, 1.5f, -18f);
            Coin(column, t.zone);
        }

        t.SnapHeading();
        Piece gate = t.Step("Stone_GateLedge", 14f, 6f, 1f, 2.2f, 1.2f, 0f);
        Place("PushableBlock", t.zone, gate.At(-3f, 1.5f, 0.5f), gate.rotation);
        PressurePlate plate = Place("PressurePlate", t.zone, gate.At(0f, 1.5f), gate.rotation).GetComponent<PressurePlate>();
        Door door = Place("Door", t.zone, gate.At(3f, 0f), gate.rotation).GetComponent<Door>();
        plate.targets = new Switchable[] { door };
        Record(plate);
        if (door.doorCamera != null)
        {
            Transform doorCam = door.doorCamera.transform;
            doorCam.position = gate.At(-4f, -4f, 4.5f);
            doorCam.LookAt(gate.At(3f, 0f, 1.5f));
            Record(doorCam);
        }
        Block("Gate_WallL", t.zone, gate.At(3f, -2.5f, 2.25f), new Vector3(3f, 4.5f, 0.5f), gate.rotation, "MossyStone");
        Block("Gate_WallR", t.zone, gate.At(3f, 2.5f, 2.25f), new Vector3(3f, 4.5f, 0.5f), gate.rotation, "MossyStone");
        Block("Gate_Lintel", t.zone, gate.At(3f, 0f, 4.9f), new Vector3(8f, 0.8f, 0.7f), gate.rotation, "MossyStone");
        Place("Item_HealthPotion", t.zone, gate.At(5.5f, -1.5f, 0.8f), Quaternion.identity);
        Coin(gate, t.zone, -5f, -1.5f);
        Coin(gate, t.zone, 5.5f, 1.5f);

        Piece s1 = t.Step("Stone_Step_A", 3f, 3f, 0.8f, 2.5f, 1.5f, -15f);
        Coin(s1, t.zone);
        Piece stoneEnemy = t.Step("Stone_EnemyLedge", 7f, 4f, 0.8f, 2f, 1.2f, -12f);
        EnemyAt(stoneEnemy, t.zone, -2.5f, 0f, stoneEnemy.dir * 5f, "Enemy_Stone");
        Piece s2 = t.Step("Stone_Step_B", 3f, 3f, 0.8f, 2.5f, 1.5f, -15f);
        Coin(s2, t.zone);

        Piece cp2 = t.Step("Checkpoint_Rusztowanie_Pad", 4f, 4f, 0.8f, 2f, 1.2f, -12f, "Checker");
        CheckpointAt(cp2, t.zone, "Stalowe Rusztowanie");
        Place("PowerUp_MaxHealth", t.zone, cp2.At(0f, 1.3f, 0.9f), Quaternion.identity);

        t.zone = Zone("Zone3_StaloweRusztowanie");
        t.material = "MetalPlate";
        Piece ferryStart = t.Step("Metal_FerryDock", 5f, 4f, 0.6f, 2f, 1.2f, -10f);
        const float ferryDistance = 12f;
        Vector3 ferryTop = ferryStart.At(2.5f + 0.3f + 1.5f, 0f);
        Platform(t.zone, ferryTop, ferryStart.rotation, ferryStart.dir * ferryDistance, 2.5f, 1.2f, false, "Ferry_Metal");
        Vector3 ferryMid = ferryTop + ferryStart.dir * (ferryDistance * 0.5f);
        CameraZoneAt(t.zone, "Ferry", ferryMid, ferryStart.rotation, new Vector3(8f, 8f, ferryDistance + 6f), ferryMid + ferryStart.right * 14f + Vector3.up * 6f);
        Coin(ferryStart, t.zone);
        t.JumpTo(ferryTop + ferryStart.dir * ferryDistance, 1.5f);
        t.Step("Metal_FerryLanding", 5f, 4f, 0.6f, 0.3f, 0f, 0f);

        for (int i = 0; i < 3; i++)
        {
            Piece spikeBeam = t.Step("Metal_SpikeBeam_" + i, 6f, 2f, 0.5f, 2f, 1.2f, -14f);
            Place("Spikes", t.zone, spikeBeam.At(0f, 0f), spikeBeam.rotation);
            Block("Hazard_Edge_" + i, t.zone, spikeBeam.At(-2.9f, 0f, 0.05f), new Vector3(2f, 0.1f, 0.2f), spikeBeam.rotation, "Hazard", false);
        }

        Piece liftDock = t.Step("Metal_LiftDock", 4f, 4f, 0.6f, 2f, 1.2f, -10f);
        Vector3 liftTop = liftDock.At(2f + 0.3f + 1.5f, 0f);
        Platform(t.zone, liftTop, liftDock.rotation, Vector3.up * 8f, 2f, 1.2f, false, "Lift_Metal");
        t.JumpTo(liftTop, 1.5f);
        t.Step("Metal_LiftTop", 5f, 4f, 0.6f, 0.3f, 8f, 0f);

        for (int i = 0; i < 4; i++)
        {
            Piece small = t.Step("Metal_Small_" + i, 2f, 2f, 0.5f, 2.5f, 1.3f, -20f);
            if (i == 1) Place("Item_SpeedPotion", t.zone, small.At(0f, 0f, 0.8f), Quaternion.identity);
            else Coin(small, t.zone);
        }

        Piece cp3 = t.Step("Checkpoint_Lod_Pad", 4f, 4f, 0.8f, 2f, 1.2f, -12f, "Checker");
        CheckpointAt(cp3, t.zone, "Lodowe Kladki");
        Place("PowerUp_Speed", t.zone, cp3.At(0f, 1.3f, 0.9f), Quaternion.identity);

        t.zone = Zone("Zone4_LodoweKladki");
        t.material = "Ice";
        for (int i = 0; i < 4; i++)
        {
            Piece iceBeam = t.Step("Ice_Beam_" + i, 7f, 1.2f, 0.4f, 2.5f, 0.8f, -22f);
            if (i == 1) Place("SpikeTrap", t.zone, iceBeam.At(0f, 0f), iceBeam.rotation);
            else Coin(iceBeam, t.zone, 1.5f);
        }

        Piece iceLedge = t.Step("Ice_EnemyLedge", 7f, 5f, 0.8f, 2f, 1.2f, -12f);
        EnemyAt(iceLedge, t.zone, 0f, -1.8f, iceLedge.right * 3.6f, "Enemy_Ice");
        Place("Item_JumpBoots", t.zone, iceLedge.At(2.5f, 1.5f, 0.8f), Quaternion.identity);

        Vector3 diagonalTop = iceLedge.At(3.5f + 0.3f + 1.5f, 0f);
        Vector3 diagonalOffset = iceLedge.dir * 8f + Vector3.up * 4f;
        Platform(t.zone, diagonalTop, iceLedge.rotation, diagonalOffset, 2f, 1.2f, false, "Ferry_Ice_Diagonal");
        t.JumpTo(diagonalTop + diagonalOffset, 1.5f);
        t.Step("Ice_DiagonalLanding", 4f, 4f, 0.6f, 0.3f, 0f, 0f);

        for (int i = 0; i < 4; i++)
        {
            Piece ice = t.Step("Ice_Step_" + i, 2.5f, 2.5f, 0.5f, 3f, 1.6f, -18f);
            Coin(ice, t.zone);
        }

        Piece cp4 = t.Step("Checkpoint_Chmury_Pad", 4f, 4f, 0.8f, 2f, 1.2f, -12f, "Checker");
        CheckpointAt(cp4, t.zone, "Chmury");
        Place("Item_HealthPotion", t.zone, cp4.At(0f, 1.3f, 0.8f), Quaternion.identity);

        t.zone = Zone("Zone5_Chmury");
        t.material = "Cloud";
        for (int i = 0; i < 6; i++)
        {
            Piece cloud = t.Step("Cloud_" + i, 4f, 4f, 1.2f, 3f, 1.8f, -25f);
            Block("Cloud_Puff_" + i, t.zone, cloud.At(0.6f, -1.2f, 0.1f), new Vector3(2.2f, 0.8f, 2.2f), cloud.rotation * Quaternion.Euler(0f, 30f, 0f), "Cloud");
            if (i == 2) EnemyAt(cloud, t.zone, -1.2f, 0f, cloud.dir * 2.4f, "Enemy_Cloud");
            else Coin(cloud, t.zone, 0f, 0.8f);
        }

        Piece finalDock = t.Step("Cloud_FinalDock", 5f, 5f, 1.2f, 2f, 1.2f, -10f);
        Vector3 finalLift = finalDock.At(2.5f + 0.3f + 1.5f, 0f);
        Platform(t.zone, finalLift, finalDock.rotation, Vector3.up * 10f, 2f, 1f, false, "Lift_Summit");
        t.JumpTo(finalLift, 1.5f);

        t.zone = Zone("Zone6_Szczyt");
        Piece summit = t.Step("Summit_Platform", 8f, 8f, 1.5f, 0.3f, 10f, 0f, "Gold");
        Place("SummitGoal", t.zone, summit.At(0f, 0f), summit.rotation);
        Block("Summit_Rim", t.zone, summit.At(0f, 0f, -0.6f), new Vector3(9f, 0.6f, 9f), summit.rotation, "StoneBricks");
        Coin(summit, t.zone, -2.5f, -2.5f);
        Coin(summit, t.zone, -2.5f, 2.5f);
        Coin(summit, t.zone, 2.5f, -2.5f);
        Coin(summit, t.zone, 2.5f, 2.5f);

        return summit.top.y;
    }

    static void CameraZoneAt(Transform parent, string name, Vector3 center, Quaternion rotation, Vector3 size, Vector3 cameraPosition)
    {
        GameObject zone = new GameObject("CameraZone_" + name);
        zone.transform.SetParent(parent, false);
        zone.transform.SetPositionAndRotation(center + Vector3.up * 2f, rotation);
        BoxCollider box = zone.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = size;

        GameObject cameraGo = new GameObject("ZoneCamera_" + name);
        cameraGo.transform.SetParent(parent, false);
        cameraGo.transform.position = cameraPosition;
        cameraGo.transform.LookAt(center);
        CinemachineCamera camera = cameraGo.AddComponent<CinemachineCamera>();
        camera.Priority = 0;
        camera.Lens.FieldOfView = 55f;
        GameObject player = GameObject.Find("Player");
        if (player != null) camera.Target.TrackingTarget = player.transform;
        cameraGo.AddComponent<CinemachineHardLookAt>();

        zone.AddComponent<CameraZone>().zoneCamera = camera;
    }

    static void BuildDecor()
    {
        Transform decor = Zone("Decor");
        System.Random random = new System.Random(1234);
        float R(float min, float max) => min + (float)random.NextDouble() * (max - min);

        for (int i = 0; i < 18; i++)
        {
            float angle = R(0f, 360f) * Mathf.Deg2Rad;
            float distance = R(45f, 75f);
            Vector3 center = new Vector3(20f + Mathf.Cos(angle) * distance, R(5f, 95f), -10f + Mathf.Sin(angle) * distance);
            Vector3 size = new Vector3(R(4f, 10f), R(3f, 8f), R(4f, 10f));
            string material = center.y > 80f ? "Cloud" : center.y > 60f ? "Ice" : "Rock";
            Block("FloatingIsland_" + i, decor, center, size, Quaternion.Euler(0f, R(0f, 90f), 0f), material, false);
            if (material == "Rock") Block("FloatingIsland_Grass_" + i, decor, center + Vector3.up * (size.y * 0.5f + 0.15f), new Vector3(size.x * 0.95f, 0.3f, size.z * 0.95f), Quaternion.Euler(0f, 0f, 0f), "Grass", false);
        }

        for (int i = 0; i < 6; i++)
        {
            float angle = i * 60f * Mathf.Deg2Rad;
            Vector3 basePos = new Vector3(20f + Mathf.Cos(angle) * 38f, 0f, -10f + Mathf.Sin(angle) * 38f);
            float height = R(20f, 45f);
            Block("RuinPillar_" + i, decor, basePos + Vector3.up * (height * 0.5f), new Vector3(2.5f, height, 2.5f), Quaternion.Euler(0f, R(0f, 90f), 0f), "MossyStone", false);
        }
    }

    static void SetupPlayer(float summitY)
    {
        GameObject player = GameObject.Find("Player");
        if (player == null) return;

        PlayerController controller = player.GetComponent<PlayerController>();
        controller.airControl = 0.65f;
        controller.coyoteTime = 0.2f;
        controller.jumpBufferTime = 0.2f;
        controller.jumpForce = 6.5f;
        controller.fallGravityMultiplier = 1.8f;
        controller.enableGlide = true;
        controller.glideFallSpeed = 3f;
        EditorUtility.SetDirty(controller);

        PlayerHealth health = player.GetComponent<PlayerHealth>();
        if (health != null)
        {
            health.fallDeathY = -15f;
            EditorUtility.SetDirty(health);
        }

        HeightTracker tracker = player.GetComponent<HeightTracker>();
        if (tracker == null) tracker = player.AddComponent<HeightTracker>();
        tracker.groundLevel = 0f;
        tracker.summitHeight = Mathf.Round(summitY);
        tracker.safeFallHeight = 9f;
        tracker.metersPerDamage = 6f;
        tracker.bigFallHeight = 20f;
        EditorUtility.SetDirty(tracker);

        GameObject followCamera = GameObject.Find("PlayerFollowCamera");
        if (followCamera != null && followCamera.TryGetComponent(out CinemachineThirdPersonFollow thirdPerson))
        {
            thirdPerson.CameraDistance = 5f;
            thirdPerson.VerticalArmLength = 0.4f;
            EditorUtility.SetDirty(thirdPerson);
        }
    }

    static void RetextureStartArea()
    {
        SetMaterial("Ground", "Grass_Ground");
        foreach (string name in new[] { "Step", "HighPlatform", "TunnelRoof", "TunnelWallL", "TunnelWallR", "DashGapA", "DashGapB", "Ramp" })
        {
            SetMaterial(name, "MossyStone");
        }
    }

    static void SetMaterial(string objectName, string material)
    {
        GameObject go = GameObject.Find(objectName);
        if (go == null || go.transform.parent != null) return;
        if (!go.TryGetComponent(out MeshRenderer renderer)) return;
        renderer.sharedMaterial = _mat[material];
        EditorUtility.SetDirty(renderer);
    }

    static void SetupAtmosphere()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.72f, 0.82f, 0.92f);
        RenderSettings.fogDensity = 0.006f;

        string skyPath = OnlyUpTextures.MaterialDir + "/Sky_OnlyUp.mat";
        Material sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        Shader skyShader = Shader.Find("Skybox/Procedural");
        if (sky == null && skyShader != null)
        {
            sky = new Material(skyShader);
            AssetDatabase.CreateAsset(sky, skyPath);
        }
        if (sky != null)
        {
            sky.SetColor("_SkyTint", new Color(0.45f, 0.6f, 0.85f));
            sky.SetColor("_GroundColor", new Color(0.62f, 0.74f, 0.88f));
            sky.SetFloat("_AtmosphereThickness", 0.9f);
            sky.SetFloat("_Exposure", 1.2f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
        }
    }
}
