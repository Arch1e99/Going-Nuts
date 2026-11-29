using System.Collections.Generic;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public static class Lab2LevelBuilder
{
    const string PrefabDir = "Assets/Prefabs";
    const string MeshDir = "Assets/Prefabs/Meshes";
    const string MaterialDir = "Assets/Materials/Lab2";
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string LevelRootName = "Lab2_Level";
    const int GroundLayer = 6;

    static readonly string[] RequiredTags = { "Enemy", "Destructible", "Pushable" };

    static Dictionary<string, Material> _materials;
    static Mesh _spikeMesh;

    [MenuItem("Lab/Zbuduj prefaby, poziom, animacje i kamery")]
    public static void BuildFromMenu()
    {
        if (!EditorUtility.DisplayDialog("Lab2", "Utworzyc/odswiezyc prefaby, animacje, kamery oraz obiekty Lab2_Level na scenie?", "Tak", "Anuluj")) return;
        Build();
    }

    [MenuItem("Lab/Tylko prefaby i animacje")]
    public static void BuildPrefabsOnlyFromMenu()
    {
        EnsureTags();
        EnsureFolders();
        CreateMaterials();
        Lab3AnimationBuilder.CreateAll();
        CreatePrefabs();
        AssetDatabase.SaveAssets();
    }

    public static void BuildFromCommandLine()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Build();
    }

    static void Build()
    {
        EnsureTags();
        EnsureFolders();
        CreateMaterials();
        Lab3AnimationBuilder.CreateAll();
        Dictionary<string, GameObject> prefabs = CreatePrefabs();

        SetupPlayer();
        SetupPlayerAnimation();
        SetupCameras();
        BuildLevel(prefabs);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log("Lab2: prefaby i poziom zbudowane.");
    }

    static void EnsureTags()
    {
        SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty tags = tagManager.FindProperty("tags");

        foreach (string tag in RequiredTags)
        {
            bool exists = false;
            for (int i = 0; i < tags.arraySize; i++)
            {
                if (tags.GetArrayElementAtIndex(i).stringValue == tag) exists = true;
            }
            if (exists) continue;
            tags.InsertArrayElementAtIndex(tags.arraySize);
            tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
        }

        tagManager.ApplyModifiedPropertiesWithoutUndo();
    }

    static void EnsureFolders()
    {
        EnsureFolder("Assets", "Prefabs");
        EnsureFolder(PrefabDir, "Meshes");
        EnsureFolder("Assets", "Materials");
        EnsureFolder("Assets/Materials", "Lab2");
    }

    static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
    }

    static void CreateMaterials()
    {
        _materials = new Dictionary<string, Material>
        {
            { "Coin", CreateMaterial("Coin", new Color(1f, 0.8f, 0.1f), true) },
            { "Enemy", CreateMaterial("Enemy", new Color(0.8f, 0.15f, 0.15f), false) },
            { "EnemyEye", CreateMaterial("EnemyEye", new Color(1f, 1f, 0.6f), true) },
            { "Spikes", CreateMaterial("Spikes", new Color(0.6f, 0.6f, 0.65f), false) },
            { "TrapBase", CreateMaterial("TrapBase", new Color(0.3f, 0.25f, 0.25f), false) },
            { "Door", CreateMaterial("Door", new Color(0.45f, 0.28f, 0.12f), false) },
            { "Platform", CreateMaterial("Platform", new Color(0.2f, 0.5f, 0.9f), false) },
            { "LeverBase", CreateMaterial("LeverBase", new Color(0.25f, 0.25f, 0.28f), false) },
            { "LeverHandle", CreateMaterial("LeverHandle", new Color(0.85f, 0.1f, 0.1f), false) },
            { "Plate", CreateMaterial("Plate", new Color(0.85f, 0.3f, 0.2f), false) },
            { "PlateFrame", CreateMaterial("PlateFrame", new Color(0.3f, 0.3f, 0.3f), false) },
            { "PushBlock", CreateMaterial("PushBlock", new Color(0.55f, 0.55f, 0.6f), false) },
            { "Crate", CreateMaterial("Crate", new Color(0.65f, 0.45f, 0.2f), false) },
            { "Wall", CreateMaterial("Wall", new Color(0.5f, 0.5f, 0.45f), false) },
            { "Swing", CreateMaterial("Swing", new Color(1f, 1f, 0.7f), true) },
            { "PU_MaxHealth", CreateMaterial("PU_MaxHealth", new Color(0.2f, 0.9f, 0.3f), true) },
            { "PU_Damage", CreateMaterial("PU_Damage", new Color(1f, 0.35f, 0.1f), true) },
            { "PU_Speed", CreateMaterial("PU_Speed", new Color(0.1f, 0.85f, 1f), true) },
            { "PU_Jump", CreateMaterial("PU_Jump", new Color(0.7f, 0.3f, 1f), true) },
            { "Potion_Heal", CreateMaterial("Potion_Heal", new Color(1f, 0.2f, 0.4f), true) },
            { "Potion_Speed", CreateMaterial("Potion_Speed", new Color(0.2f, 0.6f, 1f), true) },
            { "Sword", CreateMaterial("Sword", new Color(0.8f, 0.85f, 0.9f), false) },
            { "Boots", CreateMaterial("Boots", new Color(0.4f, 0.25f, 0.6f), false) },
        };
    }

    static Material CreateMaterial(string name, Color color, bool emissive)
    {
        string path = MaterialDir + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Material template = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Obstacle.mat");
            material = template != null ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.color = color;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (emissive && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 0.5f);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    static Mesh GetSpikeMesh()
    {
        string path = MeshDir + "/SpikeMesh.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;

        Vector3 apex = new Vector3(0f, 1f, 0f);
        Vector3[] c =
        {
            new Vector3(-0.5f, 0f, -0.5f),
            new Vector3(0.5f, 0f, -0.5f),
            new Vector3(0.5f, 0f, 0.5f),
            new Vector3(-0.5f, 0f, 0.5f)
        };

        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();
        for (int i = 0; i < 4; i++)
        {
            int start = vertices.Count;
            vertices.Add(apex);
            vertices.Add(c[(i + 1) % 4]);
            vertices.Add(c[i]);
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
        }

        int b = vertices.Count;
        vertices.AddRange(c);
        triangles.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });

        mesh = new Mesh { name = "SpikeMesh" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static Dictionary<string, GameObject> CreatePrefabs()
    {
        _spikeMesh = GetSpikeMesh();
        Dictionary<string, GameObject> p = new Dictionary<string, GameObject>();

        p["Coin"] = SavePrefab(BuildCoin(), "Coin");
        p["PowerUp_MaxHealth"] = SavePrefab(BuildPowerUp("PowerUp_MaxHealth", PowerUpType.MaxHealth, 1f, "PU_MaxHealth"), "PowerUp_MaxHealth");
        p["PowerUp_Damage"] = SavePrefab(BuildPowerUp("PowerUp_Damage", PowerUpType.Damage, 1f, "PU_Damage"), "PowerUp_Damage");
        p["PowerUp_Speed"] = SavePrefab(BuildPowerUp("PowerUp_Speed", PowerUpType.Speed, 1f, "PU_Speed"), "PowerUp_Speed");
        p["PowerUp_Jump"] = SavePrefab(BuildPowerUp("PowerUp_Jump", PowerUpType.Jump, 1.5f, "PU_Jump"), "PowerUp_Jump");

        p["Item_HealthPotion"] = SavePrefab(BuildItem("Item_HealthPotion", new Item { itemName = "Mikstura leczenia", type = ItemType.Consumable, effect = ItemEffect.Heal, value = 2f }, PrimitiveType.Capsule, new Vector3(0.3f, 0.25f, 0.3f), "Potion_Heal"), "Item_HealthPotion");
        p["Item_SpeedPotion"] = SavePrefab(BuildItem("Item_SpeedPotion", new Item { itemName = "Mikstura szybkosci", type = ItemType.Consumable, effect = ItemEffect.SpeedBoost, value = 1.6f, duration = 6f }, PrimitiveType.Capsule, new Vector3(0.3f, 0.25f, 0.3f), "Potion_Speed"), "Item_SpeedPotion");
        p["Item_Sword"] = SavePrefab(BuildItem("Item_Sword", new Item { itemName = "Miecz", type = ItemType.Equipment, effect = ItemEffect.DamageBonus, value = 1f }, PrimitiveType.Cube, new Vector3(0.12f, 0.8f, 0.12f), "Sword"), "Item_Sword");
        p["Item_JumpBoots"] = SavePrefab(BuildItem("Item_JumpBoots", new Item { itemName = "Buty skoczka", type = ItemType.Equipment, effect = ItemEffect.JumpBonus, value = 2f }, PrimitiveType.Cube, new Vector3(0.35f, 0.3f, 0.5f), "Boots"), "Item_JumpBoots");
        p["Item_SpeedBoots"] = SavePrefab(BuildItem("Item_SpeedBoots", new Item { itemName = "Buty biegacza", type = ItemType.Equipment, effect = ItemEffect.SpeedBonus, value = 1.5f }, PrimitiveType.Cube, new Vector3(0.35f, 0.3f, 0.5f), "PU_Speed"), "Item_SpeedBoots");

        p["Enemy"] = SavePrefab(BuildEnemy(), "Enemy");
        p["Crate"] = SavePrefab(BuildCrate(), "Crate");
        p["Spikes"] = SavePrefab(BuildSpikes(), "Spikes");
        p["SpikeTrap"] = SavePrefab(BuildSpikeTrap(), "SpikeTrap");
        p["MovingPlatform"] = SavePrefab(BuildMovingPlatform(), "MovingPlatform");
        p["Door"] = SavePrefab(BuildDoor(), "Door");
        p["Lever_Prefab"] = SavePrefab(BuildLever(), "Lever_Prefab");
        p["PressurePlate"] = SavePrefab(BuildPressurePlate(), "PressurePlate");
        p["PushableBlock"] = SavePrefab(BuildPushableBlock(), "PushableBlock");

        return p;
    }

    static GameObject SavePrefab(GameObject temp, string name)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, PrefabDir + "/" + name + ".prefab");
        Object.DestroyImmediate(temp);
        return prefab;
    }

    static GameObject Visual(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 localScale, string material, Vector3 euler = default)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = localScale;
        go.transform.localEulerAngles = euler;
        go.GetComponent<Renderer>().sharedMaterial = _materials[material];
        return go;
    }

    static GameObject SpikeVisual(Transform parent, Vector3 localPosition, float size, float height)
    {
        GameObject go = new GameObject("Spike");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = new Vector3(size, height, size);
        go.AddComponent<MeshFilter>().sharedMesh = _spikeMesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = _materials["Spikes"];
        return go;
    }

    static GameObject BuildCoin()
    {
        GameObject root = new GameObject("Coin");
        SphereCollider col = root.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = 0.45f;
        GameObject visual = Visual(PrimitiveType.Cylinder, "Visual", root.transform, Vector3.zero, new Vector3(0.6f, 0.05f, 0.6f), "Coin", new Vector3(90f, 0f, 0f));
        Coin coin = root.AddComponent<Coin>();
        coin.visual = visual.transform;
        coin.value = 1;
        return root;
    }

    static GameObject BuildPowerUp(string name, PowerUpType type, float amount, string material)
    {
        GameObject root = new GameObject(name);
        SphereCollider col = root.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = 0.5f;
        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        Visual(PrimitiveType.Sphere, "Core", visual.transform, Vector3.zero, Vector3.one * 0.45f, material);
        Visual(PrimitiveType.Cube, "RingA", visual.transform, Vector3.zero, new Vector3(0.7f, 0.08f, 0.08f), material, new Vector3(0f, 0f, 45f));
        Visual(PrimitiveType.Cube, "RingB", visual.transform, Vector3.zero, new Vector3(0.7f, 0.08f, 0.08f), material, new Vector3(0f, 0f, -45f));
        PowerUp powerUp = root.AddComponent<PowerUp>();
        powerUp.visual = visual.transform;
        powerUp.type = type;
        powerUp.amount = amount;
        return root;
    }

    static GameObject BuildItem(string name, Item item, PrimitiveType shape, Vector3 scale, string material)
    {
        GameObject root = new GameObject(name);
        BoxCollider col = root.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = new Vector3(0.8f, 1f, 0.8f);
        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        Visual(shape, "Model", visual.transform, Vector3.zero, scale, material, new Vector3(0f, 0f, 15f));
        ItemPickup pickup = root.AddComponent<ItemPickup>();
        pickup.visual = visual.transform;
        pickup.item = item;
        return root;
    }

    static GameObject BuildEnemy()
    {
        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        root.name = "Enemy";
        root.tag = "Enemy";
        root.GetComponent<Renderer>().sharedMaterial = _materials["Enemy"];
        Visual(PrimitiveType.Cube, "EyeL", root.transform, new Vector3(-0.18f, 0.5f, 0.42f), new Vector3(0.15f, 0.15f, 0.1f), "EnemyEye");
        Visual(PrimitiveType.Cube, "EyeR", root.transform, new Vector3(0.18f, 0.5f, 0.42f), new Vector3(0.15f, 0.15f, 0.1f), "EnemyEye");
        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        Animator animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = Lab3AnimationBuilder.EnemyController;
        animator.applyRootMotion = false;
        root.AddComponent<Enemy>();
        root.AddComponent<EnemyPatrol>();
        root.AddComponent<DamageOnContact>().damage = 1;
        return root;
    }

    static GameObject BuildCrate()
    {
        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.name = "Crate";
        root.tag = "Destructible";
        root.layer = GroundLayer;
        root.GetComponent<Renderer>().sharedMaterial = _materials["Crate"];
        Visual(PrimitiveType.Cube, "BandA", root.transform, Vector3.zero, new Vector3(1.02f, 0.15f, 1.02f), "Door");
        Visual(PrimitiveType.Cube, "BandB", root.transform, Vector3.zero, new Vector3(0.15f, 1.02f, 1.02f), "Door");
        Destructible destructible = root.AddComponent<Destructible>();
        destructible.maxHealth = 2;
        return root;
    }

    static GameObject BuildSpikes()
    {
        GameObject root = new GameObject("Spikes");
        root.layer = GroundLayer;
        BoxCollider col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(2f, 0.4f, 2f);
        col.center = new Vector3(0f, 0.2f, 0f);
        Visual(PrimitiveType.Cube, "Base", root.transform, new Vector3(0f, 0.025f, 0f), new Vector3(2f, 0.05f, 2f), "TrapBase");
        for (int x = 0; x < 3; x++)
        {
            for (int z = 0; z < 3; z++)
            {
                SpikeVisual(root.transform, new Vector3(-0.65f + x * 0.65f, 0.05f, -0.65f + z * 0.65f), 0.5f, 0.45f);
            }
        }
        root.AddComponent<DamageOnContact>().damage = 1;
        return root;
    }

    static GameObject BuildSpikeTrap()
    {
        GameObject root = new GameObject("SpikeTrap");
        BoxCollider col = root.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = new Vector3(2f, 0.6f, 2f);
        col.center = new Vector3(0f, 0.3f, 0f);
        Visual(PrimitiveType.Cube, "Base", root.transform, new Vector3(0f, 0.01f, 0f), new Vector3(2.1f, 0.02f, 2.1f), "TrapBase");
        GameObject spikes = new GameObject("SpikesVisual");
        spikes.transform.SetParent(root.transform, false);
        for (int x = 0; x < 3; x++)
        {
            for (int z = 0; z < 3; z++)
            {
                SpikeVisual(spikes.transform, new Vector3(-0.65f + x * 0.65f, 0f, -0.65f + z * 0.65f), 0.35f, 0.5f);
            }
        }
        root.AddComponent<DamageOnContact>().damage = 1;
        SpikeTrap trap = root.AddComponent<SpikeTrap>();
        trap.spikes = spikes.transform;
        trap.damageCollider = col;
        return root;
    }

    static GameObject BuildMovingPlatform()
    {
        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.name = "MovingPlatform";
        root.layer = GroundLayer;
        root.transform.localScale = new Vector3(3f, 0.5f, 3f);
        root.GetComponent<Renderer>().sharedMaterial = _materials["Platform"];
        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        root.AddComponent<MovingPlatform>();
        return root;
    }

    static GameObject BuildDoor()
    {
        GameObject root = new GameObject("Door");
        GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        panel.name = "DoorPanel";
        panel.transform.SetParent(root.transform, false);
        panel.transform.localPosition = new Vector3(0f, 2.25f, 0f);
        panel.transform.localScale = new Vector3(2f, 4.5f, 0.4f);
        panel.GetComponent<Renderer>().sharedMaterial = _materials["Door"];
        Visual(PrimitiveType.Cube, "Handle", panel.transform, new Vector3(0.35f, 0f, -0.6f), new Vector3(0.05f, 0.03f, 0.5f), "LeverBase");

        Animator animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = Lab3AnimationBuilder.DoorController;
        animator.applyRootMotion = false;

        GameObject cameraGo = new GameObject("DoorCamera");
        cameraGo.transform.SetParent(root.transform, false);
        cameraGo.transform.localPosition = new Vector3(5f, 4f, 8f);
        cameraGo.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, 1.5f, 0f) - cameraGo.transform.localPosition);
        CinemachineCamera doorCamera = cameraGo.AddComponent<CinemachineCamera>();
        doorCamera.Priority = 0;
        doorCamera.Lens.FieldOfView = 50f;

        Door door = root.AddComponent<Door>();
        door.animator = animator;
        door.doorCamera = doorCamera;
        return root;
    }

    static GameObject BuildLever()
    {
        GameObject root = new GameObject("Lever_Prefab");
        BoxCollider trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(3f, 2f, 3f);
        trigger.center = new Vector3(0f, 1f, 0f);

        GameObject main = GameObject.CreatePrimitive(PrimitiveType.Cube);
        main.name = "Lever_main";
        main.transform.SetParent(root.transform, false);
        main.transform.localPosition = new Vector3(0f, 0.2f, 0f);
        main.transform.localScale = new Vector3(0.6f, 0.4f, 0.5f);
        main.GetComponent<Renderer>().sharedMaterial = _materials["LeverBase"];

        GameObject pivot = new GameObject("Lever");
        pivot.transform.SetParent(root.transform, false);
        pivot.transform.localPosition = new Vector3(0f, 0.4f, 0f);
        Visual(PrimitiveType.Cylinder, "Stick", pivot.transform, new Vector3(0f, 0.4f, 0f), new Vector3(0.08f, 0.4f, 0.08f), "LeverBase");
        Visual(PrimitiveType.Sphere, "Knob", pivot.transform, new Vector3(0f, 0.8f, 0f), Vector3.one * 0.18f, "LeverHandle");

        GameObject cameraGo = new GameObject("Virtual Camera");
        cameraGo.transform.SetParent(root.transform, false);
        cameraGo.transform.localPosition = new Vector3(0f, 3f, -5f);
        cameraGo.transform.localEulerAngles = new Vector3(20f, 0f, 0f);
        CinemachineCamera camera = cameraGo.AddComponent<CinemachineCamera>();
        camera.Priority = 0;
        camera.Lens.FieldOfView = 60f;

        Animator animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = Lab3AnimationBuilder.LeverController;
        animator.applyRootMotion = false;

        Lever lever = root.AddComponent<Lever>();
        lever.animator = animator;
        lever.leverCamera = camera;
        lever.targets = new Switchable[0];
        return root;
    }

    static GameObject BuildPressurePlate()
    {
        GameObject root = new GameObject("PressurePlate");
        BoxCollider trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(1.4f, 0.6f, 1.4f);
        trigger.center = new Vector3(0f, 0.3f, 0f);
        Visual(PrimitiveType.Cube, "Frame", root.transform, new Vector3(0f, 0.025f, 0f), new Vector3(1.6f, 0.05f, 1.6f), "PlateFrame");
        GameObject plate = Visual(PrimitiveType.Cube, "Plate", root.transform, new Vector3(0f, 0.08f, 0f), new Vector3(1.2f, 0.1f, 1.2f), "Plate");
        PressurePlate pressurePlate = root.AddComponent<PressurePlate>();
        pressurePlate.plateVisual = plate.transform;
        pressurePlate.targets = new Switchable[0];
        return root;
    }

    static GameObject BuildPushableBlock()
    {
        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.name = "PushableBlock";
        root.tag = "Pushable";
        root.layer = GroundLayer;
        root.GetComponent<Renderer>().sharedMaterial = _materials["PushBlock"];
        Visual(PrimitiveType.Cube, "Arrow", root.transform, new Vector3(0f, 0.5f, 0f), new Vector3(0.5f, 0.02f, 0.5f), "PlateFrame", new Vector3(0f, 45f, 0f));
        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        root.AddComponent<PushableBlock>();
        return root;
    }

    static void SetupPlayer()
    {
        GameObject player = GameObject.Find("Player");
        if (player == null)
        {
            Debug.LogError("Lab2: nie znaleziono obiektu Player na scenie.");
            return;
        }

        player.tag = "Player";
        GetOrAdd<PlayerHealth>(player);
        PlayerStats stats = GetOrAdd<PlayerStats>(player);
        Inventory inventory = GetOrAdd<Inventory>(player);
        PlayerInteractor interactor = GetOrAdd<PlayerInteractor>(player);
        PlayerCombat combat = GetOrAdd<PlayerCombat>(player);
        GetOrAdd<GameHUD>(player);

        Transform hitboxTransform = player.transform.Find("AttackHitbox");
        if (hitboxTransform == null)
        {
            GameObject hitboxGo = new GameObject("AttackHitbox");
            hitboxGo.transform.SetParent(player.transform, false);
            hitboxTransform = hitboxGo.transform;
        }
        hitboxTransform.localPosition = new Vector3(0f, 0f, 1.0f);
        hitboxTransform.localRotation = Quaternion.identity;

        BoxCollider hitboxCollider = GetOrAdd<BoxCollider>(hitboxTransform.gameObject);
        hitboxCollider.isTrigger = true;
        hitboxCollider.size = new Vector3(1.6f, 1.6f, 1.4f);

        Transform swing = hitboxTransform.Find("SwingVisual");
        if (swing == null)
        {
            GameObject pivot = new GameObject("SwingVisual");
            pivot.transform.SetParent(hitboxTransform, false);
            pivot.transform.localPosition = new Vector3(0f, 0f, -1.0f);
            Visual(PrimitiveType.Cube, "Blade", pivot.transform, new Vector3(0f, 0f, 1.1f), new Vector3(0.08f, 0.08f, 1.2f), "Swing");
            swing = pivot.transform;
        }

        AttackHitbox hitbox = GetOrAdd<AttackHitbox>(hitboxTransform.gameObject);
        hitbox.stats = stats;
        hitbox.swingRenderer = swing.GetComponentInChildren<Renderer>();
        combat.hitbox = hitbox;
        combat.swingVisual = swing;

        EditorUtility.SetDirty(player);
        EditorUtility.SetDirty(hitbox);
        EditorUtility.SetDirty(combat);

        PlayerInput playerInput = Object.FindFirstObjectByType<PlayerInput>();
        if (playerInput == null || playerInput.actions == null)
        {
            Debug.LogError("Lab2: nie znaleziono PlayerInput z przypisanymi akcjami.");
            return;
        }

        WireInput(playerInput, "Player/Attack", combat.OnAttack);
        WireInput(playerInput, "Player/Interact", interactor.OnInteract);
        WireInput(playerInput, "Player/Previous", inventory.OnPrevious);
        WireInput(playerInput, "Player/Next", inventory.OnNext);
        WireInput(playerInput, "Player/UseItem", inventory.OnUseItem);
    }

    static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T component = go.GetComponent<T>();
        return component != null ? component : go.AddComponent<T>();
    }

    static void WireInput(PlayerInput playerInput, string actionPath, UnityAction<InputAction.CallbackContext> call)
    {
        InputAction action = playerInput.actions.FindAction(actionPath);
        if (action == null)
        {
            Debug.LogError("Lab2: brak akcji " + actionPath);
            return;
        }

        List<PlayerInput.ActionEvent> events = new List<PlayerInput.ActionEvent>(playerInput.actionEvents);
        PlayerInput.ActionEvent actionEvent = events.Find(e => e.actionId == action.id.ToString());
        if (actionEvent == null)
        {
            actionEvent = new PlayerInput.ActionEvent(action);
            events.Add(actionEvent);
        }

        for (int i = actionEvent.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            if (actionEvent.GetPersistentTarget(i) == (Object)call.Target && actionEvent.GetPersistentMethodName(i) == call.Method.Name)
            {
                UnityEventTools.RemovePersistentListener(actionEvent, i);
            }
        }

        UnityEventTools.AddPersistentListener(actionEvent, call);
        playerInput.actionEvents = events.ToArray();
        EditorUtility.SetDirty(playerInput);
    }

    static void BuildLevel(Dictionary<string, GameObject> p)
    {
        GameObject old = GameObject.Find(LevelRootName);
        if (old != null) Object.DestroyImmediate(old);

        Transform root = new GameObject(LevelRootName).transform;
        Transform objects = Group(root, "Objects");
        Transform coins = Group(root, "Coins");
        Transform hazards = Group(root, "Hazards");
        Transform enemies = Group(root, "Enemies");
        Transform geometry = Group(root, "Geometry");

        Block(geometry, "Island", new Vector3(15.5f, 2.25f, 18f), new Vector3(8f, 4.5f, 8f));
        MovingPlatform elevator = Place(p["MovingPlatform"], objects, new Vector3(10f, 0.25f, 18f), "MovingPlatform_Elevator").GetComponent<MovingPlatform>();
        elevator.moveOffset = new Vector3(0f, 4f, 0f);
        elevator.speed = 1.5f;
        elevator.waitTime = 1.5f;
        elevator.stopped = true;
        Record(elevator);

        GameObject leverGo = Place(p["Lever_Prefab"], objects, new Vector3(6.5f, 0f, 18f), "Lever_Prefab", new Vector3(0f, 90f, 0f));
        Lever lever = leverGo.GetComponent<Lever>();
        lever.targets = new Switchable[] { elevator };
        Record(lever);
        Transform leverCamera = lever.leverCamera.transform;
        leverCamera.position = new Vector3(2f, 7f, 10f);
        leverCamera.LookAt(new Vector3(12f, 2.5f, 18f));
        Record(leverCamera);

        Place(p["PowerUp_MaxHealth"], objects, new Vector3(18f, 5.2f, 21f));
        Place(p["Item_JumpBoots"], objects, new Vector3(13f, 5.2f, 21f));
        Enemy islandEnemy = Place(p["Enemy"], enemies, new Vector3(17.5f, 5.5f, 15f), "Enemy_Island").GetComponent<Enemy>();
        SetPatrol(islandEnemy, new Vector3(0f, 0f, 5f));

        MovingPlatform ferry = Place(p["MovingPlatform"], objects, new Vector3(-14f, 0.9f, 10.5f), "MovingPlatform_Ferry").GetComponent<MovingPlatform>();
        ferry.moveOffset = new Vector3(0f, 0f, 10.5f);
        ferry.speed = 2.5f;
        ferry.waitTime = 1.2f;
        ferry.stopped = false;
        Record(ferry);
        for (int x = 0; x < 4; x++)
        {
            for (int z = 0; z < 5; z++)
            {
                Place(p["Spikes"], hazards, new Vector3(-17f + x * 2f, 0f, 13f + z * 2f));
            }
        }
        Block(geometry, "Pedestal", new Vector3(-14f, 0.5f, 23.75f), new Vector3(4f, 1f, 2.5f));
        Place(p["PowerUp_Jump"], objects, new Vector3(-14f, 1.7f, 24f));

        Place(p["SpikeTrap"], hazards, new Vector3(0f, 0f, 9f));
        Place(p["SpikeTrap"], hazards, new Vector3(11f, 0f, 2.5f));
        SpikeTrap delayedTrap = Place(p["SpikeTrap"], hazards, new Vector3(13f, 0f, 2.5f)).GetComponent<SpikeTrap>();
        delayedTrap.startDelay = 1.2f;
        Record(delayedTrap);

        Place(p["PowerUp_Speed"], objects, new Vector3(4f, 4.2f, 11f));

        Block(geometry, "RoomBack", new Vector3(0f, 2.25f, -22f), new Vector3(8.5f, 4.5f, 0.5f));
        Block(geometry, "RoomLeft", new Vector3(-4f, 2.25f, -18f), new Vector3(0.5f, 4.5f, 8f));
        Block(geometry, "RoomRight", new Vector3(4f, 2.25f, -18f), new Vector3(0.5f, 4.5f, 8f));
        Block(geometry, "RoomFrontL", new Vector3(-2.5f, 2.25f, -14f), new Vector3(3f, 4.5f, 0.5f));
        Block(geometry, "RoomFrontR", new Vector3(2.5f, 2.25f, -14f), new Vector3(3f, 4.5f, 0.5f));
        Door door = Place(p["Door"], objects, new Vector3(0f, 0f, -14f)).GetComponent<Door>();
        PressurePlate plate = Place(p["PressurePlate"], objects, new Vector3(6f, 0f, -10f)).GetComponent<PressurePlate>();
        plate.targets = new Switchable[] { door };
        Record(plate);
        Place(p["PushableBlock"], objects, new Vector3(6f, 0.5f, -7f));
        Place(p["Item_Sword"], objects, new Vector3(0f, 0.8f, -18f));
        Place(p["PowerUp_Damage"], objects, new Vector3(-2f, 0.8f, -20f));
        Place(p["Item_SpeedBoots"], objects, new Vector3(2f, 0.8f, -20f));

        Destructible crateA = Place(p["Crate"], objects, new Vector3(-8f, 0.5f, -10f)).GetComponent<Destructible>();
        Destructible crateB = Place(p["Crate"], objects, new Vector3(-9.1f, 0.5f, -10f)).GetComponent<Destructible>();
        Destructible crateC = Place(p["Crate"], objects, new Vector3(-8.55f, 1.5f, -10f)).GetComponent<Destructible>();
        Place(p["Crate"], objects, new Vector3(-6f, 0.5f, -12f));
        SetDrop(crateA, p["Coin"]);
        SetDrop(crateB, p["Item_HealthPotion"]);
        SetDrop(crateC, p["Coin"]);

        Enemy enemyA = Place(p["Enemy"], enemies, new Vector3(-11f, 1f, -11f), "Enemy_A").GetComponent<Enemy>();
        SetPatrol(enemyA, new Vector3(0f, 0f, -8f));
        Enemy enemyB = Place(p["Enemy"], enemies, new Vector3(-19f, 1f, -21f), "Enemy_B").GetComponent<Enemy>();
        SetPatrol(enemyB, new Vector3(9f, 0f, 0f));
        enemyB.dropPrefab = p["Item_HealthPotion"];
        Record(enemyB);

        Place(p["Item_HealthPotion"], objects, new Vector3(2f, 0.8f, -2f));
        Place(p["Item_SpeedPotion"], objects, new Vector3(-2f, 0.8f, -2f));

        Vector3[] coinPositions =
        {
            new Vector3(0f, 0.8f, 3f), new Vector3(1.5f, 0.8f, 3f), new Vector3(-1.5f, 0.8f, 3f),
            new Vector3(4f, 1.8f, 6f), new Vector3(4f, 4.3f, 12f),
            new Vector3(12f, 2.8f, -2f), new Vector3(12f, 2.8f, 7f), new Vector3(12f, 3f, 2.5f),
            new Vector3(-6f, 0.8f, 2f), new Vector3(-6f, 0.8f, 4f), new Vector3(-6f, 0.8f, 6f),
            new Vector3(-14f, 2.2f, 14f), new Vector3(-14f, 2.2f, 16.5f), new Vector3(-14f, 2.2f, 19f),
            new Vector3(13f, 5.3f, 15f), new Vector3(19f, 5.3f, 15f), new Vector3(19f, 5.3f, 21f),
            new Vector3(6f, 0.8f, -4f),
            new Vector3(2f, 0.8f, -16f), new Vector3(-2f, 0.8f, -16f), new Vector3(0f, 0.8f, -20.5f),
            new Vector3(-14f, 0.8f, -22f)
        };
        foreach (Vector3 position in coinPositions) Place(p["Coin"], coins, position);

        Transform cameraZones = Group(root, "CameraZones");
        GameObject zone = new GameObject("CameraZone_SpikeCourse");
        zone.transform.SetParent(cameraZones, false);
        zone.transform.position = new Vector3(-14f, 3f, 17f);
        BoxCollider zoneCollider = zone.AddComponent<BoxCollider>();
        zoneCollider.isTrigger = true;
        zoneCollider.size = new Vector3(9f, 8f, 17f);

        GameObject zoneCameraGo = new GameObject("ZoneCamera_SpikeCourse");
        zoneCameraGo.transform.SetParent(cameraZones, false);
        zoneCameraGo.transform.position = new Vector3(-2f, 8f, 17f);
        zoneCameraGo.transform.LookAt(new Vector3(-14f, 1f, 17f));
        CinemachineCamera zoneCamera = zoneCameraGo.AddComponent<CinemachineCamera>();
        zoneCamera.Priority = 0;
        zoneCamera.Lens.FieldOfView = 55f;
        GameObject player = GameObject.Find("Player");
        if (player != null) zoneCamera.Target.TrackingTarget = player.transform;
        zoneCameraGo.AddComponent<CinemachineHardLookAt>();

        zone.AddComponent<CameraZone>().zoneCamera = zoneCamera;
    }

    static void SetupPlayerAnimation()
    {
        GameObject player = GameObject.Find("Player");
        if (player == null) return;
        PlayerController controller = player.GetComponent<PlayerController>();
        Transform body = controller.body != null ? controller.body : player.transform.Find("Body");
        if (body == null)
        {
            Debug.LogError("Lab3: brak obiektu Body na graczu.");
            return;
        }

        Transform rig = body.Find(Lab3AnimationBuilder.SquirrelRigPath);
        if (rig == null)
        {
            GameObject rigGo = new GameObject(Lab3AnimationBuilder.SquirrelRigPath);
            rigGo.transform.SetParent(body, false);
            rig = rigGo.transform;
        }
        rig.localPosition = Vector3.zero;
        rig.localRotation = Quaternion.identity;
        rig.localScale = Vector3.one;

        for (int i = body.childCount - 1; i >= 0; i--)
        {
            Transform child = body.GetChild(i);
            if (child != rig) child.SetParent(rig, false);
        }

        Animator animator = GetOrAdd<Animator>(body.gameObject);
        animator.runtimeAnimatorController = Lab3AnimationBuilder.PlayerController;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        PlayerAnimator playerAnimator = GetOrAdd<PlayerAnimator>(player);
        playerAnimator.animator = animator;

        EditorUtility.SetDirty(animator);
        EditorUtility.SetDirty(playerAnimator);
    }

    static void SetupCameras()
    {
        GameObject player = GameObject.Find("Player");
        if (player == null) return;
        PlayerController controller = player.GetComponent<PlayerController>();

        GameObject cameras = GameObject.Find("Cameras");
        if (cameras == null) cameras = new GameObject("Cameras");

        Camera mainCamera = controller.cameraTransform != null ? controller.cameraTransform.GetComponent<Camera>() : Camera.main;
        if (mainCamera == null)
        {
            Debug.LogError("Lab3: nie znaleziono Main Camera.");
            return;
        }

        for (int i = cameras.transform.childCount - 1; i >= 0; i--)
        {
            Transform child = cameras.transform.GetChild(i);
            if (child != mainCamera.transform) Object.DestroyImmediate(child.gameObject);
        }

        mainCamera.transform.SetParent(cameras.transform, true);
        CinemachineBrain brain = GetOrAdd<CinemachineBrain>(mainCamera.gameObject);
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 1f);

        Transform pivot = controller.cameraPivot != null ? controller.cameraPivot : player.transform;

        GameObject followGo = new GameObject("PlayerFollowCamera");
        followGo.transform.SetParent(cameras.transform, false);
        followGo.transform.position = mainCamera.transform.position;
        followGo.transform.rotation = mainCamera.transform.rotation;
        CinemachineCamera followCamera = followGo.AddComponent<CinemachineCamera>();
        followCamera.Priority = 10;
        followCamera.Lens.FieldOfView = 60f;
        followCamera.Lens.NearClipPlane = 0.1f;
        followCamera.Lens.FarClipPlane = 1000f;
        followCamera.Target.TrackingTarget = pivot;
        CinemachineThirdPersonFollow thirdPerson = followGo.AddComponent<CinemachineThirdPersonFollow>();
        thirdPerson.CameraDistance = controller.cameraDistance;
        thirdPerson.ShoulderOffset = Vector3.zero;
        thirdPerson.VerticalArmLength = 0f;
        thirdPerson.CameraSide = 0.5f;
        thirdPerson.Damping = new Vector3(0.1f, 0.3f, 0.2f);
        CinemachineThirdPersonFollow.ObstacleSettings obstacles = thirdPerson.AvoidObstacles;
        obstacles.Enabled = true;
        obstacles.CollisionFilter = controller.cameraCollisionMask;
        obstacles.IgnoreTag = "Player";
        obstacles.CameraRadius = controller.cameraCollisionRadius;
        thirdPerson.AvoidObstacles = obstacles;

        GameObject deathGo = new GameObject("DeathCamera");
        deathGo.transform.SetParent(cameras.transform, false);
        CinemachineCamera deathCamera = deathGo.AddComponent<CinemachineCamera>();
        deathCamera.Priority = 0;
        deathCamera.Lens.FieldOfView = 50f;
        deathCamera.Target.TrackingTarget = player.transform;
        CinemachineFollow follow = deathGo.AddComponent<CinemachineFollow>();
        follow.FollowOffset = new Vector3(0f, 9f, -5f);
        TrackerSettings tracker = follow.TrackerSettings;
        tracker.BindingMode = BindingMode.WorldSpace;
        follow.TrackerSettings = tracker;
        deathGo.AddComponent<CinemachineHardLookAt>();

        CameraDirector director = GetOrAdd<CameraDirector>(cameras);
        director.playerCamera = followCamera;
        director.deathCamera = deathCamera;
        director.playerHealth = player.GetComponent<PlayerHealth>();

        controller.followCamera = followCamera;

        EditorUtility.SetDirty(controller);
        EditorUtility.SetDirty(director);
        EditorUtility.SetDirty(mainCamera.gameObject);
    }


    static Transform Group(Transform parent, string name)
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static GameObject Place(GameObject prefab, Transform parent, Vector3 position, string name = null, Vector3 euler = default)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.position = position;
        go.transform.eulerAngles = euler;
        if (name != null) go.name = name;
        return go;
    }

    static GameObject Block(Transform parent, string name, Vector3 position, Vector3 scale)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.layer = GroundLayer;
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = _materials["Wall"];
        go.isStatic = true;
        return go;
    }

    static void SetPatrol(Enemy enemy, Vector3 offset)
    {
        EnemyPatrol patrol = enemy.GetComponent<EnemyPatrol>();
        patrol.patrolOffset = offset;
        Record(patrol);
    }

    static void SetDrop(Destructible destructible, GameObject drop)
    {
        destructible.dropPrefab = drop;
        Record(destructible);
    }

    static void Record(Object target)
    {
        PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        EditorUtility.SetDirty(target);
    }
}
