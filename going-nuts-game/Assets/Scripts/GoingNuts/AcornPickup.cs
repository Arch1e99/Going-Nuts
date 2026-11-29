using UnityEngine;

// Going Nuts: an acorn to collect. Gives points (if the player has PlayerStats) and shows a counter.
public class AcornPickup : Pickup
{
    public int value = 1;

    public static int Total { get; private set; }
    public static int CollectedCount { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCounters()
    {
        Total = 0;
        CollectedCount = 0;
    }

    void Awake()
    {
        Total++;
    }

    protected override bool OnCollected(GameObject player)
    {
        if (player.TryGetComponent(out PlayerStats stats)) stats.AddScore(value);
        CollectedCount++;
        GameHUD.Message("Жёлуди: " + CollectedCount + " / " + Total, 1.5f);
        return true;
    }
}
