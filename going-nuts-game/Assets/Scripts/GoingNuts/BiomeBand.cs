using UnityEngine;

// Going Nuts: one height band of the climb (for example "roots", "trunk", "branches", "crown").
// Every piece of the route inside a band is a child of this object, so a later biome pass
// (winter, pirates, ...) can find a band by height and restyle or replace what is inside it.
public class BiomeBand : MonoBehaviour
{
    public string bandName = "Band";
    [Tooltip("Тема пояса: forest сейчас; позже winter, pirate и т.д.")]
    public string theme = "forest";
    [Tooltip("Нижняя граница пояса, мировая высота Y")]
    public float minY;
    [Tooltip("Верхняя граница пояса, мировая высота Y")]
    public float maxY;
    [Tooltip("Центр ствола, вокруг которого идёт подъём")]
    public Vector3 axis;

    public bool Contains(float worldY) => worldY >= minY && worldY < maxY;

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 1f, 0.5f, 0.6f);
        float r = 22f;
        DrawCircle(new Vector3(axis.x, minY, axis.z), r);
        DrawCircle(new Vector3(axis.x, maxY, axis.z), r);
    }

    static void DrawCircle(Vector3 c, float r)
    {
        const int n = 48;
        Vector3 prev = c + new Vector3(r, 0f, 0f);
        for (int i = 1; i <= n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            Vector3 p = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            Gizmos.DrawLine(prev, p);
            prev = p;
        }
    }
}
