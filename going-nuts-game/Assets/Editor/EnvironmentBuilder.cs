using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;

// Going Nuts: makes the world feel alive — cartoon sky, clouds (also a sea of clouds below),
// distant floating islands with waterfalls, birds, pollen in the air, warm light and post-processing.
// Menu: Going Nuts > Сделать живой фон
// Objects go under GN_Environment. Sky, fog, light and post-processing settings are changed in the scene.
public static class EnvironmentBuilder
{
    const string RootName = "GN_Environment";
    const string GenDir = "Assets/GoingNuts/Generated";
    const string MatDir = "Assets/GoingNuts/Materials";
    const string ShaderPath = "Assets/GoingNuts/Shaders/StylizedSky.shader";
    const string BackupDir = "Assets/GoingNuts/Backups";
    const string NatureDir = "Assets/Imported/NaturePack/FBX/";

    static readonly Vector3 Center = new Vector3(0f, 0f, 70f); // middle of the island + route
    static readonly Vector3 SunToward = new Vector3(-0.28f, 0.62f, -0.73f); // direction from the world to the sun

    static System.Random _rng;
    static Transform _root;
    static Mesh _puff;

    [MenuItem("Going Nuts/Сделать живой фон", false, 3)]
    public static void BuildFromMenu()
    {
        bool ok = EditorUtility.DisplayDialog(
            "Going Nuts",
            "Сделать живой фон: небо, облака, далёкие острова, птицы, свет и постобработка?\n\n" +
            "• Объекты появятся в GN_Environment, при повторном запуске пересоберутся.\n" +
            "• Небо, туман, свет и постобработка меняются в настройках сцены. Перед этим копия сцены сохраняется в " + BackupDir + ".\n" +
            "• Сцена НЕ сохраняется автоматически.",
            "Сделать", "Отмена");
        if (!ok) return;
        Build();
    }

    static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        EnsureFolder(GenDir);
        EnsureFolder(MatDir);
        BackupScene(scene);

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Build environment");
        int undoGroup = Undo.GetCurrentGroup();

        GameObject old = FindRoot(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        _rng = new System.Random(4242);
        _puff = SaveMesh(LowPolySphere(), GenDir + "/Env_Puff.asset");
        _root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(_root.gameObject, "Build environment");

        SetupSky();
        SetupLight();
        SetupPostProcessing();
        BuildClouds();
        BuildBackgroundIslands();
        BuildBirds();
        BuildPollen();

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Going Nuts: живой фон готов. Сцена не сохранена: Ctrl+S, чтобы сохранить.");
    }

    // =====================================================================
    // Sky, light, fog, post-processing
    // =====================================================================

    static void SetupSky()
    {
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null) shader = Shader.Find("GoingNuts/StylizedSky");
        Material sky;
        if (shader != null)
        {
            sky = LoadOrCreate(MatDir + "/Sky_GoingNuts.mat", shader);
            sky.SetVector("_SunDir", SunToward.normalized);
        }
        else
        {
            Debug.LogWarning("Going Nuts: шейдер неба не найден, использую Skybox/Procedural.");
            sky = LoadOrCreate(MatDir + "/Sky_GoingNuts_Procedural.mat", Shader.Find("Skybox/Procedural"));
            sky.SetColor("_SkyTint", new Color(0.35f, 0.6f, 1f));
            sky.SetFloat("_Exposure", 1.35f);
        }
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox = sky;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.78f, 1f);
        RenderSettings.ambientEquatorColor = new Color(0.78f, 0.82f, 0.78f);
        RenderSettings.ambientGroundColor = new Color(0.45f, 0.42f, 0.36f);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.74f, 0.86f, 0.98f);
        RenderSettings.fogStartDistance = 120f;
        RenderSettings.fogEndDistance = 750f;
        DynamicGI.UpdateEnvironment();

        Camera cam = FindMainCamera();
        if (cam != null && cam.farClipPlane < 1500f)
        {
            Undo.RecordObject(cam, "Camera far plane");
            cam.farClipPlane = 1500f;
        }
        foreach (CinemachineCamera vcam in Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (vcam.Lens.FarClipPlane >= 1500f) continue;
            Undo.RecordObject(vcam, "Camera far plane");
            LensSettings lens = vcam.Lens;
            lens.FarClipPlane = 1500f;
            vcam.Lens = lens;
        }
    }

    static void SetupLight()
    {
        Light sun = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .FirstOrDefault(l => l.type == LightType.Directional);
        if (sun == null) return;
        Undo.RecordObject(sun, "Sun light");
        Undo.RecordObject(sun.transform, "Sun light");
        sun.transform.rotation = Quaternion.LookRotation(-SunToward.normalized);
        sun.color = new Color(1f, 0.93f, 0.8f);
        sun.intensity = 1.35f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.75f;
        RenderSettings.sun = sun;
    }

    static void SetupPostProcessing()
    {
        string path = "Assets/GoingNuts/GoingNuts_Volume.asset";
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
        }

        Bloom bloom = GetOrAdd<Bloom>(profile);
        bloom.threshold.Override(0.95f);
        bloom.intensity.Override(0.55f);
        bloom.scatter.Override(0.65f);

        ColorAdjustments color = GetOrAdd<ColorAdjustments>(profile);
        color.postExposure.Override(0.15f);
        color.contrast.Override(10f);
        color.saturation.Override(22f);
        color.colorFilter.Override(new Color(1f, 0.98f, 0.94f));

        Tonemapping tone = GetOrAdd<Tonemapping>(profile);
        tone.mode.Override(TonemappingMode.Neutral);

        Vignette vignette = GetOrAdd<Vignette>(profile);
        vignette.intensity.Override(0.18f);
        vignette.smoothness.Override(0.5f);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        Volume volume = Object.FindObjectsByType<Volume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(v => v.isGlobal);
        if (volume == null)
        {
            GameObject go = new GameObject("GN_GlobalVolume");
            go.transform.SetParent(_root, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
        }
        else
        {
            Undo.RecordObject(volume, "Volume profile");
        }
        volume.sharedProfile = profile;
        volume.weight = 1f;

        Camera cam = FindMainCamera();
        if (cam != null)
        {
            UniversalAdditionalCameraData data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data != null)
            {
                Undo.RecordObject(data, "Camera post-processing");
                data.renderPostProcessing = true;
            }
        }
    }

    static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (profile.TryGet(out T existing)) return existing;
        T c = profile.Add<T>(true);
        c.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(c, profile);
        return c;
    }

    // =====================================================================
    // Clouds
    // =====================================================================

    static void BuildClouds()
    {
        Material cloud = CloudMat();

        // far clouds all around, at many heights
        List<CombineInstance> far = new List<CombineInstance>();
        for (int i = 0; i < 46; i++)
        {
            float a = R(0f, Mathf.PI * 2f);
            float d = R(220f, 520f);
            Vector3 p = new Vector3(Mathf.Cos(a) * d, R(-15f, 150f), Mathf.Sin(a) * d);
            Cloud(far, p, R(18f, 45f), Quaternion.Euler(0f, R(0f, 360f), 0f));
        }
        CombinedObject("Clouds_Far", far, cloud, Center).AddComponent<CloudDrift>().degreesPerSecond = 0.25f;

        // sea of clouds below everything
        List<CombineInstance> sea = new List<CombineInstance>();
        for (int i = 0; i < 140; i++)
        {
            float a = R(0f, Mathf.PI * 2f);
            float d = Mathf.Sqrt(R(0f, 1f)) * 620f;
            Vector3 p = new Vector3(Mathf.Cos(a) * d, R(-62f, -50f), Mathf.Sin(a) * d);
            Vector3 s = new Vector3(R(50f, 95f), R(14f, 24f), R(50f, 95f));
            sea.Add(Puff(p, Quaternion.Euler(0f, R(0f, 360f), 0f), s));
        }
        CombinedObject("Clouds_Sea", sea, cloud, Center).AddComponent<CloudDrift>().degreesPerSecond = 0.15f;

        // a few closer clouds that drift past the route
        List<CombineInstance> near = new List<CombineInstance>();
        for (int i = 0; i < 14; i++)
        {
            float a = R(0f, Mathf.PI * 2f);
            float d = R(95f, 170f);
            Vector3 p = new Vector3(Mathf.Cos(a) * d, R(25f, 95f), Mathf.Sin(a) * d);
            Cloud(near, p, R(8f, 16f), Quaternion.Euler(0f, R(0f, 360f), 0f));
        }
        GameObject nearGo = CombinedObject("Clouds_Near", near, cloud, Center);
        CloudDrift drift = nearGo.AddComponent<CloudDrift>();
        drift.degreesPerSecond = 0.8f;
        drift.bobHeight = 2f;
    }

    static void Cloud(List<CombineInstance> list, Vector3 center, float size, Quaternion rot)
    {
        int puffs = _rng.Next(5, 9);
        for (int i = 0; i < puffs; i++)
        {
            float t = puffs == 1 ? 0f : i / (puffs - 1f) - 0.5f;
            float s = size * R(0.45f, 0.8f) * (1f - Mathf.Abs(t) * 0.8f);
            Vector3 local = new Vector3(t * size * 1.4f, R(0f, 0.25f) * size * (1f - Mathf.Abs(t)), R(-0.2f, 0.2f) * size);
            list.Add(Puff(center + rot * local, Quaternion.Euler(R(0f, 360f), R(0f, 360f), R(0f, 360f)), new Vector3(s, s * 0.8f, s)));
        }
        // flat-ish bottom
        list.Add(Puff(center + Vector3.down * size * 0.12f, rot, new Vector3(size * 1.6f, size * 0.25f, size * 0.7f)));
    }

    static CombineInstance Puff(Vector3 localPos, Quaternion rot, Vector3 scale)
    {
        return new CombineInstance { mesh = _puff, transform = Matrix4x4.TRS(localPos, rot, scale) };
    }

    static GameObject CombinedObject(string name, List<CombineInstance> parts, Material mat, Vector3 position)
    {
        Mesh mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        mesh.CombineMeshes(parts.ToArray(), true, true);
        mesh.RecalculateBounds();
        mesh = SaveMesh(mesh, GenDir + "/" + name + ".asset");
        GameObject go = new GameObject(name);
        go.transform.SetParent(_root, false);
        go.transform.position = position;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    // =====================================================================
    // Distant floating islands
    // =====================================================================

    static void BuildBackgroundIslands()
    {
        Transform parent = Child(_root, "BackgroundIslands");
        Material[] islandMats =
        {
            Mat("Island_Grass", new Color(0.42f, 0.66f, 0.27f)),
            Mat("Island_Dirt", new Color(0.45f, 0.30f, 0.18f)),
            Mat("Island_Rock", new Color(0.47f, 0.45f, 0.43f))
        };
        string[] trees =
        {
            "CommonTree_1", "CommonTree_3", "CommonTree_Autumn_2", "CommonTree_Autumn_5",
            "BirchTree_2", "BirchTree_Autumn_1", "PineTree_2", "PineTree_4", "Willow_1", "Willow_Autumn_2"
        };

        for (int i = 0; i < 13; i++)
        {
            float a = i * Mathf.PI * 2f / 13f + R(-0.15f, 0.15f);
            float d = R(150f, 360f);
            float radius = R(8f, 24f);
            Vector3 top = Center + new Vector3(Mathf.Cos(a) * d, R(-20f, 85f), Mathf.Sin(a) * d);

            Mesh mesh = SaveMesh(ParkourRouteBuilder.MiniIslandMesh(radius, radius * 1.7f, 100 + i), GenDir + "/BgIsland_" + i + ".asset");
            GameObject island = new GameObject("BgIsland_" + i);
            island.transform.SetParent(parent, false);
            island.transform.position = top;
            island.AddComponent<MeshFilter>().sharedMesh = mesh;
            island.AddComponent<MeshRenderer>().sharedMaterials = islandMats;

            int count = Mathf.RoundToInt(radius / 2.5f);
            for (int t = 0; t < count; t++)
            {
                float ta = R(0f, Mathf.PI * 2f);
                float tr = Mathf.Sqrt(R(0f, 1f)) * radius * 0.75f;
                Vector3 local = new Vector3(Mathf.Cos(ta) * tr, 0f, Mathf.Sin(ta) * tr);
                local.y = ParkourRouteBuilder.MiniTopHeight(local, radius);
                PlaceModel(NatureDir + trees[_rng.Next(trees.Length)] + ".fbx", island.transform, top + local, R(7f, 15f), R(0f, 360f));
            }

            if (i % 3 == 0) Waterfall(island.transform, top, radius, Center);
        }
    }

    static void Waterfall(Transform parent, Vector3 top, float radius, Vector3 lookAt)
    {
        Vector3 dir = lookAt - top;
        dir.y = 0f;
        dir.Normalize();
        float length = radius * 2.6f;
        float width = Mathf.Clamp(radius * 0.22f, 2f, 5f);
        Vector3 lip = top + dir * radius * 0.97f + Vector3.down * 0.3f;

        Material water = Mat("Waterfall", new Color(0.55f, 0.85f, 1f));
        if (water.HasProperty("_EmissionColor"))
        {
            water.EnableKeyword("_EMISSION");
            water.SetColor("_EmissionColor", new Color(0.25f, 0.42f, 0.55f));
            water.SetFloat("_Smoothness", 0.85f);
        }

        // a small stream across the top and the fall itself
        GameObject stream = Prim(PrimitiveType.Cube, "Stream", parent, top + dir * radius * 0.6f + Vector3.up * 0.02f, new Vector3(width, 0.08f, radius * 0.8f), water);
        stream.transform.rotation = Quaternion.LookRotation(dir);
        GameObject fall = Prim(PrimitiveType.Cube, "Waterfall", parent, lip + Vector3.down * (length * 0.5f) + dir * 0.6f, new Vector3(width, length, 0.5f), water);
        fall.transform.rotation = Quaternion.LookRotation(dir);
        fall.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        // mist at the bottom
        List<CombineInstance> mist = new List<CombineInstance>();
        for (int i = 0; i < 6; i++)
            mist.Add(Puff(new Vector3(R(-1f, 1f) * width, R(-1f, 1f), R(-1f, 1f) * width), Quaternion.Euler(R(0f, 360f), R(0f, 360f), 0f), Vector3.one * width * R(1f, 1.8f)));
        GameObject mistGo = CombinedObject("Mist_" + parent.name, mist, CloudMat(), lip + Vector3.down * length + dir * 0.6f);
        mistGo.transform.SetParent(parent, true);
    }

    // =====================================================================
    // Birds and pollen
    // =====================================================================

    static void BuildBirds()
    {
        Transform parent = Child(_root, "Birds");
        Material body = Mat("Bird_Body", new Color(0.25f, 0.24f, 0.3f));
        Material wing = Mat("Bird_Wing", new Color(0.35f, 0.34f, 0.42f));
        Vector3[] centers =
        {
            Center + new Vector3(-30f, 35f, -40f),
            Center + new Vector3(25f, 55f, 10f),
            Center + new Vector3(-10f, 80f, 70f),
            Center + new Vector3(60f, 25f, 60f)
        };
        for (int f = 0; f < centers.Length; f++)
        {
            float radius = R(25f, 45f);
            bool cw = f % 2 == 0;
            int count = _rng.Next(4, 7);
            float speed = R(7f, 10f);
            for (int b = 0; b < count; b++)
            {
                GameObject bird = new GameObject("Bird_" + f + "_" + b);
                bird.transform.SetParent(parent, false);
                bird.transform.localScale = Vector3.one * 1.6f;
                PrimLocal(PrimitiveType.Sphere, "Body", bird.transform, Vector3.zero, new Vector3(0.35f, 0.3f, 0.9f), body);
                PrimLocal(PrimitiveType.Sphere, "Head", bird.transform, new Vector3(0f, 0.08f, 0.45f), Vector3.one * 0.28f, body);
                Transform lw = Child(bird.transform, "LeftWingPivot");
                lw.localPosition = new Vector3(-0.12f, 0.05f, 0f);
                PrimLocal(PrimitiveType.Cube, "Wing", lw, new Vector3(-0.6f, 0f, 0f), new Vector3(1.1f, 0.04f, 0.45f), wing);
                Transform rw = Child(bird.transform, "RightWingPivot");
                rw.localPosition = new Vector3(0.12f, 0.05f, 0f);
                PrimLocal(PrimitiveType.Cube, "Wing", rw, new Vector3(0.6f, 0f, 0f), new Vector3(1.1f, 0.04f, 0.45f), wing);

                BirdCircle c = bird.AddComponent<BirdCircle>();
                c.center = centers[f] + new Vector3(R(-3f, 3f), R(-3f, 3f), R(-3f, 3f));
                c.radius = radius + R(-4f, 4f);
                c.speed = speed;
                c.phase = b * 0.18f + R(0f, 0.05f);
                c.clockwise = cw;
                c.leftWing = lw;
                c.rightWing = rw;
                c.flapSpeed = R(8f, 11f);
                // start at the right spot in the editor too
                c.transform.position = c.center + new Vector3(Mathf.Cos(c.phase), 0f, Mathf.Sin(c.phase)) * c.radius;
            }
        }
    }

    static void BuildPollen()
    {
        GameObject go = new GameObject("Pollen");
        go.transform.SetParent(_root, false);
        go.transform.position = Center + new Vector3(0f, 15f, 0f);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.duration = 10f;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.6f), new Color(1f, 1f, 1f));
        main.gravityModifier = -0.01f;
        main.maxParticles = 900;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 70f;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(120f, 50f, 200f);
        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.6f;
        noise.frequency = 0.2f;
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = PollenMat();
        pr.shadowCastingMode = ShadowCastingMode.Off;
    }

    // =====================================================================
    // Helpers
    // =====================================================================

    static Material CloudMat()
    {
        Material m = Mat("Cloud_Soft", new Color(1f, 1f, 1f));
        if (m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(0.42f, 0.47f, 0.55f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material PollenMat()
    {
        string path = MatDir + "/Pollen.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
        m = new Material(sh);
        // transparent, additive-looking soft specks
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f); // additive
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        Texture2D dot = SoftDot();
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", dot);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Texture2D SoftDot()
    {
        string path = GenDir + "/SoftDot.png";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;
        const int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        tex.Apply();
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        TextureImporter imp = (TextureImporter)AssetImporter.GetAtPath(path);
        if (imp != null)
        {
            imp.alphaIsTransparency = true;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material Mat(string name, Color color)
    {
        string path = MatDir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        m = new Material(sh);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        m.color = color;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.12f);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material LoadOrCreate(string path, Shader shader)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        else if (m.shader != shader)
        {
            m.shader = shader;
        }
        return m;
    }

    static void PlaceModel(string path, Transform parent, Vector3 groundPos, float targetH, float yaw)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogWarning("Going Nuts: модель не найдена: " + path); return; }
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.transform.position = Vector3.zero;
        Renderer[] rs = inst.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) { Object.DestroyImmediate(inst); return; }
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        float s = targetH / Mathf.Max(b.size.y, 0.001f);
        inst.transform.localScale *= s;
        GameObject holder = new GameObject(prefab.name);
        holder.transform.SetParent(parent, true);
        holder.transform.position = groundPos;
        holder.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        inst.transform.SetParent(holder.transform, false);
        inst.transform.localPosition = new Vector3(-b.center.x * s, -b.min.y * s - 0.2f, -b.center.z * s);
    }

    // worldPos is in world space
    static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 worldPos, Vector3 scale, Material mat)
    {
        GameObject go = PrimLocal(type, name, parent, Vector3.zero, scale, mat);
        go.transform.position = worldPos;
        return go;
    }

    static GameObject PrimLocal(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static Transform Child(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    // icosphere (one subdivision), flat shaded, radius 0.5
    static Mesh LowPolySphere()
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        List<Vector3> v = new List<Vector3>
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
        };
        for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized * 0.5f;
        int[] f =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };
        List<Vector3> verts = new List<Vector3>();
        List<int> tris = new List<int>();
        void AddTri(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, a + b + c) < 0f) { Vector3 tmp = b; b = c; c = tmp; }
            int i0 = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
        }
        for (int i = 0; i < f.Length; i += 3)
        {
            Vector3 a = v[f[i]], b = v[f[i + 1]], c = v[f[i + 2]];
            Vector3 ab = ((a + b) * 0.5f).normalized * 0.5f;
            Vector3 bc = ((b + c) * 0.5f).normalized * 0.5f;
            Vector3 ca = ((c + a) * 0.5f).normalized * 0.5f;
            AddTri(a, ab, ca);
            AddTri(b, bc, ab);
            AddTri(c, ca, bc);
            AddTri(ab, bc, ca);
        }
        Mesh m = new Mesh { name = "Env_Puff" };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static Mesh SaveMesh(Mesh mesh, string path)
    {
        return GNMeshAssets.Save(mesh, path);
    }

    static Camera FindMainCamera()
    {
        GameObject go = GameObject.FindWithTag("MainCamera");
        return go != null ? go.GetComponent<Camera>() : null;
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
}
