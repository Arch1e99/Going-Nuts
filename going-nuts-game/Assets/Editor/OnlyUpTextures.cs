using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class OnlyUpTextures
{
    public const string MaterialDir = "Assets/Materials/OnlyUp";
    public const string TextureDir = "Assets/Materials/OnlyUp/Textures";
    const int Size = 256;

    struct MaterialSpec
    {
        public string name;
        public Func<float, float, Color> generator;
        public Color tint;
        public float smoothness;
        public float metallic;
        public float emission;
    }

    public static Dictionary<string, Material> CreateAll()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MaterialDir)) AssetDatabase.CreateFolder("Assets/Materials", "OnlyUp");
        if (!AssetDatabase.IsValidFolder(TextureDir)) AssetDatabase.CreateFolder(MaterialDir, "Textures");

        MaterialSpec[] specs =
        {
            Spec("Grass", Grass, Color.white, 0.1f, 0f),
            Spec("WoodPlanks", WoodPlanks, Color.white, 0.25f, 0f),
            Spec("CrateWood", CrateWood, Color.white, 0.2f, 0f),
            Spec("StoneBricks", StoneBricks, Color.white, 0.15f, 0f),
            Spec("MossyStone", MossyStone, Color.white, 0.1f, 0f),
            Spec("MetalPlate", MetalPlate, Color.white, 0.55f, 0.6f),
            Spec("Hazard", Hazard, Color.white, 0.35f, 0.2f),
            Spec("Ice", Ice, Color.white, 0.85f, 0f),
            Spec("Cloud", Cloud, Color.white, 0.05f, 0f),
            Spec("Gold", Gold, Color.white, 0.8f, 0.9f, 0.15f),
            Spec("Rock", Rock, Color.white, 0.1f, 0f),
            Spec("Checker", Checker, Color.white, 0.3f, 0f),
            Spec("Flag", Flag, Color.white, 0.2f, 0f)
        };

        Dictionary<string, Material> materials = new Dictionary<string, Material>();
        foreach (MaterialSpec spec in specs)
        {
            Texture2D texture = SaveTexture(spec.name, spec.generator);
            materials[spec.name] = SaveMaterial(spec, texture);
        }

        Material ground = SaveMaterial(Spec("Grass_Ground", Grass, Color.white, 0.1f, 0f), materials["Grass"].GetTexture("_BaseMap") as Texture2D);
        SetTiling(ground, new Vector2(25f, 25f));
        materials["Grass_Ground"] = ground;

        AssetDatabase.SaveAssets();
        return materials;
    }

    static MaterialSpec Spec(string name, Func<float, float, Color> generator, Color tint, float smoothness, float metallic, float emission = 0f)
    {
        return new MaterialSpec { name = name, generator = generator, tint = tint, smoothness = smoothness, metallic = metallic, emission = emission };
    }

    static Texture2D SaveTexture(string name, Func<float, float, Color> generator)
    {
        string assetPath = TextureDir + "/" + name + ".png";
        Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                Color c = generator((x + 0.5f) / Size, (y + 0.5f) / Size);
                c.a = 1f;
                pixels[y * Size + x] = c;
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), assetPath), texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Bilinear;
        importer.mipmapEnabled = true;
        importer.anisoLevel = 4;
        importer.sRGBTexture = true;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    static Material SaveMaterial(MaterialSpec spec, Texture2D texture)
    {
        string path = MaterialDir + "/" + spec.name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Material template = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Obstacle.mat");
            material = template != null ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }

        ApplyTexture(material, texture, spec.tint);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", spec.smoothness);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", spec.metallic);
        if (spec.emission > 0f && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", new Color(1f, 0.8f, 0.3f) * spec.emission);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        SetTiling(material, Vector2.one);
        EditorUtility.SetDirty(material);
        return material;
    }

    public static void ApplyTexture(Material material, Texture2D texture, Color tint)
    {
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        material.mainTexture = texture;
        material.color = tint;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
        EditorUtility.SetDirty(material);
    }

    public static void SetTiling(Material material, Vector2 tiling)
    {
        if (material.HasProperty("_BaseMap")) material.SetTextureScale("_BaseMap", tiling);
        material.mainTextureScale = tiling;
        EditorUtility.SetDirty(material);
    }

    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + seed * 1442695041;
            h = (h ^ (h >> 13)) * 1274126177;
            h ^= h >> 16;
            return (h & 0x7fffffff) / (float)int.MaxValue;
        }
    }

    static float Noise(float x, float y, int period, int seed)
    {
        int x0 = Mathf.FloorToInt(x);
        int y0 = Mathf.FloorToInt(y);
        float fx = x - x0;
        float fy = y - y0;
        int xa = ((x0 % period) + period) % period;
        int ya = ((y0 % period) + period) % period;
        int xb = (xa + 1) % period;
        int yb = (ya + 1) % period;
        float sx = fx * fx * (3f - 2f * fx);
        float sy = fy * fy * (3f - 2f * fy);
        float a = Mathf.Lerp(Hash(xa, ya, seed), Hash(xb, ya, seed), sx);
        float b = Mathf.Lerp(Hash(xa, yb, seed), Hash(xb, yb, seed), sx);
        return Mathf.Lerp(a, b, sy);
    }

    static float Fbm(float u, float v, int baseFrequency, int octaves, int seed)
    {
        float sum = 0f;
        float amplitude = 1f;
        float total = 0f;
        int frequency = baseFrequency;
        for (int i = 0; i < octaves; i++)
        {
            sum += Noise(u * frequency, v * frequency, frequency, seed + i * 31) * amplitude;
            total += amplitude;
            amplitude *= 0.5f;
            frequency *= 2;
        }
        return sum / total;
    }

    static Color Grass(float u, float v)
    {
        float n = Fbm(u, v, 8, 4, 11);
        Color c = Color.Lerp(new Color(0.18f, 0.38f, 0.12f), new Color(0.38f, 0.62f, 0.2f), n);
        float blade = Hash(Mathf.FloorToInt(u * 128f), Mathf.FloorToInt(v * 128f), 5);
        if (blade > 0.92f) c = Color.Lerp(c, new Color(0.55f, 0.78f, 0.3f), 0.6f);
        if (blade < 0.04f) c *= 0.7f;
        return c;
    }

    static Color WoodPlanks(float u, float v)
    {
        const int planks = 4;
        int row = Mathf.FloorToInt(v * planks);
        float rowV = v * planks - row;
        float shift = Hash(row, 0, 7);
        float uu = Mathf.Repeat(u + shift, 1f);
        float grain = Mathf.Sin((uu * 18f + Fbm(uu, v, 4, 3, 21 + row) * 7f) * Mathf.PI) * 0.5f + 0.5f;
        Color baseColor = Color.Lerp(new Color(0.45f, 0.28f, 0.14f), new Color(0.62f, 0.42f, 0.22f), Hash(row, 1, 9));
        Color c = Color.Lerp(baseColor * 0.8f, baseColor * 1.1f, grain);
        c *= 0.85f + 0.3f * Fbm(u, v, 16, 3, 3);
        if (rowV < 0.04f || rowV > 0.96f) c *= 0.45f;
        if (Mathf.Abs(uu - 0.5f) < 0.006f) c *= 0.5f;
        return c;
    }

    static Color CrateWood(float u, float v)
    {
        Color c = WoodPlanks(u * 0.5f + 0.25f, v);
        float border = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
        if (border < 0.09f) c = new Color(0.36f, 0.22f, 0.1f) * (0.85f + 0.3f * Fbm(u, v, 16, 2, 4));
        if (border < 0.012f) c *= 0.5f;
        if (Mathf.Abs(u - v) < 0.06f && border >= 0.09f) c = new Color(0.4f, 0.25f, 0.12f) * (0.9f + 0.2f * Fbm(u, v, 16, 2, 8));
        return c;
    }

    static Color StoneBricks(float u, float v)
    {
        const int rows = 4;
        const int perRow = 2;
        int row = Mathf.FloorToInt(v * rows);
        float rv = v * rows - row;
        float offset = (row % 2) * 0.5f / perRow;
        float bu = Mathf.Repeat(u + offset, 1f) * perRow;
        int brick = Mathf.FloorToInt(bu);
        float ru = bu - brick;
        float mortar = 0.05f;
        bool isMortar = rv < mortar || ru < mortar * 0.5f;
        float detail = Fbm(u, v, 16, 4, 17);
        if (isMortar) return new Color(0.62f, 0.6f, 0.55f) * (0.8f + 0.3f * detail);
        float tone = Hash(brick + row * 13, row, 23);
        Color c = Color.Lerp(new Color(0.48f, 0.45f, 0.42f), new Color(0.66f, 0.6f, 0.52f), tone);
        c *= 0.75f + 0.45f * detail;
        if (rv > 0.92f || ru > 0.96f) c *= 0.8f;
        return c;
    }

    static Color MossyStone(float u, float v)
    {
        Color c = StoneBricks(u, v);
        float moss = Fbm(u, v, 4, 4, 41);
        if (moss > 0.55f) c = Color.Lerp(c, new Color(0.25f, 0.45f, 0.15f), Mathf.Clamp01((moss - 0.55f) * 5f));
        return c;
    }

    static Color MetalPlate(float u, float v)
    {
        float brushed = Fbm(u * 0.5f, v * 8f, 4, 3, 51);
        Color c = new Color(0.5f, 0.53f, 0.57f) * (0.85f + 0.25f * brushed);
        float pu = Mathf.Repeat(u * 2f, 1f);
        float pv = Mathf.Repeat(v * 2f, 1f);
        if (pu < 0.02f || pv < 0.02f) c *= 0.45f;
        else if (pu < 0.04f || pv < 0.04f) c *= 1.2f;
        foreach (float cu in new[] { 0.1f, 0.9f })
        {
            foreach (float cv in new[] { 0.1f, 0.9f })
            {
                float d = Vector2.Distance(new Vector2(pu, pv), new Vector2(cu, cv));
                if (d < 0.035f) c = Color.Lerp(new Color(0.8f, 0.82f, 0.85f), new Color(0.35f, 0.36f, 0.38f), d / 0.035f);
            }
        }
        return c;
    }

    static Color Hazard(float u, float v)
    {
        float stripe = Mathf.Repeat((u + v) * 4f, 1f);
        Color c = stripe < 0.5f ? new Color(0.95f, 0.75f, 0.08f) : new Color(0.08f, 0.08f, 0.08f);
        return c * (0.8f + 0.3f * Fbm(u, v, 8, 3, 61));
    }

    static Color Ice(float u, float v)
    {
        float n = Fbm(u, v, 4, 5, 71);
        Color c = Color.Lerp(new Color(0.55f, 0.78f, 0.92f), new Color(0.85f, 0.95f, 1f), n);
        float crack = Mathf.Abs(Fbm(u, v, 3, 4, 73) - 0.5f);
        if (crack < 0.012f) c = Color.Lerp(Color.white, c, crack / 0.012f);
        return c;
    }

    static Color Cloud(float u, float v)
    {
        float n = Fbm(u, v, 4, 5, 81);
        return Color.Lerp(new Color(0.78f, 0.83f, 0.93f), new Color(1f, 1f, 1f), Mathf.SmoothStep(0.3f, 0.7f, n));
    }

    static Color Gold(float u, float v)
    {
        float n = Fbm(u, v, 8, 4, 91);
        Color c = Color.Lerp(new Color(0.75f, 0.52f, 0.12f), new Color(1f, 0.85f, 0.35f), n);
        float pu = Mathf.Repeat(u * 4f, 1f);
        float pv = Mathf.Repeat(v * 4f, 1f);
        if (pu < 0.04f || pv < 0.04f) c *= 0.7f;
        return c;
    }

    static Color Rock(float u, float v)
    {
        float n = Fbm(u, v, 4, 6, 101);
        Color c = Color.Lerp(new Color(0.3f, 0.28f, 0.27f), new Color(0.6f, 0.57f, 0.53f), n);
        float ridge = Mathf.Abs(Fbm(u, v, 2, 4, 103) - 0.5f);
        if (ridge < 0.02f) c *= 0.55f + ridge * 15f;
        return c;
    }

    static Color Checker(float u, float v)
    {
        bool light = (Mathf.FloorToInt(u * 4f) + Mathf.FloorToInt(v * 4f)) % 2 == 0;
        Color c = light ? new Color(0.92f, 0.92f, 0.9f) : new Color(0.15f, 0.17f, 0.22f);
        return c * (0.9f + 0.15f * Fbm(u, v, 8, 2, 111));
    }

    static Color Flag(float u, float v)
    {
        Color c = new Color(0.9f, 0.9f, 0.9f);
        if (Mathf.Abs(v - 0.5f) < 0.12f) c = new Color(0.95f, 0.95f, 0.95f) * 0.7f;
        return c * (0.92f + 0.1f * Fbm(u, v, 8, 2, 121));
    }
}
