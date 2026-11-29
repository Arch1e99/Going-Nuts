using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Going Nuts: saving generated meshes as assets.
// Rebuilding must overwrite the existing asset in place (so scene references keep working).
// EditorUtility.CopySerialized did that, but Unity kept drawing the OLD geometry from the GPU
// (flat/see-through islands, branches with no colliders where you see them). Copying through
// the Mesh API makes Unity re-upload the new geometry immediately.
internal static class GNMeshAssets
{
    public static Mesh Save(Mesh mesh, string path)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
        CopyInto(mesh, existing);
        Object.DestroyImmediate(mesh);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    static void CopyInto(Mesh src, Mesh dst)
    {
        dst.Clear();
        dst.indexFormat = src.indexFormat;
        dst.SetVertices(src.vertices);
        if (src.normals != null && src.normals.Length == src.vertexCount) dst.SetNormals(src.normals);
        if (src.tangents != null && src.tangents.Length == src.vertexCount) dst.SetTangents(src.tangents);
        if (src.colors != null && src.colors.Length == src.vertexCount) dst.SetColors(src.colors);
        List<Vector2> uv = new List<Vector2>();
        for (int ch = 0; ch < 4; ch++)
        {
            uv.Clear();
            src.GetUVs(ch, uv);
            if (uv.Count == src.vertexCount) dst.SetUVs(ch, uv);
        }
        dst.subMeshCount = src.subMeshCount;
        for (int i = 0; i < src.subMeshCount; i++) dst.SetTriangles(src.GetTriangles(i), i, false);
        dst.RecalculateBounds();
        if (dst.normals == null || dst.normals.Length != dst.vertexCount) dst.RecalculateNormals();
        dst.UploadMeshData(false);
    }
}
