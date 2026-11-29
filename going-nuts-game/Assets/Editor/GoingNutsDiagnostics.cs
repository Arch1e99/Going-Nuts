using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Writes a text report about everything rendered around the fan / route islands,
// so problems can be checked without screenshots. Read-only: changes nothing in the scene.
public static class GoingNutsDiagnostics
{
    const string ReportPath = "Assets/GoingNuts/Diagnostics.txt";
    public const string CodeVersion = "tree-v11";

    [MenuItem("Going Nuts/Диагностика (отчёт для Claude)")]
    static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("code version: " + CodeVersion);
        sb.AppendLine("selected: " + (Selection.activeGameObject ? PathOf(Selection.activeGameObject.transform) : "-"));
        var sv = SceneView.lastActiveSceneView;
        if (sv != null) sb.AppendLine("sceneview camera: " + sv.camera.transform.position + " fwd " + sv.camera.transform.forward);
        sb.AppendLine();

        Bounds area = new Bounds(new Vector3(5f, 5f, 90f), new Vector3(60f, 60f, 70f));
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r is ParticleSystemRenderer) continue;
            if (!r.bounds.Intersects(area)) continue;
            string path = PathOf(r.transform);
            if (path.Contains("Clouds") || path.Contains("Acorn")) continue;
            var mf = r.GetComponent<MeshFilter>();
            Mesh m = mf ? mf.sharedMesh : null;
            sb.Append(path)
              .Append(" | active ").Append(r.gameObject.activeInHierarchy).Append(" enabled ").Append(r.enabled)
              .Append(" | bounds c").Append(r.bounds.center.ToString("F1")).Append(" s").Append(r.bounds.size.ToString("F1"))
              .Append(" | lossyScale ").Append(r.transform.lossyScale.ToString("F2"));
            if (m != null)
                sb.Append(" | mesh ").Append(m.name).Append(" (").Append(AssetDatabase.GetAssetPath(m)).Append(") v").Append(m.vertexCount)
                  .Append(" sub").Append(m.subMeshCount).Append(" localBounds ").Append(m.bounds.center.ToString("F1")).Append(" ").Append(m.bounds.size.ToString("F1"));
            sb.Append(" | mats");
            foreach (var mat in r.sharedMaterials)
                sb.Append(" [").Append(mat ? mat.name + "/" + mat.shader.name + " surf" + (mat.HasProperty("_Surface") ? mat.GetFloat("_Surface").ToString() : "?") + " cull" + (mat.HasProperty("_Cull") ? mat.GetFloat("_Cull").ToString() : "?") + " a" + (mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor").a.ToString("F2") : "?") : "null").Append("]");
            sb.AppendLine();
        }
        File.WriteAllText(ReportPath, sb.ToString());
        AssetDatabase.ImportAsset(ReportPath);
        Debug.Log("Going Nuts: отчёт записан в " + ReportPath);
    }

    static string PathOf(Transform t)
    {
        string p = t.name;
        while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }
}
