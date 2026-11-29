using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Going Nuts: sets up URP materials for the Stylized Nature MegaKit (Quaternius).
// The FBX files reference textures (Bark_*.png, Leaves_*.png, ...). This tool creates one URP Lit material per
// source material in Assets/Imported/StylizedNature_MegaKit/Materials, fills in the textures it finds anywhere in
// the kit folder, makes leaves/grass/flowers cut-out and double-sided, and remaps all models to these materials.
// Menu: Going Nuts > Настроить материалы MegaKit   (undo: Going Nuts > Сбросить материалы MegaKit)
public static class MegaKitMaterials
{
    const string KitRoot = "Assets/Imported/StylizedNature_MegaKit";
    const string MatDir = KitRoot + "/Materials";
    static readonly string[] CutoutWords = { "leaf", "leaves", "grass", "flower", "petal", "clover", "fern", "plant", "bush", "foliage" };

    [MenuItem("Going Nuts/Настроить материалы MegaKit", false, 5)]
    public static void Setup()
    {
        string[] models = AssetDatabase.FindAssets("t:Model", new[] { KitRoot }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
        if (models.Length == 0)
        {
            EditorUtility.DisplayDialog("Going Nuts", "В " + KitRoot + " не найдено моделей.", "OK");
            return;
        }
        List<string> textures = AssetDatabase.FindAssets("t:Texture2D", new[] { KitRoot }).Select(AssetDatabase.GUIDToAssetPath).ToList();
        if (textures.Count == 0 &&
            !EditorUtility.DisplayDialog("Going Nuts", "В папке пака нет текстур (PNG). Без них модели будут одноцветными.\nПоложи папку Textures из архива в " + KitRoot + " и запусти снова.\n\nВсё равно продолжить?", "Продолжить", "Отмена"))
            return;

        EnsureFolder(MatDir);

        // re-import the models once so Unity links the textures that were added after the models
        try
        {
            AssetDatabase.StartAssetEditing();
            foreach (string path in models) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        Dictionary<string, Material> made = new Dictionary<string, Material>();
        int missingTex = 0;

        try
        {
            for (int i = 0; i < models.Length; i++)
            {
                string path = models[i];
                EditorUtility.DisplayProgressBar("MegaKit", Path.GetFileName(path), (float)i / models.Length);
                ModelImporter imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) continue;

                Dictionary<string, Material> sources = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>()
                    .GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First());
                // materials that were already remapped on an earlier run
                foreach (var kv in imp.GetExternalObjectMap())
                    if (kv.Key.type == typeof(Material) && !sources.ContainsKey(kv.Key.name)) sources[kv.Key.name] = null;
                bool changed = false;
                foreach (var pair in sources)
                {
                    string name = pair.Key;
                    Material src = pair.Value;
                    if (!made.TryGetValue(name, out Material mat))
                    {
                        string matPath = MatDir + "/" + Safe(name) + ".mat";
                        mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                        if (mat == null)
                        {
                            mat = new Material(lit);
                            AssetDatabase.CreateAsset(mat, matPath);
                        }
                        if (!Configure(mat, src, name, textures)) missingTex++;
                        made[name] = mat;
                    }
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), mat);
                    changed = true;
                }
                if (changed) imp.SaveAndReimport();
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Going Nuts: материалы MegaKit готовы: " + made.Count + " шт. для " + models.Length + " моделей." +
                  (missingTex > 0 ? " Без текстуры осталось: " + missingTex + "." : ""));
    }

    [MenuItem("Going Nuts/Сбросить материалы MegaKit", false, 25)]
    public static void Reset()
    {
        if (!EditorUtility.DisplayDialog("Going Nuts", "Вернуть моделям MegaKit их исходные материалы и удалить папку Materials пака?", "Да", "Отмена")) return;
        foreach (string path in AssetDatabase.FindAssets("t:Model", new[] { KitRoot }).Select(AssetDatabase.GUIDToAssetPath))
        {
            ModelImporter imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) continue;
            var map = imp.GetExternalObjectMap();
            if (map.Count == 0) continue;
            foreach (var kv in map.ToList()) imp.RemoveRemap(kv.Key);
            imp.SaveAndReimport();
        }
        if (AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.DeleteAsset(MatDir);
    }

    // returns false if no base texture was found
    static bool Configure(Material mat, Material src, string name, List<string> textures)
    {
        Texture baseTex = null;
        if (src == null) src = mat;
        if (src.HasProperty("_BaseMap")) baseTex = src.GetTexture("_BaseMap");
        if (baseTex == null && src.HasProperty("_MainTex")) baseTex = src.GetTexture("_MainTex");
        if (baseTex == null) baseTex = FindTexture(name, textures, false);

        Texture normal = null;
        if (src.HasProperty("_BumpMap")) normal = src.GetTexture("_BumpMap");
        if (normal == null) normal = FindTexture(name, textures, true);

        if (baseTex != null)
        {
            mat.SetTexture("_BaseMap", baseTex);
            mat.SetColor("_BaseColor", Color.white);
        }
        else
        {
            Color c = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : src.color;
            mat.SetColor("_BaseColor", c);
        }

        if (normal != null)
        {
            MakeNormalMap(normal);
            mat.SetTexture("_BumpMap", normal);
            mat.EnableKeyword("_NORMALMAP");
        }

        mat.SetFloat("_Smoothness", 0.05f);
        if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 0f);

        string lower = name.ToLowerInvariant();
        bool cutout = CutoutWords.Any(w => lower.Contains(w)) && !lower.Contains("bark") && !lower.Contains("trunk");
        if (cutout)
        {
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.4f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", 0f); // double sided
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            mat.doubleSidedGI = true;
        }
        EditorUtility.SetDirty(mat);
        return baseTex != null;
    }

    static Texture FindTexture(string materialName, List<string> textures, bool normal)
    {
        string m = materialName.ToLowerInvariant().Replace(" ", "_");
        string best = null;
        foreach (string path in textures)
        {
            string t = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            bool isNormal = t.EndsWith("_normal") || t.EndsWith("_nrm") || t.EndsWith("_n");
            if (isNormal != normal) continue;
            string tBase = isNormal ? t.Substring(0, t.LastIndexOf('_')) : t;
            if (tBase == m) return AssetDatabase.LoadAssetAtPath<Texture>(path);
            if (best == null && (tBase.StartsWith(m) || m.StartsWith(tBase))) best = path;
        }
        return best != null ? AssetDatabase.LoadAssetAtPath<Texture>(best) : null;
    }

    static void MakeNormalMap(Texture tex)
    {
        string path = AssetDatabase.GetAssetPath(tex);
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null || ti.textureType == TextureImporterType.NormalMap) return;
        ti.textureType = TextureImporterType.NormalMap;
        ti.SaveAndReimport();
    }

    static string Safe(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
